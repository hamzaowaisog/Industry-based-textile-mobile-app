---
version: 2.0-draft
supersedes: "PRD v1 (2025-01-29, single-business textile ERP, offline-first) — see git history"
classification:
  projectType: "multi-part (api_backend + mobile_app)"
  domain: "small-business bookkeeping + personal finance"
  complexity: "high"
  projectContext: "brownfield → multi-tenant SaaS"
workflowType: prd
status: draft
---

# Product Requirements Document v2 — LedgerPal

**Author:** Mir Hamza
**Date:** 2026-12-21
**Status:** Draft for review

> Product name: **LedgerPal** (chosen 2026-12-21). "HamzaTex" is the v1 codebase name and is used below only when referring to existing code. Before public launch: trademark search (USPTO / WIPO / target markets), domain, and App Store / Play Store name availability.

---

## 1. Executive Summary

v1 is a single-business textile/trading ERP used by one owner. v2 turns it into a **free, worldwide, multi-tenant "pocket accounts" app** for:

- **Small businesses** — shops, traders, wholesalers, service providers, freelancers.
- **Individuals** — personal and household money management.

One login can own or join **many businesses** (including a personal "business"), each fully isolated, with its own currency, settings, categories and team. The product stays deliberately simple — **single-entry bookkeeping with money accounts (wallets)** — so non-accountants can use it, while still producing correct P&L, balances, receivables/payables, stock value and tax summaries from a single source of truth.

**Differentiators**

1. **Free** — no paywall on core bookkeeping.
2. **One app for business and personal money**, switchable in one tap.
3. **Correct numbers by construction** — every document posts to one ledger; reports are derived, never typed.
4. **Mobile-first, pocket-sized** — record a sale, expense or payment in seconds.

---

## 2. Locked Decisions

| # | Decision | Choice |
|---|---|---|
| D1 | Tenancy storage | Shared PostgreSQL database; `BusinessId` on every business table; EF Core global query filters **plus PostgreSQL row-level security** as a database-enforced second layer |
| D2 | User ↔ business | One user → many businesses; role per business; business switcher |
| D3 | Accounting depth | Single-entry ledger + money accounts (wallets), transfers, opening balances, taxes, returns, period lock. **Not** double-entry |
| D4 | Audience | Small businesses **and** personal finance (personal = business of kind `Personal`, same engine) |
| D5 | Currency | One base currency per business; no multi-currency wallets in v2 |
| D6 | Tax | Generic named tax rates (inclusive/exclusive, per line) + tax report; no government e-invoicing |
| D7 | Sign-in | Email/password + email OTP + biometrics (existing) + Google + Apple. No SMS/phone OTP |
| D8 | Languages | English only at launch; codebase built i18n- and RTL-ready |
| D9 | Connectivity | Online-only (offline sync was removed in v1 and stays out) |
| D10 | Authorization | Feature × permission-flag model with roles defined in code and a `[FeatureAuthorize]` attribute (adapted from LandTeller); active business bound into the access token; permissions resolved server-side, not embedded in the JWT (Section 7) |
| D11 | Attachments | Not in v2 (no file storage) |
| D12 | Hosting | Railway, single region, **PostgreSQL 16+** (switched from MySQL 8, 2026-12-21); no data-residency promise |
| D13 | Platforms | **Mobile first.** Every role (Owner, Admin, Staff, Viewer, Support, Platform admin) signs in and works on the mobile app at launch. The web dashboard follows after public launch (Phase 5B) on the same API |
| D14 | Support access | Owner-approved, time-limited, read-only, audited; never otherwise |
| D15 | Usage caps | Generous and configurable: 5 businesses/user, 10 members/business, no entry cap |
| D16 | Funding | Self-funded + optional donations; no ads, no paywall |
| D17 | Personal features | People (lend/borrow) included; family members can be invited to a Personal business |
| D18 | Staff role | Own entries only, no deletes, no reports or balances (Section 7.2) |
| D19 | Product name | **LedgerPal**; HamzaTex → LedgerPal rename (code namespaces, bundle ids, emails, PDFs, store listings) in Phase 2 |
| D20 | Feature flags | Platform admin can switch any user-facing feature on/off globally, roll it out to a % of businesses, a beta list, a platform (iOS/Android/web) or a minimum app version; built in-house; core safety rules can never be flagged off |
| D21 | Platform dashboard | Anonymous counts and trends only (growth, usage, health, cost). Records and amounts are never shown; the Users & abuse area may show business **metadata** (name, kind, country, created date, member count, row counts) to handle abuse |
| D22 | Super-admin console | A separate interface inside the same mobile app, shown only to accounts with the Platform admin role. A platform switch (`AdminConsole` flag per platform) turns the mobile console off once the web admin console exists |

---

## 3. Goals & Success Criteria

### 3.1 User goals

- A new user reaches their **first recorded entry within 3 minutes** of installing.
- An owner can answer "How much did I make this month?", "Who owes me?", "How much cash/bank do I have?" in **one tap from the dashboard**.
- A personal user can see spending by category vs budget and their net worth.

### 3.2 Product goals

| Metric | Target (first 6 months after public launch) |
|---|---|
| Cross-business data leaks | **Zero** (hard requirement) |
| Onboarding completion (signup → first business → first entry) | ≥ 60% |
| D30 retention of businesses with ≥ 5 entries | ≥ 30% |
| Crash-free sessions | ≥ 99.5% |
| Report correctness | v1 data produces identical P&L and client balances before/after migration |

### 3.3 Technical goals

| Metric | Target |
|---|---|
| API P95 latency (core list/create endpoints) | < 500 ms |
| API availability | ≥ 99.5% monthly |
| Tenant-isolation test coverage | 100% of business-scoped endpoints |
| Hosting cost per active business | Tracked monthly; self-funded, so kept as low as possible (D16) |

---

## 4. Personas & Journeys

### P1 — Shop owner / trader (primary)

Runs a retail shop or wholesale trade, 0–5 staff. Sells on credit, buys from suppliers on credit, pays cash and bank.
**Journey:** installs → picks "Retail" or "Wholesale/Trading" → enters opening cash, bank and stock → records sales/purchases daily → collects payments → checks month-end P&L and who owes what → invites a staff member to record sales.

### P2 — Service provider / freelancer

No inventory. Sends invoices, tracks who has paid, tracks expenses and tax.
**Journey:** picks "Services" or "Freelancer" (inventory hidden) → adds clients → issues invoices with tax → records payments → views tax summary for filing.

### P3 — Staff member

Invited by an owner. Records sales, purchases, payments and expenses; sees only what their role allows.
**Journey:** receives invite email → signs up (or signs in with Google/Apple) → lands directly in the owner's business → records entries.

### P4 — Personal user

