param([switch]$Legacy)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$lab=Join-Path $root ('build\update-qa-'+[guid]::NewGuid().ToString('N'))
$source=New-Item -ItemType Directory -Path "$lab\source"
$installed=New-Item -ItemType Directory -Path "$lab\installed"
$compiler=@("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",([Environment]::GetFolderPath('ProgramFilesX86')+'\Inno Setup 6\ISCC.exe'))|Where-Object {Test-Path -LiteralPath $_}|Select-Object -First 1
# Replace only the installer target, registration and shell integration in a disposable copy.
# The same production page events, setup command and Run handler drive the upgrade.
$iss=Get-Content "$PSScriptRoot\setup.iss" -Raw
$iss=$iss -replace '(?m)^AppId=.*','AppId=RetracementUpgradeTest'
$iss=$iss -replace '(?m)^DefaultDirName=.*',("DefaultDirName="+$installed.FullName+"`nUninstallable=no`nCreateUninstallRegKey=no`nUsePreviousAppDir=no")
$iss=$iss -replace '(?s)\[Icons\].*?\[Run\]','[Run]'
$iss=$iss.Replace('Local\Retracement.Desktop','Local\Retracement.UpgradeQA')
if($iss -match 'autoprograms|autodesktop|Programs\\Retracement|Local\\Retracement\.Desktop'){throw 'QA isolation failed'}
Set-Content "$lab\test.iss" $iss -Encoding utf8BOM
@'
using System.IO;
using System.Reflection;
[assembly:AssemblyFileVersion("1.4.6.0")]
class Probe{
    static void Main(){
        File.WriteAllText(Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory,"started.txt"),"reopened");
    }
}
'@|Set-Content "$lab\Probe.cs"
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$source\Retracement.exe" "$lab\Probe.cs"
if($LASTEXITCODE){throw 'Probe compiler failed'}
Copy-Item "$root\src\assets\retracement.ico" (New-Item -ItemType Directory "$source\assets").FullName
Set-Content "$installed\Retracement.exe" 'old fixture'
Set-Content "$installed\preserve.txt" 'untouched'
& $compiler '/Q' "/DSourceDir=$source" "/O$lab" "$lab\test.iss"
if($LASTEXITCODE){throw 'Inno compiler failed'}
$flags=[regex]::Match((Get-Content "$root\src\Updates.cs" -Raw),'Arguments="([^"]+--update)"').Groups[1].Value
if($Legacy){$flags='/NORESTART /NOCLOSEAPPLICATIONS --update'}
if(!$flags.EndsWith('--update')){throw 'Missing launch arguments'}
$setup=Start-Process -FilePath "$lab\InstantReplaySetup.exe" -ArgumentList "$flags /LOG=""$lab\setup.log""" -PassThru -WindowStyle Hidden
if(!$setup.WaitForExit(15000)){throw "Setup paused in $lab ($($setup.Id))"}
if($setup.ExitCode){throw "Setup exit $($setup.ExitCode) in $lab"}
for($i=0;$i -lt 50 -and !(Test-Path "$installed\started.txt");$i++){Start-Sleep -Milliseconds 100}
if((Get-FileHash "$installed\Retracement.exe").Hash -ne (Get-FileHash "$source\Retracement.exe").Hash){throw 'Upgrade not applied'}
if((Get-Content "$installed\preserve.txt") -ne 'untouched'){throw 'Unexpected file change'}
if((Get-Content "$installed\started.txt") -ne 'reopened'){throw 'Restart failed'}
Write-Host "PASS setup without input, file replacement, preservation and relaunch ($flags)"
