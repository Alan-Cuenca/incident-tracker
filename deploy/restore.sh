#!/bin/bash
# Puts a backup back, replacing what is in the database now. Stop the "web" service first.
#   bash /deploy/restore.sh IncidentTracker_YYYYMMDD_HHMMSS.bak
set -eu
file="/backups/${1:?name of a backup file in /backups}"
[ -f "$file" ] || { echo "No such backup: $file" >&2; exit 1; }

/opt/mssql-tools18/bin/sqlcmd -C -b -S db -U sa -Q "
ALTER DATABASE IncidentTracker SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
RESTORE DATABASE IncidentTracker FROM DISK = N'$file' WITH REPLACE, CHECKSUM;
ALTER DATABASE IncidentTracker SET MULTI_USER;"
echo "Restored $file"