Manages personal or household money; may also own a business.
**Journey:** picks "Personal" → adds wallets (cash, bank, mobile wallet) → records income and expenses → sets monthly budgets → sets recurring rent/salary → sees net worth. Switches to their business with one tap.

### P5 — Viewer (accountant / partner)

Read-only access to one business to review reports and export data. **Uses the mobile app at launch** (read-only screens, PDF/zip exports via the share sheet); moves to the web dashboard once it ships.

### P6 — Platform admin (you)

Runs LedgerPal: switches features on/off, watches growth, health and hosting cost, handles abuse. Sees no business's records except through Owner-approved support access. Uses the **Super-admin console** — its own interface inside the mobile app at launch — and the web admin console once it exists.

---

## 5. Scope

### 5.1 Carried over from v1 (must keep working)

Clients (customers/suppliers), products & units, stock movements with weighted average cost/price, orders, purchases, invoices, payments with FIFO allocation and advance-credit application, payment reversal, expenses, transactions ledger, P&L / client balance / credit-debit / summary / client detail reports, PDF exports, dashboard, notifications, email OTP verification, password reset, biometric login, Hijri calendar support.

### 5.2 New in v2

Mobile app for every role at launch, web dashboard after launch, platform feature flags and anonymous platform dashboard, Owner-approved support access, multi-tenancy, memberships & roles, invites, business templates & module toggles, per-business categories/units/tax rates/settings, money accounts & transfers, income entries, opening balances, taxes, returns/credit notes, period lock, budgets, recurring entries, pocket balance sheet / net worth, account statements, tax report, Google & Apple sign-in, feature-based permissions, device sessions with refresh-token reuse detection, audit log, idempotent money writes, business-timezone dates, currency-aware formatting, data export, business & account deletion, rate limiting, isolation test suite, rebrand.

### 5.2a Signature features (what makes LedgerPal stand out)

| # | Feature | What it does | Phase |
|---|---|---|---|
| S1 | Business ↔ personal money link | One tap moves money from a business wallet to the Owner's personal wallet: records an owner's drawing in the business and income in the personal business together | 3I |
| S2 | Live customer statement link | Read-only web link with one client's balance and statement; expiring and revocable | 4G |
| S3 | Free payment reminders | "Remind" on overdue clients opens WhatsApp / share sheet with balance and statement link pre-filled; no SMS cost | 5A |
| S4 | Payment QR on documents | Owner saves payment details once; printed as a QR on invoices and statements | 3J |
| S5 | Profit per sale and per item | Margin on every sale from average cost; most/least profitable items report | 3H |
| S6 | Daily cash closing | End-of-day count of a cash account vs expected; difference recorded as a cash over/short entry | 3K |
| S7 | Favourites & quick entry | Saved entry templates repeated in one tap; calculator in amount fields | 3G, 5A |
| S8 | Smart alerts | Low stock, client over credit limit, overdue payments, budget thresholds | 3L |
| S9 | Monthly summary | On the 1st: push + email with profit, best client, top expense, money owed to you | 3L |
| S10 | Ageing report | Receivables and payables grouped 0–30 / 31–60 / 61–90 / 90+ days overdue, from due dates | 3H |
| S11 | Privacy mode & app lock | One tap hides all amounts; app lock with PIN or biometrics | 5A |
| S12 | Import from Excel/CSV | Clients, items, opening balances and past entries from spreadsheets or other apps | 4E |

### 5.3 Explicitly out of scope for v2

Double-entry / chart of accounts / trial balance · multi-currency · bank feeds or statement import · government e-invoicing (ZATCA, FBR, etc.) · SMS/phone login · languages other than English · SSO/SAML · authenticator-app 2FA · offline mode · file attachments / receipt photos and OCR · voice/AI entry · split bills · savings goals · barcode scanning · automatic monthly backup email · home-screen widgets · Bluetooth receipt printers · paid tiers · payroll · POS hardware (barcode printers, cash drawers).

---

## 6. Business Kinds, Templates & Modules

A business has a **kind** (`Personal` | `Business`) and is created from a **template** that seeds categories and switches modules on/off. Owners can toggle modules later.

| Module | Personal | Freelancer | Services | Retail | Wholesale/Trading |
|---|:-:|:-:|:-:|:-:|:-:|
| Money accounts & transfers | ✅ | ✅ | ✅ | ✅ | ✅ |
| Income & expense entries | ✅ | ✅ | ✅ | ✅ | ✅ |
| Budgets | ✅ | ⬜ | ⬜ | ⬜ | ⬜ |
| Recurring entries | ✅ | ✅ | ✅ | ✅ | ✅ |
| Clients (parties) — "People" in Personal² | ✅ | ✅ | ✅ | ✅ | ✅ |
| Invoices | — | ✅ | ✅ | ✅ | ✅ |
| Payments & allocation | ✅² | ✅ | ✅ | ✅ | ✅ |
| Items (goods/services) | — | ✅ | ✅ | ✅ | ✅ |
| Inventory tracking | — | ⬜ | ⬜ | ✅ | ✅ |
| Orders (sales) | — | ⬜ | ⬜ | ✅ | ✅ |
| Purchases | — | ⬜ | ⬜ | ✅ | ✅ |
| Taxes | — | ⬜ | ✅ | ✅ | ✅ |

✅ on by default · ⬜ off by default, can enable · — not available for this kind

² In Personal businesses, clients appear as **People** for money lent and borrowed: lending is a payment out, borrowing a payment in, repayments are payments the other way; each person's balance shows who owes whom. No orders, invoices or allocation screens.

Each template seeds a default set of income and expense categories (e.g. Personal: Salary, Groceries, Rent, Utilities, Transport…; Retail: Sales, Rent, Utilities, Wages, Transport…).

---

## 7. Roles, Permissions & Security Model

### 7.1 Role layers

| Layer | Roles (fixed ids, defined in code) | Where a user gets it |
|---|---|---|
| Platform | `PlatformAdmin` (1), `User` (2) | `ApplicationUser` (replaces v1 global `RoleId` Admin/Staff) |
| Business | `Owner` (10), `Admin` (11), `Staff` (12), `Viewer` (13) | `BusinessMember.RoleId`, one per business |

- Exactly **one Owner** per business. A Personal business can invite **family members** as Admin or Viewer to share wallets, budgets and People; Staff is not offered for Personal.
- Platform admins manage users and abuse; they **do not** get access to any business's financial data through the platform role. The only exception is **Owner-approved support access**: the Owner grants a time-limited (e.g. 24 h), read-only (Viewer-level) support membership from settings; it expires automatically, can be revoked anytime, shows a banner to members, and every access is audited.
- Custom roles are out of scope for v2; the four business roles are fixed in code (no role-editing UI or DB-driven permission changes).

### 7.2 Permission model (adapted from LandTeller)

