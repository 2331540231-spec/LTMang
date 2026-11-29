#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if [ -e .env ] || [ -e .runtime ]; then echo 'Refusing to overwrite existing secrets. Use existing .env and .runtime.'; exit 1; fi
for tool in openssl ssh-keygen docker; do command -v "$tool" >/dev/null || { echo "Missing $tool"; exit 1; }; done
if [ "$(id -u)" -eq 0 ]; then echo "Run as a non-root user with Docker access."; exit 1; fi
umask 077
mkdir -p .runtime/dpkeys
ssh-keygen -q -t ed25519 -N '' -C 'securevault-local-host' -f .runtime/host_ed25519
ssh-keygen -q -t ed25519 -N '' -C 'securevault-api' -f .runtime/client_key
pin=$(ssh-keygen -l -E sha256 -f .runtime/host_ed25519.pub | awk '{print $2}')
cat > .env <<ENV
SQL_SA_PASSWORD=SvA1$(openssl rand -hex 24)
APP_DB_PASSWORD=SvB2$(openssl rand -hex 24)
ADMIN_EMAIL=admin@securevault.local
ADMIN_PASSWORD=SvC3$(openssl rand -hex 20)
SFTP_HOST_SHA256=$pin
LOCAL_UID=$(id -u)
LOCAL_GID=$(id -g)
ENV
chmod 600 .env .runtime/host_ed25519 .runtime/client_key
printf 'Local configuration generated. Run: docker compose up --build -d\nInitial administrator email/password are in .env. Change password on first login.\n'
