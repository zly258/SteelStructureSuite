using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
#if !ZWCAD && !ZWCAD_BUILD
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
#endif

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// AutoCAD AsdkHlrApi Native Shim 动态加载客户端。
    /// 自动按 Application.Version.Major (23/24/25) 加载 HlrShim_R23/R24/R25.dll，
    /// 兼容 net48 (AutoCAD 2019-2024) 与 net8.0-windows (AutoCAD 2025-2026)。
    /// 支持后台 new Database() 与单视图隐藏线开关；在 ZWCAD 编译或运行环境下安全返回 false。
    /// </summary>
    public sealed class AsdkHlrNativeClient
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct HlrViewParams
        {
            public double TargetX;
            public double TargetY;
            public double TargetZ;

            public double ViewDirX;
            public double ViewDirY;
            public double ViewDirZ;

            public double UpDirX;
            public double UpDirY;
            public double UpDirZ;

            public double OffsetX;
            public double OffsetY;

            public int IncludeHidden;
            public int HideTangents;
            public int UniteSolids;
            public int HonorInternals;
            public int FlattenToXY;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HlrRunResult
        {
            public int VisibleCount;
            public int HiddenCount;
            public int SkippedCount;
            public int AcadErrorStatus;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int EnsureLoadedDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int ProjectToBtrDelegate(
            IntPtr targetBtrPtr,
            IntPtr[] entityPtrs,
            int entityCount,
            ref HlrViewParams viewParams,
            [MarshalAs(UnmanagedType.LPWStr)] string visibleLayer,
            [MarshalAs(UnmanagedType.LPWStr)] string hiddenLayer,
            out HlrRunResult result);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void CleanCacheDelegate();

        private readonly EnsureLoadedDelegate _ensureLoaded;
        private readonly ProjectToBtrDelegate _projectToBtr;
        private readonly CleanCacheDelegate _cleanCache;

        public int LoadedArxMajor { get; }
        public string LoadedDllPath { get; }

        private AsdkHlrNativeClient(
            int arxMajor,
            string dllPath,
            EnsureLoadedDelegate ensureLoaded,
            ProjectToBtrDelegate projectToBtr,
            CleanCacheDelegate cleanCache)
        {
            LoadedArxMajor = arxMajor;
            LoadedDllPath = dllPath;
            _ensureLoaded = ensureLoaded;
            _projectToBtr = projectToBtr;
            _cleanCache = cleanCache;
        }

        /// <summary>
        /// 尝试按当前 AutoCAD 大版本加载对应的 HlrShim_RXX.dll。
        /// 在 ZWCAD 或缺失 DLL 时返回 false，便于上层优雅降级。
        /// </summary>
        public static bool TryCreate(out AsdkHlrNativeClient client, out string error, string nativeFolder = null)
        {
            client = null;
            error = null;

#if ZWCAD || ZWCAD_BUILD
            error = "当前为 ZWCAD 构建，AsdkHlrApi 原生消隐仅支持 AutoCAD。";
            return false;
#else
            int major;
            try
            {
                major = Application.Version.Major;
            }
            catch (Exception ex)
            {
                error = "无法读取宿主版本号（非 AutoCAD 环境）: " + ex.Message;
                return false;
            }

            if (major != 23 && major != 24 && major != 25)
            {
                error = $"当前宿主主版本 R{major} 不在 HlrShim 支持范围 (R23/R24/R25)。";
                return false;
            }

            string baseDir = nativeFolder;
            if (string.IsNullOrWhiteSpace(baseDir))
            {
                string asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "";
                string subNative = Path.Combine(asmDir, "native");
                baseDir = Directory.Exists(subNative) ? subNative : asmDir;
            }

            string dllPath = Path.Combine(baseDir, $"HlrShim_R{major}.dll");
            if (!File.Exists(dllPath))
            {
                error = $"未找到原生 HLR 模块: {dllPath}";
                return false;
            }

            try
            {
                // 必须在 LoadLibrary(HlrShim_RXX.dll) 之前通过 ObjectARX DynamicLinker 加载 AsdkHlrApiXX.dbx！
                // 否则 Windows 加载器会因导入表直接映射 dbx，跳过 acrxEntryPoint(kInitAppMsg)，
                // 导致协议扩展未注册并在运行时触发 “Protocol Extension '' not found.” 致命错误。
                string dbxName = $"AsdkHlrApi{major}.dbx";
                string localDbxPath = Path.Combine(baseDir, dbxName);
                var dynamicLinker = Autodesk.AutoCAD.Runtime.SystemObjects.DynamicLinker;
                if (!dynamicLinker.IsModuleLoaded(dbxName))
                {
                    bool dbxLoaded = false;
                    try
                    {
                        dynamicLinker.LoadModule(dbxName, false, true);
                        dbxLoaded = dynamicLinker.IsModuleLoaded(dbxName);
                    }
                    catch
                    {
                        dbxLoaded = false;
                    }

                    if (!dbxLoaded && File.Exists(localDbxPath))
                    {
                        try
                        {
                            dynamicLinker.LoadModule(localDbxPath, false, true);
                            dbxLoaded = dynamicLinker.IsModuleLoaded(dbxName);
                        }
                        catch
                        {
                            dbxLoaded = false;
                        }
                    }

                    if (!dbxLoaded && !dynamicLinker.IsModuleLoaded(dbxName))
                    {
                        error = $"无法通过 DynamicLinker 加载 {dbxName}（已尝试宿主目录与 {localDbxPath}）。";
                        return false;
                    }
                }

                IntPtr libHandle = LoadNativeLibrary(dllPath);
                if (libHandle == IntPtr.Zero)
                {
                    error = $"加载失败: {dllPath} (Win32Error={Marshal.GetLastWin32Error()})";
                    return false;
                }

                var ensureLoaded = GetExport<EnsureLoadedDelegate>(libHandle, "hlr_shim_ensure_loaded");
                var projectToBtr = GetExport<ProjectToBtrDelegate>(libHandle, "hlr_shim_project_to_btr");
                var cleanCache = GetExport<CleanCacheDelegate>(libHandle, "hlr_shim_clean_cache");

                int loadStatus = ensureLoaded();
                if (loadStatus != 0)
                {
                    error = $"AsdkHlrApi{major}.dbx 加载失败 (status={loadStatus})。";
                    return false;
                }

                client = new AsdkHlrNativeClient(major, dllPath, ensureLoaded, projectToBtr, cleanCache);
                return true;
            }
            catch (Exception ex)
            {
                error = $"初始化 HlrShim_R{major}.dll 异常: {ex.Message}";
                return false;
            }
#endif
        }

#if !ZWCAD && !ZWCAD_BUILD
        /// <summary>
        /// 将一组 Solid3d（或其它 Entity）投影到已以 ForWrite 打开的 targetBtr 中。
        /// </summary>
        public HlrRunResult ProjectSolidsToBlock(
            BlockTableRecord targetBtr,
            IList<Entity> sourceEntities,
            Point3d target,
            Vector3d viewDir,
            Vector3d upDir,
            Point2d offset2d,
            bool includeHidden,
            string visibleLayer = "SS_VISIBLE",
            string hiddenLayer = "SS_HIDDEN",
            bool hideTangents = true,
            bool uniteSolids = false)
        {
            if (targetBtr == null) throw new ArgumentNullException(nameof(targetBtr));
            if (sourceEntities == null || sourceEntities.Count == 0) return default;

            var ptrs = new IntPtr[sourceEntities.Count];
            int count = 0;
            for (int i = 0; i < sourceEntities.Count; i++)
            {
                var ent = sourceEntities[i];
                if (ent != null && !ent.IsDisposed && ent.UnmanagedObject != IntPtr.Zero)
                {
                    ptrs[count++] = ent.UnmanagedObject;
                }
            }
            if (count == 0) return default;

            var viewParams = new HlrViewParams
            {
                TargetX = target.X,
                TargetY = target.Y,
                TargetZ = target.Z,
                ViewDirX = viewDir.X,
                ViewDirY = viewDir.Y,
                ViewDirZ = viewDir.Z,
                UpDirX = upDir.X,
                UpDirY = upDir.Y,
                UpDirZ = upDir.Z,
                OffsetX = offset2d.X,
                OffsetY = offset2d.Y,
                IncludeHidden = includeHidden ? 1 : 0,
                HideTangents = hideTangents ? 1 : 0,
                UniteSolids = uniteSolids ? 1 : 0,
                HonorInternals = 0,
                FlattenToXY = 1
            };

            int status = _projectToBtr(
                targetBtr.UnmanagedObject,
                ptrs,
                count,
                ref viewParams,
                visibleLayer,
                hiddenLayer,
                out HlrRunResult res);

            if (status != 0)
            {
                throw new InvalidOperationException(
                    $"AsdkHlrApi 投影失败: status={status}, acadError={res.AcadErrorStatus}");
            }

            return res;
        }
#endif

        public void CleanCache()
        {
#if !ZWCAD && !ZWCAD_BUILD
            _cleanCache?.Invoke();
#endif
        }

        private static IntPtr LoadNativeLibrary(string path)
        {
#if NET8_0_OR_GREATER
            return NativeLibrary.Load(path);
#else
            return LoadLibraryW(path);
#endif
        }

        private static TDelegate GetExport<TDelegate>(IntPtr libHandle, string name) where TDelegate : Delegate
        {
#if NET8_0_OR_GREATER
            IntPtr proc = NativeLibrary.GetExport(libHandle, name);
#else
            IntPtr proc = GetProcAddress(libHandle, name);
            if (proc == IntPtr.Zero)
            {
                throw new EntryPointNotFoundException($"导出函数缺失: {name}");
            }
#endif
            return Marshal.GetDelegateForFunctionPointer<TDelegate>(proc);
        }

#if !NET8_0_OR_GREATER
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string lpFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);
#endif
    }
}
