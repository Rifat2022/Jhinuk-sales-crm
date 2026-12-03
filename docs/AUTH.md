# Authentication & authorization

ASP.NET Core Identity (users, roles, password hashing, lockout) + our own token service. Duende IdentityServer is
not used (commercial licence); the API is its own identity provider.

## Sign-in methods (`/api/v1/auth`)
| Endpoint | Use |
|---|---|
| `POST login` | email **or** mobile + password |
| `POST otp/request`, `POST otp/verify` | mobile OTP by SMS; creates a customer account on first use (if self-registration is on) |
| `POST external` | `{ provider: Google|Facebook, token }` — Google ID token / Facebook access token from the sign-in button, verified with the provider |
| `POST register` | customer self-registration |
| `POST refresh`, `POST logout` | rotate / end the session |
| `POST forgot-password`, `POST reset-password` | e-mail link or SMS code |
| `GET options` | which methods are enabled (for the login page) |

Configure SMS, SMTP and Google/Facebook in **Admin → Settings**. In Development without an SMS gateway the OTP is
returned in the response and shown on the login page.

## Tokens and sessions
- Access token: JWT, 15 min (setting), claims `sub`, `sid` (session), `user_type`, roles. Permissions are not in
  the token; the API checks them per request (cached) so role changes apply quickly.
- Each sign-in creates a **UserSession** (device id/name, platform, browser, OS, IP, location, method) and a
  **LoginHistory** row (also for failures). Refresh tokens rotate on every use; reuse of an old token revokes
  the whole session. A revoked session stops working within a minute (checked in `OnTokenValidated`).
- Web: refresh token in an httpOnly, Secure, SameSite=Strict cookie on `/api/v1/auth`.
  Android/iOS (`X-Client-Platform`): refresh token in the response body, stored in app-private Preferences.
- Users see and sign out their devices (Profile → Devices); admins see everyone's (Admin → Login activity,
  user page → Devices) and can sign users out everywhere.

## Authorization
- Roles: SuperAdmin (everything), Admin, SalesManager, Moderator, Customer. Defaults in `RoleDefaults`.
- Admins edit role permissions (Admin → Roles) and give individual users extra permissions (user page → Roles & access).
- API: `[HasPermission(Permissions.X)]`. App: `permissionGuard` / `moduleGuard` on routes, menus filtered by
  `MenuAccess`. CRM data is additionally row-filtered: moderators only see leads assigned to (or created by) them.
