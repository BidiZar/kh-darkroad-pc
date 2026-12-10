# Builds the publishable repository in ..\Repo from the working project.
# Contains only our own work: launcher, tools, scripts, patched font (OFL) and the German texts.
# Leaves out everything that belongs to the game: APK, OBBs, extracted data, the English/Japanese
# original texts (the "en" fields) and game artwork (launcher banner and icon).
param([string]$Out = "$PSScriptRoot\..\Repo")
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\.."
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = Resolve-Path $Out

# clean everything except .git and the hand-written files kept at repo level
Get-ChildItem $Out -Force | ? { $_.Name -notin '.git', 'README.md', '.gitignore', 'LICENSE', 'NOTICE.md' } | Remove-Item -Recurse -Force

function Copy-Src($rel, $patterns) {
    $src = Join-Path $root $rel; $dst = Join-Path $Out $rel
    New-Item -ItemType Directory -Force $dst | Out-Null
    foreach ($p in $patterns) { Get-ChildItem $src -Filter $p -File | Copy-Item -Destination $dst }
}
Copy-Src 'Tools\Launcher' '*.cs', '*.csproj', 'launcher.ico'
Copy-Src 'Tools\Launcher\Data' '*.txt'
Copy-Src 'Tools\Installer' '*.iss', '*.ps1', '*.txt'
Copy-Src 'Tools\Installer\assets' '*.bmp', '*.ico'
Copy-Src 'Tools\BgadTool' '*.cs', '*.csproj'
Copy-Src 'Tools\ArmDis'   '*.cs', '*.csproj'
Copy-Src 'Tools'          'make-apk.ps1', 'uxdrama-ascii.ps1', 'make-repo.ps1', 'make-release.ps1'
Copy-Src 'Tools\Fonts'    'MPLUSRounded1c-Medium-khmetrics.ttf', 'OFL.txt'

# German texts: keep id + de only
$utf8 = New-Object Text.UTF8Encoding $false
$n = 0
Get-ChildItem "$root\Translation" -Recurse -Filter *.json | % {
    $rel = $_.FullName.Substring($root.Path.Length + 1)
    $dst = Join-Path $Out $rel
    New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
    $items = Get-Content $_.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
    $slim = @($items | % { [ordered]@{ id = $_.id; de = $_.de } })
    [IO.File]::WriteAllText($dst, (ConvertTo-Json -InputObject $slim -Depth 3), $utf8)
    $n += $slim.Count
}
Copy-Item "$root\Translation\GLOSSAR.md" "$Out\Translation\"
"repo built: $Out  ($n text entries)"
