; Runs the installer's own rules, and installs nothing: it stops before any window, with
; what it found in the file that /RESULT= names. Every folder it uses is inside setup's
; own temporary folder, and the "registry" is two variables, so this PC's install,
; registry, and profile are not read or changed. Run it with tests/installer/run.ps1.
#define OutDir GetEnv('LH_OUT')
[Setup]
AppName=Layer Herder installer tests
AppVersion=1
CreateAppDir=no
Uninstallable=no
PrivilegesRequired=lowest
OutputDir={#OutDir}
OutputBaseFilename=installer-tests

[Code]
var
  Root, Report: String;
  HerderKey, LegacyKey: Boolean;

function UserDataDir(): String;
begin
  Result := Root + '\AppData';
end;

function ProgramsDir(): String;
begin
  Result := Root + '\Program Files';
end;

function StartMenuDir(): String;
begin
  Result := Root + '\Start Menu';
end;

function ReadMachineString(const Key, Name: String; var Value: String): Boolean;
begin
  Result := ((Key = 'Software\LayerHerder') and HerderKey) or
    ((Key = 'Software\AcLayerStandardizer') and LegacyKey);
  if Result then
    Value := Key + ' ' + Name;
end;

procedure DeleteMachineKey(const Key: String);
begin
  if Key = 'Software\AcLayerStandardizer' then LegacyKey := False
  else Report := Report + 'FAIL deleted an unexpected key: ' + Key + #13#10;
end;

#include "..\..\installer\LayerHerderSetup.iss"

procedure Check(const What: String; Passed: Boolean);
begin
  if Passed then
    Report := Report + 'ok   ' + What + #13#10
  else
    Report := Report + 'FAIL ' + What + #13#10;
end;

procedure NewCase(const Name: String);
begin
  Root := ExpandConstant('{tmp}\' + Name);
  ForceDirectories(UserDataDir + '\AcLayerStandardizer');
  HerderKey := False;
  LegacyKey := False;
end;

procedure Put(const Path, Text: String);
begin
  ForceDirectories(ExtractFileDir(Path));
  SaveStringToFile(Path, Text, False);
end;

{ One install over the given config.json ('' for none), saved for run.ps1 to parse. }
procedure Config(const Name: String; const Before: AnsiString; Ribbon: Boolean);
var
  After: AnsiString;
begin
  NewCase(Name);
  if Before <> '' then SaveStringToFile(ConfigPath, Before, False);
  Put(UserDataDir + '\AcLayerStandardizer\LayerHerder.cuix', 'x');
  WriteSetupConfig(Ribbon);
  Check(Name + ': the menu is on', ConfigBool('InstallMenu', False));
  Check(Name + ': the ribbon box is kept', ConfigBool('InstallRibbon', not Ribbon) = Ribbon);
  Check(Name + ': the placeholder cuix is gone', not FileExists(UserDataDir + '\AcLayerStandardizer\LayerHerder.cuix'));
  LoadStringFromFile(ConfigPath, After);
  SaveStringToFile(ExpandConstant('{param:OUTDIR}') + '\config-' + Name + '.json', After, False);
end;

procedure CheckDetect();
var
  Version, InstallPath: String;
  IsLegacy: Boolean;
begin
  NewCase('detect');
  Check('new install: nothing found', not FindExistingInstall(Version, InstallPath, IsLegacy));
  LegacyKey := True;
  Check('Standardizer install: found as legacy', FindExistingInstall(Version, InstallPath, IsLegacy) and IsLegacy);
  HerderKey := True;
  Check('both keys: Layer Herder wins', FindExistingInstall(Version, InstallPath, IsLegacy) and not IsLegacy);
end;

procedure CheckChoices();
var
  Force: Boolean;
begin
  NewCase('choices');
  Check('Update installs', ApplyUpdateChoice(mrYes, '', Force) and not Force);
  Check('Upgrade installs clean', ApplyUpdateChoice(mrNo, '', Force) and Force);
  { No unins000.exe there, so nothing is run. }
  Check('Uninstall installs nothing', not ApplyUpdateChoice(mrIgnore, Root, Force));
  Check('Cancel installs nothing', not ApplyUpdateChoice(mrAbort, Root, Force));
  Check('the close button installs nothing', not ApplyUpdateChoice(mrCancel, Root, Force));
end;

{ A made-up old install of both products, then the folder step of an install. }
procedure CheckFolders(const Name: String; ForceClean: Boolean);
var
  Old, App, Data: String;
begin
  NewCase(Name);
  LegacyKey := True;
  Old := ProgramsDir + '\Autodesk\ApplicationPlugins\AcLayerStandardizer.bundle';
  App := ProgramsDir + '\Autodesk\ApplicationPlugins\LayerHerder.bundle';
  Data := UserDataDir + '\AcLayerStandardizer';
  Put(Old + '\Contents\R25\AcLayerStandardizer.dll', 'x');
  Put(App + '\Contents\R25\stale.dll', 'x');
  Put(StartMenuDir + '\ACAD Layer Standardizer\Uninstall.lnk', 'x');
  Put(Data + '\LayerStandardizer.cuix', 'x');
  Put(Data + '\standards_memory.json', '{}');

  Check(Name + ': no error', PrepareFolders(App, ForceClean) = '');
  Check(Name + ': old bundle gone', not DirExists(Old));
  Check(Name + ': old Start menu folder gone', not DirExists(StartMenuDir + '\ACAD Layer Standardizer'));
  Check(Name + ': old cuix gone', not FileExists(Data + '\LayerStandardizer.cuix'));
  Check(Name + ': old registry key gone', not LegacyKey);
  Check(Name + ': mapping memory kept', FileExists(Data + '\standards_memory.json'));
  Check(Name + ': old payload removed only by Upgrade', FileExists(App + '\Contents\R25\stale.dll') <> ForceClean);
end;

procedure CheckLocked();
var
  Old: String;
  Held: TFileStream;
begin
  NewCase('locked');
  Old := ProgramsDir + '\Autodesk\ApplicationPlugins\AcLayerStandardizer.bundle';
  Put(Old + '\Contents\x.dll', 'x');
  Held := TFileStream.Create(Old + '\Contents\x.dll', fmOpenRead or fmShareDenyWrite);
  try
    Check('old bundle in use: setup stops with a message', PrepareFolders(Root + '\app', False) <> '');
  finally
    Held.Free;
  end;
end;

function InitializeSetup(): Boolean;
begin
  CheckDetect();
  CheckChoices();
  CheckFolders('update', False);
  CheckFolders('upgrade', True);
  CheckLocked();

  Config('fresh-ribbon', '', True);
  Config('fresh-noribbon', '', False);
  Config('menu-off', '{' + #13#10 + '  "TemplateDwgPath": "T.dwg",' + #13#10 + '  "InstallRibbon": false,' + #13#10 + '  "InstallMenu": false' + #13#10 + '}', False);
  Config('menu-off-ribbon-on', '{"InstallMenu":false,"InstallRibbon":true}', True);
  Config('menu-on', '{"InstallRibbon": true, "InstallMenu": true}', False);
  Config('no-switches', '{' + #13#10 + '  "TemplateDwgPath": "T.dwg"' + #13#10 + '}', True);
  Config('empty-object', '{}', True);
  { UTF-8 bytes of a byte order mark and an accented folder name. }
  Config('non-ascii', #$EF#$BB#$BF + '{"TemplateDwgPath": "C:\\Pl' + #$C3#$A4 + 'ne\\T.dwg", "InstallMenu": false}', True);

  SaveStringToFile(ExpandConstant('{param:OUTDIR}') + '\result.txt', Report, False);
  Result := False;
end;
