$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
$build=Join-Path $root ('build\source-'+[guid]::NewGuid().ToString('N'))
$stage=Join-Path $build 'Retracement'
foreach($folder in @('','src','docs','docs\evidence','docs\screens','tools')){New-Item -ItemType Directory -Force -Path (Join-Path $stage $folder) |Out-Null}
foreach($folder in @('engine','design','licenses','tests','src\assets','src\ui')){
    if($folder -eq 'engine'){
        New-Item -ItemType Directory -Path "$stage\engine"|Out-Null
        Copy-Item -Path 'engine\Cargo.*' -Destination "$stage\engine"
        Copy-Item -LiteralPath 'engine\src' -Destination "$stage\engine" -Recurse
    }else{
        Copy-Item -LiteralPath $folder -Destination (Join-Path $stage $folder) -Recurse
    }
}
foreach($folder in @('src')){
    Get-ChildItem $folder -File | Where-Object Extension -In '.cs','.csproj','.manifest','.json','.html','.css','.js','.md','.svg'|Copy-Item -Destination (Join-Path $stage $folder)
}
Get-ChildItem tools -File | Where-Object Name -In 'build.ps1','setup.iss','source.ps1','check.ps1','check-update.ps1','icon.ps1','icons.cjs','sdk.ps1' | Copy-Item -Destination "$stage\tools"
Get-ChildItem docs -File | Where-Object Name -In 'PARITY.md','REFERENCE.md','SETTINGS.md','PROGRESS.md','REPORT-1.4.md','history.txt','reference-tree.txt' | Copy-Item -Destination "$stage\docs"
if(Test-Path 'docs\evidence'){Get-ChildItem docs\evidence -File -Filter '*156*' | Copy-Item -Destination "$stage\docs\evidence"}
if(Test-Path 'docs\screens\v1.5.6'){Copy-Item -Recurse 'docs\screens\v1.5.6' "$stage\docs\screens"}
Copy-Item -LiteralPath '.gitignore','LICENSE','README.md','Run.cmd' -Destination $stage
$target=Split-Path (Join-Path $root ((Get-Content Run.cmd |Select-Object -Last 1).Split('%~dp0',[StringSplitOptions]::None)[1].TrimEnd('"')))
$target=Split-Path $target
if(!(Test-Path "$target\Retracement\Retracement.exe")){throw 'Build first'}
$file=Join-Path $target 'Retracement-Source.zip'
if(Test-Path $file){$file=Join-Path $build 'Retracement-Source.zip'}
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$file,[IO.Compression.CompressionLevel]::Optimal,$true)
Write-Host $file
