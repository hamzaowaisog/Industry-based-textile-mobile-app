---
title: LedgerPal — Phases, Epics & Stories
inputDocuments:
  - _bmad-output/planning-artifacts/prd.md
  - _bmad-output/planning-artifacts/architecture.md
lastUpdated: "2026-12-21"
replaces: "v1 HamzaTex epic breakdown (in git history)"
---

# LedgerPal — Phases, Epics & Stories

This is the build tracker. Phase H makes v1 solid. Phases 1–7 deliver v2 (PRD v2 §8, Architecture v2 §19). Phase 5B comes after launch.

**Status:** `☐` todo · `◐` in progress · `☑` done · `⊘` dropped (with reason). Update the Status cell when a story moves.

**Story IDs:** `<phase>.<epic>.<story>` (e.g. `H.1.2`, `3.4.1`). Branches, commits and PRs name the story ID.

---

## 0. Engineering rules (every story must pass these)

### 0.1 Definition of Done

1. **Follows the existing conventions.** Backend follows root `CLAUDE.md` (Layer Conventions; `Response<T>`; `BaseController`; FluentValidation only; `[Produces]`, `<summary>` and `[ProducesResponseType]` on every controller/action; `<summary>` on every service interface and method; PDF config for list endpoints; `PagedList` for lists). Frontend follows `frontend/CLAUDE.md` (screen → component → hook → core; sub-components are folders, not `render*` functions; types in `src/types/` as `type`; arrow functions; constants in `AppConstants`; yarn).
2. **EF Core only.** No `FromSql*`, `ExecuteSql*` or `SqlQuery*` in application code. After H.1.3 an analyzer turns this into a build error. Use LINQ, `ExecuteUpdateAsync` / `ExecuteDeleteAsync` for set-based or atomic updates, and concurrency tokens for conflicts. **The only exceptions:** RLS and role DDL inside migrations, and the one `set_config` in `BusinessConnectionInterceptor` (Architecture AD-29).
3. **Optimised queries:**
   - Read paths use `AsNoTracking()` and project to the DTO with `Select`. No `Include` just to map a DTO.
   - Filters and aggregates run in the database. No `ToList()` followed by filtering in memory.
   - No query inside a loop. Batch with `Where(ids.Contains(x.Id))` and a dictionary.
   - Every list is paginated (`PagedList`, max 100) or bounded by design (lookups).
   - New filter or sort columns get an index in the same migration.
4. **No timers as workarounds:**
   - No `setTimeout` / `setInterval` / `Task.Delay` / `Thread.Sleep` to wait for something, sequence work or hide a race.
   - Use real events instead: promises, React Query state, navigation events, Reanimated `withDelay` for animation.
   - Time-based UX exists only in shared hooks: `useDebouncedValue` (search) and `useCountdown` (OTP resend).
   - Background schedules use one `PeriodicTimer` in the jobs host.
   - I/O safety timeouts (HTTP, SMTP) stay: they stop hangs and are not waits.
5. **Reuse before writing:**
   - Search for an existing helper, hook, component or service before adding one (`BaseController`, `DbContextExtensions`, `PagedList`, `useDebouncedValue`, `useRefreshOnFocus`, `usePdfDownload`, `AppConstants`, theme tokens).
   - If you would copy a block a second time, extract it instead.
   - No abstraction with one user.
6. **No code smells:**
   - No magic ids: use enums or constants in one place.
   - No hard-coded currency or locale.
   - No `any`.
   - No `console.*` outside the error boundary.
   - No inline `style={{}}`.
   - No hex colours outside `src/theme`.
   - No dead endpoints or files.
   - No duplicated constants.
7. **Checked:**
   - Backend builds with zero new warnings.
   - Tests pass once the test project exists (H.5).
   - A non-trivial rule (money, stock, auth, tenancy) leaves at least one test behind.
   - Swagger shows the endpoint with correct response types.
   - `graphify update .` runs after code changes.
8. **Reviewed before push.** Claude commits on the story branch, the user reviews the code, and only then Claude pushes and opens the PR (§0.3).

### 0.2 Phase overview

| Phase | Name | Epics | Stories | Depends on |
|---|---|---|---|---|
| H | v1 hardening (before v2) | 5 | 31 | — |
| 1 | Multi-tenant foundation | 7 | 32 | H |
| 2 | Generalize the domain | 4 | 12 | 1 |
| 3 | Accounting upgrade | 12 | 33 | 2 |
| 4 | Identity & global readiness | 7 | 22 | 1 (4B, 4F anytime) |
| 5A | Mobile app v2 (every role) | 9 | 36 | 1, tracks 2–4 |
| 6 | Operate & harden | 5 | 14 | runs alongside 3–5 |
| 7 | Launch (mobile) | 3 | 9 | 1–4, 5A, 6 |
| 5B | Web dashboard (after launch) | 4 | 13 | 7 |
| | **Total** | **56** | **202** | |

```mermaid
flowchart LR
    H["Phase H<br/>v1 hardening"] --> P1["Phase 1<br/>tenancy + auth + flags"]
    P1 --> P2["Phase 2<br/>domain"]
    P2 --> P3["Phase 3<br/>accounting"]
    P1 --> P4["Phase 4<br/>identity & global"]
    P3 --> P4G["4G share links"]
    P1 --> P5A["Phase 5A<br/>mobile v2"]
    P3 --> P5A
    P4 --> P5A
    P5A --> P6["Phase 6<br/>operate"]
    P6 --> P7["Phase 7<br/>launch"]
    P7 --> P5B["Phase 5B<br/>web"]
```

### 0.3 Git workflow

