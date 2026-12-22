# Review Queue

> Code that deserves a second look by a stronger or more careful reviewer (for example Opus 5.6 at **high** effort) than the one who wrote it. Asked for by the product owner on 2026-12-22. The review happens when the product owner asks for it ("review the queue with high"); this file only makes sure that nothing is forgotten.

## Rules

**Always add an entry** when a change touches one of these:

- money: price, total, payment, refund
- stock
- sign-in, sessions, roles, permissions
- tenant isolation: query filters, tenant scopes, raw or cross-tenant queries
- file upload and what is served from it
- a migration that changes or removes existing data or columns
- secrets, encryption, personal data, the log
- background work and concurrency

Add one for anything else you were not sure about, and say what the doubt is: a doubt that is written down is worth more than a general "please check".

**How:** one row per subject, in the same change as the code. Extend a row that already covers the subject; if it was `Reviewed`, set it back to `Waiting` and say what changed. New ids go on from the highest one. Name files, not line numbers.

**Before sales** = `Yes`: has to be `Reviewed` before a real shop takes real money ([ROADMAP](ROADMAP.md), step S5).

**Status:** `Waiting`, or `Reviewed <date> <commit>` with the result in a few words. The reviewer reads the code as if it were wrong, tries to break it with a test, fixes what is found with a test, and then sets the status. Something that is a decision and not a defect goes to the open questions in [PRODUCT.md](../01-product/PRODUCT.md).

## Queue

Paths are below `src/`; `Shop/` is `Orak.Modules.Shop/`.

### Money and stock

| Id | Subject | Files | Why | What to check | Before sales | Status |
|---|---|---|---|---|---|---|
| RQ-01 | Verifying a payment and paying the order | `Shop/Services/PaymentService.cs`, `Shop/Domain/OrderPayment.cs`, `Orak.Web.Public/Pages/Shop/PaymentReturn.cshtml.cs` | A mistake loses money or gives goods away | Two returns at once, return and worker at once, a second payment for the same order, a payment for an expired or cancelled order, a reference of another shop. A crash after the gateway said yes and before our commit | Yes | Waiting |
| RQ-02 | Zarinpal adapter | `Shop/Payments/ZarinpalPaymentGateway.cs`, `Shop/Payments/IPaymentGateway.cs` | Written from the manual, never talked to Zarinpal | Rial against Toman, codes 100, 101 and -51, an answer that is cut off. **Doubts:** whether a page that was left alone really ends with -51, and what happens to money that is paid but verified late or never | Yes | Waiting |
| RQ-03 | Reconciliation of open payments | `Shop/Services/PaymentReconciliation.cs`, `Orak.Web.Cms/PaymentReconciliationWorker.cs`, `Orak.Web.Cms/PeriodicWorker.cs` | Decides alone, every minute, when an order dies and its stock goes back | **Doubts:** after 30 minutes a payment is `Failed` and is not asked about again, so a buyer who pays later and does not come back is not noticed. All payments are asked about one by one, so a gateway that hangs delays every shop, and asking each minute may run into Zarinpal's -12. Payments of a gateway that was switched off stay open for ever and log an error each minute | Yes | Waiting |
| RQ-04 | Checkout: price, total, one order per form | `Shop/Services/CheckoutService.cs`, `Shop/Services/CheckoutValidator.cs`, `Shop/Services/SaleQuantity.cs`, `Shop/Services/ShopCart*.cs`, `Shop/Domain/Order*.cs` | The amount that is charged is made here | Rounding of metres times price, step and minimum, a changed price between page and post, the same form sent twice, a cart made by hand. **Doubt:** price and publication are read just before the transaction, so a change in that moment is still sold the old way | Yes | Waiting |
| RQ-05 | Stock | `Shop/Services/StockReservation.cs` and its callers, `Shop/Services/ShopProductService.cs` | Selling what is not there, or losing stock | Stock is returned exactly once on expiry and cancellation; a staff member who saves a product while orders come in; a variant that was removed or switched off meanwhile | Yes | Waiting |
| RQ-06 | Orders in the panel: steps, cancellation, refund record | `Shop/Services/OrderService.cs`, `Shop/Domain/Order.cs` | Cancelling moves stock and money | Two people at once, cancelling while the payment arrives. **Doubt:** cancelling locks the order and then the payment, settling a payment the other way round, so the two can block each other; SQL Server then ends one of them. Is each of the two really repeated or reported? | Yes | Waiting |
| RQ-07 | Going live with the right gateway | `Common.Web/OrakOptionsRegistration.cs`, `Shop/ModuleRegistration.cs`, `Shop/Payments/FakePaymentGateway.cs`, `.github/workflows/deploy-stage.yml` | With the fake gateway every order is paid for nothing | It is refused only where the environment is `Production`. **Doubt:** the published `web.config` says `Staging`; a production site made from the same package would accept the fake gateway and the sandbox | Yes | Waiting |

