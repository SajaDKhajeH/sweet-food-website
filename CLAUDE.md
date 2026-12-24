# CLAUDE.md

Entry point for Claude Code. Rules, the document map and verified commands live in AGENTS.md (imported below); this file only adds orientation and local know-how. Do not copy rules here.

@AGENTS.md

## Orientation

ORAK Web Platform: multi-tenant website SaaS (Persian/RTL, Iran). Two apps over one SQL Server database: `Orak.Web.Public` (Razor Pages, tenant sites) and `Orak.Web.Cms` (Blazor Server + MudBlazor).

**Progress and the next feature:** [ROADMAP.md, "Progress"](docs/07-project-management/ROADMAP.md#progress).

| Looking for | Where |
|---|---|
| Tenancy (context, filters, write guard) | `src/Orak.SharedKernel/Tenancy/`, `src/Orak.Persistence/OrakDbContext.cs`, `src/Orak.Persistence/Tenancy/` |
| Host composition shared by both apps (logging, options, health, errors, culture) | `src/Common.Web/` (linked source, not a project) |
| Persian text, mobile, slug, Jalali | `src/Orak.SharedKernel/Text/`, `Time/` |
| Site of a studio: private films and their door | `src/Orak.Modules.Studio/Services/Viewing*.cs`, `src/Orak.Web.Public/FilmEndpoints.cs`, `Pages/Studio/` |
| UI strings | `src/Common.Web/SharedResource.resx`, used as `L["Area.Context.Meaning"]` |
| Architecture rules as tests | `tests/Orak.ArchitectureTests/` |
| Isolation release gate | `tests/Orak.IntegrationTests/TenantIsolationTests.cs` |

## Agent workflow

Project subagents live in `.claude/agents/` (`planner`, `implementer`, `tester`, `reviewer`). `/feature F-XXX-NN` (or `/feature next`) runs them in order and opens one PR per feature; see `.claude/skills/feature/SKILL.md`. The PR body follows `.github/pull_request_template.md`. Subagents cannot start other subagents, so the main session always orchestrates.

## First run on a machine

Needs .NET SDK 10 (`global.json`), SQL Server LocalDB or another SQL Server, and Docker (running) for the integration tests.

```bash
dotnet tool restore
dotnet restore OrakWebPlatform.sln
sqlcmd -S "(localdb)\MSSQLLocalDB" -b -i deploy/sql/create-database.sql
dotnet ef database update -p src/Orak.Persistence -s src/Orak.Web.Cms
dotnet run --project src/Orak.Web.Cms      # http://localhost:5001 - start first: it creates the media root
dotnet run --project src/Orak.Web.Public   # port 5000; the site of a tenant is http://{slug}.orak.localhost:5000, any other host gets 404
# A first site to work with: `create-tenant` in AGENTS.md, Commands
```

## Adding a tenant-owned entity

1. Derive from `Entity`, implement `ITenantOwned` with `public Guid TenantId { get; private set; }`.
2. Put an `IEntityTypeConfiguration<T>` in the module's `Persistence/` folder: schema from `Schemas`, indexes starting with `TenantId`, alternate key `(TenantId, Id)` on parents, composite FKs. Do not add query filters; the context does.
3. Add a migration. The isolation suite picks the entity up automatically; if its CHECK constraints reject generated data, add an entry to `TenantEntityFactory.Customizations`.

A module with its first entity needs no extra wiring: its assembly is already scanned.

## Traps already hit

- `dotnet test` uses Microsoft.Testing.Platform: pass `--project <dir>` or `--solution OrakWebPlatform.sln`, not a bare path.
- If a configured NuGet mirror fails with `402 Payment Required`, restore once with `--source https://api.nuget.org/v3/index.json`; do not add a repo `nuget.config` (machines choose their own sources).
- `\uXXXX` escapes typed through an editing tool can arrive as literal (sometimes invisible) characters. Check the file; `Code_HasNoPersianLiterals` fails on Arabic-script ones.
- Database collation is set at creation time only. `ALTER DATABASE ... COLLATE` inside a migration broke pooled connections.
- LocalDB auto-closes databases, so `sys.databases.collation_name` can read `NULL`; use `DATABASEPROPERTYEX` while connected.
- The CMS cannot render without the database (antiforgery reads the shared key ring).
