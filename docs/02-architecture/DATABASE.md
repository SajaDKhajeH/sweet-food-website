# Database Design

> **Owner of:** physical schema conventions, tables, keys, indexes, constraints. Logical meaning of entities: [DOMAIN-MODEL.md](DOMAIN-MODEL.md). Isolation mechanics: [MULTITENANCY.md](MULTITENANCY.md).

## 1. Conventions

- SQL Server, one database `OrakWeb`. Collation `Persian_100_CI_AS` is **not** assumed available on all hosts; use database default collation `Latin1_General_100_CI_AS_SC_UTF8` if UTF-8 collation supported, else `Latin1_General_100_CI_AS` with `nvarchar` everywhere. **Always `nvarchar`, never `varchar`.** The collation is applied when the database is created (`deploy/sql/create-database.sql`), not by a migration. Verified at F-FND-03 on SQL Server 2022 (container) and LocalDB; re-verify on the production host (Q-05).
- One **schema per module**: `platform`, `identity`, `content`, `media`, `forms`, `bakery`, `cooking`, `shop`. Table names plural PascalCase (`content.Pages`). Columns PascalCase.
- PK: `Id uniqueidentifier` (UUIDv7 from code, clustered index on `Id`). Note: SQL Server orders `uniqueidentifier` by its last bytes, so v7 values are **not** inserted sequentially there and the index will fragment. Accepted at the expected volumes (§4); revisit before any high-volume table. 
- Tenant-owned tables: `TenantId uniqueidentifier NOT NULL`. A **composite unique key `(TenantId, Id)`** is declared on tenant-owned parents so child tables can use composite FKs `(TenantId, ParentId) → (TenantId, Id)`, guaranteeing at DB level that a child can never point at another tenant's parent. Used for all intra-module parent/child relations. Cross-module references are plain `Guid` columns without FK (documented per table).
- Every index on a tenant-owned table starts with `TenantId`.
- Audit columns: `CreatedAt datetime2(3)` UTC, `CreatedBy uniqueidentifier NULL`, `UpdatedAt`, `UpdatedBy`. Concurrency: `RowVersion rowversion` where noted.
- Enums stored as `tinyint`/`smallint` via EF value conversion **with a CHECK constraint**; the numeric values are fixed in code and never reordered. (String storage is avoided for index size.)
- JSON columns: `nvarchar(max)` + `CHECK (ISJSON(col) = 1)`.
- Soft delete (`IsDeleted bit`) only on `MediaAsset`; filtered index `WHERE IsDeleted = 0` for unique constraints.
- FK delete behaviour: `NO ACTION` by default; `CASCADE` only for pure owned children (`PageVersion`, `MenuItem`, `ProductImage`, `BranchOpeningHours`, `CurriculumSection/Item`, `MediaVariant`, `SubmissionNote`, `ShopProductVariant`, `ShopProductImage`, `ShopProductMatch`, `OrderLine`, `DiscountTier`, `DiscountTarget`, `BuyerSession`, `BuyerAddress`) and for `BuyerFavorite`, which goes with its buyer and with its product.
- Max lengths: names 200, slugs 200, short text 500, URLs 2048, phone 20, mobile 11, email 256.

## 2. Tables

Legend: **UQ** unique, **IX** index. All IX/UQ on tenant-owned tables are prefixed with `TenantId` (shown as `T`).

### platform
| Table | Key columns / constraints |
|---|---|
| `Tenants` | `Slug` UQ, 63 (one DNS label; exception to the 200 slug length of §1); `Status`; `Vertical` (CHECK: one of the values of the enum, so a new vertical needs a migration) |
| `TenantDomains` | `Hostname` UQ (global, lower-case, punycode); IX `(TenantId)`; filtered UQ `(TenantId) WHERE IsPrimary=1 AND Status=Active`; IX `(Status, LastCheckAt)` for poller |
| `Plans` | `Code` UQ; `LimitsJson` |
| `Subscriptions` | UQ `(TenantId)` (one current); IX `(Status, CurrentPeriodEnd)` |
| `SubscriptionPayments` | IX `(SubscriptionId, PaidAt)` |
| `AuditLogs` | IX `(TenantId, At DESC)`, IX `(ActorUserId, At DESC)`, IX `(At DESC)` for the SuperAdmin's list of all tenants; append-only (no UPDATE/DELETE permission for app login — enforced via DB role in prod) |
| `CacheInvalidations` | PK `Id` bigint identity (read by the poller of the public app); IX `(CreatedAt)` for the hourly cleanup of rows older than 24 h; tenant-prefixed IX `(T, Id)`; [ADR-0014](adr/ADR-0014-cross-app-cache-invalidation.md) |
| `PlatformSettings` | `SingletonKey` UQ with CHECK `= 1`, so there is one row at most; `FooterCreditText` 80, `FooterCreditLink` 300, `SupportPhone` varchar 11, `SupportLink` 300 |

