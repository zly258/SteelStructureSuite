using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Microsoft.Win32;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Diagnostics;
using SteelStructureSuite.Services.Dsl.Cad;
using SteelStructureSuite.Services.Interaction;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Views;
using Application=Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(SteelStructureSuite.Commands.DslParametricAssemblyCommands))]
namespace SteelStructureSuite.Commands
{
    public class DslParametricAssemblyCommands
    {
        [CommandMethod("SS_DSL_PLACE_PARAMETRIC",CommandFlags.Modal)]
        public void Place()
        {
            var doc=Application.DocumentManager.MdiActiveDocument;if(doc==null)return;
            var f=new OpenFileDialog{Title="选择具有整体参数定义的 DSL",Filter="SteelStructure DSL (*.dsl.json)|*.dsl.json"};
            using (SteelStructureSuite.Services.Settings.UserSettings.BeginHostModalScope())
            {
                if(f.ShowDialog()!=true)return;
            }
            try{PlaceInteractive(doc,doc.Editor,f.FileName);}
            catch(System.Exception ex){PluginDiagnosticsLog.LogException("DslParametricAssembly.Place",ex);doc.Editor.WriteMessage("\n整体参数化放置失败："+DslDisplayText.OneLine(ex.Message)+"\n");}
        }
        [CommandMethod("SS_DSL_EDIT_PARAMETRIC",CommandFlags.Modal)]
        public void Edit()
        {
            var doc=Application.DocumentManager.MdiActiveDocument;if(doc==null)return;
            var ed=doc.Editor;
            try
            {
                var selected=ed.GetEntity("\n选择整体参数化 DSL 的任一构件：");
                if(selected.Status!=PromptStatus.OK)return;
                if(!EditParametricEntity(doc,ed,selected.ObjectId))
                    ed.WriteMessage("\n所选实体不属于可整体参数编辑的 DSL 总成。\n");
            }
            catch(System.Exception ex){PluginDiagnosticsLog.LogException("DslParametricAssembly.Edit",ex);ed.WriteMessage("\n整体重建失败，原模型保留："+DslDisplayText.OneLine(ex.Message)+"\n");}
        }
        internal static bool EditParametricEntity(Document doc, Editor ed, Autodesk.AutoCAD.DatabaseServices.ObjectId selectedId)
        {
            if (doc == null || ed == null || selectedId.IsNull) return false;
            if (!DslParametricAssemblyCad.TryRead(doc.Database, selectedId, out var rec))
                return false;
            try
            {
                string title = "编辑整体参数";
                var parsed = SteelStructureSuite.Domain.Dsl.DslDocumentParser.Parse(rec.Source);
                if (parsed.IsSuccess && !string.IsNullOrWhiteSpace(parsed.Document?.Metadata?.DisplayName))
                    title = parsed.Document.Metadata.DisplayName.Trim();
                string focusGroup = ResolveFocusGroupForEntity(rec, selectedId);
                var values = PromptValuesWithDialog(ed, title, rec.Source, rec.Recipe, rec.Values, isEditMode: true,
                    focusGroup: focusGroup, allowOriginalOrigin: false, out _, out string effectiveRecipe, out _);
                if (values == null) return true;
                if (!string.IsNullOrEmpty(effectiveRecipe)) rec.Recipe = effectiveRecipe;
                var delta = DslParametricAssemblyCad.DescribeChanges(rec, values);
                if (delta.Removed.Count > 0)
                {
                    ed.WriteMessage("\n本次将移除已生成的具体构件: " + string.Join(", ", delta.Removed) + "。相关外部引用可能失效。");
                    var consent = ed.GetKeywords(new PromptKeywordOptions("\n确认移除上述构件？ [Yes/No] <No>: ", "Yes No") { AllowNone = true });
                    if (consent.Status != PromptStatus.OK || !string.Equals(consent.StringResult, "Yes", StringComparison.OrdinalIgnoreCase)) return true;
                }
                using (doc.LockDocument()) DslParametricAssemblyCad.Edit(doc.Database, rec, values, delta.Removed.ToArray());
                ed.Regen();
                ed.WriteMessage($"\n整体重建完成（保留 {delta.Retained.Count}、新增 {delta.Added.Count}、移除 {delta.Removed.Count}；接口实际贴合待核验；未经工程校核）。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslParametricAssembly.Edit", ex);
                ed.WriteMessage("\n整体重建失败，原模型保留：" + DslDisplayText.OneLine(ex.Message) + "\n");
            }
            return true;
        }

        private static string ResolveFocusGroupForEntity(ParametricAssemblyRecord rec, Autodesk.AutoCAD.DatabaseServices.ObjectId selectedId)
        {
            try
            {
                string handle = selectedId.Handle.ToString();
                string nodeId = rec?.Handles?.FirstOrDefault(kv => string.Equals(kv.Value, handle, StringComparison.OrdinalIgnoreCase)).Key;
                if (string.IsNullOrWhiteSpace(nodeId) || string.IsNullOrWhiteSpace(rec?.Recipe)) return null;
                var recipe = DslAssemblyParameters.ReadRecipe(rec.Recipe);
                var paramNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (var b in recipe.Bindings ?? new List<AssemblyParameterBinding>())
                {
                    if (!string.Equals(b?.NodeId, nodeId, StringComparison.Ordinal)) continue;
                    if (!string.IsNullOrWhiteSpace(b.Parameter)) paramNames.Add(b.Parameter);
                    if (b.Terms != null)
                        foreach (var t in b.Terms)
                            if (!string.IsNullOrWhiteSpace(t?.Parameter)) paramNames.Add(t.Parameter);
                }
                var matched = (recipe.Parameters ?? new List<AssemblyParameterDefinition>())
                    .FirstOrDefault(p => p != null && paramNames.Contains(p.Name) && !string.IsNullOrWhiteSpace(p.Group));
                return matched?.Group?.Trim();
            }
            catch
            {
                return null;
            }
        }

