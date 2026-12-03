# Backend unit tests + frontend specs (ChromeHeadless).
$root = Split-Path -Parent $PSScriptRoot
dotnet test (Join-Path $root 'Backend/Jhinuk.slnx')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Push-Location (Join-Path $root 'Frontend/jhinuk-crm-web')
try { npx ng test --watch=false --browsers=ChromeHeadless } finally { Pop-Location }
