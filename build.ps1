# Builds MemoAlarm.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Add-Type -AssemblyName System.Drawing

# --- app icon (yellow note + red alarm dot), PNG entries in one .ico ---
function New-IconPng([int]$s) {
    $b = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $u = $s / 32.0
    $r = 5 * $u; $d = $r * 2; $x = 1 * $u; $y = 3 * $u; $w = 28 * $u
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $w - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $w - $d, $d, $d, 90, 90); $p.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 212, 0))), $p)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(29, 29, 31)), ([Math]::Max(1.4, 2.6 * $u))
    $g.DrawLine($pen, 7 * $u, 13 * $u, 22 * $u, 13 * $u); $g.DrawLine($pen, 7 * $u, 19 * $u, 22 * $u, 19 * $u)
    if ($s -ge 24) { $g.DrawLine($pen, 7 * $u, 25 * $u, 16 * $u, 25 * $u) }
    $g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 74, 28))), 20 * $u, 0, 12 * $u, 12 * $u)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $b.Dispose()
    return ,$ms.ToArray()
}
$sizes = @(16, 24, 32, 48, 256)
$pngs = @(); foreach ($s in $sizes) { $pngs += ,(New-IconPng $s) }
$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $out
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $data = $pngs[$i]
    $bw.Write([byte]($s % 256)); $bw.Write([byte]($s % 256)); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$data.Length); $bw.Write([uint32]$offset)
    $offset += $data.Length
}
foreach ($data in $pngs) { $bw.Write([byte[]]$data) }
$bw.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $root 'src\app.ico'), $out.ToArray())

# --- compile ---
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$src = (Get-ChildItem (Join-Path $root 'src\*.cs')).FullName
& $csc /nologo /target:winexe /codepage:65001 /optimize+ /warn:4 "/out:$(Join-Path $root 'MemoAlarm.exe')" "/win32icon:$(Join-Path $root 'src\app.ico')" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll $src
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit $LASTEXITCODE). If MemoAlarm.exe is running, quit it from the tray icon first." }
Write-Host "Built $(Join-Path $root 'MemoAlarm.exe')"
