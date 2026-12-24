# ADR-0024: Shops With and Without Fabric

- Status: Accepted
- Date: 2026-12-24
- Amends: [ADR-0006](ADR-0006-one-vertical-per-tenant.md) (one module per vertical) and [ADR-0015](ADR-0015-shop-vertical-and-online-payment.md) §1 (one kind of shop).

## Context
The product owner wants to choose for each new customer whether the site is a shop and, if so, whether it sells fabric. A shop that does not must not see anything about fabric. The shop module was written for a fabric seller: sale by the metre, the width, the tape measure, the guide of lengths and many texts. The fabric shop that exists and its panel must stay exactly as they are.

## Decision
1. **Two verticals, one module.** `Vertical.Shop` is renamed to `FabricShop` and keeps its value 3, so no row changes. `GeneralShop = 5` is new. Both have `VerticalModule.Shop`.
2. **`VerticalModule.Fabric`** stands for what only a fabric shop needs. It has no project of its own: its code stays in `Orak.Modules.Shop`. What a tenant has is still a pure function of its vertical, as ADR-0006 asks; there is no flag and no column.
3. **Code asks for the module, not for the vertical.** Background jobs list tenants by module, the starter content belongs to a module, and pages ask `TenantModules`. So a shop of either kind has its payments reconciled.
4. **A general shop sells by the piece.** The services refuse the metre and drop a width, whatever the form sends. The guide of lengths is not found there.
5. **A text that names fabric has a second one** for other shops: `….General` in the resources, `withoutFabric` in the help and in the starter pages, `-general` for a picture of the help. The texts of the fabric shop are the first ones and did not change.
6. **The Super Admin answers questions, not a list of verticals.** "Is it a shop?" and "Does it sell fabric?". For a site that is no shop, the form offers only kinds that are finished.

## Consequences
- (+) Nothing changes for the fabric shop, not even a row in the database. The migration only allows the new value.
- (+) The rename makes the compiler point at every place that meant "any shop".
- (−) The kind of a site cannot be changed after it was made, as before (ADR-0006).
- (−) A shop that sells mostly other things and a little fabric has to be a fabric shop.
- (−) Whoever writes a text of the shop has to think of both kinds. Tests look for words of fabric in the help and in the `.General` texts, and on the pages of a general shop.

## Rejected
- **A column `SellsFabric` on the tenant or in `ShopSettings`:** a feature flag, which ADR-0006 rules out; and every page would fail until the migration has run.
- **Keeping the name `Shop` for the fabric shop:** `Vertical == Shop` would go on compiling and silently leave out the other shops, for instance when payments are reconciled.
- **A second module project for general shops:** two carts and two checkouts to keep safe.
