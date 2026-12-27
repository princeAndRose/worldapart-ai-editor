# Only the empty mod manifest and patch come from the original Workshop folder.
# Local developer previews in release/ contain game art and are never uploaded.
param(
    [Parameter(Mandatory)][string]$Classic,
    [Parameter(Mandatory)][string]$Destination
)
$ErrorActionPreference='Stop'
$source=(Resolve-Path -LiteralPath $Classic).Path
$out=[IO.Path]::GetFullPath($Destination)
if(Test-Path -LiteralPath $out){throw 'Choose a fresh output directory.'}
$companion=Join-Path $PSScriptRoot 'vendor\classic'
$exe=Join-Path $companion 'WorldApart.AI.Editor.exe'
$patch=Join-Path $source 'tables\tbconstants.patch.json'
if((Get-FileHash -LiteralPath $patch).Hash -ne '43c011ae359ea5ea40e1a231dc25a0175461bc15b6e6d839851d64b90977a307' -or
   (Get-FileHash -LiteralPath (Join-Path $source 'mod.json')).Hash -ne '11e03ec3a6a7dbc06cd80218f1530048497204ad2f7b13061419f9dfb95f1fc7'){
    throw 'The empty Workshop manifest or patch has changed.'
}
Push-Location -LiteralPath $PSScriptRoot
try {
    ..\build.ps1 -OutputDirectory $companion
    python .\workshop-index.py --classic $exe
    if($LASTEXITCODE){throw 'Index generation failed'}
    .\build.ps1 -WorkshopOut $out
    $null=New-Item -ItemType Directory -Force -Path (Join-Path $out 'tables')
    Copy-Item -LiteralPath $exe -Destination $out
    Copy-Item -LiteralPath $patch -Destination (Join-Path $out 'tables')
    $guide=Get-Content -LiteralPath (Join-Path $companion 'README.md') -Raw -Encoding utf8
    $guide=$guide.Replace('](LingShu/README.md)','](README.md)').Replace('](docs/plugins.md)','](examples/plugins.md)')
    $guide=$guide -replace '\]\(((?:docs/)?[\w.-]+\.md)\)', '](https://github.com/princeAndRose/worldapart-ai-editor/blob/main/$1)'
    $guide=$guide.Replace('](https://github.com/princeAndRose/worldapart-ai-editor/blob/main/README.md)','](README.md)')
    [IO.File]::WriteAllText((Join-Path $out 'Classic-README.md'),$guide,[Text.UTF8Encoding]::new($false))
    $mod=Get-Content -LiteralPath (Join-Path $source 'mod.json') -Raw -Encoding utf8 | ConvertFrom-Json
    $mod.version=(Get-Content -LiteralPath 'package.json' -Raw -Encoding utf8 | ConvertFrom-Json).version
    $mod | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $out 'mod.json') -Encoding utf8NoBOM
    Copy-Item -LiteralPath '..\LICENSE' -Destination $out
    Write-Output "Workshop folder built in $out"
} finally {Pop-Location}
