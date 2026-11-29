#!/bin/sh
set -eu
# Unlock account with an unguessable password that sshd will never accept.
printf 'vault:%s\n' "$(head -c 48 /dev/urandom | base64 -w0)" | chpasswd
install -o root -g root -m 600 /keys/host_ed25519 /etc/ssh/ssh_host_ed25519_key
install -o root -g root -m 644 /keys/client_key.pub /etc/ssh/authorized_keys/vault
chown root:root /home/vault
chmod 755 /home/vault
chown vault:vault /home/vault/files
chmod 700 /home/vault/files
mkdir -p /run/sshd
/usr/sbin/sshd -t
exec /usr/sbin/sshd -D -e
