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
        private Point3d _currentPt = Point3d.Origin;
        private double _rotationRad;

        public Point3d PickedOrigin => _currentPt;
        public double RotationRad => _rotationRad;

        public AssemblyPlacementJig(AssemblyTemplate template)
        {
            _template = template ?? new AssemblyTemplate();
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
            JigPromptPointOptions opts = new JigPromptPointOptions(
                $"\n请拾取组合体模板 [{_template.Name}] 插入基点: ")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates
                                  | UserInputControls.GovernedByOrthoMode
                                  | UserInputControls.GovernedByUCSDetect
            };
            opts.Keywords.Add("R", "R", "旋转90°(R)");

            PromptPointResult res = prompts.AcquirePoint(opts);
            if (res.Status == PromptStatus.Keyword)
            {
                if (string.Equals(res.StringResult, "R", StringComparison.OrdinalIgnoreCase))
                {
                    _rotationRad += Math.PI * 0.5;
                    return SamplerStatus.OK;
                }
                return SamplerStatus.NoChange;
            }
            if (res.Status != PromptStatus.OK) return SamplerStatus.Cancel;

            if (res.Value.DistanceTo(_currentPt) < 1e-2)
                return SamplerStatus.NoChange;

            _currentPt = res.Value;
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            short oldColor = draw.SubEntityTraits.Color;
            draw.SubEntityTraits.Color = 3; // 亮绿色实时预览整组线框

            foreach (AssemblyTemplateMember m in _template.Members)
            {
                SteelStructureParams p = m.ToParams(_currentPt, _rotationRad);
                var segs = SteelStructureBuilder.BuildFastPreviewWireframeLines(p);
                foreach (var seg in segs)
                {
                    draw.Geometry.WorldLine(seg.Item1, seg.Item2);
                }
            }

            draw.SubEntityTraits.Color = oldColor;
            return true;
        }
    }
}
