# Module: Studio

> **Project:** `Orak.Modules.Studio` · **Schema:** `studio` · **Enabled when:** `Tenant.Vertical = Studio`. Decision: [ADR-0023](../02-architecture/adr/ADR-0023-studio-vertical-and-private-films.md). Entities: [DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md) §3.9. Acceptance criteria: `F-STU-*` in [FEATURES.md](../07-project-management/FEATURES.md). First customer: a photography and film studio.

## 1. Scope

| Capability | Implementation |
|---|---|
| Presentation | `Offering` (services), `PortfolioItem` with `PortfolioImage`, `Testimonial`, `CommonQuestion`, `TeamMember`, `StudioSettings` |
| Films | `Film`: a file on our server or the player of a video service |
| Requests | `StudioRequest`, `StudioRequestEvent`: status, person in charge, follow-up day, notes, Excel file |
| Samples for one customer | `ViewingLink`, `ViewingLinkFilm`: end, code by SMS, number over the film, count of views |
| Automation system | `IAutomationSystem`, `AutomationWorker`; address of the booking site: `BookingAddressWorker` (§6) |

Not part of it: booking (a button leads to the studio's booking site), contracts, invoices, delivery of finished albums, payment.

## 2. Public routes

| Route | Page |
|---|---|
| `/` | Picture, showreel, services, chosen works, private samples, figures, testimonials, questions, call to action. A part without content is left out |
| `/services`, `/services/{slug}` | Services; one with its text, price text, works |
| `/portfolio?service=&page=`, `/portfolio/{slug}` | Works, 12 a page, by service; one with its pictures (large view with keyboard) and its public film |
| `/about`, `/contact` | Text, figures, team; ways of contact and address |
| `/request`, `/request/sent` | The form (§4) and its tracking code |
| `/v/{token}`, `/v/{token}/{filmId}` | Private samples (§5); never cached or indexed |
| `/film/{id}`, `/v/{token}/film/{id}` | Files of films, in ranges |

Paths of the panel are below `/studio`. Other verticals answer 404 to all of them, and a studio answers 404 to those of a shop (`VerticalCatalog`).

## 3. Look and content

Own style sheet `studio.css` on the tokens of the design system: warm paper by day, a dark room by night, brass (`#87581a`) as first colour until the studio chooses its own, corners of a viewfinder as the one ornament. The logo stands on a white plate where the ground is dark.

- An offering, a work or a film that is published needs what the site shows of it: a published work needs a picture, a film of the home page or of a work has to be public and then cannot be made private.
- Order is chosen by the staff (up and down). `PriceText` is only a text.
- Structured data: `ProfessionalService` on the home page, `FAQPage` with the questions; services and works are in the sitemap.

- **Button «ثبت نوبت»** (F-STU-08): in the header, also on a phone, in the opening of the home page, in the menu of a phone, in the closing call and in the footer. It opens the studio's booking site in the same tab and is then the main button; the one for samples stays beside it. Without an address, or with one on the site's own domain, there is no button. Where the address comes from: §6.

## 4. Requests

**Form:** what is asked for (`Samples` or `Consultation`), service, name, mobile; optionally date of the event, city, message. Signed form token, honeypot, origin check. The same form sent twice makes one request. Limits: 3 a day per mobile, 20 a day per address, 100 an hour per studio, 5 posts a minute per address. The requests of one studio are counted one after the other, so that many at the same moment do not pass.

**By the staff:** a request by phone, in person or from a social network starts `InProgress` with the person who entered it.

| From | To |
|---|---|
| `New` | `InProgress`, `Won`, `Lost`, `Spam` |
| `InProgress`, `SamplesSent` | the other open or ended ones, except `New` |
| `Won`, `Lost` | `InProgress`, by the owner only |
| `Spam` | `New`, by the owner only |

`SamplesSent` is reached only by making a link. An ended request has no follow-up day. Assigning tells the person by SMS (not if they assigned it to themselves). The owner alone deletes a request, with its links and its messages, also those not sent yet. Every step is a `StudioRequestEvent`.

Correcting the mobile number of a request ends its links, also expired ones: they are bound to the old one. A message with a link that was not sent yet is taken back.

Every change, also one of a link only, moves the version of the request: what was seen before a colleague's change is refused.

## 5. Films and private links

**File:** MP4 with H.264 (and AAC), checked by its content; at most `Studio:MaxFilmMegabytes`. Stored as `{Storage:Root}/{TenantId}/films/{id}.mp4`, never below a public folder. Without a film that uses it a file goes after 24 hours (`FilmCleanupWorker`, hourly). An upload is refused when the space of the studio is used up, or when less than `Studio:MinFreeDiskGigabytes` would stay free on the disk.

**Player of a service:** its address or its embed code is pasted; only `https` and hosts of `Studio:EmbedHosts` (default `negavid.com`). `{mobile}` in the address is replaced by the number of the customer. How Negavid takes that number, and its upload from our panel, are **not tested** (F-STU-07).

**Making a link:** 1 to 20 films, 1 to 90 days (first value: `StudioSettings.LinkDays`, 7), a message, SMS or not. It can be extended (from now) and revoked. The panel shows how often it was opened and which film was watched how often.

**Opening it:**
1. The page shows the last four digits of the number and a button that sends a code (6 digits, 2 minutes, 5 attempts; limits as for buyers, [SECURITY.md](../02-architecture/SECURITY.md) §2a, §6).
2. The right code gives a signed cookie `orak.viewing` (path of the link, `HttpOnly`, ends with the link).
3. List of the films, then one page for each. The number moves over the picture in three places, in full screen too. Our player has no download and no picture in picture; if the marks are taken away the film stops.
4. A link that ended or was revoked says so (410) and offers to ask again. An unknown one is 404.

A private film is only given to a request that a browser makes for a `<video>`; the address typed into the browser, a script or another browser gets 404. **What this cannot do:** stop a recording of the screen or a determined expert. The number on the picture is what holds people back.

**Showing the code on the page** (`StudioSettings.ShowsViewingCode`) works only outside Production and only with the fake gateway or the sandbox, the same rule as for buyers ([SECURITY.md](../02-architecture/SECURITY.md) §2a). With it the address of a link alone opens the films.

## 6. Automation system

Off until the server knows `Studio:AutomationAddress` **and** the owner entered a key and switched it on. The key is stored encrypted and never shown again.

`POST {AutomationAddress}/api/site/leads`, headers `x-api-key` and `Idempotency-Key` (= `id`), JSON:

| Field | |
|---|---|
| `id` | Guid, never changes |
| `referenceCode` | `ST-yyMMdd-XXXX` |
| `kind`, `source` | names of `StudioRequestKind`, `StudioRequestSource` |
| `fullName`, `mobile` | `09…` |
| `service`, `eventDate`, `city`, `message` | texts, may be null; `eventDate` is what the person typed |
| `createdAt` | UTC, ISO 8601 |

Any 2xx means "taken"; `data.id` or `id` of the answer is kept as its number there. Otherwise it is tried again after 1, 5 and 30 minutes, 2, 8 and 24 hours, then marked `Failed`; the staff can send it again.

What the receiver has to do: treat the same `id` as one request, answer a failure with a real status and never with 2xx, and accept the key of that studio only.

The receiver of the first customer is built in their management system (repository NextManageStudio, `Features/Site/Leads`): a request becomes a customer, unless one has the mobile already, and a follow-up of that day with a person in charge; `data.id` is the number of the follow-up. It answers 400 to bad data, 403 to a wrong or guessable key (the old keys there follow from the domain, so the studio needs a new random one), 409 when no active staff member is left and 429 over its limit. It works once that system has been released with it.

**Address of the booking site.** `GET {AutomationAddress}/api/site/booking-address` with the same `x-api-key`, every 10 minutes for each studio with a key and at once after a new key was saved; whether requests are sent there does not matter.

| Answer | Effect |
|---|---|
| 200, `data.url` an `https` address | The button goes there |
| 200, `data.url` null | No button: the studio has no booking site or closed it |
| anything else, or none | What was known stays |

The answer is kept in `StudioSettings` (`IsBookingFromSystem`, `SystemBookingAddress`), so the button works while that system is away. From the first answer on it counts instead of the address the owner typed (`BookingAddress`), which is only for a studio without the connection; another key, or none, forgets it. In NextManageStudio it is `Tenant.BookingUrl`; `Tenant.WebsiteUrl` there is the studio's own website.

## 7. Server settings (section `Studio`)

| Setting | App | Default |
|---|---|---|
| `Studio:MaxFilmMegabytes` | CMS | 500 |
| `Studio:MaxFilmStorageGigabytes` | CMS | 20, per studio |
| `Studio:MinFreeDiskGigabytes` | CMS | 5; an upload that would leave less is refused. 0 switches it off |
| `Studio:EmbedHosts:0…` | both | `negavid.com` with its subdomains |
| `Studio:AutomationAddress` | CMS | none: off. `https` and a slash at the end, otherwise the panel does not start |

`Storage:Root` has to have room for the films, and its backup too. An upload arrives through the circuit in small pieces, so the limits of IIS for a request do not apply.

## 8. SMS texts

Templates in the Kavenegar panel, tokens as in [SHOP.md](SHOP.md) §10; the code of a link uses `orak-login-code` from there.

| Template | Sent when | Text |
|---|---|---|
| `orak-studio-request` | new request, to the numbers of the settings; without data of the customer | `درخواست جدید در %token10` ⏎ `کد پیگیری: %token` |
| `orak-studio-received` | new request from the site, to the customer | `%token10` ⏎ `درخواست شما ثبت شد و به‌زودی با شما تماس می‌گیریم.` ⏎ `کد پیگیری: %token` |
| `orak-studio-link` | link made with SMS, to the customer | `%token10` ⏎ `نمونه‌فیلم‌های شما آماده است:` ⏎ `%token2` ⏎ `کد پیگیری: %token` |
| `orak-studio-assigned` | request given to a person, to that person | `%token10` ⏎ `پیگیری یک درخواست به شما سپرده شد.` ⏎ `کد پیگیری: %token` |

The link needs an active primary domain.
