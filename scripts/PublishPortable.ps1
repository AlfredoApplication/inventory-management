param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot "..\artifacts\portable")
)
$ErrorActionPreference = "Stop"

$repo = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$project = Join-Path $repo "LoginAppFramework\LoginAppFramework.csproj"
$dest = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $dest -Force | Out-Null

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("inventory-publish-" + [Guid]::NewGuid().ToString("N"))
$publish = Join-Path $work "publish"
$stage = Join-Path $work "portable"
$oldExtract = $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR

try {
    New-Item -ItemType Directory -Path $publish, $stage -Force | Out-Null
    dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishProfile=PortableProfile -o $publish
    if ($LASTEXITCODE -ne 0) { throw "Portable publish failed." }

    $exe = Join-Path $publish "LoginAppFramework.exe"
    if (-not (Test-Path -LiteralPath $exe)) { throw "Portable executable not found." }

    # The check intentionally uses only the EXE in a fresh directory.
    # Any forgotten adjacent DLL, runtime or resource will fail the check.
    Copy-Item -LiteralPath $exe -Destination $stage
    $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = Join-Path $work "bundle-extraction"
    $isolatedExe = Join-Path $stage "LoginAppFramework.exe"
    $process = Start-Process -FilePath $isolatedExe -ArgumentList "--verify-ui" -WorkingDirectory $stage -PassThru
    if (-not $process.WaitForExit(120000)) {
        $process.Kill()
        throw "Portable executable resource verification timed out."
    }
    if ($process.ExitCode -ne 0) { throw "Portable executable resource verification failed (exit code $($process.ExitCode))." }

    Copy-Item -LiteralPath (Join-Path $repo "LoginAppFramework\Fonts\OFL.txt") -Destination (Join-Path $stage "NotoSans-OFL.txt")
    Copy-Item -LiteralPath (Join-Path $repo "LoginAppFramework\Icons\MaterialDesign-LICENSE.txt") -Destination $stage
    Copy-Item -LiteralPath (Join-Path $repo "LoginAppFramework\Icons\MahApps-IconPacks-LICENSE.txt") -Destination $stage
    $instructions = @"
Inventory Management - Windows x64
Extract this archive and start LoginAppFramework.exe.
No .NET runtime, icon pack or font installation is needed.
First start may extract the bundled runtime into the current user's temporary directory.
A valid database connection and application account are still required.
"@
    Set-Content -LiteralPath (Join-Path $stage "START-HERE.txt") -Value $instructions -Encoding utf8

    $zip = Join-Path $dest "InventoryManagement-win-x64-portable.zip"
    Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip -Force
    Write-Host "Verified portable package: $zip"
}
finally {
    $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = $oldExtract
    if (Test-Path -LiteralPath $work) {
        Remove-Item -LiteralPath $work -Recurse -Force
    }
}
