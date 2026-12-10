using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Modeling
{
    public static class SteelDataStorage
    {
        public const string DictEntryName = "STEEL_STRUCTURE_SUITE_PARAM_V2";

        private static readonly ConcurrentDictionary<long, SteelStructureParams> HandleCache =
            new ConcurrentDictionary<long, SteelStructureParams>();

        private static readonly ConcurrentDictionary<long, SteelStructureParams> PendingEdits =
            new ConcurrentDictionary<long, SteelStructureParams>();

        private static readonly ConcurrentDictionary<long, bool> PendingGeometryRebuilt =
            new ConcurrentDictionary<long, bool>();

        // 记录每个实体上次生成三维 Solid3d 时的理论包围盒中心点，用于自动检测用户是否用 MOVE / COPY / GIZMO 平移了实体
        private static readonly ConcurrentDictionary<long, Point3d> ExpectedExtentsCenterCache =
            new ConcurrentDictionary<long, Point3d>();

        // 当前活跃拖拽会话中的参数备份（供夹点拖拽过程中实时绘制二维/三维快速预览线使用）
        private static volatile SteelStructureParams _activeTransientDragParams;

        public static void SetActiveTransientDragParams(SteelStructureParams p)
        {
            _activeTransientDragParams = p?.Clone();
        }

        public static SteelStructureParams GetActiveTransientDragParams()
        {
            return _activeTransientDragParams;
        }

        public static void ClearActiveTransientDragParams()
        {
            _activeTransientDragParams = null;
        }

        public static void MarkPendingGeometryRebuilt(long handle)
        {
            if (handle != 0)
                PendingGeometryRebuilt[handle] = true;
        }

        public static Point3d? TryGetEntityExtentsCenter(DBObject obj)
        {
            if (obj is Entity ent)
            {
                try
                {
                    Extents3d ext = ent.GeometricExtents;
                    return new Point3d(
                        (ext.MinPoint.X + ext.MaxPoint.X) * 0.5,
                        (ext.MinPoint.Y + ext.MaxPoint.Y) * 0.5,
                        (ext.MinPoint.Z + ext.MaxPoint.Z) * 0.5);
                }
                catch { }
            }
            return null;
        }

        public static void CacheParamsByHandle(DBObject obj, SteelStructureParams p, Point3d? knownExtentsCenter = null)
        {
            if (obj == null || p == null) return;
            try
            {
                long hVal = obj.Handle.Value;
                if (hVal != 0)
                {
                    HandleCache[hVal] = p.Clone();
                    Point3d? c = knownExtentsCenter ?? TryGetEntityExtentsCenter(obj);
                    if (c.HasValue)
                    {
                        ExpectedExtentsCenterCache[hVal] = c.Value;
                    }
                }
            }
            catch { }
        }

        public static void WriteParams(Transaction tr, DBObject obj, SteelStructureParams p)
        {
            if (obj == null || p == null) return;

            Point3d? extCenter = TryGetEntityExtentsCenter(obj);
            CacheParamsByHandle(obj, p, extCenter);

            if (obj.ExtensionDictionary.IsNull)
            {
                if (!obj.IsWriteEnabled) obj.UpgradeOpen();
                obj.CreateExtensionDictionary();
            }

            DBDictionary extDict = (DBDictionary)tr.GetObject(obj.ExtensionDictionary, OpenMode.ForWrite);
            Xrecord xrec;

            if (extDict.Contains(DictEntryName))
            {
                xrec = (Xrecord)tr.GetObject(extDict.GetAt(DictEntryName), OpenMode.ForWrite);
            }
            else
            {
                xrec = new Xrecord();
                extDict.SetAt(DictEntryName, xrec);
                tr.AddNewlyCreatedDBObject(xrec, true);
            }

            Point3d anchorCenter = extCenter ?? p.Origin;
            Vector3d localCenterOffset = extCenter.HasValue
                ? (extCenter.Value - p.Origin)
                : Vector3d.ZAxis * (Math.Max(p.Height, 200.0) * 0.5);

            ResultBuffer rb = new ResultBuffer(
                new TypedValue((int)DxfCode.Text, p.Tag ?? "ST-101"),
                new TypedValue((int)DxfCode.Int32, (int)p.StructureType),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, p.Origin),
                new TypedValue((int)DxfCode.Real, p.Span),
                new TypedValue((int)DxfCode.Real, p.Length),
                new TypedValue((int)DxfCode.Real, p.Height),
                new TypedValue((int)DxfCode.Real, p.SubHeight),
                new TypedValue((int)DxfCode.Text, p.ColumnSection ?? "HW200x200x8x12"),
                new TypedValue((int)DxfCode.Text, p.BeamSection ?? "HW200x200x8x12"),
                new TypedValue((int)DxfCode.Text, p.BraceSection ?? "L100x100x8"),
                new TypedValue((int)DxfCode.Text, p.Material ?? "Q355B"),
                new TypedValue((int)DxfCode.Real, p.RotationRad),
                new TypedValue((int)DxfCode.Real, p.EndPointOffsetZ),
                new TypedValue((int)DxfCode.Int32, p.BayCount),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, anchorCenter),
                new TypedValue((int)DxfCode.Int32, p.UseCurveFrame ? 1 : 0),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, new Point3d(p.FrameX.X, p.FrameX.Y, p.FrameX.Z)),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, new Point3d(p.FrameY.X, p.FrameY.Y, p.FrameY.Z)),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, new Point3d(p.FrameZ.X, p.FrameZ.Y, p.FrameZ.Z)),
                new TypedValue((int)DxfCode.Real, p.TopRadius),
                new TypedValue((int)DxfCode.Int32, p.HelixCounterClockwise ? 1 : 0),
                new TypedValue((int)DxfCode.Int32, p.LockBaseElevation ? 1 : 0),
                new TypedValue((int)DxfCode.Int32, (int)p.SectionAlign),
                new TypedValue((int)DxfCode.Int32, (int)p.BaseType),
                new TypedValue((int)DxfCode.Real, p.BasePlateThickness),
                new TypedValue((int)DxfCode.Real, p.BasePlateMargin),
                new TypedValue((int)DxfCode.Real, p.BaseStiffenerHeight),
                new TypedValue((int)DxfCode.Real, p.AnchorBoltDia),
                new TypedValue((int)DxfCode.Int32, p.AnchorBoltCount),
                new TypedValue((int)DxfCode.Real, p.PedestalWidth),
                new TypedValue((int)DxfCode.Real, p.PedestalLength),
                new TypedValue((int)DxfCode.Real, p.PedestalDepth),
                new TypedValue((int)DxfCode.Int32, (int)p.SupportRoot),
                new TypedValue((int)DxfCode.Int32, p.SupportInverted ? 1 : 0),
                new TypedValue((int)DxfCode.Int32, (int)p.PipeClamp),
                new TypedValue((int)DxfCode.Real, p.PipeNominalDia),
                new TypedValue((int)DxfCode.Int32, p.PipeCount),
                new TypedValue((int)DxfCode.Real, p.PipeSpacing),
                new TypedValue((int)DxfCode.Text, p.AssemblyGroupId ?? string.Empty),
                new TypedValue((int)DxfCode.Text, p.AssemblyGroupName ?? string.Empty),
                new TypedValue((int)DxfCode.Real, localCenterOffset.X),
                new TypedValue((int)DxfCode.Real, localCenterOffset.Y),
                new TypedValue((int)DxfCode.Real, localCenterOffset.Z),
                new TypedValue((int)DxfCode.Text, p.SerializeTrimRecords()),
                new TypedValue((int)DxfCode.Int32, (int)p.PlateShapeMode),
                new TypedValue((int)DxfCode.Int32, (int)p.PlateOrientation),
                new TypedValue((int)DxfCode.Int32, (int)p.PlateSurfaceType),
                new TypedValue((int)DxfCode.Real, p.PlateThickness),
                new TypedValue((int)DxfCode.Text, p.PlateContourSerialized ?? string.Empty),
                new TypedValue((int)DxfCode.Int32, p.PlateBoltEnabled ? 1 : 0),
                new TypedValue((int)DxfCode.Real, p.PlateBoltDiameter),
                new TypedValue((int)DxfCode.Int32, p.PlateBoltRows),
                new TypedValue((int)DxfCode.Int32, p.PlateBoltColumns),
                new TypedValue((int)DxfCode.Real, p.PlateBoltEdgeMargin),
                new TypedValue((int)DxfCode.Real, p.PlateBoltLength),
                new TypedValue((int)DxfCode.Text, p.PlateBoltDesignation ?? "M20"),
                new TypedValue((int)DxfCode.Text, p.PlateBoltGrade ?? "10.9S")
            );

            xrec.Data = rb;
        }

        public static void SetPendingEdit(DBObject obj, SteelStructureParams p, long fallbackHandle = 0)
        {
            SetActiveTransientDragParams(p);
            CacheParamsByHandle(obj, p);
            try
            {
                long h = obj != null ? obj.Handle.Value : 0;
                if (h == 0) h = fallbackHandle;
                if (h != 0 && p != null)
                {
                    PendingEdits[h] = p.Clone();
                    HandleCache[h] = p.Clone();
                    Point3d? c = TryGetEntityExtentsCenter(obj);
                    if (c.HasValue)
                        ExpectedExtentsCenterCache[h] = c.Value;
                }
            }
            catch { }
        }

        public static void DiscardPendingEdits()
        {
            PendingEdits.Clear();
            PendingGeometryRebuilt.Clear();
            ClearActiveTransientDragParams();
        }

        public static void FlushPendingEdits(Database db)
        {
            ClearActiveTransientDragParams();
            if (db == null || PendingEdits.IsEmpty)
            {
                PendingGeometryRebuilt.Clear();
                return;
            }

            KeyValuePair<long, SteelStructureParams>[] snapshot = PendingEdits.ToArray();
            try
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (KeyValuePair<long, SteelStructureParams> kv in snapshot)
                    {
                        try
                        {
                            ObjectId id = db.GetObjectId(false, new Handle(kv.Key), 0);
                            if (!id.IsValid || id.IsErased)
                            {
                                PendingEdits.TryRemove(kv.Key, out _);
                                PendingGeometryRebuilt.TryRemove(kv.Key, out _);
                                continue;
                            }
                            DBObject obj = tr.GetObject(id, OpenMode.ForWrite, false);

                            // 若夹点拖拽期间仅使用二维/三维线框快速预览，则在拖拽结束落位时一次性生成最终三维实体
                            if (!PendingGeometryRebuilt.ContainsKey(kv.Key))
                            {
                                if (obj is Solid3d existingSolid)
                                {
                                    using (Solid3d newSolid = SteelStructureBuilder.BuildCombinedSolid(kv.Value))
                                    {
                                        if (newSolid != null)
                                            SteelStructureBuilder.CopySolidKeepingLook(existingSolid, newSolid);
                                    }
                                }
                                else if (obj is BlockReference existingBr)
                                {
                                    SteelStructureBuilder.RewriteWireframe(existingBr, kv.Value);
                                }
                            }


                            WriteParams(tr, obj, kv.Value);
                            PendingEdits.TryRemove(kv.Key, out _);
                            PendingGeometryRebuilt.TryRemove(kv.Key, out _);
                        }
                        catch { }
                    }
                    tr.Commit();
                }
            }
            catch { }
            finally
            {
                PendingGeometryRebuilt.Clear();
            }
        }

        /// <summary>
        /// 轻量快速读取参数（专供 OsnapOverrule 等高频事件使用）：
        /// 若句柄命中内存缓存且实体未发生位置漂移，则直接返回缓存克隆，避免开启事务读取扩展字典。
        /// </summary>
        public static bool TryReadParamsFast(DBObject obj, out SteelStructureParams p)
        {
            p = null;
            if (obj == null) return false;

            long h = 0;
            try { h = obj.Handle.Value; } catch { }

            if (h != 0)
            {
                if (PendingEdits.TryGetValue(h, out SteelStructureParams pending) && pending != null)
                {
                    p = pending.Clone();
                    return true;
                }

                if (HandleCache.TryGetValue(h, out SteelStructureParams cached) && cached != null)
                {
                    Point3d? actualCenter = TryGetEntityExtentsCenter(obj);
                    if (actualCenter.HasValue &&
                        ExpectedExtentsCenterCache.TryGetValue(h, out Point3d expectedCenter) &&
                        actualCenter.Value.DistanceTo(expectedCenter) <= 1.0)
                    {
                        p = cached.Clone();
                        return true;
                    }
                }
            }

            return TryReadParams(obj, out p);
        }

        public static bool TryReadParams(DBObject obj, out SteelStructureParams p)
        {
            p = null;
            if (obj == null) return false;

            long h = 0;
            try { h = obj.Handle.Value; } catch { }

            // 1. 优先读取正在进行夹点编辑的 PendingEdits
            if (h != 0 && PendingEdits.TryGetValue(h, out SteelStructureParams pending) && pending != null)
            {
                p = pending.Clone();
                return true;
            }

            // 2. 从实体扩展字典读取最新参数，并自动检测实体是否被 AutoCAD 原生 MOVE / COPY / GIZMO 平移过！
            if (!obj.ExtensionDictionary.IsNull)
            {
                Database db = obj.Database;
                if (db != null)
                {
                    try
                    {
                        Point3d? storedAnchor = null;
                        Vector3d? localCenterOffset = null;
                        Transaction topTr = db.TransactionManager.TopTransaction;
                        bool ok;
                        if (topTr != null)
                        {
                            ok = ReadFromTransaction(topTr, obj, out p, out storedAnchor, out localCenterOffset);
                        }
                        else
                        {
                            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                            {
                                ok = ReadFromTransaction(tr, obj, out p, out storedAnchor, out localCenterOffset);
                                tr.Commit();
                            }
                        }

                        if (ok && p != null)
                        {
                            AutoCalibrateOriginIfEntityMoved(obj, p, h, storedAnchor, localCenterOffset);
                            CacheParamsByHandle(obj, p);
                            return true;
                        }
                    }
                    catch { }
                }
            }

            // 3. 回退到句柄缓存（处理克隆实体但保留了源 Handle 的情况）
            if (h != 0 && HandleCache.TryGetValue(h, out SteelStructureParams cached) && cached != null)
            {
                p = cached.Clone();
                AutoCalibrateOriginIfEntityMoved(obj, p, h, null);
                return true;
            }

            // 4. 若是 Handle == 0 的夹点拖拽瞬态克隆实体，返回当前活跃拖拽参数
            if (h == 0 && _activeTransientDragParams != null)
            {
                p = _activeTransientDragParams.Clone();
                return true;
            }

            return false;
        }

        private static void AutoCalibrateOriginIfEntityMoved(
            DBObject obj,
            SteelStructureParams p,
            long handle,
            Point3d? xrecAnchorCenter,
            Vector3d? localCenterOffset = null)
        {
            Point3d? actualCenter = TryGetEntityExtentsCenter(obj);
            if (!actualCenter.HasValue) return;

            // 优先使用不受 AutoCAD COPY/MOVE 变换影响的局部中心偏移向量，100% 精确反算当前世界 Origin
            if (localCenterOffset.HasValue)
            {
                Point3d calibrated = actualCenter.Value - localCenterOffset.Value;
                if (calibrated.DistanceTo(p.Origin) > 0.5)
                {
                    p.Origin = calibrated;
                    if (handle != 0)
                    {
                        ExpectedExtentsCenterCache[handle] = actualCenter.Value;
                        HandleCache[handle] = p.Clone();
                    }
                }
                return;
            }

            Point3d expectedCenter;
            if (handle != 0 && ExpectedExtentsCenterCache.TryGetValue(handle, out Point3d cachedCenter))
            {
                expectedCenter = cachedCenter;
            }
            else if (xrecAnchorCenter.HasValue)
            {
                expectedCenter = xrecAnchorCenter.Value;
            }
            else
            {
                return;
            }

            Vector3d drift = actualCenter.Value - expectedCenter;
            if (drift.Length > 1.0 && drift.Length < 1e8)
            {
                p.Origin = p.Origin + drift;
                if (handle != 0)
                {
                    ExpectedExtentsCenterCache[handle] = actualCenter.Value;
                    HandleCache[handle] = p.Clone();
                }
            }
            else if (p.StructureType == ParametricStructureType.SteelColumn &&
                     p.BaseType == ColumnBaseType.None &&
                     (Math.Abs(actualCenter.Value.X - p.Origin.X) > 1.0 ||
                      Math.Abs(actualCenter.Value.Y - p.Origin.Y) > 1.0))
            {
                // 兼容历史图纸：若原生 COPY 同步平移了 anchorCenter 导致 drift 为 0，直接用柱身几何中心反推立柱 Origin
                p.Origin = new Point3d(
                    actualCenter.Value.X,
                    actualCenter.Value.Y,
                    actualCenter.Value.Z - Math.Max(p.Height, 200.0) * 0.5);
                if (handle != 0)
                {
                    ExpectedExtentsCenterCache[handle] = actualCenter.Value;
                    HandleCache[handle] = p.Clone();
                }
            }
        }

        private static bool ReadFromTransaction(
            Transaction tr,
            DBObject obj,
            out SteelStructureParams p,
            out Point3d? storedAnchorCenter,
            out Vector3d? localCenterOffset)
        {
            p = null;
            storedAnchorCenter = null;
            localCenterOffset = null;

            DBDictionary extDict = tr.GetObject(obj.ExtensionDictionary, OpenMode.ForRead) as DBDictionary;
            if (extDict == null || !extDict.Contains(DictEntryName)) return false;

            Xrecord xrec = tr.GetObject(extDict.GetAt(DictEntryName), OpenMode.ForRead) as Xrecord;
            if (xrec?.Data == null) return false;

            TypedValue[] vals = xrec.Data.AsArray();
            if (vals.Length < 11) return false;

            p = new SteelStructureParams
            {
                Tag = vals[0].Value as string ?? "ST-101",
                StructureType = (ParametricStructureType)Convert.ToInt32(vals[1].Value),
                Origin = (Point3d)vals[2].Value,
                Span = Convert.ToDouble(vals[3].Value),
                Length = Convert.ToDouble(vals[4].Value),
                Height = Convert.ToDouble(vals[5].Value),
                SubHeight = Convert.ToDouble(vals[6].Value),
                ColumnSection = vals[7].Value as string ?? "HW200x200x8x12",
                BeamSection = vals[8].Value as string ?? "HW200x200x8x12",
                BraceSection = vals[9].Value as string ?? "L100x100x8",
                Material = vals[10].Value as string ?? "Q355B",
                RotationRad = vals.Length >= 12 ? Convert.ToDouble(vals[11].Value) : 0.0,
                EndPointOffsetZ = vals.Length >= 13 ? Convert.ToDouble(vals[12].Value) : 0.0,
                BayCount = vals.Length >= 14 ? Convert.ToInt32(vals[13].Value) : 2
            };

            if (vals.Length >= 15 && vals[14].Value is Point3d anchorPt)
            {
                storedAnchorCenter = anchorPt;
            }
            if (vals.Length >= 16)
                p.UseCurveFrame = Convert.ToInt32(vals[15].Value) != 0;
            if (vals.Length >= 19 &&
                vals[16].Value is Point3d frameX &&
                vals[17].Value is Point3d frameY &&
                vals[18].Value is Point3d frameZ)
            {
                p.FrameX = new Vector3d(frameX.X, frameX.Y, frameX.Z);
                p.FrameY = new Vector3d(frameY.X, frameY.Y, frameY.Z);
                p.FrameZ = new Vector3d(frameZ.X, frameZ.Y, frameZ.Z);
            }
            if (vals.Length >= 20)
                p.TopRadius = Convert.ToDouble(vals[19].Value);
            if (vals.Length >= 21)
                p.HelixCounterClockwise = Convert.ToInt32(vals[20].Value) != 0;
            if (vals.Length >= 22)
                p.LockBaseElevation = Convert.ToInt32(vals[21].Value) != 0;
            if (vals.Length >= 23)
                p.SectionAlign = (SectionAlignment)Convert.ToInt32(vals[22].Value);
            if (vals.Length >= 24)
                p.BaseType = (ColumnBaseType)Convert.ToInt32(vals[23].Value);
            if (vals.Length >= 25)
                p.BasePlateThickness = Convert.ToDouble(vals[24].Value);
            if (vals.Length >= 26)
                p.BasePlateMargin = Convert.ToDouble(vals[25].Value);
            if (vals.Length >= 27)
                p.BaseStiffenerHeight = Convert.ToDouble(vals[26].Value);
            if (vals.Length >= 28)
                p.AnchorBoltDia = Convert.ToDouble(vals[27].Value);
            if (vals.Length >= 29)
                p.AnchorBoltCount = Convert.ToInt32(vals[28].Value);
            if (vals.Length >= 30)
                p.PedestalWidth = Convert.ToDouble(vals[29].Value);
            if (vals.Length >= 31)
                p.PedestalLength = Convert.ToDouble(vals[30].Value);
            if (vals.Length >= 32)
                p.PedestalDepth = Convert.ToDouble(vals[31].Value);
            if (vals.Length >= 33)
                p.SupportRoot = (SupportRootType)Convert.ToInt32(vals[32].Value);
            if (vals.Length >= 34)
                p.SupportInverted = Convert.ToInt32(vals[33].Value) != 0;
            if (vals.Length >= 35)
                p.PipeClamp = (PipeClampType)Convert.ToInt32(vals[34].Value);
            if (vals.Length >= 36)
                p.PipeNominalDia = Convert.ToDouble(vals[35].Value);
            if (vals.Length >= 37)
                p.PipeCount = Convert.ToInt32(vals[36].Value);
            if (vals.Length >= 38)
                p.PipeSpacing = Convert.ToDouble(vals[37].Value);
            if (vals.Length >= 39)
                p.AssemblyGroupId = vals[38].Value as string ?? string.Empty;
            if (vals.Length >= 40)
                p.AssemblyGroupName = vals[39].Value as string ?? string.Empty;
            if (vals.Length >= 43)
            {
                localCenterOffset = new Vector3d(
                    Convert.ToDouble(vals[40].Value),
                    Convert.ToDouble(vals[41].Value),
                    Convert.ToDouble(vals[42].Value));
            }
            if (vals.Length >= 44)
            {
                p.LoadTrimRecordsFromSerialized(vals[43].Value as string);
            }
            if (vals.Length >= 45)
                p.PlateShapeMode = (SteelPlateShapeMode)Convert.ToInt32(vals[44].Value);
            if (vals.Length >= 46)
                p.PlateOrientation = (SteelPlateOrientation)Convert.ToInt32(vals[45].Value);
            if (vals.Length >= 47)
                p.PlateSurfaceType = (SteelPlateSurfaceType)Convert.ToInt32(vals[46].Value);
            if (vals.Length >= 48)
                p.PlateThickness = Convert.ToDouble(vals[47].Value);
            if (vals.Length >= 49)
                p.PlateContourSerialized = vals[48].Value as string ?? string.Empty;
            if (vals.Length >= 50)
                p.PlateBoltEnabled = Convert.ToInt32(vals[49].Value) != 0;
            if (vals.Length >= 51)
                p.PlateBoltDiameter = Convert.ToDouble(vals[50].Value);
            if (vals.Length >= 52)
                p.PlateBoltRows = Convert.ToInt32(vals[51].Value);
            if (vals.Length >= 53)
                p.PlateBoltColumns = Convert.ToInt32(vals[52].Value);
            if (vals.Length >= 54)
                p.PlateBoltEdgeMargin = Convert.ToDouble(vals[53].Value);
            if (vals.Length >= 55)
                p.PlateBoltLength = Convert.ToDouble(vals[54].Value);
            if (vals.Length >= 56 && vals[55].Value is string boltDesig && !string.IsNullOrWhiteSpace(boltDesig))
                p.PlateBoltDesignation = boltDesig;
            if (vals.Length >= 57 && vals[56].Value is string boltGrade && !string.IsNullOrWhiteSpace(boltGrade))
                p.PlateBoltGrade = boltGrade;
            return true;
        }
    }
}
