# Mobile app (Android, Capacitor 7)

The Angular app is client-side rendered so the same build runs in the browser and inside Capacitor.
On screens < 1024px it switches to the app layout: top app bar, bottom navigation (Home, Leads, Calendar,
Tasks, More), a launcher-style "More" grid, bottom-sheet dialogs and floating action buttons.

## Build
1. Set `nativeApiBaseUrl` in `src/environments/environment.prod.ts` to the public **HTTPS** API address.
   (Development: `environment.ts` uses `http://10.0.2.2:5090`, the host machine seen from the Android emulator.)
2. Add the app's origins to the API `Cors:AllowedOrigins` (`https://localhost`, `capacitor://localhost` are there).
3. `./scripts/build-android.ps1` (= `npm run build:mobile` + `npx cap open android`), then build/run from Android Studio.

## Notes
- The refresh token is stored with `@capacitor/preferences` (app-private). Each install gets a device id; the
  phone model is sent as `X-Device-Name` so admins see "Samsung SM-A546E" in the device list.
- The hardware back button navigates back, and minimises the app on the first screen.
- `android/app/src/main/res/xml/network_security_config.xml` allows plain HTTP only to `10.0.2.2`/`localhost`.
- Google/Facebook buttons use the web SDKs and are hidden inside the app; add a native sign-in plugin
  (e.g. `@capacitor-firebase/authentication`) and post its token to `/api/v1/auth/external` to enable them there.
  Password and mobile-OTP sign-in work in the app.
