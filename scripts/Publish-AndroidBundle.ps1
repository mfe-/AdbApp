[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SigningDirectory,
    [Parameter(Mandatory)][string]$KeyAlias,
    [Parameter(Mandatory)][ValidateRange(1, 2100000000)][long]$VersionCode,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidateNotNullOrEmpty()][string]$DisplayVersion
)
$ErrorActionPreference = 'Stop'
$keystore = (Resolve-Path (Join-Path $SigningDirectory 'upload.keystore')).Path
$passwordFile = (Resolve-Path (Join-Path $SigningDirectory 'store-password.txt')).Path
$keyPasswordFile = (Resolve-Path (Join-Path $SigningDirectory 'key-password.txt')).Path
$project = Join-Path $PSScriptRoot '../AdbApp/AdbApp.csproj'

dotnet restore $project -p:TargetFramework=net10.0-android
if ($LASTEXITCODE -ne 0) { throw 'Android publish restore failed.' }

$versionArgs = @("-p:ApplicationVersion=$VersionCode")
if ($DisplayVersion) {
    # MAUI otherwise uses the six-digit date as the .NET assembly major version (max 65534).
    $versionArgs += @("-p:ApplicationDisplayVersion=$DisplayVersion", "-p:AssemblyVersion=1.0.0.0", "-p:FileVersion=1.0.0.0")
}

dotnet publish $project --no-restore -f net10.0-android -c Release `
    -p:AndroidPackageFormats=aab -p:AndroidKeyStore=true `
    "-p:AndroidSigningKeyStore=$keystore" "-p:AndroidSigningKeyAlias=$KeyAlias" `
    "-p:AndroidSigningKeyPass=file:$keyPasswordFile" "-p:AndroidSigningStorePass=file:$passwordFile" `
    @versionArgs -o $OutputDirectory
if ($LASTEXITCODE -ne 0) { throw "Android publish failed with exit code $LASTEXITCODE." }
$bundles = @(Get-ChildItem -LiteralPath $OutputDirectory -Filter '*-Signed.aab')
if ($bundles.Count -ne 1) { throw "Expected one signed AAB, found $($bundles.Count)." }
