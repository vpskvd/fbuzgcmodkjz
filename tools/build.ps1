param([switch]$Installer,[switch]$SkipTests,[string]$InnoCompiler)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
if(-not ((& dotnet --list-sdks) -match '^10\.')){throw 'Use the .NET 10 SDK. See README.md.'}
$cargo=Get-Command cargo -CommandType Application
$native=if ($env:CARGO_TARGET_DIR){[IO.Path]::GetFullPath($env:CARGO_TARGET_DIR)}else{Join-Path $root 'engine\target'}
$env:CARGO_TARGET_DIR=$native
if(-not $SkipTests){
    $temp=Join-Path $root ('build\checks-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $temp | Out-Null
    $oldTemp=$env:TEMP; $oldTmp=$env:TMP
    try {
        $env:TEMP=$temp;$env:TMP=$temp
        & $cargo.Source test --manifest-path engine/Cargo.toml --release --locked
        if($LASTEXITCODE){throw 'Rust tests failed'}
    } finally { $env:TEMP=$oldTemp;$env:TMP=$oldTmp }
}
& $cargo.Source build --manifest-path engine/Cargo.toml --release --locked
if($LASTEXITCODE){throw 'Rust build failed'}
$version=([xml](Get-Content 'src\Retracement.csproj' -Raw)).SelectSingleNode('/Project/PropertyGroup/Version').InnerText
$target=Join-Path $root "dist\$version"
if(Test-Path (Join-Path $target 'Retracement')){$target=Join-Path $target ('build-'+(Get-Date -Format yyyyMMdd-HHmmss)+'-'+[guid]::NewGuid().ToString('N').Substring(0,4))}
$out=Join-Path $target 'Retracement'
New-Item -ItemType Directory -Path $out | Out-Null
dotnet publish src/Retracement.csproj -c Release -r win-x64 --self-contained true "-p:NativeDir=$native\release" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:QA=false -o $out
if($LASTEXITCODE){throw 'Publish failed'}
Copy-Item -Path 'src\assets\retracement.ico' -Destination "$out\assets"
foreach($file in 'Retracement.exe','engine.dll','ui\index.html','ui\app.css','ui\studio.js','ui\library.js','ui\tokens.css','ui\search.js','ui\games.js','ui\overlays.js','ui\player.js','ui\player.css','ui\settings.js','ui\mark.png','ui\input.js','ui\controls.js','ui\controls.css','ui\fonts\NotoSans-Variable.ttf','ui\fonts\NotoSans-Text.ttf','ui\notice.js','ui\notice.css','ui\fonts\NotoSans-Regular.ttf','ui\icons.js','ui\fonts\NotoSans-Medium.ttf','ui\fonts\NotoSans-SemiBold.ttf','licenses\Noto-OFL.txt','licenses\Font-Awesome.txt','ui\kit.js','ui\components.css','assets\games.json','assets\retracement.ico','licenses\InstantReplay.txt','licenses\RNNoise.txt'){
    if(-not (Test-Path -LiteralPath (Join-Path $out $file))){throw "Missing $file"}
}
if((Get-FileHash "$native\release\engine.dll").Hash -ne (Get-FileHash "$out\engine.dll").Hash){throw 'Wrong native library'}
$zip=Join-Path $target 'Retracement-Portable-x64.zip'
[IO.Compression.ZipFile]::CreateFromDirectory($out,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
Set-Content -LiteralPath 'Run.cmd' -Value "@echo off`r`nstart `"`" `"%~dp0$($out.Substring($root.Length+1))\Retracement.exe`"" -Encoding ascii
if($Installer){
    $x86=[Environment]::GetFolderPath('ProgramFilesX86')
    $iscc=@($InnoCompiler,"$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe","$x86\Inno Setup 6\ISCC.exe") | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
    if(-not $iscc){throw 'Inno Setup 6 required for -Installer'}
    & $iscc '/Q' "/DSourceDir=$out" "/O$target" "$PSScriptRoot\setup.iss"
    if($LASTEXITCODE){throw 'Installer build failed'}
}
Get-ChildItem -LiteralPath $target -File | Where-Object Extension -In '.zip','.exe' | Get-FileHash | ForEach-Object {"$($_.Hash)  $([IO.Path]::GetFileName($_.Path))"} | Set-Content "$target\SHA256SUMS.txt" -Encoding ascii
Write-Host "Release: $out\Retracement.exe"
