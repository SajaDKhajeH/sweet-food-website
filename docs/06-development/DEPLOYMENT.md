# Deployment, Operations, Backup and Monitoring

> **Status:** production is one Windows server with IIS and SQL Server, shared with the test sites ([ADR-0017](../02-architecture/adr/ADR-0017-windows-iis-host-and-kavenegar.md)); §12 describes its setup. Where §2 names Caddy or Linux, that is the general recommendation, not this host. TLS automation is open (Q-06).

## 1. Environments

| Env | Purpose | Data | Hosts |
|---|---|---|---|
| Local | Dev | LocalDB (default) or Docker SQL Server; seeded sample tenants from Phase 1 | `*.orak.localhost`, `cms.orak.localhost` |
| CI | Automated tests | Testcontainers | – |
| Staging | Pre-prod validation, mirrors prod config | Anonymized/sample | `*.staging.{platform-domain}` |
| Production | Live | Real | `*.{platform-domain}`, `cms.{platform-domain}`, custom domains |

## 2. Topology (MVP, single host)

```
Internet → Reverse proxy (TLS, ACME) ─┬→ Orak.Web.Public (Kestrel, :5000, loopback)
                                      └→ Orak.Web.Cms    (Kestrel, :5001, loopback; host cms.{platform-domain})
SQL Server (same host or private network)    Media storage root (local disk, backed up)
```

- Each app runs as a service (systemd / Windows Service / container) under a dedicated low-privilege account with write access only to its log dir and the media root (Public: read; CMS: read/write).
- Reverse proxy: Caddy recommended (ADR-0010) — routes by host: `cms.{platform-domain}` → CMS; all other hosts → Public; adds HSTS, forwards `X-Forwarded-*`; on-demand TLS "ask" → Public `/internal/tls-allowed` (reachable on loopback only).
- Firewall: only 80/443 public; SQL Server not exposed.
- Upload size limit at proxy/Kestrel ≥ 11 MB (images ≤ 10 MB + overhead); request timeouts reasonable.

## 3. Configuration

