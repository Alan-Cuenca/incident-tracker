#!/bin/bash
# A full, verified backup every BACKUP_EVERY_HOURS into the "backups" volume. Old ones are removed.
set -u
trap 'exit 0' TERM INT

pause() { sleep "$1" & wait $!; }

pause 60 # let the first start create the tables
while true; do
    stamp="$(date +%Y%m%d_%H%M%S)"
    file="/backups/IncidentTracker_${stamp}.bak"
    # The attachment files first: then every file the database backup refers to is already in the archive.
    if [ -n "$(ls -A /files 2>/dev/null)" ]; then
        if tar -czf "/backups/IncidentTracker_${stamp}.files.tar.gz" -C /files .; then
            echo "Files archived: IncidentTracker_${stamp}.files.tar.gz"
        else
            rm -f "/backups/IncidentTracker_${stamp}.files.tar.gz"
            echo "Files archive FAILED at $(date)" >&2
        fi
    fi
    if /opt/mssql-tools18/bin/sqlcmd -C -b -S db -U sa -Q \
        "BACKUP DATABASE IncidentTracker TO DISK = N'$file' WITH CHECKSUM, INIT; RESTORE VERIFYONLY FROM DISK = N'$file' WITH CHECKSUM;"; then
        echo "Backup written: $file"
        find /backups \( -name 'IncidentTracker_*.bak' -o -name 'IncidentTracker_*.files.tar.gz' \) -mtime "+${BACKUP_KEEP_DAYS:-14}" -delete
    else
        echo "Backup FAILED at $(date)" >&2
    fi
    pause "$((${BACKUP_EVERY_HOURS:-24} * 3600))"
done
