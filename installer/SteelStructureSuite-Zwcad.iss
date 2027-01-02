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
;    <ZWCAD 安装目录>\SteelStructureSuite\Resources\... ← 赞助二维码等资源
;
;  自动加载注册表项：
;    HKLM|HKCU\SOFTWARE\ZWSOFT\ZWCAD\<版本>\<语言>\Applications\SteelStructureSuite
;      LOADER    = SteelStructureSuite.dll
;      MANAGED   = 1
;      LOADCTRLS = 14 (0x0E = 2 启动时加载 + 4 调用命令时加载 + 8 按需请求加载)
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
  #define AppVersion "2.6.3"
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
Source: "..\SteelStructureSuite\Resources\alipay_qr.png"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Resources"; Flags: ignoreversion
Source: "..\docs\UserManual.md"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Help"; Flags: ignoreversion
Source: "..\docs\UserManual.html"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Help"; Flags: ignoreversion
Source: "..\docs\images\components\*.png"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\images\components"; Flags: ignoreversion
Source: "..\docs\images\connections\*.png"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\images\connections"; Flags: ignoreversion
Source: "..\dsl\library-root.txt"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Library\Dsl"; Flags: ignoreversion
Source: "..\dsl\*.dsl.json"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Library\Dsl"; Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist
Source: "..\dsl\*.parameters.json"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Library\Dsl"; Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist
Source: "..\dsl\*.png"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Library\Dsl"; Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist
Source: "..\images\*.png"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Library\Dsl\Thumbnails"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\LICENSE"; DestDir: "{code:ZwCADDir}\SteelStructureSuite\Help"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\使用说明"; Filename: "{sys}\notepad.exe"; Parameters: """{code:ZwCADDir}\SteelStructureSuite\Help\UserManual.md"""

[UninstallDelete]
; 清理 ZWCAD 安装目录里属于本插件的文件
Type: files; Name: "{code:ZwCADDir}\SteelStructureSuite.dll"
Type: files; Name: "{code:ZwCADDir}\SteelStructureSuite.pdb"
Type: dirifempty; Name: "{code:ZwCADDir}\SteelStructureSuite\Data"
Type: dirifempty; Name: "{code:ZwCADDir}\SteelStructureSuite\Help"
Type: dirifempty; Name: "{code:ZwCADDir}\SteelStructureSuite\Resources"
Type: dirifempty; Name: "{code:ZwCADDir}\SteelStructureSuite\Library\Dsl"
Type: dirifempty; Name: "{code:ZwCADDir}\SteelStructureSuite\Library"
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
  { BEGIN_ZW_COMMANDS }
  ZwCommandList :=
    'SS_ABOUT SS_ACC_PLATFORM SS_ADDBASE SS_AFRAME_GANTRY SS_ALIGN ' +
    'SS_ANGLE_ROOF_TRUSS SS_ARC SS_ARRAY SS_ASSEMBLY_LIBRARY SS_BARREL_VAULT ' +
    'SS_BATCHDRAW SS_BATCH_EDIT SS_BATCH_MATERIAL SS_BATCH_SECTION SS_BATCH_TAKEOFF ' +
    'SS_BEAM_STRING SS_BELT_TRUSS SS_BLAST_FURNACE SS_BOILER_STEEL_FRAME SS_BOM ';
  ZwCommandList := ZwCommandList +
    'SS_BOXGIRDER SS_BRACE SS_BRACED SS_BRACKET SS_BRB_FRAME ' +
    'SS_BRIDGE_BOXGIRDER SS_BRIDGE_BOXGIRDER_MULTI SS_BRIDGE_BOXGIRDER_SINGLE SS_BRIDGE_BOXGIRDER_STREAM SS_BRIDGE_PIER_CAP ' +
    'SS_BRIDGE_TIEDARCH SS_BRIDGE_TRUSSGIRDER SS_BULK_TRANSFER_FRAME SS_BUSBAR_SUPPORT SS_CABLE_BRIDGE ' +
    'SS_CABLE_PYLON SS_CABLE_RACK SS_CALC_CENTER SS_CANTILEVER_PLAT SS_CAPACITOR_RACK ';
  ZwCommandList := ZwCommandList +
    'SS_CATALOG_MODAL SS_CAT_CHEM SS_CAT_FRAME SS_CAT_PIPE SS_CAT_PLATFORM ' +
    'SS_CAT_POWER SS_CAT_SPECIAL SS_CAT_STEEL SS_CAT_ZONE SS_CHIMNEY ' +
    'SS_COAL_BUNKER SS_COLDBOX_FRAME SS_COLUMN SS_COMPOSITE_BEAM SS_COMPOSITE_GIRDER_BRIDGE ' +
    'SS_COMP_BATCH_REPORT SS_COMP_BOXBEAM SS_COMP_CHIMNEY SS_COMP_GRID SS_COMP_LATTICE ';
  ZwCommandList := ZwCommandList +
    'SS_COMP_MONORAIL SS_COMP_PURLIN SS_COMP_SILO SS_COMP_SKID SS_CONNECT_SETTINGS ' +
    'SS_CONN_BASEPLATE SS_CONN_BASE_ENCASED SS_CONN_BASE_PIN SS_CONN_BASE_SKEY SS_CONN_BASE_SOCKET ' +
    'SS_CONN_BEAMSPLICE SS_CONN_BEAM_COPE SS_CONN_BEAM_EP_SPL SS_CONN_BEAM_HAUNCH SS_CONN_BEARING ' +
    'SS_CONN_BOLTED_SPHERE SS_CONN_BOX_INT_DIA SS_CONN_BOX_THRU_DIA SS_CONN_BRACE_BRB SS_CONN_BRACE_PIN ';
  ZwCommandList := ZwCommandList +
    'SS_CONN_BS SS_CONN_CANTILEVER SS_CONN_CAST_HUB SS_CONN_CATALOG SS_CONN_CB ' +
    'SS_CONN_CFST_RING SS_CONN_COLSPLICE SS_CONN_COL_TRANSITION SS_CONN_CORBEL SS_CONN_CR ' +
    'SS_CONN_CRANE_BRAKE SS_CONN_CRANE_CLAMP SS_CONN_CS SS_CONN_DA SS_CONN_DAMPER_EAR ' +
    'SS_CONN_DBLANGLE SS_CONN_DETAIL SS_CONN_DXF SS_CONN_EB SS_CONN_ECC_LINK ';
  ZwCommandList := ZwCommandList +
    'SS_CONN_EDIT SS_CONN_EMBEDBASE SS_CONN_EMBED_ANCHOR SS_CONN_ENDPLATE SS_CONN_EP ' +
    'SS_CONN_FLANGE_PL SS_CONN_FLUSH_EP SS_CONN_GP SS_CONN_GUSSET SS_CONN_H_WEAK_AXIS ' +
    'SS_CONN_KNEE_BRACE SS_CONN_KT SS_CONN_KTJOINT SS_CONN_PIPE_FLANGE SS_CONN_PURLIN_BRACKET ' +
    'SS_CONN_PURLIN_LAP SS_CONN_RBS_DOGBONE SS_CONN_RENUMBER SS_CONN_REPORT SS_CONN_RG ';
  ZwCommandList := ZwCommandList +
    'SS_CONN_RHS_JOINT SS_CONN_RIDGE SS_CONN_SHEARPLATE SS_CONN_SP SS_CONN_SPHERE_NODE ' +
    'SS_CONN_STIFFENER SS_CONN_SYNC SS_CONN_TUBE_KK SS_CONN_TUBE_YX SS_CONN_URIB_CUTOUT ' +
    'SS_CONN_WB SS_CONN_WEB_OPENING SS_CONN_WELDBOLT SS_CONN_WELDED_SPHERE SS_CONN_XBRACE_CROSS ' +
    'SS_CONVEYOR_TRUSS SS_CORNER_JOINT SS_CRANE_BEAM SS_CRANE_PORTAL SS_CRANE_TRUSS_BRAKE ';
  ZwCommandList := ZwCommandList +
    'SS_CROSSOVER_BRIDGE SS_CURTAIN_WALL SS_DIAG_GRID SS_DOUBLE SS_DRAWCFG ' +
    'SS_DRAWING SS_DROPZ0 SS_DSL_APPLY SS_DSL_APPLY_GEOMETRY SS_DSL_BATCH_GEOMETRY_TEST SS_DSL_BATCH_TEST SS_DSL_BUILD SS_DSL_CHECK_GEOMETRY SS_DSL_DRYRUN SS_DSL_EDIT_PARAMETRIC SS_DSL_EXPORT_CAP SS_DSL_PLACE_PARAMETRIC ' +
    'SS_DSL_EXPORT_SELECTION SS_DSL_LIBRARY SS_DSL_MANUAL_BATCH_TEST SS_DSL_PLACE SS_DSL_VERIFY_STEP SS_DSTV_EXPORT ' +
    'SS_DWGMERGE SS_EBF_FRAME SS_EDIT SS_EQUIP_SUPPORT SS_ESP_SCR_FRAME ';
  ZwCommandList := ZwCommandList +
    'SS_ESS_PLATFORM SS_ETC_GANTRY SS_EXCHANGER_RACK SS_EXPLODE_ZONE SS_EXPORT_PDF ' +
    'SS_FIREWALL_FRAME SS_FLARE_TOWER SS_FLEX_PV SS_FOOTBRIDGE SS_FURNACE_FRAME ' +
    'SS_GA_DRAW SS_GABLE_COLUMN SS_GALLERY_CAPTURE_UIS SS_GALLERY_CONN_STEP SS_GALLERY_COUNT SS_GALLERY_CROP_IMAGES ' +
    'SS_GALLERY_DETAIL_DRAW SS_GALLERY_LIGHT_BG SS_GALLERY_ONE SS_GALLERY_PLATE_PRESET_STEP SS_GALLERY_RESTORE_BG ';
  ZwCommandList := ZwCommandList +
    'SS_GALLERY_RIBBON SS_GALLERY_SNAPSHOT SS_GALLERY_STEP SS_GALLERY_TAKEOFF_TEST SS_GANTRY ' +
    'SS_GANTRY_500KV SS_GANTRY_BLZ1 SS_GANTRY_DZ1 SS_GANTRY_GDB SS_GANTRY_GL1 ' +
    'SS_GANTRY_GT SS_GANTRY_GZ1 SS_GANTRY_GZ2 SS_GIS_PLATFORM SS_GRATING_LAYOUT ' +
    'SS_GRID SS_GRID2D SS_GRID3D SS_GRID_BEAMS SS_GRID_BRACES ';
  ZwCommandList := ZwCommandList +
    'SS_GRID_COLUMNS SS_GRID_DETACH SS_GRID_EDIT SS_GRID_PLATFORM SS_GRID_SYNC ' +
    'SS_GROUP SS_HANDRAIL SS_HELP SS_HIGHLOW_PORTAL SS_HONEYCOMB_GRID ' +
    'SS_INTERNAL_RUN SS_KNEE_BRACE SS_LADDER SS_LATTICECOL SS_LIGHTNING_MAST ' +
    'SS_LINE2STEEL SS_LINEAR_CHAIN SS_LINE_TO_PLATE SS_LOADING_RACK SS_MANAGER ';
  ZwCommandList := ZwCommandList +
    'SS_MATCH SS_MEMBER SS_MEZZANINE SS_MONORAIL SS_MULTIPORTAL ' +
    'SS_MULTI_PIPERACK SS_OFFSHORE_JACKET SS_OUTRIGGER_TRUSS SS_OVERRULE_OFF SS_OVERRULE_ON ' +
    'SS_PANEL SS_PARAM_CATALOG SS_PIPEBRIDGE SS_PIPESHOE SS_PIPE_SADDLE ' +
    'SS_PLATE SS_PLATE_HOPPER SS_PLATE_NEST SS_PLATE_TROUGH SS_PLATE_WAVE ';
  ZwCommandList := ZwCommandList +
    'SS_PLATE_WEIR SS_PLATFORM SS_PORTAL SS_PS_ADJUSTABLE SS_PS_ANCHOR ' +
    'SS_PS_CANTILEVER SS_PS_CONSTSPRING SS_PS_CRYO SS_PS_DOUBLEROD SS_PS_GUIDE ' +
    'SS_PS_LFRAME SS_PS_PORTAL SS_PS_PTFE SS_PS_RISER SS_PS_RODHANGER ' +
    'SS_PS_SPRING SS_PS_SWAY SS_PS_SWAYBRACE SS_PS_TFRAME SS_PS_TRIANGLE ';
  ZwCommandList := ZwCommandList +
    'SS_PS_TRUNNION SS_PURLIN SS_PV_FIXED SS_PV_TRACKER SS_REBAR_DECK ' +
    'SS_RENUMBER SS_REPEAT_LAST SS_RESETSETTINGS SS_RIBBON SS_RIDGE_VENT ' +
    'SS_ROOF_BRACING SS_ROOF_LADDER SS_ROOF_SKYLIGHT SS_SADDLE SS_SAG_ROD ' +
    'SS_SAVETEMPLATE SS_SECTIONS SS_SECTION_DRAW SS_SECTION_DRAW_LINE SS_SETTINGS ';
  ZwCommandList := ZwCommandList +
    'SS_SIGN_GANTRY SS_SILO SS_SINGLE_SLOPE_PORTAL SS_SKID SS_SKIRT ' +
    'SS_SKYLIGHT_PORTAL SS_SLAB_SPIRAL_STAIR SS_SPACEFRAME SS_SPACEGRID SS_SPHERICAL_DOME ' +
    'SS_SPHERICAL_TANK_LEG SS_SPIRAL SS_STAIR SS_STAIR_STRAIGHT SS_STANDARDS ' +
    'SS_STEEL_GUTTER SS_STEPPED_LATTICE_COL SS_STORAGE_TANK SS_SUPPORT_TO_2D SS_TANK_RAIL ';
  ZwCommandList := ZwCommandList +
    'SS_TEMPLATES SS_TIE_STRUT SS_TOWER_500KV SS_TOWER_PLAT SS_TRANSFER_GIRDER ' +
    'SS_TRANSFER_TRUSS SS_TRANSMISSION_TOWER SS_TRAP_PIPE_TRUSS SS_TRIM_MEMBER SS_BREAK_MEMBER SS_CUT_MEMBER SS_DRILL_MEMBER SS_SLOT_MEMBER SS_NOTCH_MEMBER SS_RECT_SLOT_MEMBER SS_TRI_GRID ' +
    'SS_TRI_PIPE_TRUSS SS_TRUSS SS_UNGROUP SS_WALKWAY SS_WALL_GIRT ' +
    'SS_WIND_COLUMN SS_WIND_TOWER SS_XBRACE SS_XFMR_GANTRY SS_ZONE_CANOPY ';
  ZwCommandList := ZwCommandList +
    'SS_ZONE_COLROW SS_ZONE_CORRIDOR SS_ZONE_EQFRAME SS_ZONE_HALL SS_ZONE_PIPERACK ' +
    'SS_ZONE_PLATFORM SS_ZONE_STAIR SS_ZONE_SWITCHYARD SS_ZONE_WALKWAY';
  { END_ZW_COMMANDS }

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
    RegWriteDWordValue(HKLM, AppPath, 'LOADCTRLS', 14);
    RegWriteStringValue(HKLM, AppPath, 'DESCRIPTION', '参数化钢结构套件 (ZWCAD)');
    RegWriteStringValue(HKLM, GrpPath, ZwCommandGroup, ZwCommandGroup);
    for K := 0 to GetArrayLength(ZwCommands) - 1 do
      RegWriteStringValue(HKLM, CmdPath, ZwCommands[K], ZwCommands[K]);

    RegWriteStringValue(HKCU, AppPath, 'LOADER', 'SteelStructureSuite.dll');
    RegWriteDWordValue(HKCU, AppPath, 'MANAGED', 1);
    RegWriteDWordValue(HKCU, AppPath, 'LOADCTRLS', 14);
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

