# QuanLyThi_ASET – Technical Architecture & ADR

**Tên project:** `QuanLyThi_ASET`  
**Project ID:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh


## 1. Kiến trúc tổng thể

- Web Application, C#/.NET 8, Blazor Web App, Radzen Components.
- Modular Monolith kết hợp Clean Architecture.
- SQL Server, EF Core, EF Core Migrations.
- MediatR/CQRS và Domain Events.
- Một database, nhiều DbContext và schema theo module.
- Windows deployment qua Kestrel hoặc IIS.

## 2. Solution layout

```text
QuanLyThi_ASET/
├── QuanLyThi_ASET.Domain/
│   ├── Common/
│   ├── Identity/
│   ├── Personnel/
│   ├── Academic/
│   ├── Examination/
│   ├── Grade/
│   ├── Notification/
│   └── Audit/
├── QuanLyThi_ASET.Application/
│   ├── Abstractions/
│   ├── Behaviors/
│   └── Features/
│       ├── Identity/
│       ├── Personnel/
│       ├── Academic/
│       ├── Examination/
│       ├── Grade/
│       ├── Notification/
│       ├── Reporting/
│       └── Audit/
├── QuanLyThi_ASET.Infrastructure/
│   ├── Persistence/
│   │   ├── Identity/
│   │   ├── Personnel/
│   │   ├── Academic/
│   │   ├── Examination/
│   │   ├── Grade/
│   │   ├── Notification/
│   │   └── Audit/
│   ├── Email/
│   ├── BackgroundJobs/
│   └── Logging/
├── QuanLyThi_ASET.Web/
│   ├── Components/
│   │   ├── Layout/
│   │   ├── Shared/
│   │   └── Pages/
│   │       ├── Students/
│   │       ├── Academic/
│   │       ├── Examination/
│   │       ├── Grades/
│   │       ├── Reports/
│   │       └── Administration/
│   ├── Services/
│   ├── State/
│   └── wwwroot/
├── tests/
│   ├── QuanLyThi_ASET.UnitTests/
│   ├── QuanLyThi_ASET.IntegrationTests/
│   └── QuanLyThi_ASET.UITests/
└── QuanLyThi_ASET.sln
```

## 3. Layer responsibilities

### Domain
- Entities, Value Objects, Enums, domain rules and Domain Events.
- No EF Core, Blazor or infrastructure dependencies.
- Enforce invariants: no mixed classes in room, room capacity, grade eligibility, attempt limits, lifecycle transitions.

### Application
- Commands, Queries, DTOs, validators, authorization requirements and interfaces.
- Orchestrate use cases with MediatR.
- Enforce permission and data-scope checks before returning or mutating data.
- Use transactions for multi-entity operations.

### Infrastructure
- EF Core contexts/configurations/migrations.
- SQL Server persistence.
- ASP.NET Core Identity integration.
- SMTP email implementation, background processing, Serilog.

### Web
- Blazor Web App and Radzen UI.
- Login Static SSR; business pages Interactive Server.
- REST API only when required for external integration or a future WASM client.
- No business logic in Razor components.

## 4. Modules and DbContexts

Modules:
1. Identity
2. Authorization
3. StudentManagement
4. StaffManagement
5. AcademicManagement
6. ExaminationManagement
7. GradeManagement
8. Notification
9. Reporting
10. Audit

Proposed DbContexts:
- `IdentityDbContext`
- `PersonnelDbContext`
- `AcademicDbContext`
- `ExaminationDbContext`
- `GradeDbContext`
- `NotificationDbContext`
- `AuditDbContext`

Schemas:
`Identity`, `Personnel`, `Academic`, `Examination`, `Grade`, `Notification`, `Audit`.

Modules own their tables. Cross-module reads/writes must go through explicit application contracts/events rather than arbitrary direct mutation of another module's DbSet. Cross-schema FK decisions must be documented before migrations.

## 5. Blazor and UI

- Login: Static SSR.
- Dashboard and business workflows: Interactive Server.
- WebAssembly only for a concrete isolated requirement.
- Radzen DataGrid with server-side paging/filter/sort for large data.
- Grade entry: inline editing, Tab/Enter navigation, Excel template, import preview/validation, save draft and export.
- Responsive priority: desktop/tablet; mobile for schedule, grades, notifications and appeals.
- UI language Vietnamese; code identifiers English.
- Shared components for grid, dialog, forms, filters, notification center and status labels.

## 6. Identity, authorization and validation

