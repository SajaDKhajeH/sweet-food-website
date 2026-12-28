# CMS UX

> **Owner of:** CMS information architecture, key flows, and editor behaviour. Visual rules: [DESIGN-SYSTEM.md](DESIGN-SYSTEM.md). Block specifics: [BLOCK-SYSTEM.md](BLOCK-SYSTEM.md). Permissions: [SECURITY.md](../02-architecture/SECURITY.md) §3. Known design problems: [CMS-UX-REVIEW.md](../07-project-management/CMS-UX-REVIEW.md).

## 1. Principles

Persian-first, mobile-usable (≥ 360 px), few clicks to publish, no jargon (say "صفحه", "محصول", "دوره", not "entity"), safe by default (confirmations on destructive actions, drafts never go live accidentally), obvious empty states with a next action.

## 2. Navigation (tenant CMS at `cms.{platform-domain}/`)

| Section | Route | Roles | Visibility |
|---|---|---|---|
| Dashboard | `/` | staff | all: new submissions count, unpublished drafts, subscription banner, quick actions. As built for the Shop: orders to prepare, being prepared, refunds due and sold out products, each a link to its list; the latest orders; "new product" and "view site" |
| Pages | `/pages`, `/pages/{id}/edit` | staff | all |
| Products & categories | `/bakery/products`, `/bakery/categories` | staff | Bakery |
| Branches & hours | `/bakery/branches` | staff | Bakery |
| Instructor profile | `/cooking/instructor` | staff | CookingTeacher |
| Courses & categories | `/cooking/courses`, `/cooking/categories` | staff | CookingTeacher |
| Orders | `/shop/orders`, `/shop/orders/{id}`, `/shop/orders/{id}/slip`, `/shop/orders/new`, `/shop/orders/slips`, `/shop/orders/tracking` | staff | Shop |
| Returns of an order | `/shop/orders/{id}/return` | owner | Shop |
| Reports | `/shop/reports`, `/shop/reports/stock`, `/turn`, `/speed` (staff); `/sales`, `/payments`, `/products`, `/unfinished`, `/places`, `/buyers`, `/discounts` (owner) | staff / owner | Shop |
| Buyers | `/shop/buyers`, `/shop/buyers/{orderId}` | owner | Shop |
| Discounts ([DISCOUNTS.md](DISCOUNTS.md)) | `/shop/discounts`, `/shop/discounts/new`, `/shop/discounts/new/{kind}`, `/shop/discounts/{id}` | owner | Shop |
| Reviews ([REVIEWS.md](REVIEWS.md)) | `/shop/reviews` | staff | Shop |
| Changing many prices | `/shop/products/prices` | owner | Shop |
| Announcement | `/announcement` | staff | all |
| Shop products & categories | `/shop/products`, `/shop/categories` | staff | Shop |
| Numbers of the length guide | `/shop/length-guide` | staff | Shop |
| Shop pages | `/shop/pages` | staff | Shop |
| Shipping, shop settings | `/shop/shipping`, `/shop/settings` | owner | Shop |
| Requests (inbox) | `/requests`, `/requests/{id}` | staff | all (filters by type) |
| Media library | `/media` | staff | all |
| Menus | `/menus` | staff | all |
| Appearance (theme, tokens, logo) | `/appearance` | owner | all |
| Site settings (business info, SEO defaults, social networks and their icons) | `/settings` | owner | all |
| Domains | `/domains` | owner | all |
| Users ("کارمندان") | `/users`, `/users/new` | owner | all |
| Subscription | `/subscription` | owner | all |
| Activity log | `/users/activity` | owner | all |
| Help ([PANEL-HELP-PLAN](../07-project-management/PANEL-HELP-PLAN.md)) | `/help`, `/help/{slug}` | staff | all; the topics follow the permission and the vertical |
| Account (profile, password) | `/account` | every signed-in user | all, and the platform area; an icon in the top bar |
| Change temporary password | `/account/change-password` | any user with a temporary password | not in the menu; the only page such a user can open |

**Super Admin** (`/platform/...`): Tenants (list/create/detail/suspend), Plans, Subscriptions & payments, Domain certificate activation (F-DOM-06), Audit log, System status. Post-MVP: support access, cross-tenant domains overview. Visually distinct (colored top bar "مدیریت پلتفرم"). Built so far: tenants (`/platform`, `/platform/tenants/new`, `/platform/tenants/{id}`) the health of the shops (`/platform/health`), the audit log (`/platform/audit`) and the settings of the platform (`/platform/settings`: the last line of every site, and where tenants ask for support); the menu shows only what exists.

The menu has groups: "فروش" (orders, with the number that wait for the shop), "محصول" (products, categories, images), "سایت" (pages, site settings) and "مدیریت" (shipping, shop settings, users). The top bar shows the name of the shop, a link to its site, the help button (§3.9) and the menu of the user (name, role, account, logout). A page that does not exist, one of another tenant and one the user may not see give the same page "این صفحه پیدا نشد", with status 404 and a way back.

Menu items for modules not enabled by `Vertical` are not rendered ([ADR-0006](../02-architecture/adr/ADR-0006-one-vertical-per-tenant.md)).