A permission is a **(Feature, Flags)** pair. `PermissionFlags` is a bit set — `Create=1, View=2, Edit=4, Delete=8, All=15`. Each `Feature` has a fixed id (≤ 255) and maps to a **module** (Section 6), so a disabled module blocks its features with the same check.

Role → permissions is a static dictionary in code. Endpoints declare what they need with `[FeatureAuthorize(Feature.X, PermissionFlags.Y)]`, which replaces the v1 `AdminOnly` / `StaffOnly` / `AdminOrStaff` policies.

| Feature (module) | Owner | Admin | Staff | Viewer |
|---|:-:|:-:|:-:|:-:|
| BusinessSettings (Core) | VE | VE | — | V |
| Members (Core) — C=invite, E=change role, D=remove | CVED | CVED | — | V |
| Ownership (Core) — E=transfer, D=delete business | ED | — | — | — |
| PeriodLock (Core) | VE | V | — | V |
| MoneyAccounts (Core) — names, used when recording entries | CVED | CVED | V | V |
| AccountBalances (Core) — balances and statements | V | V | — | V |
| Categories, TaxRates, Units (Core / Taxes) | CVED | CVED | V | V |
| Entries: income, expense, transfer (Core) | CVED | CVED | CVE¹ | V |
| Clients (Clients) | CVED | CVED | CVE | V |
| Items (Items) / StockMovements (Inventory) | CVED | CVED | CVE | V |
| Orders, Purchases, Returns (Orders / Purchases) | CVED | CVED | CVE¹ | V |
| Invoices (Invoices) | CVED | CVED | CVE¹ | V |
| Payments (Payments) | CVED | CVED | CVE¹ | V |
| OthersEntries — E/D records created by someone else | ED | ED | — | — |
| Budgets, RecurringEntries, EntryTemplates (favourites) | CVED | CVED | — ³ | V |
| OwnerDrawings — business ↔ personal link | CV | — | — | V |
| DailyClosing | CVED | CVED | CV | V |
| ShareLinks — client statement links & reminders | CVED | CVED | CV | — |
| DataImport | C | C | — | — |
| Reports (incl. tax report, balance sheet) | V | V | — | V |
| DataExport | C | C | — | C |
| AuditLog | V | V | — | V |

¹ Staff can edit only records they created (handler-level check against `OthersEntries`). Staff deletions go through an Admin/Owner. Confirmed 2026-12-21.

³ Staff can *use* favourites that an Owner/Admin created (as a shortcut to entries they are already allowed to create) but cannot create or edit them.

### 7.3 Tokens & sessions

**Access token** — JWT, HS256, **15-minute** lifetime, `ClockSkew = 0`, algorithm pinned (`ValidAlgorithms = [HS256]`), issuer and audience validated. Claims:

| Claim | Meaning |
|---|---|
| `sub`, `email`, `jti`, `iat` | User id, email, unique token id, issued-at |
| `srole` | Platform role id |
| `bid` | Active business id (absent until the user picks or creates a business) |
| `brole` | The user's role id in `bid` |
| `ver` | The user's **auth version** at issue time |

- **No permission bitmasks in the token.** Unlike LandTeller (which embeds every project role and its encoded permissions), the server maps `brole` → permissions from the static dictionary. Tokens stay small however many businesses a user joins, and permission changes need no token re-issue.
- **Switching business:** `POST /api/Auth/switch-business { businessId }` checks membership and returns a new access token with the new `bid`/`brole`. This replaces the `X-Business-Id` header idea: the business is part of the signed token, so it cannot be tampered with per request.
- **Instant revocation via `ver`:** a per-user counter bumped on password change/reset, role change or removal in any business, deactivation, and logout-all. Validation compares the token's `ver` to the stored value (60-second in-memory cache, evicted on change — extends the existing v1 `IsActive` cache in `OnTokenValidated`). A stale token gets 401 and the app silently refreshes to pick up the new role or `bid`.

**Refresh token** — 64 random bytes, stored only as a SHA-256 hash (as v1 already does), **rotated on every use** (as v1 already does), plus:
- **Session row per device** (device name, platform, created, last used, IP). Users can list sessions and sign out a device; "sign out everywhere" revokes all and bumps `ver`.
- **Reuse detection:** each refresh token belongs to a token family. Presenting an already-rotated token revokes the whole family and forces sign-in (stolen-token defence).
- **Atomic rotation:** revocation is a conditional update (`WHERE revoked_at IS NULL`, one row affected) so two parallel refreshes cannot both succeed. v1 checks then revokes in separate steps.
- 30-day sliding lifetime. The biometric token keeps working as in v1, tied to its device session.
- **Web dashboard (after launch):** the refresh token lives in an httpOnly, Secure, SameSite=Strict cookie scoped to the refresh endpoint; the access token is kept in memory only (never `localStorage`). Mobile keeps both in the OS secure store.
- **Change password revokes every other session** (v1 does this only on password reset, not change password).

### 7.4 Request authorization pipeline

1. **Authenticate:** signature, issuer, audience, lifetime, pinned algorithm.
2. **`OnTokenValidated`:** user active and `ver` current (cached).
3. **`[FeatureAuthorize(feature, flag)]`:** requires `bid`; feature's module enabled for the business (cached); `brole` grants the flag. Otherwise 403.
4. **Data isolation:** EF Core global query filter `BusinessId == bid` on every business table — applies even if a step above is wrong (defence in depth).
5. **Handler checks** for what an attribute can't express: own-record edits, period lock, membership rules (e.g. only the Owner can transfer ownership; nobody can remove the Owner).
6. **`ICurrentUserContext`** (one scoped service, as in LandTeller) exposes user id, `bid`, role and permission checks; replaces the per-controller `GetUserId()` helper.

`GET /api/Me/context` returns the user, their businesses with roles, and the active business's permission map and enabled modules, so the app can hide what the user can't do. The server still enforces every check.

### 7.5a Platform admin, feature flags & platform dashboard

**Feature flags.** Each user-facing `Feature` (Section 7.2) can be tied to a platform flag. A request is allowed only when **the flag is on for this business/platform/app version AND the business has the module enabled AND the role grants the permission**; otherwise `403 FEATURE_DISABLED`.

| Flag control | Example |
|---|---|
| Global on/off (kill switch) | Turn off Import after a bug report, instantly |
| Rollout percentage | Daily cash closing for 10% of businesses, then 100% |
| Beta list | Owner ↔ personal link for 20 named businesses |
| Platform | Only on Android until the iOS fix ships |
| Minimum app version | Only for app versions that contain the feature |

Rules: core safety rules (business isolation, period lock, audit log, ledger posting, auth) are never flags. Turning a feature off never deletes its data — it becomes unavailable and returns when the flag is back on. Every flag has an owner and a planned removal date.

