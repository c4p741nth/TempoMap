# Offline CI checks. Run with pwsh tools/release/test-version.ps1.
$ErrorActionPreference = 'Stop'
$calculate = Join-Path $PSScriptRoot '..' 'bump-version.ps1'
$midnight = [datetimeoffset]::new(2026, 1, 1, 17, 0, 0, [timespan]::Zero)
$sha = 'a' * 40
$tag = @{ tag = 'v20260102.0'; sha = 'b' * 40 }
$draft = @{ tag = 'v20260102.1'; sha = 'c' * 40 }

function Assert-Version($Build, $Info, $Version, $Tag) {
    if ($Build.Info -cne $Info -or $Build.Version -cne $Version -or $Build.Tag -cne $Tag) {
        throw "Expected $Info / $Version / $Tag, got $Build"
    }
}

$before = & $calculate -At $midnight.AddSeconds(-1)
Assert-Version $before '20260101.0' '2026.1.1.0' 'v20260101.0'
$next = & $calculate -At $midnight -Known @($tag, $draft, $tag) -Commit $sha
Assert-Version $next '20260102.2' '2026.1.2.2' 'v20260102.2'
Assert-Version (& $calculate -Info $next.Info) '20260102.2' '2026.1.2.2' 'v20260102.2'
Assert-Version (& $calculate -At $midnight -Known @($draft)) '20260102.0' '2026.1.2.0' 'v20260102.0'
foreach ($existing in $tag, $draft) {
    $rerun = & $calculate -At $midnight.AddDays(1) -Known @($existing) -Commit $existing.sha
    if ($null -ne $rerun) { throw 'A rerun allocated another release.' }
}

$preview = & $calculate -At $midnight -PullRequest 70000
Assert-Version $preview '20260102-preview.70000' '2026.1.2.0' 'v20260102-preview.70000'
Assert-Version (& $calculate -Info $preview.Info) $preview.Info $preview.Version $preview.Tag
Assert-Version (& $calculate -Info dev) 'dev' '0.0.0' 'dev'
foreach ($bad in '20260229.0', '20260102.01', '20260102.65535', '20260102-preview.0', '../unexpected') {
    try { & $calculate -Info $bad } catch { continue }
    throw "Accepted invalid version '$bad'."
}
try { & $calculate -Known @(@{ tag = 'v20260102.0' }) } catch {
    Write-Host 'Release version checks passed.'
    return
}
throw 'Accepted incomplete release data.'
