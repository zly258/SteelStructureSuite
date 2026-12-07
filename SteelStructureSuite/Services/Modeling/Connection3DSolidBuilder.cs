using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Connection;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>节点三维实体 XData 持久化元数据（供后续拾取、双击编辑与联动刷新使用）</summary>
    public sealed class ConnectionXDataInfo
    {
        public string ConnectionId { get; set; } = string.Empty;
        public ConnectionType ConnectionType { get; set; } = ConnectionType.BeamColumnEndPlateMoment;
        public string MainHandle { get; set; } = string.Empty;
        public string SecondaryHandle { get; set; } = string.Empty;
        public double MaxEta { get; set; }
    }

    /// <summary>
    /// AutoCAD Solid3d 12 类钢结构节点三维实体构造器：
    /// 1. 依据 ConnectionCalculationResult.PlateParts 轮廓多边形与板厚，通过 Region + Solid3d.Extrude 构造真实板件实体（图层 SS_PLATE）。
    /// 2. 依据 BoltHole2D 与 BoltBillItems 构造三维圆柱螺杆与六角螺帽/螺头实体（图层 SS_BOLT）。
    /// 3. 为所有生成实体写入 AppName = "STEEL_CONN" 的 XData 元数据，支持后续拾取编辑与主次构件变更联动刷新。
    /// </summary>
    public static class Connection3DSolidBuilder
    {
        public const string XDataAppName = "STEEL_CONN";
        public const string PlateLayerName = "SS_PLATE";
        public const string BoltLayerName = "SS_BOLT";

        private const short PlateLayerColorIndex = 4;  // Cyan（钢板件高对比色）
        private const short BoltLayerColorIndex = 2;   // Yellow（高强螺栓/锚栓醒目色）

        private struct PlatePlacement
        {
            public Point3d Origin;
            public Vector3d UAxis;
            public Vector3d VAxis;
            public Vector3d NormalAxis;
            public bool PlaceBolts;
        }

        /// <summary>
        /// 在模型空间中将节点的全部三维钢板与螺栓实体封装为单一块参照（BlockReference），
        /// 确保单击任意零件即选中整个节点，双击直接进入参数/类型修改，并写入完整参数 XRecord。
        /// </summary>
        public static StoredConnectionRecord BuildAndPersistConnectionGroup(
            Database db,
            Transaction tr,
            BlockTableRecord ms,
            Point3d origin,
            Vector3d mainAxis,
            Vector3d secondaryAxis,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            string mainHandle,
            string secondaryHandle,
            string preferredGroupName = "")
        {
            string safeId = new string((input?.ConnectionId ?? "JD").Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-').ToArray());
            if (string.IsNullOrEmpty(safeId)) safeId = "JD";
            string blockName = $"SS_CONN_{safeId}_{Guid.NewGuid().ToString("N").Substring(0, 8)}";

            BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            while (bt.Has(blockName))
            {
                blockName = $"SS_CONN_{safeId}_{Guid.NewGuid().ToString("N").Substring(0, 8)}";
            }

            BlockTableRecord btr = new BlockTableRecord
            {
                Name = blockName,
                Origin = Point3d.Origin
            };
            ObjectId btrId = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);

            // 在块定义局部原点 (0,0,0) 处构造所有钢板与高强螺栓 Solid3d
            BuildConnectionSolids(
                db, tr, btr, Point3d.Origin, mainAxis, secondaryAxis,
                input, calcResult, mainHandle, secondaryHandle);

            // 在模型空间插入唯一 BlockReference 作为整体节点
            BlockReference blkRef = new BlockReference(origin, btrId)
            {
                Layer = PlateLayerName
            };
            ObjectId blkRefId = ms.AppendEntity(blkRef);
            tr.AddNewlyCreatedDBObject(blkRef, true);

            var record = new StoredConnectionRecord
            {
                Input = input,
                Origin = origin,
                MainAxis = mainAxis.Length > 1e-6 ? mainAxis.GetNormal() : Vector3d.ZAxis,
                SecondaryAxis = secondaryAxis.Length > 1e-6 ? secondaryAxis.GetNormal() : Vector3d.XAxis,
                MainHandle = mainHandle ?? string.Empty,
                SecondaryHandle = secondaryHandle ?? string.Empty,
                GroupName = blockName,
                MemberEntityIds = new List<ObjectId> { blkRefId }
            };

            ConnectionDataStorage.SaveConnectionBlockData(tr, blkRefId, record);
            return record;
        }

        /// <summary>
        /// 在模型空间中构建指定节点的全部三维钢板与螺栓实体，并写入 STEEL_CONN 扩展数据。
        /// </summary>
        public static List<ObjectId> BuildConnectionSolids(
            Database db,
            Transaction tr,
            BlockTableRecord ms,
            Point3d origin,
            Vector3d mainAxis,
            Vector3d secondaryAxis,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult)
        {
            return BuildConnectionSolids(
                db,
                tr,
                ms,
                origin,
                mainAxis,
                secondaryAxis,
                input,
                calcResult,
                mainHandle: string.Empty,
                secondaryHandle: string.Empty);
        }

        /// <summary>
        /// 在模型空间中构建指定节点的全部三维钢板与螺栓实体，并附带主/次构件句柄写入 STEEL_CONN 扩展数据。
        /// </summary>
        public static List<ObjectId> BuildConnectionSolids(
            Database db,
            Transaction tr,
            BlockTableRecord ms,
            Point3d origin,
            Vector3d mainAxis,
            Vector3d secondaryAxis,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            string mainHandle,
            string secondaryHandle)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            if (tr == null) throw new ArgumentNullException(nameof(tr));
            if (ms == null) throw new ArgumentNullException(nameof(ms));
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (calcResult == null) throw new ArgumentNullException(nameof(calcResult));

            EnsureLayerExists(db, tr, PlateLayerName, PlateLayerColorIndex);
            EnsureLayerExists(db, tr, BoltLayerName, BoltLayerColorIndex);
            EnsureRegAppExists(db, tr, XDataAppName);

            BuildOrthonormalFrame(mainAxis, secondaryAxis, out Vector3d mainDir, out Vector3d secDir, out Vector3d outDir);

            var createdIds = new List<ObjectId>();
            var xdata = new ConnectionXDataInfo
            {
                ConnectionId = string.IsNullOrWhiteSpace(input.ConnectionId) ? "JD-01" : input.ConnectionId.Trim(),
                ConnectionType = input.ConnectionType,
                MainHandle = mainHandle ?? string.Empty,
                SecondaryHandle = secondaryHandle ?? string.Empty,
                MaxEta = calcResult.MaxUtilizationRatio
            };

            ResolveBoltGeometry(input, calcResult, out double defaultBoltDia, out double defaultBoltLen);

            var plateParts = calcResult.PlateParts ?? new List<ConnectionPlatePart>();
            for (int partIdx = 0; partIdx < plateParts.Count; partIdx++)
            {
                var part = plateParts[partIdx];
                if (part == null) continue;

                var placements = ComputePlatePlacements(
                    origin, mainDir, secDir, outDir, input, part, partIdx);

                foreach (var placement in placements)
                {
                    Solid3d plateSolid = CreateExtrudedPlateSolid(part, placement, out Vector2d centerShift);
                    if (plateSolid != null)
                    {
                        plateSolid.Layer = PlateLayerName;
                        plateSolid.ColorIndex = 256; // ByLayer
                        ObjectId plateId = AppendEntityWithXData(ms, tr, plateSolid, xdata);
                        if (!plateId.IsNull)
                            createdIds.Add(plateId);
                    }

                    if (placement.PlaceBolts && part.Holes != null && part.Holes.Count > 0)
                    {
                        foreach (var hole in part.Holes)
                        {
                            if (hole == null) continue;
                            double boltDia = ResolveBoltDiameterForHole(hole, defaultBoltDia);
                            double boltLen = Math.Max(defaultBoltLen, Math.Max(part.ThicknessMm * 2.5, boltDia * 3.0));

                            Solid3d boltSolid = CreateBoltAssemblySolid(
                                placement,
                                hole.X - centerShift.X,
                                hole.Y - centerShift.Y,
                                boltDia,
                                boltLen,
                                Math.Max(4.0, part.ThicknessMm));

                            if (boltSolid != null)
                            {
                                boltSolid.Layer = BoltLayerName;
                                boltSolid.ColorIndex = 256; // ByLayer
                                ObjectId boltId = AppendEntityWithXData(ms, tr, boltSolid, xdata);
                                if (!boltId.IsNull)
                                    createdIds.Add(boltId);
                            }
                        }
                    }
                }
            }

            return createdIds;
        }

        /// <summary>
        /// 从已生成的节点三维实体读取 STEEL_CONN XData 元数据（供双击编辑与联动刷新调用）。
        /// </summary>
        public static bool TryReadConnectionXData(Entity entity, out ConnectionXDataInfo info)
        {
            info = null;
            if (entity == null) return false;

            ResultBuffer rb = entity.GetXDataForApplication(XDataAppName);
            if (rb == null) return false;

            using (rb)
            {
                var result = new ConnectionXDataInfo();
                bool hasAny = false;

                foreach (TypedValue tv in rb)
                {
                    if (tv.TypeCode == (int)DxfCode.ExtendedDataAsciiString && tv.Value is string text)
                    {
                        if (text.StartsWith("ConnectionId=", StringComparison.Ordinal))
                        {
                            result.ConnectionId = text.Substring("ConnectionId=".Length);
                            hasAny = true;
                        }
                        else if (text.StartsWith("ConnectionType=", StringComparison.Ordinal))
                        {
                            string rawType = text.Substring("ConnectionType=".Length);
                            if (Enum.TryParse(rawType, true, out ConnectionType parsedType))
                                result.ConnectionType = parsedType;
                            hasAny = true;
                        }
                        else if (text.StartsWith("MainHandle=", StringComparison.Ordinal))
                        {
                            result.MainHandle = text.Substring("MainHandle=".Length);
                        }
                        else if (text.StartsWith("SecondaryHandle=", StringComparison.Ordinal))
                        {
                            result.SecondaryHandle = text.Substring("SecondaryHandle=".Length);
                        }
                    }
                    else if (tv.TypeCode == (int)DxfCode.ExtendedDataReal && tv.Value is double eta)
                    {
                        result.MaxEta = eta;
                    }
                }

                if (!hasAny) return false;
                info = result;
                return true;
            }
        }

        /// <summary>
        /// 通过闭合多边形轮廓构造 Region，再调用 Solid3d.Extrude 生成三维钢板实体并变换到目标空间坐标系。
        /// </summary>
        private static Solid3d CreateExtrudedPlateSolid(ConnectionPlatePart part, PlatePlacement placement, out Vector2d centerShift)
        {
            double thickness = Math.Max(4.0, part.ThicknessMm);
            var poly2d = BuildSanitizedPolygon(part, out centerShift);
            if (poly2d.Count < 3) return null;

            using (Polyline pl = new Polyline(poly2d.Count))
            {
                pl.SetDatabaseDefaults();
                pl.Normal = Vector3d.ZAxis;
                for (int i = 0; i < poly2d.Count; i++)
                {
                    pl.AddVertexAt(i, poly2d[i], 0.0, 0.0, 0.0);
                }
                pl.Closed = true;

                using (Region region = CreateRegionFromCurve(pl))
                {
                    if (region == null) return null;

                    Solid3d solid = new Solid3d();
                    solid.SetDatabaseDefaults();
                    solid.Extrude(region, thickness, 0.0);

                    // 沿局部 Z 轴居中偏移 -thickness/2，再对齐到三维节点局部坐标系
                    solid.TransformBy(Matrix3d.Displacement(new Vector3d(0.0, 0.0, -thickness * 0.5)));
                    solid.TransformBy(Matrix3d.AlignCoordinateSystem(
                        Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                        placement.Origin, placement.UAxis, placement.VAxis, placement.NormalAxis));
                    return solid;
                }
            }
        }

        /// <summary>
        /// 构造单颗高强螺栓/锚栓三维实体（圆柱螺杆 + 六角螺头 + 六角螺帽布尔合并）。
        /// </summary>
        private static Solid3d CreateBoltAssemblySolid(
            PlatePlacement placement,
            double localX,
            double localY,
            double boltDiameterMm,
            double boltLengthMm,
            double plateThicknessMm)
        {
            double d = Math.Max(8.0, boltDiameterMm);
            double r = d * 0.5;
            double len = Math.Max(plateThicknessMm + 2.0 * d, boltLengthMm);
            double headHeight = Math.Max(6.0, 0.65 * d);
            double nutHeight = Math.Max(8.0, 0.80 * d);
            double hexAcrossFlats = 1.60 * d;
            double hexCircumRadius = hexAcrossFlats / Math.Sqrt(3.0);

            Solid3d shank = new Solid3d();
            shank.SetDatabaseDefaults();
            shank.CreateFrustum(len, r, r, r);

            // 六角螺头（位于局部 -Z 侧）
            Solid3d head = CreateHexPrismSolid(hexCircumRadius, headHeight);
            if (head != null)
            {
                head.TransformBy(Matrix3d.Displacement(new Vector3d(0.0, 0.0, -len * 0.5)));
                try
                {
                    shank.BooleanOperation(BooleanOperationType.BoolUnite, head);
                }
                catch { }
                finally
                {
                    head.Dispose();
                }
            }

            // 六角螺帽（位于局部 +Z 侧）
            Solid3d nut = CreateHexPrismSolid(hexCircumRadius, nutHeight);
            if (nut != null)
            {
                double nutZ = Math.Min(len * 0.5 - nutHeight * 0.5, plateThicknessMm * 0.5 + nutHeight * 0.6);
                nut.TransformBy(Matrix3d.Displacement(new Vector3d(0.0, 0.0, nutZ)));
                try
                {
                    shank.BooleanOperation(BooleanOperationType.BoolUnite, nut);
                }
                catch { }
                finally
                {
                    nut.Dispose();
                }
            }

            Point3d holeWorldOrigin = placement.Origin
                + placement.UAxis * localX
                + placement.VAxis * localY;

            shank.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                holeWorldOrigin, placement.UAxis, placement.VAxis, placement.NormalAxis));

            return shank;
        }

        private static Solid3d CreateHexPrismSolid(double circumRadius, double height)
        {
            using (Polyline hex = new Polyline(6))
            {
                hex.SetDatabaseDefaults();
                hex.Normal = Vector3d.ZAxis;
                for (int i = 0; i < 6; i++)
                {
                    double ang = i * Math.PI / 3.0;
                    hex.AddVertexAt(i, new Point2d(circumRadius * Math.Cos(ang), circumRadius * Math.Sin(ang)), 0.0, 0.0, 0.0);
                }
                hex.Closed = true;

                using (Region reg = CreateRegionFromCurve(hex))
                {
                    if (reg == null) return null;
                    Solid3d solid = new Solid3d();
                    solid.SetDatabaseDefaults();
                    solid.Extrude(reg, height, 0.0);
                    solid.TransformBy(Matrix3d.Displacement(new Vector3d(0.0, 0.0, -height * 0.5)));
                    return solid;
                }
            }
        }

        private static Region CreateRegionFromCurve(Curve curve)
        {
            if (curve == null) return null;
            using (var input = new DBObjectCollection())
            {
                input.Add(curve);
                DBObjectCollection output = null;
                try
                {
                    output = Region.CreateFromCurves(input);
                    if (output == null || output.Count == 0) return null;
                    Region primary = output[0] as Region;
                    for (int i = 1; i < output.Count; i++)
                        output[i]?.Dispose();
                    return primary;
                }
                catch
                {
                    return null;
                }
                finally
                {
                    output?.Dispose();
                }
            }
        }

        /// <summary>
        /// 依据 12 类节点的空间构造特征，计算每块钢板零件在三维坐标系中的摆放位姿与对称实例。
        /// </summary>
        private static List<PlatePlacement> ComputePlatePlacements(
            Point3d origin,
            Vector3d mainDir,
            Vector3d secDir,
            Vector3d outDir,
            ConnectionDesignInput input,
            ConnectionPlatePart part,
            int partIndex)
        {
            var list = new List<PlatePlacement>();
            string role = part.Role ?? string.Empty;
            int qty = Math.Max(1, part.Quantity);

            double mainH = Math.Max(100.0, input.MainSection?.H ?? 300.0);
            double mainB = Math.Max(100.0, input.MainSection?.B ?? 300.0);
            double mainTw = Math.Max(6.0, input.MainSection?.Tw ?? 10.0);
            double secH = Math.Max(100.0, input.SecondarySection?.H ?? 400.0);
            double secTw = Math.Max(6.0, input.SecondarySection?.Tw ?? 8.0);
            double th = Math.Max(4.0, part.ThicknessMm);

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnEndPlateMoment:
                case ConnectionType.PortalFrameRidgeEndPlate:
                    if (role.Contains("端板") && !role.Contains("加劲"))
                    {
                        Vector3d plateNormal = secDir;
                        if (input.ConnectionType == ConnectionType.PortalFrameRidgeEndPlate && Math.Abs(input.RoofSlopeRatio) > 1e-4)
                        {
                            double slopeRad = Math.Atan(input.RoofSlopeRatio);
                            plateNormal = secDir.RotateBy(slopeRad, outDir).GetNormal();
                        }
                        Vector3d vAxis = outDir.CrossProduct(plateNormal).GetNormal();
                        double offset = input.ConnectionType == ConnectionType.PortalFrameRidgeEndPlate
                            ? th * 0.5
                            : mainH * 0.5 + th * 0.5;

                        int pairs = input.ConnectionType == ConnectionType.PortalFrameRidgeEndPlate && qty >= 2 ? 2 : 1;
                        for (int i = 0; i < pairs; i++)
                        {
                            double sign = (pairs == 2 && i == 1) ? -1.0 : 1.0;
                            list.Add(new PlatePlacement
                            {
                                Origin = origin + plateNormal * (offset * sign),
                                UAxis = outDir,
                                VAxis = vAxis,
                                NormalAxis = plateNormal,
                                PlaceBolts = i == 0
                            });
                        }
                    }
                    else if (role.Contains("柱腹板") || role.Contains("横向加劲"))
                    {
                        AddColumnWebStiffenerPlacements(
                            list,
                            origin,
                            mainDir,
                            secDir,
                            outDir,
                            mainTw,
                            secH,
                            input.SecondarySection?.Tf ?? 12.0,
                            part.WidthMm,
                            qty);
                    }
                    else
                    {
                        double endPlateT = Math.Max(4.0, input.PlateThicknessMm);
                        double zOff = secH * 0.5 + part.LengthMm * 0.5;
                        if (input.ConnectionType == ConnectionType.PortalFrameRidgeEndPlate)
                        {
                            // 屋脊双坡外伸端板加劲肋：沿屋脊两侧对称紧贴端板外侧
                            int pairs = qty >= 2 ? 2 : 1;
                            for (int i = 0; i < pairs; i++)
                            {
                                double xSign = (pairs == 2 && i == 1) ? -1.0 : 1.0;
                                Point3d ribBase = origin + secDir * (xSign * (endPlateT + part.WidthMm * 0.5));
                                list.Add(new PlatePlacement
                                {
                                    Origin = ribBase + mainDir * zOff,
                                    UAxis = secDir * xSign,
                                    VAxis = mainDir,
                                    NormalAxis = outDir * xSign,
                                    PlaceBolts = false
                                });
                            }
                        }
                        else
                        {
                            // 梁柱端板三角加劲肋（上肋直角靠紧端板与梁上翼缘，下肋翻转 180° 靠紧端板与梁下翼缘）
                            Point3d ribBase = origin + secDir * (mainH * 0.5 + endPlateT + part.WidthMm * 0.5);
                            list.Add(new PlatePlacement
                            {
                                Origin = ribBase + mainDir * zOff,
                                UAxis = secDir,
                                VAxis = mainDir,
                                NormalAxis = outDir,
                                PlaceBolts = false
                            });
                            if (qty >= 2)
                            {
                                list.Add(new PlatePlacement
                                {
                                    Origin = ribBase - mainDir * zOff,
                                    UAxis = secDir,
                                    VAxis = -mainDir,
                                    NormalAxis = -outDir,
                                    PlaceBolts = false
                                });
                            }
                        }
                    }
                    break;

                case ConnectionType.BeamColumnWeldedBoltedMoment:
                case ConnectionType.BeamToBeamShearPlate:
                case ConnectionType.BeamColumnDoubleAngleShear:
                    if (role.Contains("翼缘") || role.Contains("衬板"))
                    {
                        double zOff = secH * 0.5 + th * 0.5;
                        Point3d flgPt = origin + secDir * (mainH * 0.5 + part.WidthMm * 0.5);
                        AddSymmetricPlacements(list, flgPt, secDir, outDir, mainDir, zOff, Math.Min(qty, 2), false);
                    }
                    else if (role.Contains("加劲"))
                    {
                        AddColumnWebStiffenerPlacements(
                            list,
                            origin,
                            mainDir,
                            secDir,
                            outDir,
                            mainTw,
                            secH,
                            input.SecondarySection?.Tf ?? 12.0,
                            part.WidthMm,
                            qty);
                    }
                    else if (qty >= 2 && (role.Contains("角钢") || role.Contains("双面")))
                    {
                        double sideOff = secTw * 0.5 + th * 0.5;
                        Point3d basePt = origin + secDir * (mainH * 0.5 + part.WidthMm * 0.5);
                        AddSymmetricPlacements(list, basePt, secDir, mainDir, outDir, sideOff, 2, true);
                    }
                    else
                    {
                        Point3d shearPt = origin
                            + secDir * (mainH * 0.5 + input.EndClearanceMm + part.WidthMm * 0.5)
                            + outDir * (secTw * 0.5 + th * 0.5);
                        list.Add(new PlatePlacement
                        {
                            Origin = shearPt,
                            UAxis = secDir,
                            VAxis = mainDir,
                            NormalAxis = outDir,
                            PlaceBolts = true
                        });
                    }
                    break;

                case ConnectionType.BraceGussetPlate:
                    list.Add(new PlatePlacement
                    {
                        Origin = origin + secDir * (mainH * 0.5 + part.WidthMm * 0.45) + mainDir * (part.LengthMm * 0.25),
                        UAxis = secDir,
                        VAxis = mainDir,
                        NormalAxis = outDir,
                        PlaceBolts = true
                    });
                    break;

                case ConnectionType.BeamSpliceBolted:
                case ConnectionType.ColumnSpliceBolted:
                {
                    double mainTf = Math.Max(8.0, input.MainSection?.Tf ?? 14.0);
                    if (role.Contains("填板"))
                    {
                        double fillerOff = mainH * 0.5 - th * 0.5;
                        AddSymmetricPlacements(list, origin, outDir, mainDir, secDir, fillerOff, Math.Min(qty, 2), false);
                    }
                    else if (role.Contains("翼缘") && role.Contains("内"))
                    {
                        double flgInOff = Math.Max(20.0, mainH * 0.5 - mainTf - th * 0.5);
                        double yOff = mainTw * 0.5 + part.WidthMm * 0.5;
                        foreach (double zs in new[] { 1.0, -1.0 })
                        {
                            foreach (double ys in new[] { 1.0, -1.0 })
                            {
                                list.Add(new PlatePlacement
                                {
                                    Origin = origin + secDir * (zs * flgInOff) + outDir * (ys * yOff),
                                    UAxis = outDir,
                                    VAxis = mainDir,
                                    NormalAxis = secDir,
                                    PlaceBolts = zs > 0 && ys > 0
                                });
                            }
                        }
                    }
                    else if (role.Contains("翼缘"))
                    {
                        double flangeOff = mainH * 0.5 + th * 0.5;
                        AddSymmetricPlacements(list, origin, outDir, mainDir, secDir, flangeOff, Math.Min(qty, 2), true);
                    }
                    else
                    {
                        double webOff = mainTw * 0.5 + th * 0.5;
                        bool isBeamSplice = input.ConnectionType == ConnectionType.BeamSpliceBolted;
                        Vector3d uWeb = isBeamSplice ? mainDir : secDir;
                        Vector3d vWeb = isBeamSplice ? secDir : mainDir;
                        AddSymmetricPlacements(list, origin, uWeb, vWeb, outDir, webOff, Math.Min(qty, 2), true);
                    }
                    break;
                }

                case ConnectionType.ColumnBasePlate:
                case ConnectionType.ColumnBaseEmbedded:
                    if (role.Contains("底板") || role.Contains("端板"))
                    {
                        list.Add(new PlatePlacement
                        {
                            Origin = origin + mainDir * (th * 0.5),
                            UAxis = secDir,
                            VAxis = outDir,
                            NormalAxis = mainDir,
                            PlaceBolts = true
                        });
                    }
                    else if (role.Contains("抗剪键"))
                    {
                        list.Add(new PlatePlacement
                        {
                            Origin = origin - mainDir * (part.LengthMm * 0.5),
                            UAxis = secDir,
                            VAxis = mainDir,
                            NormalAxis = outDir,
                            PlaceBolts = false
                        });
                    }
                    else if (input.ConnectionType == ConnectionType.ColumnBaseEmbedded && (role.Contains("水平") || role.Contains("埋入段")))
                    {
                        double embedZ = Math.Max(400.0, input.EmbeddedDepthMm);
                        double yOff = mainTw * 0.5 + part.WidthMm * 0.5;
                        AddSymmetricPlacements(list, origin + mainDir * embedZ, outDir, secDir, mainDir, yOff, Math.Min(qty, 2), false, outDir);
                    }
                    else
                    {
                        // 柱脚加劲肋 / 靴梁竖板
                        double ribOff = mainB * 0.5 + th * 0.5;
                        Point3d ribBase = origin + mainDir * (input.PlateThicknessMm + part.LengthMm * 0.5);
                        AddSymmetricPlacements(list, ribBase, secDir, mainDir, outDir, ribOff, Math.Min(qty, 2), false);
                    }
                    break;

                case ConnectionType.CantileverCorbelBracket:
                {
                    double corbelLen = Math.Max(200.0, input.CorbelCantileverLengthMm);
                    double corbelRootH = Math.Max(250.0, input.CorbelRootDepthMm);
                    double corbelTipH = Math.Max(150.0, Math.Min(corbelRootH, input.CorbelTipDepthMm > 0.0 ? input.CorbelTipDepthMm : corbelRootH * 0.55));
                    double flgT = Math.Max(8.0, input.PlateThicknessMm);
                    double webRootH = Math.Max(120.0, corbelRootH - 2.0 * flgT);

                    if (role.Contains("柱腹板") || role.Contains("横向加劲"))
                    {
                        AddColumnWebStiffenerPlacements(
                            list,
                            origin,
                            mainDir,
                            secDir,
                            outDir,
                            mainTw,
                            corbelRootH,
                            flgT,
                            part.WidthMm,
                            qty);
                    }
                    else if (role.Contains("上翼缘"))
                    {
                        list.Add(new PlatePlacement
                        {
                            Origin = origin + secDir * (mainH * 0.5 + part.WidthMm * 0.5) + mainDir * (webRootH * 0.5 + th * 0.5),
                            UAxis = secDir,
                            VAxis = outDir,
                            NormalAxis = mainDir,
                            PlaceBolts = part.Holes != null && part.Holes.Count > 0
                        });
                    }
                    else if (role.Contains("下翼缘"))
                    {
                        double slopeRad = Math.Atan2(corbelRootH - corbelTipH, corbelLen);
                        Vector3d botU = secDir.RotateBy(slopeRad, -outDir).GetNormal();
                        Vector3d botN = mainDir.RotateBy(slopeRad, -outDir).GetNormal();
                        double midZ = -(webRootH * 0.5 - (corbelRootH - corbelTipH) * 0.5) - th * 0.5;
                        list.Add(new PlatePlacement
                        {
                            Origin = origin + secDir * (mainH * 0.5 + corbelLen * 0.5) + mainDir * midZ,
                            UAxis = botU,
                            VAxis = outDir,
                            NormalAxis = botN,
                            PlaceBolts = false
                        });
                    }
                    else if (role.Contains("端部") || role.Contains("支承加劲"))
                    {
                        double tipCenterZ = (corbelRootH - corbelTipH) * 0.5 * 0.5;
                        double yOff = Math.Max(10.0, (input.SecondarySection?.Tw ?? 10.0) * 0.5) + part.WidthMm * 0.5;
                        Point3d tipPt = origin + secDir * (mainH * 0.5 + corbelLen - th * 0.5) + mainDir * tipCenterZ;
                        AddSymmetricPlacements(list, tipPt, outDir, mainDir, secDir, yOff, Math.Min(qty, 2), false, outDir);
                    }
                    else
                    {
                        // 牛腿变截面梯形腹板
                        list.Add(new PlatePlacement
                        {
                            Origin = origin + secDir * (mainH * 0.5 + part.WidthMm * 0.5),
                            UAxis = secDir,
                            VAxis = mainDir,
                            NormalAxis = outDir,
                            PlaceBolts = false
                        });
                    }
                    break;
                }

                case ConnectionType.TubularKTJointWelded:
                    if (role.Contains("套管") || role.Contains("环板") || role.Contains("主管"))
                    {
                        AddSymmetricPlacements(list, origin, secDir, outDir, mainDir, mainH * 0.45, Math.Min(qty, 2), false);
                    }
                    else
                    {
                        double sideOff = partIndex == 0 ? 0.0 : outDir.Length * (mainB * 0.25);
                        list.Add(new PlatePlacement
                        {
                            Origin = origin + secDir * (mainH * 0.5 + part.WidthMm * 0.35) + outDir * sideOff,
                            UAxis = secDir,
                            VAxis = mainDir,
                            NormalAxis = outDir,
                            PlaceBolts = false
                        });
                    }
                    break;

                default:
                    list.Add(new PlatePlacement
                    {
                        Origin = origin + outDir * (partIndex * (th + 10.0)),
                        UAxis = secDir,
                        VAxis = mainDir,
                        NormalAxis = outDir,
                        PlaceBolts = part.Holes != null && part.Holes.Count > 0
                    });
                    break;
            }

            return list;
        }

        private static void AddColumnWebStiffenerPlacements(
            List<PlatePlacement> list,
            Point3d origin,
            Vector3d mainDir,
            Vector3d secDir,
            Vector3d outDir,
            double mainTw,
            double secH,
            double secTf,
            double stiffenerWidth,
            int qty)
        {
            double zOff = Math.Max(20.0, secH * 0.5 - secTf * 0.5);
            double yOff = mainTw * 0.5 + stiffenerWidth * 0.5;
            double[] zSigns = { 1.0, -1.0 };
            double[] ySigns = qty >= 4 ? new[] { 1.0, -1.0 } : new[] { 1.0 };

            foreach (double zs in zSigns)
            {
                foreach (double ys in ySigns)
                {
                    list.Add(new PlatePlacement
                    {
                        Origin = origin + mainDir * (zs * zOff) + outDir * (ys * yOff),
                        UAxis = outDir,
                        VAxis = secDir,
                        NormalAxis = mainDir,
                        PlaceBolts = false
                    });
                }
            }
        }

        private static void AddSymmetricPlacements(
            List<PlatePlacement> list,
            Point3d center,
            Vector3d uAxis,
            Vector3d vAxis,
            Vector3d normalAxis,
            double offsetDist,
            int count,
            bool placeBoltsOnFirstOnly,
            Vector3d? customOffsetAxis = null)
        {
            Vector3d offsetAxis = customOffsetAxis ?? normalAxis;
            if (count <= 1)
            {
                list.Add(new PlatePlacement
                {
                    Origin = center + offsetAxis * offsetDist,
                    UAxis = uAxis,
                    VAxis = vAxis,
                    NormalAxis = normalAxis,
                    PlaceBolts = true
                });
                return;
            }

            list.Add(new PlatePlacement
            {
                Origin = center + offsetAxis * offsetDist,
                UAxis = uAxis,
                VAxis = vAxis,
                NormalAxis = normalAxis,
                PlaceBolts = true
            });

            list.Add(new PlatePlacement
            {
                Origin = center - offsetAxis * offsetDist,
                UAxis = uAxis,
                VAxis = vAxis,
                NormalAxis = normalAxis,
                PlaceBolts = !placeBoltsOnFirstOnly
            });
        }

        private static List<Point2d> BuildSanitizedPolygon(ConnectionPlatePart part, out Vector2d centerShift)
        {
            centerShift = new Vector2d(0.0, 0.0);
            var pts = new List<Point2d>();
            if (part.OutlinePolygon != null && part.OutlinePolygon.Count >= 3)
            {
                foreach (var p in part.OutlinePolygon)
                {
                    if (p == null) continue;
                    var pt = new Point2d(p.X, p.Y);
                    if (pts.Count == 0 || pts[pts.Count - 1].GetDistanceTo(pt) > 1e-3)
                        pts.Add(pt);
                }

                if (pts.Count >= 3 && pts[0].GetDistanceTo(pts[pts.Count - 1]) <= 1e-3)
                    pts.RemoveAt(pts.Count - 1);

                if (pts.Count >= 3)
                {
                    double minX = pts.Min(pt => pt.X);
                    double maxX = pts.Max(pt => pt.X);
                    double minY = pts.Min(pt => pt.Y);
                    double maxY = pts.Max(pt => pt.Y);
                    double cx = (minX + maxX) * 0.5;
                    double cy = (minY + maxY) * 0.5;
                    if (Math.Abs(cx) > 1e-3 || Math.Abs(cy) > 1e-3)
                    {
                        centerShift = new Vector2d(cx, cy);
                        for (int k = 0; k < pts.Count; k++)
                            pts[k] = new Point2d(pts[k].X - cx, pts[k].Y - cy);
                    }
                }
            }

            if (pts.Count < 3)
            {
                double hw = Math.Max(20.0, part.WidthMm) * 0.5;
                double hl = Math.Max(20.0, part.LengthMm) * 0.5;
                pts.Clear();
                pts.Add(new Point2d(-hw, -hl));
                pts.Add(new Point2d(hw, -hl));
                pts.Add(new Point2d(hw, hl));
                pts.Add(new Point2d(-hw, hl));
            }

            return pts;
        }

        private static void BuildOrthonormalFrame(
            Vector3d mainAxis,
            Vector3d secondaryAxis,
            out Vector3d mainDir,
            out Vector3d secDir,
            out Vector3d outDir)
        {
            mainDir = mainAxis.Length > 1e-6 ? mainAxis.GetNormal() : Vector3d.ZAxis;

            Vector3d projectedSec = secondaryAxis.Length > 1e-6
                ? secondaryAxis - mainDir * secondaryAxis.DotProduct(mainDir)
                : new Vector3d(0.0, 0.0, 0.0);

            if (projectedSec.Length <= 1e-6)
            {
                Vector3d refAxis = Math.Abs(mainDir.DotProduct(Vector3d.XAxis)) < 0.9
                    ? Vector3d.XAxis
                    : Vector3d.YAxis;
                projectedSec = refAxis - mainDir * refAxis.DotProduct(mainDir);
            }

            secDir = projectedSec.GetNormal();
            outDir = mainDir.CrossProduct(secDir).GetNormal();
        }

        private static void ResolveBoltGeometry(
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            out double boltDia,
            out double boltLen)
        {
            var firstBolt = calcResult.BoltBillItems?.FirstOrDefault();
            boltDia = firstBolt != null && firstBolt.DiameterMm > 0
                ? firstBolt.DiameterMm
                : Math.Max(12, input.BoltDiameterMm);

            boltLen = firstBolt != null && firstBolt.LengthMm > 0
                ? firstBolt.LengthMm
                : (calcResult.RecommendedBoltLengthMm > 0 ? calcResult.RecommendedBoltLengthMm : Math.Max(60.0, boltDia * 3.5));
        }

        private static double ResolveBoltDiameterForHole(BoltHole2D hole, double fallbackDiameter)
        {
            if (hole != null && hole.DiameterMm > 4.0)
            {
                // 孔径通常比螺栓直径大 1.5~3mm，估算匹配公称直径
                return Math.Max(8.0, hole.DiameterMm - 2.0);
            }
            return fallbackDiameter;
        }

        private static ObjectId AppendEntityWithXData(
            BlockTableRecord ms,
            Transaction tr,
            Entity entity,
            ConnectionXDataInfo xdata)
        {
            ObjectId id = ms.AppendEntity(entity);
            tr.AddNewlyCreatedDBObject(entity, true);
            AttachConnectionXData(entity, xdata);
            return id;
        }

        private static void AttachConnectionXData(Entity entity, ConnectionXDataInfo xdata)
        {
            if (entity == null || xdata == null) return;
            using (var rb = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, XDataAppName),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"ConnectionId={xdata.ConnectionId}"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"ConnectionType={xdata.ConnectionType}"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"MainHandle={xdata.MainHandle}"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"SecondaryHandle={xdata.SecondaryHandle}"),
                new TypedValue((int)DxfCode.ExtendedDataReal, Math.Round(xdata.MaxEta, 4))))
            {
                entity.XData = rb;
            }
        }

        private static void EnsureLayerExists(Database db, Transaction tr, string layerName, short colorIndex)
        {
            LayerTable lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(layerName)) return;

            lt.UpgradeOpen();
            var ltr = new LayerTableRecord
            {
                Name = layerName,
                Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex)
            };
            lt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
        }

        private static void EnsureRegAppExists(Database db, Transaction tr, string appName)
        {
            RegAppTable rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (rat.Has(appName)) return;

            rat.UpgradeOpen();
            var ratr = new RegAppTableRecord { Name = appName };
            rat.Add(ratr);
            tr.AddNewlyCreatedDBObject(ratr, true);
        }
    }
}
