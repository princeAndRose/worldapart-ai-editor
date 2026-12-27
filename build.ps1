param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$out = [IO.Path]::GetFullPath($OutputDirectory)
$executable = Join-Path $out 'WorldApart.AI.Editor.exe'
[IO.Directory]::CreateDirectory($out) | Out-Null
Push-Location $PSScriptRoot
try {
    $wpf = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
    & $compiler /nologo /target:winexe /platform:x64 /optimize+ /utf8output /codepage:65001 /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /reference:System.Security.dll /reference:System.Core.dll /reference:System.IO.Compression.dll /reference:System.Xaml.dll "/reference:$wpf\PresentationFramework.dll" "/reference:$wpf\PresentationCore.dll" "/reference:$wpf\WindowsBase.dll" /resource:assets/mountains.png,AIEditor.Mountains /resource:assets/jade.png,AIEditor.Jade /resource:catalog.json,AIEditor.Catalog /resource:portraits.zip,AIEditor.Portraits /resource:Workspace.xaml,AIEditor.Workspace "/out:$executable" Workspace.cs WorkspaceExtended.cs WorkspaceStudio.cs WorkspaceProviders.cs WorkspaceExchange.cs Providers.cs Extensions.cs Tavern.cs FeatureTests.cs StudioData.cs ProxyServer.cs DraftState.cs Core.cs UnityBundle.cs GameTables.cs GameSprite.cs Extended.cs Diagnostics.cs Tests.cs DraftTests.cs ExtendedTests.cs FeedbackTests.cs StudioTests.cs RenderTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
} finally { Pop-Location }
foreach ($name in @('README.md','LICENSE','ROADMAP.md','DEVELOPMENT.md','CHANGELOG.md')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $out -Force
}
$samples = Join-Path $out 'examples'
[IO.Directory]::CreateDirectory($samples) | Out-Null
foreach ($name in @('tea.json','service.json','plugin.py')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "examples/$name") -Destination $samples -Force
}
$guide = Join-Path $out 'docs'
[IO.Directory]::CreateDirectory($guide) | Out-Null
foreach ($name in @('plugins.md','exchange.md','compatibility.md')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "docs/$name") -Destination $guide -Force
}
Write-Output "Built $out/WorldApart.AI.Editor.exe"

