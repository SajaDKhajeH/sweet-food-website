# Runbook: Alerts of the Windows Host

What to do when `deploy/windows/watch.ps1` or `backup.ps1` sends a message. Setup: [DEPLOYMENT.md](../06-development/DEPLOYMENT.md) §6, §7 and §12.

| Message | Look at | Do |
|---|---|---|
| `SEV-1: … tenant isolation errors` | The log file of that folder: search `TenantIsolationException`, note `TenantId`, `CorrelationId` and the path | A write to another tenant was **stopped**, but the code tried. Stop the CMS site if it repeats, keep the logs, follow DEPLOYMENT §8 (Sev-1) |
| `… is not healthy` | Open the address: 503 means the database, the media folder or a missing migration, and for the panel also background work that stands still (log: `payments`); no answer means the pool or the server. Then the newest log and Windows Event Viewer, Application | Start SQL Server or the pool; run the migration script if one is missing; check that the media folder exists and the pool may use it; for standing work recycle the pool of the panel and open the panel once |
| `… errors since the last check` | The newest log lines with `"@l":"Error"` | Same text many times: one cause. `Payment … cannot be verified`: the gateway does not answer, orders keep their stock for a day and are asked about again. `Payment … is given up`: find it in the panel of the gateway by its amount and time; if it was paid, the buyer has to get the goods or the money. `Zarinpal refused a payment`: nobody can pay; look the code up in [SHOP.md](../04-modules/SHOP.md) §4. `Outbox message … was given up`: Kavenegar refused, look at the credit and the templates there |
| `The newest backup is from …` or `There is no backup` | Task Scheduler, task "ORAK backup", its last result | Run `backup.ps1` by hand and read what it says |
| `the backup of … FAILED` | The text after it is from `sqlcmd` or the file system | Usual causes: disk full, or SQL Server may not write to the folder |
| `Only … % of disk … is free` | The folders of backups, media and logs, and the SQL Server log file | Delete the oldest backups that have been downloaded. Never delete from the media folder by hand |
| `The logs in … cannot be read` | The folder and the rights of the task account | Correct the path or the rights |

No message for days is not proof that all is well: look at Task Scheduler once a week.
