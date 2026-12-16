#Requires -Version 7.0
param([string]$Sdk=$env:ANDROID_HOME,[string]$KeyStore=$env:ORTAK_STORE)
$ErrorActionPreference='Stop'
if(!$Sdk -or !$env:JAVA_HOME){throw 'ANDROID_HOME ve JAVA_HOME gerekli.'}
if(!$KeyStore -or !$env:ORTAK_PASSWORD){throw 'ORTAK_STORE ve ORTAK_PASSWORD gerekli.'}
$jar=Join-Path $Sdk 'platforms\android-35\android.jar'
$tools=Join-Path $Sdk 'build-tools\35.0.0'
$javac=Join-Path $env:JAVA_HOME 'bin\javac.exe'
$build=Join-Path $PSScriptRoot ('..\build\android-'+[guid]::NewGuid().ToString('N'))
$classes=Join-Path $build 'classes'
New-Item -ItemType Directory -Path $classes | Out-Null
function Invoke-AndroidTool($exe,[string[]]$argv){
    & $exe @argv
    if($LASTEXITCODE){throw "Android aracı başarısız $exe"}
}
Push-Location $build
try {
    Invoke-AndroidTool "$tools\aapt2.exe" @('compile','--dir',"$PSScriptRoot\res",'-o','resources.zip')
    Invoke-AndroidTool "$tools\aapt2.exe" @('link','-I',$jar,'--manifest',"$PSScriptRoot\AndroidManifest.xml",'-o','base.apk','resources.zip')
    Invoke-AndroidTool $javac @('-encoding','UTF-8','-g:none','--release','8','-classpath',$jar,'-d',$classes,"$PSScriptRoot\MainActivity.java","$PSScriptRoot\ChatLink.java","$PSScriptRoot\QrDecoder.java")
    $inputs=[string[]](Get-ChildItem -LiteralPath $classes -Recurse -File -Filter '*.class').FullName
    Invoke-AndroidTool "$tools\d8.bat" (@('--release','--min-api','26','--lib',$jar,'--output',$build)+$inputs)
    $archive=[System.IO.Compression.ZipFile]::Open((Join-Path $build 'base.apk'),'Update')
    try {
        foreach($file in (Get-ChildItem -LiteralPath $build -Filter 'classes*.dex')){
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$file.Name)|Out-Null
        }
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,"$PSScriptRoot\..\LICENSE",'assets/LICENSE.txt')|Out-Null
    } finally {$archive.Dispose()}
    Invoke-AndroidTool "$tools\zipalign.exe" @('-f','4','base.apk','aligned.apk')
    $target=Join-Path $build 'OrtakChat-Android.apk'
    Invoke-AndroidTool "$tools\apksigner.bat" @('sign','--ks',$KeyStore,'--ks-key-alias','ortakchat','--ks-pass','env:ORTAK_PASSWORD','--key-pass','env:ORTAK_PASSWORD','--out',$target,'aligned.apk')
    Invoke-AndroidTool "$tools\apksigner.bat" @('verify','--verbose',$target)
    Write-Output $target
} finally {Pop-Location}
