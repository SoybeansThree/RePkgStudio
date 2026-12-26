; RePKG Studio 安装包脚本（Inno Setup 6+）
; 先用 scripts\build-release.ps1 发布框架依赖版到 artifacts\publish\framework\win-x64，
; 再用 ISCC 编译本脚本。安装包不捆绑 .NET 运行时，因此只有数 MB。
; 安装时会检测本机是否已安装 .NET 8 或更高版本的 Desktop Runtime (x64)：
; 已安装则直接复用；未安装时可选择从 Microsoft 官方站点在线下载并静默安装。

#define MyAppName "RePKG Studio"
#define MyAppVersion "1.1.8"
#define MyAppPublisher "RePKG Studio"
#define MyAppExeName "RePkgStudio.exe"
#define DotNetRuntimeUrl "https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/8.0.34/windowsdesktop-runtime-8.0.34-win-x64.exe"
#define DotNetRuntimeFileName "windowsdesktop-runtime-8.0.34-win-x64.exe"
#define DotNetRuntimeSha512 "e5d9049668425fdf88029005b33b563cd4793d5afc6841c9b9e1622119a06466536a60cb09708e0b6d58457c1c0c49ac415decba47ec7a06ebdf828aff903f62"
#define DotNetDownloadPageUrl "https://dotnet.microsoft.com/download/dotnet/8.0"

; 默认生成带卸载信息的正式安装包。受限环境验证安装载荷时，可用 ISCC /DVerifyOnly=1 编译一个
; 不写卸载注册表项的验证包。
#ifdef VerifyOnly
  #define MyOutputBase "RePKG-Studio-Verify"
#else
  #define MyOutputBase "RePKG-Studio-Setup-" + MyAppVersion
#endif

