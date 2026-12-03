# Jhinuk Business Suite — notes for Claude

Sales CRM (first business module of a larger suite) for Bangladesh. Web app + Android app (Capacitor) + .NET API.
Monorepo. Read this first; open `docs/` only for the topic at hand.

## Layout
```
Backend/                    .NET 10 API (Clean Architecture), solution Jhinuk.slnx
  Jhinuk.Domain/            entities (Identity, Platform, Crm), enums, Permissions.cs (codes, role defaults, modules)
  Jhinuk.Application/       MediatR 12.5 use cases (do NOT upgrade to 13+, licence), FluentValidation, DTOs, settings groups
  Jhinuk.Infrastructure/    EF Core + Npgsql (snake_case), Identity, JWT/refresh/sessions, SMS/SMTP, Apify, jobs, seeding
  Jhinuk.WebApi/            controllers (/api/v1/...), Program.cs (JWT + session check, CORS, rate limits)
  Jhinuk.Tests/             xUnit unit tests (no database needed)
Frontend/jhinuk-crm-web/    Angular 20.3 + PrimeNG 20 (Aura, teal) + Tailwind 4, standalone + signals, CSR only
  src/app/core/             api, auth (service, guards, interceptor, permissions.ts), platform (device, native), layout, notify
  src/app/layout/           shell (desktop sidebar / phone app bar + bottom nav), "More" launcher page
  src/app/features/<area>/  models/ services/ pages/ (+ components/) per area: auth, profile, notifications, admin, crm
  android/                  Capacitor Android project
docs/                       ARCHITECTURE, AUTH, CRM_MODULE, MOBILE_APP
scripts/                    start-backend.ps1, start-frontend.ps1, db-migrate.ps1, run-tests.ps1, build-android.ps1
```
No AutoMapper (explicit mapping, licence). No Duende IdentityServer (licence): ASP.NET Identity + own JWT/refresh.

## Commands
```bash
dotnet run --project Backend/Jhinuk.WebApi              # https://localhost:7090, http://localhost:5090
cd Frontend/jhinuk-crm-web && npm start                  # http://localhost:4210, proxies /api → https://localhost:7090
dotnet test Backend/Jhinuk.slnx                          # 25 unit tests
cd Frontend/jhinuk-crm-web && npx ng test --watch=false --browsers=ChromeHeadless   # 9 specs
npm run build:mobile && npx cap open android             # Android app
```
Secrets live in `Backend/Jhinuk.WebApi/appsettings.Local.json` (git-ignored; example file next to it): DB connection,
first super admin (`admin@jhinuk.local`), demo-user password. Never paste these passwords in chat.

## Conventions (same as the RHS Fashion project)
Backend:
- Entities inherit `Entity` (UUIDv7) / `AuditableEntity` / `SoftDeletableEntity`. Rule violations throw
  `DomainException(code, msg)` with dotted codes (`lead.status_inactive`). Soft delete is NOT a global filter.
- One `*Feature.cs` per area: input/DTO records → `IRequest` records → validators → one handlers class.
- Data access straight through `IApplicationDbContext`; reads `AsNoTracking()` + `.Select` to DTOs; paging `PageQuery`.
- Use injected `TimeProvider`, `DateTimeOffset`; CRM "today" is Bangladesh time (`CrmTime`, UTC+6).
- Settings are typed groups (`Application/Settings/SettingGroups.cs`) stored as JSON; secrets `[SecretSetting]`, masked.
- New permission → `Domain/Identity/Permissions.cs` (synced to DB at startup) + `core/auth/permissions.ts` in the app.
- CRM row-level access: `CrmAccess.VisibleLeadsAsync` — own/assigned leads unless `Crm.Leads.ViewAll`.
- Controllers thin, `[HasPermission(...)]`; `CrmControllerBase` → `/api/v1/crm/[controller]`, admin → `/api/v1/admin/...`.
- New DbSet → context + interface + `Persistence/Configurations`, then `./scripts/db-migrate.ps1 -Add Name`.

Frontend:
- Per feature: `models/*.models.ts` (types mirroring DTOs), `services/*.service.ts` (HTTP via `ApiService`, relative
  paths), `pages/*.page.ts` (one routed component each), `components/` for shared pieces.
- Every routed page sets `data: { title, back? }` (mobile app bar) and `permission` / `module` for the guards.
- Always design for both layouts: `LayoutService.isMobile()` (<1024px) → cards/bottom sheets (`CrmDialog`), desktop →
  tables/drawers. Mobile FAB sits at `bottom-24 right-4`.
- Errors: `NotifyService.error(err)`, `fieldErrors(err)`. Admin and CRM UI is English.
- Native (Capacitor): `DeviceService.isNative`; refresh token in Preferences on native, httpOnly cookie on web.

## Git
- Ask before pushing. Commit messages in English. The owner writes in Bangla/Banglish; reply in Bangla.
