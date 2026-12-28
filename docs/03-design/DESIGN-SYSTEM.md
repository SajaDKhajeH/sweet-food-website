# Design System

> **Owner of:** visual tokens, typography, themes, accessibility and RTL rules for public sites and CMS. Block behaviour: [BLOCK-SYSTEM.md](BLOCK-SYSTEM.md). CMS flows: [CMS-UX.md](CMS-UX.md).

## 1. Two surfaces, two toolkits

| Surface | Toolkit | Notes |
|---|---|---|
| **Public sites** (`Orak.Web.Public`) | Hand-written CSS (no framework), CSS custom properties, logical properties, one small JS bundle | Max performance; per-tenant theming through tokens |
| **CMS / Super Admin** (`Orak.Web.Cms`) | MudBlazor (MIT), RTL enabled, custom theme matching ORAK brand | Fixed ORAK look (not tenant-themed) |

All assets (fonts, icons, CSS, JS) are self-hosted ([SECURITY.md](../02-architecture/SECURITY.md) §7).

## 2. Design tokens (public)

Defined as CSS variables, emitted per tenant at `/theme.css?v={hash}` = theme defaults + tenant overrides from `SiteSettings.ThemeTokensJson`.

| Token | Tenant-editable | Notes |
|---|:-:|---|
| `--color-primary`, `--color-on-primary` | ✔ | Contrast validated ≥ 4.5:1 on save; if failing, `on-primary` auto-picked |
| `--color-secondary`, `--color-accent` | ✔ | |
| `--color-bg`, `--color-surface`, `--color-text`, `--color-muted` | theme-defined | Light and dark (§2.1) |
| `--font-body`, `--font-heading` | ✔ (choose from bundled list) | Bundled: Vazirmatn (default), + up to 2 more OFL Persian fonts (e.g. Shabnam, Sahel — verify licenses at F-CNT-12) |
| `--radius` (`none|sm|md|lg|pill`) | ✔ | |
| `--space-*`, `--font-size-*` (fluid scale), `--container-max` | ✖ | Theme-defined |
| Header/footer variant | ✔ (theme-provided options) | e.g. logo-center vs logo-start |
| Custom CSS / JS | ✖ (not in MVP) | |

Validation: colors `#RRGGBB`; tokens are whitelisted; values never concatenated unvalidated into CSS.

As built by F-CNT-01: only `--color-primary` can be changed, on the `/settings` page of the CMS until `/appearance` exists. `orak-base` writes it on white (links, site name) and white on it, so a colour below 4.5:1 against white is refused and `--color-on-primary` stays white. `/theme.css` is linked only by a tenant that has its own colour; its version is made of the colour itself and what it becomes in the dark.

As built by F-SHP-16: `orak-base` has `--color-good` for good news (added to the cart, paid) beside the red of errors; it is theme-defined. `button--main` is for the one thing a page is there for, `button--quiet` and `button--plain` for the rest.

As built by F-SHP-17: the tokens of `orak-base` stand at the top of its `theme.css`, and rules use them instead of numbers.

| Tokens | Values |
|---|---|
| `--space-1` … `--space-8` | 0.25, 0.5, 0.75, 1, 1.5, 2, 3, 4.5 rem |
| `--font-size-s`, `-m`, `-l`, `-xl`, `-2xl`, `-3xl` | 0.875, 1, 1.125, 1.25 rem; `h2` 1.25–1.5 rem and `h1` 1.5–2.25 rem with the width of the screen |
| `--radius`, `--radius-l` | 8 px for controls, 14 px for pictures and panels |
| `--shadow` | only for what lies over the page, such as the menu |
| `--tape`, `--tape-light`, `--tape-dark`, `--tape-ink`, `--tape-red` | the tape measure only ([METRE-PICKER.md](METRE-PICKER.md)); the same in every shop |
| `--color-sale`, `--color-on-sale`, `--color-sale-soft` | discounts only ([DISCOUNTS.md](DISCOUNTS.md)); the same in every shop |
| `--color-star` | full stars of the reviews ([REVIEWS.md](REVIEWS.md)), light and dark; the same in every shop |
| `--color-surface`, `--color-line`, `--color-error` | warm light grey for panels, its darker line, red of errors |

