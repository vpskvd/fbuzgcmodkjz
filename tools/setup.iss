#define AppVersion GetVersionNumbersString(SourceDir + "\Retracement.exe")
[Setup]
AppId={{E636AA04-CC5B-4238-B45D-C2AB8311F5A6}
AppName=Retracement
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\Retracement
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputBaseFilename=InstantReplaySetup
SetupIconFile={#SourceDir}\assets\retracement.ico
UninstallDisplayIcon={app}\Retracement.exe
Compression=lzma2/normal
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
CloseApplications=yes
RestartApplications=no
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{autoprograms}\Retracement"; Filename: "{app}\Retracement.exe"
Name: "{autodesktop}\Retracement"; Filename: "{app}\Retracement.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\Retracement.exe"; Flags: nowait; Check: FromUpdater

[Code]
function FromUpdater: Boolean;
var I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '--update') = 0 then Result := True;
end;
// Older clients explicitly confirm the update but omit /SILENT.
// Advance only our own Ready and Finished pages on that path.
function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := FromUpdater and ((PageID = wpWelcome) or (PageID = wpSelectDir) or
    (PageID = wpReady) or (PageID = wpSelectTasks) or
    (PageID = wpSelectProgramGroup) or (PageID = wpFinished));
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if FromUpdater and (not WizardSilent) and
    ((CurPageID = wpReady) or (CurPageID = wpFinished)) then
    PostMessage(WizardForm.NextButton.Handle, $00F5 { BM_CLICK }, 0, 0);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var I: Integer;
begin
  Result := '';
  if not FromUpdater then Exit;
  for I := 1 to 300 do begin
    if not CheckForMutexes('Local\Retracement.Desktop') then Exit;
    Sleep(100);
  end;
  Result := 'Retracement is still running. Exit it from the tray, then retry.';
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Value: String;
  Key: String;
begin
  if Step = usUninstall then begin
    Key := 'Software\Microsoft\Windows\CurrentVersion\Run';
    if RegQueryStringValue(HKCU, Key, 'Retracement', Value) then
      if CompareText(Value, '"' + ExpandConstant('{app}\Retracement.exe') + '" --tray') = 0 then
        RegDeleteValue(HKCU, Key, 'Retracement');
  end;
end;