**Super-admin console (D22).** A separate interface — its own navigation and screens, not mixed into business screens — inside the same mobile app. It appears only when the signed-in account has the `PlatformAdmin` role; nobody else ever sees an entry point to it. If the admin also owns businesses, a switch at the top moves between **Admin console** and **My businesses**.

| Area | Screens and contents |
|---|---|
| **1. Feature flags** | List of flags with state; per flag: on/off, rollout %, beta businesses (search by business name), platforms (iOS/Android/web), minimum app version, owner, remove-by date; change history; confirm dialog for every change |
| **2. Growth & usage** | Signups (day/week/month), daily/monthly active users, D1/D7/D30 retention, active businesses by kind, template, country and currency, feature usage counts (invoices, returns, imports, statement links, reminders, closings…), onboarding funnel (signed up → business created → first entry) |
| **3. Health & cost** | API errors and response times (P50/P95) by area, background job runs and failures, usage-limit hits, push/email send failures, database size and growth, heaviest businesses by row count, app versions in use (for minimum-version decisions) |
| **4. Users & abuse** | Find a user by email; see their status, sign-in methods, sessions and the businesses they belong to (metadata only: name, kind, country, created, member count, row counts — never records or amounts); deactivate/reactivate, sign out everywhere; set the minimum app version; platform audit log of every admin action |

All numbers in areas 2 and 3 are anonymous aggregates computed by a daily job (and request/error counters flushed every few minutes); no third-party analytics SDKs (NFR-K3).

**Turning the mobile console off.** The console itself is behind a platform flag `AdminConsole` with per-platform settings. When the web admin console is live, switch iOS/Android off: the console disappears from the mobile app and its admin endpoints reject calls from mobile. Safety: the last enabled platform can't be switched off (no lock-out), and the flag can always be reset through the database by the owner role.

**Admin security.** The console requires the `PlatformAdmin` platform role **plus** an email code on every admin session (30-minute admin session); every admin action (flag change, deactivation, minimum-version change) is written to a platform audit log. No "sign in as user" — business records are reachable only through Owner-approved support access.

### 7.5 Lessons from LandTeller — kept and avoided

| Kept | Avoided |
|---|---|
| Feature × `PermissionFlags` bit set, roles defined in code | Every role's encoded permissions inside the JWT (stale until refresh, token grows with memberships) |
| `[FeatureAuthorize]` attribute + handler-level checks | `IncludeErrorDetails = true` and `RequireHttpsMetadata = false` in production |
| Feature → module map | An auth scheme that bypasses all permission checks (`ExternalApp`) — not needed here |
| `ICurrentUserContext` service | Permission checks that only read a route value named `projectId` — here the business comes from the token |
| Rate limits partitioned per user, else per IP | No automated tests for the role matrix — here a test asserts every role × feature cell |


---

## 8. Delivery Phases

| Phase | Name | Depends on |
|---|---|---|
| 0 | Product definition (this PRD + Architecture v2) | — |
| 1 | Multi-tenant foundation (backend) | 0 |
| 2 | Generalize the domain | 1 |
| 3 | Accounting upgrade | 2 |
| 4 | Identity & global readiness | 1 (4B, 4F can start anytime) |
| 5A | Mobile app v2 — every role, including Viewer, Support and Platform admin | 1 (API shape), tracks 2–4 |
| 6 | Operate & harden | runs alongside 3–5 |
| 7 | Launch (mobile) | 1–4, 5A, 6 |
| 5B | Web dashboard (after launch) | 7 |

### Phase 0 — Product definition

- PRD v2 (this document) reviewed and frozen.
- Architecture v2: tenancy design, request→business resolution, migration plan, report query strategy, ledger posting rules v2.
- Product name, branding, privacy policy and terms drafted.
- Sustainability plan for free hosting.

### Phase 1 — Multi-tenant foundation

- `Business` (name, kind, country, base currency, timezone, financial-year start month, calendar Gregorian/Hijri, Hijri offset, enabled modules, `LockedUntil`, soft-delete).
- `BusinessMember` (user, business, role, joined date, status).
- **Move to PostgreSQL:** Npgsql EF provider, new baseline migration, snake_case naming, row-level security policies on every business table, separate database roles for migrations (owner) and the API (no bypass).
- `BusinessId` on every business-scoped table; EF Core global query filters; unique indexes become per business (e.g. `(BusinessId, Sku)`, `(BusinessId, InvoiceNumber)`).
- Products become per business; `ProductUser` removed.
- **Auth & access foundation (Section 7):** platform/business role layers, `Feature` × `PermissionFlags` map, `[FeatureAuthorize]`, `ICurrentUserContext`, business-bound access token (`bid`/`brole`/`ver`), `switch-business` endpoint, 15-minute access tokens, session rows, refresh-token families with reuse detection and atomic rotation, change-password revokes other sessions.
- **Audit log:** one save interceptor records create/update/delete on financial records (who, when, business, entity, before/after). Same choke point later used by the period lock (3F).
- **Feature flags (D20):** `FeatureFlag` + per-business override tables, 60-second cache, checked inside `[FeatureAuthorize]` and returned by `GET /api/Me/context`; admin endpoints to change them (usable from Swagger before any admin screen exists), every change in a platform audit log.
- **Optimistic concurrency** (row version) on editable documents, so two members editing the same record can't silently overwrite each other.
- Reports: business-scoped (decision in Architecture v2 — preferred: replace raw SQL views with LINQ queries that inherit the global filter).
- `SystemSetting` (Hijri offset etc.) moves to per-business settings.
- **Migration:** all v1 data → Business #1 (kind Business, template Wholesale/Trading), owned by the existing user; v1 staff users become Staff members.
- **Tenant-isolation test suite** (first automated tests in the repo) plus a **role × feature matrix test** that asserts every cell of Section 7.2.
- All existing refresh tokens revoked at cut-over; users sign in once more to get business-bound tokens.

### Phase 2 — Generalize the domain

- Lookups split: **system** (statuses, movement types/sources, directions — global, seeded) vs **business-owned** (income/expense categories, units, tax rates — per business, seeded from template).
- Categories get a **type**: `Income` | `Expense` | `System`. `ExpenseType` and the user-facing part of `TransCategory` merge into one per-business category list.
- Product → **Item** with `TrackInventory` flag (services sellable without stock).
- Business templates and module toggles (Section 6).
- Textile-specific seed data (e.g. Cartidge, Folding) kept only in the migrated Business #1.
- Rebrand to **LedgerPal**: user-facing strings, emails, PDFs, app name and icon; rename solution/projects/namespaces (`HamzaTex.Api` → `LedgerPal.Api`) and bundle ids before the first store submission.

### Phase 3 — Accounting upgrade

**Principle:** the ledger holds two kinds of entries —
- **Earned entries** (accrual): sale/purchase posted on delivery; no money moves; no money account.
- **Money entries**: payments, income, expenses, transfers; always linked to exactly one money account.

