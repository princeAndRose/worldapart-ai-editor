param([switch]$NativeOnly,[switch]$WebOnly,[switch]$Package,[string]$WorkshopOut)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$target=Join-Path $PSScriptRoot 'release'
$extra=@()
if($WorkshopOut){
 if($WebOnly -or $Package){throw 'Use build-workshop.ps1 for the Workshop build'}
 $target=[IO.Path]::GetFullPath($WorkshopOut)
 $extra=@('/resource:vendor\workshop-index.json,WorkshopIndex')
}
$null=New-Item -ItemType Directory -Force -Path $target
function New-LingShuIcon {
 Add-Type -AssemblyName System.Drawing
 $bitmap=New-Object System.Drawing.Bitmap 128,128
 $g=[Drawing.Graphics]::FromImage($bitmap)
 $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
 $jade=[Drawing.ColorTranslator]::FromHtml('#177765')
 $brush=New-Object Drawing.SolidBrush $jade
 $ink=New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#fbfbfa'))
 $pen=New-Object Drawing.Pen $jade,5
 $g.FillEllipse($ink,3,3,122,122)
 $g.DrawEllipse($pen,5,5,118,118)
 $g.FillEllipse($brush,68,24,30,30)
 $g.DrawLines($pen,[Drawing.Point[]]@([Drawing.Point]::new(20,85),[Drawing.Point]::new(36,67),[Drawing.Point]::new(41,70),[Drawing.Point]::new(59,47),[Drawing.Point]::new(91,82),[Drawing.Point]::new(100,82)))
 $g.DrawLines($pen,[Drawing.Point[]]@([Drawing.Point]::new(41,91),[Drawing.Point]::new(59,64),[Drawing.Point]::new(72,78)))
 $g.DrawLine($pen,38,96,89,96)
 $g.Dispose();$brush.Dispose();$pen.Dispose();$ink.Dispose()
 $bytes=New-Object IO.MemoryStream
 $bitmap.Save($bytes,[Drawing.Imaging.ImageFormat]::Png)
 $bitmap.Dispose()
 $writer=New-Object IO.BinaryWriter ([IO.File]::Create((Join-Path $PSScriptRoot 'vendor\LingShu.ico')))
 try{
  $writer.Write([byte[]](0,0,1,0,1,0,128,128,0,0,1,0,32,0))
  $writer.Write([int]$bytes.Length)
  $writer.Write([int]22)
  $writer.Write($bytes.ToArray())
 } finally {$writer.Dispose();$bytes.Dispose()}
}
if(-not $WebOnly){
 $sdk='vendor\webview2'
 if(-not (Test-Path "$sdk\lib\net462\Microsoft.Web.WebView2.Core.dll")){
  $null=New-Item -ItemType Directory -Force -Path vendor
  $uri='https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.3405.78/microsoft.web.webview2.1.0.3405.78.nupkg'
  Invoke-WebRequest -Uri $uri -OutFile 'vendor\webview2.zip'
  if((Get-FileHash vendor\webview2.zip).Hash -ne 'D035807B2AABA871E8C014759626F566E96934E6CE6F0587056EE81D5228C373'){throw 'WebView2 package mismatch'}
  Expand-Archive -LiteralPath 'vendor\webview2.zip' -DestinationPath $sdk -Force
 }
 Copy-Item "$sdk\lib\net462\Microsoft.Web.WebView2.Core.dll","$sdk\lib\net462\Microsoft.Web.WebView2.WinForms.dll","$sdk\runtimes\win-x64\native\WebView2Loader.dll" -Destination $target
 $compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
 New-LingShuIcon
 & $compiler /nologo /target:winexe /win32icon:vendor\LingShu.ico /platform:x64 /utf8output /codepage:65001 /optimize+ "/reference:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\System.Speech.dll" /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:System.Security.dll /reference:System.IO.Compression.dll "/reference:$target\Microsoft.Web.WebView2.Core.dll" "/reference:$target\Microsoft.Web.WebView2.WinForms.dll" /resource:..\catalog.json,Catalog @extra "/out:$target\LingShu.exe" native\*.cs ..\Core.cs ..\UnityBundle.cs ..\GameTables.cs ..\GameSprite.cs ..\Extended.cs ..\Providers.cs ..\ProxyServer.cs ..\StudioData.cs ..\Tavern.cs ..\Extensions.cs
 if($LASTEXITCODE){throw 'Desktop build failed'}
}
if(-not $NativeOnly){
 if(-not (Test-Path node_modules)){npm ci --no-fund --no-audit}
 if($WorkshopOut){
  # Only ship the UI. Never prepare or copy a developer's game art into the Workshop folder.
  $null=New-Item -ItemType Directory -Force -Path vendor\workshop-public
  Copy-Item -LiteralPath 'light\landscape.png' -Destination vendor\workshop-public
  npm run build -- --mode workshop --outDir vendor/workshop-web --emptyOutDir
  if($LASTEXITCODE){throw 'Workshop web build failed'}
  $null=New-Item -ItemType Directory -Force -Path (Join-Path $target 'web\assets')
  Copy-Item -LiteralPath 'vendor\workshop-web\index.html','light\landscape.png' -Destination (Join-Path $target 'web')
  Get-ChildItem -LiteralPath 'vendor\workshop-web\assets' -File | Where-Object {
   $_.Name -match '^(?:index-[\w-]+\.(?:css|js)|noto-serif-sc-[\w-]+\.woff2)$'
  } | Copy-Item -Destination (Join-Path $target 'web\assets')
 }else{
  python .\prepare-art.py
  if($LASTEXITCODE){throw 'Game artwork preparation failed'}
  npm run build -- --outDir release/web --emptyOutDir
  if($LASTEXITCODE){throw 'Web build failed'}
 }
 Copy-Item node_modules\@fontsource-variable\noto-serif-sc\LICENSE "$target\FONT-LICENSE.txt"
 foreach($library in @('react','react-dom','scheduler','lucide-react')){
  Copy-Item -LiteralPath "node_modules\$library\LICENSE" -Destination "$target\$library-LICENSE.txt"
 }
 Copy-Item -LiteralPath vendor\webview2\LICENSE.txt -Destination "$target\WebView2-LICENSE.txt"
 Copy-Item -LiteralPath vendor\webview2\NOTICE.txt -Destination "$target\WebView2-NOTICE.txt"
 Copy-Item -LiteralPath README.md -Destination "$target\README.md"
 $null=New-Item -ItemType Directory -Force -Path "$target\examples"
 Copy-Item -LiteralPath '..\examples\tea.json','..\examples\service.json','..\examples\plugin.py','..\docs\plugins.md' -Destination "$target\examples"
}
if($Package){
 $null=New-Item -ItemType Directory -Force -Path '..\dist'
 $version=(Get-Content -LiteralPath 'package.json' -Raw -Encoding utf8 | ConvertFrom-Json).version
 Compress-Archive -CompressionLevel Fastest -Path 'release\*' -DestinationPath "..\dist\LingShu-$version-win-x64.zip" -Force
}
