# jhinuk-crm-web

Angular 20 + PrimeNG 20 + Tailwind 4 web app and Capacitor Android app for the Jhinuk CRM.
See the repository [README](../../README.md) and [docs/MOBILE_APP.md](../../docs/MOBILE_APP.md).

```bash
npm start                      # http://localhost:4210 (API proxied to https://localhost:7090)
npm run build                  # production build → dist/jhinuk-crm-web/browser
npx ng test --watch=false --browsers=ChromeHeadless
npm run build:mobile           # build + cap sync; then npx cap open android
```