**3A. Money accounts**
- `MoneyAccount`: name, kind (Cash, Bank, Mobile wallet, Card, Other), opening balance, opening date, archived.
- Payments, income and expenses require an account. Balance = opening + money in − money out.
- Transfers create two linked entries (out of A, into B) under system categories excluded from P&L.
- Account statement (running balance) per account.
- Migration: v1 `TransMode` Cash → "Cash" account, Bank → "Bank" account; "Credit" retired as a mode (unpaid is already tracked by receivables/payables). `TransMode` removed.

**3B. Income entries & category types**
- Income entries mirror expense entries (category, account, amount, date, notes).
- P&L groups by category type, replacing hard-coded category IDs (`ExpenseLedger.CategoryIds`).

**3C. Opening balances**
- Business "books start" date.
- Opening balances for money accounts, clients (receivable/payable) and stock (qty + unit cost via manual stock movement so averages start correctly).

**3D. Taxes**
- `TaxRate` per business (name, percentage, active).
- Business setting: prices tax-inclusive or tax-exclusive by default; tax registration number printed on documents.
- Order, purchase and invoice lines store tax rate, percentage snapshot and tax amount; documents show subtotal, tax total, grand total.
- Posting: sales/purchases at **net**; tax collected/paid under system categories excluded from P&L; client balances use **gross**; average cost/price use **net**.
- Tax report per period: collected, paid, net payable.

**3E. Returns / credit notes**
- Partial sales and purchase returns by line and quantity (v1 only supports full cancellation).
- Reverses stock using the existing dimension-override pattern; posts negative sale/purchase; reduces client balance; optional refund recorded as a payment.

**3F. Period lock**
- `Business.LockedUntil`; Owner-only.
- Creating, editing or deleting any dated record on/before the lock date is rejected — enforced at one point (save interceptor), not per service.

**3G. Budgets & recurring entries**
- Budgets: monthly limit per expense category; spent vs limit; alert at 80% and 100%.
- **Entry templates:** one `EntryTemplate` record serves both **favourites** (no schedule; repeated by one tap — S7) and **recurring entries** (with a schedule: daily/weekly/monthly/yearly, optional end date). A daily background job creates scheduled entries and notifies the user.

**3H. Reports**
- P&L by category type (tax excluded).
- **Pocket balance sheet**: money-account balances + receivables + stock value − payables. Shown as **Net Worth** for Personal businesses.
- Cash flow by account, account statements, tax report.
- All existing v1 reports remain, business-scoped, with PDF export.
- **Profit per sale and per item (S5):** margin = net sale price − average cost at the time of sale (already snapshotted in v1 as `AverageCostAtMovement`); item profitability report.
- **Ageing report (S10):** clients get default payment terms (days); credit orders/invoices/purchases get a due date (defaulted from terms, editable); receivables and payables grouped by days overdue.

**3I. Business ↔ personal money link (S1)**
- Available when the Owner also owns a Personal business.
- One action posts two linked entries atomically: an **owner's drawing** (money out of a business account, system category excluded from P&L) and **income from business** (money into a personal account). Reverse direction = **owner's capital** into the business.
- Deleting or editing one side updates the other; period lock applies to both.

**3J. Payment QR on documents (S4)**
- Business setting: payment details (account title, bank/wallet, account number or IBAN, or a payment link/URL) — free text, no country-specific standard in v2.
- Rendered as a QR plus text on invoice and statement PDFs and on the statement link (S2).

**3K. Daily cash closing (S6)**
- For a chosen cash account and date: show expected balance, user enters counted amount (optionally by note/coin denominations); the difference posts as **cash over/short** (system category, counted in P&L as other income/expense).
- One closing per account per day; a closed day can be reopened by Owner/Admin.

**3L. Alerts & monthly summary (S8, S9)**
- The daily background job (3G) also evaluates: stock at or below `ReorderLevel`, client balance above credit limit, documents past due date, budget at 80%/100%.
- On the 1st of each month (business timezone): push + email summary of last month — profit, best client, top expense category, receivables and payables outstanding.
- Each alert type can be turned off per user per business.

**Order:** 3A → 3B → 3C → 3D → 3E → 3F → 3G → 3H → 3I → 3J → 3K → 3L.

### Phase 4 — Identity & global readiness

**4A. Signup & onboarding**
- Register → email OTP verify → create-first-business wizard: kind, template, name, country (pre-fills currency, timezone, FY start, calendar).
- Record accepted terms/privacy version and timestamp.

**4B. Google & Apple sign-in**
- Native token on device (`expo-auth-session`, `expo-apple-authentication`); backend verifies against provider public keys; stored via ASP.NET Identity external logins.
- Auto-link to an existing account only when the provider email is verified.
- Support Apple private-relay emails; revoke Apple token on account deletion.

**4C. Teams & invites**
- Owner/Admin invites by email with a role; invite link expires in 7 days and is single-use (stored hashed); accepting requires signing in with the **same verified email** the invite was sent to, then adds membership (signing up first if needed).
- Nobody can invite with a role higher than their own; only the Owner can create Admins.
- Remove member, leave business, change role, transfer ownership.
- Replaces v1 "admin creates user" flow.

**4D. Global formatting (English-only, i18n/RTL-ready)**
- **API dates become ISO `yyyy-MM-dd`** (breaking change from v1 `"dd MMM, yyyy"`); the app formats per locale.
- **"Today" uses the business timezone**, not UTC.
- Currency symbol and minor units from the currency code (e.g. JPY 0, USD 2, KWD 3); rounding follows minor units; PDFs use business settings.
- Backend errors return a stable error code plus English text; all app text in `en.json`; layouts use start/end (not left/right).

**4E. Data rights**
- Export a business as CSV/Excel (zip).
- **Import from Excel/CSV (S12):** downloadable templates for clients, items, opening balances and past entries; upload → validation preview showing row errors → confirm. Imports go through the same services as manual entry (ledger posting, stock averages, period lock); a failed import changes nothing (all-or-nothing). Imported rows are tagged with an import batch id, and a batch can be rolled back while no later entries depend on it.
- Delete business: Owner only; 30-day grace period, then purge.
- Delete account: must first transfer or delete owned businesses; revokes Apple token; required by App Store and GDPR.

**4F. Abuse protection for public signup**
- Rate limits on register, login, OTP, password reset (ASP.NET Core rate limiter).
- Identity lockout after repeated failures; OTP resend cooldowns.

**4G. Client statement links (S2)**
- Owner/Admin/Staff create a link for one client: random token (stored hashed), expiry (default 30 days, max 90), revocable; one active link per client, re-sharing returns it.
- Public read-only page — **served by the API itself** (one small server-rendered HTML page at `/s/{token}`), so statement links work at launch without the web dashboard — shows business name, the client's current balance, statement for a period, and payment QR (S4). Nothing else of the business is reachable.
- Separate `ShareLink` authentication scheme scoped to exactly one client of one business, View only (pattern from LandTeller, which limits share links to View); rate-limited; `noindex`; every view logged in the audit log.

