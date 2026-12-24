; Builds one setup program with the panel, the sensor service and .NET inside. See "For developers" in README.md.
; The files must be published to out\app first. Needs Inno Setup 7 (https://jrsoftware.org).

#define Files "..\out\app"
#define Major
#define Minor
#define Build
#define Rest
#expr GetVersionComponents(Files + "\PcPanel.exe", Major, Minor, Build, Rest)
#define Version Str(Major) + "." + Str(Minor) + "." + Str(Build)

[Setup]
AppId=PC Panel
AppName=PC Panel
AppVersion={#Version}
AppVerName=PC Panel {#Version}
AppPublisher=PC Panel
AppPublisherURL=https://github.com/orcunece/pc-panel
AppCopyright=Copyright (c) 2026 orcunece, MIT license
VersionInfoVersion={#Version}
VersionInfoProductTextVersion={#Version}
; Always Program Files: the sensor service has the rights of the system, so no normal user may change its files.
DefaultDirName={autopf}\PC Panel
DisableDirPage=yes
UsePreviousAppDir=no
PrivilegesRequired=admin
SetupArchitecture=x64
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.17763
DisableProgramGroupPage=yes
DisableReadyPage=yes
; The box of the sensor part follows what is there now, not the choice of the last time.
UsePreviousTasks=no
RestartApplications=no
OutputDir=..\out
OutputBaseFilename=PcPanel-Setup-{#Version}
SetupIconFile=..\src\PcPanel\panel.ico
WizardSmallImageFile=panel.png
WizardImageFile=side.png
WizardStyle=modern dynamic
UninstallDisplayIcon={app}\PcPanel.exe
UninstallDisplayName=PC Panel
#ifdef Fast
; For trying things out: larger, but built in seconds.
Compression=zip/1
#else
Compression=lzma2/max
#endif
SolidCompression=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[Messages]
en.WizardSelectTasks=Install PC Panel
tr.WizardSelectTasks=PC Panel kurulumu
en.SelectTasksDesc=Clock, weather, load and temperatures at the edge of your screen
tr.SelectTasksDesc=Saat, hava durumu, yük ve sıcaklıklar ekranınızın kenarında
en.SelectTasksLabel2=Windows gives some values only to a driver. The part below reads them: a small Windows service and the signed driver PawnIO, which is downloaded from its official page when it is missing.%n%nYou can remove or add this part later in the settings of the panel.
tr.SelectTasksLabel2=Windows bazı değerleri yalnız bir sürücüye verir. Aşağıdaki parça bunları okur: küçük bir Windows servisi ve yoksa resmî sayfasından indirilen imzalı PawnIO sürücüsü.%n%nBu parçayı daha sonra panelin ayarlarından kaldırabilir veya ekleyebilirsiniz.
en.FinishedHeadingLabel=PC Panel is installed
tr.FinishedHeadingLabel=PC Panel kuruldu
en.FinishedLabel=To change it, right-click the panel or its icon next to the clock.
tr.FinishedLabel=Değiştirmek için panele veya saatin yanındaki simgesine sağ tıklayın.
en.ClickFinish=
tr.ClickFinish=

[CustomMessages]
en.Sensors=Processor temperature, fan and temperature of all disks
tr.Sensors=İşlemci sıcaklığı, fan ve bütün disklerin sıcaklığı
en.Terms=By installing you accept the <a>license terms</a>.
tr.Terms=Kurarak <a>lisans koşullarını</a> kabul edersiniz.
en.Privacy=The panel uses the internet only for weather and new versions. <a>Privacy</a>
tr.Privacy=Panel interneti yalnız hava durumu ve yeni sürüm için kullanır. <a>Gizlilik</a>
en.PrivacyTitle=Privacy
tr.PrivacyTitle=Gizlilik
; The same as "Privacy" in README.md.
en.PrivacyText=PC Panel keeps everything on your PC. It has no account, no advertising and no statistics. Only these use the internet:%n%nWeather: the panel asks Open-Meteo (open-meteo.com) with the coordinates of the cities you choose, and with the text you type into the city search. You can go on without weather at the first start. A click on the weather opens the forecast on yr.no in your browser.%n%nNew versions: once a day the panel opens the page of the newest release on GitHub. It sends nothing about your PC. You can turn this off at the first start. A new version is downloaded only when you click "Update now".%n%nPawnIO: this setup program downloads the driver from GitHub, only when you want the sensor part and your PC does not have it.%n%nLike every page you open, these services see your IP address. You can change all of this later in the settings of the panel.%n%nMore: https://github.com/orcunece/pc-panel#privacy
tr.PrivacyText=PC Panel her şeyi bilgisayarınızda tutar. Hesap, reklam ve istatistik yoktur. İnterneti yalnız şunlar kullanır:%n%nHava durumu: panel, seçtiğiniz şehirlerin koordinatlarını ve şehir aramasına yazdığınız metni Open-Meteo (open-meteo.com) servisine gönderir. İlk açılışta hava durumu olmadan devam edebilirsiniz. Hava durumuna tıklayınca tahmin tarayıcında yr.no sitesinde açılır.%n%nYeni sürüm: panel günde bir kez GitHub'daki en yeni sürümün sayfasını açar. Bilgisayarınız hakkında bilgi göndermez. Bunu ilk açılışta kapatabilirsiniz. Yeni sürüm ancak "Şimdi güncelle" düğmesine tıklayınca indirilir.%n%nPawnIO: bu kurulum programı sürücüyü GitHub'dan indirir; yalnız sensör parçasını isterseniz ve bilgisayarınızda yoksa.%n%nAçtığınız her sayfada olduğu gibi bu servisler de IP adresinizi görür. Bunların hepsini daha sonra panelin ayarlarından değiştirebilirsiniz.%n%nDaha fazlası: https://github.com/orcunece/pc-panel/blob/main/README.tr.md
en.TermsTitle=License terms
tr.TermsTitle=Lisans koşulları
en.TermsText=PC Panel is free and open source (MIT license). It comes without a warranty.%n%nThe setup program also contains parts of others. After the installation their list and all licenses are in the folder of the program: THIRD-PARTY.md and "licenses".%n%nFive files of .NET are not open source, they come under terms of Microsoft: coreclr.dll, PresentationNative_cor3.dll, vcruntime140_cor3.dll and wpfgfx_cor3.dll under the .NET Library License, D3DCompiler_47_cor3.dll under the Windows SDK License. You may use them only as a part of PC Panel. These terms apply to you too.%n%nThe texts follow.
tr.TermsText=PC Panel ücretsiz ve açık kaynaklıdır (MIT lisansı). Garantisi yoktur.%n%nKurulum başkalarına ait parçalar da içerir. Kurulumdan sonra listesi ve bütün lisanslar programın klasöründedir: THIRD-PARTY.md ve "licenses".%n%n.NET'in beş dosyası açık kaynaklı değildir, Microsoft'un koşullarına bağlıdır: coreclr.dll, PresentationNative_cor3.dll, vcruntime140_cor3.dll ve wpfgfx_cor3.dll için .NET Library License, D3DCompiler_47_cor3.dll için Windows SDK License. Bu dosyaları yalnız PC Panel'in parçası olarak kullanabilirsiniz. Bu koşullar sizin için de geçerlidir.%n%nMetinler aşağıdadır (İngilizce).
en.Start=Start PC Panel
tr.Start=PC Panel'i başlat
en.StartLater=Open PC Panel from the Start menu. To change it, right-click the panel or its icon next to the clock.
tr.StartLater=PC Panel'i Başlat menüsünden açın. Değiştirmek için panele veya saatin yanındaki simgesine sağ tıklayın.
en.WrongFolder=PC Panel can only be installed in "%1". Start the setup program without /DIR.
tr.WrongFolder=PC Panel yalnız "%1" klasörüne kurulabilir. Kurulumu /DIR olmadan başlatın.
en.StopOld=Closing the running panel ...
tr.StopOld=Çalışan panel kapatılıyor ...
en.AddSensors=Setting up the sensor service. PawnIO is downloaded when it is missing ...
tr.AddSensors=Sensör servisi kuruluyor. PawnIO yoksa indiriliyor ...
en.RemoveSensors=Removing the sensor service ...
tr.RemoveSensors=Sensör servisi kaldırılıyor ...
en.NoDownload=The panel is installed, but the driver PawnIO could not be downloaded. The temperature of the processor and the fan are missing until then.%n%nCheck the connection and press "Install" in the settings of the panel: Hardware.
tr.NoDownload=Panel kuruldu ama PawnIO sürücüsü indirilemedi. O zamana kadar işlemci sıcaklığı ve fan görünmez.%n%nBağlantıyı kontrol edip panelin ayarlarında Donanım sayfasında "Kur" düğmesine basın.
en.NoDriver=The panel is installed, but the driver PawnIO is not (code %1). The temperature of the processor and the fan are missing.%n%nYou can try again in the settings of the panel: Hardware. Details: %2
tr.NoDriver=Panel kuruldu ama PawnIO sürücüsü kurulamadı (kod %1). İşlemci sıcaklığı ve fan görünmez.%n%nPanelin ayarlarında Donanım sayfasından yeniden deneyebilirsiniz. Ayrıntılar: %2
en.NoService=The panel is installed, but the sensor service does not run (code %1). The temperature of the processor and the fan are missing.%n%nYou can try again in the settings of the panel: Hardware. Details: %2
tr.NoService=Panel kuruldu ama sensör servisi çalışmıyor (kod %1). İşlemci sıcaklığı ve fan görünmez.%n%nPanelin ayarlarında Donanım sayfasından yeniden deneyebilirsiniz. Ayrıntılar: %2
en.NotRemoved=The sensor service could not be removed (code %1). Details: %2
tr.NotRemoved=Sensör servisi kaldırılamadı (kod %1). Ayrıntılar: %2

[Tasks]
Name: "sensors"; Description: "{cm:Sensors}"; Check: SensorsWanted
Name: "sensors"; Description: "{cm:Sensors}"; Flags: unchecked; Check: not SensorsWanted

[Files]
; First, so that the window with the license terms opens without unpacking everything before it.
Source: "..\LICENSE"; Flags: dontcopy
Source: "licenses\dotnet-library-LICENSE.txt"; Flags: dontcopy
Source: "licenses\windows-sdk-LICENSE.txt"; Flags: dontcopy
Source: "{#Files}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\THIRD-PARTY.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\PC Panel"; Filename: "{app}\PcPanel.exe"

[Run]
; As the person at the PC, not as the administrator who allowed the setup.
Filename: "{app}\PcPanel.exe"; Description: "{cm:Start}"; Flags: postinstall nowait runasoriginaluser; Check: HasPerson

[UninstallDelete]
Type: files; Name: "{app}\install.log"
Type: files; Name: "{app}\update.log"
Type: filesandordirs; Name: "{app}\update"
Type: filesandordirs; Name: "{app}\pawnio"
; The folder may be older than this setup program.
Type: dirifempty; Name: "{app}"

[Code]
const
  ServiceKey = 'SYSTEM\CurrentControlSet\Services\PcPanelSensors';
  UninstallKey = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PC Panel_is1';
  RunKey = '\Software\Microsoft\Windows\CurrentVersion\Run';
  // Exit codes of PcPanel.Sensors.exe, see SensorSetup.cs.
  NoDownload = 20;
  WrongFile = 21;
  DriverFailed = 22;
  RestartFirst = 3010;

var
  Restart, Closed: Boolean;

function HasService: Boolean;
begin
  Result := RegKeyExists(HKLM64, ServiceKey);
end;

// The first time: yes. An update keeps what is there, also when it was changed in the settings of the panel.
function SensorsWanted: Boolean;
begin
  Result := HasService or not RegKeyExists(HKLM64, UninstallKey);
end;

// Setup started itself again with administrator rights, so it knows the person at the PC. When it was started with these
// rights already, the panel would get them too, or start in the account of another administrator.
function HasPerson: Boolean;
begin
  Result := Pos('/SPAWNWND=', Uppercase(GetCmdTail)) > 0;
end;

// Started by the panel through PcPanel.Sensors.exe --update: nobody is asked anything, and the panel comes back at the end.
function IsUpdate: Boolean;
begin
  Result := ExpandConstant('{param:PANELUPDATE|0}') = '1';
end;

// Asks the panels to close, so that they save, and ends those that do not.
procedure ClosePanels;
var
  I, Code: Integer;
begin
  Closed := True;
  for I := 1 to 12 do
  begin
    // 128: no such program runs.
    if not Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM PcPanel.exe', '', SW_HIDE, ewWaitUntilTerminated, Code) or (Code = 128) then Exit;
    Sleep(500);
  end;
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM PcPanel.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(500);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  // Before any file is written: /DIR could name a folder that a normal user can change.
  if CompareText(RemoveBackslashUnlessRoot(ExpandConstant('{app}')), ExpandConstant('{commonpf64}\PC Panel')) <> 0 then
  begin
    Result := FmtMessage(CustomMessage('WrongFolder'), [ExpandConstant('{commonpf64}\PC Panel')]);
    Exit;
  end;
  WizardForm.PreparingLabel.Caption := CustomMessage('StopOld');
  ClosePanels;
  if HasService then
    Exec(ExpandConstant('{sys}\net.exe'), 'stop PcPanelSensors', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Result := '';
end;

function SetVariable(Name: String; Nothing: Int64): Boolean;
  external 'SetEnvironmentVariableW@kernel32.dll stdcall';

// Variables of the person that load other code into a .NET program must not reach the one that runs as administrator.
procedure ForgetDotNetVariables;
var
  Names: TArrayOfString;
  I: Integer;
begin
  Names := ['STARTUP_HOOKS', 'GCName', 'GCPath', 'AltJit', 'AltJitName', 'ENABLE_PROFILING', 'PROFILER', 'PROFILER_PATH', 'PROFILER_PATH_64', 'ENABLE_NOTIFICATION_PROFILERS', 'NOTIFICATION_PROFILERS', 'NOTIFICATION_PROFILERS_64'];
  for I := 0 to GetArrayLength(Names) - 1 do
  begin
    SetVariable('DOTNET_' + Names[I], 0);
    SetVariable('COMPlus_' + Names[I], 0);
    SetVariable('CORECLR_' + Names[I], 0);
  end;
end;

function Sensors(const What: String): Integer;
begin
  ForgetDotNetVariables;
  if not Exec(ExpandConstant('{app}\PcPanel.Sensors.exe'), What, ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, Result) then Result := 1;
  Log('Sensor service, ' + What + ': ' + IntToStr(Result));
end;

function TextOf(const Name: String): String;
var
  Bytes: AnsiString;
begin
  ExtractTemporaryFile(Name);
  if LoadStringFromFile(ExpandConstant('{tmp}\') + Name, Bytes) then Result := UTF8Decode(Bytes) else Result := Name;
  StringChangeEx(Result, #13#10, #10, True);
  StringChangeEx(Result, #10, #13#10, True);
end;

procedure ShowText(const Title, Text: String);
var
  Form: TSetupForm;
  Memo: TNewMemo;
  Close: TNewButton;
begin
  Form := CreateCustomForm(ScaleX(560), ScaleY(400), False, True);
  try
    Form.Caption := Title;
    Close := TNewButton.Create(Form);
    Close.Parent := Form;
    Close.Caption := SetupMessage(msgButtonOK);
    Close.Width := WizardForm.NextButton.Width;
    Close.Height := WizardForm.NextButton.Height;
    Close.Left := Form.ClientWidth - Close.Width - ScaleX(12);
    Close.Top := Form.ClientHeight - Close.Height - ScaleY(12);
    Close.ModalResult := mrOk;
    Close.Default := True;
    Close.Cancel := True;
    Memo := TNewMemo.Create(Form);
    Memo.Parent := Form;
    Memo.SetBounds(ScaleX(12), ScaleY(12), Form.ClientWidth - ScaleX(24), Close.Top - ScaleY(24));
    Memo.ScrollBars := ssVertical;
    Memo.ReadOnly := True;
    Memo.WantReturns := False;
    Memo.Text := Text;
    Form.ActiveControl := Close;
    Form.ShowModal;
  finally
    Form.Free;
  end;
end;

procedure ShowTerms(Sender: TObject; const Link: String; LinkType: TSysLinkType);
var
  Line: String;
begin
  Line := #13#10#13#10 + StringOfChar('_', 40) + #13#10#13#10;
  ShowText(CustomMessage('TermsTitle'), CustomMessage('TermsText') + Line + TextOf('LICENSE') + Line + TextOf('dotnet-library-LICENSE.txt') + Line + TextOf('windows-sdk-LICENSE.txt'));
end;

procedure ShowPrivacy(Sender: TObject; const Link: String; LinkType: TSysLinkType);
begin
  ShowText(CustomMessage('PrivacyTitle'), CustomMessage('PrivacyText'));
end;

// A line with a link at the bottom of the only page, above what is there already. Returns its top.
function LinkLine(const Name: String; Bottom: Integer; Click: TSysLinkEvent): Integer;
var
  Line: TNewLinkLabel;
begin
  Line := TNewLinkLabel.Create(WizardForm);
  Line.Parent := WizardForm.SelectTasksPage;
  Line.Caption := CustomMessage(Name);
  Line.UseVisualStyle := True;
  Line.OnLinkClick := Click;
  Line.Left := WizardForm.TasksList.Left;
  Line.Top := Bottom - Line.Height;
  Line.Anchors := [akLeft, akBottom];
  Result := Line.Top;
end;

procedure InitializeWizard;
var
  Top: Integer;
begin
  Top := LinkLine('Terms', WizardForm.SelectTasksPage.ClientHeight, @ShowTerms);
  Top := LinkLine('Privacy', Top - ScaleY(4), @ShowPrivacy);
  WizardForm.TasksList.Height := Top - ScaleY(8) - WizardForm.TasksList.Top;
end;

// This is the only page before the installation.
procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectTasks then WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
  if (CurPageID = wpFinished) and not HasPerson then WizardForm.FinishedLabel.Caption := CustomMessage('StartLater');
end;

procedure Tell(const Name: String; Code: Integer);
begin
  SuppressibleMsgBox(FmtMessage(CustomMessage(Name), [IntToStr(Code), ExpandConstant('{app}\install.log')]), mbError, MB_OK, IDOK);
end;

// Entries that start the panel with Windows, of the people who are signed in. An entry for the copy that install.ps1 made
// is changed to the new program, also when the panel is not started now; that copy is removed by the panel itself.
procedure ChangeStarts(const Part, NewCommand: String);
var
  People: TArrayOfString;
  I: Integer;
  Command: String;
begin
  if not RegGetSubkeyNames(HKU, '', People) then Exit;
  for I := 0 to GetArrayLength(People) - 1 do
    if RegQueryStringValue(HKU, People[I] + RunKey, 'PcPanel', Command) and (Pos(Lowercase(Part), Lowercase(Command)) > 0) then
      if NewCommand = '' then RegDeleteValue(HKU, People[I] + RunKey, 'PcPanel')
      else RegWriteStringValue(HKU, People[I] + RunKey, 'PcPanel', NewCommand);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
begin
  if CurStep <> ssPostInstall then Exit;
  ChangeStarts('\PcPanel\app\PcPanel.exe', '"' + ExpandConstant('{app}\PcPanel.exe') + '"');
  Code := 0;
  if WizardIsTaskSelected('sensors') then
  begin
    WizardForm.StatusLabel.Caption := CustomMessage('AddSensors');
    WizardForm.FilenameLabel.Caption := '';
    Code := Sensors('--install');
    case Code of
      0: ;
      RestartFirst: Restart := True;
      NoDownload: Tell('NoDownload', Code);
      WrongFile, DriverFailed: Tell('NoDriver', Code);
    else
      Tell('NoService', Code);
    end;
  end
  else if HasService then
  begin
    WizardForm.StatusLabel.Caption := CustomMessage('RemoveSensors');
    Code := Sensors('--remove');
    if Code <> 0 then Tell('NotRemoved', Code);
  end;
  // Until 0.5.2 the service had a folder of its own.
  if (Code = 0) or (Code = NoDownload) or (Code = WrongFile) or (Code = DriverFailed) or (Code = RestartFirst) then
    DelTree(ExpandConstant('{app}\Sensors'), True, True, True);
end;

// Also after an update that failed: then the panel that is still there comes back.
procedure DeinitializeSetup;
var
  Code: Integer;
begin
  if not IsUpdate or not Closed then Exit;
  ForgetDotNetVariables;
  if not Exec(ExpandConstant('{commonpf64}\PC Panel\PcPanel.Sensors.exe'), '--start-panel', ExpandConstant('{commonpf64}\PC Panel'), SW_HIDE, ewNoWait, Code) then Log('The panel was not started');
end;

function NeedRestart: Boolean;
begin
  Result := Restart;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
begin
  if CurUninstallStep <> usUninstall then Exit;
  ClosePanels;
  if HasService then
  begin
    Code := Sensors('--remove');
    if Code <> 0 then
    begin
      // The service still uses its files: nothing is removed, so that uninstalling can be tried again.
      Tell('NotRemoved', Code);
      Abort;
    end;
  end;
  ChangeStarts(ExpandConstant('{app}\'), '');
end;
