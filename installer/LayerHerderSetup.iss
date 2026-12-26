// The install rules that decide what happens to the menu, the panel, and the
// settings. Included inside [Code] by LayerHerder.iss and by
// tests\installer\InstallerTests.iss. The including script provides
// UserDataDir, ProgramsDir, StartMenuDir, ReadMachineString, and DeleteMachineKey.

{ Finds an existing install: Layer Herder's own key (written by [Registry])
  first, then Software\AcLayerStandardizer, written by the ACAD Layer
  Standardizer releases. Keys are inlined literals, not consts: Inno's Pascal
  Script parser rejected a multi-entry const block before. }
function FindExistingInstall(var Version, InstallPath: String; var IsLegacy: Boolean): Boolean;
begin
  IsLegacy := False;
  Result := ReadMachineString('Software\LayerHerder', 'Version', Version);
  if Result then
    ReadMachineString('Software\LayerHerder', 'InstallPath', InstallPath)
  else
  begin
    Result := ReadMachineString('Software\AcLayerStandardizer', 'Version', Version);
    if Result then
    begin
      IsLegacy := True;
      ReadMachineString('Software\AcLayerStandardizer', 'InstallPath', InstallPath);
    end;
  end;
end;

{ Acts on the button picked for an existing install. True means go on installing.
  Update (mrYes) and Upgrade (mrNo) install; Upgrade also empties the plug-in
  folders first. Uninstall (mrIgnore) runs the uninstaller. Anything else stops
  setup without changing anything. }
function ApplyUpdateChoice(Choice: Integer; const InstallPath: String; var ForceClean: Boolean): Boolean;
var
  UninstallExe: String;
  ResultCode: Integer;
begin
  ForceClean := Choice = mrNo;
  Result := (Choice = mrYes) or (Choice = mrNo);
  if (Choice = mrIgnore) and (InstallPath <> '') then
  begin
    UninstallExe := InstallPath + '\unins000.exe';
    if FileExists(UninstallExe) then
      Exec(UninstallExe, '', '', SW_SHOWNORMAL, ewWaitUntilTerminated, ResultCode);
  end;
end;

