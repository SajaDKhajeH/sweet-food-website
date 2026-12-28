# Security

> **Owner of:** authentication, authorization matrix, input/output security, third-party resource policy, secrets, pre-launch checklist. Tenant isolation: [MULTITENANCY.md](MULTITENANCY.md). Roles/entities: [DOMAIN-MODEL.md](DOMAIN-MODEL.md).

## 1. Threat model (summary)

| Threat | Primary mitigations |
|---|---|
| Cross-tenant data access (IDOR, filter bypass) | 3-layer isolation, 404-on-foreign-id, isolation test suite |
| Account takeover (CMS) | Strong password policy, lockout, rate limiting, secure cookies, audit, (2FA post-MVP) |
| XSS via tenant content | Block props validated + encoded by default; rich text sanitized on save; strict CSP; CMS on a different host from tenant sites |
| Malicious upload | Magic-byte + decode validation, re-encode, size limits, no execution, no user-supplied paths |
| Spam/abuse on public forms | Honeypot, timing check, rate limits, hashed IP, spam status |
| Host header attacks / cache poisoning | Resolve only known hosts, trust forwarded headers only from proxy, cache key includes host |
| Subdomain/custom-domain takeover | DNS TXT verification, re-verification, domain release on tenant archive |
| Certificate abuse (on-demand TLS) | "ask" endpoint allows only verified hosts ([ADR-0010](adr/ADR-0010-custom-domain-tls-via-reverse-proxy.md)) |
| Privilege escalation | Server-side policy checks in services; role changes audited; last-owner protection |
| SSRF | No server-side fetch of user-provided URLs in MVP (DNS verification uses fixed resolver queries only) |
| Data loss | Backups, soft delete for media, audit log |

## 2. Authentication

