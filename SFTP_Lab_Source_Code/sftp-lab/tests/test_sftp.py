"""Loopback SSH/SFTP integration tests. Test server is not for production."""
import errno
import os
from pathlib import Path
import socket
import tempfile
import threading
import unittest
import paramiko
from sftp_client import connect, upload, download

class Auth(paramiko.ServerInterface):
    def __init__(self, allowed): self.allowed = allowed
    def check_auth_publickey(self, username, key):
        return paramiko.AUTH_SUCCESSFUL if username == 'student' and key == self.allowed else paramiko.AUTH_FAILED
    def get_allowed_auths(self, username): return 'publickey'
    def check_channel_request(self, kind, channel_id):
        return paramiko.OPEN_SUCCEEDED if kind == 'session' else paramiko.OPEN_FAILED_ADMINISTRATIVELY_PROHIBITED

class Files(paramiko.SFTPServerInterface):
    def __init__(self, server, root): super().__init__(server); self.root = Path(root)
    def path(self, name):
        p = (self.root / name.lstrip('/')).resolve()
        if not p.is_relative_to(self.root): raise PermissionError(errno.EACCES, 'outside test root')
        return p
    def stat(self, path):
        try: return paramiko.SFTPAttributes.from_stat(self.path(path).stat())
        except OSError as e: return paramiko.SFTPServer.convert_errno(e.errno)
    lstat = stat
    def open(self, path, flags, attr):
        try:
            fd = os.open(self.path(path), flags, 0o600)
            f = os.fdopen(fd, 'r+b' if flags & os.O_RDWR else 'wb' if flags & os.O_WRONLY else 'rb')
            h = paramiko.SFTPHandle(flags); h.readfile = f; h.writefile = f
            return h
        except OSError as e: return paramiko.SFTPServer.convert_errno(e.errno)
    def chattr(self, path, attr):
        try:
            paramiko.SFTPServer.set_file_attr(str(self.path(path)), attr)
            return paramiko.SFTP_OK
        except OSError as e: return paramiko.SFTPServer.convert_errno(e.errno)
    def remove(self, path):
        try: self.path(path).unlink(); return paramiko.SFTP_OK
        except OSError as e: return paramiko.SFTPServer.convert_errno(e.errno)
    def rename(self, old, new):
        try:
            os.link(self.path(old), self.path(new)); self.path(old).unlink(); return paramiko.SFTP_OK
        except OSError as e: return paramiko.SFTPServer.convert_errno(e.errno)
    def list_folder(self, path):
        try:
            entries=[]
            for p in self.path(path).iterdir():
                a=paramiko.SFTPAttributes.from_stat(p.stat()); a.filename=p.name; entries.append(a)
            return entries
        except OSError as e: return paramiko.SFTPServer.convert_errno(e.errno)

class Integration(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp=tempfile.TemporaryDirectory(); cls.root=Path(cls.tmp.name)
        cls.remote=cls.root/'server'; cls.remote.mkdir()
        cls.hostkey=paramiko.RSAKey.generate(2048); cls.userkey=paramiko.RSAKey.generate(2048)
        cls.keyfile=cls.root/'client.key'; cls.userkey.write_private_key_file(str(cls.keyfile))
        cls.sock=socket.socket(); cls.sock.bind(('127.0.0.1',0)); cls.sock.listen(); cls.sock.settimeout(.2)
        cls.port=cls.sock.getsockname()[1]; cls.stop=threading.Event(); cls.transports=[]
        cls.known=cls.root/'known_hosts'; keys=paramiko.HostKeys(); keys.add(f'[127.0.0.1]:{cls.port}',cls.hostkey.get_name(),cls.hostkey); keys.save(str(cls.known))
        def serve():
            while not cls.stop.is_set():
                try: conn,_=cls.sock.accept()
                except socket.timeout: continue
                except OSError: break
                t=paramiko.Transport(conn);cls.transports.append(t);t.add_server_key(cls.hostkey)
                t.set_subsystem_handler('sftp',paramiko.SFTPServer,sftp_si=Files,root=cls.remote)
                try: t.start_server(server=Auth(cls.userkey))
                except (EOFError,paramiko.SSHException): t.close()
        cls.thread=threading.Thread(target=serve,daemon=True);cls.thread.start()
    @classmethod
    def tearDownClass(cls):
        cls.stop.set();cls.sock.close();cls.thread.join(2)
        for t in cls.transports:t.close()
        cls.tmp.cleanup()
    def client(self, known=None, key=None):
        return connect('127.0.0.1',self.port,'student',known or self.known,key or self.keyfile)
    def test_binary_and_empty_roundtrip(self):
        for i,data in enumerate([os.urandom(350000),b'', 'Tiếng Việt'.encode()]):
            source=self.root/f'source{i}';source.write_bytes(data)
            target=self.root/f'target{i}'
            with self.client() as c, c.open_sftp() as s:
                s.get_channel().settimeout(5)
                self.assertTrue(upload(s,source,f'/test{i}.bin')['verified'])
                self.assertTrue(download(s,f'/test{i}.bin',target)['verified'])
                self.assertIn(f'test{i}.bin',s.listdir('/'))
                with self.assertRaises(FileExistsError):upload(s,source,f'/test{i}.bin')
                with self.assertRaises(FileExistsError):download(s,f'/test{i}.bin',target)
            self.assertEqual(target.read_bytes(),data)
    def test_unknown_host_rejected(self):
        empty=self.root/'empty_hosts';empty.write_text('')
        with self.assertRaises(paramiko.SSHException): self.client(known=empty)
    def test_changed_host_rejected(self):
        path=self.root/'wrong_hosts';hosts=paramiko.HostKeys();key=paramiko.RSAKey.generate(2048)
        hosts.add(f'[127.0.0.1]:{self.port}',key.get_name(),key);hosts.save(str(path))
        with self.assertRaises(paramiko.BadHostKeyException):self.client(known=path)
    def test_wrong_user_key_rejected(self):
        path=self.root/'wrong.key';paramiko.RSAKey.generate(2048).write_private_key_file(str(path))
        with self.assertRaises(paramiko.AuthenticationException):self.client(key=path)
    def test_hash_failure_cleans_staging(self):
        from unittest.mock import patch
        source=self.root/'reject';source.write_bytes(b'check me')
        with self.client() as c,c.open_sftp() as s:
            with patch('sftp_client.digest',return_value='invalid'):
                with self.assertRaises(ValueError):upload(s,source,'/rejected')
            self.assertFalse(any('partial' in p or p=='rejected' for p in s.listdir('/')))

if __name__=='__main__':unittest.main()
