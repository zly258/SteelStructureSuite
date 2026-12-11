using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Templates;

namespace SteelStructureSuite.Services.Interaction
{
    /// <summary>
    /// 自由组合体模板动态放置交互器：实时渲染整组线框，支持按 R 旋转 90° 后点击落位。
    /// </summary>
    public class AssemblyPlacementJig : DrawJig
    {
        private readonly AssemblyTemplate _template;
        private readonly List<Tuple<Point3d, Point3d>> _localSegments = new List<Tuple<Point3d, Point3d>>();
        private readonly JigPromptPointOptions _cachedPromptOpts;
        private Point3d _currentPt = Point3d.Origin;
        private double _rotationRad;
        private Matrix3d _cachedWorldMatrix = Matrix3d.Identity;
        private bool _matrixDirty = true;

        public Point3d PickedOrigin => _currentPt;
        public double RotationRad => _rotationRad;

        public AssemblyPlacementJig(AssemblyTemplate template)
        {
            _template = template ?? new AssemblyTemplate();
            // 构造时一次性预计算全部成员在组合体局部坐标系下的预览线框，拖动期间零克隆、零重复构建
            if (_template.Members != null)
            {
                for (int i = 0; i < _template.Members.Count; i++)
                {
                    SteelStructureParams localP = _template.Members[i].ToParams(Point3d.Origin, 0.0);
                    List<Tuple<Point3d, Point3d>> segs = SteelStructureBuilder.BuildFastPreviewWireframeLines(localP);
                    if (segs != null && segs.Count > 0)
                        _localSegments.AddRange(segs);
                }
            }

            _cachedPromptOpts = new JigPromptPointOptions(
                $"\n请拾取组合体模板 [{_template.Name}] 插入基点: ")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates
                                  | UserInputControls.GovernedByOrthoMode
                                  | UserInputControls.GovernedByUCSDetect
            };
            _cachedPromptOpts.Keywords.Add("R", "R", "旋转90°(R)");
        }

        public List<SteelStructureParams> BuildPlacedMembers()
        {
            var list = new List<SteelStructureParams>();
            if (_template?.Members == null) return list;
            foreach (AssemblyTemplateMember m in _template.Members)
            {
                list.Add(m.ToParams(_currentPt, _rotationRad));
            }
            return list;
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            PromptPointResult res = prompts.AcquirePoint(_cachedPromptOpts);
            if (res.Status == PromptStatus.Keyword)
            {
                if (string.Equals(res.StringResult, "R", StringComparison.OrdinalIgnoreCase))
                {
                    _rotationRad = (_rotationRad + Math.PI * 0.5) % (Math.PI * 2.0);
                    _matrixDirty = true;
                    return SamplerStatus.OK;
                }
                return SamplerStatus.NoChange;
            }
            if (res.Status != PromptStatus.OK) return SamplerStatus.Cancel;

            if (res.Value.DistanceTo(_currentPt) < 1e-2)
                return SamplerStatus.NoChange;

            _currentPt = res.Value;
            _matrixDirty = true;
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            short oldColor = draw.SubEntityTraits.Color;
            draw.SubEntityTraits.Color = 3; // 亮绿色实时预览整组线框

            if (_matrixDirty)
            {
                _cachedWorldMatrix = Matrix3d.Displacement(_currentPt - Point3d.Origin) *
                                     Matrix3d.Rotation(_rotationRad, Vector3d.ZAxis, Point3d.Origin);
                _matrixDirty = false;
            }

            for (int i = 0; i < _localSegments.Count; i++)
            {
                var seg = _localSegments[i];
                draw.Geometry.WorldLine(
                    seg.Item1.TransformBy(_cachedWorldMatrix),
                    seg.Item2.TransformBy(_cachedWorldMatrix));
            }

            draw.SubEntityTraits.Color = oldColor;
            return true;
        }
    }
}