## 3. Key flows

### 3.1 Tenant provisioning (Super Admin)
Form: business name, slug (live availability + reserved check, preview of `{slug}.{platform-domain}`), vertical, owner name + mobile, plan. Submit → provisioning transaction ([MULTITENANCY.md](../02-architecture/MULTITENANCY.md) §8) → result screen shows owner login URL and **one-time temporary password** (copy button). Tenant remains `PendingSetup` until "Activate" is pressed. As built (F-PLT-04): no plan field, because there is only `Trial` (F-SUB-01, Q-01); the kind of the site is two questions (F-PLT-15, F-PLT-17): "is it a shop?", yes at first, and for a shop "what does it sell?": fabric at first, clothing or other goods; for a site that is no shop, a list of the kinds that are finished (so far the studio). A line below says what the choice means, and that it cannot be changed later. The name of a tenant can be changed; it is for the platform's lists, the site shows `SiteSettings.BusinessName`.

The page of a tenant shows its addresses, its owner with mobile and last login, and its status. Each action opens a dialog of its own that asks for the reason; archiving stands apart at the end of the page. Until the site is activated its address can be changed there; the mobile of the owner can be changed at any time, and freed once the site is archived (F-PLT-16). An address is a link only while the site can answer, with a line below it that DNS and the certificate are not checked. The field for the address asks for one word and shows the full address it leads to, because people typed a domain. The audit log shows one sentence for each entry, with the name or code of the thing where the entry has it.

### 3.1a Forgot password
Login page has a "فراموشی رمز عبور" link → enter mobile → "اگر این شماره ثبت شده باشد، کد ارسال شد" → enter 6-digit code (2-minute countdown, resend after countdown) → set new password → back to login. Rules: [SECURITY.md](../02-architecture/SECURITY.md) §2.

### 3.2 First-time owner experience
Login → forced password change (temporary password, new password, new password again; a logout button; no other navigation) → dashboard with a **setup checklist** (business info, logo, theme colors, contact info, first products/courses, review home page, publish, connect domain). Checklist items are derived from data, not stored flags. Built so far, for the Shop vertical and its owner only, in this order: contact data, mobile for notifications, published category, published product, active shipping method, the pages `terms` and `returns` (one step), merchant code, online ordering; the logo is optional and does not count. The first step that is open stands above the others in a card with one sentence, "شروع" and "چطور؟", which opens its help (F-CNT-21). Each step links to the field or page itself, and the list gives way to "ready to sell" with the suggestion of a trial purchase until the first order. A `PendingSetup` tenant gets a notice that visitors see "coming soon". The start page of the Super Admin is the list of tenants.

### 3.3 Page editing
Page list (title, status chip `پیش‌نویس/منتشر شده/لغو انتشار`, "unpublished changes" dot, updated at). Editor layout:
- **Mobile:** single column; sections/blocks as collapsible cards; top bar `Save state` · `Preview` · `Publish`.
- **Desktop:** left = block outline (reorder via drag handle **and** up/down buttons for accessibility), center = block property form, right (collapsible) = live preview iframe (device toggles).
- "Add block" opens a categorized picker (only blocks allowed for the vertical) with a small thumbnail + description.
- Per-block: duplicate, delete (undo snackbar, 10 s), hide (soft toggle `hidden` prop).
- Autosave to Draft ~15 s after change (A-14) with visible state ("ذخیره شد ۱۰:۲۴"); Publish disabled while validation errors exist; errors shown inline on the block and summarized in a panel.
- SEO tab: title, description, OG image, canonical (advanced), noindex; character counters; SERP preview.
- History drawer: list of versions with date/user; "restore as draft".
- Conflict handling per [BLOCK-SYSTEM.md](BLOCK-SYSTEM.md) §5.

### 3.4 Catalog items (products/courses)
List with search, status filter, category filter, drag-sort or sort order field, bulk archive. Edit form with tabs: Basic · Details · Images (media picker, reorder, set cover) · SEO. As built for the Shop: one page with an index of its sections instead of tabs, so that no error hides behind a closed tab; each colour is a row that opens; "publish" and "save draft" are two buttons, and the message after saving says whether visitors see it. Course form adds **Curriculum** tab (sections with nested items, reorder). Slug auto-generated from title (editable; uniqueness checked live).

### 3.5 Media library
Grid + list toggle, drag-and-drop/multi-upload with per-file progress and errors (type/size), search by name/alt, edit alt text (required prompt for content images), "used in" panel, delete blocked if used with the list of usages. Picker dialog reuses the same component. Shows quota usage bar.

As built (F-MED-03, 04, 06): `Components/Shared/MediaBrowser.razor` is both the page and the inside of `MediaPicker`. Files are sent one after the other; after 30 in a minute (SECURITY §6) the upload pauses and goes on by itself. An image without a description is marked; it needs one only before it goes into a text. A click opens the image with its description, its uses and the deletion. The picker stays open during an upload, because the form behind it shares the database context. Instead of a quota bar the number of images and the space they take are shown, until there are limits (F-MED-07, Q-01).