**Order:** 4A and 4C after Phase 1; 4B and 4F anytime; 4D together with Phase 5A; 4G after 3H.

### Phase 5 — Frontend v2 (mobile first)

**5A. Mobile app — the only client at launch, for every role**
- Rebrand; onboarding wizard; business switcher; module-driven navigation.
- Personal-mode home (wallets, budgets, net worth).
- Settings: members & invites, roles, money accounts, categories, tax rates, modules, period lock, business profile, **signed-in devices (sessions)**, **support access**.
- Tokens stored only in the device secure store (`expo-secure-store`); silent refresh on 401.
- New screens for transfers, income, returns, budgets, recurring entries, new reports, daily closing, business ↔ personal transfer, import.
- **Payment reminders (S3):** "Remind" on overdue clients opens WhatsApp (`wa.me` deep link) or the system share sheet with a pre-filled message (balance, due date, statement link). No SMS gateway.
- **Quick entry (S7):** favourites bar on home; calculator keypad in every amount field.
- **Privacy mode & app lock (S11):** eye toggle masks all amounts across the app (remembered per device); optional app lock with PIN or biometrics on open and after N minutes in background.
- Locale-aware formatting from business settings.
- **Role-aware navigation:** the same app adapts to Owner, Admin, Staff, Viewer and Support from `GET /api/Me/context` (permissions + modules + flags). Viewer and Support get a read-only experience: dashboards, reports, record browsing, audit log, PDF/zip exports through the share sheet; a banner shows when support access is active.
- **Super-admin console (D22):** a separate root interface in the same app, shown only to Platform admin accounts (with a switch to "My businesses" if they own any); requires an email code per admin session (30 minutes). Four areas: Feature flags, Growth & usage, Health & cost, Users & abuse (Section 7.5a). Can be switched off on mobile by the `AdminConsole` flag once the web admin console exists.

**5B. Web dashboard — after public launch (accountants, viewers, owners at a desk, platform admin)**
- Starts after launch, once the mobile app is stable. Separate web frontend on the same API and the same permission model; stack chosen in Architecture v2.
- Focus: reports and exports, browsing/searching/filtering all records, document entry on a large screen (invoices, orders, purchases, payments, expenses), settings and members.
- Every screen respects the role × feature matrix and the business's modules.
- Session security per Section 7.3 (cookie-held refresh token, in-memory access token).
- The super-admin console is rebuilt here as the web admin console; once it is live, the `AdminConsole` flag switches the mobile console off.
- Shared code between the two apps (API client, permission helper, formatting, validation) moves into a shared workspace package when 5B starts — not before.

### Phase 6 — Operate & harden

- Push notifications completed (device registration, recurring/budget/invite alerts).
- Automated backups; ability to restore a single business.
- Error tracking, structured logs, uptime monitoring.
- CI running build + isolation tests on every PR.
- Production CORS lock-down, email deliverability (SPF/DKIM/DMARC), secrets management.
- **Platform metrics (D21):** a daily job writes anonymous per-day counts (signups, active users, businesses by kind/template/country/currency, feature usage, cap hits, errors, row counts per business) to platform tables; the platform dashboard reads only those.

### Phase 7 — Launch

- Closed beta: migrated v1 business + 10–20 outside businesses and personal users.
- Store listings, screenshots, privacy labels, support channel, in-app feedback.
- Privacy-friendly product analytics.
- Optional in-app "support us" donation link (no paywall, no ads).
- Public release.

---

## 9. Functional Requirements

### 9.1 Tenancy & membership

- **FR-TEN-1** A user can belong to multiple businesses and switch the active business without signing in again.
- **FR-TEN-2** Every business-scoped read and write is restricted to the active business; no API returns or modifies another business's data.
- **FR-TEN-3** The active business is carried in the signed access token; switching business issues a new token only after membership is verified.
- **FR-TEN-4** Permissions are evaluated against the user's role in the active business using the feature × flag matrix (Section 7.2); features of disabled modules are rejected.
- **FR-TEN-5** Business-unique values (SKU, invoice number, category name) are unique only within a business.
- **FR-TEN-6** Each business stores its own country, currency, timezone, financial-year start, calendar, Hijri offset, modules and period lock.

### 9.2 Onboarding & identity

- **FR-ID-1** A user can sign up with email/password and verify by email OTP.
- **FR-ID-2** A user can sign up / sign in with Google or Apple.
- **FR-ID-3** After first sign-in, a user without a business is guided to create one (kind, template, name, country).
- **FR-ID-4** Owners/Admins can invite by email with a role no higher than their own; invites expire after 7 days, are single-use, can be revoked, and can only be accepted by the invited verified email.
- **FR-ID-5** Members can leave; Owners/Admins can remove members and change roles (except Owner).
- **FR-ID-6** An Owner can transfer ownership to another member.
- **FR-ID-7** Existing flows remain: password reset, change password, biometric login, refresh-token rotation.
- **FR-ID-8** The system records the terms/privacy version accepted and when.

### 9.2a Sessions & security

- **FR-SEC-1** Users can see their signed-in devices and sign out any one of them, or all.
- **FR-SEC-2** Changing or resetting a password, deactivation, and removal from or role change in a business take effect on the next request (≤ 60 s), not at token expiry.
- **FR-SEC-3** Reuse of a rotated refresh token signs the user out of that device's session family and notifies them.
- **FR-SEC-4** Users are notified by email of a sign-in from a new device.
- **FR-SEC-5** The app receives the active business's permission map and modules (`GET /api/Me/context`) and hides actions the user can't perform; the server enforces every check regardless.
- **FR-SUP-1** The Owner can grant support access for a chosen duration (max 7 days, default 24 h) and revoke it anytime.
- **FR-SUP-2** Support access is read-only (Viewer permissions) and expires automatically; members see a banner while it is active.
- **FR-SUP-3** Every support session and record viewed is written to the business's audit log.
- **FR-MOB-1** At launch every role — Owner, Admin, Staff, Viewer, Support and Platform admin — can sign in and do their work on the mobile app; navigation adapts to role, modules and flags.
- **FR-MOB-2** Viewer and Support users get read-only screens for dashboards, reports, records and audit log, and can export PDFs/zip via the share sheet.
- **FR-FLG-1** The Platform admin can switch any flaggable feature on/off globally and target it by rollout %, beta businesses, platform and minimum app version; changes apply within 60 seconds.
- **FR-FLG-2** A request to a flagged-off feature is rejected with `FEATURE_DISABLED`, and the apps hide the feature.
- **FR-FLG-3** Every flag change is recorded in a platform audit log (who, when, old, new).
- **FR-PAD-1** Only accounts with the Platform admin role see the Super-admin console; it has its own navigation with four areas — Feature flags, Growth & usage, Health & cost, Users & abuse.
- **FR-PAD-3** Growth & usage and Health & cost show anonymous aggregates only; they never expose amounts or business records.
- **FR-PAD-4** In Users & abuse, the Platform admin can find a user by email, see their sessions and the metadata of their businesses, deactivate/reactivate them, sign them out everywhere, and set the minimum app version; every action is audited.
- **FR-PAD-5** The Platform admin can switch the mobile console off per platform with the `AdminConsole` flag; the last enabled platform cannot be switched off.
- **FR-PAD-2** Platform admin screens require an extra email code per admin session and time out after 30 minutes.
- **FR-WEB-1** (after launch) Owners, Admins and Viewers can sign in to the web dashboard with the same account and sign-in methods as the mobile app.
- **FR-WEB-2** (after launch) The web dashboard offers reports, exports, record browsing and document entry within the user's permissions.

