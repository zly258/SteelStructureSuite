using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Microsoft.Win32;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Dsl.Cad;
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
            catch(System.Exception ex){doc.Editor.WriteMessage("\n整体参数化放置失败："+ex.Message+"\n");}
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
                var rec=DslParametricAssemblyCad.Read(doc.Database,selected.ObjectId);
                var values=PromptValues(ed,rec.Recipe,rec.Values);
                if(values==null)return;
                var delta=DslParametricAssemblyCad.DescribeChanges(rec,values);
                if(delta.Removed.Count>0)
                {
                    ed.WriteMessage("\n本次将移除已生成的具体构件: "+string.Join(", ",delta.Removed)+"。相关外部引用可能失效。");
                    var consent=ed.GetKeywords(new PromptKeywordOptions("\n确认移除上述构件？ [Yes/No] <No>: ","Yes No"){AllowNone=true});
                    if(consent.Status!=PromptStatus.OK||!string.Equals(consent.StringResult,"Yes",StringComparison.OrdinalIgnoreCase))return;
                }
                // Source values and ALL previous members are checked again before the atomic update.
                using(doc.LockDocument())DslParametricAssemblyCad.Edit(doc.Database,rec,values,delta.Removed.ToArray());
                ed.Regen();ed.WriteMessage($"\nDSL 整体已参数重建；保留 {delta.Retained.Count} 件的句柄与位号，新增 {delta.Added.Count} 件，移除 {delta.Removed.Count} 件；组 ID 不变。声明接口仅完成包围盒分离筛选，原生实际贴合待核验。未经工程校核。\n");
            }
            catch(System.Exception ex){ed.WriteMessage("\n整体重建失败，原模型保留："+ex.Message+"\n");}
        }
        internal static void PlaceInteractive(Document doc,Editor ed,string path)
        {
            string recipePath=DslAssemblyParameters.SidecarPath(path);
            if(!File.Exists(recipePath))throw new InvalidOperationException("该 DSL 尚无经过定义的整体参数侧车；不将静态散件误称为参数化整体。");
            string source=File.ReadAllText(path),recipe=File.ReadAllText(recipePath);
            // Precheck source/recipe before asking the operator for dimensions.
            DslAssemblyParameters.Resolve(source,recipe);
            var values=PromptValues(ed,recipe,null);
            if(values==null)return;
            var point=ed.GetPoint("\n请选择整体插入基点：");if(point.Status!=PromptStatus.OK)return;
            var angle=ed.GetAngle(new PromptAngleOptions("\n整体转角 (度) <0>: "){BasePoint=point.Value,UseBasePoint=true,AllowNone=true,DefaultValue=0});
            if(angle.Status!=PromptStatus.OK&&angle.Status!=PromptStatus.None)return;
            using(doc.LockDocument())DslParametricAssemblyCad.Place(doc.Database,source,recipe,values,point.Value,angle.Status==PromptStatus.None?0:angle.Value);
            ed.Regen();ed.WriteMessage("\n整体已放置。使用 SS_DSL_EDIT_PARAMETRIC 修改整体尺寸/型钢与受支持数量。声明接口仅完成包围盒分离筛选，原生实际贴合待核验；未经工程校核。\n");
        }
        private static Dictionary<string,string> PromptValues(Editor ed,string recipe,Dictionary<string,string> previous)
        {
            var values=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var p in DslAssemblyParameters.ReadRecipe(recipe).Parameters)
            {
                string current=previous!=null&&previous.TryGetValue(p.Name,out var old)?old:p.DefaultValue;
                string range=p.Type=="section"?string.Join(" / ",p.Choices):$"{p.Min}~{p.Max}"+(p.Type=="length"?" mm":"");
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