```mermaid
flowchart LR
    S["story/H.5.1-test-project"] -->|"PR, squash"| QA["hamzaTex/Qa<br/>integration + QA"]
    QA -->|"release PR when an epic is verified"| M["main<br/>production + public mirror"]
    QA -. "from Phase 1" .-> V2["v2<br/>long-lived until cut-over"]
    S2["story/1.2.3-…"] -->|"PR, squash"| V2
    M -. "hotfix merged back" .-> QA
    V2 -->|"cut-over (Phase 1.7)"| M
```

1. **One branch per story:** `story/<ID>-<short-slug>`, cut from `hamzaTex/Qa` (from Phase 1: from `v2`). Two tiny stories in the same epic may share a branch; name both IDs.
2. **Commits:** `<ID>: <what changed>` (e.g. `H.5.1: add xUnit test project with Testcontainers`).
3. **Review gate:** Claude commits locally, then stops. The user reviews the diff. Nothing is pushed before the user approves.
4. **PR:**
   - After approval, Claude pushes and opens a PR titled `[<ID>] <story name>`. The body holds the story's "done when", the checks run and the tracker status change.
   - The PR also updates this file's Status cell.
5. **Merge:**
   - Only the user merges (squash), and the branch is deleted.
   - Claude never merges.
6. **Releases:**
   - Open a PR `hamzaTex/Qa` → `main` when an epic is verified on QA. Use a merge commit, so main keeps one commit per story.
   - Hotfixes branch from `main` (`hotfix/<slug>`), PR to `main`, then get merged back into `hamzaTex/Qa` (and `v2`).
7. **v2:**
   - Phase 1 breaks the database. So from Phase 1 on, stories merge into a long-lived `v2` branch cut from `hamzaTex/Qa`.
   - `hamzaTex/Qa` is merged into `v2` weekly.
   - At cut-over (1.7.4), `v2` → `main`.
8. **Retired branches:** `hamzaTex/frontend`, `hamzaTex/backend` and `HamzaTex/Improvement` are retired once `HamzaTex/Improvement` is merged into `hamzaTex/Qa`. Stop merging long-lived branches into each other.
9. **Planning docs:** `_bmad-output/planning-artifacts/` is tracked in git. The public mirror workflow strips `_bmad-output/` before pushing.

---

## Phase H — v1 hardening (before v2)

**Goal:** v1 is clean, fast and safe before the v2 work starts. Every story below comes from a scan of the repo on 2026-12-21; file references show where.

### Epic H.1 — EF Core only, no raw SQL

| ID | Story | Done when | Status |
|---|---|---|---|
| H.1.1 | **Stock lock without raw SQL.** Replace `FromSqlInterpolated("SELECT … FOR UPDATE")` in `StockMovemetsService.cs:249`. Use an EF concurrency token on `Product` (MySQL: an `int Version` marked `IsConcurrencyToken()` and bumped on save; becomes `xmin` in Phase 1). Movements take the row lock with an atomic `ExecuteUpdateAsync` that bumps `Version`, then read the latest row: no retry loop, because under MySQL REPEATABLE READ a reload inside the order's transaction would keep returning the old snapshot. Other product writes based on an old version get a 409 "try again" | No `FromSql` in `Services/`. Two parallel sales of the last unit: exactly one succeeds, the other gets "Insufficient stock" or a retry message. Averages match the serial result | ☑ |
| H.1.2 | **Reports without SQL views.** Replace `v_client_balance`, `v_monthly_profit_loss(_hijri)` and `v_monthly_credit_debit(_hijri)` with LINQ in one `ReportQueries` static class (reusable `IQueryable` builders) used by `ReportService`, `DashboardService` and `ClientServices`. Hijri months: group by date in SQL, then map days to Hijri months in memory (≤ 366 rows a year) with `HijriDateHelper` | Report outputs are identical before and after on a copy of prod data (H.5.2). `VClientBalance` / `VMonthly*` keyless entities are deleted | ☐ |
| H.1.3 | **Remove view creation and ban raw SQL.** Delete `EnsureProfitLossViewsAsync` (`ExecuteSqlRawAsync` in `SeedData.cs:392,414`). Add a migration that drops the 5 views. Add `Microsoft.CodeAnalysis.BannedApiAnalyzers` with `BannedSymbols.txt` listing `FromSql*`, `ExecuteSql*`, `SqlQuery*` | Using a banned API fails the build. Startup creates no views | ☐ |
| H.1.4 | **Delete stale `scripts.sql`** (69 KB generated MySQL script, tracked in git) | File gone; nothing references it | ☐ |
| H.1.5 | **One delivery per order.** Status is checked before the transaction starts, so two simultaneous requests can deliver or cancel the same order or purchase twice (stock and ledger posted twice), or deliver it while its lines are being edited. Add the H.1.1 `Version` token to `Order` and `Purchase`; line edits bump it too | Tests: a simultaneous second deliver / receive / cancel, or a line edit crossing a delivery, posts nothing and gets a 409 "try again" | ☑ |
| H.1.6 | **One reversal per payment.** Same gap as H.1.5: `IsReversed` is checked before the transaction starts, so an advance payment can be reversed or corrected twice, or deleted / edited just after its reversal. Add the `Version` token to `Payment`; the reversal claims the original payment before inserting anything, so parallel reversals can't deadlock | Tests: a simultaneous second reverse / correct / delete / edit changes nothing and gets a 409 "try again", never a deadlock error | ☑ |
| H.1.7 | **Payments, ledger and allocations agree.** Editing a payment updates its ledger row (mode, category, date, Hijri date, notes). A reversed payment and its reversal can't be deleted or edited. Deliver, cancel, pay, reverse and delete lock the client row first (`LockClientsAsync`, no schema change), so parallel work can't spend one advance payment on several orders or deadlock | Tests: edited payment and ledger row match; delete / edit of a reversed pair is refused; mixed parallel work for one client never over-allocates, never leaves money on a cancelled order, never deadlocks | ☑ |

### Epic H.2 — Query performance

