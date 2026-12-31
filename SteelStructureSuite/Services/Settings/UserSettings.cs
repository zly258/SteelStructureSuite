using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using SteelStructureSuite.Domain.Enums;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace SteelStructureSuite.Services.Settings
{
    /// <summary>
    /// 用户界面设置持久化服务。
    ///
    /// 所有界面（出图设置、结构编辑、截面库、材料统计、构件管理）都通过本服务
    /// 读写“上次使用的设置”，重启 AutoCAD 后自动恢复，避免每次重复勾选。
    ///
    /// 存储位置：%APPDATA%\SteelStructureSuite\settings.json
    /// 存储格式：扁平字符串键值表（值统一以字符串保存，便于跨版本兼容）。
    /// </summary>
    public static class UserSettings
    {
        private static readonly object _sync = new object();
        private static Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static bool _loaded;

        private static string SettingsDirectory
        {
            get
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(root, "SteelStructureSuite");
            }
        }

        private static string SettingsFilePath => Path.Combine(SettingsDirectory, "settings.json");

        /// <summary>设置文件所在目录（供“打开设置目录”等命令使用）。</summary>
        public static string SettingsFolderPath => SettingsDirectory;

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            lock (_sync)
            {
                if (_loaded) return;
                _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    string path = SettingsFilePath;
                    if (File.Exists(path))
                    {
                        string json = File.ReadAllText(path, Encoding.UTF8);
                        Dictionary<string, string> map = ParseJsonMap(json);
                        if (map != null)
                        {
                            foreach (KeyValuePair<string, string> kv in map)
                            {
                                if (!string.IsNullOrEmpty(kv.Key) && kv.Value != null)
                                    _values[kv.Key] = kv.Value;
                            }
                        }
                    }
                }
                catch
                {
                    // 设置文件损坏时退回默认值，不影响插件正常使用。
                }
                _loaded = true;
            }
        }

        /// <summary>把内存中的设置写回磁盘。</summary>
        public static void Save()
        {
            lock (_sync)
            {
                EnsureLoaded();
                try
                {
                    Directory.CreateDirectory(SettingsDirectory);
                    string json = BuildJsonMap(_values);
                    string tmp = SettingsFilePath + ".tmp";
                    File.WriteAllText(tmp, json, Encoding.UTF8);
                    if (File.Exists(SettingsFilePath)) File.Delete(SettingsFilePath);
                    File.Move(tmp, SettingsFilePath);
                }
                catch
                {
                    // 写盘失败（例如只读配置目录）不应影响建模流程。
                }
            }
        }

        // ---------- 极简 JSON（扁平字符串字典）读写，避免引入额外程序集依赖 ----------

        private static string BuildJsonMap(Dictionary<string, string> map)
        {
            var sb = new StringBuilder();
            sb.Append('{');
            bool first = true;
            foreach (KeyValuePair<string, string> kv in map)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(EscapeJson(kv.Key)).Append("\":");
                sb.Append('"').Append(EscapeJson(kv.Value ?? string.Empty)).Append('"');
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static string EscapeJson(string value)
        {
            var sb = new StringBuilder(value.Length + 8);
            foreach (char ch in value)
            {
                switch (ch)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < ' ')
                        {
                            sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(ch);
                        }
                        break;
                }
            }
            return sb.ToString();
        }

        private static Dictionary<string, string> ParseJsonMap(string json)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(json)) return result;

            int i = 0;
            SkipWhitespace(json, ref i);
            if (i >= json.Length || json[i] != '{') return result;
            i++;

            while (true)
            {
                SkipWhitespace(json, ref i);
                if (i >= json.Length) break;
                if (json[i] == '}') break;
                if (json[i] == ',') { i++; continue; }
                if (json[i] != '"') break;

                string key = ReadJsonString(json, ref i);
                SkipWhitespace(json, ref i);
                if (i >= json.Length || json[i] != ':') break;
                i++;
                SkipWhitespace(json, ref i);
                string value = string.Empty;
                if (i < json.Length && json[i] == '"')
                {
                    value = ReadJsonString(json, ref i);
                }
                else
                {
                    int start = i;
                    while (i < json.Length && json[i] != ',' && json[i] != '}') i++;
                    value = json.Substring(start, i - start).Trim();
                }
                if (!string.IsNullOrEmpty(key)) result[key] = value;
            }

            return result;
        }

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        private static string ReadJsonString(string s, ref int i)
        {
            var sb = new StringBuilder();
            if (i >= s.Length || s[i] != '"') return sb.ToString();
            i++;
            while (i < s.Length)
            {
                char ch = s[i];
                if (ch == '"') { i++; break; }
                if (ch == '\\' && i + 1 < s.Length)
                {
                    i++;
                    char esc = s[i];
                    switch (esc)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 4 < s.Length)
                            {
                                int code = int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                                sb.Append((char)code);
                                i += 4;
                            }
                            break;
                        default: sb.Append(esc); break;
                    }
                    i++;
                    continue;
                }
                sb.Append(ch);
                i++;
            }
            return sb.ToString();
        }
        public static string GetString(string key, string defaultValue = "")
        {
            if (string.IsNullOrEmpty(key)) return defaultValue;
            EnsureLoaded();
            lock (_sync)
            {
                return _values.TryGetValue(key, out string v) ? v : defaultValue;
            }
        }

        public static void SetString(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            EnsureLoaded();
            lock (_sync)
            {
                if (value == null) _values.Remove(key);
                else _values[key] = value;
            }
        }

        public static bool GetBool(string key, bool defaultValue = false)
        {
            string v = GetString(key, defaultValue ? "1" : "0");
            return v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
        }

        public static void SetBool(string key, bool value) => SetString(key, value ? "1" : "0");

        public static int GetInt(string key, int defaultValue = 0)
        {
            string v = GetString(key, null);
            if (string.IsNullOrEmpty(v)) return defaultValue;
            return int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int r) ? r : defaultValue;
        }

        public static void SetInt(string key, int value) =>
            SetString(key, value.ToString(CultureInfo.InvariantCulture));

        public static double GetDouble(string key, double defaultValue = 0.0)
        {
            string v = GetString(key, null);
            if (string.IsNullOrEmpty(v)) return defaultValue;
            return double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double r) ? r : defaultValue;
        }

        public static void SetDouble(string key, double value) =>
            SetString(key, value.ToString("R", CultureInfo.InvariantCulture));

        /// <summary>获取各类型构件的默认位号前缀预设。</summary>
        public static string GetDefaultTagPrefix(ParametricStructureType type)
        {
            switch (type)
            {
                case ParametricStructureType.PortalFrame: return "PF";
                case ParametricStructureType.MultiSpanPortalFrame: return "MPF";
                case ParametricStructureType.BracedFrame: return "BF";
                case ParametricStructureType.DoubleTierFrame: return "PR";
                case ParametricStructureType.MultiBaySpaceFrame: return "SF";
                case ParametricStructureType.RoofTruss: return "RT";
                case ParametricStructureType.PipeBridgeTruss: return "PB";

                case ParametricStructureType.CantileverBracket: return "BK";
                case ParametricStructureType.SpacePlatform: return "PL";
                case ParametricStructureType.CantileverWalkway: return "WK";
                case ParametricStructureType.SpiralStair: return "SP";
                case ParametricStructureType.StraightStair: return "ST";
                case ParametricStructureType.SafetyCagedLadder: return "LD";
                case ParametricStructureType.HandrailGuardrail: return "HR";

                case ParametricStructureType.LinearSteelMember: return "MB";
                case ParametricStructureType.SteelColumn: return "GZ";
                case ParametricStructureType.SteelPlate: return "GB";
                case ParametricStructureType.ArcSteelMember: return "AM";
                case ParametricStructureType.SpiralSteelMember: return "SM";

                case ParametricStructureType.PipeCantileverSupport: return "GJC";
                case ParametricStructureType.PipeTriangularSupport: return "GJS";
                case ParametricStructureType.PipeLFrameSupport: return "GJL";
                case ParametricStructureType.PipeTFrameSupport: return "GJT";
                case ParametricStructureType.PipePortalSupport: return "GJM";
                case ParametricStructureType.PipeSingleRodHanger: return "GJD";
                case ParametricStructureType.PipeDoubleRodHanger: return "GJW";
                case ParametricStructureType.PipeTrunnionSupport: return "GJZ";
                case ParametricStructureType.PipeAdjustableSupport: return "GJK";

                case ParametricStructureType.VesselSupport: return "SD";
                case ParametricStructureType.TowerCircularPlatform: return "TP";
                case ParametricStructureType.VerticalVesselSkirt: return "SK";
                case ParametricStructureType.PipeShoeSupport: return "PS";
                case ParametricStructureType.TankRoofHandrail: return "TR";

                case ParametricStructureType.SubstationGantryFrame: return "GT";
                case ParametricStructureType.CableTrenchSupport: return "CT";
                case ParametricStructureType.CraneRunwayGirder: return "CR";
                case ParametricStructureType.CrossBracingFrame: return "XB";
                case ParametricStructureType.SubstationLightningMast: return "LM";
                case ParametricStructureType.SubstationEquipmentSupport: return "ES";
                case ParametricStructureType.SubstationBusbarBridge: return "BB";
                case ParametricStructureType.SubstationTransformerFirewallFrame: return "FW";
                case ParametricStructureType.SubstationGISPlatform: return "GP";
                case ParametricStructureType.SubstationTransformerGantry: return "TG";
                case ParametricStructureType.SubstationCapacitorRack: return "CRK";
                case ParametricStructureType.SubstationCableBridge: return "CB";
                case ParametricStructureType.GableEndWindColumnFrame: return "WC";
                case ParametricStructureType.MezzanineCompositeFrame: return "MZ";
                case ParametricStructureType.CrossoverStairBridge: return "COB";
                case ParametricStructureType.CantileverInspectionPlatform: return "CIP";
                case ParametricStructureType.HeatExchangerRackFrame: return "HER";
                case ParametricStructureType.FlareStackGuyedTower: return "FLR";
                case ParametricStructureType.ConveyorGalleryTruss: return "CGT";
                case ParametricStructureType.SpaceBarrelVaultTruss: return "BVT";
                case ParametricStructureType.SubstationSwitchyardAssembly: return "ZSY";
                case ParametricStructureType.IndustrialCorridorAssembly: return "ZCR";

                case ParametricStructureType.PlatformAssembly: return "ZP";
                case ParametricStructureType.ColumnRowAssembly: return "ZC";
                case ParametricStructureType.PipeRackAssembly: return "ZR";
                case ParametricStructureType.StairAssembly: return "ZS";
                case ParametricStructureType.PortalHallAssembly: return "ZH";
                case ParametricStructureType.WalkwayBridgeAssembly: return "ZW";
                case ParametricStructureType.EquipmentFrameAssembly: return "ZE";
                case ParametricStructureType.CanopyAssembly: return "ZN";

                default: return "SS";
            }
        }

        /// <summary>获取指定构件类型当前生效的位号前缀（优先返回用户修改后的自定义前缀）。</summary>
        public static string GetTagPrefix(ParametricStructureType type)
        {
            string key = "Renumber.Prefix." + type;
            string saved = GetString(key, null);
            return saved == null ? GetDefaultTagPrefix(type) : saved.Trim();
        }

        /// <summary>保存指定构件类型的自定义位号前缀。</summary>
        public static void SetTagPrefix(ParametricStructureType type, string prefix)
        {
            SetString("Renumber.Prefix." + type, (prefix ?? string.Empty).Trim());
        }

        /// <summary>按当前前缀预设、连接符与编号位数（默认 3 位，如 PF-001）格式化位号。</summary>
        public static string FormatTag(ParametricStructureType type, int sequenceNumber)
        {
            string prefix = GetTagPrefix(type);
            int digits = Math.Max(1, Math.Min(6, GetInt("Renumber.Digits", 3)));
            string sep = GetString("Renumber.Separator", "-");
            string numStr = Math.Max(0, sequenceNumber).ToString(new string('0', digits), CultureInfo.InvariantCulture);
            return string.IsNullOrEmpty(prefix) ? numStr : prefix + sep + numStr;
        }

        // ---------- 窗口几何（大小 / 位置）记忆 ----------

        /// <summary>清除全部界面记忆。截面库不受影响。</summary>
        public static void Reset()
        {
            lock (_sync)
            {
                _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _loaded = true;
                try
                {
                    if (File.Exists(SettingsFilePath)) File.Delete(SettingsFilePath);
                    string tmp = SettingsFilePath + ".tmp";
                    if (File.Exists(tmp)) File.Delete(tmp);
                }
                catch
                {
                    // 文件被占用时至少清空内存，下次启动不再读到旧值。
                }
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect lpRect);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(
            IntPtr hWnd, IntPtr hWndInsertAfter,
            int X, int Y, int cx, int cy, uint uFlags);

        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoZOrder = 0x0004;
        private const uint SwpNoActivate = 0x0010;
        private const uint SwpShowWindow = 0x0040;
        private const uint EventSystemForeground = 0x0003;
        private const uint EventSystemMinimizeEnd = 0x0017;
        private const uint WinEventOutOfContext = 0x0000;
        private const int SwRestore = 9;

        private delegate void WinEventDelegate(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(
            uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("user32.dll")]
        private static extern IntPtr GetLastActivePopup(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        // 仅监听当前宿主进程的窗口激活/还原事件，在 Win+D 恢复后将插件窗口拉回宿主前方，
        // 避免使用全局 Topmost 遮挡其他软件，并在无活动插件窗口时自动卸载钩子。
        private static readonly object _guardSync = new object();
        private static readonly List<Window> _activeModalWindows = new List<Window>();
        private static readonly List<Window> _activeModelessWindows = new List<Window>();
        private static int _activeHostModalScopeCount;
        private static IntPtr _foregroundHook;
        private static IntPtr _minimizeEndHook;
        private static int _guardReentry;
        // 必须保存为静态字段，防止委托被 GC 回收导致 Win32 回调崩溃。
        private static readonly WinEventDelegate _winEventProc = OnHostWinEvent;

        private sealed class DelegateDisposable : IDisposable
        {
            private Action _onDispose;
            public DelegateDisposable(Action onDispose) { _onDispose = onDispose; }
            public void Dispose()
            {
                Action action = System.Threading.Interlocked.Exchange(ref _onDispose, null);
                action?.Invoke();
            }
        }

        private sealed class Win32WindowOwner : System.Windows.Forms.IWin32Window
        {
            public IntPtr Handle { get; }
            public Win32WindowOwner(IntPtr handle) { Handle = handle; }
        }

        /// <summary>获取可供 WinForms 对话框（如 FolderBrowserDialog）绑定的 Owner 句柄包装。</summary>
        public static System.Windows.Forms.IWin32Window GetWin32Owner(Window window = null)
        {
            IntPtr hwnd = IntPtr.Zero;
            if (window != null)
            {
                try { hwnd = new WindowInteropHelper(window).Handle; } catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[UserSettings] " + exSilent1.Message); }
            }
            if (hwnd == IntPtr.Zero) hwnd = GetAutoCadMainWindowHandle();
            return hwnd != IntPtr.Zero ? new Win32WindowOwner(hwnd) : null;
        }

        /// <summary>为命令层直接打开的系统模态对话框（如 OpenFileDialog/MessageBox）启用 Win+D 恢复守卫。</summary>
        public static IDisposable BeginHostModalScope()
        {
            lock (_guardSync)
            {
                _activeHostModalScopeCount++;
                EnsureGuardHooksLocked();
            }
            return new DelegateDisposable(() =>
            {
                lock (_guardSync)
                {
                    if (_activeHostModalScopeCount > 0) _activeHostModalScopeCount--;
                    ReleaseGuardHooksIfIdleLocked();
                }
            });
        }

        private static IDisposable RegisterActiveWindow(Window window, bool isModal)
        {
            lock (_guardSync)
            {
                List<Window> list = isModal ? _activeModalWindows : _activeModelessWindows;
                if (!list.Contains(window)) list.Add(window);
                EnsureGuardHooksLocked();
            }

            // 统一兜底支持按 Esc 退出（冒泡阶段：仅在控件与窗口自带 IsCancel/KeyDown 未处理时触发，
            // 且焦点位于已展开的 ComboBox 下拉框内时不抢占收起操作）。
            System.Windows.Input.KeyEventHandler escHandler = null;
            escHandler = (s, e) =>
            {
                if (e.Handled || e.Key != System.Windows.Input.Key.Escape ||
                    System.Windows.Input.Keyboard.Modifiers != System.Windows.Input.ModifierKeys.None)
                    return;

                if (e.OriginalSource is DependencyObject dep && IsInsideOpenComboBox(dep))
                    return;

                e.Handled = true;
                try
                {
                    if (isModal)
                    {
                        try { window.DialogResult = false; }
                        catch (InvalidOperationException) { window.Close(); }
                    }
                    else
                    {
                        window.Close();
                    }
                }
                catch (System.Exception exSilent2) { System.Diagnostics.Trace.TraceWarning("[UserSettings] " + exSilent2.Message); }
            };
            window.KeyDown += escHandler;

            return new DelegateDisposable(() =>
            {
                try { window.KeyDown -= escHandler; } catch (System.Exception exSilent3) { System.Diagnostics.Trace.TraceWarning("[UserSettings] " + exSilent3.Message); }
                lock (_guardSync)
                {
                    if (isModal) _activeModalWindows.Remove(window);
                    else _activeModelessWindows.Remove(window);
                    ReleaseGuardHooksIfIdleLocked();
                }
            });
        }

        private static bool IsInsideOpenComboBox(DependencyObject source)
        {
            DependencyObject cur = source;
            while (cur != null)
            {
                if (cur is System.Windows.Controls.ComboBox cb && cb.IsDropDownOpen)
                    return true;
                try
                {
                    cur = cur is System.Windows.Media.Visual || cur is System.Windows.Media.Media3D.Visual3D
                        ? System.Windows.Media.VisualTreeHelper.GetParent(cur)
                        : LogicalTreeHelper.GetParent(cur);
                }
                catch
                {
                    break;
                }
            }
            return false;
        }

        private static void EnsureGuardHooksLocked()
        {
            if (_foregroundHook != IntPtr.Zero && _minimizeEndHook != IntPtr.Zero) return;
            uint pid;
            try { pid = GetCurrentProcessId(); }
            catch { return; }

            if (_foregroundHook == IntPtr.Zero)
            {
                _foregroundHook = SetWinEventHook(
                    EventSystemForeground, EventSystemForeground,
                    IntPtr.Zero, _winEventProc, pid, 0, WinEventOutOfContext);
            }
            if (_minimizeEndHook == IntPtr.Zero)
            {
                _minimizeEndHook = SetWinEventHook(
                    EventSystemMinimizeEnd, EventSystemMinimizeEnd,
                    IntPtr.Zero, _winEventProc, pid, 0, WinEventOutOfContext);
            }
        }

        private static void ReleaseGuardHooksIfIdleLocked()
        {
            if (_activeModalWindows.Count > 0 || _activeModelessWindows.Count > 0 || _activeHostModalScopeCount > 0)
                return;

            if (_foregroundHook != IntPtr.Zero)
            {
                try { UnhookWinEvent(_foregroundHook); } catch (System.Exception exSilent4) { System.Diagnostics.Trace.TraceWarning("[UserSettings] " + exSilent4.Message); }
                _foregroundHook = IntPtr.Zero;
            }
            if (_minimizeEndHook != IntPtr.Zero)
            {
                try { UnhookWinEvent(_minimizeEndHook); } catch (System.Exception exSilent5) { System.Diagnostics.Trace.TraceWarning("[UserSettings] " + exSilent5.Message); }
                _minimizeEndHook = IntPtr.Zero;
            }
        }

        private static void OnHostWinEvent(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            // 仅处理顶层窗口事件（OBJID_WINDOW == 0）
            if (idObject != 0 || hwnd == IntPtr.Zero) return;
            if (System.Threading.Interlocked.Exchange(ref _guardReentry, 1) != 0) return;

            try
            {
                IntPtr acadHwnd = GetAutoCadMainWindowHandle();
                if (eventType == EventSystemForeground && acadHwnd != IntPtr.Zero && hwnd != acadHwnd)
                    return;

                Window topModal = null;
                Window[] modelessSnapshot = null;
                bool hasHostModalScope;

                lock (_guardSync)
                {
                    // 清理已关闭的窗口引用，避免滞留
                    for (int i = _activeModalWindows.Count - 1; i >= 0; i--)
                    {
                        if (_activeModalWindows[i] == null) _activeModalWindows.RemoveAt(i);
                    }
                    for (int i = _activeModelessWindows.Count - 1; i >= 0; i--)
                    {
                        if (_activeModelessWindows[i] == null) _activeModelessWindows.RemoveAt(i);
                    }

                    if (_activeModalWindows.Count > 0)
                        topModal = _activeModalWindows[_activeModalWindows.Count - 1];
                    if (_activeModelessWindows.Count > 0)
                        modelessSnapshot = _activeModelessWindows.ToArray();
                    hasHostModalScope = _activeHostModalScopeCount > 0;
                    ReleaseGuardHooksIfIdleLocked();
                }

                if (topModal != null)
                {
                    RestoreAndRaiseWindow(topModal, activate: true);
                    // Windows 11 的 Win+D 动画结束常晚于首次前景切换，异步复核一次可避免 Z-order 再次被压回宿主背后。
                    try
                    {
                        topModal.Dispatcher.BeginInvoke(
                            System.Windows.Threading.DispatcherPriority.Background,
                            new Action(() => RestoreAndRaiseWindow(topModal, activate: true)));
                    }
                    catch (System.Exception exSilent6) { System.Diagnostics.Trace.TraceWarning("[UserSettings] " + exSilent6.Message); }
                    return;
                }

                if (hasHostModalScope && acadHwnd != IntPtr.Zero)
                {
                    IntPtr popup = GetLastActivePopup(acadHwnd);
                    if (popup != IntPtr.Zero && popup != acadHwnd && IsWindow(popup))
                        RestoreAndRaiseHandle(popup, activate: true);
                }

                if (modelessSnapshot != null)
                {
                    foreach (Window win in modelessSnapshot)
                    {
                        RestoreAndRaiseWindow(win, activate: false);
                    }
                }
            }
            catch
            {
                // 守卫回调异常不得影响 AutoCAD 主消息循环
            }
            finally
            {
                System.Threading.Interlocked.Exchange(ref _guardReentry, 0);
            }
        }

        private static void RestoreAndRaiseWindow(Window window, bool activate)
        {
            if (window == null || !window.IsLoaded) return;
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return;

                if (IsIconic(hwnd)) ShowWindow(hwnd, SwRestore);
                if (window.WindowState == WindowState.Minimized)
                    window.WindowState = WindowState.Normal;

                // 若该窗口自身打开了 MessageBox/文件对话框等子模态弹窗，优先置顶最顶层弹窗而非父窗口。
                IntPtr popup = GetLastActivePopup(hwnd);
                IntPtr target = (popup != IntPtr.Zero && IsWindow(popup)) ? popup : hwnd;
                RestoreAndRaiseHandle(target, activate);
            }
            catch (System.Exception exSilent7) { System.Diagnostics.Trace.TraceWarning("[UserSettings] " + exSilent7.Message); }
        }

        private static void RestoreAndRaiseHandle(IntPtr hwnd, bool activate)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return;
            if (IsIconic(hwnd)) ShowWindow(hwnd, SwRestore);

            uint flags = SwpNoMove | SwpNoSize | SwpShowWindow | (activate ? 0u : SwpNoActivate);
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, flags);
            if (activate)
            {
                BringWindowToTop(hwnd);
                SetForegroundWindow(hwnd);
            }
        }

        /// <summary>获取 AutoCAD 主窗口句柄，供双屏定位使用。</summary>
        private static IntPtr GetAutoCadMainWindowHandle()
        {
            try
            {
                if (AcadApp.MainWindow != null && AcadApp.MainWindow.Handle != IntPtr.Zero)
                    return AcadApp.MainWindow.Handle;
            }
            catch (System.Exception exSilent8) { System.Diagnostics.Trace.TraceWarning("[UserSettings] " + exSilent8.Message); }

            try
            {
                return Process.GetCurrentProcess().MainWindowHandle;
            }
            catch
            {
                return IntPtr.Zero;
            }
        }

        /// <summary>
        /// 在 AutoCAD 主窗口所在屏幕上以模态方式打开 WPF 窗口（显式禁用 AutoCAD 自身的注册表位置覆写），
        /// 并挂载 Win+D 恢复守卫防止窗口隐藏到宿主背后。
        /// </summary>
        public static bool? ShowModalWindowOnAutoCad(Window window)
        {
            if (window == null) return false;
            IntPtr acadHwnd = GetAutoCadMainWindowHandle();
            using (RegisterActiveWindow(window, isModal: true))
            {
                return AcadApp.ShowModalWindow(acadHwnd, window, false);
            }
        }

        /// <summary>
        /// 在父 WPF 窗口之上打开模态子窗口，确保绑定正确 Owner 并纳入 Win+D 恢复守卫。
        /// </summary>
        public static bool? ShowModalChildWindow(Window owner, Window child)
        {
            if (child == null) return false;
            if (owner != null && owner.IsLoaded && owner.IsVisible)
            {
                try { child.Owner = owner; } catch (System.Exception exSilent9) { System.Diagnostics.Trace.TraceWarning("[UserSettings] " + exSilent9.Message); }
            }
            else
            {
                IntPtr acadHwnd = GetAutoCadMainWindowHandle();
                if (acadHwnd != IntPtr.Zero)
                {
                    try { new WindowInteropHelper(child).Owner = acadHwnd; } catch (System.Exception exSilent10) { System.Diagnostics.Trace.TraceWarning("[UserSettings] " + exSilent10.Message); }
                }
            }

            using (RegisterActiveWindow(child, isModal: true))
            {
                return child.ShowDialog();
            }
        }

        /// <summary>
        /// 在 AutoCAD 主窗口所在屏幕上以非模态方式打开 WPF 窗口（显式禁用 AutoCAD 自身的注册表位置覆写），
        /// 并在关闭前纳入 Win+D 恢复守卫。
        /// </summary>
        public static void ShowModelessWindowOnAutoCad(Window window)
        {
            if (window == null) return;
            IDisposable registration = RegisterActiveWindow(window, isModal: false);
            EventHandler closedHandler = null;
            closedHandler = (s, e) =>
            {
                window.Closed -= closedHandler;
                registration.Dispose();
            };
            window.Closed += closedHandler;
            try
            {
                AcadApp.ShowModelessWindow(GetAutoCadMainWindowHandle(), window, false);
            }
            catch
            {
                window.Closed -= closedHandler;
                registration.Dispose();
                throw;
            }
        }

        /// <summary>
        /// 确保窗口始终弹出在 AutoCAD 主窗口当前所在的显示器上（支持双屏/多屏与异 DPI 缩放）。
        /// 若提供 key 且上次保存的位置仍在当前 AutoCAD 同一块屏幕内，则恢复上次位置；
        /// 若 AutoCAD 已切换至另一块屏幕或首次打开，则自动居中于 AutoCAD 主窗口。
        /// </summary>
        public static void AlignWindowToAutoCadScreen(Window window, string key = null)
        {
            if (window == null) return;

            // 先设为 Manual，避免 WPF 的 CenterScreen 强制把窗口拉回 Windows 主屏
            window.WindowStartupLocation = WindowStartupLocation.Manual;

            void ApplyPosition()
            {
                try
                {
                    IntPtr winHwnd = new WindowInteropHelper(window).Handle;
                    if (winHwnd == IntPtr.Zero) return;

                    IntPtr acadHwnd = GetAutoCadMainWindowHandle();
                    Screen cadScreen = acadHwnd != IntPtr.Zero
                        ? Screen.FromHandle(acadHwnd)
                        : Screen.PrimaryScreen;
                    System.Drawing.Rectangle work = cadScreen.WorkingArea;

                    if (!GetWindowRect(winHwnd, out NativeRect winRect)) return;
                    int winW = Math.Max(100, winRect.Right - winRect.Left);
                    int winH = Math.Max(100, winRect.Bottom - winRect.Top);

                    // 若窗口比当前屏工作区还大，先限制尺寸防止溢出
                    bool resizeNeeded = false;
                    if (winW > work.Width) { winW = work.Width; resizeNeeded = true; }
                    if (winH > work.Height) { winH = work.Height; resizeNeeded = true; }

                    int targetX;
                    int targetY;

                    if (!string.IsNullOrEmpty(key))
                    {
                        double savedPx = GetDouble(key + ".PX", double.NaN);
                        double savedPy = GetDouble(key + ".PY", double.NaN);
                        if (!double.IsNaN(savedPx) && !double.IsNaN(savedPy))
                        {
                            int sx = (int)Math.Round(savedPx);
                            int sy = (int)Math.Round(savedPy);
                            // 判断上次窗口中心是否仍在 AutoCAD 当前所在的同一块显示器内
                            System.Drawing.Point savedCenter = new System.Drawing.Point(sx + winW / 2, sy + winH / 2);
                            Screen savedScreen = Screen.FromPoint(savedCenter);
                            if (string.Equals(savedScreen.DeviceName, cadScreen.DeviceName, StringComparison.OrdinalIgnoreCase))
                            {
                                targetX = Clamp(sx, work.Left, Math.Max(work.Left, work.Right - winW));
                                targetY = Clamp(sy, work.Top, Math.Max(work.Top, work.Bottom - winH));
                                SetWindowPos(
                                    winHwnd, IntPtr.Zero, targetX, targetY,
                                    resizeNeeded ? winW : 0,
                                    resizeNeeded ? winH : 0,
                                    (resizeNeeded ? 0u : SwpNoSize) | SwpNoZOrder | SwpNoActivate);
                                return;
                            }
                        }
                    }

                    // 优先居中于 AutoCAD 主窗口，若主窗口不可用则居中于 AutoCAD 所在屏工作区
                    if (acadHwnd != IntPtr.Zero && GetWindowRect(acadHwnd, out NativeRect acadRect) &&
                        (acadRect.Right - acadRect.Left) > 200 && (acadRect.Bottom - acadRect.Top) > 200)
                    {
                        int acadCenterX = (acadRect.Left + acadRect.Right) / 2;
                        int acadCenterY = (acadRect.Top + acadRect.Bottom) / 2;
                        targetX = acadCenterX - winW / 2;
                        targetY = acadCenterY - winH / 2;
                    }
                    else
                    {
                        targetX = work.Left + (work.Width - winW) / 2;
                        targetY = work.Top + (work.Height - winH) / 2;
                    }

                    targetX = Clamp(targetX, work.Left, Math.Max(work.Left, work.Right - winW));
                    targetY = Clamp(targetY, work.Top, Math.Max(work.Top, work.Bottom - winH));

                    SetWindowPos(
                        winHwnd, IntPtr.Zero, targetX, targetY,
                        resizeNeeded ? winW : 0,
                        resizeNeeded ? winH : 0,
                        (resizeNeeded ? 0u : SwpNoSize) | SwpNoZOrder | SwpNoActivate);
                }
                catch
                {
                    // 定位异常时保持默认行为，不影响弹窗打开
                }
            }

            if (new WindowInteropHelper(window).Handle != IntPtr.Zero)
            {
                ApplyPosition();
            }
            else
            {
                EventHandler sourceHandler = null;
                sourceHandler = (s, e) =>
                {
                    window.SourceInitialized -= sourceHandler;
                    ApplyPosition();
                };
                window.SourceInitialized += sourceHandler;
            }

            // Loaded 时窗口已完成最终布局尺寸测量，再次对齐可消除 SizeToContent/异 DPI 导致的居中偏差
            RoutedEventHandler loadedHandler = null;
            loadedHandler = (s, e) =>
            {
                window.Loaded -= loadedHandler;
                ApplyPosition();
            };
            window.Loaded += loadedHandler;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        /// <summary>恢复窗口上次的尺寸与位置，并确保始终与 AutoCAD 位于同一显示器。</summary>
        public static void RestoreWindowState(Window window, string key)
        {
            if (window == null || string.IsNullOrEmpty(key)) return;
            double width = GetDouble(key + ".W", 0);
            double height = GetDouble(key + ".H", 0);

            if (width > 200) window.Width = width;
            if (height > 200) window.Height = height;

            AlignWindowToAutoCadScreen(window, key);
        }

        /// <summary>记录窗口当前的尺寸与物理屏幕位置（兼容多屏异 DPI）。</summary>
        public static void SaveWindowState(Window window, string key)
        {
            if (window == null || string.IsNullOrEmpty(key)) return;
            if (window.WindowState != WindowState.Normal) return;
            SetDouble(key + ".W", window.Width);
            SetDouble(key + ".H", window.Height);

            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out NativeRect rect))
            {
                SetDouble(key + ".PX", rect.Left);
                SetDouble(key + ".PY", rect.Top);
            }

            if (!double.IsInfinity(window.Left) && !double.IsNaN(window.Left))
            {
                SetDouble(key + ".X", window.Left);
                SetDouble(key + ".Y", window.Top);
            }
            Save();
        }

        /// <summary>获取三维建模与施工详图的图层、颜色、文字及标注样式配置。</summary>
        public static CadDisplaySettings GetCadDisplaySettings()
        {
            return new CadDisplaySettings
            {
                LayerModel3D = GetValidName("Cad.LayerModel3D", "SS_STEEL_3D"),
                ColorModel3D = ClampAci(GetInt("Cad.ColorModel3D", 140), 140),
                LinetypeModel3D = GetValidName("Cad.LinetypeModel3D", "Continuous"),
                LayerModelWire = GetValidName("Cad.LayerModelWire", "SS_STEEL_WIRE"),
                ColorModelWire = ClampAci(GetInt("Cad.ColorModelWire", 8), 8),
                LinetypeModelWire = GetValidName("Cad.LinetypeModelWire", "Continuous"),

                LayerVisible = GetValidName("Cad.LayerVisible", "SS_HLR_VISIBLE"),
                ColorVisible = ClampAci(GetInt("Cad.ColorVisible", 7), 7),
                LinetypeVisible = GetValidName("Cad.LinetypeVisible", "Continuous"),
                LayerHidden = GetValidName("Cad.LayerHidden", "SS_HLR_HIDDEN"),
                ColorHidden = ClampAci(GetInt("Cad.ColorHidden", 8), 8),
                LinetypeHidden = GetValidName("Cad.LinetypeHidden", "DASHED"),
                LayerAxis = GetValidName("Cad.LayerAxis", "SS_HLR_AXIS"),
                ColorAxis = ClampAci(GetInt("Cad.ColorAxis", 1), 1),
                LinetypeAxis = GetValidName("Cad.LinetypeAxis", "CENTER"),
                LayerDim = GetValidName("Cad.LayerDim", "SS_HLR_DIM"),
                ColorDim = ClampAci(GetInt("Cad.ColorDim", 3), 3),
                LinetypeDim = GetValidName("Cad.LinetypeDim", "Continuous"),
                LayerFrame = GetValidName("Cad.LayerFrame", "SS_HLR_FRAME"),
                ColorFrame = ClampAci(GetInt("Cad.ColorFrame", 7), 7),
                LinetypeFrame = GetValidName("Cad.LinetypeFrame", "Continuous"),

                TextStyleName = GetValidName("Cad.TextStyleName", "SS_SIMSUN_35_08"),
                TextFontName = GetValidName("Cad.TextFontName", "仿宋"),
                TextWidthFactor = ClampDouble(GetDouble("Cad.TextWidthFactor", 0.80), 0.3, 2.0),
                BaseTextHeightMm = ClampDouble(GetDouble("Cad.BaseTextHeightMm", 3.5), 1.5, 10.0),

                DimStyleName = GetValidName("Cad.DimStyleName", "SS_DIM_SIMSUN_35_08"),
                DimArrowSizeMm = ClampDouble(GetDouble("Cad.DimArrowSizeMm", 2.5), 0.8, 8.0),
                DimExtExceedMm = ClampDouble(GetDouble("Cad.DimExtExceedMm", 1.5), 0.5, 6.0),
                DimLineColor = ClampAciOrByLayer(GetInt("Cad.DimLineColor", 256), 256),
                DimTextColor = ClampAciOrByLayer(GetInt("Cad.DimTextColor", 256), 256)
            };
        }

        /// <summary>保存三维建模与施工详图的图层、颜色、文字及标注样式配置。</summary>
        private const string FavoriteStructuresKey = "Catalog.FavoriteStructures";

        /// <summary>获取用户收藏的常用参数化构件枚举名集合。</summary>
        public static HashSet<string> GetFavoriteStructureTypes()
        {
            string raw = GetString(FavoriteStructuresKey, string.Empty);
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(raw)) return set;
            foreach (string part in raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = part.Trim();
                if (!string.IsNullOrEmpty(trimmed)) set.Add(trimmed);
            }
            return set;
        }

        /// <summary>保存用户收藏的常用参数化构件枚举名集合。</summary>
        public static void SetFavoriteStructureTypes(IEnumerable<string> typeNames)
        {
            string joined = typeNames == null ? string.Empty : string.Join(",", typeNames);
            SetString(FavoriteStructuresKey, joined);
            Save();
        }

        private const string FavoriteConnectionsKey = "Catalog.FavoriteConnections";

        /// <summary>获取用户收藏的常用深化节点枚举名集合。</summary>
        public static HashSet<string> GetFavoriteConnectionTypes()
        {
            string raw = GetString(FavoriteConnectionsKey, string.Empty);
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(raw)) return set;
            foreach (string part in raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = part.Trim();
                if (!string.IsNullOrEmpty(trimmed)) set.Add(trimmed);
            }
            return set;
        }

        /// <summary>保存用户收藏的常用深化节点枚举名集合。</summary>
        public static void SetFavoriteConnectionTypes(IEnumerable<string> typeNames)
        {
            string joined = typeNames == null ? string.Empty : string.Join(",", typeNames);
            SetString(FavoriteConnectionsKey, joined);
            Save();
        }

        /// <summary>获取连续绘制与 SS_CORNER_JOINT 共用的自动连接设置（默认自动切分，兼容旧设置回显）。</summary>
        public static CornerJointSettings GetCornerJointSettings()
        {
            string modeStr = GetString("CornerJoint.Mode", nameof(CornerJointMode.AutoSplit));
            if (!Enum.TryParse(modeStr, true, out CornerJointMode mode))
                mode = CornerJointMode.AutoSplit;

            string splitStr = GetString("CornerJoint.SplitMethod", nameof(CornerSplitMethod.EqualSegments));
            if (!Enum.TryParse(splitStr, true, out CornerSplitMethod splitMethod))
                splitMethod = CornerSplitMethod.EqualSegments;

            return new CornerJointSettings
            {
                Mode = mode,
                ArcRadiusMm = ClampDouble(GetDouble("CornerJoint.ArcRadiusMm", 0.0), 0.0, 50000.0),
                SplitMethod = splitMethod,
                SplitSegments = Clamp(GetInt("CornerJoint.SplitSegments", 4), 2, 32),
                MaxChordLengthMm = ClampDouble(GetDouble("CornerJoint.MaxChordLengthMm", 150.0), 20.0, 2000.0),
                TurnAngleDeg = ClampDouble(GetDouble("CornerJoint.TurnAngleDeg", 15.0), 2.0, 60.0)
            };
        }

        /// <summary>保存连续绘制与 SS_CORNER_JOINT 共用的自动连接设置。</summary>
        public static void SaveCornerJointSettings(CornerJointSettings cfg)
        {
            if (cfg == null) return;
            SetString("CornerJoint.Mode", cfg.Mode.ToString());
            SetDouble("CornerJoint.ArcRadiusMm", ClampDouble(cfg.ArcRadiusMm, 0.0, 50000.0));
            SetString("CornerJoint.SplitMethod", cfg.SplitMethod.ToString());
            SetInt("CornerJoint.SplitSegments", Clamp(cfg.SplitSegments, 2, 32));
            SetDouble("CornerJoint.MaxChordLengthMm", ClampDouble(cfg.MaxChordLengthMm, 20.0, 2000.0));
            SetDouble("CornerJoint.TurnAngleDeg", ClampDouble(cfg.TurnAngleDeg, 2.0, 60.0));
            Save();
        }

        /// <summary>
        /// 建模完成后是否自动导出配套文件（详图 DWG + HTML 计算书）。默认关闭：计算书统一由「工程计算中心」(SS_CALC_CENTER，纯 HTML 不出图) 触发，详图由 SS_DRAWING 触发，
        /// 避免每个参数面板各自插入计算书入口造成重复与噪声。
        /// </summary>
        public static bool GetAutoExportCalcAfterModeling()
        {
            return GetBool("Calc.AutoExportAfterModeling", false);
        }

        public static void SetAutoExportCalcAfterModeling(bool value)
        {
            SetBool("Calc.AutoExportAfterModeling", value);
            Save();
        }

        public static void SaveCadDisplaySettings(CadDisplaySettings cfg)
        {
            if (cfg == null) return;
            SetString("Cad.LayerModel3D", SanitizeName(cfg.LayerModel3D, "SS_STEEL_3D"));
            SetInt("Cad.ColorModel3D", ClampAci(cfg.ColorModel3D, 140));
            SetString("Cad.LinetypeModel3D", SanitizeName(cfg.LinetypeModel3D, "Continuous"));
            SetString("Cad.LayerModelWire", SanitizeName(cfg.LayerModelWire, "SS_STEEL_WIRE"));
            SetInt("Cad.ColorModelWire", ClampAci(cfg.ColorModelWire, 8));
            SetString("Cad.LinetypeModelWire", SanitizeName(cfg.LinetypeModelWire, "Continuous"));

            SetString("Cad.LayerVisible", SanitizeName(cfg.LayerVisible, "SS_HLR_VISIBLE"));
            SetInt("Cad.ColorVisible", ClampAci(cfg.ColorVisible, 7));
            SetString("Cad.LinetypeVisible", SanitizeName(cfg.LinetypeVisible, "Continuous"));
            SetString("Cad.LayerHidden", SanitizeName(cfg.LayerHidden, "SS_HLR_HIDDEN"));
            SetInt("Cad.ColorHidden", ClampAci(cfg.ColorHidden, 8));
            SetString("Cad.LinetypeHidden", SanitizeName(cfg.LinetypeHidden, "DASHED"));
            SetString("Cad.LayerAxis", SanitizeName(cfg.LayerAxis, "SS_HLR_AXIS"));
            SetInt("Cad.ColorAxis", ClampAci(cfg.ColorAxis, 1));
            SetString("Cad.LinetypeAxis", SanitizeName(cfg.LinetypeAxis, "CENTER"));
            SetString("Cad.LayerDim", SanitizeName(cfg.LayerDim, "SS_HLR_DIM"));
            SetInt("Cad.ColorDim", ClampAci(cfg.ColorDim, 3));
            SetString("Cad.LinetypeDim", SanitizeName(cfg.LinetypeDim, "Continuous"));
            SetString("Cad.LayerFrame", SanitizeName(cfg.LayerFrame, "SS_HLR_FRAME"));
            SetInt("Cad.ColorFrame", ClampAci(cfg.ColorFrame, 7));
            SetString("Cad.LinetypeFrame", SanitizeName(cfg.LinetypeFrame, "Continuous"));

            SetString("Cad.TextStyleName", SanitizeName(cfg.TextStyleName, "SS_SIMSUN_35_08"));
            SetString("Cad.TextFontName", SanitizeName(cfg.TextFontName, "仿宋"));
            SetDouble("Cad.TextWidthFactor", ClampDouble(cfg.TextWidthFactor, 0.3, 2.0));
            SetDouble("Cad.BaseTextHeightMm", ClampDouble(cfg.BaseTextHeightMm, 1.5, 10.0));

            SetString("Cad.DimStyleName", SanitizeName(cfg.DimStyleName, "SS_DIM_SIMSUN_35_08"));
            SetDouble("Cad.DimArrowSizeMm", ClampDouble(cfg.DimArrowSizeMm, 0.8, 8.0));
            SetDouble("Cad.DimExtExceedMm", ClampDouble(cfg.DimExtExceedMm, 0.5, 6.0));
            SetInt("Cad.DimLineColor", ClampAciOrByLayer(cfg.DimLineColor, 256));
            SetInt("Cad.DimTextColor", ClampAciOrByLayer(cfg.DimTextColor, 256));
            Save();
        }

        // ---------- 连续放置与构件类型记忆设置 ----------

        public const string PlacementLastTypeKey = "Placement.LastType";
        public const string PlacementRecentTypesKey = "Placement.RecentTypes";
        public const string PlacementContinuousModeKey = "Placement.ContinuousMode";
        private const int MaxRecentPlacementTypes = 8;

        /// <summary>获取最近一次放置的构件类型名称（ParametricStructureType 枚举名）。</summary>
        public static string GetLastPlacementType()
        {
            string val = GetString(PlacementLastTypeKey, string.Empty);
            return string.IsNullOrWhiteSpace(val) ? string.Empty : val.Trim();
        }

        /// <summary>保存最近一次放置的构件类型名称。</summary>
        public static void SetLastPlacementType(string typeName)
        {
            string normalized = string.IsNullOrWhiteSpace(typeName) ? string.Empty : typeName.Trim();
            SetString(PlacementLastTypeKey, normalized);
            Save();
        }

        /// <summary>获取最近使用的构件类型名称列表（最多 8 项，去重且最新在前）。</summary>
        public static List<string> GetRecentPlacementTypes()
        {
            var result = new List<string>();
            string raw = GetString(PlacementRecentTypesKey, string.Empty);
            if (string.IsNullOrWhiteSpace(raw))
                return result;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] parts = raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length && result.Count < MaxRecentPlacementTypes; i++)
            {
                string item = parts[i].Trim();
                if (item.Length == 0) continue;
                if (seen.Add(item))
                    result.Add(item);
            }
            return result;
        }

        /// <summary>记录一个最近使用的构件类型名称（去重、置顶、最多保留 8 项并持久化）。</summary>
        public static void RecordRecentPlacementType(string typeName)
        {
            if (string.IsNullOrWhiteSpace(typeName))
                return;

            string normalized = typeName.Trim();
            List<string> list = GetRecentPlacementTypes();
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (string.Equals(list[i], normalized, StringComparison.OrdinalIgnoreCase))
                    list.RemoveAt(i);
            }

            list.Insert(0, normalized);
            while (list.Count > MaxRecentPlacementTypes)
                list.RemoveAt(list.Count - 1);

            SetString(PlacementRecentTypesKey, string.Join(",", list.ToArray()));
            Save();
        }

        /// <summary>获取连续放置模式开关（默认 true）。</summary>
        public static bool GetContinuousPlacementMode() => GetBool(PlacementContinuousModeKey, true);

        /// <summary>保存连续放置模式开关。</summary>
        public static void SetContinuousPlacementMode(bool enabled)
        {
            SetBool(PlacementContinuousModeKey, enabled);
            Save();
        }

        private static string GetValidName(string key, string fallback)
        {
            string val = GetString(key, fallback);
            return SanitizeName(val, fallback);
        }

        private static string SanitizeName(string val, string fallback)
        {
            if (string.IsNullOrWhiteSpace(val)) return fallback;
            return val.Trim();
        }

        private static short ClampAci(int val, short fallback)
            => (val >= 1 && val <= 255) ? (short)val : fallback;

        private static short ClampAciOrByLayer(int val, short fallback)
            => (val == 256 || (val >= 1 && val <= 255)) ? (short)val : fallback;

        private static double ClampDouble(double val, double min, double max)
            => (double.IsNaN(val) || double.IsInfinity(val)) ? min : Math.Max(min, Math.Min(max, val));
    }

    /// <summary>
    /// 建模与出图图层、颜色、文字及标注样式配置。
    /// </summary>
    public sealed class CadDisplaySettings
    {
        public string LayerModel3D { get; set; } = "SS_STEEL_3D";
        public short ColorModel3D { get; set; } = 140;
        public string LinetypeModel3D { get; set; } = "Continuous";
        public string LayerModelWire { get; set; } = "SS_STEEL_WIRE";
        public short ColorModelWire { get; set; } = 8;
        public string LinetypeModelWire { get; set; } = "Continuous";

        public string LayerVisible { get; set; } = "SS_HLR_VISIBLE";
        public short ColorVisible { get; set; } = 7;
        public string LinetypeVisible { get; set; } = "Continuous";
        public string LayerHidden { get; set; } = "SS_HLR_HIDDEN";
        public short ColorHidden { get; set; } = 8;
        public string LinetypeHidden { get; set; } = "DASHED";
        public string LayerAxis { get; set; } = "SS_HLR_AXIS";
        public short ColorAxis { get; set; } = 1;
        public string LinetypeAxis { get; set; } = "CENTER";
        public string LayerDim { get; set; } = "SS_HLR_DIM";
        public short ColorDim { get; set; } = 3;
        public string LinetypeDim { get; set; } = "Continuous";
        public string LayerFrame { get; set; } = "SS_HLR_FRAME";
        public short ColorFrame { get; set; } = 7;
        public string LinetypeFrame { get; set; } = "Continuous";

        public string TextStyleName { get; set; } = "SS_SIMSUN_35_08";
        public string TextFontName { get; set; } = "仿宋";
        public double TextWidthFactor { get; set; } = 0.80;
        public double BaseTextHeightMm { get; set; } = 3.5;

        public string DimStyleName { get; set; } = "SS_DIM_SIMSUN_35_08";
        public double DimArrowSizeMm { get; set; } = 2.5;
        public double DimExtExceedMm { get; set; } = 1.5;
        public short DimLineColor { get; set; } = 256;
        public short DimTextColor { get; set; } = 256;

        public static CadDisplaySettings CreateDefault() => new CadDisplaySettings();
    }
}



