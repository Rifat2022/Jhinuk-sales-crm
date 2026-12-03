# Builds the Angular app for production, copies it into the Android project and opens Android Studio.
# Set environment.prod.ts -> nativeApiBaseUrl to your public API (https) before a release build.
$app = Join-Path (Split-Path -Parent $PSScriptRoot) 'Frontend/jhinuk-crm-web'
Push-Location $app
try {
    npm run build:mobile
    if ($LASTEXITCODE -eq 0) { npx cap open android }
} finally { Pop-Location }
