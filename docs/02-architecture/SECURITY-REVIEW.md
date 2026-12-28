# Security Review, 2026-12-23

> Asked for by the product owner (F-OPS-09): look for the security holes of both apps, write them down, fix them one by one. How the protection works as a whole is in [SECURITY.md](SECURITY.md); this file has only what was found. A new finding gets the next id. The details of a hole that is still open do not belong here, because this repository is public.

**Looked at:** every page, handler and endpoint of both apps, sign-in and sessions of staff and buyers, permissions, tenant isolation, checkout and payment, uploads and files, HTML and CSP, the scripts in the browser, the log, exports, secrets in the whole git history, the packages (`dotnet list package --vulnerable`: none), the workflows and the deployment scripts. **Not looked at:** the server itself (Windows, IIS, SQL Server, FTP) and the real gateway and SMS provider.

**Result:** no way was found to see or change the data of another tenant, buyer or order, to pay less than the price, or to get into the panel without a password. What was found makes attacks on the availability of a site harder, or protects somebody who uses a bad network.

## Found and fixed

| Id | Risk | Finding | Fix |
|---|---|---|---|
| SR-01 | High | Plain HTTP was answered like HTTPS, if the server is bound to it. On a bad network somebody could read a password, a code or an address on the way | `Security:RequireHttps`: 301 to HTTPS, 308 for a form; `/health` and `/.well-known/acme-challenge` go on. **Off until it is set**, because an app that does not see the HTTPS of its proxy would redirect for ever. In Production a warning is logged while it is off |
| SR-02 | High | Unpaid orders kept their stock for 30 minutes, as many as somebody liked. One script could keep a shop sold out for nothing | At most 3 unpaid orders for a mobile number and 10 for an address at a time (`RateLimits:UnpaidOrdersPerMobile`, `UnpaidOrdersPerIp`) |
| SR-03 | Medium | Whoever knew the mobile number of an owner could keep the account locked with five wrong passwords every 15 minutes, for ever | A browser in which the user has signed in before still has five attempts of its own while the account is locked (SECURITY §2) |
| SR-04 | Medium | Limits and `IpHash` counted a full IPv6 address. Every IPv6 line has 2^64 of them, so no limit held for it | An IPv6 client is its /64 network, in all limits and in `IpHash` |
| SR-05 | Medium | Anybody could open circuits of the panel without signing in. Each takes memory of the server for minutes | Everything under `/_blazor` answers 401 without a session |
| SR-06 | Medium | Anybody could post bodies of up to 30 MB again and again | 256 KB for the public app, 4 MB for the CMS; more gets 413. A broken body is no longer logged as an error of ours |
| SR-07 | Medium | `/health/ready` had no limit, and each call opened the database and, in the CMS, wrote a file | One answer is kept for 5 seconds, and only one check runs at a time |
| SR-08 | Low | The way back from the gateway asked the gateway at each request, so a stranger could use up what it allows us, with an own unpaid order | 20 requests a minute for one address, counted apart from the checkout |
| SR-09 | Low | One log file a day without an end: a flood of requests could fill the disk, which stops the database too | A new file at 100 MB, at most 60 files and 30 days for each app |
| SR-10 | Low | A return with the same line twice was compared twice with all that is left, so more came back than was sold. Only staff could do it | The second one is refused |
| SR-11 | Low | Noting a result for an unclear payment and an answer of the gateway at the same moment could end in a deadlock | The order is locked before the payment, as everywhere |
| SR-12 | Low | A very large page number in the report of the stock gave an error page. Only staff could do it | Such a page is empty |
| SR-13 | Low | The CSP of the public site named no rule for plug-ins | `object-src 'none'` |
| SR-14 | Low | The token of the CI workflow had the default rights of the repository | Read only |
| SR-15 | Medium | Site of a studio: a private link that had expired before the mobile number of the customer was corrected could be extended, and then opened with the wrong number. A message with a link that was still waiting went to that number too | Correcting the number ends every link and takes back such a message |
| SR-16 | Medium | Site of a studio: films uploaded at the same moment passed the space of the studio, and no upload looked at the disk, which other sites and the database share | Counted one after the other; at least 5 GB stay free (`Studio:MinFreeDiskGigabytes`) |
| SR-17 | Low | Site of a studio: requests sent at the same moment passed the limits of the form, and each sends an SMS | Counted one after the other |
| SR-18 | Low | Site of a studio: the messages of a deleted request stayed with the mobile number for up to 90 days, and waiting ones were still sent | They are deleted with it |
| SR-19 | Low | Reviews of buyers: a text could hold hundreds of empty lines (with a space in each), characters that nobody sees, or marks stacked over the lines beside them. A name of such characters looked empty, also to the staff who decides about it | `ReviewRules.Clean` takes them away before they are stored, for the text, the name and the answer of the shop. What Persian and emojis need stays |
| SR-20 | Low | A form that cannot be read (for example with a NUL character) ended in an error page and an error in the log, on every page of the public app that takes one | `SameOriginAttribute` answers 400 before the page is asked |

SR-15 to SR-18 were found on 2026-12-24 in the second review, of the code written after the first one (studio, kinds of sites, the fixes above). No defect was found in the fixes SR-01 to SR-09.

SR-19 and SR-20 were found on 2026-12-28, in the reviews of buyers (F-SHP-67 to F-SHP-69), before they were released. Tried without success: scripts in the text, the name and the answer (page, structured data, panel), the review of an order of somebody else or of another shop, fields that the form does not have (status, number), a form from another site, bodies of 3 and 30 MB, many forms in a short time (5 a minute for an address), an address of another site after the sign-in, publishing a text that was changed meanwhile, and the panel without the permission.

## Known and accepted

| Subject | Why it stays, and what would change it |
|---|---|
| One order can take all the stock of a colour for 30 minutes | A real buyer may want all of it. Staff can cancel an unpaid order |
| The link of an order opens it for ever, with name and address | The buyer needs it without signing in. Its key cannot be guessed, and it is in no log. Could be closed some months after the delivery: decision of the product owner |
| A copied session cookie of the panel works after signing out, until it ends or the password changes | The session is in the cookie, not on the server. The cookie cannot be read by a script |
| No second factor for the SuperAdmin | Post-MVP. Until then `Security:SuperAdminAddresses` belongs into every production environment |
| Messages with codes cost money, and the limit is per hour only for a whole shop | A limit for the day would also shut out real buyers during an attack. Decision of the product owner |
| No `form-action` in the CSP of the public site | It would block the way from the checkout to the gateway (SECURITY §5) |
| Two changes of a primary domain at the same moment: one ends in an error | The unique index holds, nothing is damaged, only the SuperAdmin can do it |
| Limits and codes are counted in the memory of one process | Enough for one server; a restart begins again at zero |
| A review belongs to a mobile number, and the number of an order without signing in is not proven. Whoever orders for the number of somebody else, and receives it, can review in their place | It costs a real order, the shop reads every review first, and the review of the other order is neither shown nor changed. Proving the number would end buying as a guest |
| Staff can make an order in the shop and review it | The shop decides about its reviews anyway. The order and the approval are in the audit log |

## Left for the server

Part of the go-live checklist ([DEPLOYMENT.md](../06-development/DEPLOYMENT.md) §11): `RequireHttps` on, an encrypted upload, an FTP account and a database login with no more rights than they need, no access to SQL Server from outside.
