$ErrorActionPreference = 'Stop'
function Get-Observations($Name) {
    $project = Join-Path $PSScriptRoot "../HarmonyAot.$Name.Smoke/HarmonyAot.$Name.Smoke.csproj"
    $rows = [System.Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $api = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    dotnet run --project $project | ForEach-Object {
        if ($_ -cmatch '^PARITY ([^=]+)=(.*)$') {
            $rows.Add($Matches[1], $Matches[2])
        } elseif ($_ -cmatch '^API ([A-Za-z0-9+/=]+)$') {
            $signature = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($Matches[1]))
            if (!$api.Add($signature)) { throw "Duplicate API signature: $signature" }
        } else { Write-Host $_ }
    }
    if ($LASTEXITCODE -ne 0 -or !$rows.Count -or !$api.Count) { throw "$Name failed or emitted incomplete observations" }
    return @{ Rows = $rows; Api = $api }
}
$original = Get-Observations Runtime
$woven = Get-Observations CodeGen
Write-Host 'Behavioral comparison:'
$differences = 0
$caseNames = [System.Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
foreach ($case in $original.Rows.Keys) { [void]$caseNames.Add($case) }
foreach ($case in $woven.Rows.Keys) { [void]$caseNames.Add($case) }
foreach ($case in $caseNames) {
    Write-Host "$case Harmony=$($original.Rows[$case]) AOT=$($woven.Rows[$case])"
    if (!$original.Rows.ContainsKey($case) -or !$woven.Rows.ContainsKey($case) -or $original.Rows[$case] -cne $woven.Rows[$case]) { $differences++ }
}
Write-Host 'API signature residuals (informational, not behavioral failures):'
$originalOnly = @($original.Api | Where-Object { !$woven.Api.Contains($_) } | Sort-Object)
$wovenOnly = @($woven.Api | Where-Object { !$original.Api.Contains($_) } | Sort-Object)
foreach ($signature in $originalOnly) { Write-Host "  Harmony only: $signature" }
foreach ($signature in $wovenOnly) { Write-Host "  AOT only: $signature" }
Write-Host "API residuals: Harmony only=$($originalOnly.Count), AOT only=$($wovenOnly.Count)"
if ($differences) { throw "$differences behavioral parity differences" }
