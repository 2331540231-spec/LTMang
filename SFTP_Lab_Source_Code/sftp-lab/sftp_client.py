"""SFTP Lab: real SSH/SFTP client; trusted known_hosts and key authentication."""
import argparse
import errno
import getpass
import hashlib
import json
import os
from pathlib import Path
import sys
import tempfile
import uuid
import paramiko

CHUNK = 256 * 1024

def digest(stream):
    h = hashlib.sha256()
    while chunk := stream.read(CHUNK):
        h.update(chunk)
    return h.hexdigest()

def upload(sftp, local, remote):
    """No overwrite; verify a uniquely named staging file before rename."""
    try:
        sftp.lstat(remote)
    except OSError as exc:
        if exc.errno != errno.ENOENT:
            raise
    else:
        raise FileExistsError('Remote destination already exists; choose another name.')
    staging = remote + '.partial-' + uuid.uuid4().hex
    created = False
    try:
        h = hashlib.sha256()
        with open(local, 'rb') as src, sftp.open(staging, 'wx') as dst:
            created = True
            sftp.chmod(staging, 0o600)
            while chunk := src.read(CHUNK):
                dst.write(chunk)
                h.update(chunk)
        with sftp.open(staging, 'rb') as check:
            remote_hash = digest(check)
        if h.hexdigest() != remote_hash:
            raise ValueError('SHA-256 mismatch; remote staging file rejected.')
        # Standard SFTP rename requires destination not to exist.
        sftp.rename(staging, remote)
        created = False
        return {'operation': 'upload', 'remote': remote, 'sha256': remote_hash, 'verified': True}
    finally:
        if created:
            try:
                sftp.remove(staging)
            except OSError:
                print('Warning: could not remove partial file: ' + staging, file=sys.stderr)

def download(sftp, remote, local):
    """Stage locally; hash remote twice; publish without overwriting any path."""
    local = Path(local).absolute()
    if os.path.lexists(local):
        raise FileExistsError('Local destination already exists; choose another name.')
    fd, temporary = tempfile.mkstemp(prefix='.sftp-partial-', dir=local.parent)
    try:
        with os.fdopen(fd, 'wb') as dst, sftp.open(remote, 'rb') as src:
            while chunk := src.read(CHUNK):
                dst.write(chunk)
            dst.flush()
            os.fsync(dst.fileno())
        with open(temporary, 'rb') as check:
            local_hash = digest(check)
        with sftp.open(remote, 'rb') as check:
            remote_hash = digest(check)
        if local_hash != remote_hash:
            raise ValueError('SHA-256 mismatch; local staging file rejected.')
        # Same-directory hard link: fails atomically if the destination exists.
        os.link(temporary, local)
        return {'operation': 'download', 'local': str(local), 'sha256': local_hash, 'verified': True}
    finally:
        os.unlink(temporary)

def connect(host, port, user, known_hosts, key, passphrase=None):
    client = paramiko.SSHClient()
    client.load_host_keys(str(known_hosts))
    client.set_missing_host_key_policy(paramiko.RejectPolicy())
    try:
        private_key = paramiko.PKey.from_path(str(key), passphrase=passphrase)
        client.connect(host, port=port, username=user, pkey=private_key,
                       allow_agent=False, look_for_keys=False,
                       timeout=15, banner_timeout=15, auth_timeout=15, channel_timeout=15)
        client.get_transport().set_keepalive(30)
        return client
    except BaseException:
        client.close()
        raise

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--host', required=True)
    parser.add_argument('--port', type=int, default=22)
    parser.add_argument('--user', required=True)
    parser.add_argument('--known-hosts', required=True, type=Path)
    parser.add_argument('--key', required=True, type=Path)
    parser.add_argument('--ask-passphrase', action='store_true')
    sub = parser.add_subparsers(dest='command', required=True)
    ls = sub.add_parser('list'); ls.add_argument('remote', nargs='?', default='.')
    put = sub.add_parser('upload'); put.add_argument('local'); put.add_argument('remote')
    get = sub.add_parser('download'); get.add_argument('remote'); get.add_argument('local')
    args = parser.parse_args()
    if not 1 <= args.port <= 65535:
        parser.error('Port must be between 1 and 65535.')
    try:
        phrase = getpass.getpass('SSH key passphrase: ') if args.ask_passphrase else None
        with connect(args.host, args.port, args.user, args.known_hosts, args.key, phrase) as client:
            with client.open_sftp() as sftp:
                sftp.get_channel().settimeout(30)
                if args.command == 'list':
                    result = [{'name': a.filename, 'bytes': a.st_size, 'mode': oct(a.st_mode)}
                              for a in sftp.listdir_attr(args.remote)]
                elif args.command == 'upload':
                    result = upload(sftp, args.local, args.remote)
                else:
                    result = download(sftp, args.remote, args.local)
        print(json.dumps(result, ensure_ascii=False, indent=2))
        return 0
    except (OSError, ValueError, paramiko.SSHException) as exc:
        print(json.dumps({'error': str(exc), 'type': type(exc).__name__}, ensure_ascii=False), file=sys.stderr)
        return 1
    except KeyboardInterrupt:
        print('Cancelled.', file=sys.stderr)
        return 130

if __name__ == '__main__':
    sys.exit(main())