### identity
| Table | Notes |
|---|---|
| `Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims` | ASP.NET Identity standard, schema `identity`, PK `Guid`. `Users.TenantId` nullable, IX `(TenantId)`; UQ normalized `UserName` (global: one account per mobile, A-05) |
| *(note)* | `UserName` `nvarchar(11)` (canonical mobile), `DisplayName` 200, `Email` 256, `PhoneNumber` 20, login/token key columns 128. `MustChangePassword` `bit` not null, default 0. Claim, login, token and role-membership rows are pure owned children, so their FKs keep Identity's `CASCADE` |
| *(note)* | `DataProtectionKeys` lives in the `platform` schema and is shared by both apps ([ADR-0004](adr/ADR-0004-separate-cms-and-public-hosts.md)) |

### content
| Table | Key columns / constraints |
|---|---|
| `SiteSettings` | UQ `(T)` (1:1); `RowVersion`; `SocialLinksJson`, `ThemeTokensJson` JSON-checked |
| `Pages` | UQ `(T, Slug)`; filtered UQ `(T) WHERE Type = Home`; IX `(T, Status)`; `DraftVersionId`, `PublishedVersionId` nullable (no FK cycle: validated in code, FK `(T, Id)` composite to `PageVersions` added with `NO ACTION`) |
| `PageVersions` | UQ `(T, PageId, VersionNumber)`; filtered UQ `(T, PageId) WHERE State = Draft`; filtered UQ `(T, PageId) WHERE State = Published`; `RowVersion`; `BlocksJson` JSON-checked |
| `Menus` | UQ `(T, Location)` |
| `MenuItems` | IX `(T, MenuId, SortOrder)`; CHECK link columns consistent with `LinkType` |
| `Redirects` | UQ `(T, FromPath)` |

### media
| Table | Key columns / constraints |
|---|---|
| `MediaAssets` | covering IX `(T, IsDeleted, CreatedAt DESC)`, with `IsPrivate`, also for the used storage; IX `(T, Sha256)` (duplicate detection hint, not unique) |
| `MediaVariants` | UQ `(T, MediaAssetId, Name, Format)` |
| `MediaUsages` | UQ `(T, MediaAssetId, OwnerType, OwnerId)`; IX `(T, OwnerType, OwnerId)` |

### forms
| Table | Key columns / constraints |
|---|---|
| `FormSubmissions` | UQ `(T, ReferenceCode)`; IX `(T, Status, SubmittedAt DESC)`; IX `(T, Type, SubmittedAt DESC)`; IX `(T, IsRead)` filtered `WHERE IsRead=0`; `PayloadJson` JSON-checked |
| `SubmissionNotes` | IX `(T, SubmissionId, CreatedAt)` |
| `FormSettings` | UQ `(T, Type)` |
| `OutboxMessages` | IX `(TenantId, Status)`; IX `(Status, NextAttemptAt)` (worker scans across tenants through an explicit cross-tenant outbox reader — one of the few permitted `IgnoreQueryFilters` sites, listed in MULTITENANCY.md) |

