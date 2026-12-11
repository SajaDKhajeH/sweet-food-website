# ADR-0007: Persian (fa-IR), RTL-First, Jalali Dates

- Status: Accepted (scope depends on Q-04)
- Date: 2026-12-12

## Context
Target market is Iran. Whether English or other languages are needed is undecided (Q-04).

## Decision
- MVP UI (CMS and default public templates) is **Persian only**, `lang="fa"`, `dir="rtl"`, culture `fa-IR`.
- All UI strings live in resource files (`.resx`), keyed, from day one. No hard-coded user-visible strings in code or markup. This keeps bilingual support a content/translation task rather than a rewrite. Tenant **content** is entered in whatever language the tenant types; MVP does not model per-language content variants.
- CSS uses **logical properties** (`margin-inline-start`, `padding-inline`, `text-align: start`) exclusively; no `left/right` for layout.
- Dates: stored UTC (`datetimeoffset`/`datetime2` UTC). Displayed and **entered** as Jalali (Solar Hijri) in Asia/Tehran. A `IDateFormatter` and a Jalali date picker component are the only places that convert. Iran's DST status must not be hardcoded — rely on the OS/ICU time-zone database and keep it updated.
- Digits: UI shows Persian digits (`۰-۹`) by default; **storage, URLs, APIs, and validation always use ASCII digits**. Input normalization converts Persian/Arabic digits to ASCII before validation. Arabic `ي`/`ك` are normalized to Persian `ی`/`ک` on input for searchable fields and slugs.
- Mobile numbers: normalized to `09xxxxxxxxx` (11 digits); accepts `+98`, `0098`, `9xxxxxxxxx` on input.
- Fonts: **self-hosted** Vazirmatn (OFL license) as WOFF2. No Google Fonts, no foreign CDNs, anywhere (see [SECURITY.md](../SECURITY.md) §Third-party resources).
- Text direction inside content: blocks inherit RTL; the rich-text editor must support mixed LTR runs (English words, phone numbers).

## Consequences
- (+) Correct by default for the market; low cost now.
- (−) Adding LTR languages later needs a per-page/site `dir` setting (not in MVP).
