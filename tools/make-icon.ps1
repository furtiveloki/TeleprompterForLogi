# Draws the plugin icon: lines of text on a screen, brightest where you read, and a scroll arrow.
# Run from the repo root (Windows only): pwsh tools/make-icon.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$path = Join-Path $PSScriptRoot '..\src\package\metadata\Icon256x256.png'

function New-RoundedRectangle([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $shape = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $shape.AddArc($x, $y, 2 * $r, 2 * $r, 180, 90)
    $shape.AddArc($x + $w - 2 * $r, $y, 2 * $r, 2 * $r, 270, 90)
    $shape.AddArc($x + $w - 2 * $r, $y + $h - 2 * $r, 2 * $r, 2 * $r, 0, 90)
    $shape.AddArc($x, $y + $h - 2 * $r, 2 * $r, 2 * $r, 90, 90)
    $shape.CloseFigure()
    return $shape
}

$bitmap = [System.Drawing.Bitmap]::new(256, 256)
$canvas = [System.Drawing.Graphics]::FromImage($bitmap)
try {
    $canvas.SmoothingMode = 'AntiAlias'
    $canvas.FillPath([System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 16, 24, 32)), (New-RoundedRectangle 8 8 240 240 40))
    $lines = @(@(52, 100, 70), @(84, 120, 140), @(116, 108, 255), @(148, 124, 140), @(180, 84, 70))
    foreach ($line in $lines) {
        $brush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb($line[2], 255, 255, 255))
        $canvas.FillPath($brush, (New-RoundedRectangle 40 $line[0] $line[1] 20 10))
    }
    $pen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255, 0, 200, 170), 16)
    $pen.StartCap = $pen.EndCap = $pen.LineJoin = 'Round'
    $canvas.DrawLine($pen, 200, 64, 200, 188)
    $canvas.DrawLines($pen, [System.Drawing.PointF[]]@([System.Drawing.PointF]::new(176, 164), [System.Drawing.PointF]::new(200, 190), [System.Drawing.PointF]::new(224, 164)))
    $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
}
finally { $canvas.Dispose(); $bitmap.Dispose() }
