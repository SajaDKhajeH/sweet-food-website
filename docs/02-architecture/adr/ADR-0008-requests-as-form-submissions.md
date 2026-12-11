# ADR-0008: Cake Requests, Order Requests and Course Registrations Are Form Submissions

- Status: Accepted
- Date: 2026-12-12

## Context
E-commerce is out of MVP scope. The brief lists "custom cake requests", "order request forms" and "course registration request forms".

## Decision
- All visitor-initiated requests are rows in one generic table, `FormSubmission`, discriminated by `SubmissionType` (`Contact`, `CakeRequest`, `OrderRequest`, `CourseRegistration`), owned by the **Forms** module.
- Fixed columns: `ReferenceCode`, `Type`, `Status`, `FullName`, `Mobile`, `Email?`, `Message?`, `RelatedEntityType?`, `RelatedEntityId?`, `PayloadJson` (type-specific fields), `SubmittedAt`, `IpHash`, plus handling fields. Type-specific payloads are validated by a code-defined `ISubmissionSchema` per type (owned by the Bakery / CookingTeacher module that defines it).
- There is **no** cart, checkout, payment, price calculation, stock or fulfilment. A request is a lead the tenant follows up manually (phone/messenger). Any price shown anywhere is informational text (A-07).
- Status workflow is shared: `New → InProgress → Contacted → Completed`, with terminal `Cancelled` and `Spam` reachable from any non-terminal state. Notes and status changes are recorded (`SubmissionNote`, `AuditLog`).
- No generic drag-and-drop form builder in MVP. Tenants can enable/disable each form type and choose notification settings only.
- Anti-abuse: honeypot field, minimum-fill-time check, per-IP and per-tenant rate limits; **no reCAPTCHA** (blocked/unreliable in Iran). A self-hosted image/puzzle captcha is a fallback if spam proves heavy.

## Consequences
- (+) One inbox, one workflow, one set of tests. Adding e-commerce later does not conflict: orders would be a new module.
- (−) Type-specific data inside JSON is not queryable; list filters use fixed columns only.
