Add-Type -AssemblyName PresentationCore,WindowsBase
$stream=[IO.File]::Create((Join-Path $PSScriptRoot 'app.ico'))
$bw=[IO.BinaryWriter]::new($stream)
$icons=@()
foreach($width in @(16,24,32,48,64,128,256)){
    $visual=[System.Windows.Media.DrawingVisual]::new()
    $draw=$visual.RenderOpen()
    $draw.PushTransform([System.Windows.Media.ScaleTransform]::new(($width/64),($width/64)))
    $converter=[System.Windows.Media.BrushConverter]::new()
    $draw.DrawRoundedRectangle($converter.ConvertFromString('#162626'),$null,[System.Windows.Rect]::new(1,1,62,62),14,14)
    foreach ($piece in @(
        @('#48877A','M8,38 L32,51 56,38 V44 L32,57 8,44 Z'),
        @('#72C8AA','M8,27 L32,40 56,27 V33 L32,46 8,33 Z'),
        @('#A0F3CA','M8,20 L32,7 56,20 32,33 Z')
    )){
        $draw.DrawGeometry($converter.ConvertFromString($piece[0]),$null,[System.Windows.Media.Geometry]::Parse($piece[1]))
    }
    $draw.Pop();$draw.Close()
    $bmp=[System.Windows.Media.Imaging.RenderTargetBitmap]::new($width,$width,96,96,[System.Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($visual)
    $png=[System.Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $ms=[IO.MemoryStream]::new();$png.Save($ms)
    $icons+=@([pscustomobject]@{Size=($width%256);Data=$ms.ToArray()});$ms.Dispose()
}
$bw.Write([int16]0);$bw.Write([int16]1);$bw.Write([int16]$icons.Count)
$offset=6+16*$icons.Count
foreach($i in $icons){
    $bw.Write([byte]$i.Size);$bw.Write([byte]$i.Size);$bw.Write([int16]0);$bw.Write([int16]1);$bw.Write([int16]32)
    $bw.Write([int32]$i.Data.Length);$bw.Write([int32]$offset);$offset+=$i.Data.Length
}
foreach($i in $icons){$bw.Write([byte[]]$i.Data)}
$bw.Dispose()