### bakery
| Table | Key columns / constraints |
|---|---|
| `ProductCategories` | UQ `(T, Slug)`; IX `(T, Status, SortOrder)` |
| `Products` | UQ `(T, Slug)`; IX `(T, CategoryId, Status, SortOrder)`; IX `(T, IsFeatured)` filtered; composite FK `(T, CategoryId)` |
| `ProductImages` | IX `(T, ProductId, SortOrder)`; filtered covering UQ `(T, ProductId) WHERE IsCover=1`; `MediaAssetId` plain Guid |
| `Branches` | IX `(T, Status, SortOrder)`; filtered UQ `(T) WHERE IsMain=1` |
| `BranchOpeningHours` | UQ `(T, BranchId, DayOfWeek)`; CHECK (`IsClosed=1` OR `OpensAt<ClosesAt`) |

### cooking
| Table | Key columns / constraints |
|---|---|
| `InstructorProfiles` | UQ `(T)` |
| `Specialties`, `ExperienceEntries` | IX `(T, SortOrder)` |
| `CourseCategories` | UQ `(T, Slug)` |
| `Courses` | UQ `(T, Slug)`; IX `(T, CategoryId, Status, SortOrder)`; composite FK `(T, CategoryId)` |
| `CurriculumSections` | IX `(T, CourseId, SortOrder)`; composite FK `(T, CourseId)` |
| `CurriculumItems` | IX `(T, SectionId, SortOrder)`; composite FK `(T, SectionId)` |

### shop
Money `decimal(18,0)` Rial, quantity `decimal(9,2)`.

