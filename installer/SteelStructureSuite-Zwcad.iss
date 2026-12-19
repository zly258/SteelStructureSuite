; ===========================================================================================
;  SteelStructureSuite（参数化钢结构套件）ZWCAD 版安装脚本（Inno Setup 6.x）
;
;  与 AutoCAD 版安装包分开：ZWCAD 的托管插件自动加载不走 Autodesk Bundle，
;  而是走注册表 Applications 项 + 放在 ZWCAD 安装根目录下的托管模块 DLL。
;
;  安装布局（与 ZWSOFT 自带托管插件一致，例如 dotNetAlgorithmExpress.dll）：
;    <ZWCAD 安装目录>\SteelStructureSuite.dll        ← 托管模块本体（注册表 LOADER 指向它）
;    <ZWCAD 安装目录>\SteelStructureSuite\Data\...   ← 默认截面库等附属数据
;    <ZWCAD 安装目录>\SteelStructureSuite\Help\...   ← 使用说明
;
;  自动加载注册表项：
;    HKLM|HKCU\SOFTWARE\ZWSOFT\ZWCAD\<版本>\<语言>\Applications\SteelStructureSuite
;      LOADER    = SteelStructureSuite.dll
;      MANAGED   = 1
;      LOADCTRLS = 13
;      Commands  = 各命令名
;      Groups    = STEELSTRUCTURESUITE_CMDS
;
;  编译方式：
;    1) 先用 pwsh tools\Publish-Zwcad.ps1 编译出 bin\x64\Release_ZWCAD 产物
;    2) 命令行调用：iscc.exe SteelStructureSuite-Zwcad.iss
; ===========================================================================================

#define AppName "参数化钢结构套件 (ZWCAD 版)"
#define AppShortName "SteelStructureSuite"
#ifndef AppVersion
  #define AppVersion "2.4.0"
#endif
#define AppPublisher "zhangly1403"
#define AppCopyright "Copyright (c) 2026 zhangly1403 | zhangly1403@qq.com"

#define RuntimeDir "..\SteelStructureSuite\bin\x64\Release_ZWCAD"

