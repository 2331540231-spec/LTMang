#!/usr/bin/env bash
set -euo pipefail
# Only generated alphanumeric credentials are allowed in this pilot SQL template.
[[ "$APP_DB_PASSWORD" =~ ^[A-Za-z0-9]{16,128}$ ]] || { echo 'Invalid generated database password'; exit 1; }
/opt/mssql-tools18/bin/sqlcmd -S db -U sa -C -b -i /setup/db-init.sql -v APP_DB_PASSWORD="$APP_DB_PASSWORD"
