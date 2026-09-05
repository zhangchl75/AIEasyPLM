Add-Type -AssemblyName System.Drawing
$outDir = "$PSScriptRoot"
$size = 20

function Save-Png($path, $scriptBlock) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    & $scriptBlock $g
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bmp.Dispose()
    Write-Host "  $path"
}

# 1. 登录PLM — green person/shield
Save-Png "$outDir\login.png" {
    param($g)
    $green = [System.Drawing.Color]::FromArgb(34, 197, 94)
    $pen = New-Object System.Drawing.Pen($green, 2)
    $brush = New-Object System.Drawing.SolidBrush($green)
    # Person body
    $g.FillEllipse($brush, 6, 2, 8, 7)       # head
    $g.FillRectangle($brush, 3, 10, 14, 6)    # body shoulder
    $g.DrawLine($pen, 10, 9, 10, 18)           # center line
    $pen.Dispose(); $brush.Dispose()
}

# 2. 设置 — blue gear
Save-Png "$outDir\settings.png" {
    param($g)
    $blue = [System.Drawing.Color]::FromArgb(59, 130, 246)
    $pen = New-Object System.Drawing.Pen($blue, 1.8)
    $brush = New-Object System.Drawing.SolidBrush($blue)
    $cx = 10; $cy = 10
    # Outer ring
    $g.DrawEllipse($pen, 3, 3, 14, 14)
    # Inner circle
    $g.FillEllipse($brush, 7, 7, 6, 6)
    # Teeth (4 directions)
    $g.FillRectangle($brush, 8, 1, 4, 3)
    $g.FillRectangle($brush, 8, 16, 4, 3)
    $g.FillRectangle($brush, 1, 8, 3, 4)
    $g.FillRectangle($brush, 16, 8, 3, 4)
    $pen.Dispose(); $brush.Dispose()
}

# 3. 文件位置 — amber folder
Save-Png "$outDir\filelocation.png" {
    param($g)
    $amber = [System.Drawing.Color]::FromArgb(245, 158, 11)
    $yellow = [System.Drawing.Color]::FromArgb(251, 191, 36)
    $pen = New-Object System.Drawing.Pen($amber, 1)
    $brushA = New-Object System.Drawing.SolidBrush($amber)
    $brushY = New-Object System.Drawing.SolidBrush($yellow)
    # Tab
    $g.FillRectangle($brushA, 2, 3, 8, 3)
    # Body
    $g.FillRectangle($brushY, 2, 6, 16, 12)
    $pen.Dispose(); $brushA.Dispose(); $brushY.Dispose()
}

# 4. 属性编辑 — purple table
Save-Png "$outDir\propertyedit.png" {
    param($g)
    $purple = [System.Drawing.Color]::FromArgb(139, 92, 246)
    $pen = New-Object System.Drawing.Pen($purple, 1.2)
    $g.DrawRectangle($pen, 2, 3, 16, 15)
    $g.DrawLine($pen, 2, 8, 18, 8)    # header sep
    $g.DrawLine($pen, 9, 3, 9, 18)    # col sep
    $g.DrawLine($pen, 9, 12, 18, 12)  # row1
    $g.DrawLine($pen, 2, 15, 8, 15)   # row2
    $pen.Dispose()
}

# 5. AI工程图 — teal AI chip
Save-Png "$outDir\aidrawing.png" {
    param($g)
    $teal = [System.Drawing.Color]::FromArgb(20, 184, 166)
    $pen = New-Object System.Drawing.Pen($teal, 1.5)
    $brush = New-Object System.Drawing.SolidBrush($teal)
    # Chip body
    $g.FillRectangle($brush, 3, 3, 14, 14)
    # Pins left
    for ($i = 0; $i -lt 4; $i++) {
        $y = 4 + $i * 4
        $g.FillRectangle($brush, 0, $y, 3, 2)
    }
    # Pins right
    for ($i = 0; $i -lt 4; $i++) {
        $y = 4 + $i * 4
        $g.FillRectangle($brush, 17, $y, 3, 2)
    }
    # AI dot pattern
    $light = [System.Drawing.Color]::FromArgb(45, 212, 191)
    $brushL = New-Object System.Drawing.SolidBrush($light)
    $g.FillEllipse($brushL, 6, 6, 3, 3)
    $g.FillEllipse($brushL, 11, 6, 3, 3)
    $g.FillEllipse($brushL, 6, 11, 3, 3)
    $g.FillEllipse($brushL, 11, 11, 3, 3)
    $pen.Dispose(); $brush.Dispose(); $brushL.Dispose()
}

