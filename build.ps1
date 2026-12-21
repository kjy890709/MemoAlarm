# Builds MemoAlarm.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1 [-Out path\to\file.exe]
param([string]$Out = '')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Add-Type -AssemblyName System.Drawing

# --- app icon (violet-to-sky gradient note + white lines + sparkle), PNG entries in one .ico ---
function New-IconPng([int]$s) {
    $b = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $u = $s / 32.0
    $r = 8 * $u; $d = $r * 2; $x = 1 * $u; $y = 1 * $u; $w = 30 * $u
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $w - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $w - $d, $d, $d, 90, 90); $p.CloseFigure()
    $rect = New-Object System.Drawing.RectangleF $x, $y, $w, $w
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(142, 124, 255)), ([System.Drawing.Color]::FromArgb(106, 168, 255)), 45.0
    $g.FillPath($grad, $p)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([Math]::Max(1.4, 2.6 * $u))
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    $g.DrawLine($pen, 8 * $u, 13 * $u, 18 * $u, 13 * $u); $g.DrawLine($pen, 8 * $u, 19 * $u, 22 * $u, 19 * $u)
    if ($s -ge 24) { $g.DrawLine($pen, 8 * $u, 25 * $u, 15 * $u, 25 * $u) }
    # sparkle
    $cx = 23.5 * $u; $cy = 9 * $u; $sr = 5.5 * $u; $k = $sr * 0.28
    $sp = New-Object System.Drawing.Drawing2D.GraphicsPath
    $sp.AddBezier($cx, $cy - $sr, $cx + $k * 0.3, $cy - $k, $cx + $k, $cy - $k * 0.3, $cx + $sr, $cy)
    $sp.AddBezier($cx + $sr, $cy, $cx + $k, $cy + $k * 0.3, $cx + $k * 0.3, $cy + $k, $cx, $cy + $sr)
    $sp.AddBezier($cx, $cy + $sr, $cx - $k * 0.3, $cy + $k, $cx - $k, $cy + $k * 0.3, $cx - $sr, $cy)
    $sp.AddBezier($cx - $sr, $cy, $cx - $k, $cy - $k * 0.3, $cx - $k * 0.3, $cy - $k, $cx, $cy - $sr)
    $g.FillPath([System.Drawing.Brushes]::White, $sp)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $b.Dispose()
    return ,$ms.ToArray()
}
$sizes = @(16, 24, 32, 48, 256)
$pngs = @(); foreach ($s in $sizes) { $pngs += ,(New-IconPng $s) }
$icoStream = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $icoStream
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
[System.IO.File]::WriteAllBytes((Join-Path $root 'src\app.ico'), $icoStream.ToArray())

# --- compile ---
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not $Out) { $Out = Join-Path $root 'MemoAlarm.exe' }
$src = (Get-ChildItem (Join-Path $root 'src\*.cs')).FullName
& $csc /nologo /target:winexe /codepage:65001 /optimize+ /warn:4 "/out:$Out" "/win32icon:$(Join-Path $root 'src\app.ico')" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll $src
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit $LASTEXITCODE). If MemoAlarm.exe is running, quit it from the tray icon first." }
Write-Host "Built $Out"