- `appsettings.json` (non-secret defaults) → `appsettings.{Env}.json` → environment variables → secret store. Options classes validated on startup (`ValidateOnStart`) — app refuses to start on invalid config.
- Key settings: `PlatformDomain`, `CmsHost`, `ConnectionStrings:Orak`, `Storage:Root` (the same folder for both apps; a relative path counts from the folder of each app), `Security:IpHashSalt`, `Security:SuperAdminAddresses` (optional, CMS only: IP addresses or CIDR ranges a SuperAdmin may work from; empty allows all; needs a right `TrustedProxies` behind a proxy; whoever is locked out changes the setting on the host), `Security:RequireHttps` (both apps, default `false`: leads plain HTTP to HTTPS; turn it on once an answer over HTTPS carries `Strict-Transport-Security`, which proves that the app sees HTTPS), `TrustedProxies`, `PlatformPublicIps`, `Email:*`, `Sms:*` (`Provider`: `Fake` or `Kavenegar`, which needs `ApiKey`; both apps send, the public one the code of a buyer's sign-in, so both settings files need the same `Provider` and key, and without a provider the shop offers no sign-in; `FakeFile`, outside Production: a full path the app can write to, where `Fake` puts the messages it does not send, codes included, one per line: keep it out of `wwwroot` and remove the setting and the file after trying), `Payments:Provider` (both apps the same: `None`, `Zarinpal`, or `Fake` outside Production) with `Payments:Sandbox` (`true` for the test gateways, outside Production) and `Payments:SnappPaySandboxHost` (optional, only with the sandbox: the test address SnappPay gives out; without it SnappPay is missing there), `RateLimits:*` (`CheckoutPerMinutePerIp`, `UnpaidOrdersPerMobile`, `UnpaidOrdersPerIp`, `OtpPerDayPerMobile`; of the buyer sign-in: `AccountPerMinutePerIp`, `BuyerCodesPerDayPerMobile`, `BuyerCodesPerHourPerIp`, `BuyerCodesPerHourPerTenant`), `Media:MaxUploadMb`, `Features:*` (kill switches only; so far two, both of the public app: `PageCache`, `false` makes every page anew, and `DataCache`, `false` reads the data of the pages from the database each time), `Cache:Redis` (optional, public app only) and `Cache:KeyPrefix` (default `orak:`), `Logging:FilePath` (default `logs/orak-.json`).
- A package carries the name of its environment in `web.config`: the one of `deploy-stage.yml` says `Staging`, which allows the fake gateway, the sandbox and `Sms:FakeFile`. **Publish the package of a real shop with `-p:EnvironmentName=Production`**; it then does not start with any of them. An app with a test gateway writes "This is a test site" to the log at its start.
- The CMS app also runs background work (shop payments, every minute), so it must be running without visitors. On IIS: application pool `startMode=AlwaysRunning` and idle time-out 0, site `preloadEnabled=true`. Run one instance only.
- **Switching to Redis** ([ADR-0022](../02-architecture/adr/ADR-0022-kept-data-in-memory-or-redis.md)): put the connection string into `Cache:Redis` of the public app, for example `127.0.0.1:6379,password=…`, and recycle its pool. Emptying it goes back to memory only. The values are only copies, so Redis needs no backup; give it a memory limit with `allkeys-lru`. It must listen on the server itself or need a password: whoever can write to it can change what the sites show. Installations that share one Redis need different prefixes. A connection string that cannot be read stops the start; a Redis that does not answer only makes the pages slower. With one server the gain is small: a restart finds its data again.
- Sites of studios: `Studio:MaxFilmMegabytes`, `Studio:MaxFilmStorageGigabytes`, `Studio:MinFreeDiskGigabytes`, `Studio:EmbedHosts`, `Studio:AutomationAddress`, all optional ([STUDIO.md](../04-modules/STUDIO.md) §7). Their films lie below `Storage:Root`: watch the disk, and the size of the backup.
- Secrets never in repo ([SECURITY.md](../02-architecture/SECURITY.md) §8).
- `TrustedProxies` must list the addresses the reverse proxy connects from. For a proxy on the same host list both `127.0.0.1` and `::1` (`TrustedProxies:0`, `TrustedProxies:1`). If it is empty or wrong, the forwarded headers are ignored: every visitor then appears to be the proxy, so all users share one login rate-limit budget (10 requests a minute in total) and one `IpHash`. Startup validation only checks that the entries are IP addresses, so an empty list is accepted; check it at every deployment. Do not set `ASPNETCORE_FORWARDEDHEADERS_ENABLED`: it adds the framework's own forwarded-headers handling beside this one.

## 4. CI/CD pipeline

What exists today:

| Branch | Workflow | What it does |
|---|---|---|
| `dev` | none | All work goes here without a pull request. Run the tests locally before a push |
| `stage` | `deploy-stage.yml` | Publishes both apps for the test host (§12). It does **not** run the tests |
| `main`, pull requests | `ci.yml` | Build, format, all suites, vulnerable packages ([TESTING-STRATEGY.md](TESTING-STRATEGY.md) §5). Moves only when the product owner says so |

There is no workflow for production yet. Its release is done by hand with the steps of §13, and a later workflow must keep their order: backup, schema, apps, `seed`, checks. It starts only after a manual approval.

The database is changed with an idempotent SQL script, not with a migration bundle ([DATABASE.md](../02-architecture/DATABASE.md) §3). Downtime: a short stop is acceptable in the MVP (A-11). Zero-downtime blue/green is post-MVP.

**Operator commands.** Run them from the CMS publish directory, with the CMS configuration (environment variables or `appsettings`), after the migrations:

```bash
dotnet Orak.Web.Cms.dll seed                 # idempotent; after every migration
dotnet Orak.Web.Cms.dll create-superadmin --mobile 09xxxxxxxxx --name "<display name>"   # first deployment
dotnet Orak.Web.Cms.dll create-tenant --name "<business name>" --slug <slug> --vertical <FabricShop|GeneralShop|ClothingShop|Studio> --owner-name "<name>" --owner-mobile 09xxxxxxxxx
dotnet Orak.Web.Cms.dll set-domain --slug <slug> --domain www.customer.ir       # DNS and certificate first
dotnet Orak.Web.Cms.dll activate-tenant --slug <slug>                          # ends the "coming soon" state
dotnet Orak.Web.Cms.dll reset-owner-password --mobile 09xxxxxxxxx
dotnet Orak.Web.Cms.dll reset-superadmin-password --mobile 09xxxxxxxxx   # the only way for a SuperAdmin who forgot it
```

`create-tenant`, `activate-tenant` and suspending are also in the CMS, under `/platform`. `create-tenant` and the two `reset-…-password` commands print a temporary password once. Do not redirect their output to a file.

`create-superadmin` seeds first, then prompts for the password twice (or reads one line from standard input when redirected). Exit code 0 is success, 1 a failure with an error code, 2 wrong usage. The commands exit without starting the web server, and options can come in any order.

## 5. Background workers (hosted in which app)

| Worker | Host app | Schedule | Purpose |
|---|---|---|---|
| `OutboxWorker` | CMS | every 10 s | Send SMS (email is not built), retries with back-off (max 8 attempts) |
| `OutboxCleanupWorker` | CMS | hourly | Remove messages sent 30 days ago or given up 90 days ago: they hold mobile numbers |
| `PaymentReconciliationWorker` | CMS | every minute | Ask the gateway about open payments, expire unpaid orders ([SHOP.md](../04-modules/SHOP.md) §4) |
| `CacheInvalidationPoller` | **Public** | every 2 s | Evict Public caches from `CacheInvalidations` ([ADR-0014](../02-architecture/adr/ADR-0014-cross-app-cache-invalidation.md)); `CacheInvalidationCleanupJob` in the CMS deletes old rows every hour |
| `DomainVerificationWorker` (not built) | CMS | 5 min | DNS checks/lifecycle ([DOMAIN-MANAGEMENT.md](../04-modules/DOMAIN-MANAGEMENT.md)) |
| `SubscriptionStatusWorker` (not built) | CMS | daily + startup | Status transitions ([BUSINESS-MODEL.md](../01-product/BUSINESS-MODEL.md)) |
| `MediaCleanupWorker` | CMS | hourly (IIS restarts the app too often for a daily timer) | Purge assets deleted 30 days ago, and what interrupted uploads left behind as long ago |
| `FilmCleanupWorker` | CMS | hourly | Remove film files of studios that no film uses for 24 hours |
| `AutomationWorker` | CMS | every minute | Send requests of studios to their automation system, if `Studio:AutomationAddress` is set |
| `BookingAddressWorker` | CMS | every 10 minutes | Read from the same system where each studio books its appointments ([STUDIO.md](../04-modules/STUDIO.md) §6) |
| `RetentionWorker` (not built) | CMS | daily | Apply Q-15 policy (disabled until decided) |

Running workers only in the CMS app (single instance, A-11) avoids double execution. With multiple instances later, add DB-based leases.

## 6. Backups

| Item | Method | Frequency | Retention | Target |
|---|---|---|---|---|
| SQL Server DB | Full backup + differential + transaction log (Full recovery) | Full daily (night, Tehran time), diff every 6 h, log every 15 min | 14 days local, 30 days offsite | **RPO ≤ 24 h** committed (A-17), log backups aim ≤ 15 min |
| Media storage root: the folder in `Storage:Root`, whole, one subfolder per tenant id | Incremental file sync (rsync/robocopy/restic), leaving out `*.partial` (interrupted uploads) and `.health-*` | daily + after large imports | 30 days | Copy it after the database backup, so that every file a row names is in the copy |
| `DataProtectionKeys` | In DB (covered), encrypted for the Windows machine ([SECURITY.md](../02-architecture/SECURITY.md) §8): on another server users sign in again and owners enter the merchant code again | with DB | | |
| Config & secrets | Encrypted offline copy of non-repo config | on change | | |
| Reverse proxy ACME data (certs) | Copy of cert storage | daily | 14 days | avoids re-issuance rate limits on restore |

- Offsite copy: to a second provider/location reachable from the server; backups **encrypted** (AES-256) with key stored separately.
- **Restore rehearsal** into a scratch environment monthly and before launch; documented runbook with measured RTO (target ≤ 4 h). Restore verification: app boots, sample tenants render, media loads.
- Per-tenant restore is not supported (Q-19) — manual procedure: restore to scratch, export tenant rows via script.

**On the Windows host** `deploy/windows/backup.ps1` does the daily part: a full backup that SQL Server checks after writing it, the media files that are new, removal of backups older than 14 days, and a copy to a second place (`-SecondTarget`) kept for 30 days. If `TELEGRAM_BOT_TOKEN` and `TELEGRAM_CHAT_ID` are set for the account that runs it, a failure is sent there; a run that never starts sends nothing, so look at the folder now and then. It makes no differential or log backups yet, which means that up to a day of orders can be lost, and it does not encrypt the second copy: that place must be one only the operator can open.

**For now there is one place** (product owner, 2026-12-22): one folder on the server, without `-SecondTarget`, which the product owner downloads every night. That download is the only copy that survives the loss of the server, so take the media folder too, and not only the database file. The files hold names, mobile numbers and addresses of buyers: keep the folder outside every site, and do not download over plain FTP.

**The log file of the database.** A new database of SQL Server is in the full recovery model (Express: simple). There the log file grows without end until somebody backs up the log, and a full backup does not free it (tried on 2026-12-24). `backup.ps1` makes no log backups, so choose one per database: `ALTER DATABASE [<database>] SET RECOVERY SIMPLE;`, where up to a day of orders can be lost, or a scheduled `BACKUP LOG` every 15 minutes, which also brings the loss down to minutes. See what a database has with `SELECT name, recovery_model_desc, log_reuse_wait_desc FROM sys.databases`.

To run it every night, in an elevated PowerShell with the folders of the host:

```powershell
$action = New-ScheduledTaskAction -Execute powershell.exe -Argument '-NoProfile -ExecutionPolicy Bypass -File D:\orak\backup.ps1 -Server localhost -Database OrakWeb -MediaRoot D:\orak\media -Target D:\orak-backup'
Register-ScheduledTask -TaskName 'ORAK backup' -Action $action -Trigger (New-ScheduledTaskTrigger -Daily -At 3:30am) -User 'SYSTEM' -RunLevel Highest
```

The account of the task needs the role `db_backupoperator` in the database and the server role `dbcreator` (SQL Server asks for it to check a backup), and the service account of SQL Server needs write access to the target folder. Run the task once by hand and look at its result.

**Restore**, first into a database beside the live one (`RESTORE FILELISTONLY` shows the logical names for `MOVE`):

```sql
RESTORE DATABASE [OrakRestore] FROM DISK = N'D:\orak-backup\<file>.bak'
WITH MOVE N'<data name>' TO N'D:\sql\OrakRestore.mdf', MOVE N'<log name>' TO N'D:\sql\OrakRestore.ldf', CHECKSUM;
```

Then start the apps of the test site with this database and with a copy of the `media` folder of the backup, and look at a shop, its pictures and its orders. On the same server the key ring of the database still works, and with it signed links and the stored gateway code. On another server it cannot be read: each owner enters the merchant code again.

## 7. Monitoring and alerting

| Signal | Implementation | Alert |
|---|---|---|
| Liveness/readiness | `/health/live`, `/health/ready` (DB reachable, storage writable, migrations current) on both apps; the CMS also when the payment worker has finished no run for 10 minutes | External uptime probe every 1 min from a different network → alert after 3 failures |
| Per-tenant synthetic check | Probe for one reference tenant per live vertical (Bakery at launch) incl. a custom domain | Same |
| Logs | Serilog JSON files, a new one daily and at 100 MB, kept for 30 days and at most 60 files; fields: time, level, `TenantId`, `CorrelationId`, host, route | Error rate threshold; any `TenantIsolationException` → **immediate alert (Sev-1)** |
| Metrics | MVP: periodic structured log snapshots (request count, p95 latency, 5xx, memory, circuits) every 5 min. OpenTelemetry/Prometheus is post-MVP | p95 latency, 5xx rate, GC/memory, SignalR circuits count |
| DB | Disk free, backup success/age, long-running queries, deadlocks | Backup older than 26 h → alert; disk > 80 % |
| Certificates | Days to expiry per active domain (renewals can fail during international connectivity disruptions in Iran; alert early and keep the manual fallback, ADR-0010) | < 21 days |
| Queue health | Outbox pending count/oldest age, failed variants | Oldest pending > 15 min |
| Security | Login failures spikes, lockouts, rate-limit rejections | Spike thresholds |
| Business | Tenants by status, submissions/day | Dashboard only |

**On the Windows host** `deploy/windows/watch.ps1` is the pilot version of this table. It runs every five minutes as a scheduled task, checks `/health/ready` of the sites, new errors and `TenantIsolationException` in the logs, the age of the backup and the free space, and tells Telegram when something begins and ends. What to do for each message: [runbook](../runbooks/WINDOWS-HOST.md). Set `TELEGRAM_BOT_TOKEN` and `TELEGRAM_CHAT_ID` as machine variables, then in an elevated PowerShell:

```powershell
$action = New-ScheduledTaskAction -Execute powershell.exe -Argument '-NoProfile -ExecutionPolicy Bypass -File D:\orak\watch.ps1 -HealthUrl https://cms.example.ir/health/ready,https://shop.example.ir/health/ready -LogFolder D:\orak\cms\logs,D:\orak\public\logs -BackupFolder D:\orak-backup -StateFile D:\orak\watch.json'
$trigger = New-ScheduledTaskTrigger -Once -At (Get-Date) -RepetitionInterval (New-TimeSpan -Minutes 5) -RepetitionDuration (New-TimeSpan -Days 3650)
Register-ScheduledTask -TaskName 'ORAK watch' -Action $action -Trigger $trigger -User 'SYSTEM' -RunLevel Highest
```

Two limits: it cannot report that the server itself is off, which takes a probe from another network, and **it needs a way from the server to `api.telegram.org`**, which many networks in Iran block. Try it once by hand; exit code 2 means that Telegram was not reached.

Alert channel: email + SMS to the operator via the same `ISmsSender` (Q-10). Error tracking: log search + optional self-hosted Sentry-compatible service (decision later; not required for MVP).

## 8. Incident handling

Severity: **Sev-1** data isolation breach, data loss, full outage; **Sev-2** one app down, major feature broken, backups failing; **Sev-3** degraded/minor. Sev-1 steps: contain (disable affected feature/suspend tenants/take app offline), preserve logs, assess exposure, notify affected tenants, post-mortem within 5 days. A one-page runbook per alert is maintained under `/docs/runbooks/` (created at F-OPS-03).

## 9. Security operations

Patch cadence: OS and .NET runtime monthly (LTS servicing), dependency scan on every CI run and weekly; secrets rotation yearly or on suspicion; Super Admin access list reviewed monthly; DB logins least-privilege (app login: no DDL in prod, only the migration bundle login has it; `AuditLogs` no UPDATE/DELETE).

## 10. Capacity planning (initial assumptions, validate with load tests — Q-18)

~500 tenants, ≤ 50 req/s peak on Public (output-cached), ≤ 30 concurrent editors in CMS. 2 vCPU/4 GB RAM per app + SQL Server 4 GB is a starting estimate, not a commitment. Media growth estimate: plan quotas × tenants (needs Q-01).

## 11. Go-live checklist

From the review of 2026-12-23 ([REVIEW-QUEUE.md](../07-project-management/REVIEW-QUEUE.md)): `web.config` of both apps says `Production` · the log has no "This is a test site" · the first row of `DataProtectionKeys` contains `encryptedSecret` · the request log of IIS is off for the whole public site, and an order page opens (§12) · a new, empty database, not the one of the test site.

From the [security review](../02-architecture/SECURITY-REVIEW.md) of 2026-12-23: `Security:RequireHttps` is on in both apps, and `http://` of both sites leads to `https://` · `Security:SuperAdminAddresses` is set · files are uploaded over an encrypted connection (`FTP_TLS` is not `off`), with an account that sees only the two app folders · the database login of the apps is no `sysadmin` and not used by another site · SQL Server cannot be reached from outside.

From the rehearsal of 2026-12-24: `Sms:Provider` is `Kavenegar` in both apps (`Fake` starts in Production without a word and sends nothing) and one real message arrived · the recovery model is chosen (§6) · certificates renew by themselves: with HSTS an expired one closes the site · one update and one way back rehearsed with the order of §13.

Hosting + TLS decided (Q-06/07) · backups verified · monitoring live · security checklist signed · legal pages (Q-08) · pilot tenants onboarded · support contact published · rollback tested once in staging.

## 12. Test host (Windows, IIS, FTP)

`.github/workflows/deploy-stage.yml` publishes both apps on every push to the `stage` branch and uploads them with `deploy/iis/upload-ftp.sh`. Work is pushed to `dev`, where no workflow runs. To try it on the test host: `git push origin dev:stage`. The deployment does not run the tests, so run them locally first; CI runs when `dev` goes to `main`.

The upload takes the app offline (`app_offline.htm`), sends the changed files, compares the sizes and brings the app back. It never deletes other files on the host and never sends an `appsettings.{Environment}.json`, so settings, logs and media survive. `web.config` is replaced every time: keep host settings out of it. The published one sets `ASPNETCORE_ENVIRONMENT=Staging`, because Production refuses the fake bank. If an upload fails, the app stays offline until a run succeeds.

**Pages while the app cannot answer.** They are plain files with their own styles and a cut-down Vazirmatn (Persian letters, digits and punctuation; no Latin letters), so the words can be changed freely but nothing may be linked:

| Page | When | Shown by |
|---|---|---|
| `deploy/iis/app_offline.htm` | A release is being uploaded. Opens the site again by itself (tries every 20 seconds) | ASP.NET Core Module, 503 |
| `src/Common.Web/Iis/error.htm` | The app cannot start (500.30 and its relatives) | IIS, `httpErrors` in the `web.config` of the app |
| `src/Common.Web/Iis/not-found.htm` | IIS refuses an address before the app sees it | the same |

On the server itself IIS shows its detailed page instead (`DetailedLocalOnly`); the reason of a failed start is in the Application event log. Answers of the running app pass unchanged; its own pages are `PlainPage` and `Pages/Error.cshtml`. While the application pool is stopped, Windows answers with its own bare 503, which a site cannot change. Never set `defaultPath` in `httpErrors`: IIS locks it, and the whole site answers 500.19.

**GitHub settings** (repository, or an environment named `stage`):

| Name | Kind | Value |
|---|---|---|
| `FTP_SERVER` | variable | Host name, with `:port` if it is not 21 |
| `FTP_USERNAME`, `FTP_PASSWORD` | secrets | An FTP account limited to the two app folders |
| `FTP_CMS_DIR`, `FTP_PUBLIC_DIR` | variables | Folder of each app as the FTP account sees it, e.g. `/cms`. It must exist. An app without a value is skipped |
| `FTP_TLS` | variable or secret, optional | `verify` (default: encrypted, valid certificate), `no-verify` (self-signed certificate), `off` (the password travels unencrypted; avoid) |
| `SELF_CONTAINED` | variable, optional | `true` if the host lacks the .NET 10 runtime. The ASP.NET Core Module (Hosting Bundle) is needed either way |
| `TELEGRAM_BOT_TOKEN` | secret, optional | With `TELEGRAM_CHAT_ID` (secret or variable), the result of every run is sent to that chat, with the failed step, the commits since the last successful deployment and a warning when it brought new migrations. It links the sites if their FTP folders are named after their addresses. `TELEGRAM_MESSAGE_THREAD_ID` (secret or variable) picks a topic of a group. The bot must be a member of the group, or the person must have started a chat with it |

**Once on the host:**

1. Install the .NET 10 Hosting Bundle and the IIS WebSocket Protocol feature.
2. Create two IIS sites, each with its own 64-bit application pool ("No Managed Code") and an HTTPS binding. The CMS host must be below the platform domain, and a tenant's site is `{slug}.` + the platform domain: for example `cms.example.ir` and `shop.example.ir`, where `PlatformDomain` is `example.ir` and the slug is `shop`.
3. Create the media folder outside both sites. The CMS pool identity needs write access to it, the Public one read access; both need write access to `logs` in their own folder.
4. Copy `deploy/iis/appsettings.example.json` to both app folders as `appsettings.Staging.json` and fill it in, with the same values in both. `Payments:Provider` is `Fake` here: a page of ours stands in for the bank. The file holds the database password: never commit it.
5. Create the database (`deploy/sql/create-database.sql`).
6. Keep the CMS running without visitors (§3). In an elevated Windows PowerShell, with the names of the CMS pool and site:

   ```powershell
   Install-WindowsFeature Web-AppInit
   Import-Module WebAdministration
   Set-ItemProperty "IIS:\AppPools\<pool>" -Name startMode -Value AlwaysRunning
   Set-ItemProperty "IIS:\AppPools\<pool>" -Name processModel.idleTimeout -Value ([TimeSpan]::Zero)
   Set-ItemProperty "IIS:\Sites\<site>" -Name applicationDefaults.preloadEnabled -Value $true
   ```

   Other live sites share this server, and installing `Web-AppInit` can restart IIS for all of them. It is not installed yet (2026-12-27): install it in a quiet hour, before the production shop sells. Until then preload does nothing, so open the CMS once after every deployment, recycle or restart; its background work (payments, SMS) does not run before that.

**Schema:** the workflow does not touch the database. Each run puts an idempotent script, `migrations.sql`, in the CMS folder on the host (also attached to the run as `migrations-sql`). After a deployment that has new migrations, back up the database and run the script with a login that may change the schema: in SSMS, or `sqlcmd -S <server> -d <database> -E -C -I -b -f 65001 -i migrations.sql` (without `-I` the filtered indexes fail; without `-C` sqlcmd does not trust the certificate of this SQL Server). Then, in the CMS folder on the host, set `$env:ASPNETCORE_ENVIRONMENT = "Staging"` (`web.config` does not reach a command line; without it the commands miss the settings file) and run the operator commands of §4 with `.\Orak.Web.Cms.exe` in place of `dotnet Orak.Web.Cms.dll`: `seed` every time, `create-superadmin` and `create-tenant` the first time.

**Trying the sign-in of buyers without SMS:** the owner of the shop turns on "code on the page" in the shop settings; it needs no setting on the server and is there only on a test site ([SECURITY.md](../02-architecture/SECURITY.md) §2a).

**Request log of IIS:** the address of an order opens it, with name and address, and our own log masks it. IIS writes it in full. Switch that log off for the whole public site, and for no other site, in an elevated PowerShell:

```powershell
Import-Module WebAdministration
Set-ItemProperty "IIS:\Sites\<public site>" -Name logFile.enabled -Value $false
```

Never set it for the path alone (`appcmd set config "<public site>/order" …`): that makes a `<location>` for `/order` in `applicationHost.config`, and IIS then answers every order page itself with 404 instead of passing it to the app. This happened on the test host on 2026-12-23. After any change to IIS, request `/order/00000000000000000000000000000000`: the 404 must be the page of the shop, with its header.

**Trying SMS codes without Kavenegar:** set `Sms:FakeFile` (§3) in `appsettings.Staging.json` of the CMS and recycle its pool. The last line of the file ends with the code.

**Check:** `/health/ready` of both sites. Which build is on the host: the product version of `Orak.Web.Cms.dll` and `Orak.Web.Public.dll` ends with the commit it was made from, `(Get-Item .\Orak.Web.Cms.dll).VersionInfo.ProductVersion`. A migration name in `migrations.sql` does not prove it when a release has no new migration.

## 13. Production on the Windows host

Installed on 2026-12-27 for the fabric shop: commit `28ef085` with 36 migrations, the shop at `parchenajafi.ir` (with `www`), the panel at `panel.orak-system.ir`, everything under `C:\orak-prod`, database `OrakProd`. It says "coming soon" until the shop is activated in the panel, and has neither SMS nor online payment.

Open before it sells:
- recovery model `FULL` with log backups (it is `SIMPLE` now), the key of Kavenegar, the merchant code;
- a copy of the backups away from the server (they are only on its disk C), and one restore;
- `Web-AppInit` (§12): until then the panel has to be opened once after every recycle or restart;
- the updates of SQL Server (2019, none installed yet) and its licence (Enterprise edition);
- the first renewal of the two certificates by wacs, due about 2027-02-20 (valid until 2027-03-27): look afterwards that it worked;
- memory: with every site of the server awake about 2 GB of commit are left.

Production shares the server with the test site and with sites of others, and nothing else: its own two IIS sites and pools, database, login, media folder, settings files, `IpHashSalt` and FTP account. Never run `iisreset`, and ask before a restart of the server.

### 13.1 The package

From the commit that is released, on a machine with the SDK:

```bash
dotnet publish src/Orak.Web.Cms    -c Release -r win-x64 --self-contained false -p:EnvironmentName=Production -o out/cms
dotnet publish src/Orak.Web.Public -c Release -r win-x64 --self-contained false -p:EnvironmentName=Production -o out/public
dotnet ef migrations script --idempotent -p src/Orak.Persistence -s src/Orak.Web.Cms -o out/migrations.sql
```

`web.config` in both folders must say `Production`. `libSkiaSharp.pdb` (about 100 MB) need not be sent. Keep the package of every release until two later ones are out: it is the way back, since an upload overwrites the files in place.

### 13.2 The first installation

1. **Database**, empty and under a name of its own. The script has the name `OrakWeb` in it and does nothing, without a message, where that database exists, so on a server with the test database a forgotten name leads production into the test data:

   ```powershell
   (Get-Content deploy\sql\create-database.sql -Raw).Replace('OrakWeb', 'OrakProd') | Set-Content create-prod.sql -Encoding UTF8
   sqlcmd -S <server> -E -C -b -i create-prod.sql
   ```
2. **Schema** (§13.3, step 5), with a Windows administrator.
3. **Login of the apps**, which can neither change the schema nor rewrite the audit log:

   ```sql
   CREATE LOGIN orak_prod WITH PASSWORD = '<long random password>', CHECK_POLICY = ON;
   USE [OrakProd];
   CREATE USER orak_prod FOR LOGIN orak_prod;
   ALTER ROLE db_datareader ADD MEMBER orak_prod;
   ALTER ROLE db_datawriter ADD MEMBER orak_prod;
   DENY UPDATE, DELETE ON platform.AuditLogs TO orak_prod;
   DENY INSERT, UPDATE, DELETE ON dbo.__EFMigrationsHistory TO orak_prod;
   ```
4. **Folders, sites and pools** as in §12, "Once on the host", steps 1 to 3 and 6, and its request log rule. The media folder is a new one. Only the pools of these two sites, SYSTEM and the administrators may open the folders; IUSR needs to read the subfolder `iis` of both, or IIS shows a bare line instead of the error page.
5. **Settings:** `appsettings.Production.json` in both app folders, from `deploy/iis/appsettings.example.json`: `Payments:Provider` `Zarinpal` (it does nothing until the owner stores a merchant code and switches ordering on, so the site can stand as a catalogue before the contract), `Sms:Provider` `Kavenegar` with its key (`Fake` until there is one: a catalogue sends nothing, but nobody can reset a password by SMS), a new `Security:IpHashSalt`, `Security:SuperAdminAddresses`, and `Security:RequireHttps` once HTTPS works.
6. **Apps:** the two packages.
7. **First data**, in the CMS folder with `$env:ASPNETCORE_ENVIRONMENT = "Production"`: `seed`, `create-superadmin`, `create-tenant`, `set-domain` for `www` and then for the bare domain (the last one is the primary), and at the end `activate-tenant` (§4). Nothing moves over from the test site: products, texts and settings are entered here.
8. **Backup and watch tasks** (§6, §7), one restore, then the list of §11.

### 13.3 Every update

The test host gets the apps first and the schema later, so pages fail in between. Production does it the other way round, with both sites closed: new code on an old schema fails, and old code on a new schema is not always safe either ([DATABASE.md](../02-architecture/DATABASE.md) §3).

1. The same commit was tried on the test host, is on `main` with a green CI, and has a tag.
2. Build the package (§13.1).
3. In a quiet hour put `app_offline.htm` into the public folder, then into the CMS folder. From now on no order comes in.
4. Back up and check, in a folder outside every site:

   ```powershell
   sqlcmd -S <server> -E -C -b -Q "BACKUP DATABASE [OrakProd] TO DISK = N'<folder>\before-update.bak' WITH COPY_ONLY, CHECKSUM, INIT; RESTORE VERIFYONLY FROM DISK = N'<folder>\before-update.bak' WITH CHECKSUM"
   ```
5. Run the schema script, also when it seems to bring nothing new:

   ```powershell
   sqlcmd -S <server> -d OrakProd -E -C -I -b -f 65001 -i migrations.sql
   ```

   Every migration has its own transaction. An error takes back that one, keeps the ones before it and stops.
6. Copy the CMS package, then the public one, over the old files. Leave `appsettings.Production.json`, `logs` and the media folder alone.
7. Remove `app_offline.htm` from the CMS folder, open the CMS once, run `seed`, then open the public site.
8. Check: `/health/ready` of both, home, a product, the cart, `/order/00000000000000000000000000000000` (the 404 of the shop, not of IIS), sign-in to the CMS, new errors in both logs.

A payment made during these minutes is not lost: the CMS asks the gateway about it afterwards.

### 13.4 The way back

| Situation | What to do |
|---|---|
| The fault shows before the sites are open again | Restore the backup of step 4 and copy the previous package. Nothing is lost |
| The sites were open, and the previous version runs on the new schema | Copy the previous package only; leave the database |
| The sites were open, and it does not | Restoring would delete the orders taken since. Mend the fault and release again |

Never use the `Down` of a migration on a host: it drops columns and tables with their data.
