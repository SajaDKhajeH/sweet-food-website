# Business Model

> Pricing, plan tiers, trial length and expiry policy are **not decided** (Q-01, Q-02). This document defines the *mechanism* (what a plan can limit, how status behaves) so the system can be built and values configured later. Do not hard-code values.

## 1. Model

Subscription-based SaaS. Each `Tenant` has exactly one current `Subscription` to a `Plan`. Revenue = recurring fees. Billing period lengths (monthly/annual) are TBD (Q-01).

## 2. Plan limit dimensions (keys in `Plan.LimitsJson`)

| Key | Meaning | Enforced by |
|---|---|---|
| `maxPages` | Standard pages count | Content |
| `maxMediaStorageMb` | Sum of `MediaAsset` + variants size | Media |
| `maxProducts` | Products (Bakery, Shop) | Bakery, Shop |
| `maxCourses` | Courses (Cooking Teacher) | CookingTeacher |
| `maxBranches` | Branches (Bakery) | Bakery |
| `maxUsers` | Active users per tenant | Identity |
| `customDomainAllowed` | Whether a `Custom` `TenantDomain` can be added | Platform |
| `maxCustomDomains` | Number of custom domains | Platform |
| `maxSubmissionsPerMonth` | Soft limit on stored submissions | Forms |
| `maxSmsPerMonth` | Owner-notification SMS per calendar month (OTP not counted); when exceeded, notifications fall back to email/inbox and the owner sees a warning | Forms |
| `removeBranding` | Hide the "Powered by ORAK" footer link | Public |

Missing key = unlimited is **forbidden**; a missing key is a configuration error that fails plan validation. Values: TBD (Q-01). Seed: one `Trial` plan with generous placeholder values for development.

## 3. Subscription lifecycle

States and transitions: see `SubscriptionStatus` in [DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md).

```mermaid
stateDiagram-v2
  [*] --> Trialing: tenant provisioned
  Trialing --> Active: payment recorded
  Trialing --> Expired: trial ends
  Trialing --> Cancelled: owner/admin cancels
  Active --> PastDue: period ended, unpaid
  PastDue --> Active: payment recorded
  PastDue --> Expired: grace period over
  Expired --> Active: renewal
  Active --> Cancelled: owner/admin cancels
  Cancelled --> Active: reactivated
```

A background job (`SubscriptionStatusWorker`, daily and at startup) moves statuses by date. Grace-period length is TBD (Q-02).

**Effects (assumption A-16, pending Q-02):**

| Status | Public site | CMS |
|---|---|---|
| `Trialing`, `Active` | online | full |
| `PastDue` | online | full + banner "payment due" |
| `Expired` | online | read-only (publish disabled; submissions still receivable and viewable) |
| `Cancelled` | online until period end, then as `Expired` | as `Expired` |
| Tenant `Suspended` (admin action, any reason) | 503 "temporarily unavailable" page | login blocked |

Making the public site go offline on expiry is a policy choice that could harm tenants' businesses; do not implement without Q-02 answered.

## 4. Billing mechanics

- **MVP (A-10):** Super Admin records `SubscriptionPayment` (`Method=Manual`) after offline/bank payment and sets period dates; system extends `CurrentPeriodEnd` and moves status.
- **Later (Q-09):** gateway integration behind `IPaymentGateway` (initiate → redirect → verify callback), creating `SubscriptionPayment` rows with `GatewayReference`. Invoice/tax requirements: Q-08.
- Currency unit (Rial vs Toman) displayed in UI: TBD; stored as integer amount + `Currency` code.

## 5. Metrics to track (operator dashboard, post-MVP)

Active tenants by vertical/plan, trial→paid conversion, churn, submissions per tenant, storage per tenant. MVP shows only counts in the Super Admin tenant list.

## 6. Pricing-related unknowns checklist

Plan names/prices · trial length · annual discount · grace period · refund policy · whether "Powered by ORAK" removal is paid · overage handling (hard block vs soft warning) → all tracked under Q-01/Q-02. Default enforcement behaviour for limits: **hard block with a clear Persian message** at creation time; existing data is never deleted automatically.