### 3.6 Requests inbox
List: unread dot, reference code, type chip, name, mobile (tap-to-call link `tel:`), related item (product/course), submitted date (Jalali + relative), status chip. Filters: status, type, date range, search by name/mobile/code. Detail: all fields (type-specific labeled rows), status stepper with actions (`شروع بررسی`, `تماس گرفته شد`, `تکمیل`, `لغو`, `اسپم`), notes timeline, copy/WhatsApp/Telegram deep-link buttons. Opening marks `IsRead`. New-request badge in nav; SMS (and optional email) notification per [ADR-0013](../02-architecture/adr/ADR-0013-sms-notifications-and-otp.md).

### 3.7 Domains
Add custom domain → shows required DNS records (TXT verification + A/CNAME target, values from config) with copy buttons and plain-language steps → "Check now" + auto polling status chips (`PendingVerification → Verified → ProvisioningCertificate → Active`) → set primary → shows redirect behaviour. Details: [DOMAIN-MANAGEMENT.md](../04-modules/DOMAIN-MANAGEMENT.md).

### 3.8 Appearance
Pick theme (cards with previews), edit tokens (color pickers with contrast feedback, font select, radius), upload logo/favicon, header/footer variant. Live preview before saving; "Reset to theme defaults".

### 3.9 Help
The users are shop owners without knowledge of software who work on a phone (F-CNT-20). What the help says, and how it is written: [PANEL-HELP-PLAN](../07-project-management/PANEL-HELP-PLAN.md).
- **Help button:** icon and word, at the same place on every page of a tenant. It opens a sheet over the page, from below on a phone and at the side on a wider screen: what the page is for, the questions of the page, a search, all topics. A topic opens inside the sheet. The sheet never navigates, so a form keeps what was typed; the back button of a phone goes one step back in it and then closes it. Only the button that leads to the page of a topic leaves the page, and it is missing when the page is already the right one.
- **Page `/help`:** the same topics by subject, with the same search. Every topic has an address of its own, to be sent to a customer who asks.
- **Support:** the last thing in the sheet and on both pages, once the Super Admin has entered a phone number or the link of a messenger in `/platform/settings` (F-CNT-23).
- **Anywhere else:** a part of the panel can open one topic with `HelpSheet.ShowAsync(user, slug)`, as the setup steps do.
- **Files:** `src/Orak.Web.Cms/Help/Topics/{slug}.json` for a topic, `Help/index.json` for the subjects, the help of each page and the words that a search ignores. `{Cms.Form.Save}` in a text stands for the words on that button. A text about fabric has a second one, `withoutFabric`, for other shops, and where needed a third one, `forClothing` ([SHOP.md](../04-modules/SHOP.md) §1.1). **A new page of a tenant needs an entry in `index.json`**, a renamed resource or a moved page an update of the topic: the architecture tests fail otherwise. Pictures: [tools/panel-help](../../tools/panel-help/README.md).

## 4. Standard UX behaviours

- Every list: loading skeleton, empty state with the next action, error state with retry, pagination (25/page). The filter and the page number are in the address, and "back" and "save" return to the list as it was.
- Validation messages in Persian next to fields; server errors (`Error.Code`) map to message keys. All errors of a form are shown at once, with a summary at the top that links to each field; the focus goes to the first one.
- Unsaved-changes guard on navigation, also when the browser tab is closed.
- A form cannot be used before the page is connected: what is typed earlier would be lost.
- Destructive actions ask first, in a dialog whose red button names the action. What can be put back (a colour or an image of a form) is removed at once, with "undo" in the message.
- Subscription banners: `PastDue` (warning), `Expired` (read-only notice; publish/create buttons disabled with tooltip) per [BUSINESS-MODEL.md](../01-product/BUSINESS-MODEL.md).
- Support access banner (post-MVP; Super Admin inside a tenant): persistent red bar with "خروج از حالت پشتیبانی".
- Keyboard shortcuts: not in MVP.
- All times shown Jalali; "relative time" for < 7 days.

## 5. Rich text editor

Tiptap (MIT) wrapped in `RichTextEditor` Blazor component via JS interop; RTL default; toolbar: heading (h2/h3), bold, italic, underline, lists, link, blockquote, image (media picker), clear formatting; output HTML sanitized server-side ([SECURITY.md](../02-architecture/SECURITY.md) §4). Pasted content is stripped to allowed tags. Decided at F-CNT-06: Tiptap works inside Blazor and needs no `contenteditable` fallback.

As built: `Components/Shared/RichTextEditor.razor`. The text stays in the browser until the form calls `ReadAsync` on saving; the service that stores it checks `RichText.MaxLength` (50,000 characters of HTML) and calls `RichText.Sanitize`. The script `wwwroot/js/rich-text-editor.js` is a committed bundle: `npm ci && npm run build` in `tools/rich-text-editor` makes it anew, and nothing else in the solution needs Node. The image button opens the media picker and inserts the size `md` with the description of the image at that moment; the editor drops images from anywhere else, as the sanitizer does. Tables are allowed by the sanitizer but not offered by the editor, which drops them when it opens such a text.