[Setup]
AppId={{9F1D2C3B-4E5A-4B6C-9D8E-0A1B2C3D4E51}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppCopyright={#AppCopyright}
DefaultDirName={code:ZwCADDir}
DefaultGroupName={#AppShortName}
DisableProgramGroupPage=yes
DisableDirPage=yes
DirExistsWarning=no
AlwaysShowDirOnReadyPage=no
AllowNoIcons=yes
OutputDir=..\dist
OutputBaseFilename=SteelStructureSuite-ZWCAD-{#AppVersion}-setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
MinVersion=10.0
PrivilegesRequired=admin
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
; ZWCAD 正在运行时模块文件可能被占用，安装前请先关闭 ZWCAD。
CloseApplications=no
RestartApplications=no
LicenseFile=..\LICENSE

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Files]
; 托管模块本体：放在 ZWCAD 安装根目录，注册表 LOADER 用裸文件名指向它
Source: "{#RuntimeDir}\SteelStructureSuite.dll"; DestDir: "{code:ZwCADDir}"; Flags: ignoreversion
Source: "{#RuntimeDir}\SteelStructureSuite.pdb"; DestDir: "{code:ZwCADDir}"; Flags: ignoreversion skipifsourcedoesntexist

; 附属数据与使用说明
Source: "..\SteelStructureSuite\Data\DefaultSectionCatalog.csv"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Data"; Flags: ignoreversion
Source: "..\SteelStructureSuite\Data\DefaultBoltCatalog.csv"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Data"; Flags: ignoreversion
Source: "..\docs\UserManual.md"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Help"; Flags: ignoreversion
Source: "..\docs\UserManual.html"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Help"; Flags: ignoreversion
Source: "..\docs\images\components\*.png"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\images\components"; Flags: ignoreversion
Source: "..\docs\images\connections\*.png"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\images\connections"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Help"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\使用说明"; Filename: "{sys}\notepad.exe"; Parameters: """{code:ZwCADDir}\SteelStructureSuite\Help\UserManual.md"""

[UninstallDelete]
; 清理 ZWCAD 安装目录里属于本插件的文件
Type: files; Name: "{code:ZwCADDir}\SteelStructureSuite.dll"
Type: files; Name: "{code:ZwCADDir}\SteelStructureSuite.pdb"
Type: dirifempty; Name: "{code:ZwCADDir}\SteelStructureSuite\Data"
Type: dirifempty; Name: "{code:ZwCADDir}\SteelStructureSuite\Help"
Type: dirifempty; Name: "{code:ZwCADDir}\SteelStructureSuite"

[Code]
const
  ZwRegRoot = 'SOFTWARE\ZWSOFT\ZWCAD';
  ZwAppName = 'SteelStructureSuite';
  ZwCommandGroup = 'STEELSTRUCTURESUITE_CMDS';

var
  ZwCADInstallDir: String;
  ZwCADVersion: String;
  ZwCADLocales: TArrayOfString;

var
  ZwCommands: TArrayOfString;
  ZwCommandList: String;

{ 插件命令清单，与 SteelStructureSuite/Commands 下的 CommandMethod 保持一致 }
procedure InitZwCommands;
var
  Remaining, Token: String;
  P: Integer;
begin
  ZwCommands := [];
  ZwCommandList :=
    'SS_ABOUT SS_ADDBASE SS_ALIGN SS_APPLYTEMPLATE SS_ARC SS_ARRAY ' +
    'SS_BATCHDRAW SS_BOM SS_BRACE SS_BRACED SS_BRACKET SS_CABLE_RACK ' +
    'SS_COLUMN SS_CRANE_BEAM SS_DOUBLE SS_DRAWCFG SS_DRAWING SS_DROPZ0 ' +
    'SS_DWGMERGE SS_EDIT SS_GANTRY SS_GROUP SS_HANDRAIL SS_HELP ' +
    'SS_INTERNAL_RUN SS_LADDER SS_LINE2STEEL SS_LINEAR_CHAIN SS_MANAGER ' +
    'SS_MATCH SS_MEMBER SS_MULTIPORTAL SS_OVERRULE_OFF SS_OVERRULE_ON ' +
    'SS_PANEL SS_PIPEBRIDGE SS_PIPESHOE SS_PLATFORM SS_PORTAL ' +
    'SS_PS_ADJUSTABLE SS_PS_CANTILEVER SS_PS_DOUBLEROD SS_PS_LFRAME ' +
    'SS_PS_PORTAL SS_PS_RODHANGER SS_PS_TFRAME SS_PS_TRIANGLE ' +
    'SS_PS_TRUNNION SS_RENUMBER SS_RESETSETTINGS SS_RIBBON SS_RIBBONMODE ' +
    'SS_SADDLE SS_SAVETEMPLATE SS_SECTIONS SS_SETTINGS SS_SKIRT ' +
    'SS_SPACEFRAME SS_SPIRAL SS_STAIR SS_STAIR_STRAIGHT SS_TANK_RAIL ' +
    'SS_TEMPLATES SS_TOWER_PLAT SS_TRIM_MEMBER SS_TRUSS SS_UNGROUP ' +
    'SS_WALKWAY SS_XBRACE SS_ZONE_CANOPY SS_ZONE_COLROW SS_ZONE_EQFRAME ' +
    'SS_ZONE_HALL SS_ZONE_PIPERACK SS_ZONE_PLATFORM SS_ZONE_STAIR ' +
    'SS_ZONE_WALKWAY';

  Remaining := ZwCommandList;
  repeat
    P := Pos(' ', Remaining);
    if P > 0 then
    begin
      Token := Copy(Remaining, 1, P - 1);
      Remaining := Copy(Remaining, P + 1, MaxInt);
    end
    else
    begin
      Token := Remaining;
      Remaining := '';
    end;
    if Token <> '' then
    begin
      SetArrayLength(ZwCommands, GetArrayLength(ZwCommands) + 1);
      ZwCommands[GetArrayLength(ZwCommands) - 1] := Token;
    end;
  until Remaining = '';
end;

{ 版本子键是四位年份（如 2026），"ZWCAD Viewer" 之类的目录要排除 }
function ZwIsYear(const S: String): Boolean;
var
  N: Integer;
begin
  Result := Length(S) = 4;
  if not Result then Exit;
  for N := 1 to 4 do
    if not ((S[N] >= '0') and (S[N] <= '9')) then
    begin
      Result := False;
      Exit;
    end;
end;

procedure InitZwCADVars;
var
  Versions, Locales: TArrayOfString;
  I, J: Integer;
  VersionRoot, LocaleRoot, Location: String;
  Best: Integer;
begin
  ZwCADInstallDir := '';
  ZwCADVersion := '';
  ZwCADLocales := [];

  { 1. 找 ZWCAD 版本目录（取年份最大的一个） }
  if not RegGetSubkeyNames(HKLM, ZwRegRoot, Versions) then Exit;
  Best := -1;
  for I := 0 to GetArrayLength(Versions) - 1 do
  begin
    if ZwIsYear(Versions[I]) and
       ((Best < 0) or (CompareText(Versions[I], Versions[Best]) > 0)) then
      Best := I;
  end;
  if Best < 0 then Exit;
  ZwCADVersion := Versions[Best];
  VersionRoot := ZwRegRoot + '\' + ZwCADVersion;

  { 2. 版本目录下的语言子键带 Location 值，即为 ZWCAD 安装目录 }
  if RegGetSubkeyNames(HKLM, VersionRoot, Locales) then
    for J := 0 to GetArrayLength(Locales) - 1 do
    begin
      LocaleRoot := VersionRoot + '\' + Locales[J];
      if RegQueryStringValue(HKLM, LocaleRoot, 'Location', Location) then
      begin
        if ZwCADInstallDir = '' then
          ZwCADInstallDir := RemoveBackslashUnlessRoot(Location);
        SetArrayLength(ZwCADLocales, GetArrayLength(ZwCADLocales) + 1);
        ZwCADLocales[GetArrayLength(ZwCADLocales) - 1] := Locales[J];
      end;
    end;

  { 3. 找不到注册表记录时退回默认安装路径 }
  if ZwCADInstallDir = '' then
  begin
    if DirExists(ExpandConstant('{commonpf64}\ZWSOFT\ZWCAD 2026')) then
      ZwCADInstallDir := ExpandConstant('{commonpf64}\ZWSOFT\ZWCAD 2026')
    else if DirExists(ExpandConstant('{commonpf64}\ZWSOFT\ZWCAD 2025')) then
      ZwCADInstallDir := ExpandConstant('{commonpf64}\ZWSOFT\ZWCAD 2025');
  end;
end;

function ZwCADDir(Param: String): String;
begin
  Result := ZwCADInstallDir;
end;

function InitializeSetup(): Boolean;
begin
  InitZwCADVars;
  InitZwCommands;
  if ZwCADInstallDir = '' then
  begin
    MsgBox('没有检测到 ZWCAD 安装目录。' + #13#10 +
           '请先安装 ZWCAD 2025 / 2026，再运行本安装包。', mbError, MB_OK);
    Result := False;
    Exit;
  end;
  Result := True;
end;

procedure WriteZwCADRegistry;
var
  I, K: Integer;
  AppPath, CmdPath, GrpPath: String;
begin
  for I := 0 to GetArrayLength(ZwCADLocales) - 1 do
  begin
    AppPath := ZwRegRoot + '\' + ZwCADVersion + '\' + ZwCADLocales[I] + '\Applications\' + ZwAppName;
    CmdPath := AppPath + '\Commands';
    GrpPath := AppPath + '\Groups';

    RegWriteStringValue(HKLM, AppPath, 'LOADER', 'SteelStructureSuite.dll');
    RegWriteDWordValue(HKLM, AppPath, 'MANAGED', 1);
    RegWriteDWordValue(HKLM, AppPath, 'LOADCTRLS', 13);
    RegWriteStringValue(HKLM, AppPath, 'DESCRIPTION', '参数化钢结构套件 (ZWCAD)');
    RegWriteStringValue(HKLM, GrpPath, ZwCommandGroup, ZwCommandGroup);
    for K := 0 to GetArrayLength(ZwCommands) - 1 do
      RegWriteStringValue(HKLM, CmdPath, ZwCommands[K], ZwCommands[K]);

    RegWriteStringValue(HKCU, AppPath, 'LOADER', 'SteelStructureSuite.dll');
    RegWriteDWordValue(HKCU, AppPath, 'MANAGED', 1);
    RegWriteDWordValue(HKCU, AppPath, 'LOADCTRLS', 13);
    RegWriteStringValue(HKCU, AppPath, 'DESCRIPTION', '参数化钢结构套件 (ZWCAD)');
    RegWriteStringValue(HKCU, GrpPath, ZwCommandGroup, ZwCommandGroup);
    for K := 0 to GetArrayLength(ZwCommands) - 1 do
      RegWriteStringValue(HKCU, CmdPath, ZwCommands[K], ZwCommands[K]);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    WriteZwCADRegistry;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  I: Integer;
  AppPath: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    for I := 0 to GetArrayLength(ZwCADLocales) - 1 do
    begin
      AppPath := ZwRegRoot + '\' + ZwCADVersion + '\' + ZwCADLocales[I] + '\Applications\' + ZwAppName;
      RegDeleteKeyIncludingSubkeys(HKLM, AppPath);
      RegDeleteKeyIncludingSubkeys(HKCU, AppPath);
    end;
  end;
end;