| ID | Story | Done when | Status |
|---|---|---|---|
| H.2.1 | **Bound every list.** Unbounded today: `ClientService.GetAllAsync`, `OrderService.GetAllAsync`, `PaymentService.GetAllAsync` / `GetAllByClientIdAsync`, `ExpenseService.GetFilteredAsync`, `InvoiceService.GetFilteredAsync`. Paginate with `PagedList`, or delete the endpoint if the app doesn't call it (check `frontend/src/core`) | No endpoint returns an unbounded list, except lookups and pickers capped by design | ☐ |
| H.2.2 | **Cache lookups.** `GET /api/Meta/all` runs ~15 queries per call (`LookupService`). Cache each list in the existing `IMemoryCache`; evict on ExpenseType / ClientType / Unit writes | Second call runs 0 queries; edits show up at once | ☐ |
| H.2.3 | **Read paths project, don't track.** Order, Purchase, Payment, Invoice, StockMovement and Transaction reads use `AsNoTracking()` + `Select` into the DTO instead of `Include` chains (today `Include` 11–15× per service, `AsNoTracking` 1–2×) | Each read is one SQL statement (checked with `ToQueryString()`); tracked loads only on write paths | ☐ |
| H.2.4 | **No queries in loops.** Order and Purchase cancel load products one at a time (`OrderService.cs:497` `FindAsync` per line; same in `PurchaseService`). Load all line products in one `Where(ids.Contains)` | Cancelling a 20-line order runs a constant number of product reads | ☐ |
| H.2.5 | **FIFO allocation reads only open documents.** `PaymentService` auto-allocation loads every delivered order/purchase of the client on each payment. Filter to documents with an outstanding amount > 0 in the query | Query cost stays flat as a client's history grows | ☐ |
| H.2.6 | **Indexes for list filters.** Check every paginated list's `Where` / `OrderBy` columns (client+date, status+date, trans_date, category, direction). Add missing composite indexes in one migration | Each list query uses an index (MySQL `EXPLAIN` run in a DB console, not in app code) | ☐ |

### Epic H.3 — Backend reuse & code smells

| ID | Story | Done when | Status |
|---|---|---|---|
| H.3.1 | **One home for lookup ids.** 71 `private const int` across services, many duplicated (`TransTypeDebit` ×6, `TransTypeCredit` ×5, `StatusCancelled` ×5, `StatusDelivered` ×3, `MovementSourceManual` ×3, `ClientTypeCustomer` ×3 …). Replace with enums in `Entities/`, following `ClientTypeEnum` | No duplicated lookup-id constants; `grep "private const int"` shows only true locals | ☐ |
| H.3.2 | **No hard-coded currency.** "PKR"/"Rs." appears 27 times (e.g. push text in `PaymentService`). One money-format helper reading a currency setting (becomes per business in Phase 1) | `grep PKR` finds only the default setting value | ☐ |
| H.3.3 | **Status codes, not message matching.** `BaseController.IsNotFound` maps 404 by comparing the message to "Not found". Add a status/error code to `Response` and map from it (prepares v2 error codes, PRD 4D) | No string comparison decides an HTTP status | ☐ |
| H.3.4 | **One user-id pattern.** Controllers mix `GetUserId()` + null check and `GetUserIdOrUnauthorized`. Pick one in `BaseController` and use it everywhere | Single pattern across all controllers | ☐ |
| H.3.5 | **Lock down `DebugController`.** Any signed-in user can trigger FCM dry-runs. Make it `AdminOnly` and Development-only | Returns 404 in Production and 403 for non-admins | ☐ |
| H.3.6 | **Fix file and class name typos.** `StockMovemetsService` → `StockMovementsService`, `ChangePasswordServies` → `ChangePasswordService`, `ProductUsar.cs` → `ProductUser.cs`, `*Services.cs` → `*Service.cs` | Names consistent; build green; Swagger unchanged | ☐ |
| H.3.7 | **Tidy `Program.cs`** (382 lines, 25 `AddScoped`). Group registrations into `AddAppServices()`, `AddAppAuth()` and `AddAppSwagger()` extension methods in `Helpers/` | `Program.cs` reads top to bottom in one screen; behaviour unchanged | ☐ |
| H.3.8 | **Upgrade MailKit and MimeKit.** 4.14.1 / 4.14.0 have known moderate advisories (NU1902: GHSA-9j88-vvj5-vhgr, GHSA-g7hc-96xr-gvvx) | No NU1902 warnings in the build; a confirmation email and an OTP email still send | ☐ |

### Epic H.4 — Frontend reuse & code smells

| ID | Story | Done when | Status |
|---|---|---|---|
| H.4.1 | **One infinite-list hook.** 10 list hooks of ~110 lines each are near copies (`useOrderList` vs `usePurchaseList` differ by ~23 lines). Extract `useInfiniteList({ queryKey, fetchPage, filters })` holding refresh, search debounce, focus refresh and paging; feature hooks keep only their filters and navigation | All 10 list screens behave as before; each feature hook ≤ ~40 lines | ☐ |
| H.4.2 | **One countdown hook.** `useVerifySignupOtp` and `useOtpVerification` repeat the same `setInterval` countdown (and likely more). Extract `useCountdown`, and merge the two OTP hooks if the rest matches | One countdown implementation | ☐ |
| H.4.3 | **Remove timer workarounds:**<br>• `ContactPickerSheet` hand-rolls a debounce → use `useDebouncedValue`<br>• `biometric/AnimatedRing` `setTimeout` without cleanup (leak) → Reanimated `withDelay`<br>• `core/contacts.ts` `withTimeout` / `yieldToJs` (`setTimeout(0)`) → remove, or replace with a real event<br>• `AppBanner` auto-hide → Reanimated `withDelay` + `runOnJS` | `setTimeout` / `setInterval` appear only in `useDebouncedValue` and `useCountdown` | ☐ |
| H.4.4 | **Remove `console.*`.** 11 calls, including the FCM token (`deviceStore.ts:104`), payment form values (`paymentStore.ts:20`) and the API URL. Keep only `AppErrorBoundary` | No secrets or user data in logs | ☐ |
| H.4.5 | **Type the 57 `any`s** (top: `core/products.ts` 8, `dashboardMappers.ts` 4, `useNotifications.ts` 4, `productMappers.ts` 3, `screens/dashboard` 3) using generated API types | `grep ": any\|as any"` outside `src/api` = 0 | ☐ |
| H.4.6 | **Render helpers → sub-components.** 43 `render*` functions. FlatList callbacks (`renderItem`, `renderSeparator`, `renderFooter`) may only return one sub-component. `renderStep` ×4, `renderEmpty`, `renderBackdrop` and `renderDirectionIcon` become sub-component folders (`frontend/CLAUDE.md` §3b) | No `render*` that builds a JSX tree inline | ☐ |
| H.4.7 | **Styles, colours and types in place.** 62 inline `style={{}}` → `styles.ts`; 3 hex colours outside `src/theme` → tokens; 6 files declaring types outside `src/types/` → moved | All three greps = 0 | ☐ |

