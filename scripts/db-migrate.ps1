# Usage:  ./scripts/db-migrate.ps1                -> apply migrations to the database in appsettings(.Local).json
#         ./scripts/db-migrate.ps1 -Add AddThing  -> create a new migration
param([string]$Add)
$root = Split-Path -Parent $PSScriptRoot
Push-Location (Join-Path $root 'Backend')
try {
    dotnet tool restore | Out-Null
    $common = @('--project', 'Jhinuk.Infrastructure', '--startup-project', 'Jhinuk.WebApi')
    if ($Add) { dotnet ef migrations add $Add @common --output-dir Persistence/Migrations }
    else { dotnet ef database update @common }
} finally { Pop-Location }
