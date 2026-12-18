[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Destination,
    [switch]$SkipGoogleCredentials
)
$ErrorActionPreference = 'Stop'

$requiredVariables = @('AZURE_KEYVAULT_NAME', 'ANDROID_KEYSTORE_SECRET_NAME', 'ANDROID_STORE_PASSWORD_SECRET_NAME', 'ANDROID_KEY_PASSWORD_SECRET_NAME')
if (-not $SkipGoogleCredentials) { $requiredVariables += 'GOOGLE_PLAY_CREDENTIALS_SECRET_NAME' }
foreach ($name in $requiredVariables) {
    if (-not [Environment]::GetEnvironmentVariable($name)) { throw "Missing configuration: $name" }
}
New-Item -ItemType Directory -Path $Destination -Force | Out-Null

function Read-VaultSecret([string]$Name) {
    $value = az keyvault secret show --vault-name $env:AZURE_KEYVAULT_NAME --name $Name --query value --output tsv --only-show-errors
    if ($LASTEXITCODE -ne 0 -or -not $value) { throw "Could not retrieve Key Vault secret $Name." }
    return ($value -join "`n")
}

$keystore = Read-VaultSecret $env:ANDROID_KEYSTORE_SECRET_NAME
[IO.File]::WriteAllBytes((Join-Path $Destination 'upload.keystore'), [Convert]::FromBase64String($keystore))
function Save-Password([string]$SecretName, [string]$FileName) {
    $password = Read-VaultSecret $SecretName
    if ($env:GITHUB_ACTIONS -eq 'true') {
        Write-Host "::add-mask::$($password.Replace('%', '%25').Replace("`r", '%0D').Replace("`n", '%0A'))"
    }
    [IO.File]::WriteAllText((Join-Path $Destination $FileName), $password, [Text.UTF8Encoding]::new($false))
}
Save-Password $env:ANDROID_STORE_PASSWORD_SECRET_NAME 'store-password.txt'
Save-Password $env:ANDROID_KEY_PASSWORD_SECRET_NAME 'key-password.txt'

# Download directly to disk, keeping the JSON private key out of workflow outputs.
if ($SkipGoogleCredentials) { return }
az keyvault secret download --vault-name $env:AZURE_KEYVAULT_NAME --name $env:GOOGLE_PLAY_CREDENTIALS_SECRET_NAME `
    --file (Join-Path $Destination 'google-play-service-account.json') --encoding utf-8 --output none --only-show-errors
if ($LASTEXITCODE -ne 0) { throw 'Could not retrieve Google Play service account credentials.' }