[Setup]
AppId={{7E7B18E3-6C0D-4D3E-9B6E-2A586F106A31}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\RePKG Studio
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts\installer
OutputBaseFilename={#MyOutputBase}
#ifdef VerifyOnly
Uninstallable=no
#endif
SetupIconFile=..\src\RePkgStudio.App\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes

[Languages]
Name: "chinesesimplified"; MessagesFile: "ChineseSimplified.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务："; Flags: unchecked

[Files]
Source: "..\artifacts\publish\framework\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
#ifndef VerifyOnly
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon
#endif

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "启动 {#MyAppName}"; Flags: nowait postinstall skipifsilent; Check: CanLaunchApp

; 注意：不要在这里删除 {app}。软件目录下的 data\ 与 output\ 保存着设置、封面映射、
; 日志和全部提取产物；升级或卸载程序时只移除安装的文件，保留用户数据与产出。

[Code]
var
  DownloadPage: TDownloadWizardPage;
  NeedRuntimeInstall: Boolean;

function IsSupportedDesktopVersion(const VersionName: String): Boolean;
var
  P, Major: Integer;
begin
  Result := False;
  P := Pos('.', VersionName);
  if P > 1 then
  begin
    Major := StrToIntDef(Copy(VersionName, 1, P - 1), 0);
    Result := Major >= 8;
  end;
end;

function HasSupportedRuntimeInRoot(const Root: String): Boolean;
var
  FindRec: TFindRec;
begin
  Result := False;
  if Root = '' then
    Exit;
  if FindFirst(Root + '\shared\Microsoft.WindowsDesktop.App\*', FindRec) then
  begin
    try
      repeat
        if ((FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and
           IsSupportedDesktopVersion(FindRec.Name) then
          Result := True;
      until Result or (not FindNext(FindRec));
    finally
      FindClose(FindRec);
    end;
  end;
end;

function HasSupportedDesktopRuntime(): Boolean;
var
  DotNetRoot: String;
begin
  Result :=
    HasSupportedRuntimeInRoot(ExpandConstant('{commonpf64}\dotnet')) or
    HasSupportedRuntimeInRoot(ExpandConstant('{commonpf}\dotnet')) or
    HasSupportedRuntimeInRoot(ExpandConstant('{localappdata}\Programs\dotnet')) or
    HasSupportedRuntimeInRoot(ExpandConstant('{localappdata}\Microsoft\dotnet'));
  if Result then
    Exit;
  DotNetRoot := GetEnv('DOTNET_ROOT');
  if DotNetRoot <> '' then
    Result := HasSupportedRuntimeInRoot(DotNetRoot);
end;

function CanLaunchApp(): Boolean;
begin
  Result := HasSupportedDesktopRuntime();
end;

procedure OpenRuntimeDownloadPage();
var
  ErrorCode: Integer;
begin
  ShellExec('open', '{#DotNetDownloadPageUrl}', '', '', SW_SHOW, ewNoWait, ErrorCode);
end;

function DownloadRuntime(): Boolean;
var
  Error: String;
begin
  Result := False;
  DownloadPage.Clear;
  DownloadPage.Add('{#DotNetRuntimeUrl}', '{#DotNetRuntimeFileName}', '{#DotNetRuntimeSha512}');
  DownloadPage.Show;
  try
    try
      DownloadPage.Download;
      Result := True;
    except
      if DownloadPage.AbortedByUser then
        Log('用户取消了 .NET 运行时下载。')
      else
      begin
        Error := Format('%s: %s', [DownloadPage.LastBaseNameOrUrl, GetExceptionMessage]);
        MsgBox('下载 .NET 运行时失败：' + Error, mbError, MB_OK);
      end;
      Result := False;
    end;
  finally
    DownloadPage.Hide;
  end;
end;

function TryInstallRuntime(): Boolean;
var
  RuntimePath: String;
  ResultCode, ErrorCode: Integer;
begin
  Result := False;
  RuntimePath := ExpandConstant('{tmp}\{#DotNetRuntimeFileName}');
  ErrorCode := 0;
  try
    if not ShellExec('runas', RuntimePath, '/install /passive /norestart', '', SW_SHOW,
                     ewWaitUntilTerminated, ResultCode) then
    begin
      MsgBox('无法启动 .NET 运行时安装程序（错误代码 ' + IntToStr(ErrorCode) + '）。',
             mbError, MB_OK);
      Exit;
    end;
  except
    MsgBox('无法启动 .NET 运行时安装程序：' + GetExceptionMessage, mbError, MB_OK);
    Exit;
  end;

  if (ResultCode = 0) or (ResultCode = 3010) then
  begin
    Result := HasSupportedDesktopRuntime();
    if not Result then
      MsgBox('运行时安装程序已完成，但系统尚未检测到 .NET 8 或更高版本的 Desktop Runtime (x64)。' +
             Chr(13) + Chr(10) + '请重启电脑后再启动 RePKG Studio，或从 Microsoft 官方站点手动安装。',
             mbInformation, MB_OK);
  end
  else
    MsgBox('未能完成 .NET 运行时安装（返回码 ' + IntToStr(ResultCode) + '）。', mbError, MB_OK);
end;

function EnsureRuntimeReady(): Boolean;
begin
  Result := False;
  if HasSupportedDesktopRuntime() then
  begin
    Result := True;
    Exit;
  end;

  if not DownloadRuntime() then
  begin
    if MsgBox('无法自动下载 .NET 8 Desktop Runtime。' + #13#10 +
              '是否打开 Microsoft 官方下载页手动下载安装？', mbError, MB_YESNO) = IDYES then
      OpenRuntimeDownloadPage;
    Exit;
  end;

  if MsgBox('下载完成。点击“确定”后将开始安装 .NET 8 Desktop Runtime (x64)。' + #13#10 +
            '安装过程会显示系统进度窗口；如出现用户账户控制提示，请选择“是”。',
            mbInformation, MB_OK) <> IDOK then
    Exit;

  Result := TryInstallRuntime();
  if not Result then
  begin
    if MsgBox('未能自动安装 .NET 8 Desktop Runtime。' + #13#10 +
              '是否打开 Microsoft 官方下载页手动安装，完成后再运行本安装程序？',
              mbError, MB_YESNO) = IDYES then
      OpenRuntimeDownloadPage;
  end;
end;

procedure InitializeWizard();
begin
  DownloadPage := CreateDownloadPage('安装 .NET 桌面运行时',
    '正在从 Microsoft 官方站点下载 .NET 8 Desktop Runtime (x64)，请稍候……', nil);
  DownloadPage.ShowBaseNameInsteadOfUrl := True;
end;

function InitializeSetup(): Boolean;
begin
  NeedRuntimeInstall := False;
  Result := True;
  if HasSupportedDesktopRuntime() then
    Exit;

  if WizardSilent then
  begin
    MsgBox('未检测到 .NET 8 或更高版本的 Desktop Runtime (x64)。' + #13#10 +
           '请先运行图形界面的安装程序，或手动安装运行时后重试：' + #13#10 +
           '{#DotNetDownloadPageUrl}', mbCriticalError, MB_OK);
    Result := False;
    Exit;
  end;

  case MsgBox('RePKG Studio 直接复用本机已安装的 .NET 桌面运行时，不随安装包捆绑。' + #13#10#13#10 +
              '当前未检测到 .NET 8 或更高版本的 Desktop Runtime (x64)。' + #13#10 +
              '是否现在从 Microsoft 官方站点下载并安装 .NET 8 Desktop Runtime？' + #13#10#13#10 +
              '选择“是”：继续安装，并在下载完成后自动安装运行时（约 55 MB）。' + #13#10 +
              '选择“否”：只安装 RePKG Studio，之后再自行安装运行时。' + #13#10 +
              '选择“取消”：退出安装。', mbConfirmation, MB_YESNOCANCEL) of
    IDYES:
      NeedRuntimeInstall := True;
    IDNO:
      NeedRuntimeInstall := False;
    IDCANCEL:
      begin
        Result := False;
        Exit;
      end;
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpReady) and NeedRuntimeInstall and (not HasSupportedDesktopRuntime()) then
  begin
    Result := EnsureRuntimeReady();
    if Result then
      NeedRuntimeInstall := False;
  end;
end;
