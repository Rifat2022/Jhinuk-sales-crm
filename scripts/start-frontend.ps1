# Angular dev server on http://localhost:4210; /api and /uploads are proxied to https://localhost:7090.
$app = Join-Path (Split-Path -Parent $PSScriptRoot) 'Frontend/jhinuk-crm-web'
Push-Location $app
try {
    if (-not (Test-Path node_modules)) { npm install }
    npm start
} finally { Pop-Location }
