# Run in PowerShell 7 on Windows x64.
#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$project = '.\app\OrtakChat.csproj'
$node = (Get-Command node.exe).Source
$nodeVersion = & $node -p "process.version"
if ((& $node -p "process.arch === 'x64' && Number(process.versions.node.split('.')[0]) >= 24") -ne 'true') {
    throw 'Node.js 24 veya üstü (x64) gerekli.'
}
dotnet build $project -c Release --nologo
if ($LASTEXITCODE) { throw 'Masaüstü uygulaması derlenemedi.' }
$webview = dotnet msbuild $project -getProperty:PkgMicrosoft_Web_WebView2
if ($LASTEXITCODE -or !(Test-Path -LiteralPath $webview)) { throw 'WebView2 paketi bulunamadı.' }
$build = Join-Path $PSScriptRoot ('build\' + [guid]::NewGuid().ToString('N'))
$app = Join-Path $build 'OrtakChat'
$server = Join-Path $app 'motor'
$licenses = Join-Path $server 'lisanslar'
New-Item -ItemType Directory -Path $licenses | Out-Null
foreach ($file in @('OrtakChat.exe','OrtakChat.exe.config','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll','WebView2Loader.dll')) {
    Copy-Item -LiteralPath (Join-Path '.\app\bin\Release\net472' $file) -Destination $app
}
Copy-Item -LiteralPath '.\KULLANIM.txt','.\AGENTS.md','.\LICENSE' -Destination $app
Copy-Item -LiteralPath '.\motor\www' -Destination $server -Recurse
Copy-Item -LiteralPath '.\motor\service.cjs','.\motor\ayar.cjs','.\motor\settings.cjs','.\motor\previews.cjs','.\motor\mobile.cjs','.\motor\tiktok.cjs','.\motor\youtube.cjs','.\motor\twitch.cjs','.\motor\package.json','.\motor\package-lock.json' -Destination $server
Copy-Item -LiteralPath $node -Destination (Join-Path $server 'node.exe')
Copy-Item -Path '.\licenses\*.txt' -Destination $licenses
Copy-Item -LiteralPath (Join-Path $webview 'LICENSE.txt') -Destination (Join-Path $licenses 'WebView2.txt')
Copy-Item -LiteralPath (Join-Path $webview 'NOTICE.txt') -Destination (Join-Path $licenses 'WebView2-Notice.txt')
Invoke-WebRequest -Uri "https://raw.githubusercontent.com/nodejs/node/$nodeVersion/LICENSE" -OutFile (Join-Path $licenses 'Node.txt')
$production = Join-Path $build 'production'
New-Item -ItemType Directory -Path $production | Out-Null
Copy-Item -LiteralPath '.\motor\package.json','.\motor\package-lock.json' -Destination $production
npm.cmd ci --prefix $production --omit=dev --ignore-scripts --no-audit --no-fund
if ($LASTEXITCODE) { throw 'Sunucu bağımlılıkları kurulamadı.' }
& $node '.\motor\package-runtime.cjs' $production $server
if ($LASTEXITCODE) { throw 'Lisans veya çalışma dosyası eksik.' }
$zip = Join-Path $build 'OrtakChat-Windows-x64.zip'
[System.IO.Compression.ZipFile]::CreateFromDirectory($app, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $true)
Write-Output $zip