{ Removes what the ACAD Layer Standardizer releases installed. Runs on every
  install, not only Upgrade: its bundle folder in particular must go, or
  AutoCAD's Autoloader loads both bundles and registers every command twice.
  Each step is a no-op when the piece is already gone. Kept on purpose: the
  %APPDATA%\AcLayerStandardizer folder, which still holds the user's
  config, layer mapping memory and dictionary (Layer Herder reads it from
  there). The old "Layer Standardizer" and "Layer Herder" AutoCAD menus are
  removed by the plug-in itself when it loads (LayerHerderHost.cs). Returns an
  error message when the old bundle can't be deleted. }
function RemoveLegacyStandardizer(): String;
var
  LegacyBundle: String;
begin
  Result := '';

  LegacyBundle := ProgramsDir + '\Autodesk\ApplicationPlugins\AcLayerStandardizer.bundle';
  if DirExists(LegacyBundle) then
  begin
    DelTree(LegacyBundle, True, True, True);
    if DirExists(LegacyBundle) then
    begin
      Result := 'The old ACAD Layer Standardizer files could not be removed from' + #13#10 +
        LegacyBundle + #13#10#13#10 +
        'Close AutoCAD and run setup again.';
      Exit;
    end;
  end;

  DelTree(StartMenuDir + '\ACAD Layer Standardizer', True, True, True);
  DeleteFile(UserDataDir + '\AcLayerStandardizer\LayerStandardizer.cuix');
  DeleteMachineKey('Software\AcLayerStandardizer');
end;

{ Runs before any file is copied. }
function PrepareFolders(const AppDir: String; ForceClean: Boolean): String;
begin
  Result := RemoveLegacyStandardizer();
  if Result <> '' then Exit;
  if ForceClean then
    DelTree(AppDir + '\Contents', True, True, True);
end;

function ConfigPath(): String;
begin
  Result := UserDataDir + '\AcLayerStandardizer\config.json';
end;

{ One character per byte, so positions match the file's on every code page. }
function ByteString(const Raw: AnsiString): String;
var
  I: Integer;
begin
  SetLength(Result, Length(Raw));
  for I := 1 to Length(Raw) do
    Result[I] := Chr(Ord(Raw[I]));
end;

{ Finds "Name": true|false in the text of config.json. ValueStart and ValueLen
  describe the word true or false. }
function FindJsonBool(const Content, Name: String; var ValueStart, ValueLen: Integer): Boolean;
var
  P: Integer;
begin
  Result := False;
  P := Pos('"' + Name + '"', Content);
  if P = 0 then Exit;
  P := P + Length(Name) + 2;
  while (P <= Length(Content)) and ((Content[P] = ' ') or (Content[P] = ':') or
        (Content[P] = #9) or (Content[P] = #13) or (Content[P] = #10)) do
    P := P + 1;
  ValueStart := P;
  if Copy(Content, P, 4) = 'true' then ValueLen := 4
  else if Copy(Content, P, 5) = 'false' then ValueLen := 5
  else Exit;
  Result := True;
end;

function ConfigBool(const Name: String; DefaultValue: Boolean): Boolean;
var
  Raw: AnsiString;
  Content: String;
  Start, Len: Integer;
begin
  Result := DefaultValue;
  if not LoadStringFromFile(ConfigPath, Raw) then Exit;
  Content := ByteString(Raw);
  if FindJsonBool(Content, Name, Start, Len) then
    Result := Len = 4;
end;

function BoolToJson(Value: Boolean): String;
begin
  if Value then
    Result := 'true'
  else
    Result := 'false';
end;

{ Sets one true/false setting and leaves the rest of the file byte for byte.
  Working on the AnsiString keeps non-ASCII paths intact. }
procedure SetConfigBool(const Name: String; Value: Boolean);
var
  Raw, Updated: AnsiString;
  Content, Comma: String;
  Start, Len, Brace: Integer;
begin
  if not LoadStringFromFile(ConfigPath, Raw) then Exit;
  Content := ByteString(Raw);
  if FindJsonBool(Content, Name, Start, Len) then
    Updated := Copy(Raw, 1, Start - 1) + AnsiString(BoolToJson(Value)) +
      Copy(Raw, Start + Len, Length(Raw))
  else
  begin
    Brace := Pos('{', Content);
    if Brace = 0 then Exit;
    { No comma after the only setting of an empty object. }
    Comma := ',';
    if Copy(Trim(Copy(Content, Brace + 1, Length(Content))), 1, 1) = '}' then
      Comma := '';
    Updated := Copy(Raw, 1, Brace) + AnsiString(#13#10 + '  "' + Name + '": ' +
      BoolToJson(Value) + Comma) + Copy(Raw, Brace + 1, Length(Raw));
  end;
  SaveStringToFile(ConfigPath, Updated, False);
end;

{ The settings step after the files are in. A first install writes the file; an
  existing one only gets the two switches updated, so the user's paths and
  settings stay. The menu is always installed, so an earlier InstallMenu false
  becomes true. }
procedure WriteSetupConfig(InstallRibbon: Boolean);
begin
  if not FileExists(ConfigPath) then
  begin
    ForceDirectories(ExtractFileDir(ConfigPath));
    SaveStringToFile(ConfigPath, '{' + #13#10 +
      '  "TemplateDwgPath": "",' + #13#10 +
      '  "MemoryFilePath": "",' + #13#10 +
      '  "InstallRibbon": ' + BoolToJson(InstallRibbon) + ',' + #13#10 +
      '  "InstallMenu": true' + #13#10 +
      '}', False);
  end
  else
  begin
    SetConfigBool('InstallRibbon', InstallRibbon);
    SetConfigBool('InstallMenu', True);
  end;
  { A placeholder file that earlier releases installed. }
  DeleteFile(UserDataDir + '\AcLayerStandardizer\LayerHerder.cuix');
end;
