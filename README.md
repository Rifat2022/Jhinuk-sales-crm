# Jhinuk Business Suite — Sales CRM

Sales CRM for a Bangladeshi business: collect leads from Facebook, Instagram, Google, TikTok, the web and
referrals, work them through a pipeline (prospect → high priority → client …), plan calls and meetings on a
calendar, and turn leads into lasting customers. Desktop web app with a left menu; on phones it looks and works
like an Android app (bottom navigation, launcher-style menu), and ships as a real Android app with Capacitor.

| Part | Stack | Folder |
|---|---|---|
| API | .NET 10, Clean Architecture, EF Core + PostgreSQL, ASP.NET Identity + JWT, MediatR 12.5 | `Backend/` |
| Web + mobile app | Angular 20, PrimeNG 20, Tailwind 4, Capacitor 7 (Android) | `Frontend/jhinuk-crm-web/` |
| Docs | Architecture, auth, CRM module, mobile app | `docs/` |

## Features

- **Sign-in**: email or mobile + password, mobile OTP (SMS), Google, Facebook. JWT access tokens + rotating
  refresh tokens bound to a device session. Every login is recorded (who, when, device, browser/OS, IP, location).
- **Access control**: roles (SuperAdmin, Admin, SalesManager, Moderator, Customer) + per-user extra permissions,
  enforced by the API and by route guards / hidden menus in the app. Business modules can be switched on or off.
- **Admin**: users (employees and customers), role changes, permission matrix, active sessions with remote
  sign-out, login activity, settings (security, SMTP, SMS gateway, Google/Facebook, Apify, CRM), audit log.
- **Profile**: personal and job details, avatar, completion meter, signed-in devices, login history, password.
- **Sales CRM**: leads with page link, followers/likes/posts, tags and value; duplicate detection (phone, page
  link, email); statuses and sources you can edit; round-robin auto-assignment; activity timeline (calls,
  WhatsApp, meetings…) with "log + change status + plan next follow-up" in one step; calendar; daily task list
  with reminders and overdue alerts; kanban pipeline with drag & drop; dashboard with charts and leaderboard;
  import from **Apify** actors/datasets or Excel/CSV; export to Excel/CSV.

## Run locally

Prerequisites: .NET SDK 10, Node 20.19+, PostgreSQL 15+.

1. Copy `Backend/Jhinuk.WebApi/appsettings.Local.json.example` to `appsettings.Local.json` (git-ignored) and set
   the PostgreSQL password, the first super-admin e-mail/password and the demo-user password.
2. API — https://localhost:7090 (Swagger at `/swagger`). In Development it creates the database, applies
   migrations and seeds roles, statuses, sources, demo users and 60 demo leads.
   ```powershell
   ./scripts/start-backend.ps1
   ```
3. Web app — http://localhost:4210
   ```powershell
   ./scripts/start-frontend.ps1
   ```
4. Tests: `./scripts/run-tests.ps1` (backend xUnit + frontend Karma).
5. Android: see [docs/MOBILE_APP.md](docs/MOBILE_APP.md) (`./scripts/build-android.ps1`).

Demo users (Development only): `manager@jhinuk.local`, `moderator1@jhinuk.local`, `moderator2@jhinuk.local`,
`customer@jhinuk.local` — password = `Seed:DemoUserPassword` from your `appsettings.Local.json`.
