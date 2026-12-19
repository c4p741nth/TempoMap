<#
.SYNOPSIS
  Calculate TempoMap build metadata without editing the project or contacting GitHub.
.DESCRIPTION
  With no arguments, preview the first version of the Bangkok day. The release workflow
  supplies the complete tag and release inventory, including drafts, and the main SHA.
  -Info validates an existing version for packaging. -PullRequest creates a preview.
#>
[CmdletBinding(DefaultParameterSetName = 'Release')]
param(
    [Parameter(ParameterSetName = 'Release')]
    [object[]] $Known = @(),
    [Parameter(ParameterSetName = 'Release')]
    [ValidatePattern('^[0-9a-f]{40}$')]
    [string] $Commit,
    [Parameter(ParameterSetName = 'Preview', Mandatory)]
    [ValidateRange(1, 2147483647)]
    [int] $PullRequest,
    [Parameter(ParameterSetName = 'Package', Mandatory)]
    [string] $Info,
    [Parameter(ParameterSetName = 'Release')]
    [Parameter(ParameterSetName = 'Preview')]
    [datetimeoffset] $At = [datetimeoffset]::UtcNow
)

$ErrorActionPreference = 'Stop'
$culture = [cultureinfo]::InvariantCulture
$day = $At.ToOffset([timespan]::FromHours(7)).ToString('yyyyMMdd', $culture)
if ($PSCmdlet.ParameterSetName -eq 'Release') {
    $taken = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($item in $Known) {
        if (-not $item.tag -or -not $item.sha) { throw 'Incomplete tag or release data.' }
        if ($item.tag -notmatch '^v[0-9]{8}\.[0-9]+$') { continue }
        if ($Commit -and $item.sha -eq $Commit) {
            Write-Host "Commit $Commit already has $($item.tag). Check Releases for a draft and its assets."
            return
        }
        [void]$taken.Add($item.tag)
    }
    # AssemblyVersion components may be at most 65534.
    for ($n = 0; $n -le 65534; $n++) {
        $Info = $day + '.' + $n.ToString($culture)
        if (-not $taken.Contains("v$Info")) { break }
    }
    if ($n -gt 65534) { throw "No build number left for $day." }
} elseif ($PSCmdlet.ParameterSetName -eq 'Preview') {
    $Info = $day + '-preview.' + $PullRequest.ToString($culture)
}

if ($Info -ceq 'dev') {
    $version = '0.0.0'
    $tag = 'dev'
} else {
    if ($Info -cnotmatch '\A([0-9]{8})(?:\.(0|[1-9][0-9]*)|-preview\.[1-9][0-9]*)\z') {
        throw "Invalid TempoMap version '$Info'."
    }
    $date = [datetime]::ParseExact($Matches[1], 'yyyyMMdd', $culture)
    $revision = [int]$Matches[2]  # Preview numbers can exceed the assembly revision limit.
    if ($revision -gt 65534) { throw "Invalid revision in '$Info'." }
    $version = $date.ToString('yyyy.M.d', $culture) + '.' + $revision.ToString($culture)
    $tag = "v$Info"
}
[pscustomobject]@{ Info = $Info; Version = $version; Tag = $tag }
