#!/bin/bash
# Puts a backup back, replacing what is in the database now and, if the backup has them, the attachment files.
# Stop the "web" service first, and run it as root (the files belong to the app):
#   docker compose ... exec -u 0 backup bash /deploy/restore.sh IncidentTracker_YYYYMMDD_HHMMSS.bak
set -eu
file="/backups/${1:?name of a backup file in /backups}"
[ -f "$file" ] || { echo "No such backup: $file" >&2; exit 1; }

/opt/mssql-tools18/bin/sqlcmd -C -b -S db -U sa -Q "
ALTER DATABASE IncidentTracker SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
RESTORE DATABASE IncidentTracker FROM DISK = N'$file' WITH REPLACE, CHECKSUM;
ALTER DATABASE IncidentTracker SET MULTI_USER;"
echo "Restored $file"

archivo="${file%.bak}.files.tar.gz"
if [ -f "$archivo" ]; then
    find /files -mindepth 1 -delete
    tar -xzf "$archivo" -C /files
    chown -R "$(stat -c %u:%g /files)" /files
    echo "Restored the attachment files from $archivo"
else
    echo "That backup has no attachment files (they were in the database, or there were none)."
fi