### 9.3 Domain setup

- **FR-SET-1** Owners/Admins can manage income/expense categories, units, tax rates, money accounts and enabled modules.
- **FR-SET-2** Disabled modules are hidden in the app and their endpoints reject writes.
- **FR-SET-3** Items can be goods (inventory tracked) or services (not tracked).
- **FR-SET-4** System categories (transfers, tax, opening balance, sales, purchases) cannot be edited or deleted.

### 9.4 Money accounts & entries

- **FR-ACC-1** Users can create money accounts with an opening balance and date, and archive them.
- **FR-ACC-2** Payments, income and expenses must reference a money account.
- **FR-ACC-3** Users can transfer between money accounts; transfers do not affect P&L.
- **FR-ACC-4** Users can view each account's balance and statement with running balance.
- **FR-ACC-5** Users can record opening balances for clients and stock as of the books start date.

### 9.5 Sales, purchases, invoices, payments (carried over, extended)

- **FR-DOC-1** v1 order, purchase, invoice, payment, allocation, advance-credit and reversal behaviour is preserved.
- **FR-DOC-2** Lines may carry a tax rate; documents show subtotal, tax and total.
- **FR-DOC-3** Users can create partial returns against delivered orders/purchases, reversing stock and ledger.
- **FR-DOC-4** Invoices and PDFs show business name, tax registration number, currency formatting and business date format.
- **FR-DOC-5** Document numbers (invoice, order, purchase, return) are sequential per business with a configurable prefix (e.g. `INV-0001`), with no gaps caused by failed saves.

### 9.6 Tax

- **FR-TAX-1** Businesses can define named tax rates and choose inclusive or exclusive pricing by default.
- **FR-TAX-2** Tax amounts are excluded from P&L and reported separately.
- **FR-TAX-3** Users can view a tax report (collected, paid, net) for any period and export it as PDF.

### 9.7 Controls

- **FR-LCK-1** Owners can set a lock date; any create/update/delete on dated records on or before it is rejected with a clear error.
- **FR-LCK-2** Changing the lock date is recorded (who, when, old, new).
- **FR-AUD-1** Every create, update and delete on financial records is written to an audit log (who, when, before/after), viewable by Owner, Admin and Viewer.

### 9.8 Personal finance

- **FR-PER-1** Users can set monthly budgets per expense category and see spent vs limit.
- **FR-PER-2** Users are notified at 80% and 100% of a budget.
- **FR-PER-3** Users can create recurring income/expense/transfer entries that are created automatically on schedule.
- **FR-PER-4** Personal businesses show Net Worth (accounts + money lent − money borrowed).
- **FR-PER-5** Personal users can track People they lend to or borrow from, with a running balance per person.
- **FR-PER-6** A Personal business Owner can invite family members (Admin or Viewer) to share it.
- **FR-LIM-1** Usage caps apply per user and per business (default: 5 businesses per user, 10 members per business, no entry cap); values live in configuration and change without a release; hitting a cap shows a clear message.

### 9.9 Reporting

- **FR-RPT-1** P&L by period and category type, respecting the business's financial year and calendar.
- **FR-RPT-2** Pocket balance sheet / net worth as of a date.
- **FR-RPT-3** Cash flow by money account.
- **FR-RPT-4** All v1 reports remain available, business-scoped.
- **FR-RPT-5** Every list and report has a PDF export.

### 9.10 Data rights

- **FR-DATA-1** Owners/Admins/Viewers can export all business data as CSV/Excel in a zip.
- **FR-DATA-2** Owners can delete a business; it is recoverable for 30 days, then purged.
- **FR-DATA-3** Users can delete their account once they own no businesses (or after transferring/deleting them).

### 9.10a Signature features

- **FR-SIG-1** An Owner with a Personal business can move money between a business account and a personal account in one action; both businesses get linked entries (drawing/capital in the business, income/expense in personal), kept in sync on edit/delete.
- **FR-SIG-2** Users with `ShareLinks:Create` can create, copy, re-share and revoke a client statement link; the link shows only that client's balance, statement and the business's payment QR, and expires.
- **FR-SIG-3** Users can send a payment reminder to a client via WhatsApp or the share sheet with a pre-filled message containing the balance, due date and statement link.
- **FR-SIG-4** Businesses can store payment details that print as a QR on invoices, statements and the statement link.
- **FR-SIG-5** Each sale shows its margin; a report ranks items by profit for a period.
- **FR-SIG-6** Users can close a cash account for a day by entering the counted amount; any difference is posted as cash over/short.
- **FR-SIG-7** Owners/Admins can save entry templates (favourites); allowed users can repeat them in one tap; amount fields include a calculator.
- **FR-SIG-8** Users receive alerts for low stock, clients over credit limit, overdue documents and budget thresholds, and can turn each type off.
- **FR-SIG-9** On the 1st of each month, Owners/Admins receive a push and email summary of the previous month.
- **FR-SIG-10** Users can view receivables and payables ageing (0–30, 31–60, 61–90, 90+ days) based on due dates.
- **FR-SIG-11** Users can hide all amounts with one tap and lock the app with a PIN or biometrics.
- **FR-SIG-12** Owners/Admins can import clients, items, opening balances and past entries from Excel/CSV templates with a validation preview, all-or-nothing apply, and rollback of an import batch.

### 9.11 Notifications

- **FR-NOT-1** Push and in-app notifications for invites, recurring entries created, budget thresholds, and existing v1 alerts.
- **FR-NOT-2** Notifications are scoped to the business they relate to.

---

## 10. Non-Functional Requirements

### Security & privacy

