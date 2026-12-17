#!/bin/bash
# Prepares the database server before the app starts. Safe to repeat.
set -eu

case "$APP_DB_PASSWORD" in
    *"'"* | *";"*) echo "APP_DB_PASSWORD must not contain a quote or a semicolon" >&2; exit 1 ;;
esac

# SQL Server (user "mssql") writes the backups here; a new volume belongs to root.
chown 10001:0 /backups

# sqlcmd reads APP_DB_PASSWORD and SQLCMDPASSWORD from the environment.
/opt/mssql-tools18/bin/sqlcmd -C -b -S db -U sa -i /deploy/db-init.sql
echo "Database and application login ready"