| Table | Key columns / constraints |
|---|---|
| `ShopSettings` | UQ `(T)`; CHECK `LowStockQuantity > 0`, `DepositPercent` 10 to 90 |
| `LengthGuides` | UQ `(T)`; `NumbersJson` 4000, CHECK `ISJSON` |
| `ShopCategories` | UQ `(T, Slug)`; IX `(T, Status, SortOrder)` |
| `ShopProducts` | UQ `(T, Slug)`; IX `(T, CategoryId, Status, SortOrder)`; covering IX `(T, Status, CreatedAt DESC)` for the lists of the site; composite FK `(T, CategoryId)`; CHECK `UnitPriceRial > 0`, `MinQuantity > 0`, `QuantityStep > 0`, `LowStockQuantity >= 0`, `AskedMeasures` 0 to 255, `Fit`, `Stretch`, `Sheerness` in their lists, `SewingExtraRial > 0`; composite FK `(T, SizeChartId)` `NO ACTION` |
| `StockAlerts` | UQ `(T, VariantId, Mobile)`; covering IX `(T, CreatedAt)` for the limits and for forgetting; composite FK `(T, VariantId)` `CASCADE` |
| `SizeCharts` | UQ `(T, Name)`; `RowsJson` 4000, CHECK `ISJSON`; CHECK `Kind` |
| `ShopProductMatches` | IX `(T, ProductId, SortOrder)`; composite FKs to both products, `NO ACTION` for the matched one, which is therefore taken off first when that one is deleted; CHECK that they differ |
| `ShopProductVariants` | covering IX `(T, ProductId, SortOrder)`; CHECK `StockQuantity >= 0` |
| `ShopProductImages` | IX `(T, ProductId, SortOrder)`; filtered UQ `(T, ProductId) WHERE IsCover=1`; `MediaAssetId` plain Guid |
| `ShippingMethods` | IX `(T, IsActive, SortOrder)`; CHECK `PriceRial >= 0`; CHECK `FreeFromRial` is NULL, or > 0 and not `IsPaidToCarrier` |
| `Orders` | UQ `(T, ReferenceCode)`; UQ `(T, AccessToken)`; UQ `(T, CheckoutId)`; IX `(T, Status, CreatedAt DESC)`; IX `(T, CreatedAt DESC)` for the list; covering IX `(T, Mobile)`; IX `(T, BuyerId)`; filtered covering IX `(T, PaidAt) WHERE PaidAt IS NOT NULL` for the reports; composite FK `(T, BuyerId)` `NO ACTION`; composite FKs `(T, CodeDiscountId)` and `(T, CartDiscountId)` `NO ACTION`, each with a filtered covering IX; CHECK `DiscountRial` between 0 and `ItemsTotalRial`; CHECK `TotalRial = ItemsTotalRial - DiscountRial + ShippingPriceRial`; CHECK `RestRial` and `KeptRial` between 0 and `TotalRial`; filtered IX for the orders that owe something |
| `OrderLines` | covering IX `(T, OrderId, LineNumber)`; composite FK `(T, OrderId)`; composite FKs to product, variant and discount `NO ACTION`; filtered covering IX `(T, DiscountId)`; CHECK `Quantity > 0`, `ListPriceRial >= UnitPriceRial`, `OrderDiscountRial` between 0 and `LineTotalRial` |
| `SewingSteps` | UQ `(T, OrderLineId, Stage)`; composite FK `(T, OrderLineId)` `CASCADE`; CHECK `Stage` 1 to 4 |
| `SewingPhotos` | IX `(T, SewingStepId, SortOrder)`; UQ `(T, MediaAssetId)`; composite FK `(T, SewingStepId)` `CASCADE`; `MediaAssetId` plain Guid |
| `ProductReviews` | UQ `(T, ProductId, Mobile)`; IX `(T, Status, ProductId, WrittenAt)` with `Rating` and `Fit`, for the averages, the lists and the count of the waiting ones; IX `(T, OrderLineId)`; composite FK `(T, OrderLineId)` `CASCADE`, `(T, ProductId)` `NO ACTION`; CHECK `Rating` 1 to 5, `Fit` 1 to 3, `Status` 1 to 3 with a `RejectReason` exactly for 3 |
| `OrderPayments` | UQ `(T, GatewayReference)`; filtered UQ `(T, OrderId, IsRest) WHERE Status = Succeeded AND RequiresRefund = 0`; filtered IX `(T, NextCheckAt) WHERE NextCheckAt IS NOT NULL` and `(T, DeliveryReportAt) WHERE DeliveryReportAt IS NOT NULL` for the worker, which goes through each shop by itself; filtered covering IX `(T, RefundedAt, OrderId) WHERE RequiresRefund = 1` and `(T, OrderId) WHERE GivenUpAt IS NOT NULL` for the orders that need action; filtered covering IX `(T, VerifiedAt)` for the report of payments; composite FK `(T, OrderId)` `NO ACTION` |
| `OrderEvents` | IX `(T, OrderId)`; IX `(T, Kind, CreatedAt)`; composite FK `(T, OrderId)` |
| `OrderReturns` | IX `(T, OrderId)`; IX `(T, CreatedAt)`; covering IX `(T, RefundedAt, OrderId)`; composite FK `(T, OrderId)`; CHECK `AmountRial >= 0`, `OffRestRial` 0 to `AmountRial` |
| `OrderReturnLines` | IX `(T, OrderReturnId)`; IX `(T, OrderLineId)`; composite FKs to the return and the order line; CHECK `Quantity > 0`, `AmountRial >= 0` |
| `Discounts` | filtered UQ `(T, Code) WHERE Code IS NOT NULL`; IX `(T, Kind, IsActive, EndsAt)`; CHECKs: a code only for `Code`, a unit only for `Quantity`, a percentage of at most 90, `EndsAt > StartsAt`, limits > 0 |
| `DiscountTiers` | UQ `(T, DiscountId, FromQuantity)`; composite FK `(T, DiscountId)` `CASCADE`; CHECK `FromQuantity > 0`, `Percent` 1 to 90 |
| `DiscountTargets` | IX `(T, DiscountId)`, `(T, CategoryId)`, `(T, ProductId)`; composite FKs to discount, category and product, all `CASCADE`; CHECK exactly one of category and product |
| `Buyers` | UQ `(T, Mobile)` |
| `BuyerSessions` | UQ `(T, TokenHash)`; IX `(T, BuyerId)`; composite FK `(T, BuyerId)` `CASCADE`. Expired rows go with the next sign-in of the buyer |
| `BuyerAddresses` | IX `(T, BuyerId, LastUsedAt)`; composite FK `(T, BuyerId)` `CASCADE` |
| `BuyerFavorites` | UQ `(T, BuyerId, ProductId)` including `AddedAt`; IX `(T, ProductId)`, for the deletion of a product; composite FKs `(T, BuyerId)` and `(T, ProductId)`, both `CASCADE` |
| `StorePages` | UQ `(T, Slug)` |

### studio