- **NFR-S1** Tenant isolation enforced centrally (global query filters + membership check) **and in the database** (PostgreSQL row-level security on every business table; the API's database role cannot bypass it). With no business context set, business tables return no rows.
- **NFR-S2** Automated isolation tests cover every business-scoped endpoint and run in CI.
- **NFR-S3** JWT signed with a secret from environment (never in source); refresh-token rotation retained.
- **NFR-S4** Rate limiting on auth/OTP endpoints; Identity lockout enabled.
- **NFR-S5** TLS everywhere; secrets in the host's secret store; CORS restricted to the web dashboard origin(s). Web dashboard keeps the refresh token in an httpOnly, Secure, SameSite cookie, never in browser storage.
- **NFR-S6** Personal data minimized; privacy policy states what is stored, why and for how long.
- **NFR-S7** Access tokens live 15 minutes with pinned algorithm and zero clock skew; refresh tokens are hashed, rotated, family-tracked and device-bound (Section 7.3).
- **NFR-S8** Production JWT bearer runs with `RequireHttpsMetadata = true` and `IncludeErrorDetails = false`; auth errors never reveal whether an email exists.
- **NFR-S9** Signing key supports rotation (current + previous key accepted during a rollover window).
- **NFR-S10** Tokens on device are kept only in the OS secure store.
- **NFR-S11** Statement links: ≥ 128-bit random tokens stored hashed, expiring, revocable, scoped to one client, View-only, rate-limited, `noindex`, every view audited.
- **NFR-S12** Imports are size-limited (e.g. 5 MB / 10,000 rows), parsed server-side without executing formulas or macros, and rate-limited per business.

### Performance

- **NFR-P1** P95 < 500 ms for core list/create endpoints at 10k businesses.
- **NFR-P2** Every business-scoped index leads with `BusinessId`.
- **NFR-P3** All lists paginated (`PagedList<T>`).

### Reliability

- **NFR-R1** ≥ 99.5% monthly availability.
- **NFR-R2** Daily automated backups, 30-day retention; documented single-business restore.
- **NFR-R3** Money-affecting writes (posting, allocation, stock) are transactional; no partial postings.
- **NFR-R4** Money-affecting `POST`s accept an `Idempotency-Key` header, so a retried request on a flaky mobile network never creates a duplicate sale, payment or expense.
- **NFR-R5** Editable documents use optimistic concurrency; a stale edit returns 409 instead of overwriting.
- **NFR-R6** The app sends its version; the API can require a minimum version and the app then prompts to update (protects breaking changes such as the ISO date switch).

### Correctness

- **NFR-C1** Reports are derived from the ledger, never stored totals.
- **NFR-C2** Amounts rounded to the business currency's minor units at posting.
- **NFR-C3** Migration verified by reconciliation: v1 P&L and client balances identical after migration.

### Localization

- **NFR-L1** No hard-coded user-facing strings in the app; all in locale files.
- **NFR-L2** Layout uses start/end; no left/right assumptions.
- **NFR-L3** API dates are ISO; formatting happens on the client or in PDFs using business settings.

### Cost

- **NFR-K1** Single shared database and single API deployment on **Railway, one region** (PostgreSQL 16+); no per-tenant infrastructure; privacy policy makes no data-residency promise.
- **NFR-K2** No paid per-message services (e.g. SMS) in core flows.
- **NFR-K3** Self-funded with optional donations: no ads, no ad/tracking SDKs, no paywall.
- **NFR-K4** Feature flags and platform metrics are built in-house on the existing database (no paid flag or analytics service).

### Store compliance

- **NFR-ST1** In-app account deletion (Apple/Google requirement).
- **NFR-ST2** Apple sign-in offered whenever Google sign-in is offered.
- **NFR-ST3** Accurate privacy labels / data-safety forms.

---

## 11. Data Migration (v1 → v2)

0. Copy the v1 MySQL data into a staging schema in the new PostgreSQL database (`pgloader`); every step below runs from there inside one PostgreSQL transaction, so a failed reconciliation rolls everything back.
1. Create Business #1 (kind Business, template Wholesale/Trading, currency and timezone from the current owner's setup, Hijri settings from `SystemSetting`).
2. Owner = existing v1 primary admin user; other v1 Admins become Admin members and v1 Staff become Staff members. v1 global `RoleId` is replaced by platform role `User` (the owner also gets `PlatformAdmin`).
3. Stamp `BusinessId = 1` on all existing rows.
4. Products → Items (all `TrackInventory = true`); drop `ProductUser`.
5. `ExpenseType` + user-facing `TransCategory` → per-business categories with types; existing IDs remapped.
6. `TransMode` Cash/Bank → money accounts "Cash"/"Bank"; Credit dropped (no account).
7. Reconcile: P&L, client balances, credit-debit and stock values match pre-migration snapshots exactly. Migration fails if not.

---

## 12. Risks & Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Cross-business data leak | Critical — trust and legal | Global filters, membership check, PostgreSQL row-level security, isolation tests in CI |
| Migration changes v1 numbers | High | Snapshot + reconciliation gate (Section 11) |
| Hosting cost outgrows a free app | High | Single shared infra, usage metrics, configurable usage caps, optional donations (D15, D16) |
| Scope creep toward full accounting | Medium | Out-of-scope list (5.3); single-entry locked (D3) |
| Personal + business in one UI confuses users | Medium | Module-driven navigation; Personal home is separate |
| Breaking API date format | Medium | Ship 4D together with the Phase 5A mobile app; regenerate client |
| A shipped feature misbehaves in production | High | Feature-flag kill switch, staged rollout |
| Admin account compromise | High | Extra email code per admin session, short admin sessions, platform audit log, no access to business records |
| Signup abuse / spam accounts | Medium | Rate limits, OTP verification, lockout |
| Stolen refresh token | High | Hashed storage, rotation, family reuse detection, device sessions, new-device email |
| Removed member keeps access until token expiry | High | `ver` check on every request (≤ 60 s), 15-minute access tokens |
| Duplicate postings from mobile retries | Medium | `Idempotency-Key` on money-affecting POSTs |
| Store rejection | Medium | Account deletion, Apple sign-in, privacy labels before submission |

---

## 13. Open Questions

None. All questions resolved.

### Resolved (2026-12-21)

- **Attachments:** not in v2.
- **Hosting:** Railway, single region, PostgreSQL 16+ (moved from MySQL 8; v1 data copied during the v1 → v2 migration).
- **Web access:** mobile first — every role on mobile at launch; separate web dashboard after launch (Phase 5B) (D13, revised 2026-12-21).
- **Super-admin:** feature flags (D20) and anonymous platform dashboard (D21), added 2026-12-21.
- **Support access:** Owner-approved, time-limited, read-only, audited (Section 7.1).
- **Staff role:** kept as drafted (D18).
- **Household sharing:** family members can be invited to a Personal business (D17).
- **Personal lend/borrow:** included as People (D17).
- **Usage caps:** generous, configurable (D15).
- **Funding:** self-funded + donations, no ads (D16).
- **Product name:** LedgerPal (D19), pending trademark and store-name checks before launch.