The colour of the tenant is checked against white only, so links on `--color-surface` are written in `--color-text`. Drawings are SVG in the partial `_Icon` and always stand beside a text or an `aria-label`.

### 2.1 Light and dark (F-CNT-24)

Public sites only; the CMS stays light.

- **Who decides:** the device of the visitor, until they press the switch (sun or moon in the header; on a phone the last line of the menu of a shop). The choice is kept in the browser (`localStorage`, key `theme`). Choosing what the device has anyway forgets the choice, so the site follows the device again.
- **How:** `theme.js` stands in the head, not deferred, and sets `data-theme="light|dark"` on `html` before anything is drawn. The server does not know the choice, so the page cache keeps one page for everybody. Without JavaScript the site is light and has no switch.
- **Colours:** `theme.css` gives every colour token a second value under `:root[data-theme="dark"]`, inside `@media screen`, because paper stays white. A rule therefore never writes a colour of its own for text, lines or backgrounds; `#ffffff` is only for what lies on a picture or in the colour of a network. What lies on `--color-primary` is `--color-on-primary`, which is dark in the dark.
- **Colour of the tenant:** the owner chooses one, checked against white. For the dark, `ThemeColor.ForDark` keeps its hue and saturation and makes it lighter until it has 4.5:1 on `--color-surface`; `/theme.css` carries both.
- **Pictures** are not changed. The logo, the trust badge and images inside texts get a white ground, because they are often drawn for white paper.
- A script that paints with the tokens (`tape.js`) reads them again on the event `themechange`.
- The pages without a tenant (unknown address, suspended, too many requests) and those of IIS are light.

## 3. Themes

- Theme = code-defined entry in `IThemeCatalog` + folder `wwwroot/themes/{themeId}/` containing `theme.css`, optional partial overrides (`Header`, `Footer` Razor partials under `Views/Themes/{themeId}`), preview thumbnail, and a **token schema** (which tokens are editable, defaults).
- Launch themes (2): `orak-base` (neutral; all verticals), `orak-bakery` (warm, imagery-forward; `Bakery`). `orak-chef` (editorial, course-oriented; `CookingTeacher`) ships with R1.1. Names provisional.
- Themes may differ in layout partials and CSS but **all blocks must render acceptably in every supported theme** (visual regression tests per block × theme, see [TESTING-STRATEGY.md](../06-development/TESTING-STRATEGY.md)).
- Switching theme keeps content; token overrides reset to the new theme's defaults after confirmation.
- Theme versioning: `Version` string appended to asset URLs for cache busting; breaking CSS changes ship as a new theme id.

## 4. Typography and RTL

- Base font-size 16 px, line-height 1.8 for Persian body text, headings 1.4. Vazirmatn WOFF2 (subset latin+arabic ranges), `font-display: swap`, preload the body weight only.
- ZWNJ (`‌`) must be preserved in inputs, slugs and output. Never strip it.
- Use logical CSS properties only; icons that imply direction (arrows, chevrons) flip via `[dir=rtl]` rules or are mirrored SVG.
- Numbers: Persian digits in UI chrome and content rendering via a `FaDigits` helper applied to dynamic numeric text (counts, dates, phone display). Phone links use ASCII digits in `href="tel:"`.
- Dates: Jalali formatted `۱۴ آذر ۱۴۰۵` through `IDateFormatter`.

## 5. Components (public CSS)

Small, documented set: `container`, `section`, `grid`, `card`, `btn` (primary/secondary/ghost), `badge`, `form-field`, `alert`, `breadcrumb`, `pagination`, `gallery`, `accordion` (native `<details>`), `nav` (CSS-only mobile menu with `<details>`/checkbox; JS-free fallback), `table`. Block renderers compose these; no per-block bespoke CSS outside the theme's `blocks.css`.

## 6. Accessibility and quality bars