### Epic H.5 — Safety net

| ID | Story | Done when | Status |
|---|---|---|---|
| H.5.1 | **First test project** `backend/HamzaTex.Api.Tests` (xUnit + Testcontainers MySQL, swapped to PostgreSQL in 1.1.4). Tests: stock concurrency (H.1.1), weighted averages, FIFO allocation, order deliver/cancel ledger rows | `dotnet test` green locally | ☑ |
| H.5.3 | **PR checks.** GitHub Actions on `pull_request` to `hamzaTex/Qa`, `v2`, `main`: `dotnet build` + `dotnet test` (backend), `yarn tsc --noEmit` (frontend). The user then marks them required in branch protection | Every PR shows green/red checks | ☑ |
| H.5.2 | **Report parity check.** Before H.1.2, save the outputs of every report and dashboard endpoint on a prod copy. After the change, compare automatically | Zero differences, or each difference explained and accepted | ☐ |

**Order:** H.5.1 → H.5.3 → H.5.2 → H.1.1 → H.1.2 → H.1.3 → H.2.x → H.3.x, with H.4.x in parallel (frontend only).

---

## Phase 1 — Multi-tenant foundation

### Epic 1.1 — Move to PostgreSQL

| ID | Story | Done when | Status |
|---|---|---|---|
| 1.1.1 | Swap Pomelo → `Npgsql.EntityFrameworkCore.PostgreSQL` + `EFCore.NamingConventions` (snake_case); squash the ~60 MySQL migrations into one PostgreSQL baseline | App runs on PostgreSQL 16; `dotnet ef database update` from empty works | ☐ |
| 1.1.2 | Two database roles: `ledgerpal_owner` (migrations) and `ledgerpal_app` (runtime, no `BYPASSRLS`); two connection strings | API runs as `ledgerpal_app`; migrations as owner | ☐ |
| 1.1.3 | `pgloader` copy MySQL → PostgreSQL with reconciliation (row counts, sums per table) | Reconciliation report: 0 differences | ☐ |
| 1.1.4 | Test project switched to Testcontainers PostgreSQL | All H.5 tests green on PostgreSQL | ☐ |

### Epic 1.2 — Businesses & isolation

| ID | Story | Done when | Status |
|---|---|---|---|
| 1.2.1 | `Business` (kind, country, currency, timezone, FY start, calendar, Hijri offset, modules, `LockedUntil`, soft-delete) and `BusinessMember` (role, status); one Owner per business (partial unique index) | Entities + migration + seed | ☐ |
| 1.2.2 | `IBusinessScoped` + `BusinessId` on every business table; global query filter loop in `OnModelCreating` | Every scoped entity is filtered (reflection test) | ☐ |
| 1.2.3 | `BusinessSaveChangesInterceptor` stamps `BusinessId` and rejects a mismatch | Insert without context fails; cross-business insert fails | ☐ |
| 1.2.4 | RLS: `ENABLE` + `FORCE` + `business_isolation` policy on every scoped table (migration DDL); `BusinessConnectionInterceptor` runs `set_config` on connection open | As `ledgerpal_app`: no context → 0 rows | ☐ |
| 1.2.5 | Unique indexes per business (`(BusinessId, Sku)`, `(BusinessId, InvoiceNumber)`, …) | Same SKU allowed in two businesses | ☐ |
| 1.2.6 | Products per business; `ProductUser` removed; `SystemSetting` → business settings | v1 scoping rules replaced by business scope | ☐ |
| 1.2.7 | Tenant-isolation test suite: every endpoint × two businesses → never sees the other's rows | Suite green in CI | ☐ |

### Epic 1.3 — Auth v2

| ID | Story | Done when | Status |
|---|---|---|---|
| 1.3.1 | Role layers (platform `srole`; business `brole` Owner/Admin/Staff/Viewer/Support), `Feature` enum, `PermissionFlags`, `RolePermissions` map (PRD §7.2) | Map compiles from one table | ☐ |
| 1.3.2 | `ICurrentUserContext` + `[FeatureAuthorize(feature, flag)]`; v1 policies replaced | Every action has a feature attribute (reflection test) | ☐ |
| 1.3.3 | Access token v2: claims `sub, email, jti, iat, srole, bid, brole, ver, sid`; 15 min; HS256 pinned; `ClockSkew` 0 | Token contents match the spec | ☐ |
| 1.3.4 | `UserSession` + refresh families: hashed tokens, atomic rotation via `ExecuteUpdateAsync … where UsedAt == null`, reuse detection revokes the family, 30-day sliding | Parallel refresh race test: one winner | ☐ |
| 1.3.5 | `AuthVersion` (`ver`) check with 60-second cache; change password, role change and removal bump it and revoke other sessions | Old token rejected within 60 s | ☐ |
| 1.3.6 | `POST /api/Auth/switch-business` + `GET /api/Me/context` (role, permissions, modules, flags) | Switching returns a new business-bound token | ☐ |
| 1.3.7 | Role × feature matrix test asserting every cell of PRD §7.2 | Test green | ☐ |
| 1.3.8 | Cut-over: revoke all v1 refresh tokens | Users sign in once more | ☐ |

