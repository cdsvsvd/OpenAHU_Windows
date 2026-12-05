Add-Type -AssemblyName System.Drawing
$out=$PSScriptRoot
function Draw-Cap($g,[float]$x,[float]$y,[float]$size){
 $b=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(22,154,177));$w=[Drawing.SolidBrush]::new([Drawing.Color]::White)
 $r=[Drawing.RectangleF]::new($x,$y,$size,$size)
 $g.FillEllipse($b,$r)
 $pts=[Drawing.PointF[]]@([Drawing.PointF]::new($x+$size*.17,$y+$size*.40),[Drawing.PointF]::new($x+$size*.50,$y+$size*.25),[Drawing.PointF]::new($x+$size*.83,$y+$size*.40),[Drawing.PointF]::new($x+$size*.50,$y+$size*.55))
 $g.FillPolygon($w,$pts)
 $pts=[Drawing.PointF[]]@([Drawing.PointF]::new($x+$size*.30,$y+$size*.53),[Drawing.PointF]::new($x+$size*.50,$y+$size*.63),[Drawing.PointF]::new($x+$size*.70,$y+$size*.53),[Drawing.PointF]::new($x+$size*.70,$y+$size*.68),[Drawing.PointF]::new($x+$size*.50,$y+$size*.78),[Drawing.PointF]::new($x+$size*.30,$y+$size*.68))
 $g.FillPolygon($w,$pts);$p=[Drawing.Pen]::new([Drawing.Color]::White,$size*.022);$g.DrawLine($p,$x+$size*.80,$y+$size*.43,$x+$size*.80,$y+$size*.66);$p.Dispose();$b.Dispose();$w.Dispose()
}
$bmp=[Drawing.Bitmap]::new(984,1884);$g=[Drawing.Graphics]::FromImage($bmp);$g.SmoothingMode='AntiAlias';$g.TextRenderingHint='AntiAliasGridFit'
$bg=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(0,0,984,1884),[Drawing.Color]::FromArgb(234,249,253),[Drawing.Color]::FromArgb(203,234,242),90.0);$g.FillRectangle($bg,0,0,984,1884)
Draw-Cap $g 292 300 400
$ink=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(26,73,102));$muted=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(78,126,146));$font=[Drawing.Font]::new('Microsoft YaHei UI',120,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Pixel);$small=[Drawing.Font]::new('Microsoft YaHei UI',59,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
$fmt=[Drawing.StringFormat]::new();$fmt.Alignment='Center';$g.DrawString('安大通',$font,$ink,[Drawing.RectangleF]::new(0,895,984,180),$fmt);$g.DrawString('课程 · 成绩 · 资源',$small,$muted,[Drawing.RectangleF]::new(0,1130,984,100),$fmt);$g.DrawString('让校园生活更从容',$small,$muted,[Drawing.RectangleF]::new(0,1240,984,100),$fmt)
$bmp.Save((Join-Path $out 'wizard-large.bmp'),[Drawing.Imaging.ImageFormat]::Bmp);$g.Dispose();$bmp.Dispose()
$bmp=[Drawing.Bitmap]::new(512,512);$g=[Drawing.Graphics]::FromImage($bmp);$g.SmoothingMode='AntiAlias';$g.Clear([Drawing.Color]::FromArgb(246,251,254));Draw-Cap $g 24 24 464;$bmp.Save((Join-Path $out 'wizard-small.bmp'),[Drawing.Imaging.ImageFormat]::Bmp);$g.Dispose();$bmp.Dispose()


