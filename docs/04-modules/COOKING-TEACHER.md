# Module: Cooking Teacher

> **Project:** `Orak.Modules.CookingTeacher` · **Schema:** `cooking` · **Enabled when:** `Tenant.Vertical = CookingTeacher`.
> Entities: [DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md) §3.7. Features: `F-CKT-*` in [FEATURES.md](../07-project-management/FEATURES.md). **No LMS, no payments:** registration is a *request* ([ADR-0008](../02-architecture/adr/ADR-0008-requests-as-form-submissions.md)); the teacher follows up manually.

## 1. Scope

| Capability | Implementation |
|---|---|
| Instructor profile & biography | `InstructorProfile` (1:1, A-04) |
| Specialties & experience | `Specialty`, `ExperienceEntry` (+ `InstructorProfile.YearsOfExperience`, `Achievements`) |
| Course categories & catalog | `CourseCategory`, `Course` |
| Course details & curriculum | `Course` fields + `CurriculumSection`/`CurriculumItem` |
| Course registration request forms | `FormSubmission` type `CourseRegistration` |

## 2. Public routes

| Route | Content | SEO |
|---|---|---|
| `/instructor` | Photo, name, headline, biography, specialties, experience timeline, achievements, social links, CTA to courses | `Person` JSON-LD (name, jobTitle, image, sameAs) |
| `/courses` | Published categories + course cards (cover, title, level, format, duration, `PriceText`, "ثبت‌نام باز است" badge if `IsRegistrationOpen`); `?category={slug}`; pagination 12/page | breadcrumbs JSON-LD |
| `/courses/{slug}` | Cover, summary, description, level/format/duration/sessions/capacity/start text/location, price text, curriculum accordion (sections → items), registration form (inline) or "registration closed" notice, related courses | `Course` JSON-LD (name, description, provider = Person/Organization); no `offers`/`hasCourseInstance` unless data is structured (not MVP) |
| `/course-registration` | Standalone registration page with course selector (also embeddable via block) | normal |

Unpublished/archived courses → 404. Courses in a non-published category are hidden.

## 3. Admin (CMS) screens

Instructor profile editor (single form; photo via media picker; rich-text bio), Specialties (sortable list), Experience (sortable list), Course categories, Courses (tabs: Basic · Details · Image · Curriculum · SEO), Requests inbox (`CourseRegistration` filter, grouped by course optionally). Limit: `maxCourses`.

## 4. Business rules

1. `InstructorProfile` is created (empty) at provisioning; cannot be deleted; `/instructor` is 404 until `FullName` and `BiographyHtml` are filled and profile `IsPublished` (toggle).
2. Course slug unique per tenant; category slug unique per tenant; slug-change redirects as in Bakery rule 1.
3. A course belongs to a category; categories with courses cannot be deleted (archive).
4. `IsRegistrationOpen = false` hides the form and the block shows the closed message; server rejects submissions for closed/unpublished courses (404/422).
5. `Capacity` is **informational**; the system does **not** count registrations against it and does not close registration automatically (no enrollment model). Document this in the UI helper text.
6. `StartDateText` may hold free text or a Jalali date chosen via picker (stored as text for flexibility in MVP). No session scheduling/calendar entity in MVP.
7. Curriculum: 0–30 sections, 0–50 items per section; ordering by `SortOrder`; items are text only (no media/video in MVP).
8. `PriceText` is free text (A-07), no discounts/installments logic.
9. Mobile/phone validation and normalization as in [ADR-0007](../02-architecture/adr/ADR-0007-persian-rtl-first.md).

## 5. Registration request

Fixed columns: `FullName` (req), `Mobile` (req), `Email?`, `Message?`; `RelatedEntityType = Course`, `RelatedEntityId = courseId` (required, must be published and open in this tenant).
`PayloadJson` (`CourseRegistrationSchema`): `experienceLevel` (`None|Beginner|Intermediate|Advanced`), `participantCount` (1–10, default 1), `preferredFormat?` (`InPerson|Online` if course is `Hybrid`), `howHeardAboutUs?` (≤ 100), `notes?` (≤ 1000).
Flow identical to bakery requests: success message with `ReferenceCode`, inbox entry `New`, owner SMS and optional email via outbox, statuses `New → InProgress → Contacted → Completed | Cancelled | Spam`. Duplicate guard: same mobile + same course within 24 h returns the existing reference code instead of creating a duplicate (still success message).

## 6. Blocks provided

`InstructorBio`, `SpecialtyList`, `ExperienceTimeline`, `CourseGrid`, `CourseCategoryList`, `CourseRegistrationForm` — specs in [BLOCK-SYSTEM.md](../03-design/BLOCK-SYSTEM.md) §2.

## 7. Starter template (`CookingTeacherVerticalTemplate : IVerticalTemplate`)

Pages: Home (Hero, InstructorBio compact, CourseGrid featured, FeatureList "چرا این دوره‌ها", Testimonials placeholder (hidden), CallToAction), About, Contact; menus: header (خانه، دوره‌ها، درباره مدرس، تماس)، footer; sample course categories and one sample course as **Draft**, clearly marked placeholder; theme `orak-chef` (added in R1.1).

## 8. Out of scope here

Payments/installments, student accounts, course videos/files, quizzes, certificates, attendance, session calendar and seat counting, waitlists, reviews/ratings, multiple instructors, live-class integrations.
