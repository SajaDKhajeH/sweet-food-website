# ADR-0005: Page Content Stored as Versioned JSON Blocks

- Status: Accepted
- Date: 2026-12-12

## Context
Pages are assembled from reusable blocks. We need draft/published separation, history, rollback, and schema evolution without a table per block type.

## Decision
- A `Page` has many immutable-once-published `PageVersion` rows. Each version stores `BlocksJson` (an ordered array of block instances) in an `nvarchar(max)` column validated with `ISJSON`.
- Each block instance: `{ "id": guid, "type": "Hero", "schemaVersion": 1, "props": { ... } }`. Nesting is limited to one level of sections → blocks (no arbitrary tree) in MVP.
- Block types are **defined in code** (`IBlockDefinition` registry: key, display name, required module, props schema, default props, schema version, upgrader). Tenants cannot define block types.
- Props are validated server-side against the block definition on save **and** on publish. Unknown block types or props are rejected; rich text is sanitized on save.
- References to entities (Product, Course, MediaAsset) are stored as `Guid` ids and **resolved at render time** within the tenant filter (never embed copies of data).
- Published rendering reads the published version only. Draft is edited in place (optimistic concurrency via `RowVersion`); **Publish** = validate draft → create new `Published` version, mark old published as `Superseded`.
- Schema evolution: `schemaVersion` + `IBlockUpgrader` run lazily when a version is loaded for editing; stored published JSON is not rewritten silently.

Details: [BLOCK-SYSTEM.md](../../03-design/BLOCK-SYSTEM.md).

## Consequences
- (+) Flexible, no migrations per block change, easy history.
- (−) No relational integrity for referenced ids inside JSON → render-time resolution must tolerate missing references (block renders nothing / placeholder) and CMS shows "broken reference" warnings.
- (−) Querying inside JSON is avoided; search index of page text is out of MVP.
