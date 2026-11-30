$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$characterArt = Join-Path $PSScriptRoot '../../../Assets/Graphic/Characters'
$output = Join-Path $PSScriptRoot 'images'
$null = New-Item -ItemType Directory -Path $output -Force

$portraitPath = Join-Path $characterArt 'Ch_Toka_Casual_default.png'
Copy-Item -LiteralPath $portraitPath -Destination (Join-Path $output 'body.png')
$portrait = [System.Drawing.Bitmap]::new($portraitPath)
$blankFace = [System.Drawing.Bitmap]::new((Join-Path $characterArt 'Ch_Toka_Body_Casual.png'))
$smile = [System.Drawing.Bitmap]::new((Join-Path $characterArt 'Ch_Toka_Face_Smile.png'))

# Sample the aligned face from the other outfit only inside the face area. The
# rest of the displayed portrait is always the original MainMenu jacket art.
function Write-FacePatch([string] $name, [int] $height, [int] $bottomFeather) {
    $left = 866
    $top = 336
    $width = 268
    $feather = 12
    $patch = [System.Drawing.Bitmap]::new($width, $height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($patch)
    $area = [System.Drawing.Rectangle]::new($left, $top, $width, $height)
    $target = [System.Drawing.Rectangle]::new(0, 0, $width, $height)
    try {
        $graphics.DrawImage($blankFace, $target, $area, [System.Drawing.GraphicsUnit]::Pixel)
        $graphics.DrawImage($smile, $target, $area, [System.Drawing.GraphicsUnit]::Pixel)
    }
    finally {
        $graphics.Dispose()
    }

    try {
        for ($y = 0; $y -lt $height; $y++) {
            for ($x = 0; $x -lt $width; $x++) {
                $distance = [Math]::Min([Math]::Min($x, $width - 1 - $x), $y)
                $blend = [Math]::Min(1.0, [Math]::Min($distance / [double]$feather, ($height - 1 - $y) / [double]$bottomFeather))

                $pixel = $patch.GetPixel($x, $y)
                $originalAlpha = $portrait.GetPixel($left + $x, $top + $y).A
                $alpha = [int]([Math]::Min($pixel.A, $originalAlpha) * $blend)
                $patch.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($alpha, $pixel.R, $pixel.G, $pixel.B))
            }
        }

        $patch.Save((Join-Path $output "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $patch.Dispose()
    }
}

try {
    Write-FacePatch 'blink' 153 30
    Write-FacePatch 'smile' 196 12
}
finally {
    $portrait.Dispose()
    $blankFace.Dispose()
    $smile.Dispose()
}

# Keep the three regions on one straight-alpha atlas for Unity's Canvas.
$runtime = Join-Path $PSScriptRoot 'Runtime'
$null = New-Item -ItemType Directory -Path $runtime -Force
$placements = @(
    @{ Name = 'body'; X = 2; Y = 2 },
    @{ Name = 'blink'; X = 2; Y = 2606 },
    @{ Name = 'smile'; X = 274; Y = 2606 }
)
$page = [System.Drawing.Bitmap]::new(1954, 2804, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$pageGraphics = [System.Drawing.Graphics]::FromImage($page)
$pageGraphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
$atlas = @('MomokaMainMenu.png', "size: $($page.Width), $($page.Height)", 'format: RGBA8888', 'filter: Linear, Linear', 'repeat: none', 'pma: false')
try {
    foreach ($placement in $placements) {
        $region = [System.Drawing.Bitmap]::new((Join-Path $output ($placement.Name + '.png')))
        try {
            $destination = [System.Drawing.Rectangle]::new($placement.X, $placement.Y, $region.Width, $region.Height)
            $source = [System.Drawing.Rectangle]::new(0, 0, $region.Width, $region.Height)
            $pageGraphics.DrawImage($region, $destination, $source, [System.Drawing.GraphicsUnit]::Pixel)
            $atlas += $placement.Name, "bounds: $($placement.X), $($placement.Y), $($region.Width), $($region.Height)"
        }
        finally { $region.Dispose() }
    }

    $page.Save((Join-Path $runtime 'MomokaMainMenu.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    Set-Content -LiteralPath (Join-Path $runtime 'MomokaMainMenu.atlas.txt') -Value $atlas -Encoding ascii
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'MomokaMainMenu.json') -Destination $runtime
}
finally {
    $pageGraphics.Dispose()
    $page.Dispose()
}