- WCAG 2.1 AA target: semantic landmarks, one `h1` per page, focus-visible styles, color contrast ≥ 4.5:1, labels bound to inputs, error messages linked via `aria-describedby`, `alt` required for content images (decorative flagged), skip link, keyboard-operable menu/gallery/accordion.
- Touch targets ≥ 44 px; layout verified at 360 px width.
- Performance budgets (mobile, throttled): LCP ≤ 2.5 s, CLS ≤ 0.1, INP ≤ 200 ms, total JS ≤ 30 KB gzip, CSS ≤ 60 KB gzip, first-view images < 150 KB.
- `prefers-reduced-motion` respected; animations minimal.

## 7. CMS (MudBlazor) theme

- Persian RTL (`MudRTLProvider`), Vazirmatn, brand primary (ORAK brand color TBD with brand work — placeholder neutral indigo), light theme only in MVP.
- Density comfortable on desktop; mobile (≥ 360 px) uses bottom-sheet dialogs and a collapsible drawer.
- Standard patterns: list page = search + filters + table/cards + "New" action; form page = sticky save bar; destructive actions = confirm dialog naming the item; every async action shows a progress state and a Persian success/failure snackbar.
- Shared components in `Orak.Web.Cms/Components/Shared`; use them instead of building the same again:
  - Every page: `PageHeader` (way back, the only `h1`, state, actions), `LoadPanel` (skeleton, error with retry), `NotFoundPanel`, `EmptyState`, `StatusChip` with a `StatusTone`.
  - Lists: `ListPage` (base class, filter in the address), `ListFilter`, `SearchField`, `FilterSelect`, `Pager`, `OrderedList` (drag, and arrows for the keyboard).
  - Forms: `FormPage` or `PublishPage` (base classes), `CmsForm` (lock until connected, unsaved changes, summary of errors), `FormText`, `FormSelect`, `FormSwitch`, `ColorField`, `SeoFields`, `SaveBar` or `PublishBar`, `SectionNav`.
  - Waiting: `ActionButton`, `PageProgress`, `PageWait` (§7.1).
  - Questions and answers: `ConfirmDialog`, `ActionDialog` (a question with fields), `SavedNotice`, `UndoNotice`.
  - Media and text: `MediaPicker`, `ImageUpload`, `ImageGallery`, `RichTextEditor` (Tiptap wrapper).
  - Reports (`Components/Pages/Shop/Reports`): `ReportPage` (base class), `ReportTable`, `ReportRangeFilter`, `ReportFigure`, `ExportButton` (hidden without the permission).
  - Not built yet: `EntityPicker`, `LinkPicker`, `JalaliDatePicker`.
- State colours are in `CmsTheme`: orange = it is your turn, blue = on its way, green = done, grey = nothing to do, red = problem. An icon and a word always say the same. `CmsColorTests` checks a contrast of 4.5 for text.
- Names, addresses and notes are shown with Persian digits (`FaDigits`); codes that are copied stay Latin.

### 7.1 Waiting, in the CMS and on the public sites (F-CNT-19)

Whoever presses something sees at once that it was heard. Three signs, the look of which is in `css/waiting.css` (the same file in both apps, like `js/waiting.js`):

| Sign | When | Seen |
|---|---|---|
| Ring on the button, which is disabled and keeps its size, colour and name | Its work is going on (`data-busy`) | At once |
| Bar over the page | The next page or new content is on its way | After 0.2 s |
| Cover with a sentence | Something is being changed and nothing else may be pressed; on a public site only for the order and the payment | Takes presses at once, seen after 0.4 s |

- **Public site:** `waiting.js` does it for every form and link, nothing has to be added to a button. A form with `data-wait="…"` covers the page with that text. A script that leaves the page itself calls `waiting.go(button)`. A second press sends nothing; after 30 seconds without an answer the button works again.
- **CMS:** a button with work behind it is an `ActionButton`, never a `MudButton` with its own ring; a plain `MudButton` is for what happens at once and for links. `FormPage` covers the page while it saves and `ListPage` shows the bar while it reads; other pages call `PageProgress.Start(covers: …)`. While a dialog asks something, nothing outside it looks as if it was working. Until the server has heard of a press, `cms.js` shows the ring on any button after 0.15 s.
- With `prefers-reduced-motion` the signs pulse instead of moving.

## 8. Brand

Platform brand assets (logo, color) are not yet provided → placeholder wordmark "ORAK". No brand claims are made in docs.