### Epic 1.4 — Audit, concurrency & idempotency

| ID | Story | Done when | Status |
|---|---|---|---|
| 1.4.1 | Audit entries from the save interceptor (who, when, business, entity, before/after) | Create/edit/delete of a financial record writes one entry | ☐ |
| 1.4.2 | Optimistic concurrency: `xmin` token on editable documents and `Item`; 409 `CONCURRENT_UPDATE` | Two edits of one record: the second gets 409 | ☐ |
| 1.4.3 | `Idempotency-Key` table + action filter on create endpoints | Same key twice → one record, same response | ☐ |

### Epic 1.5 — Feature flags

| ID | Story | Done when | Status |
|---|---|---|---|
| 1.5.1 | `FeatureFlag` + `FeatureFlagOverride`; evaluation (override → global → platform/version → sticky hash rollout); 60-second cache | Unit tests for each branch | ☐ |
| 1.5.2 | Flag check inside `[FeatureAuthorize]` → 403 `FEATURE_DISABLED`; flags in `GET /api/Me/context`; `X-App-Platform` header | Turning a flag off blocks the endpoint within 60 s | ☐ |
| 1.5.3 | Platform endpoints to read and change flags + `PlatformAuditEntry`; `AdminConsole` flag with last-platform guard | Usable from Swagger as Platform admin | ☐ |
| 1.5.4 | Test: core safety features (isolation, period lock, audit, posting, auth) have no flag | Test green | ☐ |

### Epic 1.6 — Reports business-scoped

| ID | Story | Done when | Status |
|---|---|---|---|
| 1.6.1 | `ReportQueries` (H.1.2) inherit the business filter; Hijri offset read from business settings | Isolation suite covers every report | ☐ |

### Epic 1.7 — v1 data → Business #1

| ID | Story | Done when | Status |
|---|---|---|---|
| 1.7.1 | Create Business #1 (kind Business, Wholesale/Trading template) owned by the current user; v1 staff become Staff members | Migration script idempotent | ☐ |
| 1.7.2 | Stamp `BusinessId = 1` on all copied rows | No row without a business | ☐ |
| 1.7.3 | Reconciliation: client balances, P&L per month and stock values equal before and after | 0 differences | ☐ |
| 1.7.4 | Cut-over runbook (freeze, copy, reconcile, switch DNS, rollback steps) | Rehearsed once on a prod copy | ☐ |
| 1.7.5 | Remove MySQL-only leftovers (date converter quirks, Pomelo settings) | Build has no MySQL references | ☐ |

---

## Phase 2 — Generalize the domain

### Epic 2.1 — Categories & lookups

| ID | Story | Done when | Status |
|---|---|---|---|
| 2.1.1 | Split lookups: system (global, seeded) vs business-owned (categories, units, tax rates) | `/api/Meta/all` returns both, cached | ☐ |
| 2.1.2 | `Category` with `Type` (Income/Expense/Neutral) and `SystemKey`; v1 system ids kept (1, 2, 5, 6, 9) | Seeded per business | ☐ |
| 2.1.3 | Merge `ExpenseType` + user part of `TransCategory` into `Category`; migrate Business #1 (textile categories stay there only) | Old tables dropped | ☐ |

### Epic 2.2 — Items

| ID | Story | Done when | Status |
|---|---|---|---|
| 2.2.1 | Product → `Item` with `TrackInventory`; services sellable without stock | Selling a service creates no stock movement | ☐ |
| 2.2.2 | API and DTO rename with a compatibility period for the v1 app | Old app keeps working until 5A ships | ☐ |

### Epic 2.3 — Templates & modules

| ID | Story | Done when | Status |
|---|---|---|---|
| 2.3.1 | Business templates (PRD §6) seed categories, units and modules | New business gets its template's data | ☐ |
| 2.3.2 | Module toggles checked in `[FeatureAuthorize]`; 403 `MODULE_DISABLED` | Disabled module blocks its endpoints | ☐ |
| 2.3.3 | Personal kind: People (lend/borrow) and family members | Personal business works without sales modules | ☐ |

### Epic 2.4 — Rebrand to LedgerPal

| ID | Story | Done when | Status |
|---|---|---|---|
| 2.4.1 | User-facing strings, emails, PDFs | No "HamzaTex" visible to users | ☐ |
| 2.4.2 | Rename solution, projects, namespaces (`LedgerPal.Api`) | Build + tests green | ☐ |
| 2.4.3 | App name, icon, bundle ids | Set before the first store submission | ☐ |
| 2.4.4 | Update root and frontend `CLAUDE.md` for v2 | Docs match code | ☐ |

---

## Phase 3 — Accounting upgrade

### Epic 3.1 — Ledger core (3A, 3B)

| ID | Story | Done when | Status |
|---|---|---|---|
| 3.1.1 | `LedgerService` is the only writer of `Transaction`; posting rules table (Architecture §7.3) | Ledger invariant tests, one per row | ☐ |
| 3.1.2 | `MoneyAccount` (Cash/Bank/Wallet/Card/Other); `TransMode` migrated and removed | v1 Cash/Bank become accounts | ☐ |
| 3.1.3 | Transfers: two entries joined by `LinkId`, excluded from P&L | Balances move, profit unchanged | ☐ |
| 3.1.4 | Income entries; `Expense` merged into `Transaction`; `Entries` API | v1 expenses migrated | ☐ |
| 3.1.5 | Account statement with running balance | Matches opening + in − out | ☐ |

