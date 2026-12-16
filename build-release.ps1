param(
    [string]$Runtime = "win-x64",
    [string]$OutputDir = "",
    [switch]$FrameworkDependent
)

$ErrorActionPreference = "Stop"

$repoRoot = $PSScriptRoot
$projectPath = Join-Path $repoRoot "ScrcpyDeck\ScrcpyDeck.csproj"

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = if ($FrameworkDependent) {
        Join-Path $repoRoot "publish\$Runtime-light"
    } else {
        Join-Path $repoRoot "publish\$Runtime"
    }
} elseif (-not [System.IO.Path]::IsPathRooted($OutputDir)) {
    $OutputDir = Join-Path $repoRoot $OutputDir
}

$candidates = @()
$dotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue
if ($dotnetCmd) {
    $candidates += $dotnetCmd.Source
}
$userDotnet = Join-Path $env:USERPROFILE ".dotnet\dotnet.exe"
if ((Test-Path $userDotnet) -and ($candidates -notcontains $userDotnet)) {
    $candidates += $userDotnet
}

$dotnetExe = $null
foreach ($candidate in $candidates) {
    $sdks = & $candidate --list-sdks 2>$null
    if ($LASTEXITCODE -eq 0 -and ($sdks | Where-Object { $_ -match '^8\.' })) {
        $dotnetExe = $candidate
        break
    }
}

if (-not $dotnetExe) {
    throw ".NET 8 SDK ('dotnet') was not found in PATH or $userDotnet."
}

$selfContainedValue = if ($FrameworkDependent) { "false" } else { "true" }

Write-Host "Publishing ScrcpyDeck ($Runtime, SelfContained=$selfContainedValue)..." -ForegroundColor Cyan

if (Test-Path $OutputDir) {
    Remove-Item (Join-Path $OutputDir "*.pdb") -Force -ErrorAction SilentlyContinue
}

$publishArgs = @(
    "publish", $projectPath,
    "-c", "Release",
    "-r", $Runtime,
    "--self-contained", $selfContainedValue,
    "-p:PublishSingleFile=true",
    "-p:DebugType=none",
    "-p:DebugSymbols=false",
    "-o", $OutputDir,
    "--nologo"
)

if (-not $FrameworkDependent) {
    $publishArgs += @(
        "-p:IncludeNativeLibrariesForSelfExtract=true",
        "-p:EnableCompressionInSingleFile=true",
        "-p:PublishTrimmed=true",
        "-p:TrimMode=partial",
        "-p:BuiltInComInteropSupport=true",
        "-p:EnableCppCLIHostActivation=true",
        "-p:_SuppressWpfTrimError=true"
    )
}

& $dotnetExe @publishArgs

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

Remove-Item (Join-Path $OutputDir "*.pdb") -Force -ErrorAction SilentlyContinue

# Copy license and third-party notices alongside the binary for Apache-2.0 / LGPL-2.1 / zlib / BSD-2-Clause compliance
Copy-Item (Join-Path $repoRoot "LICENSE") (Join-Path $OutputDir "LICENSE") -Force
Copy-Item (Join-Path $repoRoot "THIRD_PARTY_NOTICES.md") (Join-Path $OutputDir "THIRD_PARTY_NOTICES.md") -Force

$sourceLicensesDir = Join-Path $repoRoot "LICENSES"
$destLicensesDir = Join-Path $OutputDir "LICENSES"
if (Test-Path $sourceLicensesDir) {
    New-Item -ItemType Directory -Path $destLicensesDir -Force | Out-Null
    Copy-Item (Join-Path $sourceLicensesDir "*.txt") $destLicensesDir -Force
}

$exePath = Join-Path $OutputDir "ScrcpyDeck.exe"
if (Test-Path $exePath) {
    $hash = (Get-FileHash -Path $exePath -Algorithm SHA256).Hash.ToLowerInvariant()
    $checksumPath = Join-Path $OutputDir "SHA256SUMS.txt"
    Set-Content -Path $checksumPath -Value "$hash  ScrcpyDeck.exe" -Encoding Ascii

    $info = Get-Item $exePath
    $sizeMb = [Math]::Round($info.Length / 1MB, 2)
    Write-Host "Published: $($info.FullName) ($sizeMb MB)" -ForegroundColor Green
    Write-Host "SHA-256  : $hash (saved to SHA256SUMS.txt)" -ForegroundColor DarkGray
    Write-Host "Included : LICENSE, THIRD_PARTY_NOTICES.md, LICENSES\*.txt, and SHA256SUMS.txt" -ForegroundColor DarkGray
}