# 6. 导出属性文本 — red export arrow
Save-Png "$outDir\export.png" {
    param($g)
    $red = [System.Drawing.Color]::FromArgb(239, 68, 68)
    $pen = New-Object System.Drawing.Pen($red, 1.5)
    $brush = New-Object System.Drawing.SolidBrush($red)
    # Document
    $g.FillRectangle($brush, 11, 2, 8, 10)
    # Fold corner
    $g.FillPolygon($brush, @(
        (New-Object System.Drawing.Point(14, 2)),
        (New-Object System.Drawing.Point(14, 5)),
        (New-Object System.Drawing.Point(19, 5))
    ))
    # Arrow shaft
    $g.FillRectangle($brush, 8, 5, 3, 10)
    # Arrow head
    $g.FillPolygon($brush, @(
        (New-Object System.Drawing.Point(4, 12)),
        (New-Object System.Drawing.Point(15, 12)),
        (New-Object System.Drawing.Point(9, 18))
    ))
    $pen.Dispose(); $brush.Dispose()
}

# 7. 外沟槽 — blue ring with outer notch（轴外表面沟槽）
Save-Png "$outDir\grooveouter.png" {
    param($g)
    $blue = [System.Drawing.Color]::FromArgb(37, 99, 235)
    $pen = New-Object System.Drawing.Pen($blue, 2)
    $brush = New-Object System.Drawing.SolidBrush($blue)
    # 圆环截面（轴）
    $g.DrawEllipse($pen, 3, 3, 14, 14)
    # 外圈切口（外沟槽）
    $g.FillRectangle($brush, 9, 0, 2, 4)
    $pen.Dispose(); $brush.Dispose()
}

# 8. 内沟槽 — purple ring with inner notch（孔内壁沟槽）
Save-Png "$outDir\grooveinner.png" {
    param($g)
    $purple = [System.Drawing.Color]::FromArgb(147, 51, 234)
    $pen = New-Object System.Drawing.Pen($purple, 2)
    $brush = New-Object System.Drawing.SolidBrush($purple)
    # 圆环截面（孔）
    $g.DrawEllipse($pen, 3, 3, 14, 14)
    # 内圈切口（内沟槽）
    $g.FillRectangle($brush, 9, 11, 2, 4)
    $pen.Dispose(); $brush.Dispose()
}

# 9. 端面槽 — teal concentric rings（端面环形槽）
Save-Png "$outDir\grooveface.png" {
    param($g)
    $teal = [System.Drawing.Color]::FromArgb(13, 148, 136)
    $pen = New-Object System.Drawing.Pen($teal, 1.6)
    $g.DrawEllipse($pen, 2, 2, 16, 16)
    $g.DrawEllipse($pen, 6, 6, 8, 8)
    $pen.Dispose()
}

# 10. 轴键槽 — orange shaft with side keyway slot
Save-Png "$outDir\keyshaft.png" {
    param($g)
    $orange = [System.Drawing.Color]::FromArgb(249, 115, 22)
    $pen = New-Object System.Drawing.Pen($orange, 1.8)
    $brush = New-Object System.Drawing.SolidBrush($orange)
    # 轴圆
    $g.DrawEllipse($pen, 2, 2, 16, 16)
    # 顶部键槽缺口（在圆上切出矩形缺口）
    $g.FillRectangle($brush, 8, 1, 4, 4)
    # 键槽横线（槽底）
    $g.DrawLine($pen, 8, 5, 12, 5)
    $pen.Dispose(); $brush.Dispose()
}

# 11. 孔键槽 — cyan ring with inner key slot
Save-Png "$outDir\keyhole.png" {
    param($g)
    $cyan = [System.Drawing.Color]::FromArgb(6, 182, 212)
    $pen = New-Object System.Drawing.Pen($cyan, 1.8)
    $brush = New-Object System.Drawing.SolidBrush($cyan)
    # 外圆（孔外轮廓）
    $g.DrawEllipse($pen, 2, 2, 16, 16)
    # 内孔
    $g.DrawEllipse($pen, 6, 6, 8, 8)
    # 键槽缺口（在内圆向上延伸出的矩形槽）
    $g.FillRectangle($brush, 8, 3, 4, 3)
    $pen.Dispose(); $brush.Dispose()
}

Write-Host "Done: 11 icons generated in $outDir"
