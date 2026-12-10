# make-apk.ps1 <SourceApk> <AssetDir> <OutApk>
# Copies the APK and replaces every top-level asset that exists in <AssetDir>
# (aliud.png, misc.mp4, misc.png, extra.mp4, extra.png, dark_op_movie.mp4) as a stored (uncompressed) entry.
param([string]$SourceApk, [string]$AssetDir, [string]$OutApk)
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$names = 'aliud.png', 'misc.mp4', 'misc.png', 'extra.mp4', 'extra.png', 'dark_op_movie.mp4'
$tmp = "$OutApk.tmp"
Copy-Item $SourceApk $tmp -Force
$z = [IO.Compression.ZipFile]::Open($tmp, 'Update')
try {
  foreach ($n in $names) {
    $src = Join-Path $AssetDir $n
    if (-not (Test-Path $src)) { continue }
    $old = $z.GetEntry("assets/$n")
    if ($old) { $old.Delete() }
    $e = $z.CreateEntry("assets/$n", [IO.Compression.CompressionLevel]::NoCompression)
    $out = $e.Open(); $in = [IO.File]::OpenRead($src)
    $in.CopyTo($out); $in.Dispose(); $out.Dispose()
    Write-Host "replaced assets/$n ($((Get-Item $src).Length) bytes)"
  }
} finally { $z.Dispose() }
Move-Item $tmp $OutApk -Force