### Access, isolation, secrets

| Id | Subject | Files | Why | What to check | Before sales | Status |
|---|---|---|---|---|---|---|
| RQ-08 | Tenant isolation | `Orak.Persistence/OrakDbContext.cs`, `Orak.Persistence/Tenancy/`, `Orak.SharedKernel/Tenancy/` | One shop must never see another | Every `BeginScope` and `IgnoreQueryFilters`, every `ExecuteUpdate`/`ExecuteDelete`: they do not pass the write guard and rely on the query filter alone. Which model is cached for whom | Yes | Waiting |
| RQ-09 | Which site a request belongs to | `Orak.Web.Public/TenantResolutionMiddleware.cs`, `Orak.Modules.Platform/Services/Domain*.cs`, `Orak.Modules.Platform/Services/PlatformHosts.cs`, `Orak.Web.Public/CanonicalAddressMiddleware.cs` | The host name chooses the tenant | Forged `Host` and forwarded headers behind IIS, cache after a domain or status changes, redirects to another host | Yes | Waiting |
| RQ-10 | Sign-in, lockout, sessions | `Orak.Modules.Identity/Services/LoginService.cs`, `OrakSignInManager.cs`, `FailedPasswordCounter.cs`, `SessionCookie.cs`, `CircuitSession.cs`, `CircuitUser.cs`; `Orak.Web.Cms/TenantCircuitHandler.cs`, `TenantContextMiddleware.cs`, `LoginRateLimit.cs` | The door of the panel | Guessing over many accounts, telling a known mobile from an unknown one, a circuit that outlives a changed role, password or tenant status. The login of a suspended or archived tenant is refused after the password was found right | Yes | Waiting |
| RQ-11 | Passwords: forced change and reset by the operator | `Orak.Modules.Identity/Services/PasswordChangeService.cs`, `OwnerPasswordReset.cs`, `TemporaryPassword.cs`; `Orak.Web.Cms/PasswordChangeGate.cs`, `Orak.Web.Cms/Cli/CliRunner.cs` | A way around the gate opens the whole panel | Every address that is open before the change; old sessions after a reset; where the temporary password is printed | Yes | Waiting |
| RQ-12 | Permissions | `Orak.Modules.Identity/Services/PermissionGuard.cs`, `Orak.SharedKernel/Authorization/`, each public method of the `*Service` classes | A forgotten check gives an editor the rights of the owner | Compare each method with [SECURITY.md](../02-architecture/SECURITY.md) §3, also those that only read | Yes | Waiting |
| RQ-13 | Merchant code and the keys that protect it | `Shop/Services/GatewayCredentials.cs`, `Shop/Services/ShopSettingsService.cs`, `Orak.Persistence/PersistenceRegistration.cs` | Secrets of the customers | **Doubt:** the Data Protection keys are stored unencrypted in the same database as the merchant codes and also sign the panel's cookies. Whoever has a backup file has all of them, and the backup is downloaded every night | Yes | Waiting |
| RQ-14 | The order page of the buyer | `Orak.Web.Public/Pages/Shop/Order.cshtml.cs`, `Shop/Services/OrderReader.cs`, `Orak.SharedKernel` `LogRedaction` | The address alone opens name, mobile and postal address | No cache, no index, no referrer. **Doubt:** our log masks the address, but the request log of IIS writes it in full | Yes | Waiting |
| RQ-15 | Forms of visitors and request limits | `Orak.Web.Public/FormTokens.cs`, `SameOriginAttribute.cs`, `CartCookie.cs`, `PublicRateLimit.cs`; `Common.Web/RateLimitExtensions.cs` | Open to everybody | Reuse of a token, a token of another shop. **Doubt:** the limit counts per address, and in Iran many mobile buyers share one; too strict a limit refuses real orders | Yes | Waiting |
| RQ-16 | Upload of images | `Orak.Modules.Media/Imaging/ImageProcessor.cs`, `Orak.Modules.Media/Services/MediaService.cs`, `Orak.Modules.Media/Storage/`, `Common.Web/MediaEndpoint.cs` | Decodes files from outside, writes to disk | Memory and time of a hostile image, several at once, paths, files left behind when saving fails, what the endpoint serves for another tenant | Yes | Waiting |
| RQ-17 | Text that is shown as HTML | `Orak.Modules.Content/Services/RichText.cs`, `Common.Web/SafeHtml.cs`, `Orak.Web.Public/StructuredData.cs`, `Orak.Web.Public/TenantStylesheet.cs`, `Orak.Web.Public/TrustBadgeAddress.cs` | Script in a page of a shop | Cleaning, `</script>` in structured data, colours in the stylesheet, what the badge adds to the CSP | Yes | Waiting |