- ASP.NET Core Identity for account/password/login/lockout/reset.
- Custom RBAC + Data Scope.
- A user can have multiple roles; no role-switching UI is required.
- Data Scope enforcement must occur in Application/Infrastructure query path, not just UI filtering.
- Data Annotations for basic DTO validation; FluentValidation for business rules.
- Global exception handler; friendly Vietnamese messages; do not expose stack traces.
- Error code and Correlation ID for troubleshooting.

## 7. Persistence and consistency

- EF Core + SQL Server provider.
- EF Core Migrations.
- Async database access.
- SQL indexes and concurrency token for shared editable records.
- Avoid N+1 and unbounded queries.
- Soft Delete for important business records; no hard delete of academic history.
- Do not cascade-delete grades, exams, attempts or audit history.
- Use transactions for candidate allocation, grade publication, unlock/relock and registration transfer.
- Domain Events for inter-module business notifications.
- Consider transactional outbox/idempotent handlers so event processing does not duplicate or silently lose important notifications.

## 8. Background jobs and email

- `BackgroundService`/`IHostedService`.
- Use for email, report export, grade import/aggregation and reminders.
- SMTP default behind `IEmailService`; provider can be replaced.
- Track delivery state, attempts, errors and limited retry.
- A SQL-backed durable job/outbox design is a design-stage requirement to evaluate; in-memory-only queues are not sufficient for important work if restart can lose it.
- No Hangfire or Redis.

## 9. Logging, monitoring and security

- Serilog structured logs to Console and File.
- Separate Application Logs from Audit Logs.
- Health Checks for SQL Server, SMTP and Background Jobs.
- HTTPS, HSTS, CSP, security headers, rate limiting, anti-CSRF, output encoding and parameterized EF queries.
- Hash password with Argon2id or BCrypt; never plaintext.
- No 2FA in current scope.
- Do not log secrets or unnecessary personal data.

## 10. Configuration

- Technical configuration: appsettings, environment variables and User Secrets.
- Business configuration: SQL Server/UI, restricted to authorized users and audited.
- One current configuration set; no version per academic year/semester.
- Changing formula does not automatically recalculate published/locked grades. QLĐT must explicitly request recalculation with audit trail.
- Fixed business timezone: `Asia/Ho_Chi_Minh`.

## 11. Deployment and environments

- Development and Production.
- Development demo accounts and seed data only; never create demo accounts in Production.
- Windows deployment via Kestrel or IIS.
- Install .NET 8 Runtime/Hosting Bundle; SQL Server installed separately.
- No Docker requirement.
- Secrets must not be committed to Git.
- Initial Admin creation through environment/User Secrets or Setup UI only if no Admin exists; disable Setup after initialization and audit the action.

## 12. Architecture Decision Records (ADR)

### ADR-001: Modular Monolith + Clean Architecture
**Decision:** Adopt a modular monolith with Domain/Application/Infrastructure/Web projects.  
**Reason:** Suitable for a course project while preserving module boundaries and maintainability.

### ADR-002: SQL Server + EF Core
**Decision:** One SQL Server database, multiple DbContexts and schemas.  
**Reason:** Relational consistency for academic, exam and grade data.

### ADR-003: Blazor Interactive Server
**Decision:** Static SSR for login, Interactive Server for most business workflows.  
**Reason:** Simplifies authenticated data-centric workflows and avoids unnecessary client-side state duplication.

### ADR-004: ASP.NET Core Identity + Custom RBAC
**Decision:** Identity handles authentication; custom RBAC/Data Scope handles business authorization.  
**Reason:** Separates identity lifecycle from school-specific permission model.

### ADR-005: MediatR/CQRS + Domain Events
**Decision:** Use commands/queries and domain events where they clarify use cases and inter-module coordination.  
**Reason:** Explicit application workflows and separation of read/write behavior.

### ADR-006: No file attachments
**Decision:** No upload/download or file-storage service.  
**Reason:** Explicitly excluded from project scope.

### ADR-007: No backup/restore feature
**Decision:** Do not build backup/restore screens or business functions.  
**Reason:** Explicitly removed from scope. This does not waive normal database administration responsibilities outside the application.

### ADR-008: Background task durability
**Status:** Design decision pending.  
**Constraint:** Important jobs must not be silently lost on restart. Evaluate SQL-backed job/outbox persistence with BackgroundService workers; do not add Hangfire/Redis.

## 13. Dependencies and package selection
Use supported stable versions compatible with .NET 8. Do not upgrade target framework or add major infrastructure (Redis, Hangfire, Docker, message broker) without explicit approval. Record selected package versions in the solution and README.
