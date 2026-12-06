[CmdletBinding()]
param(
    [string]$Version = "1.1.0",
    [string[]]$Runtimes = @("win-x64"),
    [string]$OutputRoot = "artifacts/releases"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$cleanVersion = ($Version -replace '^v', '').Trim()
if ([string]::IsNullOrWhiteSpace($cleanVersion)) {
    throw "Version cannot be empty."
}
if ($cleanVersion -notmatch '^\d+\.\d+\.\d+([-.+][0-9A-Za-z.-]+)?$') {
    throw "Version '$cleanVersion' is not valid SemVer 2.0."
}
$Runtimes = @($Runtimes | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
if (-not $Runtimes -or $Runtimes.Count -eq 0) {
    throw "At least one runtime identifier is required."
}

$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet tool restore failed with exit code $LASTEXITCODE."
    }

    foreach ($dir in @("publish", "releases", $OutputRoot)) {
        if (Test-Path -LiteralPath $dir) {
            Remove-Item -LiteralPath $dir -Recurse -Force
        }
    }
    New-Item -ItemType Directory -Force -Path $OutputRoot | Out-Null

    $hostArch = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
    $assetPatterns = @("*-Setup.exe", "*-Portable.zip", "*.nupkg", "releases.*.json")

    foreach ($rid in $Runtimes) {
        # Cross-arch ReadyToRun (e.g. win-arm64 on an x64 machine) can fail crossgen2; disable R2R when cross-building ARM64.
        $r2r = if ($rid -eq "win-arm64" -and $hostArch -ne "arm64") { "false" } else { "true" }
        $pubDir = "publish/$rid"
        $relDir = "releases/$rid"

        New-Item -ItemType Directory -Force -Path $pubDir, $relDir | Out-Null

        dotnet publish src/Snipglass/Snipglass.csproj `
            -c Release `
            -r $rid `
            --self-contained true `
            -p:PublishSingleFile=false `
            -p:PublishReadyToRun=$r2r `
            -p:Version=$cleanVersion `
            -o $pubDir
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet publish failed for $rid with exit code $LASTEXITCODE."
        }

        dotnet vpk pack `
            --packId Snipglass `
            --packTitle Snipglass `
            --packAuthors mole88 `
            --packVersion $cleanVersion `
            --packDir $pubDir `
            --mainExe Snipglass.exe `
            --icon src/Snipglass/Resources/snipglass.ico `
            --channel $rid `
            --runtime $rid `
            --exclude '.*\.(pdb|lib)' `
            --outputDir $relDir
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet vpk pack failed for $rid with exit code $LASTEXITCODE."
        }

        # Skip legacy RELEASES so multi-architecture builds do not overwrite each other.
        Get-ChildItem -LiteralPath $relDir -File |
            Where-Object {
                $name = $_.Name
                $name -ne "RELEASES" -and ($assetPatterns | Where-Object { $name -like $_ })
            } |
            Copy-Item -Destination $OutputRoot -Force
    }

    $sums = Get-ChildItem -LiteralPath $OutputRoot -File |
        Where-Object { $_.Name -ne "SHA256SUMS.txt" } |
        Sort-Object Name |
        ForEach-Object {
            $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            "$hash  $($_.Name)"
        }

    $sumsPath = Join-Path (Resolve-Path -LiteralPath $OutputRoot).Path "SHA256SUMS.txt"
    [System.IO.File]::WriteAllText($sumsPath, ($sums -join "`n") + "`n", (New-Object System.Text.UTF8Encoding($false)))

    Get-ChildItem -LiteralPath $OutputRoot -File |
        Sort-Object Name |
        Select-Object Name, @{ Name = "SizeMB"; Expression = { [Math]::Round($_.Length / 1MB, 2) } } |
        Format-Table -AutoSize
}
finally {
    foreach ($tempDir in @("publish", "releases")) {
        if (Test-Path -LiteralPath $tempDir) {
            Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
    Pop-Location
}
