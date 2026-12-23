# Generates labels.png, the names of the actions of the player, with the glyphs of Fonts/pixel-block.glyphs.txt.
# Windows PowerShell: System.Drawing writes the PNG. One name per line of 8 pixels, in the order of $Names.
Add-Type -AssemblyName System.Drawing

$Names = 'ATTACK', 'GUARD', 'JUMP'
$Advance = 6
$LineHeight = 8
$Width = 36
$Color = [System.Drawing.Color]::FromArgb(255, 128, 224, 255)

$glyphs = @{}
$current = $null
foreach ($line in Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\Fonts\pixel-block.glyphs.txt')) {
    if ($line.StartsWith('= ')) {
        $current = New-Object System.Collections.ArrayList
        $glyphs[$line.Substring(2)] = $current
    }
    elseif ($null -ne $current) {
        [void]$current.Add($line)
    }
}

$bitmap = New-Object System.Drawing.Bitmap $Width, ($LineHeight * $Names.Count), ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
for ($name = 0; $name -lt $Names.Count; $name++) {
    for ($letter = 0; $letter -lt $Names[$name].Length; $letter++) {
        $rows = $glyphs[[string]$Names[$name][$letter]]
        for ($y = 0; $y -lt $rows.Count; $y++) {
            for ($x = 0; $x -lt $rows[$y].Length; $x++) {
                if ($rows[$y][$x] -eq '#') {
                    $bitmap.SetPixel($letter * $Advance + $x, $name * $LineHeight + $y, $Color)
                }
            }
        }
    }
}

$bitmap.Save((Join-Path $PSScriptRoot 'labels.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$bitmap.Dispose()