### Epic 3.2 — Opening balances (3C)

| ID | Story | Done when | Status |
|---|---|---|---|
| 3.2.1 | Books start date; opening balances for accounts and clients | Posted under OpeningBalance | ☐ |
| 3.2.2 | Opening stock via manual movement (qty + unit cost) | Averages start correctly | ☐ |

### Epic 3.3 — Taxes (3D)

| ID | Story | Done when | Status |
|---|---|---|---|
| 3.3.1 | `TaxRate` per business; inclusive/exclusive setting; tax number on documents | CRUD + settings | ☐ |
| 3.3.2 | Lines store rate, percent snapshot, tax amount; documents show subtotal/tax/total | Totals tests | ☐ |
| 3.3.3 | Posting: sales/purchases at net, tax under system categories (`LinkId`), balances at gross | Ledger tests | ☐ |
| 3.3.4 | Tax report (collected, paid, net) | Matches entries | ☐ |

### Epic 3.4 — Returns (3E)

| ID | Story | Done when | Status |
|---|---|---|---|
| 3.4.1 | Partial sales/purchase returns by line and qty; `MovementSource.Return` + dimension override | Stock and averages unwind correctly | ☐ |
| 3.4.2 | Negative sale/purchase posting; optional refund as a payment | Client balance drops | ☐ |

### Epic 3.5 — Period lock (3F)

| ID | Story | Done when | Status |
|---|---|---|---|
| 3.5.1 | `LockedUntil` (Owner only); enforced in the save interceptor for every dated entity | Create/edit/delete on or before the lock → 409 `PERIOD_LOCKED` | ☐ |

### Epic 3.6 — Documents & numbering

| ID | Story | Done when | Status |
|---|---|---|---|
| 3.6.1 | `DocumentSequence` advanced by `ExecuteUpdateAsync` in the document transaction (AD-29) | Parallel creates give gapless, unique numbers | ☐ |
| 3.6.2 | Due dates and client payment terms | Defaulted from terms, editable | ☐ |

### Epic 3.7 — Budgets & entry templates (3G)

| ID | Story | Done when | Status |
|---|---|---|---|
| 3.7.1 | Budgets per expense category; spent vs limit | Report shows 80% and 100% states | ☐ |
| 3.7.2 | `EntryTemplate` for favourites (no schedule) and recurring entries (schedule, end date) | One tap posts a favourite | ☐ |
| 3.7.3 | `DailyJobsHostedService` (one `PeriodicTimer`) + `JobRun` table + `IBusinessClock`; per-business loop; replaces `HijriOffsetReminderJob` | Recurring entries created once per due date, even after a restart | ☐ |

### Epic 3.8 — Reports (3H)

| ID | Story | Done when | Status |
|---|---|---|---|
| 3.8.1 | P&L by category type (tax excluded) | Matches ledger tests | ☐ |
| 3.8.2 | Pocket balance sheet / Net Worth | Accounts + receivables + stock − payables | ☐ |
| 3.8.3 | Cash flow by account | Per account and total | ☐ |
| 3.8.4 | Profit per sale and per item (S5) | Uses `AverageCostAtMovement` snapshot | ☐ |
| 3.8.5 | Ageing report (S10) | Buckets by days overdue | ☐ |
| 3.8.6 | PDF export for every new report (`EntityPdfConfigs`) | All reports export | ☐ |

### Epic 3.9 — Business ↔ personal link (3I, S1)

| ID | Story | Done when | Status |
|---|---|---|---|
| 3.9.1 | Owner's drawing / capital: two linked entries across two businesses, atomically | Both sides or neither | ☐ |
| 3.9.2 | Edit/delete keeps both sides in sync; period lock on both | Tests | ☐ |

### Epic 3.10 — Payment QR (3J, S4)

| ID | Story | Done when | Status |
|---|---|---|---|
| 3.10.1 | `PaymentDetails` setting; `QRCoder` PNG on invoice/statement PDFs | QR scans to the text | ☐ |

### Epic 3.11 — Daily cash closing (3K, S6)

| ID | Story | Done when | Status |
|---|---|---|---|
| 3.11.1 | Expected vs counted (optional denominations); difference posts as cash over/short | One closing per account per day (unique index) | ☐ |
| 3.11.2 | Reopen by Owner/Admin | Audited | ☐ |

### Epic 3.12 — Alerts & monthly summary (3L, S8, S9)

| ID | Story | Done when | Status |
|---|---|---|---|
| 3.12.1 | Daily job evaluates low stock, credit limit, overdue, budget 80/100% | One alert per condition per day | ☐ |
| 3.12.2 | Monthly summary (push + email) on the 1st, in business timezone | Sent once per month | ☐ |
| 3.12.3 | Per-user, per-business alert settings | Off means no alert | ☐ |

---

## Phase 4 — Identity & global readiness

### Epic 4.1 — Signup & onboarding (4A)

| ID | Story | Done when | Status |
|---|---|---|---|
| 4.1.1 | Register → email OTP → create-first-business wizard (country pre-fills currency, timezone, FY, calendar) | New user lands in their business | ☐ |
| 4.1.2 | Record accepted terms/privacy version + time | Stored per user | ☐ |
| 4.1.3 | Caps: 5 businesses per user, 10 members per business (configurable) | 409 `LIMIT_REACHED` | ☐ |

### Epic 4.2 — Google & Apple sign-in (4B)

| ID | Story | Done when | Status |
|---|---|---|---|
| 4.2.1 | Google ID token verify (`Google.Apis.Auth`) → external login | Sign-in works | ☐ |
| 4.2.2 | Apple ID token verify (JWKS); private relay; revoke on account delete | Sign-in works | ☐ |
| 4.2.3 | Auto-link only on verified email | Unverified → no link | ☐ |

