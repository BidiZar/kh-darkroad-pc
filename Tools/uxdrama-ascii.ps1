# The KHUX cutscene text renderer drops umlauts (engine-side filter, independent of the font).
# This rewrites umlauts in the UX cutscene texts only (drama ids not starting with 2100/2130/2140 = Dark Road)
# as ae/oe/ue/ss. Run after tr-build. Writes into the given Content folder (default: Native\build\de-overrides).
param([string]$Content = "$PSScriptRoot\..\Native\build\de-overrides")
$pairs = @(@(0xE4,'ae'),@(0xF6,'oe'),@(0xFC,'ue'),@(0xC4,'Ae'),@(0xD6,'Oe'),@(0xDC,'Ue'),@(0xDF,'ss'),@(0x1E9E,'SS'))
$enc = New-Object Text.UTF8Encoding $false
$n = 0
foreach ($d in 'main','patch') {
    $dir = Join-Path $Content "$d\text\drama"
    if (-not (Test-Path $dir)) { continue }
    Get-ChildItem $dir -File | Where-Object { $_.Name -notmatch '^(2130|2140|2100)' } | ForEach-Object {
        $t = [IO.File]::ReadAllText($_.FullName, $enc); $u = $t
        foreach ($p in $pairs) { $u = $u.Replace([string][char]$p[0], $p[1]) }
        if ($u -ne $t) {
            # write a new file instead of in place, so hardlinked copies elsewhere are not changed
            $tmp = "$($_.FullName).tmp"; [IO.File]::WriteAllText($tmp, $u, $enc)
            Remove-Item $_.FullName -Force; Rename-Item $tmp $_.Name; $n++
        }
    }
}
"UX cutscene texts rewritten: $n"
