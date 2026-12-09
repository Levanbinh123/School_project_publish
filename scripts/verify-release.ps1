param([string]$FlutterProject)
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
function Check-Exit { if ($LASTEXITCODE -ne 0) { throw "Command failed: $LASTEXITCODE" } }
dotnet restore SchoolProject.sln
Check-Exit
dotnet build SchoolProject.sln -c Release --no-restore
Check-Exit
dotnet test SchoolProject.Tests/SchoolProject.Tests.csproj -c Release
Check-Exit
if ($FlutterProject) {
    Push-Location $FlutterProject
    try {
        if (!(Test-Path pubspec.yaml)) { throw 'Missing pubspec.yaml' }
        flutter pub get
        Check-Exit
        flutter analyze
        Check-Exit
        flutter build web --release
        Check-Exit
    } finally { Pop-Location }
} else { Write-Warning 'Flutter verification skipped: supply -FlutterProject with the full Flutter project.' }