        internal static void PlaceInteractive(Document doc,Editor ed,string path,bool allowOriginalOrigin=true)
        {
            string recipePath=DslAssemblyParameters.SidecarPath(path);
            if(!File.Exists(recipePath))throw new InvalidOperationException("该 DSL 尚无经过定义的整体参数侧车；不将静态散件误称为参数化整体。");
            string source=File.ReadAllText(path),recipe=File.ReadAllText(recipePath);
            // 交互前预校验源文件与参数侧车，避免无效输入弹出窗口。
            DslAssemblyParameters.Resolve(source,recipe);
            string displayName=Path.GetFileNameWithoutExtension(path).Replace(".dsl",string.Empty);
            var values=PromptValuesWithDialog(ed,displayName,source,recipe,null,isEditMode:false,
                focusGroup:null,allowOriginalOrigin:allowOriginalOrigin,
                out string resolvedJson,out string effectiveRecipe,out bool placeAtOriginalOrigin);
            if(values==null)return;
            if(!string.IsNullOrEmpty(effectiveRecipe))recipe=effectiveRecipe;
            if(string.IsNullOrEmpty(resolvedJson))
                resolvedJson=DslAssemblyParameters.Resolve(source,recipe,values);
            var previewReport=DslGeometryGate.DryRun(resolvedJson,out var previewPlan);
            if(!previewReport.CanExecuteGeometry||previewPlan==null)
                throw new InvalidOperationException(DslDisplayText.FailureSummary(previewReport,true));

            if(placeAtOriginalOrigin)
            {
                using(doc.LockDocument())DslParametricAssemblyCad.Place(doc.Database,source,recipe,values,Autodesk.AutoCAD.Geometry.Point3d.Origin,0.0);
                ed.Regen();
                ed.WriteMessage("\n整体按原图坐标放置完成（选中任意构件执行 SS_DSL_EDIT_PARAMETRIC 或 SS_EDIT 可编辑参数；未经工程校核）。\n");
                return;
            }

            // 基于确认后的参数构建单线预览计划，使用 DrawJig 动态放置（支持 R 旋转 90°、E 指定标高）。
            var jig=new DslPlacementJig(previewPlan,displayName);
            var dragRes=ed.Drag(jig);
            if(dragRes.Status!=PromptStatus.OK)return;
            using(doc.LockDocument())DslParametricAssemblyCad.Place(doc.Database,source,recipe,values,jig.PickedOrigin,jig.RotationRad);
            ed.Regen();ed.WriteMessage("\n整体放置完成（选中任意构件执行 SS_DSL_EDIT_PARAMETRIC / SS_EDIT 或右键「修改钢结构参数」可再次编辑参数；未经工程校核）。\n");
        }
        private static Dictionary<string,string> PromptValuesWithDialog(Editor ed,string modelName,string source,string recipe,Dictionary<string,string> previous,bool isEditMode,string focusGroup,bool allowOriginalOrigin,out string resolvedJson,out string effectiveRecipe,out bool placeAtOriginalOrigin)
        {
            resolvedJson=null;
            effectiveRecipe=null;
            placeAtOriginalOrigin=false;
            var dlg=new DslParameterDialog(modelName,source,recipe,previous,isEditMode,focusGroup,allowOriginalOrigin);
            bool? ok=UserSettings.ShowModalWindowOnAutoCad(dlg);
            if(ok!=true)return null;
            resolvedJson=dlg.ResolvedJson;
            effectiveRecipe=dlg.EffectiveRecipeJson;
            placeAtOriginalOrigin=dlg.PlaceAtOriginalOrigin;
            return dlg.SelectedValues;
        }
        private static Dictionary<string,string> PromptValues(Editor ed,string recipe,Dictionary<string,string> previous)
        {
            var values=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var p in DslAssemblyParameters.ReadRecipe(recipe).Parameters)
            {
                string current=previous!=null&&previous.TryGetValue(p.Name,out var old)?old:p.DefaultValue;
                string range=p.Type=="section"?string.Join(" / ",p.Choices):$"{p.Min}~{p.Max}"+(p.Type=="length"?" mm":p.Type=="angle"?" deg":"");
                var prompt=new PromptStringOptions($"\n{p.Name} ({range}) <{current}>: "){AllowSpaces=true};
                var result=ed.GetString(prompt);
                if(result.Status==PromptStatus.Cancel||result.Status==PromptStatus.Error)return null;
                if(result.Status!=PromptStatus.OK&&result.Status!=PromptStatus.None)return null;
                values.Add(p.Name,string.IsNullOrWhiteSpace(result.StringResult)?current:result.StringResult.Trim());
            }
            return values;
        }
    }
}
