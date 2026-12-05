#ifndef Payload
#define Payload ".\payload"
#endif
#ifndef Bootstrapper
#define Bootstrapper ".\MicrosoftEdgeWebview2Setup.exe"
#endif
#ifndef WizardImages
#define WizardImages "."
#endif
[Setup]
AppId={{EAA837B1-1C17-4D83-A1DD-5C6CD357E0AF}
AppName=安大通
AppVersion=3.4.2
AppPublisher=OpenAHU
DefaultDirName={localappdata}\Programs\OpenAHU
DefaultGroupName=安大通
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=.
OutputBaseFilename=安大通-安装包
SetupIconFile={#Payload}\OpenAHU.ico
UninstallDisplayIcon={app}\OpenAHU.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern light zircon hidebevels
WizardBackColor=#F6FBFE
WizardImageBackColor=#E8F6FC
WizardSmallImageBackColor=#F6FBFE
DisableWelcomePage=no
DisableDirPage=no
AlwaysShowDirOnReadyPage=yes
UsePreviousAppDir=no
UsePreviousTasks=no
ShowLanguageDialog=no
WizardImageFile={#WizardImages}\wizard-large.bmp
WizardSmallImageFile={#WizardImages}\wizard-small.bmp
WizardSizePercent=115
DisableProgramGroupPage=yes
CloseApplications=yes
RestartApplications=no
UninstallDisplayName=安大通
VersionInfoVersion=3.4.2.0
[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
[Tasks]
Name: "desktopicon"; Description: "创建安大通桌面图标"; Flags: checkedonce
Name: "startmenu"; Description: "添加到开始菜单"; Flags: checkedonce
[Files]
Source: "{#Payload}\OpenAHU.Desktop.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\OpenAHU.Api.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\OpenAHU.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\appsettings.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\SQLServer测试说明.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\测试记录.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\建库.sql"; DestDir: "{app}\数据库"; Flags: ignoreversion
Source: "{#Bootstrapper}"; DestDir: "{tmp}"; Flags: deleteafterinstall; Check: NeedWebView
Source: "{#Payload}\sharing-server.json"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{autodesktop}\安大通"; Filename: "{app}\OpenAHU.Desktop.exe"; WorkingDir: "{app}"; IconFilename: "{app}\OpenAHU.ico"; Tasks: desktopicon
Name: "{autoprograms}\安大通\安大通"; Filename: "{app}\OpenAHU.Desktop.exe"; WorkingDir: "{app}"; IconFilename: "{app}\OpenAHU.ico"; Tasks: startmenu
Name: "{autoprograms}\安大通\卸载安大通"; Filename: "{uninstallexe}"; Tasks: startmenu
[Run]
Filename: "{tmp}\MicrosoftEdgeWebview2Setup.exe"; Parameters: "/silent /install"; StatusMsg: "正在安装 Microsoft WebView2 运行组件…"; Check: NeedWebView; Flags: waituntilterminated
Filename: "{app}\OpenAHU.Desktop.exe"; Description: "启动安大通"; Flags: nowait postinstall skipifsilent
[LangOptions]
DialogFontName=Microsoft YaHei UI
DialogFontSize=10
[Messages]
WelcomeLabel1=欢迎安装安大通
WelcomeLabel2=让学习与校园生活，更从容。%n%n接下来将选择安装位置并设置快捷方式。安装包不包含他人的账号、密码、课表或个人文件。%n%n首次使用请登录你自己的学校账号，完成资料同步。
WizardSelectDir=选择安装位置
SelectDirDesc=把安大通安装在哪里？
SelectDirLabel3=请选择安装文件夹，个人资料会保存在当前 Windows 用户的本机数据目录中。
SelectDirBrowseLabel=可以使用默认位置，也可以点击“浏览”选择其他有写入权限的文件夹。
WizardSelectTasks=设置快捷方式
SelectTasksDesc=选择更方便的启动方式
ReadyLabel1=一切准备就绪
ReadyLabel2a=确认下方安装位置与选项，点击“开始安装”即可继续。
InstallingLabel=正在安装安大通，请稍候。安装完成后即可使用你自己的学校账号登录。
FinishedHeadingLabel=安大通已安装完成
FinishedLabel=你可以通过桌面图标或开始菜单启动安大通。%n%n首次安装为初始状态，不携带任何其他用户的个人资料。
FinishedLabelNoIcons=安大通已安装到你选择的位置，可直接打开程序开始使用。
ButtonNext=下一步
ButtonBack=上一步
ButtonInstall=开始安装
ButtonFinish=完成
ButtonCancel=取消
[Code]
function ValidRuntime(Root: Integer; Key: String): Boolean;
var Version: String;
begin
 Result := RegQueryStringValue(Root, Key, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0');
end;
function NeedWebView: Boolean;
var Key: String;
begin
 Key := 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
 Result := not (ValidRuntime(HKCU, Key) or ValidRuntime(HKLM32, Key));
end;

procedure CloseWizard(Sender: TObject);
begin
 WizardForm.Close;
end;

procedure InitializeWizard;
var Brand, TopBrand: TNewStaticText; CloseButton: TNewButton; I, PageHeight: Integer;
begin
 WizardForm.BorderStyle := bsNone;
 WizardForm.Font.Name := 'Microsoft YaHei';
 WizardForm.Font.Color := $0066491A;
 PageHeight := WizardForm.OuterNotebook.Height;

 WizardForm.OuterNotebook.Height := PageHeight - ScaleY(36);
 WizardForm.OuterNotebook.Top := WizardForm.OuterNotebook.Top + ScaleY(36);




 for I := 0 to WizardForm.ComponentCount - 1 do begin
  if WizardForm.Components[I] is TNewStaticText then
   TNewStaticText(WizardForm.Components[I]).Font.Name := 'Microsoft YaHei';
 end;
 WizardForm.WelcomeLabel1.Font.Size := 21;
 WizardForm.WelcomeLabel1.Font.Style := [fsBold];
 WizardForm.WelcomeLabel1.Height := ScaleY(48);
 WizardForm.WelcomeLabel2.Top := WizardForm.WelcomeLabel1.Top + ScaleY(68);
 WizardForm.WelcomeLabel2.Height := WizardForm.WelcomePage.Height - WizardForm.WelcomeLabel2.Top - ScaleY(20);
 WizardForm.WelcomeLabel2.Font.Size := 11;
 WizardForm.MainPanel.Height := ScaleY(88);
 WizardForm.PageNameLabel.Top := ScaleY(13);
 WizardForm.PageNameLabel.Height := ScaleY(29);
 WizardForm.PageNameLabel.Font.Size := 15;
 WizardForm.PageNameLabel.Font.Style := [fsBold];
 WizardForm.PageDescriptionLabel.Top := ScaleY(46);
 WizardForm.PageDescriptionLabel.Height := ScaleY(30);
 WizardForm.InnerNotebook.Top := WizardForm.MainPanel.Height + ScaleY(18);
 WizardForm.InnerNotebook.Height := WizardForm.InnerPage.Height - WizardForm.InnerNotebook.Top - ScaleY(10);
 WizardForm.SelectDirLabel.Top := ScaleY(5);
 WizardForm.SelectDirLabel.Height := ScaleY(54);
 WizardForm.SelectDirBrowseLabel.Top := ScaleY(78);
 WizardForm.SelectDirBrowseLabel.Height := ScaleY(42);
 WizardForm.DirEdit.Top := ScaleY(130);
 WizardForm.DirEdit.Height := ScaleY(32);
 WizardForm.DirEdit.Font.Name := 'Microsoft YaHei';
 WizardForm.DirBrowseButton.Top := WizardForm.DirEdit.Top;
 WizardForm.DirBrowseButton.Height := WizardForm.DirEdit.Height;
 WizardForm.DiskSpaceLabel.Height := ScaleY(40);
 WizardForm.DiskSpaceLabel.Top := WizardForm.SelectDirPage.Height - ScaleY(45);
 WizardForm.ReadyMemo.Font.Name := 'Microsoft YaHei';
 WizardForm.FinishedHeadingLabel.Font.Size := 20;
 WizardForm.FinishedHeadingLabel.Height := ScaleY(52);
 WizardForm.FinishedHeadingLabel.Font.Style := [fsBold];
 WizardForm.FinishedLabel.Top := WizardForm.FinishedHeadingLabel.Top + ScaleY(70);
 WizardForm.FinishedLabel.Font.Size := 11;
 TopBrand := TNewStaticText.Create(WizardForm);
 TopBrand.Parent := WizardForm;
 TopBrand.Caption := '安大通 / 安装向导';
 TopBrand.Left := ScaleX(20);
 TopBrand.Top := ScaleY(10);
 TopBrand.Font.Size := 10;
 TopBrand.AutoSize := True;
 CloseButton := TNewButton.Create(WizardForm);
 CloseButton.Parent := WizardForm;
 CloseButton.Caption := '×';
 CloseButton.SetBounds(WizardForm.ClientWidth - ScaleX(44), ScaleY(5), ScaleX(32), ScaleY(28));
 CloseButton.OnClick := @CloseWizard;
 Brand := TNewStaticText.Create(WizardForm);
 Brand.Parent := WizardForm;
 Brand.Caption := 'OpenAHU · 智慧校园';
 Brand.Left := ScaleX(20);
 Brand.Top := WizardForm.NextButton.Top + ScaleY(6);
 Brand.Font.Size := 9;
 Brand.AutoSize := True;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
 { Keep bitmap dimensions proportional after the wizard applies DPI and font sizing. }
 WizardForm.WizardBitmapImage.Height := (WizardForm.WizardBitmapImage.Width * 314) div 164;
 WizardForm.WizardBitmapImage2.Height := (WizardForm.WizardBitmapImage2.Width * 314) div 164;
 WizardForm.WizardSmallBitmapImage.Height := WizardForm.WizardSmallBitmapImage.Width;
 Log(Format('Layout page %d: sidebar %d x %d; title %d x %d; body %d x %d', [CurPageID, WizardForm.WizardBitmapImage.Width, WizardForm.WizardBitmapImage.Height, WizardForm.PageNameLabel.Width, WizardForm.PageNameLabel.Height, WizardForm.WelcomeLabel2.Width, WizardForm.WelcomeLabel2.Height]));
end;


