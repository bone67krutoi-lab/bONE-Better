#ifndef PayloadDir
  #define PayloadDir "payload"
#endif
#ifndef OutputPath
  #define OutputPath "output"
#endif
[Setup]
AppId={{1DD5AD80-7B7B-4198-9562-C35471B252CB}
AppName=bONE Better
AppVersion=2.0.0-20261208.8
AppPublisher=bONE Better contributors
DefaultDirName={code:FindGame}
AppendDefaultDirName=no
UsePreviousAppDir=yes
DisableProgramGroupPage=yes
DisableWelcomePage=no
WizardStyle=modern dynamic
WizardSizePercent=110
SetupIconFile=..\assets\bone-better.ico
WizardImageFile=..\assets\wizard.bmp
WizardImageBackColor=$00120E0C
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
Compression=lzma2/fast
SolidCompression=yes
OutputDir={#OutputPath}
OutputBaseFilename=bONE-Better-2.0.0-20261208.8-Setup
UninstallFilesDir={app}\BepInEx\bONEBetterSetup
UninstallDisplayName=bONE Better
UninstallDisplayIcon={app}\BepInEx\bONEBetterSetup\bone-better.ico
CloseApplications=no
RestartApplications=no
SetupLogging=yes
ShowLanguageDialog=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Types]
Name: "custom"; Description: "{cm:CustomInstall}"; Flags: iscustom

[Components]
Name: "bone"; Description: "bONE Better 2.0"; Types: custom; Flags: fixed
Name: "modkit"; Description: "{cm:ModKitComponent}"; Types: custom
Name: "iamgri"; Description: "{cm:IamgriComponent}"; Types: custom

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopShortcut}"; Flags: unchecked

[Icons]
Name: "{autodesktop}\bONE Better"; Filename: "steam://rungameid/2749950"; IconFilename: "{app}\BepInEx\bONEBetterSetup\bone-better.ico"; Tasks: desktopicon

[CustomMessages]
english.CustomInstall=Choose components
russian.CustomInstall=Выбор компонентов
english.DesktopShortcut=Create a bONE Better desktop shortcut (launch through Steam)
russian.DesktopShortcut=Создать ярлык bONE Better на рабочем столе (запуск через Steam)
english.ModKitComponent=EM26 ModKit 2.2 — install / reinstall
russian.ModKitComponent=EM26 ModKit 2.2 — установить / переустановить
english.IamgriComponent=iamgri mod 4.1.1 — install / reinstall
russian.IamgriComponent=iamgri mod 4.1.1 — установить / переустановить
english.BadFolder=Select the game folder containing EsportsManager.exe and GameAssembly.dll.
russian.BadFolder=Выберите папку игры, где находятся EsportsManager.exe и GameAssembly.dll.
english.Missing=Required dependencies are missing. Select their checkboxes or choose a game folder where they are installed.
russian.Missing=Не найдены обязательные зависимости. Отметьте их галочками или выберите папку игры, где они установлены.
english.Running=Close Esports Manager 2026 before installing or uninstalling bONE Better.
russian.Running=Закройте Esports Manager 2026 перед установкой или удалением bONE Better.
english.Installed=Found
russian.Installed=Найден
english.Absent=Not found — installation required
russian.Absent=Не найден — требуется установка
english.FoundHint=Existing dependencies are kept by default. Check their boxes only to reinstall the bundled versions. Settings and saved games are preserved.
russian.FoundHint=Установленные зависимости по умолчанию сохраняются. Отметьте их галочками для переустановки версий из комплекта. Настройки и карьеры сохраняются.
english.Done=Installation completed. Start the game through Steam. The first launch after installing ModKit can take 60–90 seconds to generate interop files. Backups are kept in BepInEx\bONE Better Backups. Uninstall removes bONE Better files, keeps dependencies and user data, and does not restore an older bONE Better automatically.
russian.Done=Установка завершена. Запустите игру через Steam. Первый запуск после установки ModKit может занять 60–90 секунд для создания interop-файлов. Резервные копии находятся в BepInEx\bONE Better Backups. Удаление убирает файлы bONE Better, сохраняет зависимости и пользовательские данные; старая версия bONE Better автоматически не восстанавливается.
english.BackupFailed=Could not back up an existing file. Installation stopped before replacing files:
russian.BackupFailed=Не удалось создать резервную копию существующего файла. Установка остановлена до замены файлов:

[Files]
#include "payload-files.iss"
Source: "{#PayloadDir}\backup-list.txt"; Flags: dontcopy
Source: "..\assets\bone-better.ico"; DestDir: "{app}\BepInEx\bONEBetterSetup"; Flags: ignoreversion
Source: "..\assets\logo.png"; DestDir: "{app}\BepInEx\bONEBetterSetup"; Flags: ignoreversion

[Code]
var
  Dependencies: TNewStaticText;
  LastDir, BackupRoot: String;

function HasModKit(const Dir: String): Boolean;
begin
  Result := FileExists(Dir + '\winhttp.dll') and
    FileExists(Dir + '\doorstop_config.ini') and
    FileExists(Dir + '\BepInEx\core\BepInEx.Unity.IL2CPP.dll') and
    FileExists(Dir + '\BepInEx\plugins\EM2026.ModKit.Branding.dll') and
    ((FileExists(Dir + '\dotnet\coreclr.dll') and
      FileExists(Dir + '\dotnet\System.Private.CoreLib.dll')) or
      DirExists(Dir + '\dotnet\host\fxr'));
end;

function HasIamgri(const Dir: String): Boolean;
begin
  Result := FileExists(Dir + '\BepInEx\plugins\EMSkin.dll') and
    FileExists(Dir + '\BepInEx\emskin\EMSkinCore.dll');
