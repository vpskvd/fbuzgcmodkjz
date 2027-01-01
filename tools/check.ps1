param([switch]$Small,[switch]$WithSession,[switch]$Fixture,[switch]$Long,[switch]$SignIn)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
$lab=Join-Path $root ('build\qa-'+[guid]::NewGuid().ToString('N'))
$out=Join-Path $lab 'binary'
$native=if ($env:CARGO_TARGET_DIR){[IO.Path]::GetFullPath($env:CARGO_TARGET_DIR)}else{Join-Path $root 'engine\target'}
$env:CARGO_TARGET_DIR=$native
New-Item -ItemType Directory -Path $out | Out-Null
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
cargo build --manifest-path engine/Cargo.toml --release --locked
if($LASTEXITCODE){throw 'Native build failed'}
dotnet build src/Retracement.csproj -c Release "-p:NativeDir=$native\release" -p:QA=true "-p:NuGetLockFilePath=$lab\qa.lock.json" -o $out
if($LASTEXITCODE){throw 'QA build failed'}
function Invoke-RetracementCheck([string]$Folder,[string]$Flags,[string]$Result){
    $process=Start-Process -FilePath "$out\Retracement.exe" -ArgumentList "--check ""$Folder"" $Flags" -PassThru -Wait
    Get-Content -LiteralPath "$Folder\report.txt" | Select-Object -Last 10
    if($process.ExitCode -ne 0 -or !(Select-String -LiteralPath "$Folder\report.txt" -Pattern "^$Result$" -Quiet)){throw "Failed test in $Folder"}
}
Write-Host "Visible WGC test of the synthetic pattern only. Output: $lab"
$mediaFlag=if($Long){'--long'}else{''}
Invoke-RetracementCheck "$lab\media" $mediaFlag 'DONE'
$sizeFlag=if($Small){'--small'}else{''}
Invoke-RetracementCheck "$lab\media" "--ui $sizeFlag" 'UI DONE'
if($WithSession -or $SignIn){
    Copy-Item "$out\Retracement.exe" "$out\RetracementPattern.exe"
    Write-Host 'Capturing only RetracementPattern.exe and its synthetic audio track.'
    $sessionFlags=if($Fixture){'--session --fixture'}else{'--session'}
    if($SignIn){$sessionFlags+=" --signin"}
    Invoke-RetracementCheck "$lab\session" $sessionFlags 'SESSION DONE'
    Invoke-RetracementCheck "$lab\session" '--offline' 'OFFLINE DONE'
}
Write-Host "Checks passed: $lab"
