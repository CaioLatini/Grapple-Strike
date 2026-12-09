# Draws the Grapple Strike logo (original artwork, custom letters, no third-party font) and saves the PNGs used by the game.
# Run from the project folder:  powershell -ExecutionPolicy Bypass -File Tools\make-logo.ps1
# To use your own logo instead, just replace the PNGs in Assets\Resources\Branding (and Assets\Branding\icon.png).
Add-Type -AssemblyName System.Drawing
$root = Split-Path (Split-Path $MyInvocation.MyCommand.Path)
$out = Join-Path $root 'Assets\Resources\Branding'
$iconDir = Join-Path $root 'Assets\Branding'
New-Item -ItemType Directory -Force $out, $iconDir | Out-Null

$SS = 3 # supersampling
$white = [Drawing.Color]::FromArgb(255, 245, 247, 250)
$orange = [Drawing.Color]::FromArgb(255, 255, 122, 26)
$dark = [Drawing.Color]::FromArgb(255, 13, 15, 20)

function New-Canvas([int]$w, [int]$h) {
    $b = New-Object Drawing.Bitmap ($w * $SS), ($h * $SS), ([Drawing.Imaging.PixelFormat]::Format32bppPArgb)
    $g = [Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $g.ScaleTransform($SS, $SS)
    return @{ bmp = $b; g = $g; w = $w; h = $h }
}

function Save-Canvas($c, [string]$path) {
    $c.g.Dispose()
    $r = New-Object Drawing.Bitmap $c.w, $c.h, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($r)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingMode = 'SourceCopy'
    $g.DrawImage($c.bmp, 0, 0, $c.w, $c.h)
    $g.Dispose(); $c.bmp.Dispose()
    $r.Save($path, [Drawing.Imaging.ImageFormat]::Png); $r.Dispose()
    "saved $path ($($c.w)x$($c.h))"
}

function Pt([double]$x, [double]$y) { New-Object Drawing.PointF ([single]$x), ([single]$y) }

# ---------------------------------------------------------------- emblem (1024 x 1024, center 512,512)

# Crosshair ring: four arcs with the gaps on the diagonals (the hook flies out of one, the rope comes in through the other).
function Add-Ring($g) {
    $g.TranslateTransform(512, 512)
    $R = 392; $gap = 32
    foreach ($pass in 0, 1) {
        $col = $orange; $grow = 0
        if ($pass -eq 0) { $col = $dark; $grow = 22 }
        $pen = New-Object Drawing.Pen $col, (58 + $grow)
        $tick = New-Object Drawing.Pen $col, (46 + $grow)
        $extra = $grow / 2 / $R * 57.2958
        foreach ($a in 0, 90, 180, 270) {
            $g.DrawArc($pen, -$R, -$R, 2 * $R, 2 * $R, [single]($a - 45 + $gap / 2 - $extra), [single](90 - $gap + 2 * $extra))
            $x = [Math]::Cos($a * [Math]::PI / 180); $y = [Math]::Sin($a * [Math]::PI / 180)
            $in = 286 - $grow / 2
            $g.DrawLine($tick, (Pt ($x * $R) ($y * $R)), (Pt ($x * $in) ($y * $in)))
        }
        $pen.Dispose(); $tick.Dispose()
    }
    $g.TranslateTransform(-512, -512)
}

# Grappling hook, drawn pointing up and rotated 45 degrees (it flies to the upper right).
function Add-Hook($g, [bool]$rope) {
    $state = $g.Save()
    $g.TranslateTransform(512, 512)
    $g.RotateTransform(45)

    $hook = New-Object Drawing.Drawing2D.GraphicsPath
    $hook.FillMode = 'Winding'
    $hook.AddPolygon([Drawing.PointF[]]@((Pt 0 -345), (Pt 46 -215), (Pt 27 -190), (Pt 27 165), (Pt -27 165), (Pt -27 -190), (Pt -46 -215)))
    foreach ($s in 1, -1) {
        $f = New-Object Drawing.Drawing2D.GraphicsPath
        $f.AddBezier((Pt (10 * $s) -232), (Pt (130 * $s) -232), (Pt (236 * $s) -120), (Pt (232 * $s) 72))
        $f.AddLine((Pt (232 * $s) 72), (Pt (150 * $s) -22))
        $f.AddLine((Pt (150 * $s) -22), (Pt (183 * $s) -28))
        $f.AddBezier((Pt (183 * $s) -28), (Pt (172 * $s) -110), (Pt (110 * $s) -160), (Pt (10 * $s) -160))
        $f.CloseFigure()
        if ($s -lt 0) { $f.Reverse() }
        $hook.AddPath($f, $false)
    }

    if ($rope) {
        $p = New-Object Drawing.Pen $dark, 52
        $g.DrawLine($p, (Pt 0 190), (Pt 0 500)); $p.Dispose()
        $p = New-Object Drawing.Pen $white, 26
        $g.DrawLine($p, (Pt 0 190), (Pt 0 490)); $p.Dispose()
    }
    # eye where the rope is tied
    $b = New-Object Drawing.SolidBrush $dark
    $g.FillEllipse($b, -68, 118, 136, 136); $b.Dispose()
    $p = New-Object Drawing.Pen $dark, 26
    $p.LineJoin = 'Miter'
    $g.DrawPath($p, $hook); $p.Dispose()
    $p = New-Object Drawing.Pen $white, 32
    $g.DrawEllipse($p, -38, 148, 76, 76); $p.Dispose()
    $b = New-Object Drawing.SolidBrush $white
    $g.FillPath($b, $hook); $b.Dispose()
    $g.Restore($state)
}

$c = New-Canvas 1024 1024; Add-Ring $c.g; Save-Canvas $c "$out\emblem_ring.png"
$c = New-Canvas 1024 1024; Add-Hook $c.g $true; Save-Canvas $c "$out\emblem_hook.png"

# ---------------------------------------------------------------- icon (dark rounded tile + emblem)

$c = New-Canvas 1024 1024
$tile = New-Object Drawing.Drawing2D.GraphicsPath
$d = 360
$tile.AddArc(8, 8, $d, $d, 180, 90); $tile.AddArc(1016 - $d, 8, $d, $d, 270, 90)
$tile.AddArc(1016 - $d, 1016 - $d, $d, $d, 0, 90); $tile.AddArc(8, 1016 - $d, $d, $d, 90, 90); $tile.CloseFigure()
$grad = New-Object Drawing.Drawing2D.LinearGradientBrush (Pt 0 0), (Pt 0 1024), ([Drawing.Color]::FromArgb(255, 44, 50, 66)), $dark
$c.g.FillPath($grad, $tile)
$st = $c.g.Save()
$c.g.TranslateTransform(512, 512); $c.g.ScaleTransform(0.98, 0.98); $c.g.TranslateTransform(-512, -512)
Add-Ring $c.g; Add-Hook $c.g $true
$c.g.Restore($st)
Save-Canvas $c "$iconDir\icon.png"

# ---------------------------------------------------------------- letters: center lines of each stroke, 82 wide x 120 tall

$stroke = 27
$letters = @{
    'A' = @{ w = 82; s = @(@(0,133, 0,26, 26,0, 56,0, 82,26, 82,133), @(0,80, 82,80)) }
    'E' = @{ w = 72; s = @(@(78,0, 0,0, 0,120, 78,120), @(0,60, 66,60)) }
    'G' = @{ w = 82; s = @(, @(88,0, 18,0, 0,18, 0,102, 18,120, 64,120, 82,102, 82,62, 42,62)) }
    'I' = @{ w = 0;  s = @(, @(0,-13.5, 0,133.5)) }
    'K' = @{ w = 80; s = @(@(0,-13.5, 0,133.5), @(82,-13.5, 20,60, 82,133.5)) }
    'L' = @{ w = 70; s = @(, @(0,-13.5, 0,120, 76,120)) }
    'P' = @{ w = 82; s = @(, @(0,133.5, 0,0, 64,0, 82,18, 82,56, 64,74, 0,74)) }
    'R' = @{ w = 82; s = @(@(0,133.5, 0,0, 64,0, 82,18, 82,50, 64,68, 0,68), @(38,68, 80,133.5)) }
    'S' = @{ w = 82; s = @(, @(88,0, 18,0, 0,18, 0,44, 16,60, 66,60, 82,76, 82,102, 64,120, -6,120)) }
    'T' = @{ w = 84; s = @(@(-13.5,0, 97.5,0), @(42,0, 42,133.5)) }
}

# Saves a word as a PNG cropped to a fixed height (256 px). 'parts' = text + color, drawn one after the other.
function Save-Word([string]$file, [object[]]$parts) {
    $k = 1.32; $shear = -0.16; $pad = 40; $space = 22
    $width = 0.0
    foreach ($p in $parts) { foreach ($ch in $p[0].ToCharArray()) { if ($ch -eq ' ') { $width += 52 } else { $width += $letters["$ch"].w + $stroke + $space } } }
    $w = [int][Math]::Ceiling(($width - $space + 147 * [Math]::Abs($shear)) * $k + 2 * $pad)
    $c = New-Canvas $w 256
    foreach ($pass in 0, 1) {
        $state = $c.g.Save()
        $m = New-Object Drawing.Drawing2D.Matrix ([single]$k), 0, ([single]($shear * $k)), ([single]$k), ([single]($pad + (13.5 + 133.5 * [Math]::Abs($shear)) * $k)), ([single](128 - 60 * $k))
        $c.g.MultiplyTransform($m)
        $edge = 13.5 + 7 * (1 - $pass) # slanted strokes (K, R) are trimmed to the height of the other letters
        $c.g.SetClip((New-Object Drawing.RectangleF -200, (-$edge), ($width + 400), (120 + 2 * $edge)))
        $x = 0.0
        foreach ($p in $parts) {
            $col = $p[1]; $grow = 0
            if ($pass -eq 0) { $col = $dark; $grow = 14 }
            foreach ($ch in $p[0].ToCharArray()) {
                if ($ch -eq ' ') { $x += 52; continue }
                $L = $letters["$ch"]
                $path = New-Object Drawing.Drawing2D.GraphicsPath
                foreach ($s in $L.s) {
                    $pts = @(); for ($i = 0; $i -lt $s.Count; $i += 2) { $pts += (Pt ($x + $s[$i]) $s[$i + 1]) }
                    $path.StartFigure()
                    $path.AddLines([Drawing.PointF[]]$pts)
                }
                $pen = New-Object Drawing.Pen $col, $stroke
                $pen.LineJoin = 'Miter'; $pen.MiterLimit = 4
                if ($pass -eq 0) {
                    $path.Widen($pen) # outline of the finished letter, so every edge gets the same border
                    $pen.Dispose()
                    $pen = New-Object Drawing.Pen $col, $grow
                    $pen.LineJoin = 'Round'
                    $b = New-Object Drawing.SolidBrush $col
                    $path.FillMode = 'Winding'
                    $c.g.FillPath($b, $path); $b.Dispose()
                }
                $c.g.DrawPath($pen, $path)
                $pen.Dispose(); $path.Dispose()
                $x += $L.w + $stroke + $space
            }
        }
        $c.g.Restore($state)
    }
    Save-Canvas $c "$out\$file.png"
}

Save-Word 'wordmark' @(@('GRAPPLE ', $white), @('STRIKE', $orange))
