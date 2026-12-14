# Build a public Workshop folder from a verified classic v0.4.7 package.
# Local developer previews in release/ contain game art and are never uploaded.
param(
    [Parameter(Mandatory)][string]$Classic,
    [Parameter(Mandatory)][string]$Destination
)
$ErrorActionPreference='Stop'
$source=(Resolve-Path -LiteralPath $Classic).Path
$out=[IO.Path]::GetFullPath($Destination)
if(Test-Path -LiteralPath $out){throw 'Choose a fresh output directory.'}
$exe=Join-Path $source 'WorldApart.AI.Editor.exe'
$patch=Join-Path $source 'tables\tbconstants.patch.json'
if((Get-FileHash -LiteralPath $exe).Hash -ne '029f1b78fc3bf307bf10463a4d858bed11ed240a45bedec1e268bf0915a9dfc2' -or
   (Get-FileHash -LiteralPath $patch).Hash -ne '43c011ae359ea5ea40e1a231dc25a0175461bc15b6e6d839851d64b90977a307' -or
   (Get-FileHash -LiteralPath (Join-Path $source 'README.md')).Hash -ne '1931b3345213c5735bb1138ff753e7b7b33d73991f80c0624e89408dc5465bce' -or
   (Get-FileHash -LiteralPath (Join-Path $source 'mod.json')).Hash -ne '11e03ec3a6a7dbc06cd80218f1530048497204ad2f7b13061419f9dfb95f1fc7'){
    throw 'Please use the unchanged public v0.4.7 package.'
}
Push-Location -LiteralPath $PSScriptRoot
try {
    .\build.ps1 -WebOnly
    python .\workshop-index.py --classic $exe
    if($LASTEXITCODE){throw 'Index generation failed'}
    .\build.ps1 -NativeOnly -WorkshopOut $out
    foreach($dir in @('web\assets','tables','examples')){
        $null=New-Item -ItemType Directory -Force -Path (Join-Path $out $dir)
    }
    Copy-Item -LiteralPath $exe -Destination $out
    Copy-Item -LiteralPath $patch -Destination (Join-Path $out 'tables')
    Copy-Item -LiteralPath (Join-Path $source 'README.md') -Destination (Join-Path $out 'Classic-README.md')
    $mod=Get-Content -LiteralPath (Join-Path $source 'mod.json') -Raw -Encoding utf8 | ConvertFrom-Json
    $mod.version='1.0.0-preview.4'
    $mod | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $out 'mod.json') -Encoding utf8NoBOM
    Copy-Item -LiteralPath 'README.md','..\LICENSE' -Destination $out
    foreach($file in @('FONT-LICENSE.txt','react-LICENSE.txt','react-dom-LICENSE.txt','scheduler-LICENSE.txt','lucide-react-LICENSE.txt','WebView2-LICENSE.txt','WebView2-NOTICE.txt')){
        Copy-Item -LiteralPath "release\$file" -Destination $out
    }
    foreach($file in @('tea.json','service.json','plugin.py','plugins.md')){
        Copy-Item -LiteralPath "release\examples\$file" -Destination (Join-Path $out 'examples')
    }
    Copy-Item -LiteralPath 'release\web\index.html','release\web\landscape.png' -Destination (Join-Path $out 'web')
    Get-ChildItem -LiteralPath 'release\web\assets' -File | Where-Object {
        $_.Name -match '^(?:index-[\w-]+\.(?:css|js)|noto-serif-sc-[\w-]+\.woff2)$'
    } | Copy-Item -Destination (Join-Path $out 'web\assets')
    Write-Output "Workshop folder built in $out"
} finally {Pop-Location}
