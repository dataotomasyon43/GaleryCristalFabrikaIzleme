# Yerel derleme ve test. claude-runner her gorevden sonra bunu calistirir; model kullanmaz.
$ErrorActionPreference = 'Continue'
Set-Location $PSScriptRoot
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { 'dotnet yok'; exit 2 }
dotnet --version 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { '.NET 10 SDK yok'; exit 2 }
$out = dotnet build GaleryCristalFabrikaIzleme.slnx -v q -nologo -clp:ErrorsOnly 2>&1
if ($LASTEXITCODE -ne 0) { $out | Select-String 'error' | Select-Object -Unique -First 20 | ForEach-Object { "$_" }; exit 1 }
foreach ($t in 'UnitTests', 'IntegrationTests') {
    $out = dotnet run --no-build --project "tests/FactoryMonitor.$t" 2>&1
    if ($LASTEXITCODE -ne 0) { $out | Select-String 'FAIL|Assert|Exception|Expected|Actual|\.cs\(' | Select-Object -First 30 | ForEach-Object { "$_" }; exit 1 }
}
'build ve testler tamam'
exit 0
