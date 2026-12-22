# Target Market: Iran

> Facts below are product *implications* the team must design for. Market-size and competitor claims are intentionally not stated — they have not been researched and must not be invented. Business decisions still open are tracked in [PRODUCT.md](PRODUCT.md#assumptions-and-open-questions).

## 1. Customer segments (MVP)

| Segment | Typical need | Tenant `Vertical` |
|---|---|---|
| Bakeries and pastry/cake shops (one or a few branches) | Show products, hours, locations; take custom cake and order requests by phone follow-up | `Bakery` |
| Cooking teachers / small cooking schools | Present instructor, show courses and curriculum, collect registration requests | `CookingTeacher` |

Both are small businesses that today rely on Instagram/Telegram/Eitaa and word of mouth; a website adds searchability (Google/other search engines), credibility and a structured way to receive requests. Whether that is a sufficient value proposition is a business validation task, not assumed here.

## 2. Technical and cultural implications

| Topic | Design response | Reference |
|---|---|---|
| Language/script | Persian, RTL, ZWNJ-aware text, Persian/Arabic digit normalization, `ی/ک` normalization | [ADR-0007](../02-architecture/adr/ADR-0007-persian-rtl-first.md) |
| Calendar | Jalali display and input; week starts Saturday; weekend Friday (Thursday half-day varies by business → per-day hours) | ADR-0007, [BAKERY.md](../04-modules/BAKERY.md) |
| Phone numbers | `09xxxxxxxxx` mobile validation; landlines with area code stored as text | DOMAIN-MODEL |
| Currency | Rial/Toman ambiguity → prices are free text typed by the tenant (A-07); Shop stores Rial and shows Toman | [DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md) |
| Third-party services | Assume Google services (Fonts, Analytics, reCAPTCHA, Maps), many foreign CDNs and some push services are unreliable/blocked → **self-host everything**, no foreign runtime dependency in public pages | [SECURITY.md](../02-architecture/SECURITY.md) §Third-party resources |
| Payments | Only local licensed gateways are usable; visitors pay online only in the Shop vertical, through the tenant's own gateway contract (ADR-0015); subscription billing manual first | Q-09, A-10 |
| SMS | Local SMS providers are the norm for OTP/notifications; owners react to SMS, rarely to email → SMS owner notifications and OTP password reset are in MVP; provider not selected | [ADR-0013](../02-architecture/adr/ADR-0013-sms-notifications-and-otp.md), Q-10 |
| Maps | Neshan/Balad rather than Google Maps; MVP is link-out only | Q-12 |
| Messengers | Instagram, Telegram, WhatsApp, Eitaa, Rubika, Bale links as social/contact options | Q-20 |
| Network quality | Mobile-first, small payloads, WebP, aggressive caching, resilient forms (retry, clear errors), offline page | [SEO-PWA.md](../04-modules/SEO-PWA.md) |
| Hosting | Shared infrastructure, probably domestic data centers; foreign cloud services may be unavailable | Q-05 |
| Domains | `.ir` domains require IRNIC DNS conventions; TXT verification and ACME may behave differently → validate early | [DOMAIN-MANAGEMENT.md](../04-modules/DOMAIN-MANAGEMENT.md) |
| Trust signals | e-Namad and similar trust badges may matter to tenants → a footer "trust badge" HTML slot is a **post-MVP** question | Q-08 |
| Legal | Privacy/terms/content obligations are the owner's decision | Q-08 |
| SEO | Persian search behaviours; Unicode URLs; Persian `lang`/`hreflang` not needed (single language) | SEO-PWA |

## 3. User literacy assumptions

- Tenant owners are non-technical; many will manage the CMS from a phone → the CMS must be usable at ≥ 360 px width ([CMS-UX.md](../03-design/CMS-UX.md)).
- Onboarding is assisted initially (A-08): Super Admin creates the tenant from a vertical template with starter content so the site looks finished on day one.
