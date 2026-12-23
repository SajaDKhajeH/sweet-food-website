# CMS UX

> **Owner of:** CMS information architecture, key flows, and editor behaviour. Visual rules: [DESIGN-SYSTEM.md](DESIGN-SYSTEM.md). Block specifics: [BLOCK-SYSTEM.md](BLOCK-SYSTEM.md). Permissions: [SECURITY.md](../02-architecture/SECURITY.md) §3. Known design problems: [CMS-UX-REVIEW.md](../07-project-management/CMS-UX-REVIEW.md).

## 1. Principles

Persian-first, mobile-usable (≥ 360 px), few clicks to publish, no jargon (say "صفحه", "محصول", "دوره", not "entity"), safe by default (confirmations on destructive actions, drafts never go live accidentally), obvious empty states with a next action.

## 2. Navigation (tenant CMS at `cms.{platform-domain}/`)

| Section | Route | Roles | Visibility |
|---|---|---|---|
| Dashboard | `/` | staff | all: new submissions count, unpublished drafts, subscription banner, quick actions |
| Pages | `/pages`, `/pages/{id}/edit` | staff | all |
| Products & categories | `/bakery/products`, `/bakery/categories` | staff | Bakery |
| Branches & hours | `/bakery/branches` | staff | Bakery |
| Instructor profile | `/cooking/instructor` | staff | CookingTeacher |
| Courses & categories | `/cooking/courses`, `/cooking/categories` | staff | CookingTeacher |
| Orders | `/shop/orders`, `/shop/orders/{id}`, `/shop/orders/{id}/slip` | staff | Shop |
| Shop products & categories | `/shop/products`, `/shop/categories` | staff | Shop |
| Shop pages | `/shop/pages` | staff | Shop |
| Shipping, shop settings | `/shop/shipping`, `/shop/settings` | owner | Shop |
| Requests (inbox) | `/requests`, `/requests/{id}` | staff | all (filters by type) |
| Media library | `/media` | staff | all |
| Menus | `/menus` | staff | all |
| Appearance (theme, tokens, logo) | `/appearance` | owner | all |
| Site settings (business info, SEO defaults, social) | `/settings` | owner | all |
| Domains | `/domains` | owner | all |
| Users ("کارمندان") | `/users`, `/users/new` | owner | all |
| Subscription | `/subscription` | owner | all |
| Activity log (post-MVP) | `/activity` | owner | all |
| Account (profile, password) | `/account` | every signed-in user | all, and the platform area; an icon in the top bar |
| Change temporary password | `/account/change-password` | any user with a temporary password | not in the menu; the only page such a user can open |

**Super Admin** (`/platform/...`): Tenants (list/create/detail/suspend), Plans, Subscriptions & payments, Domain certificate activation (F-DOM-06), Audit log, System status. Post-MVP: support access, cross-tenant domains overview. Visually distinct (colored top bar "مدیریت پلتفرم"). Built so far: tenants (`/platform`, `/platform/tenants/new`, `/platform/tenants/{id}`) and the audit log (`/platform/audit`); the menu shows only what exists.

Menu items for modules not enabled by `Vertical` are not rendered ([ADR-0006](../02-architecture/adr/ADR-0006-one-vertical-per-tenant.md)).

## 3. Key flows

### 3.1 Tenant provisioning (Super Admin)
Form: business name, slug (live availability + reserved check, preview of `{slug}.{platform-domain}`), vertical, owner name + mobile, plan. Submit → provisioning transaction ([MULTITENANCY.md](../02-architecture/MULTITENANCY.md) §8) → result screen shows owner login URL and **one-time temporary password** (copy button). Tenant remains `PendingSetup` until "Activate" is pressed. As built (F-PLT-04): no plan field, because there is only `Trial` (F-SUB-01, Q-01); the form warns that only the Shop vertical is complete. The name of a tenant can be changed; it is for the platform's lists, the site shows `SiteSettings.BusinessName`.

The page of a tenant shows its addresses, its owner with mobile and last login, and its status. Suspending, archiving and reactivating ask for a reason; the first two also for a confirmation.

### 3.1a Forgot password
Login page has a "فراموشی رمز عبور" link → enter mobile → "اگر این شماره ثبت شده باشد، کد ارسال شد" → enter 6-digit code (2-minute countdown, resend after countdown) → set new password → back to login. Rules: [SECURITY.md](../02-architecture/SECURITY.md) §2.