### Epic 4.3 — Teams & invites (4C)

| ID | Story | Done when | Status |
|---|---|---|---|
| 4.3.1 | Invite by email + role; hashed, single-use, 7-day link; same verified email to accept | Wrong email rejected | ☐ |
| 4.3.2 | No inviting above own role; only Owner creates Admins | Tests | ☐ |
| 4.3.3 | Remove member, leave, change role, transfer ownership (`OwnerTransferService`) | Each bumps `AuthVersion` | ☐ |
| 4.3.4 | Support access: Owner-approved, time-limited, read-only, audited | Expires automatically | ☐ |

### Epic 4.4 — Global formatting (4D)

| ID | Story | Done when | Status |
|---|---|---|---|
| 4.4.1 | API dates ISO `yyyy-MM-dd` (breaking; with app 5A) | All DTOs | ☐ |
| 4.4.2 | "Today" from `IBusinessClock` (business timezone) | No `DateTime.UtcNow` for business dates | ☐ |
| 4.4.3 | Currency minor units and rounding from currency code | JPY 0, USD 2, KWD 3 tests | ☐ |
| 4.4.4 | Stable error codes on every error response | Error-code list documented in Swagger | ☐ |

### Epic 4.5 — Data rights (4E)

| ID | Story | Done when | Status |
|---|---|---|---|
| 4.5.1 | Export a business as CSV/Excel zip (`MiniExcel`) | All tables included | ☐ |
| 4.5.2 | Import (S12): templates → preview with row errors → all-or-nothing confirm through normal services; batch id; rollback | Failed import changes nothing | ☐ |
| 4.5.3 | Delete business (30-day grace, then purge job) | Purged after 30 days | ☐ |
| 4.5.4 | Delete account (after ownership transfer; Apple revoke) | Store-compliant | ☐ |

### Epic 4.6 — Abuse protection (4F)

| ID | Story | Done when | Status |
|---|---|---|---|
| 4.6.1 | Rate limits on register, login, OTP, reset; Identity lockout; OTP cooldowns | 429 with `Retry-After` | ☐ |

### Epic 4.7 — Client statement links (4G, S2)

| ID | Story | Done when | Status |
|---|---|---|---|
| 4.7.1 | `ShareLink` (hashed token, expiry ≤ 90 days, revoke, one active per client) | Re-share returns the same link | ☐ |
| 4.7.2 | `ShareLink` auth scheme: one client, View only, rate-limited, audited | Nothing else reachable | ☐ |
| 4.7.3 | Server-rendered `/s/{token}` page (balance, statement, QR SVG, `noindex`) | Opens on any phone browser | ☐ |

---

## Phase 5A — Mobile app v2 (every role)

### Epic 5.1 — App shell

| ID | Story | Done when | Status |
|---|---|---|---|
| 5.1.1 | Load `GET /api/Me/context`; `can(feature, flag)` helper; module + flag driven navigation | Hidden = not permitted | ☐ |
| 5.1.2 | Business switcher → `switch-business` → refetch context, clear query cache | No data from the old business shows | ☐ |
| 5.1.3 | axios: `X-App-Version`, `X-App-Platform`, `Idempotency-Key`; 401 → refresh → retry; 426 → update screen | All requests carry headers | ☐ |
| 5.1.4 | Error-code → message mapping in `en.json` | No raw server text shown | ☐ |
| 5.1.5 | Rebrand to LedgerPal (name, icon, colours) | Matches design | ☐ |

### Epic 5.2 — Onboarding & sign-in

| ID | Story | Done when | Status |
|---|---|---|---|
| 5.2.1 | Register + OTP + business wizard | Flow complete | ☐ |
| 5.2.2 | Google & Apple buttons | Both work on device | ☐ |
| 5.2.3 | Accept-invite deep link | Joins the business | ☐ |

### Epic 5.3 — Settings

| ID | Story | Done when | Status |
|---|---|---|---|
| 5.3.1 | Business profile, modules, period lock, tax rates, payment details | Owner/Admin only | ☐ |
| 5.3.2 | Members & invites, roles, transfer ownership | Matches 4C rules | ☐ |
| 5.3.3 | Money accounts, categories | CRUD | ☐ |
| 5.3.4 | Signed-in devices (sessions) + support access | Revoke works | ☐ |
| 5.3.5 | Alert settings | Per user per business | ☐ |

### Epic 5.4 — Entries & documents

| ID | Story | Done when | Status |
|---|---|---|---|
| 5.4.1 | Income, expense, transfer screens (account picker) | Posts correctly | ☐ |
| 5.4.2 | Tax on order/purchase/invoice lines | Totals match API | ☐ |
| 5.4.3 | Returns | Partial by line | ☐ |
| 5.4.4 | Budgets + favourites + recurring entries | One-tap favourite | ☐ |
| 5.4.5 | Daily closing | Over/short posts | ☐ |
| 5.4.6 | Business ↔ personal transfer | Both sides shown | ☐ |
| 5.4.7 | Import (pick file → preview → confirm) | Errors per row | ☐ |

### Epic 5.5 — Reports

| ID | Story | Done when | Status |
|---|---|---|---|
| 5.5.1 | P&L, balance sheet/net worth, cash flow, account statements, tax, ageing, item profit | Match API | ☐ |
| 5.5.2 | PDF/zip export through the share sheet | Works on iOS + Android | ☐ |

### Epic 5.6 — Personal mode

| ID | Story | Done when | Status |
|---|---|---|---|
| 5.6.1 | Personal home: wallets, budgets, net worth | Personal kind only | ☐ |
| 5.6.2 | People (lend/borrow), family members | Balances per person | ☐ |

### Epic 5.7 — Signature UX

