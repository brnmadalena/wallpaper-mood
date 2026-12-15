$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler=Join-Path $framework 'csc.exe'
foreach($folder in 'dist','build') {New-Item -Path $folder -ItemType Directory -Force | Out-Null}
Add-Type -AssemblyName System.Drawing
$bmp=New-Object System.Drawing.Bitmap 256,256
$graphics=[System.Drawing.Graphics]::FromImage($bmp)
$graphics.SmoothingMode='AntiAlias'
function New-SolidFill($color) {New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml($color))}
$graphics.FillEllipse((New-SolidFill '#C4F597'),4,4,248,248)
$graphics.FillEllipse((New-SolidFill '#142820'),135,43,44,44)
$graphics.FillPolygon((New-SolidFill '#142820'),[System.Drawing.Point[]]@('27,163','95,70','146,144','177,110','230,176','42,176'))
$graphics.FillPolygon((New-SolidFill '#142820'),[System.Drawing.Point[]]@('49,188','207,188','188,205','68,205'))
$graphics.Dispose()
$mem=New-Object System.IO.MemoryStream
$bmp.Save($mem,[System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
$ico=New-Object System.IO.BinaryWriter ([System.IO.File]::Create("$PSScriptRoot\build\Mood.ico"))
$ico.Write([byte[]]@(0,0,1,0,1,0,0,0,0,0,1,0,32,0))
$ico.Write([int]$mem.Length)
$ico.Write([int]22)
$ico.Write($mem.ToArray())
$ico.Dispose()
$mem.Dispose()
$common=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/win32icon:build\Mood.ico','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:Microsoft.CSharp.dll')
$refs=@("/r:$framework\WPF\WindowsBase.dll","/r:$framework\WPF\PresentationCore.dll","/r:$framework\WPF\PresentationFramework.dll",'/r:System.Xaml.dll','/r:System.Web.Extensions.dll','/r:System.Security.dll')
& $compiler @common @refs /target:winexe /out:dist\WallpaperMood.exe src\*.cs
if($LASTEXITCODE){throw 'Erro ao compilar Wallpaper Mood'}
if(Test-Path 'setup\Setup.cs'){
    & $compiler @common /target:winexe /out:dist\Instalar-WallpaperMood.exe /resource:dist\WallpaperMood.exe,app setup\Setup.cs
    if($LASTEXITCODE){throw 'Erro ao compilar instalador'}
}
if(Test-Path 'tests\Tests.cs'){
    & $compiler @common @refs /target:exe /main:WallpaperMood.Tests /out:build\Tests.exe src\*.cs tests\Tests.cs
    if($LASTEXITCODE){throw 'Erro ao compilar testes'}
}
