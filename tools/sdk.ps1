param([string]$Archive)
# Dot-source this helper for the lifetime of the current PowerShell session.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$toolset=Join-Path $root 'build\sdk-10.0.405'
if(-not (Test-Path -LiteralPath "$toolset\dotnet.exe")){
    $cache=Join-Path $root 'build'
    New-Item -ItemType Directory -Force $cache | Out-Null
    if(-not $Archive){
        $Archive=Join-Path $cache ('sdk-'+[guid]::NewGuid().ToString('N')+'.zip')
        curl.exe -fsSL --retry 2 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-win-x64.zip' -o $Archive
        if($LASTEXITCODE){throw 'SDK download failed'}
    }
    $expected='0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282'
    if((Get-FileHash -LiteralPath $Archive -Algorithm SHA512).Hash -ne $expected){throw 'Invalid .NET SDK checksum'}
    $staging=Join-Path $cache ('unpack-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory $staging | Out-Null
    tar.exe -xf $Archive -C $staging
    if($LASTEXITCODE -or !(Test-Path -LiteralPath "$staging\dotnet.exe")){throw 'Unpack failed'}
    if((Resolve-Path -LiteralPath $staging).Path -ne $staging -or (Test-Path -LiteralPath $toolset)){throw 'Unexpected directory'}
    Move-Item -LiteralPath $staging -Destination $toolset
}
$env:DOTNET_ROOT=$toolset
$env:PATH="$toolset;$env:PATH"
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
& "$toolset\dotnet.exe" --version