| RQ-23 | Super Admin area | `Orak.Modules.Platform/Services/TenantManagement.cs`, `PlatformTenantQueries.cs`, `AuditLogReader.cs`; `Orak.Modules.Identity/Services/PlatformUserQueries.cs`; `Orak.Web.Cms/Components/Pages/Platform/` | The only code that takes a tenant id from its caller and reads names and mobiles of every tenant | Each public method checks `ManagePlatform` first; a tenant scope never outlives its method in a long circuit; the temporary password reaches nothing but the page. **Doubts:** two status changes at once: the last one wins. While a shop is suspended a buyer who comes back from the gateway sees the 503 page, and only the worker (RQ-03) settles the payment | No | Waiting |
| RQ-24 | Address list of the SuperAdmin | `Orak.Web.Cms/SuperAdminAddressGate.cs`, `Common.Web/OrakOptionsRegistration.cs` | A list that does not hold gives false safety, a wrong one locks the owner out | Behind IIS with `TrustedProxies`, IPv6. **Doubt:** a circuit that is already open is not checked again when only the address changes without a new connection | No | Waiting |
| RQ-25 | Password reset by SMS code | `Orak.Modules.Identity/Services/PasswordReset*.cs`, `PasswordReplacement.cs`; `Orak.Web.Cms/Components/Account/ForgotPassword.razor` | Opens an account without its password, and anyone may call it | Known and unknown numbers told apart by text or time; two forms at once; the id in the form after a right code. **Doubts:** 3 codes in 15 minutes with 5 attempts each are about 1,440 guesses a day for one number, a chance of 0.14 % a day, with up to 288 messages to its owner: is a daily limit needed? Should a SuperAdmin be able to reset by SMS at all? The limit per address counts everyone behind one mobile carrier address together | Yes | Waiting |
| RQ-26 | Staff of a tenant | `Orak.Modules.Identity/Services/TenantUserService.cs`, `Orak.Modules.Platform/Services/PlanLimits.cs` | Accounts are outside the tenant query filter: every query names the tenant itself | A query without the tenant; an owner as target; a deactivation while the editor signs in. The limit locks the accounts of the tenant with an update that changes nothing | Yes | Waiting |
| RQ-27 | Own account | `Orak.Modules.Identity/Services/AccountService.cs`, `PasswordChangeService.cs`; `Orak.Web.Cms/Components/Account/Account.razor` | Changes the password of an open session | The change of a temporary password and that of an own one cannot stand in for each other; wrong passwords count towards the lock | Yes | Waiting |
| RQ-28 | File of the fake SMS sender | `Orak.Modules.Forms/Sms/FakeSmsSender.cs`, `Common.Web/OrakOptionsRegistration.cs` | Holds codes that open accounts, in clear text | It is refused only where the environment is `Production`; same doubt as RQ-07: the published `web.config` says `Staging` | Yes | Waiting |

### Data, background work, operations

| Id | Subject | Files | Why | What to check | Before sales | Status |
|---|---|---|---|---|---|---|
| RQ-18 | Migrations | `Orak.Persistence/Migrations/`, above all `ShopOrders`, `ShopPayments`, `ShopOrderHandling`, `Outbox`, `Redirects` | Cannot be undone once there is real data | Constraints and unique indexes of orders and payments, the script on a database that holds data, the way back | Yes | Waiting |
| RQ-19 | SMS outbox | `Orak.Modules.Forms/Services/OutboxDispatcher.cs`, `Orak.Modules.Forms/Sms/KavenegarSmsSender.cs`, `Shop/Services/OrderMessages.cs` | Costs money and holds mobile numbers | **Doubts:** Kavenegar was never called for real. An answer that comes too late counts as not sent, so the buyer can get the same message twice. Sent messages keep the mobile number and are never removed | Yes | Waiting |
| RQ-20 | Scripts for the Windows host | `deploy/windows/backup.ps1`, `deploy/windows/watch.ps1`, `deploy/iis/upload-ftp.sh` | The only protection against losing the data | **Doubt:** tested with PowerShell on Linux only. The background work stops with the panel's pool, and nothing reports that it has stopped | Yes | Waiting |
| RQ-21 | New tenants and domains from the command line | `Orak.Modules.Platform/Services/TenantProvisioningService.cs`, `TenantAdministration.cs`, `Orak.Modules.Identity/Services/TenantOwnerCreator.cs` | Writes for a tenant that is not the current one | Half-made tenants when a step fails, a mobile or slug that exists already | No | Waiting |
| RQ-22 | Moved addresses | `Orak.Modules.Content/Services/Redirects.cs`, `Orak.Web.Public/MovedPageMiddleware.cs` | A loop or a wrong target hides pages from Google | Chains, a slug that is used again, encoding of Persian addresses | No | Waiting |