| Table | Key columns / constraints |
|---|---|
| `StudioSettings` | UQ `(T)`; CHECK `LinkDays` 1 to 90, `ISJSON(FiguresJson)`; composite FK to the showreel `NO ACTION` |
| `Offerings` | UQ `(T, Slug)`; IX `(T, Status, SortOrder)` |
| `PortfolioItems` | UQ `(T, Slug)`; IX `(T, Status, SortOrder)`, `(T, OfferingId)`, `(T, FilmId)`; composite FKs to offering and film `NO ACTION` |
| `PortfolioImages` | covering IX `(T, ItemId, SortOrder)`; composite FK `CASCADE`; `MediaAssetId` plain Guid |
| `Films` | IX `(T, SortOrder)`, `(T, OfferingId)`; filtered UQ `(T, FileId)`; CHECK: a file or an address, by `Source` |
| `Testimonials`, `CommonQuestions`, `TeamMembers` | IX `(T, SortOrder)` |
| `StudioRequests` | UQ `(T, ReferenceCode)`, `(T, FormId)`; IX `(T, Status, CreatedAt DESC)`, `(T, CreatedAt)`, `(T, Mobile)`, `(T, OfferingId)`; filtered IX `(T, FollowUpOn)` and `(T, AutomationNextAt)` |
| `StudioRequestEvents` | IX `(T, RequestId)`; composite FK `CASCADE` |
| `ViewingLinks` | UQ `(T, Token)`; IX `(T, RequestId)`; composite FK `CASCADE` |
| `ViewingLinkFilms` | UQ `(T, LinkId, FilmId)`; IX `(T, FilmId)`; composite FK to the link `CASCADE`, to the film `NO ACTION` (deleting a film takes it out of links first) |

## 3. Migrations

- Single migration history in `Orak.Persistence`; one migration per feature PR that changes schema; migration names `YYYYMMDD_Feature`.
- **Expand/contract** for any breaking change (add nullable → backfill → switch code → drop in a later release). A new required column needs a default that the CHECK constraints of its table accept, or the previous version cannot insert any more. `20261223154247_Discounts` breaks this: `OrderLines.ListPriceRial` defaults to 0 and must not be below the price, so the version before it takes no orders on the new schema. Until every migration keeps the rule, an update closes the sites ([DEPLOYMENT.md](../06-development/DEPLOYMENT.md) §13.3).
- Hosts get an **idempotent SQL script** (`dotnet ef migrations script --idempotent`), run with `sqlcmd -I -b -f 65001` after a backup ([DEPLOYMENT.md](../06-development/DEPLOYMENT.md) §12 and §13). It skips what is applied, and each migration has its own transaction. The apps never migrate at their start; with a pending migration `/health/ready` answers 503.
- Seed data (roles, default `Plan`) via idempotent `IDataSeeder`s run by a CLI command, not migrations. Themes are code, and so are the reserved tenant slugs (a constant following [ADR-0003](adr/ADR-0003-host-based-tenant-resolution.md)), not seed data.
- Every migration is reviewed for: tenant column, composite keys, indexes prefixed with `TenantId`, CHECK constraints.

## 4. Performance notes

- Expected volumes are small per tenant (≤ 10⁴ rows per table typical). Indexes above are sufficient; no partitioning. Tried on 2026-12-24 with 21 shops, the largest with 3,000 products and 40,000 orders: each page of the panel that is opened daily reads in under 100 ms, the sales report of a whole year in about a second.
- "Covering" means that the index includes the other columns its query reads (`IncludeProperties` in the configuration). Without them SQL Server reads the whole table as soon as a query finds more than about one row in a hundred. A new column in such a query belongs in the index too.
- Public read paths use `AsNoTracking` + projection; hot pages served from output cache.
- JSON `BlocksJson` is read whole; never queried by content in MVP.
- Avoid `Contains` on large GUID lists (batching ≤ 500).
- Set `READ_COMMITTED_SNAPSHOT ON` to prevent reader/writer blocking.

## 5. Backup-relevant facts

Full recovery model recommended in production for point-in-time restore (see [DEPLOYMENT.md](../06-development/DEPLOYMENT.md) §Backups). `DataProtectionKeys` is critical: losing it invalidates auth cookies and preview tokens (not data).
