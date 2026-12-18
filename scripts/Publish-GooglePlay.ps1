# Requires PowerShell 7 (.NET RSA.ImportFromPem).
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$BundlePath,
    [Parameter(Mandatory)][string]$ServiceAccountPath,
    [Parameter(Mandatory)][ValidateRange(1, 2100000000)][long]$ExpectedVersionCode
)
$ErrorActionPreference = 'Stop'
$BundlePath = (Resolve-Path -LiteralPath $BundlePath).Path
$account = Get-Content -LiteralPath $ServiceAccountPath -Raw | ConvertFrom-Json
if ($account.type -ne 'service_account' -or -not $account.client_email -or -not $account.private_key) {
    throw 'Expected a Google service account JSON key.'
}
function ConvertTo-Base64Url([byte[]]$Bytes) {
    [Convert]::ToBase64String($Bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}
function Encode-Json($Value) {
    ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes(($Value | ConvertTo-Json -Compress)))
}
$now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$header = Encode-Json @{ alg = 'RS256'; typ = 'JWT' }
$claims = Encode-Json @{
    iss = $account.client_email
    scope = 'https://www.googleapis.com/auth/androidpublisher'
    aud = 'https://oauth2.googleapis.com/token'
    iat = $now
    exp = $now + 3600
}
$unsigned = "$header.$claims"
$rsa = [Security.Cryptography.RSA]::Create()
try {
    $rsa.ImportFromPem($account.private_key)
    $signature = $rsa.SignData([Text.Encoding]::UTF8.GetBytes($unsigned), [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
} finally { $rsa.Dispose() }
$token = Invoke-RestMethod -Uri 'https://oauth2.googleapis.com/token' -Method Post -Body @{
    grant_type = 'urn:ietf:params:oauth:grant-type:jwt-bearer'
    assertion = "$unsigned.$(ConvertTo-Base64Url $signature)"
}
if ($env:GITHUB_ACTIONS -eq 'true') { Write-Host "::add-mask::$($token.access_token)" }
$headers = @{ Authorization = "Bearer $($token.access_token)" }
$base = "https://androidpublisher.googleapis.com/androidpublisher/v3/applications/get.the.solution.AdbApp/edits"
$edit = Invoke-RestMethod -Uri $base -Method Post -Headers $headers -ContentType 'application/json' -Body '{}'
$committed = $false
try {
    # Serialized jobs can still arrive out of order when an older run is retried.
    $trackList = Invoke-RestMethod -Uri "$base/$($edit.id)/tracks" -Method Get -Headers $headers
    $highest = ($trackList.tracks.releases.versionCodes | ForEach-Object { [long]$_ } | Measure-Object -Maximum).Maximum
    if ($ExpectedVersionCode -le $highest) {
        throw "Version code $ExpectedVersionCode does not exceed existing track code $highest."
    }
    $uploadUri = "https://androidpublisher.googleapis.com/upload/androidpublisher/v3/applications/get.the.solution.AdbApp/edits/$($edit.id)/bundles?uploadType=media"
    $bundle = Invoke-RestMethod -Uri $uploadUri -Method Post -Headers $headers -ContentType 'application/octet-stream' -InFile $BundlePath -TimeoutSec 600
    if (-not $bundle.versionCode) { throw 'Google Play did not return an uploaded version code.' }
    if ([long]$bundle.versionCode -ne $ExpectedVersionCode) {
        throw "Uploaded code $($bundle.versionCode) differs from expected code $ExpectedVersionCode."
    }
    $release = @{ track = 'internal'; releases = @(@{
        name = "Internal $($bundle.versionCode)"
        versionCodes = @([string]$bundle.versionCode)
        status = 'completed'
    }) } | ConvertTo-Json -Depth 6 -Compress
    Invoke-RestMethod -Uri "$base/$($edit.id)/tracks/internal" -Method Put -Headers $headers -ContentType 'application/json' -Body $release | Out-Null
    Invoke-RestMethod -Uri "$base/$($edit.id):commit" -Method Post -Headers $headers -ContentType 'application/json' -Body '{}' | Out-Null
    $committed = $true
    Write-Host "Released version $($bundle.versionCode) to Google Play internal testing."
} finally {
    if (-not $committed) {
        try { Invoke-RestMethod -Uri "$base/$($edit.id)" -Method Delete -Headers $headers | Out-Null }
        catch { Write-Warning 'Could not discard the unfinished Play edit; it will expire automatically.' }
    }
}
