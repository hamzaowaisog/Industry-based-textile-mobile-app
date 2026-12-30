---
version: 2.0-draft
supersedes: "Architecture v1 (2025-01-29, single-business, offline-first) — see git history"
inputDocuments:
  - _bmad-output/planning-artifacts/prd.md (v2)
  - backend/HamzaTex.Api (current code)
  - frontend/ (current Expo app)
  - ~/Desktop/LandTeller/landteller-backend (auth reference)
workflowType: architecture
project_name: LedgerPal
status: draft
date: "2026-12-21"
---

# Architecture v2 — LedgerPal

**Author:** Mir Hamza · **Date:** 2026-12-21 · **Status:** Draft for review

This document turns PRD v2 into concrete technical decisions. Every diagram is Mermaid (renders on GitHub, VS Code/Rider Markdown preview, and most Markdown viewers).

> Naming: "LedgerPal" is the product. The code is still `HamzaTex.Api` until the Phase 2 rename (`LedgerPal.Api`). Diagrams use the target names.

## Contents

1. [Guiding principles](#1-guiding-principles)
2. [System context & deployment](#2-system-context--deployment)
3. [Backend structure](#3-backend-structure)
4. [Multi-tenancy](#4-multi-tenancy)
5. [Identity, auth & permissions](#5-identity-auth--permissions)
6. [Data model (ERDs)](#6-data-model-erds)
7. [Ledger & posting rules](#7-ledger--posting-rules)
8. [Documents, stock & lifecycles](#8-documents-stock--lifecycles)
9. [Reports](#9-reports)
10. [Signature feature designs](#10-signature-feature-designs)
11. [Background jobs & notifications](#11-background-jobs--notifications)
12. [Cross-cutting: idempotency, concurrency, audit, period lock](#12-cross-cutting-idempotency-concurrency-audit-period-lock)
13. [API conventions](#13-api-conventions)
14. [Frontends (mobile first, web after launch)](#14-frontends-mobile-first-web-after-launch)
15. [Testing strategy](#15-testing-strategy)
16. [v1 → v2 data migration](#16-v1--v2-data-migration)
17. [Operations](#17-operations)
18. [Decision log](#18-decision-log)
19. [Build order](#19-build-order)

---

## 1. Guiding principles

| # | Principle | What it means in practice |
|---|---|---|
| P1 | **One choke point per rule** | Tenancy stamping, period lock, audit and versioning all live in one EF Core save interceptor; every ledger write goes through one `LedgerService`. No per-service copies. |
| P2 | **Isolation by default** | Every business table has `BusinessId` and an EF global query filter. Forgetting a filter must be impossible, not just unlikely. |
| P3 | **Keep the monolith** | One ASP.NET Core API project, one PostgreSQL database, one Railway region. No microservices, no message broker, no Redis. |
| P4 | **Reports are derived** | No stored totals; reports are LINQ over the ledger. Raw SQL views are retired. |
| P5 | **Server enforces, clients reflect** | Apps hide what users can't do; the API checks every request regardless. |
| P6 | **Free to run** | Only services with a free tier or flat cost: FCM, SMTP free tier, Railway. No SMS, no AI APIs, no file storage. |
| P7 | **Boring tech we already use** | .NET 9, EF Core + Npgsql (PostgreSQL), FluentValidation, QuestPDF, MailKit, FirebaseAdmin, Expo, React Query, Zustand, i18next, Orval. New dependencies only where listed in §18. |

---

## 2. System context & deployment

### 2.1 System context

```mermaid
flowchart LR
    subgraph People
        OW["Owner / Admin / Staff<br/>(mobile)"]
        AC["Accountant / Viewer / Support<br/>(mobile at launch, web later)"]
        PU["Personal user<br/>(mobile)"]
        CL["Client of a business<br/>(statement link, no account)"]
        PA["Platform admin<br/>(mobile admin section at launch)"]
    end

    subgraph LedgerPal
        MOB["Mobile app<br/>Expo / React Native"]
        WEB["Web dashboard<br/>React SPA — after launch"]
        API["LedgerPal API<br/>ASP.NET Core 9"]
        DB[("PostgreSQL 16")]
    end

    subgraph External["External services (free / flat cost)"]
        FCM["Firebase Cloud Messaging"]
        SMTP["Transactional SMTP"]
        IDP["Google & Apple<br/>sign-in"]
        WA["WhatsApp / OS share sheet"]
    end

    OW --> MOB
    PU --> MOB
    AC --> MOB
    PA --> MOB
    AC -. "after launch" .-> WEB
    PA -. "after launch" .-> WEB
    CL -->|"/s/{token} HTML page served by API"| API
    MOB -->|"HTTPS + JWT"| API
    WEB -. "HTTPS + JWT" .-> API
    API --> DB
    API --> FCM
    API --> SMTP
    MOB -->|"ID token"| IDP
    API -->|"verify via JWKS"| IDP
    MOB -->|"deep link"| WA
```

### 2.2 Deployment (Railway, single region)

```mermaid
flowchart TB
    subgraph Railway["Railway project: ledgerpal (one region)"]
        subgraph PROD["Environment: production"]
            APIP["api service<br/>Docker: LedgerPal.Api<br/>1 instance"]
            WEBP["web service — after launch<br/>static build of dashboard"]
            DBP[("postgres service<br/>PostgreSQL 16 + volume")]
            BKP["backup cron service<br/>nightly pg_dump"]
        end
        subgraph STG["Environment: staging"]
            APIS["api"] --- DBS[("postgres")]
            WEBS["web"]
        end
    end
    STORE[("Off-site backup bucket<br/>S3-compatible, 30-day retention")]
    APIP --> DBP
    BKP --> DBP
    BKP --> STORE
    WEBP -. "calls" .-> APIP
    DNS["DNS<br/>api.ledgerpal.app / app.ledgerpal.app"] --> APIP
    DNS --> WEBP
```

- **Single API instance** in v2. Background jobs run in-process (§11). `ponytail:` single instance means no distributed locking; if we ever run 2+ instances, add a PostgreSQL advisory lock (`pg_try_advisory_lock`) around each job and move the per-user `ver` cache invalidation to a short TTL only.
- Domain names are placeholders until the trademark/domain check (PRD D19).
- Staging mirrors production and is where migrations are rehearsed against a copy of real data.

---

## 3. Backend structure

### 3.1 Project layout (keep the single project — P3)

```
backend/
  LedgerPal.Api/                    (renamed from HamzaTex.Api in Phase 2)
    Auth/                           NEW  Features, PermissionFlags, RolePermissions, FeatureAuthorizeAttribute,
                                         CurrentUserContext, ShareLinkAuthenticationHandler, ExternalLoginVerifier
    Tenancy/                        NEW  IBusinessScoped, BusinessSaveChangesInterceptor, BusinessClock, ModuleMap
    Ledger/                         NEW  LedgerService (only writer of Transactions), PostingRules, SystemCategories
    Jobs/                           NEW  DailyJobsHostedService + one class per job
    Controllers/  Entities/  Models/  Services/  Services/ViewModel/  Validation/  Helpers/  Data/  Migrations/
  LedgerPal.Api.Tests/              NEW  xUnit + Testcontainers (PostgreSQL)
web/                                NEW  web dashboard (React + Vite)
frontend/                           mobile app (Expo)
```

The existing layer convention (Entity → Dto → ViewModel → Validation → Service → Controller) stays exactly as today.

### 3.2 Component view

```mermaid
flowchart TB
    subgraph Pipeline["HTTP pipeline"]
        RL["Rate limiter"]
        AU["Authentication<br/>Bearer · ShareLink"]
        OTV["OnTokenValidated<br/>user active + ver check"]
        MV["MinAppVersion filter"]
        FA["FeatureAuthorize filter<br/>role × feature × module"]
        ID["Idempotent filter<br/>money POSTs"]
        VAL["FluentValidation"]
    end

    subgraph App["Application"]
        CTRL["Controllers<br/>(BaseController)"]
        SVC["Domain services<br/>Order, Purchase, Payment, Entry,<br/>Invoice, Return, Client, Item, ..."]
        LED["LedgerService<br/>only writer of Transactions"]
        STK["StockMovementsService<br/>weighted averages + row lock"]
        RPT["ReportService<br/>LINQ over ledger"]
        PDF["PdfService (QuestPDF)"]
        NOTI["NotificationService<br/>push + in-app + email"]
        CUC["ICurrentUserContext<br/>user, bid, role, permissions"]
    end

    subgraph Data["Data"]
        CTX["ApplicationDbContext<br/>global query filters"]
        INT["BusinessSaveChangesInterceptor<br/>stamp · lock · version · audit"]
        DB[("PostgreSQL")]
    end

    JOBS["DailyJobsHostedService"]

    RL --> AU --> OTV --> MV --> FA --> ID --> VAL --> CTRL
    CTRL --> SVC
    SVC --> LED
    SVC --> STK
    SVC --> PDF
    SVC --> NOTI
    CTRL --> RPT
    SVC --> CUC
    LED --> CTX
    STK --> CTX
    RPT --> CTX
    CTX --> INT --> DB
    JOBS --> SVC
```

### 3.3 Request pipeline order

```mermaid
flowchart LR
    A["Request"] --> B["UseExceptionHandler"]
    B --> C["UseRateLimiter"]
    C --> D["UseAuthentication"]
    D --> E["UseAuthorization<br/>global [Authorize]"]
    E --> F["MVC filters:<br/>MinAppVersion → FeatureAuthorize →<br/>Idempotent → validation"]
    F --> G["Controller action"]
    G --> H["Response&lt;T&gt; envelope"]
```

---

## 4. Multi-tenancy

### 4.1 Model

- Every business-owned entity implements `IBusinessScoped { int BusinessId { get; set; } }`.
- `ApplicationDbContext.OnModelCreating` loops over all entity types implementing `IBusinessScoped` and applies `HasQueryFilter(e => e.BusinessId == _currentBusinessId)`. One loop, no per-entity code.
- `_currentBusinessId` comes from `ICurrentUserContext.BusinessId` (the `bid` claim) — or from an explicit job/share-link scope (§4.4).
- Global system rows (system categories, lookups) use `BusinessId = null` where an entity mixes both; their filter is `e.BusinessId == bid || e.BusinessId == null`.
- Every business-scoped index leads with `BusinessId` (e.g. `(BusinessId, TransDate)`, `(BusinessId, Sku)` unique).

### 4.1a Row-level security (database-enforced isolation)

Every table of an `IBusinessScoped` entity gets, in the baseline migration:

```sql
ALTER TABLE transactions ENABLE ROW LEVEL SECURITY;
ALTER TABLE transactions FORCE ROW LEVEL SECURITY;
CREATE POLICY business_isolation ON transactions
  USING      (business_id = current_setting('app.business_id', true)::int)
  WITH CHECK (business_id = current_setting('app.business_id', true)::int);
-- tables with global system rows (categories):
--   USING (business_id IS NULL OR business_id = current_setting('app.business_id', true)::int)
--   WITH CHECK (business_id = current_setting('app.business_id', true)::int)
```

A migration helper generates these for every scoped table, so a new table can't ship without a policy (a test checks `pg_class.relrowsecurity` and `relforcerowsecurity` for every scoped table).

| Database role | Used by | Rights |
|---|---|---|
| `ledgerpal_owner` | migrations only (separate connection string `ConnectionStrings:Migrations`) | owns all tables; DDL |
| `ledgerpal_app` | the API and jobs at runtime | DML only; **not** owner, **no** `BYPASSRLS` → policies always apply |

How the API sets the context:

```mermaid
sequenceDiagram
    autonumber
    participant EF as EF Core (Npgsql)
    participant CI as BusinessConnectionInterceptor
    participant PG as PostgreSQL (role ledgerpal_app)
    EF->>CI: ConnectionOpened (pooled connection)
    CI->>CI: bid = current scope (token, job, share link) or none
    CI->>PG: SELECT set_config('app.business_id', bid or '', false)
    EF->>PG: SELECT ... FROM transactions WHERE business_id = @bid (EF filter)
    PG->>PG: RLS policy also applies: business_id = app.business_id
    PG-->>EF: rows of this business only
    EF->>PG: connection returned to pool
    PG->>PG: Npgsql resets session state (DISCARD ALL) → setting cleared
```

- **Fail closed:** with no business context, `current_setting(..., true)` is empty → business tables return nothing and inserts are rejected.
- **Scope changes inside one transaction** (only `OwnerTransferService`, §4.5, and per-business job loops) call `set_config` again before touching the next business.
- Tables without RLS: identity and platform tables (`AspNetUsers`, `Business`, `BusinessMember`, `Invite`, `UserSession`, `RefreshToken`, `DeviceToken`, system lookups, `JobRun`). They are reached before a business is chosen (sign-in, `switch-business`) and are protected by application checks.
- `ponytail:` one extra `set_config` round trip per connection open. If it ever shows up in latency, batch it into the first command — not before.

### 4.2 Defence in depth

```mermaid
flowchart TB
    R["Incoming request for business data"]
    L1["Layer 1 — Token<br/>bid claim is signed; switching business<br/>requires a membership check"]
    L2["Layer 2 — ver check<br/>removed members are cut off ≤ 60 s"]
    L3["Layer 3 — FeatureAuthorize<br/>role in bid grants feature + flag;<br/>module enabled"]
    L4["Layer 4 — Global query filter<br/>every query gets WHERE business_id = bid"]
    L5["Layer 5 — Save interceptor<br/>inserts stamped with bid; updates/deletes<br/>of rows from another business throw"]
    L6["Layer 6 — FK resolution rule<br/>referenced ids (ClientId, ItemId, AccountId...)<br/>are loaded through filtered DbSets → 404 if foreign"]
    L8["Layer 7 — PostgreSQL row-level security<br/>database rejects rows of other businesses<br/>even for raw SQL or a forgotten filter"]
    L7["Layer 8 — Tests<br/>isolation suite hits every endpoint<br/>as a member of another business;<br/>RLS tests query as the app role"]
    R --> L1 --> L2 --> L3 --> L4 --> L5 --> L6 --> L8
    L7 -. "proves" .-> L4
    L7 -. "proves" .-> L6
    L7 -. "proves" .-> L8
```

### 4.3 Rules that keep isolation airtight

| Rule | Why |
|---|---|
| No `IgnoreQueryFilters()` outside `Tenancy/` and `Jobs/` (enforced by a test that greps the source) | Prevents accidental cross-business reads |
| **EF Core only — no raw SQL in application code** (`FromSql*`, `ExecuteSql*`, `SqlQuery*` banned at compile time by `Microsoft.CodeAnalysis.BannedApiAnalyzers`). Two named exceptions: RLS/role DDL inside migrations, and the one `set_config` call in `BusinessConnectionInterceptor` | Raw SQL bypasses EF filters; one banned list makes the rule enforceable, not a convention |
| Services never trust an incoming foreign id — they load it via the filtered `DbSet` | A forged `ClientId` from another business resolves to "not found" |
| SQL views (`v_client_balance`, `v_monthly_*`) are dropped; reports use LINQ (§9) | Views bypass EF filters (and run with the view owner's rights, skipping RLS unless created `security_invoker`) |
| The API never connects as `ledgerpal_owner` | The owner role would bypass RLS |
| `BusinessId` is never in a request DTO | Clients can't choose the business except via `switch-business` |

### 4.4 Where the business id comes from

```mermaid
flowchart TD
    S{"Who is calling?"}
    S -->|"Signed-in user (Bearer)"| T["bid claim from access token"]
    S -->|"Statement link (ShareLink scheme)"| U["BusinessId + ClientId stored on the ShareLink row"]
    S -->|"Background job"| J["JobScope.Begin(businessId)<br/>sets the EF filter value and<br/>app.business_id per iteration"]
    S -->|"Platform admin endpoint"| P["No business context;<br/>only platform tables (users, businesses metadata)"]
    S -->|"Signed-in, no business yet"| N["bid absent → only /Me, /Businesses (create/list),<br/>/Auth endpoints are allowed"]
```

### 4.5 The one cross-business write

The business ↔ personal money link (§10.1) writes to two businesses in one database transaction. It runs inside `OwnerTransferService`, which: checks the caller is **Owner of both**, opens explicit scopes for each side (switching both the EF filter value and `app.business_id` between the two inserts), and posts both entries with the same `LinkId`. It is the only code path allowed to do this, and it has its own isolation tests.

---

## 5. Identity, auth & permissions

Implements PRD §7 (locked decision D10).

### 5.1 Role & permission model

```mermaid
classDiagram
    class PlatformRole {
        <<enum>>
        PlatformAdmin = 1
        User = 2
    }
    class BusinessRole {
        <<enum>>
        Owner = 10
        Admin = 11
        Staff = 12
        Viewer = 13
        Support = 14
    }
    class PermissionFlags {
        <<flags>>
        None = 0
        Create = 1
        View = 2
        Edit = 4
        Delete = 8
        All = 15
    }
    class Feature {
        <<enum, id ≤ 255>>
        BusinessSettings
        Members
        Ownership
        PeriodLock
        MoneyAccounts
        AccountBalances
        Categories
        Entries
        Clients
        Items
        StockMovements
        Orders
        Purchases
        Returns
        Invoices
        Payments
        OthersEntries
        Budgets
        EntryTemplates
        OwnerDrawings
        DailyClosing
        ShareLinks
        Reports
        DataExport
        DataImport
        AuditLog
    }
    class RolePermissions {
        <<static>>
        +Dictionary~BusinessRole, Dictionary~Feature, PermissionFlags~~ Map
        +bool Has(role, feature, flag)
    }
    class ModuleMap {
        <<static>>
        +Dictionary~Feature, Module~ FeatureToModule
    }
    RolePermissions --> BusinessRole
    RolePermissions --> Feature
    RolePermissions --> PermissionFlags
    ModuleMap --> Feature
```

- `Support` (14) = Viewer permissions, only via an Owner-granted, expiring membership (PRD D14).
- The matrix in PRD §7.2 is the single source; a unit test asserts every cell of `RolePermissions.Map` against it.

### 5.2 Token anatomy

```mermaid
flowchart LR
    subgraph AT["Access token (JWT, HS256, 15 min)"]
        a1["sub = userId"]
        a2["email"]
        a3["jti, iat"]
        a4["srole = platform role"]
        a5["bid = active business (optional)"]
        a6["brole = role in bid"]
        a7["ver = user.AuthVersion"]
        a8["sid = session id"]
    end
    subgraph RT["Refresh token (opaque, 64 bytes)"]
        r1["stored as SHA-256 hash"]
        r2["belongs to a UserSession (= token family)"]
        r3["rotated on every use"]
        r4["30-day sliding expiry"]
    end
```

`ver` is bumped on: password change/reset, deactivation, role change or removal in any business, sign-out-everywhere, support access granted/revoked/expired.

### 5.3 Sign-in, pick business, switch business

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant App as Mobile / Web
    participant API as LedgerPal API
    participant DB as PostgreSQL

    U->>App: Email + password (or Google/Apple)
    App->>API: POST /api/Auth/login {deviceName, platform}
    API->>DB: Verify credentials, lockout, email confirmed
    API->>DB: Create UserSession + RefreshToken (hashed)
    API->>DB: Read LastBusinessId + membership
    API-->>App: accessToken {bid = last business if still member}, refreshToken
    App->>API: GET /api/Me/context
    API-->>App: user, businesses[] with roles, active business permissions + modules
    U->>App: Switch to another business
    App->>API: POST /api/Auth/switch-business {businessId}
    API->>DB: Membership active? (not expired for Support)
    alt member
        API->>DB: Save LastBusinessId
        API-->>App: new accessToken {bid, brole}
    else not a member
        API-->>App: 403
    end
```

### 5.4 Refresh with rotation and reuse detection

```mermaid
sequenceDiagram
    autonumber
    participant App
    participant API
    participant DB

    App->>API: POST /api/Auth/refresh {refreshToken} (web: cookie)
    API->>DB: Find RefreshToken by SHA-256 hash
    alt not found or expired
        API-->>App: 401 → sign in again
    else already rotated (UsedAt set) → REUSE
        API->>DB: Revoke the whole UserSession + all its tokens
        API->>DB: Bump user.AuthVersion
        API->>API: Notify user "suspicious sign-in activity"
        API-->>App: 401 → sign in again
    else active
        API->>DB: EF ExecuteUpdateAsync: set UsedAt = now<br/>where Id = id and UsedAt is null (1 row = winner)
        alt 1 row updated
            API->>DB: Insert new RefreshToken in same session
            API-->>App: new access + refresh tokens
        else 0 rows (lost the race)
            API-->>App: 409 → app retries once with the newest token it holds
        end
    end
```

### 5.5 Refresh-token decision tree

```mermaid
flowchart TD
    A["Refresh request"] --> B{"Hash found?"}
    B -- No --> X1["401"]
    B -- Yes --> C{"Session revoked<br/>or user inactive?"}
    C -- Yes --> X1
    C -- No --> D{"Token expired?"}
    D -- Yes --> X1
    D -- No --> E{"Token already used?"}
    E -- Yes --> F["Revoke session family<br/>bump ver<br/>notify user"] --> X1
    E -- No --> G{"Atomic mark-used<br/>affected 1 row?"}
    G -- No --> X2["409 retry"]
    G -- Yes --> H["Issue new pair<br/>update session LastUsedAt"]
```

### 5.6 Authorization decision tree (every protected endpoint)

```mermaid
flowchart TD
    A["Request with Bearer token"] --> B{"Signature, issuer, audience,<br/>lifetime, alg = HS256?"}
    B -- No --> R401["401"]
    B -- Yes --> C{"User active and<br/>token ver == AuthVersion?<br/>(cached 60 s)"}
    C -- No --> R401
    C -- Yes --> D{"Endpoint needs a business?"}
    D -- No --> OK["Run action"]
    D -- Yes --> E{"bid claim present?"}
    E -- No --> R403a["403 select a business"]
    E -- Yes --> FL{"Platform flag on for this<br/>business, platform, app version?"}
    FL -- No --> R403f["403 FEATURE_DISABLED"]
    FL -- Yes --> F{"Feature's module enabled<br/>for this business?"}
    F -- No --> R403b["403 module disabled"]
    F -- Yes --> G{"RolePermissions.Has(brole,<br/>feature, flag)?"}
    G -- No --> R403c["403"]
    G -- Yes --> H{"Handler rules:<br/>own-record? period lock?<br/>owner-only action?"}
    H -- Fails --> R4xx["403 / 409 with error code"]
    H -- Passes --> OK
```

### 5.7 Google / Apple sign-in linking

```mermaid
flowchart TD
    A["App obtains provider ID token"] --> B["POST /api/Auth/external {provider, idToken}"]
    B --> C{"Token valid?<br/>signature via JWKS, aud = our client id,<br/>not expired, nonce matches"}
    C -- No --> X["401"]
    C -- Yes --> D{"AspNetUserLogins has<br/>(provider, subject)?"}
    D -- Yes --> L["Sign in that user"]
    D -- No --> E{"Provider says email verified<br/>AND a user with that email exists?"}
    E -- Yes --> F["Link login to existing user"] --> L
    E -- No --> G["Create user (email confirmed),<br/>link login"] --> N["Sign in → onboarding wizard"]
```

- Google: `Google.Apis.Auth` `GoogleJsonWebSignature.ValidateAsync`.
- Apple: OIDC discovery + `ConfigurationManager<OpenIdConnectConfiguration>` (already in the JwtBearer dependency tree). Store Apple refresh token only to revoke on account deletion.

### 5.8 Invite flow

```mermaid
sequenceDiagram
    autonumber
    actor O as Owner/Admin
    participant API
    participant Mail as SMTP
    actor I as Invitee
    O->>API: POST /api/Members/invites {email, role}
    API->>API: role ≤ inviter's role? caps OK (≤ 10 members)?
    API->>API: Create Invite (token hashed, 7-day expiry)
    API->>Mail: Email with link app.ledgerpal.app/invite/{token}
    I->>API: Open link → sign in / sign up
    API->>API: Invite valid, unused, not expired?
    API->>API: Signed-in verified email == invite email?
    alt matches
        API->>API: Create BusinessMember, mark invite accepted
        API-->>I: Switch into the business
    else different email
        API-->>I: 403 "sign in as the invited email"
    end
```

### 5.9 Web dashboard session (Phase 5B, after launch)

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser (SPA)
    participant API
    B->>API: POST /api/Auth/login {client: "web"}
    API-->>B: body = accessToken, cookie lp_rt (HttpOnly, Secure,<br/>SameSite=Strict, Path=/api/Auth/refresh)
    Note over B: access token kept in memory only
    B->>API: GET /api/... Authorization: Bearer
    API-->>B: 401 (expired)
    B->>API: POST /api/Auth/refresh + header X-LP-Client: web (cookie sent automatically)
    API-->>B: new accessToken + rotated cookie
```

CSRF is covered by `SameSite=Strict`, the cookie being scoped to the refresh path only, and the required custom header (browsers can't send it cross-site without CORS approval). CORS allows only the dashboard origin.

### 5.10 Statement-link (ShareLink) access

```mermaid
sequenceDiagram
    autonumber
    actor C as Client (no account)
    participant API as API (serves the page)
    C->>API: GET /s/{token}
    API->>API: ShareLink scheme: hash token, find row,<br/>not revoked, not expired, rate limit by IP
    API->>API: Scope = (BusinessId, ClientId), View only
    API->>API: Audit "statement viewed"
    API-->>C: small server-rendered HTML page: business name,<br/>balance, statement lines, payment QR (SVG)
```

### 5.11 Lifecycles

```mermaid
stateDiagram-v2
    direction LR
    state "Refresh token" as RT {
        [*] --> Active
        Active --> Used: rotated
        Active --> Revoked: logout / session revoked
        Active --> Expired: 30 days idle
        Used --> [*]
        Revoked --> [*]
        Expired --> [*]
    }
```

```mermaid
stateDiagram-v2
    direction LR
    state "Invite" as INV {
        [*] --> Pending
        Pending --> Accepted: invitee accepts with same email
        Pending --> Revoked: owner/admin revokes
        Pending --> Expired: 7 days
    }
    state "Support access" as SUP {
        [*] --> Granted: owner grants (≤ 7 days)
        Granted --> Ended: owner revokes
        Granted --> Ended: expiry (job)
        Ended --> [*]
    }
```

### 5.12 Feature flags

```mermaid
erDiagram
    FeatureFlag ||--o{ FeatureFlagOverride : "per business"
    FeatureFlag ||--o{ PlatformAuditEntry : "changes logged"
    FeatureFlag {
        string Key PK "matches Feature enum name"
        bool Enabled "global kill switch"
        int RolloutPercent "0-100"
        int Platforms "bit flags iOS Android Web"
        string MinAppVersion
        string Owner
        date RemoveBy
        timestamptz UpdatedAt
    }
    FeatureFlagOverride {
        string FlagKey PK
        int BusinessId PK
        bool Enabled "beta list or exclusion"
    }
    PlatformAuditEntry {
        bigint Id PK
        int AdminUserId FK
        string Action
        string Target
        jsonb Changes
        timestamptz At
    }
```

Evaluation (cached 60 s, no business data needed):

```mermaid
flowchart TD
    A["IsOn(flag, businessId, platform, appVersion)"] --> B{"Flag exists for this feature?"}
    B -- No --> ON["on (feature not flagged)"]
    B -- Yes --> C{"Override row for business?"}
    C -- Yes --> OV["use override value"]
    C -- No --> D{"Enabled globally?"}
    D -- No --> OFF["off"]
    D -- Yes --> E{"Platform allowed and<br/>appVersion ≥ MinAppVersion?"}
    E -- No --> OFF
    E -- Yes --> F{"hash(flag + businessId) mod 100<br/>< RolloutPercent?"}
    F -- Yes --> ON
    F -- No --> OFF
```

- The hash makes rollout **sticky**: a business stays in or out as the percentage grows.
- `FeatureFlag`, overrides and platform tables have no `BusinessId` row-level security; only the platform admin endpoints write them.
- Flags never cover isolation, period lock, audit, ledger posting or auth (a test asserts those features have no flag).

### 5.13 Super-admin console (in the mobile app until web admin exists)

The console is a **separate root interface** of the same Expo app — its own navigator, screens and API group (`/api/Platform/*`) — not a section inside business screens.

**Which interface opens after sign-in:**

```mermaid
flowchart TD
    A["Signed in → GET /api/Me/context"] --> B{"srole = PlatformAdmin?"}
    B -- No --> APP["Business app<br/>(role-aware navigation)"]
    B -- Yes --> C{"AdminConsole flag on<br/>for this platform?"}
    C -- No --> D["Business app only<br/>+ note: use the web admin console"]
    C -- Yes --> E{"Admin also member<br/>of any business?"}
    E -- No --> ADM["Super-admin console"]
    E -- Yes --> F["Mode switch at top:<br/>Admin console ⇄ My businesses<br/>(last choice remembered)"]
    F --> ADM
    F --> APP
    ADM --> G{"Valid adm claim<br/>(email code ≤ 30 min ago)?"}
    G -- No --> H["Email code screen"] --> ADM
    G -- Yes --> I["Console home"]
```

**Console screen map:**

```mermaid
flowchart LR
    HOME["Console home<br/>today's key numbers + alerts"] --> FF["1 · Feature flags"]
    HOME --> GU["2 · Growth & usage"]
    HOME --> HC["3 · Health & cost"]
    HOME --> UA["4 · Users & abuse"]
    FF --> FF1["Flag list"] --> FF2["Flag detail: on/off, rollout %,<br/>beta businesses, platforms,<br/>min app version, owner, remove-by"] --> FF3["Change history"]
    GU --> GU1["Signups · DAU/MAU · retention D1/D7/D30"]
    GU --> GU2["Businesses by kind, template,<br/>country, currency"]
    GU --> GU3["Feature usage · onboarding funnel"]
    HC --> HC1["Errors & response times by area"]
    HC --> HC2["Job runs & failures ·<br/>push/email failures"]
    HC --> HC3["DB size & growth · heaviest businesses<br/>(row counts) · usage-limit hits"]
    HC --> HC4["App versions in use"]
    UA --> UA1["Find user by email"] --> UA2["User detail: status, sign-in methods,<br/>sessions, businesses (metadata only)"]
    UA2 --> UA3["Deactivate / reactivate ·<br/>sign out everywhere"]
    UA --> UA4["Minimum app version"]
    UA --> UA5["Platform audit log"]
```

**Admin session and a flag change:**

```mermaid
sequenceDiagram
    autonumber
    actor PA as Platform admin
    participant App as Mobile app (Super-admin console)
    participant API
    participant DB
    PA->>App: Open Admin console
    App->>API: POST /api/Platform/step-up (srole must be PlatformAdmin, AdminConsole on for platform)
    API->>PA: Email code
    PA->>App: Enter code
    App->>API: POST /api/Platform/step-up/verify
    API-->>App: admin token (claim adm = true, 30 min)
    App->>API: PUT /api/Platform/flags/Import {enabled: false}
    API->>DB: update flag + PlatformAuditEntry
    API->>API: evict flag cache
    API-->>App: 200 (all apps see it within 60 s)
    App->>API: GET /api/Platform/metrics?area=growth&from&to
    API->>DB: read PlatformDailyMetric only
    API-->>App: anonymous counts and trends
```

**Where each area's numbers come from:**

| Area | Source | Contains business data? |
|---|---|---|
| Feature flags | `FeatureFlag`, `FeatureFlagOverride`, `PlatformAuditEntry` | Business id + name only for beta lists |
| Growth & usage | `PlatformDailyMetric` written by the daily metrics job (per-business loop with `JobScope`, counts only) | No |
| Health & cost | Request/error counters (in-process middleware, flushed to `PlatformDailyMetric` every 5 min), `JobRun`, notification send results, `pg_database_size` / `pg_total_relation_size`, per-business row counts from the metrics job, `X-App-Version` counts | No (row counts per business id) |
| Users & abuse | `AspNetUsers`, `UserSession`, `BusinessMember`, `Business` metadata (name, kind, country, created, member count), row counts | Metadata only — never records or amounts |

```mermaid
erDiagram
    PlatformDailyMetric {
        date Day PK
        string Metric PK "signups, dau, mau, retention_d7, businesses, feature_usage, errors, p95_ms, job_failures, cap_hits, db_bytes, rows, app_version ..."
        string Dimension PK "e.g. kind=Personal, country=PK, area=Payments, platform=ios, version=2.1.0, business=123, or empty"
        bigint Value
    }
```

**Switching the mobile console off (`AdminConsole` flag):**

```mermaid
flowchart TD
    A["Admin sets AdminConsole platforms"] --> B{"At least one platform<br/>still enabled after change?"}
    B -- No --> X["Rejected: would lock everyone out"]
    B -- Yes --> C["Save + PlatformAuditEntry"]
    C --> D["/api/Platform/* rejects requests whose<br/>X-App-Platform is switched off"]
    D --> E["Mobile apps hide the console on next<br/>GET /api/Me/context"]
    F["Emergency: owner DB role resets<br/>AdminConsole directly"] -.-> C
```

- Platform admin endpoints require `srole = PlatformAdmin`, the short-lived `adm` claim, and the `AdminConsole` flag on for the calling platform.
- The console screens are compiled into every copy of the app, but there is no entry point without the role, and every protection is server-side — a modified app gains nothing.

---

## 6. Data model (ERDs)

Conventions (PostgreSQL): tables and columns snake_case (`EFCore.NamingConventions`); every table has `Id` (`integer generated always as identity`, `bigint` for high-volume tables) unless noted. `BID` = `BusinessId` FK to `Business`. Money = `numeric(18,4)`; qty = `numeric(14,2)`; business dates = `date` ↔ `DateOnly` natively (the v1 global DateOnly↔DateTime converter is deleted); security timestamps = `timestamptz` (UTC); ids for sessions/links = `uuid`; JSON = `jsonb`; emails = `citext`.

### 6.1 Identity, tenancy & security

```mermaid
erDiagram
    ApplicationUser ||--o{ BusinessMember : "belongs to"
    Business ||--o{ BusinessMember : "has"
    Business ||--o{ Invite : "sends"
    ApplicationUser ||--o{ UserSession : "signs in on"
    UserSession ||--o{ RefreshToken : "rotates"
    UserSession ||--o| DeviceToken : "push target"
    ApplicationUser ||--o{ AspNetUserLogins : "Google / Apple"
    Business ||--o{ ShareLink : "issues"
    Business ||--o{ AuditEntry : "records"
    Business ||--o{ IdempotencyRecord : "dedupes"
    Business ||--o{ DocumentSequence : "numbers"
    Business ||--o{ ImportBatch : "imports"
    Business ||--o{ AlertPreference : "configures"
    ApplicationUser ||--o{ AlertPreference : "sets"

    ApplicationUser {
        int Id PK
        citext Email UK
        string Name
        int PlatformRoleId "1 PlatformAdmin, 2 User"
        int AuthVersion "ver claim"
        int LastBusinessId FK "nullable"
        bool IsActive
        string TermsVersion
        datetime TermsAcceptedAt
        datetime DeletedAt "nullable"
    }
    Business {
        int Id PK
        string Name
        int Kind "1 Personal, 2 Business"
        string TemplateKey
        string CountryCode "ISO 3166"
        string CurrencyCode "ISO 4217"
        string TimeZoneId "IANA"
        int FyStartMonth
        int Calendar "1 Gregorian, 2 Hijri"
        int HijriOffsetDays
        int EnabledModules "bit flags"
        bool PricesIncludeTax
        string TaxRegistrationNo
        string PaymentDetails "for QR"
        date LockedUntil "nullable"
        date BooksStartDate
        datetime DeletedAt "nullable"
        datetime PurgeAfter "nullable"
    }
    BusinessMember {
        int Id PK
        int BusinessId FK
        int UserId FK
        int RoleId "10..14"
        int Status "1 Active, 2 Removed"
        datetime ExpiresAt "Support only"
        int InvitedByUserId FK
        date JoinedAt
    }
    Invite {
        int Id PK
        int BusinessId FK
        string Email
        int RoleId
        string TokenHash UK
        datetime ExpiresAt
        datetime AcceptedAt
        datetime RevokedAt
        int InvitedByUserId FK
    }
    UserSession {
        uuid Id PK
        int UserId FK
        string DeviceName
        string Platform "ios android web"
        string LastIp
        datetime CreatedAt
        datetime LastUsedAt
        datetime RevokedAt
        bool BiometricEnabled
    }
    RefreshToken {
        int Id PK
        uuid SessionId FK
        string TokenHash UK
        bool IsBiometric
        datetime CreatedAt
        datetime ExpiresAt
        datetime UsedAt "set on rotation"
        datetime RevokedAt
        int ReplacedById FK
    }
    DeviceToken {
        int Id PK
        int UserId FK
        uuid SessionId FK
        string PushToken
        string Platform
    }
    ShareLink {
        int Id PK
        int BusinessId FK
        int ClientId FK
        string TokenHash UK
        datetime ExpiresAt
        datetime RevokedAt
        int CreatedByUserId FK
        int ViewCount
        datetime LastViewedAt
    }
    AuditEntry {
        long Id PK
        int BusinessId FK
        int UserId FK "nullable for jobs/share links"
        string Source "app web job import sharelink support"
        string Action "Create Update Delete View Lock"
        string EntityType
        string EntityId
        jsonb Changes "before/after"
        datetime At
    }
    IdempotencyRecord {
        long Id PK
        int BusinessId FK
        int UserId FK
        string Key
        string RequestHash
        int StatusCode
        jsonb ResponseBody
        datetime CreatedAt
    }
    DocumentSequence {
        int BusinessId PK
        int DocType PK "Order Purchase Invoice Return"
        string Prefix
        int NextNumber
    }
    ImportBatch {
        int Id PK
        int BusinessId FK
        int Kind "Clients Items Opening Entries"
        string FileName
        int RowCount
        int Status "Validated Applied Failed RolledBack"
        jsonb Errors
        int CreatedByUserId FK
        datetime AppliedAt
        datetime RolledBackAt
    }
    AlertPreference {
        int UserId PK
        int BusinessId PK
        int AlertType PK
        bool Enabled
    }
    AspNetUserLogins {
        string LoginProvider PK
        string ProviderKey PK
        int UserId FK
    }
```

### 6.2 Ledger core

```mermaid
erDiagram
    Business ||--o{ MoneyAccount : "owns"
    Business ||--o{ Category : "defines (null = system)"
    Business ||--o{ TaxRate : "defines"
    Business ||--o{ Transaction : "ledger"
    MoneyAccount ||--o{ Transaction : "money entries"
    Category ||--o{ Transaction : "classifies"
    Client ||--o{ Transaction : "party"
    Client ||--o{ Payment : "pays / is paid"
    MoneyAccount ||--o{ Payment : "into / out of"
    Payment ||--o{ PaymentAllocation : "allocated to"
    Payment ||--|| Transaction : "posts"
    Category ||--o{ Budget : "limited by"
    Business ||--o{ EntryTemplate : "favourites & recurring"
    MoneyAccount ||--o{ DailyClosing : "closed per day"
    DailyClosing ||--o| Transaction : "over/short"

    MoneyAccount {
        int Id PK
        int BusinessId FK
        string Name
        int Kind "Cash Bank MobileWallet Card Other"
        decimal OpeningBalance
        date OpeningDate
        bool IsArchived
    }
    Category {
        int Id PK
        int BusinessId FK "null for system rows"
        string Name
        int Type "1 Income, 2 Expense, 3 Neutral"
        string SystemKey "Sales, Purchases, TransferIn, ... null if user"
        bool IsArchived
    }
    TaxRate {
        int Id PK
        int BusinessId FK
        string Name
        decimal Percent
        bool IsActive
    }
    Transaction {
        long Id PK
        int BusinessId FK
        date TransDate
        string TransDateHijri
        int Direction "1 Debit (out), 2 Credit (in)"
        decimal Amount "see invariants"
        int CategoryId FK
        int AccountId FK "money entries only"
        int ClientId FK
        int ItemId FK
        int OrderId FK
        int PurchaseId FK
        int InvoiceId FK
        int ReturnId FK
        int PaymentId FK
        uuid LinkId "pairs: transfer, drawing, tax"
        int TemplateId FK
        int ImportBatchId FK
        int CreatedByUserId FK
        string Notes
        int Version "concurrency"
        date CreatedAt
    }
    Payment {
        int Id PK
        int BusinessId FK
        int PartyClientId FK
        int DirectionId "1 Received, 2 Paid, 3 Adjustment"
        int AccountId FK
        decimal Amount
        date PaymentDate
        bool IsReversed
        int OriginalPaymentId FK
        int ReversedByPaymentId FK
        int CreatedByUserId FK
        int Version
    }
    PaymentAllocation {
        int Id PK
        int PaymentId FK
        int OrderId FK
        int PurchaseId FK
        int InvoiceId FK
        decimal AllocatedAmount
    }
    Budget {
        int Id PK
        int BusinessId FK
        int CategoryId FK
        decimal MonthlyLimit
    }
    EntryTemplate {
        int Id PK
        int BusinessId FK
        string Name
        int Kind "Income Expense Transfer Payment"
        decimal Amount "nullable = ask each time"
        int CategoryId FK
        int AccountId FK
        int ToAccountId FK
        int ClientId FK
        string Notes
        bool IsFavourite
        int Frequency "null = not recurring"
        int Interval
        date NextRunDate
        date EndDate
    }
    DailyClosing {
        int Id PK
        int BusinessId FK
        int AccountId FK
        date Date
        decimal Expected
        decimal Counted
        decimal Difference
        jsonb Denominations
        long TransactionId FK
        int ClosedByUserId FK
        datetime ReopenedAt
    }
```

**Removed in v2:** `Expense` (expense rows become `Transaction` rows with an Expense category — the `Entries` API handles income and expense), `ExpenseType` + user part of `TransCategory` (→ `Category`), `TransMode` (→ `MoneyAccount`), `ProductUser`, `UserRole` table (roles live in code), `SystemSetting` (→ `Business`), all SQL views.

### 6.3 Parties, items, documents & stock

```mermaid
erDiagram
    Business ||--o{ Client : "has"
    Business ||--o{ Item : "sells / buys"
    Unit ||--o{ Item : "measures"
    TaxRate ||--o{ Item : "default tax"
    Client ||--o{ Order : "customer"
    Client ||--o{ Purchase : "supplier"
    Client ||--o{ Invoice : "billed"
    Order ||--|{ OrderLine : "contains"
    Purchase ||--|{ PurchaseLine : "contains"
    Invoice ||--|{ InvoiceLine : "contains"
    Order ||--o{ Invoice : "invoiced by"
    Purchase ||--o{ Invoice : "billed by"
    Order ||--o{ Return : "sales return"
    Purchase ||--o{ Return : "purchase return"
    Return ||--|{ ReturnLine : "contains"
    Item ||--o{ OrderLine : ""
    Item ||--o{ PurchaseLine : ""
    Item ||--o{ ReturnLine : ""
    Item ||--o{ StockMovement : "history"
    TaxRate ||--o{ OrderLine : ""
    TaxRate ||--o{ PurchaseLine : ""

    Client {
        int Id PK
        int BusinessId FK
        string Name
        int ClientTypeId "1 Customer, 2 Supplier, 3 Person"
        string Phone
        string Address
        decimal CreditLimit
        int PaymentTermsDays
        bool IsActive
    }
    Item {
        int Id PK
        int BusinessId FK
        string Name
        string Sku "UK with BusinessId"
        int UnitId FK
        bool TrackInventory
        int DefaultTaxRateId FK
        decimal DefaultCost
        decimal DefaultPrice
        decimal Quantity
        decimal AverageCost
        decimal AveragePrice
        decimal TotalQuantityPurchased
        decimal TotalQuantitySold
        int ReorderLevel
        bool IsActive
        int Version
    }
    Unit {
        int Id PK
        int BusinessId FK
        string Name
    }
    Order {
        int Id PK
        int BusinessId FK
        string Number "UK with BusinessId"
        int ClientId FK
        int StatusId
        int PaymentTypeId "1 Cash, 2 Credit"
        int CashAccountId FK "cash sales"
        date OrderDate
        date DueDate
        decimal Subtotal
        decimal TaxTotal
        decimal Total
        int CreatedByUserId FK
        int Version
    }
    OrderLine {
        int Id PK
        int OrderId FK
        int ItemId FK
        decimal Qty
        decimal UnitPrice
        int TaxRateId FK
        decimal TaxPercent "snapshot"
        decimal NetAmount
        decimal TaxAmount
        decimal LineTotal
        decimal UnitCostAtSale "margin snapshot"
    }
    Purchase {
        int Id PK
        int BusinessId FK
        string Number
        int SupplierId FK
        int StatusId
        int PaymentTypeId
        int CashAccountId FK
        date PurchaseDate
        date DueDate
        decimal Subtotal
        decimal TaxTotal
        decimal Total
        int Version
    }
    PurchaseLine {
        int Id PK
        int PurchaseId FK
        int ItemId FK
        decimal Qty
        decimal UnitCost
        int TaxRateId FK
        decimal TaxPercent
        decimal NetAmount
        decimal TaxAmount
        decimal LineTotal
    }
    Invoice {
        int Id PK
        int BusinessId FK
        string Number
        int ClientId FK
        int OrderId FK
        int PurchaseId FK
        int StatusId
        date IssueDate
        date DueDate
        decimal Subtotal
        decimal TaxTotal
        decimal TotalAmount
    }
    InvoiceLine {
        int Id PK
        int InvoiceId FK
        string Description
        decimal Qty
        decimal UnitPrice
        decimal TaxPercent
        decimal TaxAmount
        decimal LineTotal
    }
    Return {
        int Id PK
        int BusinessId FK
        string Number
        int Kind "1 Sales, 2 Purchase"
        int OrderId FK
        int PurchaseId FK
        date ReturnDate
        decimal Subtotal
        decimal TaxTotal
        decimal Total
    }
    ReturnLine {
        int Id PK
        int ReturnId FK
        int OrderLineId FK
        int PurchaseLineId FK
        int ItemId FK
        decimal Qty
        decimal UnitPrice
        decimal TaxAmount
    }
    StockMovement {
        long Id PK
        int BusinessId FK
        int ItemId FK
        int MovementTypeId
        int MovementSourceId
        decimal Qty
        decimal UnitCost
        decimal UnitPrice
        decimal AverageCostAtMovement
        decimal AveragePriceAtMovement
        int AverageDimensionOverride
        date MovementDate
        int OrderId FK
        int PurchaseId FK
        int ReturnId FK
    }
```

### 6.4 Global system lookups (no `BusinessId`, seeded)

```mermaid
erDiagram
    OrderStatus { int Id PK "1 Pending 2 InProgress 3 Delivered 4 Cancelled" }
    PurchaseStatus { int Id PK "1 Pending 2 InProgress 3 Received 4 Cancelled" }
    InvoiceStatus { int Id PK "1 Draft 2 Issued 3 Paid 4 Cancelled" }
    PaymentDirection { int Id PK "1 Received 2 Paid 3 Adjustment" }
    TransType { int Id PK "1 Debit 2 Credit" }
    MovementType { int Id PK "1 In 2 Out 3 Adjustment" }
    MovementSource { int Id PK "1 Purchase 2 Sale 3 Manual 4 Return" }
    ClientType { int Id PK "1 Customer 2 Supplier 3 Person" }
    PaymentType { int Id PK "1 Cash 2 Credit" }
```

Currencies (ISO 4217 code → minor units) and countries (code → default currency, timezone, calendar) are static dictionaries in code, not tables.

### 6.4a Constraints PostgreSQL enforces for us

| Constraint | SQL |
|---|---|
| One Owner per business | partial unique index on `business_members (business_id) WHERE role_id = 10 AND status = 1` |
| One active statement link per client | partial unique index on `share_links (client_id) WHERE revoked_at IS NULL` |
| One daily closing per account per day | unique `(account_id, date) WHERE reopened_at IS NULL` |
| Money entries are positive and have an account | `CHECK (account_id IS NULL OR amount > 0)` on `transactions` |
| Unique SKU / document number per business | unique `(business_id, sku)`, `(business_id, number)` |

### 6.5 Module flags

`Business.EnabledModules` is a bit set: `Accounts=1, Entries=2, Budgets=4, Recurring=8, Clients=16, Invoices=32, Payments=64, Items=128, Inventory=256, Orders=512, Purchases=1024, Taxes=2048, Returns=4096, DailyClosing=8192`. Templates (PRD §6) are just default values of this field plus seeded categories.

---

## 7. Ledger & posting rules

### 7.1 Two kinds of entries

```mermaid
flowchart LR
    subgraph Earned["Earned entries (accrual)"]
        E1["Sale delivered"]
        E2["Purchase received"]
        E3["Return"]
        E4["Tax collected / paid"]
        E5["Client opening balance"]
    end
    subgraph Money["Money entries (always one MoneyAccount)"]
        M1["Payment received / paid"]
        M2["Income / expense entry"]
        M3["Transfer between accounts"]
        M4["Owner drawing / capital"]
        M5["Cash over / short"]
        M6["Account opening balance"]
    end
    Earned -->|"no AccountId"| L[("transactions")]
    Money -->|"AccountId required"| L
```

### 7.2 Invariants (enforced in `LedgerService`, tested)

1. **Only `LedgerService` creates, edits or deletes `Transaction` rows.** Domain services call it with an intent (`PostSale`, `ReverseSale`, `PostPayment`, `PostTransfer`, ...).
2. **Money entries:** `AccountId` set, `Amount > 0`, `Direction` gives the sign for account balances.
3. **Earned entries:** `AccountId` null; `Amount` is signed (reversals negative), `Direction` is informational — same as v1.
4. Every amount is rounded to the business currency's minor units before saving.
5. Paired entries (transfer, owner drawing/capital, sale + its tax) share a `LinkId`; editing or deleting one side does both.
6. All postings of one business action happen in **one DB transaction** with the document and stock changes.

### 7.3 Posting rules

| Action | Category (SystemKey) | Type | Direction | Amount | Account | Links |
|---|---|---|---|---|---|---|
| Sale delivered | Sales | Income | Credit | + net | — | ClientId, OrderId |
| ↳ tax on sale | TaxCollected | Neutral | Credit | + tax | — | same LinkId |
| Cash sale | Sales + TaxCollected as above **and** PaymentReceived | Neutral | Credit | + total | CashAccountId | auto-allocated |
| Sale cancelled | Sales / TaxCollected | — | Debit | − net / − tax | — | OrderId |
| Sales return | Sales / TaxCollected | — | Debit | − net / − tax | — | ReturnId |
| Purchase received | Purchases | Expense | Debit | + net | — | ClientId, PurchaseId |
| ↳ tax on purchase | TaxPaid | Neutral | Debit | + tax | — | same LinkId |
| Purchase cancelled / returned | Purchases / TaxPaid | — | Credit | − net / − tax | — | PurchaseId / ReturnId |
| Payment received | PaymentReceived | Neutral | Credit | + amount | AccountId | ClientId, PaymentId |
| Payment paid | PaymentPaid | Neutral | Debit | + amount | AccountId | ClientId, PaymentId |
| Payment reversed | same category | — | opposite | + amount | same account | OriginalPaymentId |
| Income entry | user Income category | Income | Credit | + amount | AccountId | — |
| Expense entry | user Expense category | Expense | Debit | + amount | AccountId | — |
| Transfer A → B | TransferOut / TransferIn | Neutral | Debit / Credit | + amount ×2 | A / B | LinkId |
| Owner drawing | OwnerDrawing (business) + IncomeFromBusiness (personal) | Neutral / Income | Debit / Credit | + amount ×2 | business acct / personal acct | LinkId (cross-business) |
| Owner capital | OwnerCapital (business) + TransferToBusiness (personal) | Neutral / Expense⁽¹⁾ | Credit / Debit | + amount ×2 | | LinkId |
| Account opening | OpeningBalance | Neutral | Credit | + amount | AccountId | — |
| Client opening | OpeningBalance | Neutral | Credit/Debit | ± amount | — | ClientId |
| Cash over / short | CashOver / CashShort | Income / Expense | Credit / Debit | + diff | AccountId | DailyClosingId |

⁽¹⁾ Moving personal money into your own business is shown as a personal "transfer to business" outflow; it reduces personal net worth's cash and the business shows it as capital (Neutral).

**v1 compatibility:** system category ids `1 Sales`, `2 Purchases`, `5 PaymentReceived (Cash In)`, `6 PaymentPaid (Cash Out)`, `9 OpeningBalance` keep their v1 ids so migrated rows don't change meaning.

### 7.4 "What does this action post?" decision tree

```mermaid
flowchart TD
    A["Business action"] --> B{"Does money move<br/>in or out of an account?"}
    B -- No --> C{"Goods/services delivered<br/>or returned?"}
    C -- Delivered sale --> S["Sales + TaxCollected (Credit)"]
    C -- Received purchase --> P["Purchases + TaxPaid (Debit)"]
    C -- Cancel/return --> R["Same categories, negative amounts"]
    C -- Opening balance of a client --> O["OpeningBalance with ClientId"]
    B -- Yes --> D{"Between two of my accounts?"}
    D -- "Same business" --> T["TransferOut + TransferIn (LinkId)"]
    D -- "Business ↔ my personal" --> W["OwnerDrawing/Capital + personal pair<br/>(cross-business, Owner of both)"]
    D -- No --> E{"With a client/supplier/person?"}
    E -- Yes --> PY["Payment → PaymentReceived / PaymentPaid<br/>+ FIFO allocation"]
    E -- No --> F{"Counting cash at day end?"}
    F -- Yes --> CO["CashOver / CashShort"]
    F -- No --> G["Income or Expense entry<br/>with user category"]
```

### 7.5 Delivering a credit sale (end-to-end)

```mermaid
sequenceDiagram
    autonumber
    actor S as Staff
    participant OC as OrderController
    participant OS as OrderService
    participant SM as StockMovementsService
    participant LS as LedgerService
    participant PS as PaymentService
    participant DB as PostgreSQL
    S->>OC: PUT /api/Orders/{id}/status {Delivered} + Idempotency-Key
    OC->>OS: Deliver(orderId)
    OS->>DB: BEGIN
    loop each line with TrackInventory
        OS->>SM: CreateAsync(Sale, qty, unitPrice)
        SM->>DB: load item (tracked, filtered, RLS applies)
        SM->>SM: qty check → "Insufficient stock" aborts
        SM->>DB: update qty + AveragePrice (xmin concurrency token), insert movement
        Note over SM,DB: conflict → reload + retry (max 3), then 409 CONCURRENT_UPDATE
        OS->>OS: snapshot UnitCostAtSale for margin
    end
    OS->>DB: DocumentSequence ExecuteUpdateAsync(Next + 1) → row locked to commit → assign Number
    OS->>LS: PostSale(order) → Sales + TaxCollected rows (LinkId)
    OS->>PS: ApplyUnallocatedCreditAsync(client)
    PS->>DB: allocate oldest advance payments to this order
    OS->>DB: COMMIT (interceptor: stamp BID, check lock, bump Version, audit)
    OC-->>S: 200 order + new balance
```

---

## 8. Documents, stock & lifecycles

### 8.1 Order / purchase lifecycle

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> InProgress
    Pending --> Cancelled
    InProgress --> Delivered: stock out + ledger post + apply credit
    InProgress --> Cancelled
    Delivered --> Cancelled: full reversal (stock back with dimension override, ledger reversed)
    Delivered --> Delivered: partial return (Return document)
    Cancelled --> [*]
```

Purchases use the same machine with `Received` instead of `Delivered`. Returns never change the original document's status; they are separate `Return` documents linked to it.

### 8.2 Invoice lifecycle

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> Issued: number assigned
    Draft --> Cancelled
    Issued --> Paid: allocations cover total
    Paid --> Issued: payment reversed
    Issued --> Cancelled
```

### 8.3 Payment lifecycle

```mermaid
stateDiagram-v2
    [*] --> Unallocated: advance / overpayment
    [*] --> Allocated: FIFO or explicit allocations
    Unallocated --> Allocated: document delivered (ApplyUnallocatedCredit)
    Allocated --> Reversed: reversal payment posted
    Unallocated --> Reversed
    Reversed --> [*]
```

### 8.4 Return processing

```mermaid
flowchart TD
    A["POST /api/Returns {orderId, lines[qty]}"] --> B{"Original delivered/received?"}
    B -- No --> X["409 not returnable"]
    B -- Yes --> C{"Each qty ≤ delivered − already returned?"}
    C -- No --> X2["400 qty too high"]
    C -- Yes --> D["Stock movement per tracked line<br/>(Manual source, override dimension<br/>Price for sales / Cost for purchases)"]
    D --> E["LedgerService.PostReturn → negative Sales/Purchases + tax"]
    E --> F{"Refund now?"}
    F -- Yes --> G["Payment in opposite direction<br/>from chosen account"]
    F -- No --> H["Client balance reduced<br/>(credit available)"]
```

### 8.5 Document numbering

`DocumentSequence(BusinessId, DocType)` is advanced with EF Core `ExecuteUpdateAsync(s => s.SetProperty(x => x.Next, x => x.Next + 1))` inside the same transaction as the document insert, then read back; the update holds the row lock until commit. A rolled-back save rolls the counter back too, so numbers are gapless (PRD FR-DOC-5). Format: `{Prefix}{NextNumber:0000}`.

### 8.6 Stock rules kept from v1

All v1 weighted-average rules stay unchanged (`StockMovementsService.CreateAsync` is the single implementation). The v1 `SELECT ... FOR UPDATE` is replaced by EF Core optimistic concurrency: `Item` maps PostgreSQL `xmin` as its concurrency token; a concurrent change raises `DbUpdateConcurrencyException`, the service reloads and retries up to 3 times, then returns 409 `CONCURRENT_UPDATE`. Lines are processed in `ItemId` order as before. New: items with `TrackInventory = false` skip stock movements entirely; returns use `MovementSource = 4 (Return)` with `AverageDimensionOverride`.

---

## 9. Reports

All report queries are LINQ over `Transaction`, `Payment`, `Item` with the global business filter (P4). Indexes: `(BusinessId, TransDate)`, `(BusinessId, CategoryId, TransDate)`, `(BusinessId, AccountId, TransDate)`, `(BusinessId, ClientId, TransDate)`.

| Report | Formula |
|---|---|
| P&L (period) | Σ Amount of Income-type categories − Σ Amount of Expense-type categories (Neutral excluded; tax excluded by construction) |
| Gross margin (S5) | Σ (OrderLine.NetAmount − Qty × UnitCostAtSale) for delivered orders − returns |
| Account balance | OpeningBalance + Σ Credit − Σ Debit of money entries for the account |
| Client balance | Σ earned entries for client (sales/purchases gross incl. tax, returns, opening) ∓ Σ non-reversed payments; customers: receivable, suppliers: payable, persons: lent − borrowed |
| Ageing (S10) | Open document amount (Total − allocations − returns) bucketed by today − DueDate |
| Balance sheet / Net worth | Σ account balances + receivables + stock value (Σ Qty × AverageCost) − payables |
| Cash flow by account | money entries grouped by account and category |
| Tax report | Σ TaxCollected − Σ TaxPaid for period |
| Budget vs actual | Expense category Σ for month vs `Budget.MonthlyLimit` |
| Credit/debit (v1) | money entries grouped by month and Direction |

Financial year and Hijri months: the period helper converts "FY 2026" or a Hijri month into a `[from, to]` date range using `Business.FyStartMonth` / `Calendar` / `HijriOffsetDays`, then the same queries run. The v1 Hijri views are replaced by this helper.

`ponytail:` reports compute live. If a large business makes a report slow (> 1 s P95), add a per-business monthly summary table refreshed by the daily job — not before.

---

## 10. Signature feature designs

### 10.1 Business ↔ personal money link (S1)

```mermaid
sequenceDiagram
    autonumber
    actor O as Owner
    participant API
    participant OTS as OwnerTransferService
    participant LS as LedgerService
    participant DB
    O->>API: POST /api/OwnerTransfers {fromBusinessAccountId, toPersonalAccountId, amount, date}
    API->>OTS: Execute
    OTS->>DB: Caller is Owner of business AND of personal business?
    OTS->>DB: Both accounts exist in their businesses? Period locks open on date?
    OTS->>DB: BEGIN
    OTS->>LS: Scope(business) → OwnerDrawing Debit (LinkId = g)
    OTS->>LS: Scope(personal) → IncomeFromBusiness Credit (LinkId = g)
    OTS->>DB: COMMIT + audit in both businesses
    API-->>O: 200 both entries
```

### 10.2 Client statement link & reminders (S2, S3)

```mermaid
flowchart LR
    A["Remind button on overdue client"] --> B{"Active ShareLink for client?"}
    B -- No --> C["POST /api/Clients/{id}/share-link<br/>→ new token (30 days)"]
    B -- Yes --> D["Reuse existing link"]
    C --> E["Build message:<br/>balance, due date, link"]
    D --> E
    E --> F{"WhatsApp installed?"}
    F -- Yes --> G["Open wa.me/{phone}?text=..."]
    F -- No --> H["OS share sheet"]
```

The plain token is returned once at creation and kept by the app in its local cache for re-sharing; the server stores only the hash. Re-sharing after the app lost the token creates a new link and revokes the old one.

### 10.3 Payment QR (S4)

`Business.PaymentDetails` (free text or a payment URL). `QRCoder` (MIT) turns it into a PNG for QuestPDF invoices/statements and an SVG for the server-rendered statement page (§5.10).

### 10.4 Daily cash closing (S6)

```mermaid
flowchart TD
    A["Open closing for cash account + date"] --> B{"Already closed for that day?"}
    B -- Yes --> C{"Owner/Admin reopening?"}
    C -- No --> X["409 already closed"]
    C -- Yes --> D["Delete over/short entry, mark reopened"]
    B -- No --> E["Expected = account balance at end of day"]
    D --> E
    E --> F["User enters counted (optional denominations)"]
    F --> G{"Difference = counted − expected"}
    G -- "0" --> H["Save closing, no entry"]
    G -- "> 0" --> I["Post CashOver (Credit)"]
    G -- "< 0" --> J["Post CashShort (Debit)"]
```

### 10.5 Favourites & recurring (S7) — one `EntryTemplate`

```mermaid
flowchart LR
    T["EntryTemplate"] --> F{"Frequency set?"}
    F -- No --> FAV["Favourite: shown in quick bar,<br/>tap → prefilled entry form → save"]
    F -- Yes --> REC["Recurring: daily job creates entry<br/>on NextRunDate, advances NextRunDate,<br/>stops after EndDate"]
```

### 10.6 Import pipeline (S12)

```mermaid
flowchart TD
    A["Download template (CSV/XLSX)"] --> B["Upload file ≤ 5 MB / 10k rows"]
    B --> C["Parse server-side (MiniExcel / CSV),<br/>values only — no formulas/macros"]
    C --> D["Validate every row with the same<br/>FluentValidation rules as manual entry"]
    D --> E{"Any errors?"}
    E -- Yes --> F["ImportBatch = Validated with errors<br/>→ preview shows row + message"]
    F --> B
    E -- No --> G["Preview totals → user confirms"]
    G --> H["BEGIN: create rows via normal services<br/>(LedgerService, StockMovementsService),<br/>tag ImportBatchId"]
    H --> I{"All succeeded?"}
    I -- No --> J["ROLLBACK, batch = Failed"]
    I -- Yes --> K["COMMIT, batch = Applied"]
    K --> L{"Rollback requested later?"}
    L -- Yes --> M{"Any later entry depends on batch rows?<br/>(payments allocated, stock moved after)"}
    M -- Yes --> N["409 cannot roll back"]
    M -- No --> O["Delete batch rows via services,<br/>batch = RolledBack"]
```

### 10.7 Privacy mode & app lock (S11)

Client-only (mobile): a Zustand flag `amountsHidden` read by the shared `<Money>` component; app lock uses `expo-local-authentication` + a PIN stored in SecureStore, triggered on cold start and after N minutes in background. No API changes.

---

## 11. Background jobs & notifications

### 11.1 Daily jobs runner

One `DailyJobsHostedService` (same pattern as v1 `HijriOffsetReminderJob`) wakes every 15 minutes:

```mermaid
flowchart TD
    A["Tick (every 15 min)"] --> B["For each active business"]
    B --> C{"Local time in business TZ<br/>≥ 06:00 today?"}
    C -- No --> B
    C -- Yes --> D["For each job"]
    D --> E{"JobRun (job, business, date) exists?"}
    E -- Yes --> D
    E -- No --> F["JobScope.Begin(businessId)"]
    F --> G["Run job"]
    G --> H["Insert JobRun (unique key → idempotent)"]
    H --> D
```

| Job | Does |
|---|---|
| RecurringEntries | creates due `EntryTemplate` entries, advances `NextRunDate` |
| Alerts | low stock, over credit limit, overdue documents, budget 80/100% (respects `AlertPreference`) |
| MonthlySummary | on the 1st: push + email to Owners/Admins |
| SupportAccessExpiry | ends expired Support memberships, bumps `ver` |
| PlatformMetrics (global, once a day) | per-business loop → anonymous counts into `PlatformDailyMetric` |
| Cleanup (global, once a day) | idempotency records > 24 h, expired invites/share links/refresh tokens > 30 days |
| BusinessPurge (global) | hard-deletes businesses past `PurgeAfter` |

Job state per business is the `JobRun` table (`JobName`, `BusinessId`, `RunDate`, unique) — a restart mid-day simply resumes.

### 11.2 Notification fan-out

```mermaid
flowchart LR
    EV["Event (invite, alert, summary,<br/>suspicious sign-in, recurring created)"] --> NS["NotificationService"]
    NS --> IA["In-app: Notification row<br/>(UserId, BusinessId)"]
    NS --> PU["Push: FCM via FirebaseAdmin<br/>to user's DeviceTokens"]
    NS --> EM["Email: MailKit SMTP<br/>(invites, summary, security only)"]
```

---

## 12. Cross-cutting: idempotency, concurrency, audit, period lock

### 12.1 The save interceptor (one choke point — P1)

```mermaid
flowchart TD
    A["SaveChanges"] --> B["For each changed entry"]
    B --> C{"IBusinessScoped?"}
    C -- No --> Z["skip"]
    C -- Yes --> D{"Added?"}
    D -- Yes --> E["Stamp BusinessId = current scope"]
    D -- No --> F{"Row BusinessId == current scope?"}
    F -- No --> X1["throw CrossBusinessWriteException"]
    F -- Yes --> G["ok"]
    E --> H{"Has a business date and<br/>date ≤ Business.LockedUntil?<br/>(old AND new date for updates)"}
    G --> H
    H -- Yes --> X2["throw PeriodLockedException → 409"]
    H -- No --> I["Bump Version (concurrency token)"]
    I --> J["Add AuditEntry (before/after)"]
```

### 12.2 Idempotency

```mermaid
sequenceDiagram
    autonumber
    participant App
    participant F as Idempotent filter
    participant DB
    App->>F: POST /api/Payments + Idempotency-Key: k
    F->>DB: find (BusinessId, UserId, k)
    alt found, same request hash
        F-->>App: replay stored status + body
    else found, different hash
        F-->>App: 422 key reused with different body
    else not found
        F->>F: run action
        F->>DB: store (k, hash, status, body) in same transaction
        F-->>App: response
    end
```

Applies to: orders, purchases, payments, entries, transfers, returns, owner transfers, daily closing, imports. Records kept 24 h.

### 12.3 Optimistic concurrency

`Version` int on editable documents (`Order`, `Purchase`, `Invoice`, `Payment`, `Transaction`, `Item`, `Client`). DTOs carry `version`; EF `IsConcurrencyToken()`; stale → `DbUpdateConcurrencyException` → 409 `CONCURRENT_EDIT`.

### 12.4 Business clock

`IBusinessClock.Today` = today in `Business.TimeZoneId`. Replaces every `DateOnly.FromDateTime(DateTime.UtcNow)` used for business dates (PRD 4D). Security timestamps stay UTC.

---

## 13. API conventions

| Topic | Rule |
|---|---|
| Envelope | Keep `Response<T>` / `Response`; add `errorCode` (stable, e.g. `PERIOD_LOCKED`, `MODULE_DISABLED`, `CONCURRENT_EDIT`, `CAP_REACHED`) |
| Dates | ISO `yyyy-MM-dd` in and out (breaking change from v1 `dd MMM, yyyy`; ship with Phase 5) |
| Money | JSON numbers, already rounded to currency minor units |
| Pagination | `PagedList<T>` everywhere |
| Business context | from token only; never in route or body |
| Platform | header `X-App-Platform` (`ios`, `android`, `web`) — used by feature flags and the `AdminConsole` switch |
| App version | header `X-App-Version`; below `MinAppVersion` config → 426 `UPGRADE_REQUIRED` |
| Idempotency | header `Idempotency-Key` on money POSTs |
| PDF | every list/report has `GET .../pdf` |
| Rate limits | `auth-anon` 10/min/IP · `otp` 3/10 min/email · `share-public` 30/min/IP · `import` 5/h/business · `export` 5/h/business · default 300/min/user |
| Docs | Swagger + `/api/App/spec` for Orval (both frontends) |

### 13.1 New / changed endpoint groups

| Group | Endpoints (summary) |
|---|---|
| Auth | `login`, `external`, `refresh`, `logout`, `logout-all`, `switch-business`, sessions list/revoke |
| Me | `GET /api/Me/context` |
| Businesses | create (wizard), get/update settings, modules, period lock, delete (grace), transfer ownership, support access grant/revoke |
| Members | list, invite, revoke invite, accept, change role, remove, leave |
| Accounts | CRUD money accounts, statement |
| Entries | income/expense CRUD (replaces `Expense` endpoints), transfers |
| OwnerTransfers | business ↔ personal |
| Categories, TaxRates, Units | per-business CRUD |
| Returns | create, list, get, pdf |
| DailyClosings | open, close, reopen, list |
| EntryTemplates | favourites + recurring CRUD, `run` |
| Budgets | CRUD, progress |
| ShareLinks / Public | create/revoke link; `GET /api/Public/statement` |
| Import / Export | template download, upload+validate, apply, rollback; export zip |
| Reports | existing + balance sheet, ageing, margin, tax, budget, cash flow |
| AuditLog | list with filters |
| Platform (PlatformAdmin) | users list/deactivate, business metadata, caps overview — no financial data |

---

## 14. Frontends (mobile first, web after launch)

```mermaid
flowchart TB
    SPEC["OpenAPI spec<br/>/api/App/spec"] -->|"Orval (run by you)"| GM["Generated client<br/>frontend/src/api"]
    SPEC -. "after launch" .-> GW["Generated client<br/>web/src/api"]

    subgraph Mobile["Mobile — Expo: the only client at launch, every role"]
        GM --> RQM["React Query hooks"]
        CTX["GET /api/Me/context<br/>role, permissions, modules, flags"] --> NAV["Role-aware navigation"]
        NAV --> OWN["Owner / Admin / Staff screens"]
        NAV --> RO["Viewer / Support read-only screens<br/>reports, records, audit, exports"]
        NAV --> PER["Personal-mode screens"]
        CTX --> ROOT{"PlatformAdmin and<br/>AdminConsole on?"}
        ROOT -- yes --> ADM["Super-admin console<br/>(own navigator; email code)"]
        ROOT -- "no / My businesses" --> NAV
        RQM --> OWN
        RQM --> RO
        RQM --> PER
        RQM --> ADM
        ZS["Zustand: auth, active business,<br/>permissions, flags, privacy mode"] --> NAV
        SS["expo-secure-store: tokens, PIN"] --> AX["axios instance<br/>Bearer, X-App-Version, Idempotency-Key,<br/>401 → refresh → retry"]
        AX --> RQM
    end

    subgraph Web["Web dashboard — React + Vite SPA (Phase 5B, after launch)"]
        GW --> RQW["React Query hooks"]
        RQW --> PG["Pages: reports, records, documents,<br/>settings, members, audit, platform admin"]
    end

    AX --> API["LedgerPal API"]
    RQW -.-> API
```

- **Mobile first (D13):** every role signs in on mobile at launch. The same app shows different navigation from `GET /api/Me/context` (permissions + modules + flags); the server enforces everything regardless.
- **Viewer / Support:** read-only stacks; exports (PDF, zip) open the OS share sheet. A banner shows while support access is active.
- **Super-admin console:** a separate root navigator in the same app (§5.13), opened only for `srole = PlatformAdmin`, with a mode switch to "My businesses" for admins who own businesses. All protection is server-side (step-up `adm` claim). When the web admin console is live, the `AdminConsole` flag switches the mobile console off.
- **Statement links** don't need any frontend: the API serves `/s/{token}` itself.
- **Web dashboard (5B, after launch):** React 19 + Vite + React Router + TanStack Query + Zustand + i18next + react-hook-form/yup, hosted as a static build on Railway. When 5B starts, the API client, `can(feature, flag)` helper, formatting and validators move into a shared yarn-workspace package used by both apps — not before.
- Frontend architecture rules in `frontend/CLAUDE.md` apply to both apps.

---

## 15. Testing strategy

There is no test project today. v2 adds `LedgerPal.Api.Tests` (xUnit + Testcontainers PostgreSQL 16, real database with the same two roles as production, no mocks for EF).

```mermaid
flowchart TB
    subgraph T1["Must pass on every PR (CI)"]
        A["Isolation suite<br/>reflects over every controller action;<br/>user of business B calls with A's ids → 403/404,<br/>never 200 with data"]
        B["Role matrix test<br/>RolePermissions.Map == PRD §7.2 table"]
        C["Ledger invariant tests<br/>posting rules table §7.3, row by row"]
        D["Auth tests<br/>refresh rotation, reuse detection, race (parallel refresh),<br/>ver revocation, invite email match"]
        E["Source guard<br/>no IgnoreQueryFilters outside allowed folders;<br/>raw SQL APIs banned at compile time"]
        R["RLS tests<br/>every scoped table has RLS forced;<br/>as ledgerpal_app: no context → 0 rows,<br/>context A + raw SQL → never B rows,<br/>insert with other business_id → rejected"]
    end
    subgraph T2["Before each release"]
        F["Migration reconciliation<br/>anonymised prod copy: v1 reports == v2 reports"]
        G["Smoke via Swagger on staging"]
    end
```

The isolation suite is generated, not hand-written: a fixture seeds two businesses with one of every entity, then iterates all routes. A new endpoint is covered automatically; an endpoint that can't be classified fails the test until someone marks it `[NoBusinessData]`.

---

## 16. v1 → v2 data migration

```mermaid
flowchart TD
    A["Freeze v1 (maintenance mode)"] --> B["Full mysqldump backup of v1 MySQL"]
    B --> C["Snapshot v1 reports from MySQL:<br/>P&L by month, client balances,<br/>credit/debit, stock qty & avg cost"]
    C --> C2["pgloader: copy v1 MySQL tables as-is<br/>into schema v1 of the new PostgreSQL DB"]
    C2 --> D["Apply v2 baseline migration (schema public, RLS on)<br/>then BEGIN one transaction for all data steps"]
    D --> E["Data step 1: Business #1 (Wholesale/Trading,<br/>currency/TZ from owner, Hijri from SystemSetting)"]
    E --> F["Data step 2: members — primary admin → Owner,<br/>other admins → Admin, staff → Staff; PlatformAdmin to owner"]
    F --> G["Data step 3: BusinessId = 1 on all rows"]
    G --> H["Data step 4: Products → Items (TrackInventory = true)"]
    H --> I["Data step 5: ExpenseType + TransCategory → Category<br/>(system ids 1,2,5,6,9 kept)"]
    I --> J["Data step 6: TransMode Cash/Bank → MoneyAccounts;<br/>Payment/Expense/Transaction.AccountId set; Credit → null"]
    J --> K["Data step 7: Expense rows folded into Transactions<br/>(ExpenseId mapping kept in a temp table)"]
    K --> L["Data step 8: DocumentSequence seeded from max BillNo/InvoiceNumber"]
    L --> M["Verify NOT NULL constraints and indexes hold<br/>(v1-only tables stay behind in schema v1)"]
    M --> N["Revoke all refresh tokens"]
    N --> O{"Reconciliation inside the same transaction:<br/>v2 reports == snapshot?"}
    O -- No --> P["ROLLBACK (PostgreSQL DDL + data are transactional),<br/>fix, rehearse again on staging"]
    O -- Yes --> Q["COMMIT, drop schema v1,<br/>point API v2 at PostgreSQL + min app version → users sign in again"]
```

- Data steps are `INSERT INTO public.x SELECT ... FROM v1.y` statements run as `ledgerpal_owner` with `app.business_id = 1`.
- MySQL stays untouched and read-only until v2 is accepted: rollback = point the old API back at MySQL.
- Rehearsed on staging with an anonymised copy until reconciliation passes twice in a row.
- The reconciliation is the migration's acceptance test (PRD NFR-C3).

---

## 17. Operations

| Area | v2 choice |
|---|---|
| Hosting | Railway, one region: `api` (Docker, 1 instance), `web` (static), `postgres` (+ volume), `backup` cron |
| Environments | `staging` and `production`; migrations auto-apply on startup using the `Migrations` connection string (owner role), then the app switches to the `ledgerpal_app` role; rehearsed on staging first |
| Secrets | Railway variables: `ConnectionStrings__Default` (role `ledgerpal_app`), `ConnectionStrings__Migrations` (role `ledgerpal_owner`), `Jwt__Key` (≥ 32 bytes; current + previous for rotation), SMTP, Firebase service account JSON, Google/Apple client ids |
| Backups | nightly `pg_dump -Fc` → off-site S3-compatible bucket, 30-day retention; monthly restore drill. Single-business restore = `pg_restore` to a scratch DB, copy rows `WHERE business_id = X` with a script |
| Database | PostgreSQL 16+; autovacuum on (Railway default); connection pooling via Npgsql; `pg_stat_statements` for slow-query review |
| Logging | built-in `ILogger` JSON console → Railway logs; include `businessId`, `userId`, `sid`, trace id; never log tokens or amounts in auth logs |
| Errors | Sentry free tier for API, mobile and web |
| Uptime | `/health` (DB ping) + free uptime monitor |
| CI | build + all tier-1 tests on every PR (GitHub Actions) |
| Email | SMTP from a transactional provider free tier; SPF/DKIM/DMARC on the sending domain |
| Usage metrics | daily job writes per-business counts (entries, members, storage rows) to a metrics table; platform admin view shows top consumers |
| Caps | `Caps:MaxBusinessesPerUser = 5`, `Caps:MaxMembersPerBusiness = 10` in config → `CAP_REACHED` |

---

## 18. Decision log

| # | Decision | Alternatives rejected | Why |
|---|---|---|---|
| AD-1 | Single API project + one test project | Clean-architecture multi-project split | Small team, existing conventions work; splitting adds ceremony, not safety |
| AD-2 | Shared DB, `BusinessId` + global filters + save interceptor + PostgreSQL RLS | DB/schema per tenant | Cost and migration simplicity (PRD D1); RLS adds a database-enforced layer |
| AD-3 | Business bound in token; permissions resolved server-side; `ver` revocation | LandTeller-style permission bitmasks in JWT; `X-Business-Id` header | Small tokens, instant revocation, tamper-proof context (PRD D10) |
| AD-4 | Refresh-token family = `UserSession`; atomic rotation; reuse detection | Separate family table; check-then-revoke (v1) | Fewer tables; closes the v1 race |
| AD-5 | `LedgerService` is the only writer of `Transaction` | Each service posts its own rows (v1) | One place for posting rules and invariants |
| AD-6 | Merge `Expense` into `Transaction`; `Category` with Type replaces `ExpenseType`/`TransCategory` | Keep `Expense` and add a twin `Income` table | Deletion over duplication; P&L by type instead of hard-coded ids |
| AD-7 | `MoneyAccount` replaces `TransMode` | Keep modes + add accounts | Modes can't hold balances; "Credit" was never money |
| AD-8 | Reports in LINQ; drop SQL views | Rewrite views with `business_id` | Views bypass global filters — the top leak risk |
| AD-9 | Transfers/drawings = paired transactions with `LinkId` | `Transfer` table | No new table; pairs handled by `LedgerService` |
| AD-10 | Gapless numbering via `DocumentSequence` row lock | Max+1 query; DB auto-increment | Race-free and rollback-safe |
| AD-11 | One save interceptor for stamp, lock, version, audit | Checks in each service | P1 — impossible to forget |
| AD-12 | In-process `DailyJobsHostedService` + `JobRun` table | Hangfire / Quartz / external scheduler | One instance, no new dependency, restart-safe |
| AD-13 | Idempotency table + filter | Client-side dedupe only | Mobile retries on flaky networks must not double-post |
| AD-14 | Web dashboard = React + Vite SPA sharing mobile's libraries | Next.js; Expo web | No SSR need; reuse React Query/Zustand/i18next patterns; better desktop UX than Expo web |
| AD-15 | Refresh token in httpOnly cookie on web, SecureStore on mobile | localStorage | XSS can't steal it |
| AD-16 | ShareLink auth scheme (View-only, one client) | Public unauthenticated endpoint with id | Scoped, revocable, audited (pattern from LandTeller) |
| AD-17 | MiniExcel for import/export | ClosedXML, EPPlus | Small, streaming, MIT |
| AD-18 | `Google.Apis.Auth` for Google; OIDC config manager for Apple | Third-party auth service | Free, no extra hosting |
| AD-19 | Testcontainers PostgreSQL for tests | EF InMemory / SQLite | Filters, RLS, locks and PostgreSQL behaviour must be real |
| AD-20 | Static currency/country dictionaries in code | Lookup tables | They never change at runtime |
| AD-21 | PostgreSQL 16+ instead of MySQL 8 (decided 2026-12-21) | Stay on MySQL | Row-level security (database-enforced isolation), transactional DDL (all-or-nothing v1 → v2 migration), native `date`/`uuid`/`jsonb`/`citext`, partial indexes and CHECK constraints; same Railway cost |
| AD-23 | Mobile first: every role on mobile at launch; web dashboard after launch | Build both before launch; web for Viewers only | Ship sooner to the main users; one client to stabilise first; API unchanged either way |
| AD-24 | Statement page server-rendered by the API | Page inside the web dashboard | Statement links (S2) work at launch without the web app |
| AD-25 | In-house feature flags (`FeatureFlag` + overrides, sticky hash rollout) checked in `FeatureAuthorize` | LaunchDarkly / Unleash / Flagsmith | Free, no extra service, one check point next to permissions and modules |
| AD-26 | Platform dashboard reads only anonymous daily aggregates written by a job | Live queries over business tables; third-party analytics | Keeps D14 privacy promise and RLS intact; no tracking SDKs |
| AD-27 | Platform admin needs `PlatformAdmin` role + email-code step-up (`adm` claim, 30 min) | Role alone | Admin can kill features platform-wide — needs a stronger check |
| AD-29 | EF Core only; raw SQL banned by analyzer (exceptions: migration DDL for RLS/roles, one `set_config`) | Raw SQL row locks (`FOR UPDATE`) | One data-access style; filters always apply; concurrency via `xmin` tokens and atomic `ExecuteUpdateAsync` |
| AD-28 | Super-admin console = separate root navigator in the mobile app, gated by role, switchable off per platform via `AdminConsole` flag | Separate admin app; section inside business screens | No second app to build or distribute before web exists; clean separation from business UI; can be retired from mobile without a release |
| AD-22 | Two database roles: owner for migrations, app role without bypass for runtime | Single role | RLS is only real if the runtime role can't bypass it |

New dependencies in v2: `Npgsql.EntityFrameworkCore.PostgreSQL` (replaces `Pomelo.EntityFrameworkCore.MySql`), `EFCore.NamingConventions`, `Google.Apis.Auth`, `MiniExcel`, `QRCoder`, build-only `Microsoft.CodeAnalysis.BannedApiAnalyzers`, test-only `xunit` + `Testcontainers.PostgreSql`, migration-only `pgloader`, web dashboard npm packages, `expo-local-authentication`. Nothing else.

---

## 19. Build order

```mermaid
flowchart LR
    P0["Phase 0<br/>PRD + this doc"] --> P1
    subgraph P1["Phase 1 — foundation"]
        P1a["PostgreSQL baseline + roles,<br/>test project + isolation harness"] --> P1b["Business, Member, BusinessId,<br/>filters, interceptor, RLS policies"]
        P1b --> P1c["Auth v2: roles/features,<br/>tokens, sessions, switch-business"]
        P1c --> P1d["Audit, concurrency, feature flags,<br/>reports → LINQ"]
        P1d --> P1e["v1 migration + reconciliation"]
    end
    P1 --> P2["Phase 2<br/>Category, Item, templates,<br/>modules, rename to LedgerPal"]
    P2 --> P3["Phase 3<br/>Accounts → entries → opening → tax →<br/>returns → lock → templates → reports →<br/>owner link → QR → closing → alerts"]
    P1 --> P4a["Phase 4 B/F<br/>Google/Apple, rate limits"]
    P1 --> P4b["Phase 4 A/C/E/G<br/>onboarding, invites, data rights,<br/>import, share links"]
    P3 --> P4b
    P1 --> P5["Phase 5A<br/>mobile v2 for every role<br/>+ Super-admin console"]
    P3 --> P5
    P4b --> P5
    P5 --> P6["Phase 6<br/>ops hardening + platform metrics"]
    P6 --> P7["Phase 7<br/>beta → launch (mobile)"]
    P7 --> P5B["Phase 5B<br/>web dashboard + web admin area"]
```

Phase 1 is the riskiest and must land first: nothing else is safe to build on top of a non-isolated database.
