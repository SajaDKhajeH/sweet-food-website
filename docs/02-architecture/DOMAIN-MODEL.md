# Domain Model

> **Owner of:** canonical entity names, enums, roles, statuses, and business rules. All other documents must use these names verbatim. Table/column mapping lives in [DATABASE.md](DATABASE.md).
> Assumptions (A-xx) and open questions (Q-xx) are registered in [PRODUCT.md](../01-product/PRODUCT.md#assumptions-and-open-questions).

## 1. Conventions

- Primary keys: `Guid`, generated in code with `Guid.CreateVersion7()` (time-ordered, index-friendly).
- Every entity below marked **[T]** is tenant-owned: implements `ITenantOwned` (`TenantId`), filtered and guarded per [ADR-0002](adr/ADR-0002-shared-database-tenant-isolation.md). Marked **[P]** = platform-owned (no tenant filter, Super-Admin/Platform-service access only). **[U]** = user table (special).
- Common audit fields on all entities: `CreatedAt`, `CreatedBy?`, `UpdatedAt?`, `UpdatedBy?` (UTC). Not repeated below. Entities with concurrent editing also carry `RowVersion`.
- Soft delete (`IsDeleted`, `DeletedAt`) applies only where stated; otherwise hard delete.

## 2. Enumerations (canonical)

| Enum | Values |
|---|---|
| `Vertical` | `Bakery`, `CookingTeacher`, `FabricShop`, `GeneralShop`, `Studio`, `ClothingShop` ([ADR-0024](adr/ADR-0024-shops-with-and-without-fabric.md), [ADR-0025](adr/ADR-0025-clothing-shop.md)) |
| `TenantStatus` | `PendingSetup`, `Active`, `Suspended`, `Archived` |
| `SubscriptionStatus` | `Trialing`, `Active`, `PastDue`, `Expired`, `Cancelled` |
| `DomainKind` | `PlatformSubdomain`, `Custom` |
| `DomainStatus` | `PendingVerification`, `Verified`, `ProvisioningCertificate`, `Active`, `Failed`, `Disabled` |
| `PageType` | `Home`, `Standard` |
| `PageStatus` | `Draft` (never published), `Published`, `Unpublished` |
| `PageVersionState` | `Draft`, `Published`, `Superseded` |
| `PublishStatus` (products, courses, categories) | `Draft`, `Published`, `Archived` |
| `SubmissionType` | `Contact`, `CakeRequest`, `OrderRequest`, `CourseRegistration` |
| `SubmissionStatus` | `New`, `InProgress`, `Contacted`, `Completed`, `Cancelled`, `Spam` |
| `CourseLevel` | `Beginner`, `Intermediate`, `Advanced`, `AllLevels` |
| `CourseFormat` | `InPerson`, `Online`, `Hybrid` |
| `MenuLocation` | `Header`, `Footer` |
| `DietaryTag` (products, informational badges) | `SugarFree`, `GlutenFree`, `Vegan`, `EggFree`, `LactoseFree` |
| `SaleUnit` (shop products) | `Metre`, `Piece` |
| `OrderStatus` | `PendingPayment`, `Paid`, `Preparing`, `Shipped`, `Delivered`, `Cancelled`, `Expired` |
| `OrderPaymentStatus` | `Pending`, `Succeeded`, `Failed` |
| `OrderSource` | `Site`, `Phone`, `InStore` |
| `ManualPaymentMethod` | `CardToCard`, `PosTerminal`, `Cash` |
| `OnlinePaymentMethod` | `Card`, `SnappPay`, `Digipay` (what the buyer chooses at each try; not stored, the `Gateway` of the payment tells it) |
| `OrderCancelReason` | `OutOfStock`, `BuyerRequest`, `Payment`, `Other` |
| `OrderReturnReason` | `TooShort`, `Defective`, `WrongItem`, `BuyerChangedMind`, `Other`, `WrongSize` |
| `BodyMeasure` (flags) | `Height`, `Bust`, `Waist`, `Hip`, `Shoulder`, `Sleeve`, `Length`, `Inseam` |
| `SizeChartKind` | `Body`, `Garment` |
| `SewingStage` | `Cutting`, `Sewing`, `Fitting`, `Ready` (1 to 4, in this order) |
| `ReviewStatus` | `Pending`, `Approved`, `Rejected` (1 to 3) |
| `ReviewRejectReason` | `Offensive`, `PersonalData`, `Advertising`, `Unrelated` (1 to 4) |
| `ReviewFit` | `TooSmall`, `RightSize`, `TooLarge` (1 to 3) |
| `GarmentFit` | `Slim`, `Regular`, `Loose`, `Oversize` |
| `GarmentStretch` | `None`, `Slight`, `High` |
| `GarmentSheerness` | `Opaque`, `Slight`, `Sheer` |
| `DiscountKind` | `ProductSale`, `Quantity`, `Cart`, `Code` |
| `DiscountValueKind` | `Percent`, `Amount`, `FreeShipping` |
| `DiscountScope` | `All`, `Categories`, `Products` |
| `OrderEventKind` | `Paid`, `Preparing`, `Shipped`, `Delivered`, `Cancelled`, `Expired`, `TrackingCodeCorrected`, `RecipientChanged`, `PaymentUnclear`, `PaymentReviewed`, `Refunded`, `MessageRetried`, `Returned`, `Note`, `RestPaid`, `RestAsked` |
| `StudioRequestKind` | `Samples`, `Consultation` |
| `StudioRequestSource` | `Site`, `Phone`, `InPerson`, `SocialNetwork` |
| `StudioRequestStatus` | `New`, `InProgress`, `SamplesSent`, `Won`, `Lost`, `Spam` |
| `StudioRequestEventKind` | `StatusChanged`, `Assigned`, `FollowUpSet`, `Note`, `LinkCreated`, `LinkExtended`, `LinkRevoked`, `LinkOpened`, `ContactCorrected` |
| `FilmSource` | `File`, `Embed` |
| `AutomationState` | `NotSent`, `Pending`, `Sent`, `Failed` |

**Roles** (ASP.NET Identity role names, exactly): `SuperAdmin`, `TenantOwner`, `TenantEditor`. (More roles: Q-14.)

## 3. Entity catalogue

### 3.1 Platform module

**Tenant [P]** — one customer site.
`Name`, `Slug` (unique, DNS-label safe, immutable after activation; until then a change moves the platform `TenantDomain` too), `Vertical`, `Status` (`TenantStatus`), `ActivatedAt?`, `SuspendedReason?`.
Rules: `Name` contains at least one letter or digit. `Slug` is one DNS label (1–63 characters of `a-z`, `0-9` and `-`, no leading or trailing hyphen, not starting `xn--`); input is normalized (lower case, ASCII digits) but never transliterated or repaired. `Slug` not in reserved list ([ADR-0003](adr/ADR-0003-host-based-tenant-resolution.md)); `TenantStatus` transitions: `PendingSetup → Active`; `PendingSetup`/`Active → Suspended`; any other status `→ Archived`; `Suspended`/`Archived →` back to `Active`, or to `PendingSetup` if it was never activated. All but the first need a reason, which goes into the audit entry; `SuspendedReason` holds it while suspended. Archiving deletes nothing and keeps slug and hostnames taken, and the mobiles of its users unless the owner's is freed; `Vertical` immutable ([ADR-0006](adr/ADR-0006-one-vertical-per-tenant.md)). Creating a tenant atomically creates: `TenantOwner` user, platform subdomain `TenantDomain`, `SiteSettings`, starter `Page`s/`Menu`s from the vertical template, and a `Subscription`.

**TenantDomain [P]** — a hostname that resolves to a tenant.
`TenantId`, `Hostname` (unique globally, normalized), `Kind`, `Status`, `IsPrimary`, `VerificationToken?` (custom domains only), `VerifiedAt?`, `CertificateExpiresAt?`, `LastCheckAt?`, `FailureReason?`.
Rules: exactly one `IsPrimary` Active domain per tenant; the platform subdomain exists from creation and cannot be deleted (may be non-primary once a custom domain is Active). Lifecycle: [DOMAIN-MANAGEMENT.md](../04-modules/DOMAIN-MANAGEMENT.md).

**Plan [P]** — subscription tier. `Code`, `Name`, `IsActive`, `LimitsJson` (keys defined in [BUSINESS-MODEL.md](../01-product/BUSINESS-MODEL.md); values TBD, Q-01). Pricing fields exist but values are TBD.

**Subscription [P]** — `TenantId` (one current per tenant), `PlanId`, `Status`, `StartedAt`, `TrialEndsAt?`, `CurrentPeriodStart`, `CurrentPeriodEnd`, `CancelledAt?`.
Transitions: `Trialing → Active | Expired | Cancelled`; `Active → PastDue | Cancelled`; `PastDue → Active | Expired`; `Expired → Active` (renewal); `Cancelled → Active` (reactivation). Effect of `Expired` on the public site = Q-02 (default behaviour until decided: site stays online, CMS read-only — **assumption pending**).

**SubscriptionPayment [P]** — `SubscriptionId`, `Amount`, `Currency` (IRR/IRT unit TBD), `Status`, `GatewayReference?`, `PaidAt?`, `Method` (`Manual` | `Gateway`). Gateway integration is blocked on Q-09; `Manual` entry by Super Admin is MVP.

**PlatformSettings [P]** — what the SuperAdmin decides for all sites; at most one row, and none means the defaults. `FooterCreditText`, `FooterCreditLink?` (https only), `SupportPhone?` (11 digits) and `SupportLink?` (https only), which the staff of every tenant sees in the help, `RowVersion`. Changes are audited as `PlatformSettings.FooterCreditChanged` and `.SupportContactChanged`, the latter without the number.

**AuditLog [P]** — `TenantId?`, `ActorUserId?`, `Action`, `EntityType`, `EntityId?` (absent when the event has no entity, such as a failed login for an unknown mobile), `DetailsJson`, `At`, `IpHash?`. Append-only. Written for: login events, role/user changes, publish/unpublish (of a catalogue item as `ShopCategory.StatusChanged` and the like, with the old and new status), deletion of a catalogue item, a stock change made by staff (`ShopProductVariant.StockChanged`, with the old and new amount), the steps of an order (`Order.Placed` by the staff, `.StatusChanged`, `.Paid`, `.Expired`, `.Cancelled`, `.TrackingCodeCorrected`, `.RecipientChanged`, `.Returned`), its payments without a clear answer (`OrderPayment.GivenUp`, `.Reviewed`) and its refunds, a changed price (`ShopProduct.PriceChanged`, from and to), a downloaded file (`Export.Downloaded`, with the kind and the number of rows), the announcement (`Announcement.Saved`, `.Removed`), domain changes (`TenantDomain.MadePrimary`), status changes of submissions, tenant switches by SuperAdmin, subscription changes. Changes of an account are `User.Created`, `.Renamed`, `.Deactivated`, `.Activated`, `.PasswordChanged` (by the user), `.PasswordReset` (a temporary one from someone else) and `.PasswordRecovered` (by SMS code). Changes of a tenant (`Tenant.Created`, `.Renamed`, `.Activated`, `.Suspended`, `.Archived`, `.Reactivated`) are written too. Details name the thing: `name` of a catalogue item, `code` of an order, never data of a buyer; entries from before 2026-12-23 do not have them. Read via `AuditLogReader`, for the SuperAdmin across tenants (the single non-filtered exception besides Platform tables), and via `TenantAuditReader` for the owner, who sees the own tenant only, without what the system did by itself and what the platform decided about the tenant.
`Action` is a stable `Subject.Verb` name, for example `User.Created`. Login events are `User.LoginSucceeded` and `User.LoginFailed` (`EntityType` `ApplicationUser`); they carry no `TenantId`, because no tenant context exists at login.

### 3.2 Identity module

**ApplicationUser [U]** (extends `IdentityUser<Guid>`) — `TenantId?` (null only for `SuperAdmin`), `UserName` = normalized mobile `09xxxxxxxxx` (A-06), or `x` and 10 random characters once the mobile was freed (F-PLT-16; such an account is never active), `Email?`, `DisplayName`, `IsActive`, `MustChangePassword`, `LastLoginAt?`.
Rules: `MustChangePassword` marks a temporary password: until the user replaces it, the CMS allows nothing else ([SECURITY.md](SECURITY.md) §2), and whoever sets it also changes the security stamp. A user belongs to exactly one tenant (A-05). A tenant has ≥1 active `TenantOwner` at all times (cannot delete/demote the last one). `TenantEditor` cannot manage users, domains, subscription, or settings marked owner-only (see [SECURITY.md](SECURITY.md) §Authorization matrix).
**ApplicationRole** (`IdentityRole<Guid>`) — the three roles above, seeded.

### 3.3 Content module (core CMS)

**SiteSettings [T]** (1:1 per tenant) — `BusinessName`, `Tagline?`, `LogoMediaId?`, `FaviconMediaId?`, `Phone?`, `Mobile?`, `Email?`, `Address?`, `Latitude?`, `Longitude?`, `SocialLinksJson` (Instagram, Telegram, WhatsApp, Eitaa, Rubika, Aparat…), `DefaultSeoTitle?`, `DefaultSeoDescription?`, `DefaultOgImageMediaId?`, `ThemeId`, `ThemeTokensJson` (overrides), `AnalyticsSnippetAllowed` (false in MVP), `NotificationEmail?`, `NotificationMobile?` (`09xxxxxxxxx`, defaults to the owner's mobile at provisioning), `NotificationMobile2?` and `NotificationMobile3?` (F-SHP-37), `AnnouncementText?` (≤ 200 chars, plain text), `AnnouncementLink?`, `AnnouncementEndsAt?` (site-wide notice such as holiday closures, F-CNT-15), `RowVersion`.
Rules: `BusinessName` contains at least one letter or digit; a tenant without a row shows its `Tenant.Name`. `SocialLinksJson` maps a network name to one canonical `https` URL whose host is fixed per network, so a stored link cannot lead elsewhere; beside a link, the key `{network}Icon` holds the id of the image the owner chose instead of the logo (F-CNT-18). `ThemeTokensJson` holds only values that differ from the theme. Built so far (F-CNT-01): everything except the media ids (F-MED-02), `Latitude`/`Longitude`, `ThemeId` (F-CNT-12), `AnalyticsSnippetAllowed`, and the announcement columns; each is added with its feature.

**Theme** — **code-defined catalogue, not a table** (`IThemeCatalog`): `Id` (string key), `Name`, `SupportedVerticals`, `TokenSchema`, `Version`. See [DESIGN-SYSTEM.md](../03-design/DESIGN-SYSTEM.md).

**Page [T]** — `Title`, `Slug` (unique per tenant, Unicode allowed, A-12; empty for Home), `Type`, `Status`, `DraftVersionId?`, `PublishedVersionId?`, `ShowInSitemap`, `PublishedAt?`.
Rules: exactly one `Home` page per tenant (non-deletable); slug unique per tenant and must not collide with module route prefixes (`products`, `courses`, `contact`, `media`, `sitemap.xml`, …, reserved list in [BLOCK-SYSTEM.md](../03-design/BLOCK-SYSTEM.md)); deleting a published page requires unpublish first and creates a `Redirect` prompt.

**PageVersion [T]** — `PageId`, `VersionNumber` (monotonic per page), `State`, `BlocksJson`, `SeoTitle?`, `SeoDescription?`, `OgImageMediaId?`, `CanonicalUrl?`, `NoIndex`, `PublishedAt?`, `PublishedBy?`, `RowVersion`.
Rules: at most one `Draft` and one `Published` version per page; `Published`/`Superseded` rows are immutable; keep last 20 non-draft versions then prune oldest `Superseded`.

**Menu [T]** (`Location`) and **MenuItem [T]** (`MenuId`, `Label`, `LinkType` = `Page`|`Url`|`Module`, `PageId?`, `Url?`, `ModuleRoute?`, `SortOrder`, `ParentId?` one level only).

**Redirect [T]** — `FromPath` (unique per tenant), `ToPath`, `StatusCode` (301 default). Auto-suggested when a published page's slug changes.

### 3.4 Media module

**MediaAsset [T]** — `OriginalFileName`, `ContentType`, `SizeBytes` (all stored files together), `Width`, `Height`, `AltText`, `Title?`, `Sha256` (of the upload), `StoragePath` (the stored original), `Status` (`Processing`|`Ready`; an interrupted upload stays `Processing` and is never shown), `IsDeleted` (soft delete). `IsPrivate`: given at the upload, never changes; such an image is in no library and has no public address ([ADR-0027](adr/ADR-0027-private-images.md)).
**MediaVariant [T]** — `MediaAssetId`, `Name` (`thumb`|`md`|`lg`|`original`|`og`; the last is generated on demand for OG use. The icons of the installed site are drawn and not stored, [SEO-PWA.md](../04-modules/SEO-PWA.md) §2.1), `Format` (`webp`|`jpeg`|`png`), `Width`, `Height`, `SizeBytes`, `StoragePath`.
Rules: an asset in use (referenced by SiteSettings, Product, Course, PageVersion block, etc.) cannot be hard-deleted; deletion is soft and blocked while referenced from a *published* version or published entity (usage lookup scans known reference columns + `BlocksJson` of Draft/Published versions via a `MediaUsage` index table **[T]** (`MediaAssetId`, `OwnerType`, `OwnerId`) maintained on save/publish).
**MediaUsage [T]** — `MediaAssetId`, `OwnerType` (the entity: `ShopProduct`, `ShopCategory`, `StorePage`, `ShopSettings`, `SiteSettings`, `SewingStep`), `OwnerId`.
As built (F-MED-06): any reference blocks the deletion, also that of a draft. The service that saves the owner reports its images through `IMediaUsageWriter` in the same transaction, those inside a rich text included, and refuses the save if one of them was deleted meanwhile. Every new reference to an image needs such a call, and a name for its owner in `IMediaOwnerNames` and `MediaUseName.razor`.

### 3.5 Forms module

**FormSubmission [T]** — see [ADR-0008](adr/ADR-0008-requests-as-form-submissions.md). `ReferenceCode` (human-friendly, unique per tenant, e.g. `CK-231206-4F7Q`), `Type`, `Status`, `FullName`, `Mobile`, `Email?`, `Message?`, `RelatedEntityType?`, `RelatedEntityId?`, `PayloadJson`, `SubmittedAt`, `IpHash`, `UserAgentHash?`, `AssignedToUserId?`, `HandledAt?`, `IsRead`.
Transitions: `New → InProgress → Contacted → Completed`; any non-terminal → `Cancelled` | `Spam`; `Cancelled`/`Spam`/`Completed` can be reopened to `InProgress` by `TenantOwner`/`TenantEditor` (audited).
**SubmissionNote [T]** — `SubmissionId`, `Body`, `AuthorUserId`.
**FormSettings [T]** — per tenant per `SubmissionType`: `IsEnabled`, `SuccessMessage`, `NotifyBySms` (default true), `NotifyByEmail` (default false), `MinLeadDays?` (cake/order requests only; technical default 2).
**OutboxMessage [T]** — `Channel` (`Email` | `Sms`; [ADR-0013](adr/ADR-0013-sms-notifications-and-otp.md)), `To`, `Subject`, `Body`, `Status` (`Pending` | `Sent` | `Failed`), `Attempts`, `NextAttemptAt`, `SentAt?`. For an SMS, `Subject` is the template name and `Body` its values as JSON. Written in the same transaction as the submission or order change; sent by a hosted worker.

**CacheInvalidation [T]** (SharedKernel contract, Persistence table) — `Id` (bigint identity), `Tag` (`pages` or `domains`), `CreatedAt`. Written via `ICacheInvalidationPublisher` in the same transaction as the change; consumed by the Public app ([ADR-0014](adr/ADR-0014-cross-app-cache-invalidation.md)).

### 3.6 Bakery module (tenant `Vertical = Bakery`)

**ProductCategory [T]** — `Name`, `Slug` (unique per tenant), `Description?`, `ImageMediaId?`, `SortOrder`, `Status`.
**Product [T]** — `CategoryId`, `Name`, `Slug` (unique per tenant), `ShortDescription`, `DescriptionHtml` (sanitized), `PriceText?` (informational, e.g. "از ۴۵۰٬۰۰۰ تومان", A-07), `Ingredients?`, `Allergens?`, `Weight/ServingsText?`, `IsFeatured`, `IsCustomizable`, `IsAvailable` (default true; `false` shows an "unavailable" badge and hides the order button, never a stock count, F-BAK-11), `DietaryTags` (set of `DietaryTag`), `Status`, `SortOrder`, SEO fields.
**ProductImage [T]** — `ProductId`, `MediaAssetId`, `SortOrder`, `IsCover` (the first image).
**Branch [T]** — `Name`, `Address`, `City`, `Phone?`, `Latitude?`, `Longitude?`, `IsMain`, `SortOrder`, `Status`.
**BranchOpeningHours [T]** — `BranchId`, `DayOfWeek` (Saturday-first week in UI), `IsClosed`, `OpensAt?`, `ClosesAt?` (local time; one interval per day in MVP; no holidays calendar).
Business profile = `SiteSettings` + `About` page blocks (no separate entity).
Requests: `FormSubmission` of type `CakeRequest` (payload: occasion, desired date, servings, flavour, design notes, pickup/delivery, branch; no visitor image upload in MVP) and `OrderRequest` (payload: list of `{productId, quantityText}`, desired date, pickup/delivery text, branch). Details: [BAKERY.md](../04-modules/BAKERY.md).

### 3.7 Cooking Teacher module (tenant `Vertical = CookingTeacher`)

**InstructorProfile [T]** (1:1 per tenant, A-04) — `FullName`, `Headline`, `BiographyHtml`, `PhotoMediaId?`, `YearsOfExperience?`, `Achievements` (list stored as JSON of short strings), `SocialLinksJson`, `IsPublished`.
**Specialty [T]** — `Name`, `Description?`, `IconKey?`, `SortOrder`.
**ExperienceEntry [T]** — `Title`, `Organization?`, `FromYear`, `ToYear?`, `Description?`, `SortOrder`.
**CourseCategory [T]** — `Name`, `Slug`, `Description?`, `ImageMediaId?`, `SortOrder`, `Status`.
**Course [T]** — `CategoryId`, `Title`, `Slug`, `Summary`, `DescriptionHtml`, `Level`, `Format`, `DurationText?`, `SessionsCount?`, `Capacity?`, `StartDateText?` (free text or Jalali date), `LocationText?`, `PriceText?` (informational), `CoverMediaId?`, `IsRegistrationOpen`, `IsFeatured`, `Status`, `SortOrder`, SEO fields.
**CurriculumSection [T]** — `CourseId`, `Title`, `SortOrder`. **CurriculumItem [T]** — `SectionId`, `Title`, `Description?`, `DurationText?`, `SortOrder`.
Registrations: `FormSubmission` of type `CourseRegistration` (`RelatedEntityType=Course`, payload: preferred session note, experience level, how-heard). Details: [COOKING-TEACHER.md](../04-modules/COOKING-TEACHER.md).

### 3.8 Shop module (tenant `Vertical = FabricShop`, `GeneralShop` or `ClothingShop`, [ADR-0015](adr/ADR-0015-shop-vertical-and-online-payment.md), [ADR-0024](adr/ADR-0024-shops-with-and-without-fabric.md))

In a `GeneralShop` and a `ClothingShop` `SaleUnit` is always `Piece`, `WidthCm` is always empty, and there is no `LengthGuide`. Only a `ClothingShop` has sizes, `SizeChart`, `ShopProductMatch` and the fields of a product that begin with `SizeChartId` below ([SHOP.md](../04-modules/SHOP.md) §12).

**ShopSettings [T]** (1:1 per tenant) — `HeroTitle?`, `HeroText?`, `HeroMediaId?`, `IsOnlineOrderingEnabled` (default false), `ShowsLoginCode` (default false; counts only on a test site, [ADR-0019](adr/ADR-0019-buyer-sign-in.md)), `GatewayCredentialsProtected?` (encrypted, write-only), `SnappPayCredentialsProtected?` and `DigipayCredentialsProtected?` (the same, four codes each), `OffersSnappPay` and `OffersDigipay` (default false; only with codes), `ENamadId?`, `ENamadCode?` (both or neither), `ENamadProof?` (shows e-Namad that the domain belongs to the shop), `LowStockQuantity?` (> 0; empty means no limit), for clothing `DepositPercent?` (10 to 90; empty: everything is paid at once) and `OffersStockAlerts` (default true), `OffersReviews` (default true), `RowVersion`.
**LengthGuide [T]** (at most 1 per tenant; none means the first numbers) — `IsShown`, `NumbersJson` (per `GarmentKind`: metres of a fabric of 110 and of 150 cm, shown or not; percent per size; percent for patterns), `RowVersion`. Changes are audited as `LengthGuide.Updated`. `GarmentKind`: `Blouse`, `ShortCoat`, `LongCoat`, `Dress`, `StraightSkirt`, `FlaredSkirt`, `Trousers`, `Jacket`, `MensShirt`.
**ShopCategory [T]** — `Name`, `Slug` (unique per tenant), `DescriptionHtml?` (sanitized), `ImageMediaId?`, `SortOrder`, `Status` (`PublishStatus`), SEO fields.
**ShopProduct [T]** — `CategoryId`, `Name`, `Slug` (unique per tenant), `ShortDescription?`, `DescriptionHtml?` (sanitized), `SaleUnit`, `UnitPriceRial`, `MinQuantity`, `QuantityStep`, `WidthCm?`, `Composition?`, `UsageText?`, `CareText?`, `LowStockQuantity?` (empty: the limit of the shop; 0: never low), `IsFeatured`, `Status`, `SortOrder`, SEO fields, `RowVersion`; for clothing `SizeChartId?`, `Fit?` (`GarmentFit`), `Stretch?` (`GarmentStretch`), `Sheerness?` (`GarmentSheerness`), `ModelHeightCm?`, `ModelSize?`, `AskedMeasures` (`BodyMeasure`, for sewing to measure), `PreparationDays?` (1 to 90), `SewingExtraRial?` (added to the price when it is sewn to measure).
**ShopProductMatch [T]** — `ProductId`, `MatchedProductId` (another product), `SortOrder`; at most 4 for a product, in one direction.
**SizeChart [T]** — `Name` (unique per tenant), `Kind` (`SizeChartKind`), `Note?`, `RowsJson` (sizes with their measures in centimetres), `RowVersion`. Audited as `SizeChart.Saved` and `.Deleted`.
**StockAlert [T]** — `VariantId`, `Mobile` (each pair once), `IpHash?`. Somebody waits for a size or colour that is sold out; deleted with its message, after 90 days, or with its variant ([SHOP.md](../04-modules/SHOP.md) §12.6).
**ShopProductVariant [T]** — `ProductId`, `SizeName?` (`*` is sewing to measure, whose stock is the number of orders still taken), `ColorName?`, `ColorHex?`, `ImageMediaId?`, `StockQuantity` (never negative; changed only by an UPDATE that adds to the stored value, so that an edit and a sale never overwrite each other), `IsActive`, `SortOrder`. Every product has at least one; with more than one, each has its own `ColorName`, or its own pair of `ColorName` and `SizeName`.
**ShopProductImage [T]** — `ProductId`, `MediaAssetId`, `SortOrder`, `IsCover`.
**ShippingMethod [T]** — `Name`, `Description?`, `PriceRial`, `IsPaidToCarrier` (price is then 0 and the buyer pays the carrier), `FreeFromRial?` (goods from this amount on are sent for free; never with `IsPaidToCarrier`), `IsActive`, `SortOrder`.
**Order [T]** — `ReferenceCode` (unique per tenant, same generator as `FormSubmission`), `AccessToken` (random, at least 128 bits; the buyer's link), `CheckoutId` (of the form it came from, unique per tenant: a form sent twice makes one order), `Source` (`OrderSource`, never changes), `Status` (`OrderStatus`), `CancelReason?` (`OrderCancelReason`; empty for one cancelled before 2026-12-23), `FullName`, `Mobile`, `Province`, `City`, `Address`, `PostalCode`, `BuyerNote?`, `ShippingMethodName`, `ShippingPriceRial`, `IsShippingPaidToCarrier`, `ItemsTotalRial`, `DiscountRial` (off the goods of the whole order), `ShippingDiscountRial` (the shipping price is without it), `CodeDiscountId?`, `DiscountCode?`, `CartDiscountId?`, `CartDiscountName?`, `TotalRial` (goods − discount + shipping), `RestRial` (what is paid after the deposit; 0 without one and as soon as it is paid, [ADR-0026](adr/ADR-0026-deposit-for-sewing.md)), `KeptRial` (of a cancelled order: what the shop did not give back), `ReservedUntil`, `PaidAt?`, `TrackingCode?`, `BuyerId?` (who was signed in), `IpHash`, `RowVersion`.
**OrderLine [T]** — `OrderId`, `ProductId`, `VariantId`, `LineNumber`, and the snapshot `ProductName`, `ColorName?`, `SizeName?`, `Measures?` (of the buyer, for sewing to measure), `SaleUnit`, `ListPriceRial` (before a discount), `UnitPriceRial`, `DiscountId?`, `Quantity`, `LineTotalRial`, `OrderDiscountRial` (its share of the discount of the order). Immutable.
**SewingStep [T]** — `OrderLineId` (a line that is sewn to measure), `Stage` (`SewingStage`, once for a line), `Note?` (for the buyer), `RowVersion`; when and by whom are `CreatedAt` and `CreatedBy`. The stage of a garment is its highest step. Audited as `SewingStep.Recorded`, `.Changed` and `.Undone`, without the note. **SewingPhoto [T]** — `SewingStepId`, `MediaAssetId` (private, of one step only), `SortOrder`; at most 6 for a step ([SHOP.md](../04-modules/SHOP.md) §12.7).
**ProductReview [T]** ([ADR-0029](adr/ADR-0029-reviews-only-from-buyers.md)) — `OrderLineId` (what was bought; proves the purchase), `ProductId`, `Mobile` (of the order; never shown), `Rating` (1 to 5), `Text?`, `DisplayName?`, `Fit?` (`ReviewFit`), `Status` (`ReviewStatus`), `RejectReason?` (exactly while `Rejected`), `Reply?` (of the shop), `WrittenAt` (by the buyer), `RowVersion`. One for a product and a number; every change of the buyer makes it `Pending`. Audited as `ProductReview.Approved`, `.Rejected` and `.Replied`, without texts. Rules: [SHOP.md](../04-modules/SHOP.md) §13.
**OrderPayment [T]** — `OrderId`, `Gateway`, `GatewayReference` (unique per tenant), `GatewayToken?` (what else the gateway gave at the start), `GatewayReturn?` (what the buyer brought back and the gateway wants to hear; never a proof), `AmountRial`, `Status` (`OrderPaymentStatus`), `NextCheckAt?` (when the gateway is asked again; empty when that is over), `GivenUpAt?` (nobody knows whether it was paid), `ReviewedAt?` and `ReviewNote?` (what the staff found out about that), `VerifiedAt?`, `BankReference?`, `RequiresRefund`, `RefundAmountRial?` (empty: all of it), `RefundedAt?`, `RefundReference?`, `RefundNote?`. A payment by hand ([ADR-0020](adr/ADR-0020-orders-made-by-staff.md)) has a `ManualPaymentMethod` as its `Gateway`. `IsRest`: it pays the rest after a deposit. `DeliveryReportAt?` (when a gateway that pays after the delivery is told (again) that the goods arrived) and `DeliveryReportedAt?` ([ADR-0028](adr/ADR-0028-instalment-gateways.md)). At most one `Succeeded` without `RequiresRefund` per order, and one more with `IsRest`.
**OrderEvent [T]** — `OrderId`, `Kind` (`OrderEventKind`), `Note?`; when and by whom are the audit fields, and nobody means the buyer or the system. The history that the staff sees; never changed, never shown to the buyer.
**OrderReturn [T]** — `OrderId`, `Reason` (`OrderReturnReason`), `Note?`, `AmountRial` (lines and other amounts, such as the shipping), `OffRestRial` (the part of it that made the rest of the order smaller; only what is left goes back as money), `RefundedAt?`, `RefundReference?`. **OrderReturnLine [T]** — `OrderReturnId`, `OrderLineId`, `Quantity`, `AmountRial`, `IsRestocked`. All returns of an order together never exceed what was bought and paid.
**Discount [T]** ([ADR-0021](adr/ADR-0021-discounts-of-the-shop.md), rules in [DISCOUNT-PRODUCT-PLAN.md](../07-project-management/DISCOUNT-PRODUCT-PLAN.md)) — `Kind` (`DiscountKind`, never changes), `Name`, `ValueKind` (`DiscountValueKind`), `Value?` (percent up to 90, or Rial), `MaxAmountRial?`, `MinGoodsRial?`, `Scope` (`DiscountScope`), `SaleUnit?` (of the steps), `StartsAt?`, `EndsAt?` (the first moment without it), `IsActive`, `Code?` (upper case, unique per tenant), `MaxUses?`, `MaxUsesPerBuyer?`, `IsFirstPurchaseOnly`, `BuyerMobile?`, `IncludesDiscounted`. The last one to save wins. With an order it can be ended, never deleted. **DiscountTier [T]** — `DiscountId`, `FromQuantity`, `Percent`; at most 5. **DiscountTarget [T]** — `DiscountId` and either `CategoryId` or `ProductId`; it goes with its category or product. Audited as `Discount.Saved`, `.Ended`, `.Deleted`, never with the number of a buyer.
**Buyer [T]** — `Mobile` (unique per tenant, verified by a code). Made by the first sign-in; no name, because each address has one. Not a `User`.
**BuyerSession [T]** — `BuyerId`, `TokenHash` (SHA-256 of the secret in the cookie, unique per tenant), `ExpiresAt`, `IsByShownCode` (the code stood on the page of a test site; [SECURITY.md](SECURITY.md) §2a).
**BuyerAddress [T]** — `BuyerId`, `FullName`, `Mobile` (of the recipient), `Province`, `City`, `Address`, `PostalCode`, `LastUsedAt`. At most 10 per buyer.
**BuyerFavorite [T]** — `BuyerId`, `ProductId` (once per buyer), `AddedAt` (only for the order of the list). A product that a signed-in buyer has kept; it goes with the buyer and with the product. At most 100 per buyer; a guest has none, theirs are in the browser ([ADR-0030](adr/ADR-0030-favourites-of-visitors.md)).
**StorePage [T]** — `Title`, `Slug` (unique per tenant), `BodyHtml` (sanitized), `Status` (`PublishStatus`), `ShowInFooter`, `SortOrder`, SEO fields. A simple text page used until the block-based `Page` exists; its content then moves to a `Page` with one `RichText` block and this entity is dropped.
Transitions, reservation and payment rules: [SHOP.md](../04-modules/SHOP.md) §3–§4. Status changes, cancellation, refund records and credential changes are audited.

### 3.9 Studio module (tenant `Vertical = Studio`, [ADR-0023](adr/ADR-0023-studio-vertical-and-private-films.md))

**StudioSettings [T]** (1:1 per tenant) — `HeroTitle?`, `HeroText?`, `HeroMediaId?`, `ShowreelFilmId?` (public), `AboutHtml?` (sanitized), `AboutMediaId?`, `FiguresJson` (up to four numbers with a label), `BookingAddress?` (typed by the owner), `IsBookingFromSystem` and `SystemBookingAddress?` (answer of the automation system; counts instead once there is one, forgotten with the key), `LinkDays` (1 to 90, default 7), `ShowsViewingCode` (counts only on a test site), `SendsToAutomation`, `AutomationKeyProtected?` (encrypted, write-only), `RowVersion`.
**Offering [T]** (a service of the studio) — `Title`, `Slug` (unique per tenant), `Summary?`, `BodyHtml?` (sanitized), `PriceText?` (text only), `CoverMediaId?`, `SortOrder`, `Status` (`PublishStatus`), SEO fields.
**PortfolioItem [T]** — `Title`, `Slug` (unique per tenant), `OfferingId?`, `Summary?`, `BodyHtml?` (sanitized), `Place?`, `DateText?`, `FilmId?` (public), `IsFeatured`, `SortOrder`, `Status`, SEO fields. Published only with a picture. **PortfolioImage [T]** — `ItemId`, `MediaAssetId`, `SortOrder`; the first is the cover.
**Film [T]** — `Title`, `Description?`, `OfferingId?`, `Source` (`FilmSource`), `FileId?` and `FileBytes?`, or `EmbedAddress?`, `DurationSeconds?`, `CoverMediaId?`, `IsPublic`, `SortOrder`. Unless public, seen only through a `ViewingLink`.
**Testimonial [T]**, **CommonQuestion [T]**, **TeamMember [T]** — texts of the site with an order, shown or not.
**StudioRequest [T]** — `ReferenceCode` (`ST-…`, unique per tenant), `FormId` (unique per tenant: a form sent twice makes one), `Kind`, `Source`, `Status`, `FullName`, `Mobile`, `OfferingId?` and `OfferingTitle?` (as it was called then), `EventText?`, `City?`, `Message?`, `AssignedTo?` (user), `FollowUpOn?`, `IpHash?`, `Automation` (`AutomationState`) with attempts, next try and reference, `RowVersion`. **StudioRequestEvent [T]** — `RequestId`, `Kind`, `Note?`; never changed, never shown to the customer.
**ViewingLink [T]** — `RequestId`, `Token` (128 bits, unique per tenant), `Mobile` (of the customer when it was made), `Message?`, `ExpiresAt`, `RevokedAt?`, `OpenCount`, `FirstOpenedAt?`, `LastOpenedAt?`. **ViewingLinkFilm [T]** — `LinkId`, `FilmId`, `SortOrder`, `ViewCount`, `LastViewedAt?`.
Statuses, links and limits: [STUDIO.md](../04-modules/STUDIO.md) §4–§5. Changes of requests, links, settings and catalogue are audited.

## 4. Relationships (conceptual ER)

```mermaid
erDiagram
  Tenant ||--o{ TenantDomain : has
  Tenant ||--|| Subscription : "current"
  Plan ||--o{ Subscription : defines
  Subscription ||--o{ SubscriptionPayment : records
  Tenant ||--o{ ApplicationUser : employs
  Tenant ||--|| SiteSettings : configures
  Tenant ||--o{ Page : owns
  Page ||--o{ PageVersion : versions
  Tenant ||--o{ Menu : owns
  Menu ||--o{ MenuItem : contains
  Tenant ||--o{ MediaAsset : stores
  MediaAsset ||--o{ MediaVariant : "has variants"
  Tenant ||--o{ FormSubmission : receives
  FormSubmission ||--o{ SubmissionNote : "annotated by"
  Tenant ||--o{ ProductCategory : "bakery"
  ProductCategory ||--o{ Product : groups
  Product ||--o{ ProductImage : gallery
  Tenant ||--o{ Branch : "bakery"
  Branch ||--o{ BranchOpeningHours : schedule
  Tenant ||--o| InstructorProfile : "cooking"
  Tenant ||--o{ Specialty : "cooking"
  Tenant ||--o{ ExperienceEntry : "cooking"
  Tenant ||--o{ CourseCategory : "cooking"
  CourseCategory ||--o{ Course : groups
  Course ||--o{ CurriculumSection : outlines
  CurriculumSection ||--o{ CurriculumItem : lists
  Tenant ||--o| ShopSettings : "shop"
  Tenant ||--o| LengthGuide : "shop"
  Tenant ||--o{ ShopCategory : "shop"
  ShopCategory ||--o{ ShopProduct : groups
  ShopProduct ||--|{ ShopProductVariant : "has colours"
  ShopProduct ||--o{ ShopProductImage : gallery
  Tenant ||--o{ Order : receives
  Order ||--|{ OrderLine : contains
  Tenant ||--o{ Discount : "shop"
  Discount ||--o{ DiscountTier : "steps"
  Discount ||--o{ DiscountTarget : "is for"
  Discount |o--o{ Order : "code or cart"
  Discount |o--o{ OrderLine : "price"
  Buyer |o--o{ Order : "made while signed in"
  Buyer ||--o{ BuyerAddress : saved
  Buyer ||--o{ BuyerFavorite : kept
  ShopProduct ||--o{ BuyerFavorite : "is kept"
  Buyer ||--o{ BuyerSession : "signed in"
  Order ||--o{ OrderPayment : "paid by"
```

Cross-module references (e.g. `Product.ImageMediaId`, `FormSubmission.RelatedEntityId`) are plain `Guid` without a code-level navigation property across modules; database FKs are allowed within the same tenant for integrity where listed in [DATABASE.md](DATABASE.md).

## 5. Cross-cutting business rules

1. **Isolation:** no query, command, file path, cache key, or log context may cross tenants ([MULTITENANCY.md](MULTITENANCY.md)).
2. **Publication:** public site only shows `Published` entities / `PageVersion.State = Published`. Products/courses/categories with status `Draft`/`Archived` return 404 publicly. A category's products are hidden if the category is not `Published`.
3. **Slugs:** unique per tenant per entity type; normalized (NFC, lower-case Latin, Persian `ی/ک`, spaces → `-`, ZWNJ preserved); changing a published slug creates a `Redirect` suggestion.
4. **Counts/limits:** plan limits (pages, media storage, products, courses, users, custom domain allowed) are checked in services, not UI only. Values TBD (Q-01).
5. **Time:** UTC in storage; Jalali in UI ([ADR-0007](adr/ADR-0007-persian-rtl-first.md)).
6. **Deletion:** categories with children cannot be deleted (archive instead); pages/products/courses are hard-deleted only when never published, otherwise archived/unpublished.
7. **Personal data:** `FormSubmission` holds visitor PII (name, mobile), `StudioRequest` and `ViewingLink` hold name and mobile of a customer, and `Order` and `BuyerAddress` also the postal address; a `Discount` for one buyer has a mobile; retention TBD (Q-15). IP stored only as salted hash.
8. **Auditability:** actions listed under `AuditLog` are always logged.