| ID | Story | Done when | Status |
|---|---|---|---|
| 5.7.1 | Payment reminders: WhatsApp `wa.me` / share sheet with balance + link (S3) | Message pre-filled | ☐ |
| 5.7.2 | Quick entry: favourites bar + calculator keypad in amount fields (S7) | One shared `AmountInput` | ☐ |
| 5.7.3 | Privacy mode (shared `<Money>` mask) + app lock (PIN/biometrics) (S11) | Survives restart | ☐ |
| 5.7.4 | Locale-aware money/date formatting from business settings | One formatter | ☐ |

### Epic 5.8 — Viewer & Support experience

| ID | Story | Done when | Status |
|---|---|---|---|
| 5.8.1 | Read-only stacks (dashboards, reports, records, audit log) | No write buttons | ☐ |
| 5.8.2 | Support-access banner | Visible while active | ☐ |

### Epic 5.9 — Super-admin console

| ID | Story | Done when | Status |
|---|---|---|---|
| 5.9.1 | Separate root navigator; mode switch "Admin console ⇄ My businesses"; email-code step-up (`adm`, 30 min) | Only `PlatformAdmin` sees it | ☐ |
| 5.9.2 | Feature flags: list, detail, change history, confirm dialogs | Changes audited | ☐ |
| 5.9.3 | Growth & usage screens | Anonymous numbers only | ☐ |
| 5.9.4 | Health & cost screens | Errors, jobs, DB size, versions | ☐ |
| 5.9.5 | Users & abuse: find, detail (metadata only), deactivate, sign out everywhere, min app version, audit log | Every action audited | ☐ |
| 5.9.6 | Console hidden when `AdminConsole` is off for the platform | No entry point | ☐ |

---

## Phase 6 — Operate & harden

| ID | Story | Done when | Status |
|---|---|---|---|
| 6.1.1 | **Push:** device registration (`DeviceController`), fan-out per member alert settings | Alerts arrive | ☐ |
| 6.1.2 | **Push:** invalid-token cleanup | Dead tokens removed | ☐ |
| 6.2.1 | **Backups:** Railway automated backups + restore drill | Restore tested | ☐ |
| 6.2.2 | **Backups:** restore one business from a backup (export/import path) | Drill done | ☐ |
| 6.3.1 | **Observability:** structured logs with business id, request id | Searchable | ☐ |
| 6.3.2 | **Observability:** error tracking + uptime monitor | Alerts to owner | ☐ |
| 6.3.3 | **Observability:** request/error counters flushed to `PlatformDailyMetric` | Health screen fills | ☐ |
| 6.4.1 | **CI:** build + tests (isolation, matrix, ledger, RLS) on every PR | Required check | ☐ |
| 6.4.2 | **CI:** frontend `yarn tsc` + lint | Required check | ☐ |
| 6.4.3 | **Security & config:** CORS locked down | Only app/web origins | ☐ |
| 6.4.4 | **Security & config:** SPF/DKIM/DMARC | Mail passes checks | ☐ |
| 6.4.5 | **Security & config:** secrets only in Railway variables | No secrets in repo | ☐ |
| 6.5.1 | **Platform metrics:** daily `PlatformMetrics` job (counts only) | Growth screen fills | ☐ |
| 6.5.2 | **Platform metrics:** cleanup job (idempotency, expired invites/links/tokens) | Runs daily | ☐ |

---

## Phase 7 — Launch (mobile)

| ID | Story | Done when | Status |
|---|---|---|---|
| 7.1.1 | **Beta:** migrate the v1 business; invite 10–20 outside businesses and personal users | Beta live | ☐ |
| 7.1.2 | **Beta:** in-app feedback | Reaches the owner | ☐ |
| 7.1.3 | **Beta:** fix list from beta triaged | Blockers closed | ☐ |
| 7.2.1 | **Stores:** listings, screenshots | Submitted | ☐ |
| 7.2.2 | **Stores:** privacy labels, terms, privacy policy | Approved | ☐ |
| 7.2.3 | **Stores:** trademark check for "LedgerPal" | Cleared | ☐ |
| 7.3.1 | **Release:** optional "support us" donation link | No paywall | ☐ |
| 7.3.2 | **Release:** public release | Live in both stores | ☐ |
| 7.3.3 | **Release:** minimum-version and kill-switch drill | Tested in prod | ☐ |

---

## Phase 5B — Web dashboard (after launch)

| ID | Story | Done when | Status |
|---|---|---|---|
| 5B.1.1 | **Foundation:** shared yarn-workspace package (API client, `can()`, formatting, validators) used by mobile + web | Mobile unchanged | ☐ |
| 5B.1.2 | **Foundation:** React + Vite SPA shell, routing, i18n, RTL-ready | Deployed on Railway `web` | ☐ |
| 5B.1.3 | **Foundation:** cookie refresh (`lp_rt` httpOnly, SameSite=Strict), access token in memory | Session per §7.3 | ☐ |
| 5B.2.1 | **Business screens:** reports + exports | Parity with mobile | ☐ |
| 5B.2.2 | **Business screens:** records browse/search/filter | Paginated | ☐ |
| 5B.2.3 | **Business screens:** document entry (invoices, orders, purchases, payments, expenses) | Same rules as mobile | ☐ |
| 5B.2.4 | **Business screens:** settings + members | Role-aware | ☐ |
| 5B.3.1 | **Web admin console:** feature flags | Same API | ☐ |
| 5B.3.2 | **Web admin console:** growth, health, users & abuse | Same API | ☐ |
| 5B.3.3 | **Web admin console:** IP allowlist option | Configurable | ☐ |
| 5B.4.1 | **Switch-over:** web console verified in prod | Sign-off | ☐ |
| 5B.4.2 | **Switch-over:** `AdminConsole` off for iOS/Android | Mobile console gone | ☐ |
| 5B.4.3 | **Switch-over:** remove mobile admin code in the next app release (optional) | Bundle smaller | ☐ |
