using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>
    /// A sidecar recipe is separate from the immutable as-drawn DSL. Only explicitly
    /// listed source slots may be changed using finite affine arithmetic. Version 2 also allows bounded, same-member linear repeats.
    /// No code, scripting, reflection, arithmetic strings, or implicit global scaling.
    /// </summary>
    public static class DslAssemblyParameters
    {
        public const int FixedMemberLimit=2000;
        public const int RepeatedMemberLimit=500;
        public static int MemberLimit(int version)=>version==1?FixedMemberLimit:RepeatedMemberLimit;
        public const int MaxExpressionDepth=4;
        private static readonly HashSet<string> AllowedMathOps=new HashSet<string>(StringComparer.Ordinal){"hypot","atan2","min","max","floor"};
        /// <summary>Evaluates a bounded, non-Turing-complete math operator expression (depth &lt;= 4, no eval/loops).</summary>
        public static double EvaluateBoundedOp(string op, IReadOnlyList<double> args)
        {
            if(string.IsNullOrEmpty(op)||!AllowedMathOps.Contains(op))throw Bad("unsupported math op: "+op);
            if(args==null||args.Count==0||args.Count>4||args.Any(a=>!Finite(a)||Math.Abs(a)>1e8))throw Bad("invalid args for op: "+op);
            double res;
            switch(op)
            {
                case "hypot":
                    if(args.Count<2||args.Count>3)throw Bad("hypot expects 2 or 3 arguments");
                    double sumSq=0;foreach(var a in args)sumSq+=a*a;
                    res=Math.Sqrt(sumSq);break;
                case "atan2":
                    if(args.Count!=2)throw Bad("atan2 expects 2 arguments (y, x)");
                    res=Math.Atan2(args[0],args[1])*180.0/Math.PI;break;
                case "min": res=args.Min();break;
                case "max": res=args.Max();break;
                case "floor":
                    if(args.Count!=1)throw Bad("floor expects 1 argument");
                    res=Math.Floor(args[0]);break;
                default: throw Bad("unsupported math op: "+op);
            }
            if(!Finite(res)||Math.Abs(res)>1e8)throw Bad("math op result out of bounds: "+op);
            return res;
        }
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly Regex Name = new Regex("^[A-Za-z][A-Za-z0-9_]{0,63}$");
        public static string SidecarPath(string source) => source.EndsWith(".dsl.json", StringComparison.OrdinalIgnoreCase)
            ? source.Substring(0,source.Length-9)+".parameters.json" : throw new ArgumentException("Expected .dsl.json");
        private static ArgumentException Bad(string msg) => new ArgumentException("DSL assembly parameters: "+msg);
        private static bool Finite(double n) => !double.IsNaN(n) && !double.IsInfinity(n);
        /// <summary>安全求值无 eval 的参数显隐/启用条件表达式（支持 ||、&&、==、!=、>=、<=、>、< 与布尔参数名）。</summary>
        public static bool EvaluateCondition(string expr, IReadOnlyDictionary<string, string> values)
        {
            if (string.IsNullOrWhiteSpace(expr)) return true;
            if (values == null) return true;

            string[] orBranches = expr.Split(new[] { "||" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string orBranch in orBranches)
            {
                bool branchOk = true;
                string[] andTerms = orBranch.Split(new[] { "&&" }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string rawTerm in andTerms)
                {
                    if (!EvaluateSingleClause(rawTerm.Trim(), values))
                    {
                        branchOk = false;
                        break;
                    }
                }
                if (branchOk && andTerms.Length > 0) return true;
            }
            return false;
        }

        private static bool EvaluateSingleClause(string clause, IReadOnlyDictionary<string, string> values)
        {
            if (string.IsNullOrWhiteSpace(clause)) return true;
            bool negated = false;
            if (clause.StartsWith("!", StringComparison.Ordinal))
            {
                negated = true;
                clause = clause.Substring(1).Trim();
            }

            string[] ops = { ">=", "<=", "==", "!=", ">", "<" };
            foreach (string op in ops)
            {
                int idx = clause.IndexOf(op, StringComparison.Ordinal);
                if (idx <= 0) continue;

                string key = clause.Substring(0, idx).Trim();
                string rhs = clause.Substring(idx + op.Length).Trim().Trim('\'', '"');
                if (!values.TryGetValue(key, out string lhs)) return negated;
                lhs = (lhs ?? string.Empty).Trim();

                bool res;
                if (double.TryParse(lhs, NumberStyles.Float, Inv, out double ln) &&
                    double.TryParse(rhs, NumberStyles.Float, Inv, out double rn))
                {
                    switch (op)
                    {
                        case "==": res = Math.Abs(ln - rn) <= 1e-9; break;
                        case "!=": res = Math.Abs(ln - rn) > 1e-9; break;
                        case ">=": res = ln >= rn - 1e-9; break;
                        case "<=": res = ln <= rn + 1e-9; break;
                        case ">": res = ln > rn + 1e-9; break;
                        case "<": res = ln < rn - 1e-9; break;
                        default: res = false; break;
                    }
                }
                else
                {
                    int cmp = string.Compare(lhs, rhs, StringComparison.OrdinalIgnoreCase);
                    res = op == "==" ? cmp == 0 : op == "!=" && cmp != 0;
                }
                return negated ? !res : res;
            }

            if (!values.TryGetValue(clause, out string bare) || string.IsNullOrWhiteSpace(bare))
                return negated;
            string b = bare.Trim();
            bool truthy = !string.Equals(b, "0", StringComparison.OrdinalIgnoreCase) &&
                          !string.Equals(b, "false", StringComparison.OrdinalIgnoreCase);
            return negated ? !truthy : truthy;
        }

        public static AssemblyParameterRecipe ReadRecipe(string json)
        {
            // Reject misspelled and duplicated recipe keys rather than silently ignoring them.
            var root = ParseXml(json).DocumentElement;
            Keys(root,"version sourceSha256 parameters bindings constraints contacts repeats holeArrays presets visibilityRules");
            foreach(XmlElement p in Elements(Child(root,"parameters"))) Keys(p,"name type defaultValue min max choices label displayName description group order unit visibleWhen enabledWhen");
            foreach(XmlElement vr in Elements(Child(root,"visibilityRules"))) Keys(vr,"nodeId nodePrefix visibleWhen description");
            foreach(XmlElement pr in Elements(Child(root,"presets")))
            {
                Keys(pr,"name label displayName description values");
            }
            foreach(XmlElement b in Elements(Child(root,"bindings")))
            {
                Keys(b,"nodeId target parameter constant terms op args");
                foreach(XmlElement t in Elements(Child(b,"terms"))) Keys(t,"parameter coefficient dimension");
            }
            foreach(XmlElement c in Elements(Child(root,"constraints")))
            {
                Keys(c,"description minimum constant terms");
                foreach(XmlElement t in Elements(Child(c,"terms"))) Keys(t,"parameter coefficient dimension");
            }
            foreach(XmlElement repeat in Elements(Child(root,"repeats")))
            {
                Keys(repeat,"nodePrefix idDigits countParameter axis start end minimumSpacing contactTargets");
                foreach(string field in new[]{"start","end","minimumSpacing"})
                {
                    var expression=Child(repeat,field);
                    Keys(expression,"constant terms op args");
                    foreach(XmlElement t in Elements(Child(expression,"terms"))) Keys(t,"parameter coefficient dimension");
                }
            }
            var holeArraySlot=Child(root,"holeArrays");
            if(holeArraySlot!=null&&holeArraySlot.GetAttribute("type")!="array")throw Bad("holeArrays must be an array");
            foreach(var grid in Elements(holeArraySlot))
            {
                Keys(grid,"nodeId diameterMm pitchUMm pitchVMm rowCount columnLengthMm exclusions");
                void ExpressionKeys(XmlElement expression)
                {
                    Keys(expression,"constant terms op args");
                    foreach(var t in Elements(Child(expression,"terms")))Keys(t,"parameter coefficient dimension");
                }
                ExpressionKeys(Child(grid,"columnLengthMm"));
                var exclusionsSlot=Child(grid,"exclusions");
                if(exclusionsSlot!=null&&exclusionsSlot.GetAttribute("type")!="array")throw Bad("hole grid exclusions must be an array");
                foreach(var r in Elements(exclusionsSlot))
                {
                    Keys(r,"minU maxU minV maxV");
                    foreach(string field in new[]{"minU","maxU","minV","maxV"})ExpressionKeys(Child(r,field));
                }
            }
            return DslJsonCodec.DeserializeWithDataContract<AssemblyParameterRecipe>(json);
        }
        private static XmlDocument ParseXml(string json)
        {
            if (string.IsNullOrWhiteSpace(json)||Encoding.UTF8.GetByteCount(json)>20000000) throw Bad("invalid input size");
            using(var r=JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json),new XmlDictionaryReaderQuotas{MaxDepth=64,MaxArrayLength=1000000,MaxStringContentLength=20000000,MaxBytesPerRead=4096,MaxNameTableCharCount=1000000}))
            {
                var x=new XmlDocument{XmlResolver=null}; x.Load(r); return x;
            }
        }
        private static IEnumerable<XmlElement> Elements(XmlElement e)=>e==null?Enumerable.Empty<XmlElement>():e.ChildNodes.OfType<XmlElement>();
        // JsonReaderWriterFactory represents JSON properties that are not XML names
        // (notably "$schema") as <a:item xmlns:a="item" item="$schema">.
        // Use the original JSON key for allowlists and identity checks; a plain
        // property named "item" must never be mistaken for the mapped property.
        private static string PropertyName(XmlElement e) =>
            e.NamespaceURI=="item" && e.LocalName=="item" && e.HasAttribute("item")
                ? e.GetAttribute("item") : e.LocalName;
        private static XmlElement Child(XmlElement e,string name)=>Elements(e).SingleOrDefault(x=>PropertyName(x)==name);
        private static void Keys(XmlElement obj,string allowed)
        {
            if(obj==null||obj.GetAttribute("type")!="object")throw Bad("expected object");
            var seen=new HashSet<string>(StringComparer.Ordinal);
            var names=allowed.Split(' ');
            foreach(var e in Elements(obj))
            {
                string name=PropertyName(e);
                if(!names.Contains(name)||!seen.Add(name))throw Bad("unexpected or duplicate field "+name);
            }
        }
        // Only explicitly documented source profile slots, never generic JSON paths.
        // Canonical indices avoid aliases, duplicate binding bypasses and array growth.
        private static XmlElement ExplicitSlot(XmlElement node,string target)
        {
            var head=Regex.Match(target??"", @"^ellipsoidalHead\.(outerDiameterMm|riseMm|wallThicknessMm|straightFlangeMm)$");
            if(head.Success)
            {
                if(Child(node,"structureType")?.InnerText!=DslEllipsoidalHead.Type)throw Bad("ellipsoidal head binding requires actual head");
                return Child(Child(node,"ellipsoidalHead"),head.Groups[1].Value);
            }
            var tshell=Regex.Match(target??"", @"^tankShell\.(diameterMm|totalHeightMm)$");
            if(tshell.Success)
            {
                if(Child(node,"structureType")?.InnerText!=DslTankShell.Type)throw Bad("tankShell binding requires TankShell node");
                return Child(Child(node,"tankShell"),tshell.Groups[1].Value);
            }
            var tstair=Regex.Match(target??"", @"^tankSpiralStair\.(tankDiameterMm|totalHeightMm|startAngleDeg|slopeDeg|stairWidthMm|innerClearanceMm|stepRiseMm|handrailHeightMm)$");
            if(tstair.Success)
            {
                if(Child(node,"structureType")?.InnerText!=DslTankSpiralStair.Type)throw Bad("tankSpiralStair binding requires TankSpiralStair node");
                return Child(Child(node,"tankSpiralStair"),tstair.Groups[1].Value);
            }
            var tplat=Regex.Match(target??"", @"^tankRoofPlatform\.(tankDiameterMm|elevationMm|innerRadiusMm|outerRadiusMm|startAngleDeg|sweepAngleDeg|deckThicknessMm|supportHeightMm|handrailHeightMm)$");
            if(tplat.Success)
            {
                if(Child(node,"structureType")?.InnerText!=DslTankRoofPlatform.Type)throw Bad("tankRoofPlatform binding requires TankRoofPlatform node");
                return Child(Child(node,"tankRoofPlatform"),tplat.Groups[1].Value);
            }
            var saddle=Regex.Match(target??"", @"^saddleSupport\.(vesselOuterDiameterMm|wrapAngleDeg|centerHeightMm|saddleWidthMm|webThicknessMm|wearPlateThicknessMm|basePlateLengthMm|basePlateWidthMm|basePlateThicknessMm|anchorBoltDiameterMm|anchorBoltSpacingYmm)$");
            if(saddle.Success)
            {
                if(Child(node,"structureType")?.InnerText!=DslSaddleSupport.Type)throw Bad("saddleSupport binding requires SaddleSupport node");
                return Child(Child(node,"saddleSupport"),saddle.Groups[1].Value);
            }
            var cap=Regex.Match(target??"", @"^sphericalCap\.(baseDiameterMm|riseMm|wallThicknessMm)$");
            if(cap.Success)
            {
                if(Child(node,"structureType")?.InnerText!=DslSphericalCap.Type)throw Bad("spherical cap binding requires actual cap");
                return Child(Child(node,"sphericalCap"),cap.Groups[1].Value);
            }
            var w=Regex.Match(target??"", @"^profileExtrusion\.(clipPlanes\[(0|[1-7])\]\.point|transverseBores\[(0|[1-9][0-9]{0,2})\]\.center)\[(0|1|2)\]$");
            if(w.Success)
            {
                if(Child(node,"structureType")?.InnerText!=DslProfileExtrusion.Type)throw Bad("world feature slot requires ProfileExtrusion");
                var worldSpec=Child(node,"profileExtrusion");bool clip=w.Groups[2].Success;
                int row=int.Parse(w.Groups[clip?2:3].Value,Inv),axis=int.Parse(w.Groups[4].Value,Inv);
                return Elements(Child(Elements(Child(worldSpec,clip?"clipPlanes":"transverseBores")).ElementAtOrDefault(row),clip?"point":"center")).ElementAtOrDefault(axis);
            }
            var cs=Regex.Match(target??"",@"^clippedSteelStock\.(spanMm|deltaZMm|sectionRollDeg|clipPlanes\[(0|[1-7])\]\.point\[(0|1|2)\])$");
            if(cs.Success)
            {
                if(Child(node,"structureType")?.InnerText!=DslClippedSteelStock.Type)throw Bad("clipped stock target requires actual stock");
                var stock=Child(node,"clippedSteelStock");
                if(cs.Groups[2].Success)
                    return Elements(Child(Elements(Child(stock,"clipPlanes")).ElementAtOrDefault(int.Parse(cs.Groups[2].Value,Inv)),"point")).ElementAtOrDefault(int.Parse(cs.Groups[3].Value,Inv));
                return Child(stock,cs.Groups[1].Value);
            }
            var t=Regex.Match(target??"",@"^circularTubePath\.(outerDiameterMm|wallThicknessMm|startCapMm|endCapMm|helixRadiusMm|helixRiseMm|helixSweepDeg|points\[(0|[1-9][0-9]?)\]\[(0|1)\]|cornerRadiiMm\[(0|[1-9][0-9]?)\])$");
            if(t.Success)
            {
                if(Child(node,"structureType")?.InnerText!=DslCircularTubePath.Type)throw Bad("path target requires CircularTubePath");
                var ts=Child(node,"circularTubePath");
                if(t.Groups[2].Success)return Elements(Elements(Child(ts,"points")).ElementAtOrDefault(int.Parse(t.Groups[2].Value,Inv))).ElementAtOrDefault(int.Parse(t.Groups[3].Value,Inv));
                if(t.Groups[4].Success)return Elements(Child(ts,"cornerRadiiMm")).ElementAtOrDefault(int.Parse(t.Groups[4].Value,Inv));
                return Child(ts,t.Groups[1].Value);
            }
            var m=Regex.Match(target??"",@"^(profileExtrusion|profileRevolution)\.(lengthMm|radiusMm|sweepDeg|helixRiseMm|circularTube\.(?:outerDiameterMm|wallThicknessMm)|(?:profile|holes)\[(0|[1-9][0-9]{0,2})\]\[(0|1|2)\])$");
            if(!m.Success)throw Bad("unsupported target "+target);
            string kind=m.Groups[1].Value,field=m.Groups[2].Value;
            bool extrusion=kind=="profileExtrusion";
            if(Child(node,"structureType")?.InnerText!=(extrusion?DslProfileExtrusion.Type:DslProfileRevolution.Type))throw Bad("explicit binding must match source type");
            var spec=Child(node,kind);
            if(field=="lengthMm"&&extrusion||!extrusion&&(field=="radiusMm"||field=="sweepDeg"||field=="helixRiseMm"))return Child(spec,field);
            if(!extrusion&&field.StartsWith("circularTube.",StringComparison.Ordinal))return Child(Child(spec,"circularTube"),field.Substring(13));
            if(m.Groups[3].Success)
            {
                bool holes=field.StartsWith("holes[",StringComparison.Ordinal);
                int r=int.Parse(m.Groups[3].Value,Inv),c=int.Parse(m.Groups[4].Value,Inv);
                if(holes&&!extrusion||!holes&&c>1)throw Bad("invalid explicit array coordinate");
                return Elements(Elements(Child(spec,holes?"holes":"profile")).ElementAtOrDefault(r)).ElementAtOrDefault(c);
            }
            throw Bad("unsupported target "+target);
        }

        public static string Resolve(string sourceJson,string recipeJson,IReadOnlyDictionary<string,string> overrides=null)
            =>Resolve(sourceJson, recipeJson, overrides, out _);

        public static string Resolve(string sourceJson,string recipeJson,IReadOnlyDictionary<string,string> overrides,out List<List<string>> resolvedContacts)
        {
            resolvedContacts=new List<List<string>>();
            var recipe=ReadRecipe(recipeJson);
            string hash;
            using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sourceJson))).Replace("-","").ToLowerInvariant();
            if(recipe==null||(recipe.Version!=1&&recipe.Version!=2)||recipe.SourceSha256!=hash) throw Bad("recipe source fingerprint/version mismatch");
            if(recipe.Version==1 && recipe.Repeats!=null ||
                recipe.Version==2 && (recipe.Repeats==null||recipe.Repeats.Count<1||recipe.Repeats.Count>32))
                throw Bad("repeat definitions require version 2");
            if(recipe.Parameters==null||recipe.Parameters.Count<1||recipe.Parameters.Count>64||recipe.Bindings==null||recipe.Bindings.Count<1||recipe.Bindings.Count>20000)
                throw Bad("invalid parameter/binding count");
            var values=new Dictionary<string,string>(StringComparer.Ordinal);
            var definitions=new Dictionary<string,AssemblyParameterDefinition>(StringComparer.Ordinal);
            foreach(var p in recipe.Parameters)
            {
                if(p==null||!Name.IsMatch(p.Name??"")||definitions.ContainsKey(p.Name))throw Bad("invalid or duplicate parameter name");
                definitions.Add(p.Name,p);
                string v=overrides!=null&&overrides.TryGetValue(p.Name,out string changed)?changed:p.DefaultValue;
                if(p.Type=="section")
                {
                    if(p.Choices==null||p.Choices.Count<1||p.Choices.Count>128||!p.Choices.Contains(p.DefaultValue)||!p.Choices.Contains(v)||
                        p.Choices.Any(c=>string.IsNullOrEmpty(c)||SectionCatalogService.TryFindByName(c)==null))
                        throw Bad("invalid section choice for "+p.Name);
                }
                else
                {
                    if((p.Type!="length"&&p.Type!="integer"&&p.Type!="angle")||!p.Min.HasValue||!p.Max.HasValue||!Finite(p.Min.Value)||!Finite(p.Max.Value)||p.Min<(p.Type=="angle"?-359.999:0)||p.Max>(p.Type=="angle"?359.999:1000000)||p.Min>p.Max)
                        throw Bad("invalid numeric definition for "+p.Name);
                    foreach(string item in new[]{p.DefaultValue,v})
                    {
                        if(!double.TryParse(item,NumberStyles.Float,Inv,out double n)||!Finite(n)||n<p.Min||n>p.Max||(p.Type=="integer"&&n!=Math.Truncate(n)))
                            throw Bad("parameter out of bounds: "+p.Name);
                    }
                }
                values.Add(p.Name,v);
            }
            if(overrides!=null&&overrides.Keys.Any(k=>!definitions.ContainsKey(k)))throw Bad("unknown override");
            double Evaluate(double constant,List<AssemblyParameterTerm> terms,bool defaults=false)
            {
                if(!Finite(constant)||Math.Abs(constant)>1e8||terms==null||terms.Count<1||terms.Count>32)throw Bad("invalid affine expression");
                double result=constant;
                foreach(var t in terms)
                {
                    if(t==null||string.IsNullOrEmpty(t.Parameter)||!definitions.TryGetValue(t.Parameter,out var d)||!Finite(t.Coefficient)||Math.Abs(t.Coefficient)>1e6)
                        throw Bad("invalid affine term");
                    double val;
                    if(d.Type=="section")
                    {
                        var s=SectionCatalogService.TryFindByName(defaults?d.DefaultValue:values[d.Name]);
                        switch(t.Dimension){case "H":val=s.H;break;case "B":val=s.B;break;case "Tw":val=s.Tw;break;case "Tf":val=s.Tf;break;default:throw Bad("invalid catalog dimension");}
                    }
                    else
                    {
                        if(!string.IsNullOrEmpty(t.Dimension))throw Bad("numeric parameter has no section dimension");
                        val=double.Parse(defaults?d.DefaultValue:values[d.Name],Inv);
                    }
                    result+=t.Coefficient*val;
                }
                if(!Finite(result)||Math.Abs(result)>1e8)throw Bad("expression result out of bounds");
                return result;
            }
            double EvalExpr(AssemblyAffineExpression expr,bool defaults=false,int depth=0)
            {
                if(expr==null)throw Bad("missing expression");
                if(depth>MaxExpressionDepth)throw Bad("expression nesting exceeds limit");
                if(!string.IsNullOrEmpty(expr.Op))
                {
                    if(expr.Terms!=null&&expr.Terms.Count>0)throw Bad("op expression cannot mix terms");
                    var args=(expr.Args??new List<AssemblyAffineExpression>()).Select(a=>EvalExpr(a,defaults,depth+1)).ToList();
                    return EvaluateBoundedOp(expr.Op,args);
                }
                if(expr.Args!=null&&expr.Args.Count>0)throw Bad("args requires op");
                return Evaluate(expr.Constant,expr.Terms,defaults);
            }
            double EvalBinding(AssemblyParameterBinding b,bool defaults=false)
            {
                if(!string.IsNullOrEmpty(b.Op))
                {
                    if(b.Terms!=null&&b.Terms.Count>0)throw Bad("op expression cannot mix terms");
                    return EvalExpr(new AssemblyAffineExpression{Constant=b.Constant,Terms=b.Terms,Op=b.Op,Args=b.Args},defaults);
                }
                if(b.Args!=null&&b.Args.Count>0)throw Bad("args requires op");
                return Evaluate(b.Constant,b.Terms,defaults);
            }
            foreach(var c in recipe.Constraints??new List<AssemblyParameterConstraint>())
                if(c==null||!Finite(c.Minimum)||Evaluate(c.Constant,c.Terms)<c.Minimum-1e-7)throw Bad("constraint failed: "+c?.Description);
            var source=ParseXml(sourceJson); var root=source.DocumentElement;
            Keys(root,"$schema dslVersion minSuiteVersion metadata validationPolicy axisGrids gridModelings structures connections assemblyGroups customSections");
            if(Elements(Child(root,"connections")).Any())throw Bad("sidecar connection editing is not yet enabled (guarded for safety; Phase 2 follow-up will re-run DslIrCompiler connection sizing after binding)");
            var schema=Child(root,"$schema");
            if(schema!=null && schema.GetAttribute("type")!="string")throw Bad("$schema must be a string");
            var nodes=new Dictionary<string,XmlElement>(StringComparer.Ordinal);
            var originalIds=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var node in Elements(Child(root,"structures")))
            {
                string id=Child(node,"id")?.InnerText;
                if(string.IsNullOrEmpty(id)||!originalIds.Add(id))throw Bad("invalid source node id");
                nodes.Add(id,node);
            }
            // Repeats clone one explicit source member, never synthesize arbitrary geometry.
            // First prove the source contains exactly the expected homogeneous members and
            // default station coordinates; then allow direct bindings only on the template.
            var repeats=new List<(AssemblyLinearRepeat spec,List<XmlElement> members,int axis,int count,double start,double end)>();
            var repeated=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var templateAxes=new Dictionary<string,string>(StringComparer.Ordinal);
            var generatedIds=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            XmlElement OriginAxis(XmlElement node,int axis)
            {
                var xyz=Elements(Child(Child(node,"placement"),"origin")).ToList();
                if(xyz.Count!=3||xyz[axis].GetAttribute("type")!="number")throw Bad("repeat lacks explicit numeric placement");
                return xyz[axis];
            }
            string RepeatId(AssemblyLinearRepeat r,int index)=>r.NodePrefix+index.ToString("D"+r.IdDigits,Inv);
            bool SameJson(XmlElement a,XmlElement b)
            {
                string type=a.GetAttribute("type");
                if(type!=b.GetAttribute("type"))return false;
                if(type=="number")
                    return double.TryParse(a.InnerText,NumberStyles.Float,Inv,out double av)&&double.TryParse(b.InnerText,NumberStyles.Float,Inv,out double bv)&&Finite(av)&&Finite(bv)&&av==bv;
                if(type=="array"||type=="object")
                {
                    var aa=Elements(a).ToList();var bb=Elements(b).ToList();
                    if(aa.Count!=bb.Count)return false;
                    if(type=="object")
                    {
                        aa=aa.OrderBy(e=>PropertyName(e),StringComparer.Ordinal).ToList();
                        bb=bb.OrderBy(e=>PropertyName(e),StringComparer.Ordinal).ToList();
                    }
                    return aa.Zip(bb,(x,y)=>PropertyName(x)==PropertyName(y)&&SameJson(x,y)).All(x=>x);
                }
                return a.InnerText==b.InnerText;
            }
            XmlElement ShapeKey(XmlElement node,int axis)
            {
                var clone=(XmlElement)node.CloneNode(true);
                Child(clone,"id").InnerText="";Child(clone,"tag").InnerText="";
                OriginAxis(clone,axis).InnerText="0";
                return clone;
            }
            double EvalExpression(AssemblyAffineExpression expr,bool defaults=false)
                =>EvalExpr(expr,defaults);
            foreach(var r in recipe.Repeats??new List<AssemblyLinearRepeat>())
            {
                if(r==null||!Name.IsMatch(r.NodePrefix??"")||r.IdDigits<1||r.IdDigits>3||
                    !definitions.TryGetValue(r.CountParameter??"",out var countDef)||countDef.Type!="integer"||countDef.Min<2||countDef.Max>100)
                    throw Bad("invalid bounded repeat count or prefix");
                int axis=r.Axis=="X"?0:r.Axis=="Y"?1:r.Axis=="Z"?2:-1;
                if(axis<0)throw Bad("repeat axis must be X, Y or Z");
                int defaultCount=(int)double.Parse(countDef.DefaultValue,Inv), count=(int)double.Parse(values[r.CountParameter],Inv);
                double defaultStart=EvalExpression(r.Start,true),defaultEnd=EvalExpression(r.End,true);
                double startPos=EvalExpression(r.Start),endPos=EvalExpression(r.End), minSpacing=EvalExpression(r.MinimumSpacing);
                double defaultSpacing=EvalExpression(r.MinimumSpacing,true), step=(endPos-startPos)/(count-1), defaultStep=(defaultEnd-defaultStart)/(defaultCount-1);
                if(minSpacing<=0||defaultSpacing<=0||step<minSpacing-1e-7||defaultStep<defaultSpacing-1e-7)
                    throw Bad("repeat spacing below configured minimum: "+r.NodePrefix);
                var baseMembers=new List<XmlElement>();
                XmlElement key=null;
                for(int i=1;i<=defaultCount;i++)
                {
                    string id=RepeatId(r,i);
                    if(!nodes.TryGetValue(id,out var node)||!repeated.Add(id)||Child(node,"tag")?.InnerText!=id)
                        throw Bad("repeat source ids/tags must be consecutive and unique: "+id);
                    if(!double.TryParse(OriginAxis(node,axis).InnerText,NumberStyles.Float,Inv,out double station)||Math.Abs(station-(defaultStart+(i-1)*defaultStep))>0.01)
                        throw Bad("repeat default stations must match original drawing: "+id);
                    var shape=ShapeKey(node,axis);
                    if(key!=null&&!SameJson(shape,key))throw Bad("repeat source members are not identical apart from station and identity");
                    key=shape;baseMembers.Add(node);
                }
                string templateId=RepeatId(r,1);
                templateAxes.Add(templateId,"origin"+r.Axis);
                // Prefix belongs exclusively to this repeat; reject unexpected source nodes.
                if(nodes.Keys.Any(id=>id.StartsWith(r.NodePrefix,StringComparison.OrdinalIgnoreCase)&&!baseMembers.Any(n=>Child(n,"id").InnerText==id)))
                    throw Bad("unexpected source id under repeat prefix");
                for(int i=1;i<=count;i++)
                    if(!generatedIds.Add(RepeatId(r,i)))throw Bad("overlapping repeat identities");
                if(r.ContactTargets==null||r.ContactTargets.Count==0||r.ContactTargets.Count>500||r.ContactTargets.Any(id=>string.IsNullOrEmpty(id))||
                    r.ContactTargets.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=r.ContactTargets.Count)
                    throw Bad("repeat must declare unique contact targets");
                repeats.Add((r,baseMembers,axis,count,startPos,endPos));
            }
            var fixedTags=new HashSet<string>(nodes.Where(p=>!repeated.Contains(p.Key)).Select(p=>Child(p.Value,"tag")?.InnerText).Where(t=>!string.IsNullOrWhiteSpace(t)),StringComparer.OrdinalIgnoreCase);
            if(generatedIds.Any(id=>originalIds.Contains(id)&&!repeated.Contains(id)||fixedTags.Contains(id)))throw Bad("generated repeat identity or tag collides with fixed source node");
            if(nodes.Count-repeated.Count+generatedIds.Count>MemberLimit(recipe.Version))throw Bad("assembly exceeds fixed/repeat member budget");
            var slots=new HashSet<string>(StringComparer.Ordinal);
            var contactKeys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var contacts=new List<List<string>>();
            void DeclareContact(string a,string b)
            {
                if(contacts.Count>=20000)throw Bad("repeat contact count exceeds 20000");
                if(a==null||b==null||a==b||!contactKeys.Add(string.Join("\n",new[]{a,b}.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase))))throw Bad("invalid or duplicate declared contact");
                // out variables cannot be captured by local methods; assign the list at the end.
                contacts.Add(new List<string>{a,b});
            }
            foreach(var pair in recipe.Contacts??new List<List<string>>())
            {
                if(pair==null||pair.Count!=2||pair.Any(x=>x==null||!nodes.ContainsKey(x)||repeated.Contains(x)))throw Bad("fixed contacts must reference existing fixed nodes");
                DeclareContact(pair[0],pair[1]);
            }
            foreach(var repeat in repeats)
            {
                foreach(string target in repeat.spec.ContactTargets)
                    if(!nodes.ContainsKey(target)||repeated.Contains(target))throw Bad("repeat contacts require fixed source targets");
                for(int i=1;i<=repeat.count;i++)
                    foreach(string target in repeat.spec.ContactTargets)DeclareContact(RepeatId(repeat.spec,i),target);
            }
            if(recipe.HoleArrays!=null&&(recipe.Version!=1||recipe.HoleArrays.Count<1||recipe.HoleArrays.Count>64))
                throw Bad("hole arrays require fixed topology and bounded array count");
            var holesByNode=new Dictionary<string,List<double[]>>(StringComparer.Ordinal);
            double HoleMeasure(AssemblyAffineExpression expr,bool defaults=false)
            {
                if(expr==null||expr.Terms==null||expr.Terms.Any(t=>t==null||!definitions.TryGetValue(t.Parameter??"",out var def)||def.Type=="angle"))
                    throw Bad("hole grid expression must be affine length");
                return Evaluate(expr.Constant,expr.Terms,defaults);
            }
            foreach(var grid in recipe.HoleArrays??new List<AssemblyCenteredHoleArray>())
            {
                if(grid==null||string.IsNullOrEmpty(grid.NodeId)||holesByNode.ContainsKey(grid.NodeId)||!nodes.TryGetValue(grid.NodeId,out var node)||
                   Child(node,"structureType")?.InnerText!="ProfileExtrusion")throw Bad("hole array requires unique source ProfileExtrusion");
                double dia=grid.DiameterMm,pu=grid.PitchUMm,pv=grid.PitchVMm;int rows=grid.RowCount;
                var exclusions=grid.Exclusions??new List<AssemblyHoleExclusion>();
                if(!Finite(dia)||!Finite(pu)||!Finite(pv)||dia<.1||dia>200||!(pu>dia)||pu>1000000||!(pv>dia)||pv>1000000||rows<1||rows>128||exclusions.Count>8)
                    throw Bad("invalid explicit hole grid bounds");
                List<double[]> Pattern(bool defaults)
                {
                    double length=HoleMeasure(grid.ColumnLengthMm,defaults);
                    if(!(length>0)||length>1000000)throw Bad("invalid hole grid column length");
                    double colCount=Math.Floor(length/pu);
                    if(colCount<1||colCount*rows>128)throw Bad("hole array candidate budget exceeds 128");
                    int cols=(int)colCount;
                    var rects=new List<double[]>();
                    foreach(var r in exclusions)
                    {
                        if(r==null)throw Bad("invalid hole exclusion rectangle");
                        double[] rect={HoleMeasure(r.MinU,defaults),HoleMeasure(r.MaxU,defaults),HoleMeasure(r.MinV,defaults),HoleMeasure(r.MaxV,defaults)};
                        if(rect[0]>=rect[1]||rect[2]>=rect[3])throw Bad("invalid hole exclusion rectangle");
                        rects.Add(rect);
                    }
                    var holes=new List<double[]>();
                    for(int j=0;j<rows;j++)
                        for(int i=0;i<cols;i++)
                        {
                            double u=(i-(cols-1)/2.0)*pu,v=(j-(rows-1)/2.0)*pv;
                            if(rects.Any(r=>r[0]<=u&&u<=r[1]&&r[2]<=v&&v<=r[3]))continue;
                            holes.Add(new[]{u,v,dia});
                        }
                    if(holes.Count==0)throw Bad("hole grid cannot remove every source hole");
                    return holes;
                }
                var before=Child(Child(node,"profileExtrusion"),"holes");
                var existing=Elements(before).ToList();var baseline=Pattern(true);
                if(before==null||before.GetAttribute("type")!="array"||existing.Count!=baseline.Count)throw Bad("hole grid defaults must reproduce original ordered circle array");
                for(int i=0;i<existing.Count;i++)
                {
                    var row=Elements(existing[i]).ToList();
                    if(existing[i].GetAttribute("type")!="array"||row.Count!=3)throw Bad("invalid source hole");
                    for(int j=0;j<3;j++)
                        if(row[j].GetAttribute("type")!="number"||!double.TryParse(row[j].InnerText,NumberStyles.Float,Inv,out double n)||!Finite(n)||Math.Abs(n-baseline[i][j])>1e-7)
                            throw Bad("hole grid defaults must reproduce original ordered circle array");
                }
                holesByNode.Add(grid.NodeId,Pattern(false));
            }
            var fishmouthEndSlots=new List<(AssemblyParameterBinding binding,XmlElement node,int index)>();
            var sourceFishmouthNodes=new Dictionary<string,XmlElement>(StringComparer.Ordinal);
            foreach(var b in recipe.Bindings)
                if(b!=null&&b.NodeId!=null&&b.Target!=null&&b.Target.EndsWith(".fishmouthEndStation",StringComparison.Ordinal)&&nodes.TryGetValue(b.NodeId,out var originalFish))
                    sourceFishmouthNodes[b.NodeId]=(XmlElement)originalFish.CloneNode(true);
            (double span,string[] records,string[] fields) HorizontalEndStation(XmlElement node,int index)
            {
                var opts=Child(node,"options");var machining=Child(opts,"memberMachining");
                var spanSlot=Child(Child(node,"geometry"),"span");var offsetSlot=Child(opts,"endPointOffsetZ");
                if(Child(node,"structureType")?.InnerText!="LinearSteelMember"||Child(node,"decomposeToMembers")?.InnerText=="true"||
                   spanSlot==null||spanSlot.GetAttribute("type")!="number"||!double.TryParse(spanSlot.InnerText,NumberStyles.Float,Inv,out double span)||!Finite(span)||span<50||
                   offsetSlot!=null&&(offsetSlot.GetAttribute("type")!="number"||!double.TryParse(offsetSlot.InnerText,NumberStyles.Float,Inv,out double offset)||offset!=0)||
                   machining==null||machining.GetAttribute("type")!="string")throw Bad("fishmouth station requires horizontal independent round-tube member");
                var sec=SectionCatalogService.TryFindByName(Child(Child(node,"sections"),"columnSection")?.InnerText);
                if(sec==null||sec.Shape.ToString()!="PipeTube"||sec.H!=sec.B)throw Bad("fishmouth station requires actual round tube");
                var records=machining.InnerText.Split(';');
                if(records.Length<1||records.Length>2||index>=records.Length)throw Bad("F end station index absent");
                var seen=new HashSet<string>(StringComparer.Ordinal);
                foreach(var record in records)
                {
                    var f=record.Split(',');
                    if(f.Length!=9||f[0]!="F"||(f[1]!="Start"&&f[1]!="End")||!seen.Add(f[1]))throw Bad("F end station cannot edit alternate cutting families");
                    var v=new double[7];
                    for(int i=0;i<7;i++)
                        if(!double.TryParse(f[i+2],NumberStyles.Float,Inv,out v[i])||!Finite(v[i]))throw Bad("invalid F source record");
                    if(Math.Abs(v[0]-sec.H)>1e-7||v[1]!=0||v[2]!=0||v[6]!=0||Math.Abs(Math.Sqrt(v[4]*v[4]+v[5]*v[5])-1)>1e-7||f[1]=="Start"&&v[3]!=0)
                        throw Bad("only equal diameter perpendicular centered fishmouth is editable");
                }
                var fields=records[index].Split(',');
                if(fields[1]!="End")throw Bad("only existing End fishmouth station can bind");
                return(span,records,fields);
            }
            foreach(var b in recipe.Bindings)
            {
                if(b==null||string.IsNullOrEmpty(b.NodeId)||!nodes.TryGetValue(b.NodeId,out var node)||!slots.Add(b.NodeId+"\n"+b.Target)||
                    repeated.Contains(b.NodeId)&&(!templateAxes.TryGetValue(b.NodeId,out var repeatAxis)||repeatAxis==b.Target))throw Bad("unknown or duplicate binding target");
                var clippedMatch=Regex.Match(b.Target??"",@"^clippedSteelStock\.memberMachining\[(0|[1-9][0-9]{0,2})\]\.(station|offset)$");
                if(clippedMatch.Success)
                {
                    var machining=Child(Child(node,"clippedSteelStock"),"memberMachining");
                    if(Child(node,"structureType")?.InnerText!=DslClippedSteelStock.Type||machining==null||machining.GetAttribute("type")!="string"||
                        !string.IsNullOrEmpty(b.Parameter)||b.Terms==null||b.Terms.Any(t=>t==null||!definitions.TryGetValue(t.Parameter??"",out var d)||d.Type=="angle"))
                        throw Bad("clipped stock machining coordinate requires an affine length");
                    var records=machining.InnerText.Split(';');int k=int.Parse(clippedMatch.Groups[1].Value,Inv),col=clippedMatch.Groups[2].Value=="station"?2:3;
                    if(k>=records.Length)throw Bad("clipped stock machining index absent");
                    var f=records[k].Split(',');
                    if(!((f[0]=="H"&&f.Length==5)||(f[0]=="S"&&f.Length==7)||(f[0]=="R"&&f.Length==6))||
                        !double.TryParse(f[col],NumberStyles.Float,Inv,out double original)||Math.Abs(original-EvalBinding(b,true))>1e-7)
                        throw Bad("default must reproduce original closed stock machining coordinate");
                    f[col]=EvalBinding(b).ToString("R",Inv);records[k]=string.Join(",",f);machining.InnerText=string.Join(";",records);continue;
                }
                if(holesByNode.ContainsKey(b.NodeId)&&b.Target!=null&&b.Target.StartsWith("profileExtrusion.holes[",StringComparison.Ordinal))
                    throw Bad("hole grid cannot mix with individual source hole overrides");
                var fishmatch=Regex.Match(b.Target??"",@"^options\.memberMachining\[(0|[1-9][0-9]{0,2})\]\.fishmouthEndStation$");
                if(fishmatch.Success)
                {
                    if(recipe.Version!=1||!string.IsNullOrEmpty(b.Parameter)||b.Terms==null||b.Terms.Any(t=>t==null||!definitions.TryGetValue(t.Parameter??"",out var d)||d.Type=="angle"))
                        throw Bad("F end station needs a fixed-topology affine length");
                    int k=int.Parse(fishmatch.Groups[1].Value,Inv);
                    var prior=HorizontalEndStation(sourceFishmouthNodes[b.NodeId],k);
                    double old=double.Parse(prior.fields[5],Inv);
                    if(Math.Abs(old-prior.span)>1e-7||Math.Abs(old-EvalBinding(b,true))>1e-7)
                        throw Bad("F end station default must reproduce original centered junction");
                    fishmouthEndSlots.Add((b,node,k));continue;
                }
                var stationMatch=Regex.Match(b.Target??"",@"^options\.memberMachining\[(0|[1-9][0-9]{0,2})\]\.station$");
                if(stationMatch.Success)
                {
                    string typ=Child(node,"structureType")?.InnerText;
                    var machining=Child(Child(node,"options"),"memberMachining");
                    if((typ!="LinearSteelMember"&&typ!="SteelColumn")||machining==null||machining.GetAttribute("type")!="string"||
                       !string.IsNullOrEmpty(b.Parameter)||b.Terms==null||b.Terms.Any(t=>t==null||!definitions.TryGetValue(t.Parameter??"",out var d)||d.Type=="angle"))throw Bad("machining station requires explicit ordinary stock and affine length");
                    var records=machining.InnerText.Split(';');int k=int.Parse(stationMatch.Groups[1].Value,Inv);
                    if(k>=records.Length||records.Any(t=>t.StartsWith("F,",StringComparison.Ordinal)))throw Bad("station index absent or fishmouth unsupported");
                    var fields=records[k].Split(',');
                    if(!((fields[0]=="H"&&fields.Length==5)||(fields[0]=="S"&&fields.Length==7)||((fields[0]=="R"||fields[0]=="N")&&fields.Length==6))||
                        !double.TryParse(fields[2],NumberStyles.Float,Inv,out double originalStation)||
                        Math.Abs(originalStation-EvalBinding(b,true))>1e-7)throw Bad("default station must reproduce existing H/S/R/N machining station");
                    fields[2]=EvalBinding(b).ToString("R",Inv);records[k]=string.Join(",",fields);machining.InnerText=string.Join(";",records);continue;
                }
                XmlElement slot;
                bool explicitTarget=b.Target.StartsWith("profileExtrusion.",StringComparison.Ordinal)||b.Target.StartsWith("profileRevolution.",StringComparison.Ordinal)||b.Target.StartsWith("grating",StringComparison.Ordinal)||b.Target.StartsWith("circularTubePath.",StringComparison.Ordinal)||b.Target.StartsWith("clippedSteelStock.",StringComparison.Ordinal)||b.Target.StartsWith("sphericalCap.",StringComparison.Ordinal);
                switch(b.Target)
                {
                    case "originX":case "originY":case "originZ":
                        var xyz=Elements(Child(Child(node,"placement"),"origin")).ToList();
                        if(xyz.Count!=3)throw Bad("source placement lacks explicit origin");
                        slot=xyz[b.Target=="originX"?0:b.Target=="originY"?1:2];break;
                    case "rotationDeg":
                        var placementEl=Child(node,"placement");
                        if(placementEl==null)throw Bad("source placement missing");
                        slot=Child(placementEl,"rotationDeg");break;
                    case "offsetX":case "offsetY":case "offsetZ":
                        var offEls=Elements(Child(Child(node,"placement"),"offset")).ToList();
                        if(offEls.Count!=3)throw Bad("source placement lacks explicit offset");
                        slot=offEls[b.Target=="offsetX"?0:b.Target=="offsetY"?1:2];break;
                    case "options.sectionRollDeg":
                        var optEl=Child(node,"options");
                        if(optEl==null)throw Bad("source options missing for sectionRollDeg");
                        slot=Child(optEl,"sectionRollDeg");break;
                    case "endPointOffsetZ":
                        if(Child(node,"structureType")?.InnerText!="LinearSteelMember")throw Bad("endPointOffsetZ requires existing independent LinearSteelMember");
                        slot=Child(Child(node,"options"),b.Target);break;
                    case "span":case "length":case "height":case "plateThicknessMm":case "bayCount":
                        slot=Child(Child(node,"geometry"),b.Target);break;
                    case "gratingLengthMm": case "gratingWidthMm": case "gratingBearingDepthMm": case "gratingBearingThicknessMm": case "gratingBearingPitchMm": case "gratingCrossbarDiameterMm": case "gratingCrossbarDepthMm": case "gratingCrossbarThicknessMm": case "gratingCrossbarPitchMm": case "gratingBandThicknessMm": case "gratingNoseProjectionMm": case "gratingNoseThicknessMm":
                        if(Child(node,"structureType")?.InnerText!=DslWeldedGrating.Type)throw Bad("grating target requires grating node");
                        slot=Child(Child(node,"weldedGratingPanel"),char.ToLowerInvariant(b.Target[7])+b.Target.Substring(8));break;
                    case "clippedStockSection":
                        if(Child(node,"structureType")?.InnerText!=DslClippedSteelStock.Type)throw Bad("clipped stock section target");
                        slot=Child(Child(node,"clippedSteelStock"),"section");break;
                    case "columnSection":case "beamSection":case "braceSection":
                        slot=Child(Child(node,"sections"),b.Target);break;
                    default:slot=ExplicitSlot(node,b.Target);break;
                }
                if(slot==null)throw Bad("binding requires explicitly defined source field "+b.Target);
                bool sectionTarget=b.Target.EndsWith("Section",StringComparison.Ordinal);
                if(sectionTarget)
                {
                    if(string.IsNullOrEmpty(b.Parameter)||!definitions.TryGetValue(b.Parameter,out var d)||d.Type!="section"||
                        b.Terms!=null||b.Constant!=0||slot.GetAttribute("type")!="string")throw Bad("section target requires section parameter");
                    if(b.Target=="clippedStockSection"&&slot.InnerText!=d.DefaultValue)throw Bad("default does not reproduce source section");
                    slot.InnerText=values[b.Parameter];
                }
                else
                {
                    if(!string.IsNullOrEmpty(b.Parameter)||slot.GetAttribute("type")!="number")throw Bad("number target requires terms");
                    bool explicitNode=Child(node,"structureType")?.InnerText==DslProfileExtrusion.Type||Child(node,"structureType")?.InnerText==DslProfileRevolution.Type||Child(node,"structureType")?.InnerText==DslSphericalJoint.Type||Child(node,"structureType")?.InnerText==DslSphericalCap.Type||Child(node,"structureType")?.InnerText==DslEllipsoidalHead.Type||Child(node,"structureType")?.InnerText==DslWeldedGrating.Type||Child(node,"structureType")?.InnerText==DslCircularTubePath.Type||Child(node,"structureType")?.InnerText==DslClippedSteelStock.Type||Child(node,"structureType")?.InnerText==DslTankShell.Type||Child(node,"structureType")?.InnerText==DslTankSpiralStair.Type||Child(node,"structureType")?.InnerText==DslTankRoofPlatform.Type||Child(node,"structureType")?.InnerText==DslSaddleSupport.Type;
                    if(explicitTarget||b.Target=="endPointOffsetZ"||b.Target=="rotationDeg"||b.Target=="options.sectionRollDeg"||explicitNode&&b.Target.StartsWith("origin",StringComparison.Ordinal))
                    {
                        bool angle=b.Target=="profileRevolution.sweepDeg"||b.Target=="clippedSteelStock.sectionRollDeg"||b.Target=="rotationDeg"||b.Target=="options.sectionRollDeg";
                        if(b.Terms==null||b.Terms.Any(t=>t==null||!definitions.TryGetValue(t.Parameter??"",out var def)||
                            (angle?def.Type!="angle":def.Type=="angle")))throw Bad("explicit binding unit mismatch");
                        double evaluated=EvalBinding(b,true);
                        if(!double.TryParse(slot.InnerText,NumberStyles.Float,Inv,out double original)||
                            Math.Abs(original-evaluated)>1e-7)
                            throw Bad($"default binding does not reproduce source coordinate: node={b.NodeId} target={b.Target} source={slot.InnerText} computed={evaluated:G15} diff={Math.Abs(original-evaluated):G6}");
                    }
                    else if(b.Terms!=null&&b.Terms.Any(t=>t!=null&&definitions.TryGetValue(t.Parameter??"",out var def)&&def.Type=="angle"))throw Bad("angle cannot bind length or count");
                    double n=EvalBinding(b);
                    if(b.Target=="bayCount"&&n!=Math.Truncate(n))throw Bad("bayCount must be integer");
                    slot.InnerText=n.ToString("R",Inv);
                }
            }
            foreach(var grid in holesByNode)
            {
                var holes=Child(Child(nodes[grid.Key],"profileExtrusion"),"holes");
                holes.RemoveAll();holes.SetAttribute("type","array");
                foreach(var circle in grid.Value)
                {
                    var row=source.CreateElement("item");row.SetAttribute("type","array");holes.AppendChild(row);
                    foreach(double n in circle)
                    {
                        var coord=source.CreateElement("item");coord.SetAttribute("type","number");coord.InnerText=n.ToString("R",Inv);row.AppendChild(coord);
                    }
                }
            }
            foreach(var end in fishmouthEndSlots)
            {
                var current=HorizontalEndStation(end.node,end.index);
                double final=EvalBinding(end.binding);
                if(Math.Abs(final-current.span)>1e-7)throw Bad("F end station must match final edited true member span");
                current.fields[5]=final.ToString("R",Inv);current.records[end.index]=string.Join(",",current.fields);
                Child(Child(end.node,"options"),"memberMachining").InnerText=string.Join(";",current.records);
            }
            foreach(var pair in nodes)
            {
                if(Child(pair.Value,"structureType")?.InnerText!=DslProfileExtrusion.Type)continue;
                var spec=Child(pair.Value,"profileExtrusion");
                var clips=Elements(Child(spec,"clipPlanes")).ToList();var bores=Elements(Child(spec,"transverseBores")).ToList();
                for(int axis=0;axis<3;axis++)
                {
                    if(!slots.Contains(pair.Key+"\norigin"+"XYZ"[axis]))continue;
                    for(int i=0;i<clips.Count;i++)
                    {
                        var component=Elements(Child(clips[i],"normal")).ElementAtOrDefault(axis);
                        if(component==null||!double.TryParse(component.InnerText,NumberStyles.Float,Inv,out double n))throw Bad("explicit clip normal required");
                        if(Math.Abs(n)>1e-9&&!slots.Contains(pair.Key+"\nprofileExtrusion.clipPlanes["+i+"].point["+axis+"]"))
                            throw Bad("Moved profile requires explicit associated clip point binding");
                    }
                    for(int i=0;i<bores.Count;i++)
                        if(!slots.Contains(pair.Key+"\nprofileExtrusion.transverseBores["+i+"].center["+axis+"]"))
                            throw Bad("Moved profile requires explicit associated bore center binding");
                }
            }
            foreach(var repeat in repeats)
            {
                var template=repeat.members[0];
                var container=template.ParentNode;
                double step=(repeat.end-repeat.start)/(repeat.count-1);
                for(int i=1;i<=repeat.count;i++)
                {
                    var clone=(XmlElement)template.CloneNode(true);
                    string id=RepeatId(repeat.spec,i);
                    Child(clone,"id").InnerText=id;Child(clone,"tag").InnerText=id;
                    OriginAxis(clone,repeat.axis).InnerText=(repeat.start+(i-1)*step).ToString("R",Inv);
                    container.InsertBefore(clone,template);
                }
                foreach(var prior in repeat.members)container.RemoveChild(prior);
            }
            // 条件显隐规则：移除不满足 visibleWhen 的可选子构件（并清理 contacts / assemblyGroups 中的悬空引用）
            if (recipe.VisibilityRules != null && recipe.VisibilityRules.Count > 0)
            {
                var hiddenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var rule in recipe.VisibilityRules)
                {
                    if (rule == null || string.IsNullOrWhiteSpace(rule.VisibleWhen)) continue;
                    if (EvaluateCondition(rule.VisibleWhen, values)) continue;
                    foreach (XmlElement st in Elements(Child(root, "structures")).ToList())
                    {
                        string sid = Child(st, "id")?.InnerText ?? string.Empty;
                        bool match = (!string.IsNullOrWhiteSpace(rule.NodeId) && string.Equals(sid, rule.NodeId, StringComparison.OrdinalIgnoreCase))
                                  || (!string.IsNullOrWhiteSpace(rule.NodePrefix) && sid.StartsWith(rule.NodePrefix, StringComparison.OrdinalIgnoreCase));
                        if (match) hiddenIds.Add(sid);
                    }
                }
                if (hiddenIds.Count > 0)
                {
                    var structsEl = Child(root, "structures");
                    foreach (XmlElement st in Elements(structsEl).ToList())
                    {
                        string sid = Child(st, "id")?.InnerText ?? string.Empty;
                        if (hiddenIds.Contains(sid)) structsEl.RemoveChild(st);
                    }
                    contacts.RemoveAll(pair => pair.Any(id => hiddenIds.Contains(id)));
                    foreach (XmlElement grp in Elements(Child(root, "assemblyGroups")))
                    {
                        var refsEl = Child(grp, "memberRefs");
                        foreach (XmlElement refEl in Elements(refsEl).ToList())
                        {
                            if (hiddenIds.Contains(refEl.InnerText ?? string.Empty))
                                refsEl.RemoveChild(refEl);
                        }
                    }
                }
            }

            resolvedContacts=contacts;
            XmlElement metadata=Child(root,"metadata");
            if(metadata==null){metadata=source.CreateElement("metadata");metadata.SetAttribute("type","object");root.AppendChild(metadata);}
            if(metadata.GetAttribute("type")!="object"||Child(metadata,"parameterization")!=null)throw Bad("source is not an immutable drawing baseline");
            XmlElement Add(XmlElement parent,string name,string type,string value=null)
            { var e=source.CreateElement(name);e.SetAttribute("type",type);if(value!=null)e.InnerText=value;parent.AppendChild(e);return e; }
            var provenance=Add(metadata,"parameterization","object");
            Add(provenance,"sourceSha256","string",hash);
            Add(provenance,"status","string","DerivedGeometryOnly");
            var savedValues=Add(provenance,"values","object");
            foreach(var pair in values)Add(savedValues,pair.Key,"string",pair.Value);
            var savedContacts=Add(provenance,"expectedConnections","array");
            foreach(var pair in contacts)
            {
                var row=Add(savedContacts,"item","array");
                foreach(var id in pair)Add(row,"item","string",id);
            }
            using(var stream=new MemoryStream())
            {
                using(var w=JsonReaderWriterFactory.CreateJsonWriter(stream,Encoding.UTF8,false,true,"  "))source.WriteTo(w);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }
    }

    /// <summary>
    /// Numerical acceptance policy for comparing occupied solid volume against its
    /// independently computed Boolean intersection. Extents and gross volume alone
    /// are not geometric equivalence. Missing/invalid intersection data fails closed.
    /// Values are in mm³; the relative tolerance is capped to avoid blessing a
    /// meaningful missing volume solely because the assembly member is very large.
    /// </summary>
    public static class AssemblyGeometryComparison
    {
        private static bool Finite(double n)=>!double.IsNaN(n)&&!double.IsInfinity(n);
        public static bool ValidVolume(double n)=>Finite(n)&&n>0;
        // The bounding-box intersection is an upper bound on actual volume.
        // No per-axis epsilon: a very thin overlap on a large face can be
        // significant. At a threshold, retain a conservative numeric margin.
        public static bool PotentialOverlap(double dx,double dy,double dz,double volumeLimit)
        {
            if(!Finite(dx)||!Finite(dy)||!Finite(dz)||!Finite(volumeLimit)||volumeLimit<0)
                throw new ArgumentException("Nonfinite AABB overlap or volume threshold");
            if(dx<=0||dy<=0||dz<=0)return false;
            if(volumeLimit==0)return true;
            double bound=dx*dy*dz;
            return !Finite(bound)||bound>=volumeLimit*(1-1e-12);
        }

        public static double Tolerance(double a,double b)
        {
            if(!ValidVolume(a)||!ValidVolume(b))return double.NaN;
            return Math.Max(0.001,Math.Min(0.1,Math.Max(a,b)*1e-9));
        }
        public static bool SameVolume(double a,double b)
            =>ValidVolume(a)&&ValidVolume(b)&&Math.Abs(a-b)<=Tolerance(a,b);

        public static bool SameOccupiedVolume(double a,double b,double intersection)
        {
            if(!SameVolume(a,b)||!ValidVolume(intersection))return false;
            double tolerance=Tolerance(a,b);
            if(intersection>Math.Min(a,b)+tolerance)return false;
            // Symmetric difference = (A\B)+(B\A); absolute deviations also
            // reject nonsensical intersection measurements outside numeric tolerance.
            return Math.Abs(a-intersection)+Math.Abs(b-intersection)<=tolerance;
        }
    }

    /// <summary>Identity-based topology change; repeat members keep their ordinal IDs.
    /// Removing a member ends its native handle lifetime; adding it later creates a new handle.</summary>
    public sealed class AssemblyMembershipChange
    {
        public IReadOnlyList<string> Retained{get;private set;}
        public IReadOnlyList<string> Added{get;private set;}
        public IReadOnlyList<string> Removed{get;private set;}
        public static AssemblyMembershipChange Compare(IEnumerable<string> previous,IEnumerable<string> next)
        {
            if(previous==null||next==null)throw new ArgumentException("missing assembly inventory");
            var a=previous.ToList();var b=next.ToList();
            if(a.Any(string.IsNullOrWhiteSpace)||b.Any(string.IsNullOrWhiteSpace)||
                a.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=a.Count||b.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=b.Count)
                throw new ArgumentException("invalid or duplicate assembly identity");
            var old=new HashSet<string>(a,StringComparer.Ordinal);var current=new HashSet<string>(b,StringComparer.Ordinal);
            return new AssemblyMembershipChange{Retained=b.Where(old.Contains).ToList(),Added=b.Where(id=>!old.Contains(id)).ToList(),Removed=a.Where(id=>!current.Contains(id)).ToList()};
        }
    }
    [DataContract] public sealed class AssemblyParameterRecipe
    {
        [DataMember(Name="version")] public int Version{get;set;}
        [DataMember(Name="sourceSha256")] public string SourceSha256{get;set;}
        [DataMember(Name="parameters")] public List<AssemblyParameterDefinition> Parameters{get;set;}
        [DataMember(Name="bindings")] public List<AssemblyParameterBinding> Bindings{get;set;}
        [DataMember(Name="constraints",EmitDefaultValue=false)] public List<AssemblyParameterConstraint> Constraints{get;set;}
        [DataMember(Name="contacts",EmitDefaultValue=false)] public List<List<string>> Contacts{get;set;}
        [DataMember(Name="repeats",EmitDefaultValue=false)] public List<AssemblyLinearRepeat> Repeats{get;set;}
        [DataMember(Name="holeArrays",EmitDefaultValue=false)] public List<AssemblyCenteredHoleArray> HoleArrays{get;set;}
        [DataMember(Name="presets",EmitDefaultValue=false)] public List<AssemblyParameterPreset> Presets{get;set;}
        [DataMember(Name="visibilityRules",EmitDefaultValue=false)] public List<AssemblyVisibilityRule> VisibilityRules{get;set;}
    }
    [DataContract] public sealed class AssemblyVisibilityRule
    {
        [DataMember(Name="nodeId",EmitDefaultValue=false)] public string NodeId{get;set;}
        [DataMember(Name="nodePrefix",EmitDefaultValue=false)] public string NodePrefix{get;set;}
        [DataMember(Name="visibleWhen")] public string VisibleWhen{get;set;}
        [DataMember(Name="description",EmitDefaultValue=false)] public string Description{get;set;}
    }
    [DataContract] public sealed class AssemblyParameterPreset
    {
        [DataMember(Name="name")] public string Name{get;set;}
        [DataMember(Name="label",EmitDefaultValue=false)] public string Label{get;set;}
        [DataMember(Name="displayName",EmitDefaultValue=false)] public string DisplayName{get;set;}
        [DataMember(Name="description",EmitDefaultValue=false)] public string Description{get;set;}
        [DataMember(Name="values")] public Dictionary<string,string> Values{get;set;}
    }
    /// <summary>Safe, bounded, non-Turing-complete expression: affine (default) or op in {hypot, atan2, min, max, floor}.</summary>
    [DataContract] public sealed class AssemblyAffineExpression
    {
        [DataMember(Name="constant",EmitDefaultValue=false)] public double Constant{get;set;}
        [DataMember(Name="terms",EmitDefaultValue=false)] public List<AssemblyParameterTerm> Terms{get;set;}
        [DataMember(Name="op",EmitDefaultValue=false)] public string Op{get;set;}
        [DataMember(Name="args",EmitDefaultValue=false)] public List<AssemblyAffineExpression> Args{get;set;}
    }
    [DataContract] public sealed class AssemblyCenteredHoleArray
    {
        [DataMember(Name="nodeId")] public string NodeId{get;set;}
        [DataMember(Name="diameterMm")] public double DiameterMm{get;set;}
        [DataMember(Name="pitchUMm")] public double PitchUMm{get;set;}
        [DataMember(Name="pitchVMm")] public double PitchVMm{get;set;}
        [DataMember(Name="rowCount")] public int RowCount{get;set;}
        [DataMember(Name="columnLengthMm")] public AssemblyAffineExpression ColumnLengthMm{get;set;}
        [DataMember(Name="exclusions",EmitDefaultValue=false)] public List<AssemblyHoleExclusion> Exclusions{get;set;}
    }
    [DataContract] public sealed class AssemblyHoleExclusion
    {
        [DataMember(Name="minU")] public AssemblyAffineExpression MinU{get;set;}
        [DataMember(Name="maxU")] public AssemblyAffineExpression MaxU{get;set;}
        [DataMember(Name="minV")] public AssemblyAffineExpression MinV{get;set;}
        [DataMember(Name="maxV")] public AssemblyAffineExpression MaxV{get;set;}
    }
    [DataContract] public sealed class AssemblyLinearRepeat
    {
        [DataMember(Name="nodePrefix")] public string NodePrefix{get;set;}
        [DataMember(Name="idDigits")] public int IdDigits{get;set;}
        [DataMember(Name="countParameter")] public string CountParameter{get;set;}
        [DataMember(Name="axis")] public string Axis{get;set;}
        [DataMember(Name="start")] public AssemblyAffineExpression Start{get;set;}
        [DataMember(Name="end")] public AssemblyAffineExpression End{get;set;}
        [DataMember(Name="minimumSpacing")] public AssemblyAffineExpression MinimumSpacing{get;set;}
        [DataMember(Name="contactTargets")] public List<string> ContactTargets{get;set;}
    }
    [DataContract] public sealed class AssemblyParameterDefinition
    {
        [DataMember(Name="name")] public string Name{get;set;}
        [DataMember(Name="type")] public string Type{get;set;}
        [DataMember(Name="defaultValue")] public string DefaultValue{get;set;}
        [DataMember(Name="min",EmitDefaultValue=false)] public double? Min{get;set;}
        [DataMember(Name="max",EmitDefaultValue=false)] public double? Max{get;set;}
        [DataMember(Name="choices",EmitDefaultValue=false)] public List<string> Choices{get;set;}
        [DataMember(Name="label",EmitDefaultValue=false)] public string Label{get;set;}
        [DataMember(Name="displayName",EmitDefaultValue=false)] public string DisplayName{get;set;}
        [DataMember(Name="description",EmitDefaultValue=false)] public string Description{get;set;}
        [DataMember(Name="group",EmitDefaultValue=false)] public string Group{get;set;}
        [DataMember(Name="order",EmitDefaultValue=false)] public int? Order{get;set;}
        [DataMember(Name="unit",EmitDefaultValue=false)] public string Unit{get;set;}
        [DataMember(Name="visibleWhen",EmitDefaultValue=false)] public string VisibleWhen{get;set;}
        [DataMember(Name="enabledWhen",EmitDefaultValue=false)] public string EnabledWhen{get;set;}
    }
    [DataContract] public sealed class AssemblyParameterTerm
    {
        [DataMember(Name="parameter")] public string Parameter{get;set;}
        [DataMember(Name="coefficient")] public double Coefficient{get;set;}
        [DataMember(Name="dimension",EmitDefaultValue=false)] public string Dimension{get;set;}
    }
    [DataContract] public sealed class AssemblyParameterBinding
    {
        [DataMember(Name="nodeId")] public string NodeId{get;set;}
        [DataMember(Name="target")] public string Target{get;set;}
        [DataMember(Name="parameter",EmitDefaultValue=false)] public string Parameter{get;set;}
        [DataMember(Name="constant",EmitDefaultValue=false)] public double Constant{get;set;}
        [DataMember(Name="terms",EmitDefaultValue=false)] public List<AssemblyParameterTerm> Terms{get;set;}
        [DataMember(Name="op",EmitDefaultValue=false)] public string Op{get;set;}
        [DataMember(Name="args",EmitDefaultValue=false)] public List<AssemblyAffineExpression> Args{get;set;}
    }
    [DataContract] public sealed class AssemblyParameterConstraint
    {
        [DataMember(Name="description")] public string Description{get;set;}
        [DataMember(Name="minimum")] public double Minimum{get;set;}
        [DataMember(Name="constant",EmitDefaultValue=false)] public double Constant{get;set;}
        [DataMember(Name="terms")] public List<AssemblyParameterTerm> Terms{get;set;}
    }
}
