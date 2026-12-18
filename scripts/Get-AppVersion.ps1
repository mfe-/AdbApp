[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateRange(1, 20999999)][long]$BuildId,
    [Parameter(Mandatory)][ValidateRange(1, 99)][int]$Attempt,
    [ValidateRange(0, 2100000000)][long]$BaseOffset = 0
)
# Reserve two decimal digits for retries of each build.
$code = $BaseOffset + $BuildId * 100 + $Attempt
if ($code -gt 2100000000) { throw "Version code $code exceeds Google Play's limit." }
$date = [DateTime]::UtcNow.ToString('yyMMdd', [Globalization.CultureInfo]::InvariantCulture)
[pscustomobject]@{
    VersionCode = $code
    DisplayVersion = "$date.$BuildId.$Attempt"
}