end;

function GameRunning: Boolean;
var Locator, Services, Processes: Variant;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Services := Locator.ConnectServer('.', 'root\CIMV2');
    Processes := Services.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name="EsportsManager.exe"');
    Result := Processes.Count > 0;
  except
    Log('Process query unavailable; file locking remains enabled.');
    Result := FindWindowByWindowName('Esports Manager 2026') <> 0;
  end;
end;

function FindGame(Param: String): String;
var Steam: String;
begin
  Result := ExpandConstant('{autopf}\Steam\steamapps\common\Esports Manager 2026');
  if RegQueryStringValue(HKCU, 'Software\Valve\Steam', 'SteamPath', Steam) then
    Result := Steam + '\steamapps\common\Esports Manager 2026';
end;

function StateText(Found: Boolean): String;
begin
  if Found then Result := CustomMessage('Installed') else Result := CustomMessage('Absent');
end;

procedure DetectDependencies;
var Dir, Selected: String;
begin
  Dir := RemoveBackslashUnlessRoot(WizardDirValue);
  if LastDir <> Dir then begin
    Selected := 'bone';
    if HasModKit(Dir) then Selected := Selected + ',!modkit'
    else Selected := Selected + ',modkit';
    if HasIamgri(Dir) then Selected := Selected + ',!iamgri'
    else Selected := Selected + ',iamgri';
    if ExpandConstant('{param:COMPONENTS|}') = '' then WizardSelectComponents(Selected);
    LastDir := Dir;
  end;
  Dependencies.Caption := 'EM26 ModKit: ' + StateText(HasModKit(Dir)) + #13#10 +
    'iamgri mod: ' + StateText(HasIamgri(Dir)) + #13#10#13#10 + CustomMessage('FoundHint');
end;

procedure InitializeWizard;
begin
  Dependencies := TNewStaticText.Create(WizardForm);
  Dependencies.Parent := WizardForm.SelectComponentsPage;
  Dependencies.Left := 0;
  Dependencies.Top := WizardForm.ComponentsList.Top + WizardForm.ComponentsList.Height - ScaleY(90);
  Dependencies.Width := WizardForm.ComponentsList.Width;
  Dependencies.Height := ScaleY(100);
  Dependencies.AutoSize := False;
  Dependencies.WordWrap := True;
  WizardForm.ComponentsList.Height := WizardForm.ComponentsList.Height - ScaleY(105);
  DetectDependencies;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectComponents then DetectDependencies;
  if CurPageID = wpFinished then
    WizardForm.FinishedLabel.Caption := CustomMessage('Done');
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var Dir: String;
begin
  Result := True;
  Dir := RemoveBackslashUnlessRoot(WizardDirValue);
  if CurPageID = wpSelectDir then begin
    Result := FileExists(Dir + '\EsportsManager.exe') and FileExists(Dir + '\GameAssembly.dll');
    if not Result then SuppressibleMsgBox(CustomMessage('BadFolder'), mbError, MB_OK, IDOK);
  end;
  if CurPageID = wpSelectComponents then begin
    Result := (HasModKit(Dir) or WizardIsComponentSelected('modkit')) and
      (HasIamgri(Dir) or WizardIsComponentSelected('iamgri'));
    if not Result then SuppressibleMsgBox(CustomMessage('Missing'), mbError, MB_OK, IDOK);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var Lines: TStringList; I, Sep: Integer; Line, Component, Rel, Src, Dest, Dir: String;
begin
  Result := '';
  Dir := RemoveBackslashUnlessRoot(WizardDirValue);
  // Silent mode skips the components page. Inno applies saved/default types
  // after InitializeWizard, so select missing dependencies again here.
  if WizardSilent and (ExpandConstant('{param:COMPONENTS|}') = '') then begin
    LastDir := '';
    DetectDependencies;
  end;
  if not FileExists(Dir + '\EsportsManager.exe') or not FileExists(Dir + '\GameAssembly.dll') then begin
    Result := CustomMessage('BadFolder'); exit;
  end;
  if GameRunning then begin Result := CustomMessage('Running'); exit; end;
  if not ((HasModKit(Dir) or WizardIsComponentSelected('modkit')) and
    (HasIamgri(Dir) or WizardIsComponentSelected('iamgri'))) then begin
    Result := CustomMessage('Missing'); exit;
  end;
  BackupRoot := Dir + '\BepInEx\bONE Better Backups\' + GetDateTimeString('yyyymmdd-hhnnss', '-', ':');
  ExtractTemporaryFile('backup-list.txt');
  Lines := TStringList.Create;
  try
    Lines.LoadFromFile(ExpandConstant('{tmp}\backup-list.txt'));
    for I := 0 to Lines.Count - 1 do begin
      Line := Lines[I]; Sep := Pos('|', Line);
      Component := Copy(Line, 1, Sep-1); Rel := Copy(Line, Sep+1, Length(Line));
      if WizardIsComponentSelected(Component) then begin
        Src := Dir + '\' + Rel;
        Dest := BackupRoot + '\' + Rel;
        if FileExists(Src) and not FileExists(Dest) then begin
          if not ForceDirectories(ExtractFileDir(Dest)) or not CopyFile(Src, Dest, True) then begin
            Result := CustomMessage('BackupFailed') + #13#10 + Src; exit;
          end;
        end;
      end;
    end;
  finally
    Lines.Free;
  end;
end;

function InitializeUninstall: Boolean;
begin
  Result := not GameRunning;
  if not Result then SuppressibleMsgBox(CustomMessage('Running'), mbError, MB_OK, IDOK);
end;