- ASP.NET Core Identity, cookie authentication, **CMS host only** ([ADR-0004](adr/ADR-0004-separate-cms-and-public-hosts.md)).
- Username = mobile number `09xxxxxxxxx` (A-06). Passwords: min 10 chars, max 128 chars, no composition rules beyond a deny-list of common passwords (top-N list bundled) and not equal to mobile/name; stored with Identity's default PBKDF2 hasher (iteration count raised to current OWASP guidance).
  - Hashing: PBKDF2-HMAC-SHA512 with **220,000 iterations**, checked against the OWASP Password Storage Cheat Sheet on 2026-12-12.
  - Deny-list: the entries of 10+ characters of `Pwdb_top-100000.txt` from [SecLists](https://github.com/danielmiessler/SecLists) (MIT, commit `91d7294`), matched ignoring case and after converting Persian/Arabic digits. The notice sits next to the list in `Orak.Modules.Identity/Resources`.
  - "Equal to mobile" covers every accepted spelling of the number (`+98`, `0098`, no leading zero, Persian digits, separators); "equal to name" compares with the display name after Persian normalization, ignoring case.
  - A password is hashed exactly as typed (no digit or letter normalization), so login must pass the input through unchanged as well.
- Lockout: 5 failed attempts → 15 min lock (per user), plus IP rate limit on `/account/login` (10/min, §6).
  - "5 failed attempts" means wrong passwords since the last successful login, with no time window. A locked account gets the same message as any other failure and its password is not verified; attempts made while it is locked do not extend the lock. A login after the lock has ended works as usual.
  - Attempts sent at the same moment are each counted. All of them that started before the lock are still verified, so a burst can test more than 5 passwords; the rate limit bounds it. Only wrong passwords count: a right password sent several times at once signs in every time. A login is completed by one conditional write that records it and resets the count only if the account is still active and no lock has been set since it was read; the cookie is issued after that write and the audit entry have committed. Otherwise it is refused as `locked_out` or `inactive`, also for a right password that was in flight when the account was locked or deactivated.
  - Remaining limits: a lock committed after that write does not end the session just issued; a deactivation ends it at the next session check. A password changed while a login is being checked does not stop that login; its session ends at the next session check.
  - A wrong current password on the change page of a temporary password counts towards the same 5, and locks the account in the same way. While the account is locked the page verifies nothing and answers as for a wrong password.
  - A wrong password rewrites the whole account row. Any other change to an account must therefore change its `ConcurrencyStamp`, as `UserManager` does, or a wrong password sent at the same moment can silently undo it (deactivation does so, F-IDN-07).
  - A lock must not let strangers shut a user out. After a sign-in the browser keeps the cookie `__Host-orak.device` (`KnownDevices`; encrypted, 180 days, up to five users of one computer). While an account is locked, a browser that knows it has five attempts of its own in 15 minutes; its wrong ones do not extend the lock. The cookie allows these attempts and nothing else: without the password it opens nothing.
  - Known limits: in a browser that never signed in, anyone who knows a mobile number can keep that account locked, and there is no unlock tool but a password reset; a lock does not end sessions that are already open.
- Everything under `/_blazor` answers 401 without a session (`CircuitGate`), so a stranger cannot open circuits. A tab whose session has ended and whose connection is lost asks to be loaded again, and that leads to the login.
- Cookie: name `__Host-orak.auth`, `Secure`, `HttpOnly`, `SameSite=Lax`, sliding 8 h, absolute 14 days; persistent with "remember me", otherwise session cookie. Security-stamp validation every 5 minutes (also re-checks tenant `Status`, `User.IsActive`).
  - A session goes on only while its security stamp is current, the user is active, its `tenant_id` claim equals `Users.TenantId` and, for anyone but a `SuperAdmin`, that tenant exists and is `PendingSetup` or `Active`; `Suspended` and `Archived` end it. A refusal is logged at Warning with the user id and the reason. Cookie requests (within 5 minutes of a change), the password change (at once) and Blazor circuits all ask the same check.
  - A Blazor circuit is checked when it opens, on every new connection and, when the browser sends something 5 minutes or more after the last check, before that is processed. A refused circuit processes nothing more and is sent to the login page. A circuit also ends 14 days after sign-in. One that reconnects as another user, or as nobody, ends at the first thing the browser sends afterwards: the new connection's principal is not known yet while the connection itself is checked.
  - Lifetimes: every session ends after 8 h without a request, and 14 days after sign-in however active it is. "Remember me" only makes the cookie persistent, so that it survives closing the browser within those limits. Name and flags are the same in every environment.
  - Remaining limits of circuits: they are checked only when the browser sends something, so what is already on screen stays there. The 8 h limit does not apply to them. Logout does not change the security stamp, so a circuit open in another tab survives it until it has reconnected and the browser sends something. A change of role reaches an open circuit only when the page is loaded again.
  - A user of a suspended or archived tenant cannot sign in (F-PLT-05). The answer is the one of every failed login; the audit reason is `tenant_status`, recorded only after a right password.
  - A user with a tenant role whose account has no `TenantId`, or whose tenant has no row (both invalid data), can also sign in and gets up to 5 minutes of pages with no tenant context. This fails closed: tenant reads match nothing and tenant writes throw. A circuit refuses such a user as it opens.
  - The CMS antiforgery cookie is `__Host-orak.antiforgery` with the same flags. `Secure` is set whatever scheme the request arrived with.
- Login (`/account/login`, static SSR) and logout (`POST /account/logout`, antiforgery-checked; there is no GET logout). Every failed login gives the same message. `returnUrl` wins over the role's start page (`/platform` for `SuperAdmin`, otherwise `/`), except that a `returnUrl` of `/`, with or without a query or fragment, means the start page. A server request for a page whose policy the signed-in user does not pass, such as `/platform` without the `SuperAdmin` role, gets 404 and is logged at Warning (user id and path). Its text is the same as for a page that does not exist (`NotFoundPageMiddleware`). A `SuperAdmin` who asks for `/` is sent to `/platform`. When the Blazor circuit reaches such a page without a server request, the app shows its access-denied message instead, and nothing is logged.
  - The login inputs are capped at 32 (mobile) and 128 (password) characters, in the form and again on the server. Longer input gets the same message, is audited with the reason `input_too_long` and no account, and is neither looked up nor hashed.
  - Each attempt that reaches the login service is audited (`User.LoginSucceeded`, `User.LoginFailed` with the reason `unknown_account`, `wrong_password`, `inactive`, `tenant_status` or `locked_out`), never with the mobile or password, and with the `IpHash` of the client (§8); failures are also logged at Warning. The attempt that locks an account is audited as `wrong_password` and additionally logged as "Account locked"; later ones are `locked_out`. Requests refused by the rate limit are only logged, without the address.
  - The client address and scheme come from `X-Forwarded-For` and `X-Forwarded-Proto` only when the request arrives from an address listed in `TrustedProxies`, and only the last hop is taken. With an empty list the headers are ignored. `X-Forwarded-Host` is never used. Both apps do this.
- Password reset: **self-service via SMS OTP** at `/account/forgot-password` ([ADR-0013](adr/ADR-0013-sms-notifications-and-otp.md), [ADR-0018](adr/ADR-0018-reset-codes-in-memory.md)), for owners and editors: 6-digit random code, valid 2 min, max 5 attempts per code, max 3 sends per mobile per 15 min and 10 per day, and 10 per client address per hour, identical response whether or not the mobile exists. Codes are never logged or stored in clear text.
  - A code goes only to an account that could sign in: active, its tenant neither suspended nor archived, and not a SuperAdmin. This is decided after the answer has been sent, so neither the page nor its timing tells.
  - A right code gives 10 minutes to choose the password. It is refused if the account was deactivated, its tenant closed or its security stamp changed since the code was sent. The new password meets the rules above; setting it ends a lockout, a temporary password and all sessions, and is audited as `User.PasswordRecovered`. It signs nobody in.
  - The Kavenegar template is `orak-reset-code`, with the text `کد بازیابی گذرواژه پنل ORAK: %token` ⏎ `این کد را به کسی ندهید.`
  - Remaining limits: whoever controls the SIM card controls the account. Anyone can use up the 3 codes of a number they know, and so keep its owner from a reset for as long as they go on.
- A `TenantOwner` resets the password of an editor under `/users` (F-IDN-07), the operator that of an owner with `reset-owner-password` or on the page of the tenant (F-PLT-11): a temporary password, shown once. The page can reset only an owner of that tenant, never a SuperAdmin.
- The same page changes the mobile of an owner (F-PLT-16), which always comes with a new temporary password: the old number and password no longer open the account, its sessions end and a code sent to the old number is refused. For an archived tenant it can also free the number: the account stays without a mobile and inactive, so that nobody can sign in to it, until it is given a new one. Audited as `User.MobileChanged` and `User.MobileFreed`, without the numbers.
- A `SuperAdmin` gets no code by SMS (decided by the product owner on 2026-12-23): a SIM card is easier to lose than the server, and this account reaches every tenant. The page answers as for an unknown number. The operator runs `reset-superadmin-password` on the server, which prints a temporary password once.
- Users of a tenant (F-IDN-07): the owner adds, deactivates and reactivates `TenantEditor`s. An owner's account cannot be changed there, so the last one cannot be lost; a user of another tenant is "not found". Deactivating changes the security stamp. A mobile has one account on the whole platform, so an owner who adds a number learns whether it is taken.
- Own account (`/account`, F-IDN-08): every signed-in user changes their display name and, with the current password, their password. The rules, the lockout count and the renewal of the session are those of the temporary password below.
- First login with temporary password forces password change (`MustChangePassword`, F-IDN-04).
  - While the flag is set, the session carries a claim, added wherever the principal is built, also when the security stamp is revalidated. The CMS then allows only `/account/change-password`, `POST /account/logout`, `/health/*` and static assets. Any other GET or HEAD is redirected to the change page; any other method, and everything under `/_blazor`, gets 403, so that no circuit starts. An endpoint is closed unless it is marked as allowed.
  - The change asks for the temporary password again, and a new one that meets the rules above and differs from it. It is refused to a session whose security stamp is out of date (such as a second session on the temporary password) and to a deactivated user. The password, the flag and the audit entry (`User.PasswordChanged`) are written together. The security stamp changes, which ends other sessions at their next check; the current one is renewed and keeps its sign-in time, so the 14-day limit does not start again.
  - Whoever sets the flag must also change the security stamp. A session already open then ends at its next session check, and the user signs in again with the temporary password.
  - Temporary passwords are generated (14 characters, about 69 bits), shown once by the command that creates them, and stored only as a hash. `reset-owner-password` and `reset-superadmin-password` also end a lockout and, through the security stamp, the open sessions; both are audited as `User.PasswordReset`.
- OTP login and 2FA: post-MVP.
- Super Admin accounts: created only by seeding CLI (`create-superadmin`; the password is prompted for or read from standard input, never a command-line argument); an optional address list per environment, `Security:SuperAdminAddresses` (F-PLT-02): from any other address a SuperAdmin gets 404 for everything but login, logout, the forgotten password and the change of a temporary one, circuits included. A circuit that is open already is checked when it connects, not after that. The list follows the account, not the path.

## 2a. Sign-in of buyers (Shop, public host)

[ADR-0019](adr/ADR-0019-buyer-sign-in.md), F-SHP-19. Separate from everything in §2: own tables, own cookies, no role.

- Mobile number, then a 6-digit random code: 2 minutes, 5 attempts, a new one ends the old one. In memory as a keyed hash; never in the database, the outbox or the log. The answer is the same for every number, because the first right code makes the account.
- An open sign-in belongs to the browser (`orak.login`, session cookie, 256-bit id) and to the tenant; it ends 15 minutes after the last code.
- Session: `orak.buyer`, 256-bit token, 90 days from the sign-in, stored as SHA-256. Signing out deletes it on the server, on this device or on all of them. Both cookies: `HttpOnly`, `SameSite=Lax`, `Path=/`, no `Domain`; over HTTPS `Secure` and named `__Host-…`. Over plain HTTP (development) browsers refuse that prefix.
- Orders, addresses and favourites are always queried together with the buyer; those of somebody else are "not found".
- **Favourites** ([ADR-0030](adr/ADR-0030-favourites-of-visitors.md)). `orak.favorites` has ids of products and nothing else: `HttpOnly`, `SameSite=Lax`, `Path=/favorites`, 180 days, removed when its list has moved to an account. The visitor can write anything into it; what is not a product of this shop is ignored. `orak.favorites-count` has a number or `new`, can be read by scripts and decides only whether a page asks. Because of its path the first one has no `__Host-` prefix, so another host of the same domain could plant one: it would add products of this shop to a list, again after they were taken away, and nothing more. What somebody kept as a guest goes to whoever signs in next in the same browser.
- After the sign-in the buyer goes to the account or, with `?checkout=true`, to the checkout, or with `?review={slug}` to the review of that product. The slug is escaped into one segment of a path of this site; no address is taken from the request, so there is no open redirect.
- **Showing the code on the page** (`ShopSettings.ShowsLoginCode`) lets anybody in as anybody. It works only outside Production **and** with the fake gateway or the sandbox (`LoginCodeDelivery.CanBeShown`), checked at every use and not only when it is saved. Codes that are shown are not counted (§6). A session that was opened with a shown code (`BuyerSession.IsByShownCode`) counts only while codes are shown, so none of them is left when the site goes live.
- Where no code could arrive (fake SMS provider without a file, code not shown) there is no link and the pages are 404.
- Known limits: whoever holds the SIM card holds the account, also after the carrier has given the number to someone else; anyone can use up the codes of a number they know, and buying as a guest still works then.

## 2b. Private films of a studio (public host)

[ADR-0023](adr/ADR-0023-studio-vertical-and-private-films.md), F-STU-05. Not a sign-in: nothing but the films of one link is opened.

- The address holds a 128-bit token and shows only the last four digits of the number. It is masked in the log like the link of an order.
- The code is made, kept and limited like that of a buyer (§2a), with a count of its own.
- Cookie `orak.viewing`: signed and encrypted, bound to tenant and link, `HttpOnly`, `SameSite=Lax`, `Path` of the link, no `Domain`, over HTTPS `Secure` and `__Secure-…`; it ends with the link. Each request looks the link up again, so revoking works at once.
- Files of films are never below a public folder. A private one is answered only to a browser that asks for a `<video>`, never cached, never as a download.
- A film of a video service needs `frame-src` for the hosts of `Studio:EmbedHosts`; only the pages with such a film get it.
- Known limits: a recording of the screen, and an expert who reads the pieces of the film with the own cookie. The number over the picture is in the page, not in the file.

## 3. Authorization

Policy-based, enforced **in services** (UI hiding is cosmetic). Policy names: `RequireSuperAdmin` (`SuperAdmin` only), `RequireTenantOwner` (`TenantOwner` only), `RequireTenantStaff` (`TenantOwner` or `TenantEditor`). A `SuperAdmin` does not pass the two tenant policies.

| Capability | `Permission` | SuperAdmin | TenantOwner | TenantEditor |
|---|---|:-:|:-:|:-:|
| Manage tenants, plans, subscriptions, platform audit | `ManagePlatform` | ✔ | – | – |
| Enter tenant via support access (audited; post-MVP, F-PLT-06) | `EnterTenantSupport` | ✔ | – | – |
| Manage users of own tenant | `ManageTenantUsers` | – | ✔ | – |
| Site settings | `EditSiteSettings` | – | ✔ | – |
| Theme | `EditTheme` | – | ✔ | – |
| Menus | `EditMenus` | – | ✔ | ✔ |
| Domains (add/verify/primary) | `ManageDomains` | – | ✔ | – |
| View subscription/billing | `ViewSubscription` | – | ✔ | – |
| Pages: create/edit draft | `EditPages` | – | ✔ | ✔ |
| Pages: publish/unpublish | `PublishPages` | – | ✔ | ✔ |
| Pages: delete | `DeletePages` | – | ✔ | – |
| Media: upload, edit, delete (note 1) | `EditMedia` | – | ✔ | ✔ |
| Products / courses / categories / branches / instructor / services, works, films, testimonials, questions and team of a studio: create/edit; numbers of the length guide | `EditCatalog` | – | ✔ | ✔ |
| Products / courses / categories / branches / instructor / services, works, films, testimonials, questions and team of a studio: delete | `DeleteCatalog` | – | ✔ | – |
| Shop: settings, gateway credentials, online ordering, shipping methods | `EditShopSettings` | – | ✔ | – |
| Shop: discounts and codes, create, change, end | `EditDiscounts` | – | ✔ | – |
| Studio: home page, texts, booking address, private links, automation key | `EditStudioSettings` | – | ✔ | – |
| Shop orders: view, change status; stages and photos of the sewing | `HandleOrders` | – | ✔ | ✔ |
| Shop reviews: publish, refuse, answer | `ModerateReviews` | – | ✔ | ✔ |
| Shop orders: cancel, record a refund | `CancelOrders` | – | ✔ | – |
| Shop reports with money: sales, payments, best sellers, places, unfinished orders, buyers, the value of the stock | `ViewSalesReports` | – | ✔ | – |
| Shop buyers: list and purchases of one buyer | `ViewBuyers` | – | ✔ | – |
| Shop: download Excel files | `ExportData` | – | ✔ | – |
| Shop: change many prices at once | `ChangeManyPrices` | – | ✔ | – |
| Submissions, requests of a studio: view, change status, notes, private links | `HandleSubmissions` | – | ✔ | ✔ |
| Submissions, requests of a studio: delete | `DeleteSubmissions` | – | ✔ | – |
| Submissions, requests of a studio: reopen terminal states | `ReopenSubmissions` | – | ✔ | – |
| View own-tenant audit log (F-PLT-10) | `ViewTenantAuditLog` | – | ✔ | – |

Note 1: a media asset that is in use cannot be deleted. That is a rule about the data, not the role, and belongs to F-MED-06.

The matrix is encoded once, in `src/Orak.SharedKernel/Authorization/Permissions.cs` (permission → policy → roles); tests compare it with this table row by row, so a change to one requires the same change to the other. The rows marked post-MVP have no behaviour yet.

- **Services** call `IPermissionGuard.Require(Permission)` before anything else and return its failure (`identity.access.denied`). A refusal is logged at Warning with the user id and the permission. Without a signed-in user, as on the public host, everything is refused.
- **Pages** carry the policy: `[Authorize(Policy = Policies.…)]`. The account pages do not: login and the forgotten password are anonymous, the temporary-password page and `/account` are open to any signed-in user. The policies are registered on the CMS host only, from the same map. They check the role, not the tenant: without a tenant context tenant data stays closed by itself (§2).

## 4. Input and output safety

- All input: server-side validation (DataAnnotations + service rules), length limits, normalization (Persian digits → ASCII, `ي/ك` → `ی/ک`, trimmed, NFC).
- Output: Razor encodes by default; never use `Html.Raw` except for sanitized rich text via a single `SafeHtml` helper. JSON-LD generated with `System.Text.Json` and `</script>`-safe encoding.
- **Rich text** (`DescriptionHtml`, `BiographyHtml`, RichText block): sanitized on write by an allow-list (p, br, strong, em, u, ul, ol, li, h2–h4, a[href,rel,target], blockquote, img[media only], table basic). `a[href]` limited to `http(s)`, `tel`, `mailto`. External links get `rel="nofollow noopener noreferrer"`. No inline styles, scripts, iframes, forms.
- **CSRF:** CMS (Blazor + account endpoints) uses ASP.NET antiforgery. The forms of visitors are anonymous, so classic CSRF has no victim session; they are protected by (a) `Origin`/`Referer` must match the request host, (b) a signed, short-lived **form token** (tenant id + form type + issued-at, Data Protection–signed) fetched by the page's small JS from `GET /forms/token` (`Cache-Control: no-store`) — this also provides the minimum-fill-time check (≥ 3 s) — and (c) honeypot + rate limits. Pages stay fully cacheable. Without JS the form shows a "please enable JavaScript" note (accepted trade-off, revisit at F-FRM-03). The cart (Shop) changes nothing but a `SameSite=Lax` cookie of the buyer, so it has (a) only: `SameOriginAttribute`, 403 when neither `Origin` nor `Referer` names the request host. The checkout has (a) and (b), with the token in the page itself because the page is `no-store` (F-SHP-06). The forms of a buyer's account do have a session behind them: (a) on each of them, sign-in and sign-out included, and the `SameSite=Lax` cookie is not sent with a foreign POST.
- **SQL injection:** EF Core parameterization only; raw SQL allowed only via `FromSqlInterpolated`/parameters and reviewed.
- **Open redirect:** `returnUrl` must be local.
- **Uploads:** see [ADR-0009](adr/ADR-0009-media-storage-behind-abstraction.md); allowed MIME JPEG/PNG/WebP; size ≤ 10 MB (A-13); the type is decided by content and proven by a full decode; every stored file is encoded anew, so metadata and anything appended to the image are dropped ([ADR-0016](adr/ADR-0016-image-processing.md)); cap of 64 million pixels (8000×8000 or as many in another shape) and 16,383 on a side, read from the header to prevent decompression bombs; per-user upload rate limit.

## 5. HTTP security headers and policies

Public and CMS: `Strict-Transport-Security` (1 year, includeSubDomains once all hosts HTTPS), `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`, `Permissions-Policy` (deny camera/mic/geolocation), `X-Frame-Options: DENY` (CMS) / CSP `frame-ancestors 'none'` (both; preview embedded only in CMS via `frame-ancestors https://cms.{platform-domain}` on `/__preview`).
**CSP (public):** `default-src 'self'; img-src 'self' data:; style-src 'self'; script-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'` — no inline scripts or styles; theme tokens are emitted as a `<link>` to a per-tenant CSS endpoint (`/theme.css?v={hash}`) rather than inline `<style>`. Nonces are used only if unavoidable. One exception: pages of a shop with a trust badge add `https://trustseal.enamad.ir` to `img-src` ([SHOP.md](../04-modules/SHOP.md) §7).
**CSP (CMS):** `default-src 'self'; script-src 'self'; connect-src 'self' wss://cms.{platform-domain}`; MudBlazor may require `style-src 'self' 'unsafe-inline'` — accepted for the CMS only (authenticated, no tenant-authored markup rendered unsanitized), documented as an accepted risk.
CORS: disabled (same-origin only).

As built by F-PUB-01: the public headers are set on every response, error pages included; `Strict-Transport-Security` only over HTTPS and still without `includeSubDomains`. The public CSP has no `form-action` on purpose: browsers apply it to redirects after a form post too, so it would block the way from checkout to the payment gateway. The CMS headers are built with F-OPS-05: also on every response, with `style-src 'unsafe-inline'` for MudBlazor, `form-action 'self'`, and `X-Robots-Tag: noindex`; `connect-src` is left to `default-src 'self'`, which covers the WebSocket of the same host.

**HTTPS only:** with `Security:RequireHttps` both apps lead plain HTTP to HTTPS (301, or 308 for a form), except `/health` and `/.well-known/acme-challenge`. It is off by default, because an app that does not see the HTTPS of its proxy would redirect for ever: check first that an answer over HTTPS carries `Strict-Transport-Security`.

**Size of a request:** 256 KB for the public app, 4 MB for the CMS (images arrive in small pieces through the circuit); more gets 413.

## 6. Rate limiting (ASP.NET Core `RateLimiter`)

| Endpoint | Limit (default, configurable) |
|---|---|
| `POST /forms/*` | 5/min per IP per tenant, 100/hour per tenant |
| `/account/login` | 10/min per IP (CMS) |
| `/account/forgot-password` | 10/min per IP (its own budget, with the setting of the login page); sending a code: 3 per mobile per 15 min and 10 per day, 10/hour per IP |
| `/checkout` (POST, Shop) and payment retry | 20/min per IP (many buyers share one at their carrier) |
| `/checkout/return` (GET and POST, Shop) | the same number, counted apart, because each request may ask the gateway |
| Unpaid orders that hold stock (Shop) | 3 per mobile and 10 per IP at a time (`RateLimits:UnpaidOrdersPerMobile`, `UnpaidOrdersPerIp`), counted in the database |
| Discount code of a cart (Shop) | 20 tries/min per IP (`RateLimits:CodePerMinutePerIp`); counted where the code is looked up. The code that a cart has is in a signed cookie and is not counted again |
| `/account/*` (POST, Shop, public host) | 20/min per IP; sending a code: 3 per mobile per 15 min and 10 per day, 60/hour per IP (many buyers share one at their carrier), 300/hour per tenant |
| `/request` (POST, Studio) | 5/min per IP; 100/hour per tenant; 3 a day per mobile and 20 a day per IP, counted in the database |
| Code of a private link (Studio) | the numbers of `/account/*`, counted apart |
| `/film/*`, `/v/…/film/*` (Studio) | the budget of `/media/*` |
| `/order/…/photo/*` (Shop) | the budget of `/media/*` |
| `/media/*` | generous (CDN-like), per-IP 600/min |
| Upload (CMS) | 30/min per user; counted in the media service, because an upload arrives through the circuit |
| Everything else public | 300/min per IP |

Built so far: `/account/login` (F-IDN-03), `/account/forgot-password` (F-IDN-09, the codes counted in the service, in memory), the CMS upload (F-MED-02, in memory, per CMS process), `/media/*` and "everything else public" (F-PUB-06, in memory, before the tenant is looked up), the POST of `/checkout` (F-SHP-06), the discount codes (F-SHP-47, in memory) and the POST of a buyer's `/account` (F-SHP-19, the codes counted in the service, in memory); the others arrive with their features. `/health/ready` has no limit, but its answer is kept for 5 seconds. On the public host `/health` and the files shipped with the app (CSS, scripts, fonts) are not limited. Mobile carriers put many visitors behind one address: if real visitors get 429, raise `RateLimits:DefaultPerMinutePerIp`. For the login page it is a fixed one-minute window. Every request to the page counts, the GET that shows the form as well as the POST, so one client address gets about five sign-ins a minute. An IPv6 client is its /64 network here and in `IpHash`, because one line has all addresses of such a network. A refused request gets 429 with a Persian page and `Retry-After`; it reaches neither the login service nor the audit log.

## 7. Third-party resources policy

- Public pages and CMS load **no** resources from foreign hosts: fonts (Vazirmatn), icons (self-hosted SVG sprite), JS, CSS are served from the app origin. CSP enforces this.
- No Google Analytics/Tag Manager/reCAPTCHA/Maps/Fonts. Analytics are post-MVP (candidate: self-hosted Matomo/Umami).
- Outbound services (SMTP, SMS, later payment) are server-side only, configured per environment, behind interfaces (`IEmailSender`, `ISmsSender`, `IPaymentGateway`).
- **SnappPay and Digipay** ([ADR-0028](adr/ADR-0028-instalment-gateways.md)) get the mobile number of the buyer, the names, categories and prices of the goods and our reference of the payment, only when the buyer chose one of them; the page says so beside the choice. Name and address are not sent. The card gateway gets none of it.
- **`POST /checkout/return/{reference}`** is the only form of another site that is accepted, because their pages send the buyer back with one. It has no session and changes nothing but the stored return of an unpaid payment; whether money moved is asked from server to server.
- One exception for Studio tenants: the player of a video service in a frame (§2b, `Studio:EmbedHosts`).
- One exception for Shop tenants with an e-Namad id: the badge image host is added to `img-src` ([SHOP.md](../04-modules/SHOP.md) §7). Payment pages are reached by redirect, never embedded.

## 8. Secrets and configuration

- No secrets in the repository. Dev: .NET user-secrets. Staging/Prod: environment variables or a file-based secret store readable only by the service account.
- Secrets: DB connection string, SMTP credentials, IP-hash salt, SMS provider API key, the connection string of Redis when it has a password. Gateway credentials of Shop tenants (the merchant code, and four codes each for SnappPay and Digipay, every one with a key of its own) are not configuration: they are stored per tenant in the database, encrypted with Data Protection ([ADR-0015](adr/ADR-0015-shop-vertical-and-online-payment.md)); if the key ring is lost, owners enter them again. Rotation procedure documented in DEPLOYMENT.md.
- Data Protection keys are in the database. On Windows they are encrypted with DPAPI for the machine, so a copy of the database alone does not open the merchant codes. Keys that were made before this change stay as they were until they are replaced (90 days), and old backups keep them. On another server the keys cannot be read: everybody signs in again and each owner enters the merchant code again.
- `IP hash` = `HMACSHA256(salt, ip)` as hex, truncated to 32 characters (IPv4-mapped IPv6 addresses are hashed as IPv4, other IPv6 addresses as their /64 network); salt rotated yearly (rate limiting uses raw IP in memory only). The salt (`Security:IpHashSalt`, at least 16 characters) is required: outside Development the apps do not start without it. In Development each process generates its own when none is set, so hashes differ between runs and between the two apps.

## 9. Privacy and PII

PII held: tenant users (mobile, name), visitor submissions (name, mobile, optional email, message), orders and buyers of shops (name, mobile, postal address, measures of the body, photos of a fitting: private images, [ADR-0027](adr/ADR-0027-private-images.md)), hashed IPs. Collected only for service delivery. Mobile numbers masked in logs (`0912***4567`). Retention/deletion: Q-15, Q-19. Privacy policy/terms: Q-08. Tenants are the "owners" of their visitors' data; the platform is the processor — wording is a legal task.

## 10. Audit and monitoring

`AuditLog` events listed in DOMAIN-MODEL; security events (failed logins, lockouts, forbidden attempts, `TenantIsolationException`) logged at Warning/Error with alerting for isolation exceptions ([DEPLOYMENT.md](../06-development/DEPLOYMENT.md) §Monitoring).

What a search for holes found and what is accepted: [SECURITY-REVIEW.md](SECURITY-REVIEW.md).

## 11. Pre-launch checklist

- [ ] Tenant isolation suite green; manual attempt of IDOR on every CMS page/endpoint family.
- [ ] Authorization matrix tests green.
- [ ] CSP/headers verified (securityheaders-style scan) on public + CMS.
- [ ] Upload fuzz tests (polyglot, huge dimensions, wrong extension).
- [ ] Rich text XSS payload corpus passes sanitizer tests.
- [ ] Rate limits verified under load.
- [ ] Super Admin area restricted (IP allow-list or equivalent) and seeded password changed.
- [ ] Dependency vulnerability scan (`dotnet list package --vulnerable`) clean of High/Critical.
- [ ] Backups restore rehearsal done; secrets rotated from dev values.
- [ ] Shop: tampered amount, forged return URL, repeated callback, another tenant's payment reference and two buyers for the last stock all tested; one real low-value payment made and refunded.
- [ ] Custom-domain flow tested against takeover scenarios (unverified domain never serves; archived tenant's domain freed).
