# Generates dialogue-block.png and dialogue-block.fnt from dialogue-block.glyphs.txt, next to this script: the glyphs of the
# pixel UI sample's font, each cell drawn as a square of $Scale pixels, so that the dialogue demo's text is readable at a native
# resolution.
# Windows PowerShell: System.Drawing writes the PNG.
# -Scale 1 -FontName dialogue-pixel writes the font of the world dialogue demo at its design resolution, a cell per pixel.
param([int]$Scale = 2, [string]$FontName = 'dialogue-block')

Add-Type -AssemblyName System.Drawing

$GlyphWidth = 5 * $Scale
$GlyphHeight = 7 * $Scale
$Advance = 6 * $Scale
$LineHeight = 9 * $Scale
$CellSize = 8 * $Scale
$Columns = 16

$lines = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'dialogue-block.glyphs.txt')
$glyphs = New-Object System.Collections.ArrayList
$current = $null
foreach ($line in $lines) {
    if ($line.StartsWith('= ')) {
        $name = $line.Substring(2)
        $character = if ($name -ceq 'space') { [char]' ' } else { [char]$name[0] }
        $current = @{ Character = $character; Rows = (New-Object System.Collections.ArrayList) }
        [void]$glyphs.Add($current)
    }
    elseif ($null -ne $current) {
        [void]$current.Rows.Add($line)
    }
}

$rows = [int][Math]::Ceiling($glyphs.Count / $Columns)
$bitmap = New-Object System.Drawing.Bitmap ($Columns * $CellSize), ($rows * $CellSize), ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)

$charLines = New-Object System.Collections.ArrayList
function Add-Char([int]$id, [int]$x, [int]$y) {
    [void]$charLines.Add("char id=$id x=$x y=$y width=$GlyphWidth height=$GlyphHeight xoffset=0 yoffset=0 xadvance=$Advance page=0 chnl=15")
}

for ($index = 0; $index -lt $glyphs.Count; $index++) {
    $glyph = $glyphs[$index]
    if ($glyph.Rows.Count -ne 7) { throw "Glyph '$($glyph.Character)' has $($glyph.Rows.Count) rows." }

    $cellX = ($index % $Columns) * $CellSize
    $cellY = [Math]::Floor($index / $Columns) * $CellSize

    for ($y = 0; $y -lt 7; $y++) {
        $row = $glyph.Rows[$y]
        if ($row.Length -ne 5) { throw "Glyph '$($glyph.Character)', row ${y}: '$row'." }

        for ($x = 0; $x -lt 5; $x++) {
            if ($row[$x] -eq '#') {
                for ($dy = 0; $dy -lt $Scale; $dy++) {
                    for ($dx = 0; $dx -lt $Scale; $dx++) {
                        $bitmap.SetPixel($cellX + $x * $Scale + $dx, $cellY + $y * $Scale + $dy, [System.Drawing.Color]::White)
                    }
                }
            }
        }
    }

    Add-Char ([int]$glyph.Character) $cellX $cellY
    if ($glyph.Character -ge [char]'A' -and $glyph.Character -le [char]'Z') {
        Add-Char ([int]$glyph.Character + 32) $cellX $cellY
    }
}

$bitmap.Save((Join-Path $PSScriptRoot "$FontName.png"), [System.Drawing.Imaging.ImageFormat]::Png)
$bitmap.Dispose()

$fnt = New-Object System.Collections.ArrayList
[void]$fnt.Add("info face=`"$FontName`" size=$LineHeight bold=0 italic=0 charset=`"`" unicode=1 stretchH=100 smooth=0 aa=1 padding=0,0,0,0 spacing=0,0 outline=0")
[void]$fnt.Add("common lineHeight=$LineHeight base=$GlyphHeight scaleW=$($Columns * $CellSize) scaleH=$($rows * $CellSize) pages=1 packed=0 alphaChnl=0 redChnl=0 greenChnl=0 blueChnl=0")
[void]$fnt.Add("page id=0 file=`"$FontName.png`"")
[void]$fnt.Add("chars count=$($charLines.Count)")
[void]$fnt.AddRange($charLines)
Set-Content -LiteralPath (Join-Path $PSScriptRoot "$FontName.fnt") -Value $fnt -Encoding Ascii
