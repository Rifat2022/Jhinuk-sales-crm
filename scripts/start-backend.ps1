# Runs the API on https://localhost:7090 (+ http://localhost:5090). Development auto-migrates and seeds demo data.
$root = Split-Path -Parent $PSScriptRoot
dotnet run --project (Join-Path $root 'Backend/Jhinuk.WebApi') @args
