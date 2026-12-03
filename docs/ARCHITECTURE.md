# Architecture

```
Browser / Android app (Angular + Capacitor)
        │  HTTPS, JSON, Bearer JWT, X-Device-* headers
        ▼
Jhinuk.WebApi ── controllers → MediatR → Jhinuk.Application (use cases, validation, DTOs)
                                              │
                                              ▼
                              Jhinuk.Infrastructure (EF Core/PostgreSQL, Identity, SMS, SMTP, Apify, jobs)
                                              │
                                              ▼
                                       Jhinuk.Domain (entities, rules)
```

## Modules
The suite is modular. `AppModule` rows (`Core`, `Crm`, more later) can be enabled/disabled by an admin.
Each permission belongs to a module; a disabled module removes its permissions from everyone (API) and its
menu entries (app). To add a module: add its code to `Modules` and its permissions to `Permissions.All` in
`Domain/Identity/Permissions.cs`, create `Application/<Module>/`, a `<Module>ControllerBase`, and
`features/<module>/` with its own `*.routes.ts` guarded by `moduleGuard`.

## Background jobs (`Infrastructure/BackgroundJobs`)
- `FollowUpReminderJob` (every minute): reminder notifications before follow-ups, overdue notices, marks
  follow-ups missed after `Crm.MarkMissedAfterHours`, cleans expired sessions/OTP codes.
- `ApifyImportJob` (every 30 s): checks running Apify imports and imports the dataset when the run finishes.
Set `BackgroundJobs:Disabled=true` to turn them off (tests, extra instances).

## Data
PostgreSQL, snake_case names, UUIDv7 keys. Tables: Identity (`users`, `roles`, `permissions`, `role_permissions`,
`user_permissions`, `user_sessions`, `refresh_tokens`, `login_history`, `otp_codes`), platform (`app_modules`,
`app_settings`, `notifications`, `audit_logs`), CRM (`leads`, `lead_statuses`, `lead_sources`, `lead_activities`,
`follow_ups`, `lead_import_jobs`). Leads keep normalized phone/URL/e-mail columns (indexed) for duplicate checks.