### 3.2 First-time owner experience
Login → forced password change (temporary password, new password, new password again; a logout button; no other navigation) → dashboard with a **setup checklist** (business info, logo, theme colors, contact info, first products/courses, review home page, publish, connect domain). Checklist items are derived from data, not stored flags. Built so far, for the Shop vertical and its owner only: published product, active shipping method, the pages `terms` and `returns`, merchant code, online ordering; the list disappears when all are done. A `PendingSetup` tenant gets a notice that visitors see "coming soon". The start page of the Super Admin is the list of tenants.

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
List with search, status filter, category filter, drag-sort or sort order field, bulk archive. Edit form with tabs: Basic · Details · Images (media picker, reorder, set cover) · SEO. Course form adds **Curriculum** tab (sections with nested items, reorder). Slug auto-generated from title (editable; uniqueness checked live).

### 3.5 Media library
Grid + list toggle, drag-and-drop/multi-upload with per-file progress and errors (type/size), search by name/alt, edit alt text (required prompt for content images), "used in" panel, delete blocked if used with the list of usages. Picker dialog reuses the same component. Shows quota usage bar.

As built (F-MED-03, 04, 06): `Components/Shared/MediaBrowser.razor` is both the page and the inside of `MediaPicker`. Files are sent one after the other; after 30 in a minute (SECURITY §6) the upload pauses and goes on by itself. An image without a description is marked; it needs one only before it goes into a text. A click opens the image with its description, its uses and the deletion. The picker stays open during an upload, because the form behind it shares the database context. Instead of a quota bar the number of images and the space they take are shown, until there are limits (F-MED-07, Q-01).

### 3.6 Requests inbox
List: unread dot, reference code, type chip, name, mobile (tap-to-call link `tel:`), related item (product/course), submitted date (Jalali + relative), status chip. Filters: status, type, date range, search by name/mobile/code. Detail: all fields (type-specific labeled rows), status stepper with actions (`شروع بررسی`, `تماس گرفته شد`, `تکمیل`, `لغو`, `اسپم`), notes timeline, copy/WhatsApp/Telegram deep-link buttons. Opening marks `IsRead`. New-request badge in nav; SMS (and optional email) notification per [ADR-0013](../02-architecture/adr/ADR-0013-sms-notifications-and-otp.md).

### 3.7 Domains
Add custom domain → shows required DNS records (TXT verification + A/CNAME target, values from config) with copy buttons and plain-language steps → "Check now" + auto polling status chips (`PendingVerification → Verified → ProvisioningCertificate → Active`) → set primary → shows redirect behaviour. Details: [DOMAIN-MANAGEMENT.md](../04-modules/DOMAIN-MANAGEMENT.md).

### 3.8 Appearance
Pick theme (cards with previews), edit tokens (color pickers with contrast feedback, font select, radius), upload logo/favicon, header/footer variant. Live preview before saving; "Reset to theme defaults".

## 4. Standard UX behaviours

- Every list: loading skeleton, empty state, error state with retry, pagination (25/page).
- Validation messages in Persian next to fields; server errors (`Error.Code`) map to message keys.
- Unsaved-changes guard on navigation.
- Subscription banners: `PastDue` (warning), `Expired` (read-only notice; publish/create buttons disabled with tooltip) per [BUSINESS-MODEL.md](../01-product/BUSINESS-MODEL.md).
- Support access banner (post-MVP; Super Admin inside a tenant): persistent red bar with "خروج از حالت پشتیبانی".
- Keyboard shortcuts: not in MVP.
- All times shown Jalali; "relative time" for < 7 days.

## 5. Rich text editor

Tiptap (MIT) wrapped in `RichTextEditor` Blazor component via JS interop; RTL default; toolbar: heading (h2/h3), bold, italic, underline, lists, link, blockquote, image (media picker), clear formatting; output HTML sanitized server-side ([SECURITY.md](../02-architecture/SECURITY.md) §4). Pasted content is stripped to allowed tags. Decided at F-CNT-06: Tiptap works inside Blazor and needs no `contenteditable` fallback.

As built: `Components/Shared/RichTextEditor.razor`. The text stays in the browser until the form calls `ReadAsync` on saving; the service that stores it checks `RichText.MaxLength` (50,000 characters of HTML) and calls `RichText.Sanitize`. The script `wwwroot/js/rich-text-editor.js` is a committed bundle: `npm ci && npm run build` in `tools/rich-text-editor` makes it anew, and nothing else in the solution needs Node. The image button opens the media picker and inserts the size `md` with the description of the image at that moment; the editor drops images from anywhere else, as the sanitizer does. Tables are allowed by the sanitizer but not offered by the editor, which drops them when it opens such a text.
