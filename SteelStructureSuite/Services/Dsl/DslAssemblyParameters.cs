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
    /// listed slots of an existing node may be changed, using finite affine arithmetic.
    /// No code, scripting, reflection, arithmetic strings, or implicit global scaling.
    /// </summary>
    public static class DslAssemblyParameters
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly Regex Name = new Regex("^[A-Za-z][A-Za-z0-9_]{0,63}$");
        public static string SidecarPath(string source) => source.EndsWith(".dsl.json", StringComparison.OrdinalIgnoreCase)
            ? source.Substring(0,source.Length-9)+".parameters.json" : throw new ArgumentException("Expected .dsl.json");
        private static ArgumentException Bad(string msg) => new ArgumentException("DSL assembly parameters: "+msg);
        private static bool Finite(double n) => !double.IsNaN(n) && !double.IsInfinity(n);
        public static AssemblyParameterRecipe ReadRecipe(string json)
        {
            // Reject misspelled and duplicated recipe keys rather than silently ignoring them.
            var root = ParseXml(json).DocumentElement;
            Keys(root,"version sourceSha256 parameters bindings constraints contacts");
            foreach(XmlElement p in Elements(Child(root,"parameters"))) Keys(p,"name type defaultValue min max choices");
            foreach(XmlElement b in Elements(Child(root,"bindings")))
            {
                Keys(b,"nodeId target parameter constant terms");
                foreach(XmlElement t in Elements(Child(b,"terms"))) Keys(t,"parameter coefficient dimension");
            }
            foreach(XmlElement c in Elements(Child(root,"constraints")))
            {
                Keys(c,"description minimum constant terms");
                foreach(XmlElement t in Elements(Child(c,"terms"))) Keys(t,"parameter coefficient dimension");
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
        private static XmlElement Child(XmlElement e,string name)=>Elements(e).SingleOrDefault(x=>x.LocalName==name);
        private static void Keys(XmlElement obj,string allowed)
        {
            if(obj==null||obj.GetAttribute("type")!="object")throw Bad("expected object");
            var seen=new HashSet<string>(StringComparer.Ordinal);
            var names=allowed.Split(' ');
            foreach(var e in Elements(obj))if(!names.Contains(e.LocalName)||!seen.Add(e.LocalName))throw Bad("unexpected or duplicate field "+e.LocalName);
        }
        public static string Resolve(string sourceJson,string recipeJson,IReadOnlyDictionary<string,string> overrides=null)
        {
            var recipe=ReadRecipe(recipeJson);
            string hash;
            using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sourceJson))).Replace("-","").ToLowerInvariant();
            if(recipe==null||recipe.Version!=1||recipe.SourceSha256!=hash) throw Bad("recipe source fingerprint/version mismatch");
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
                    if((p.Type!="length"&&p.Type!="integer")||!p.Min.HasValue||!p.Max.HasValue||!Finite(p.Min.Value)||!Finite(p.Max.Value)||p.Min<0||p.Max>1000000||p.Min>p.Max)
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
            double Evaluate(double constant,List<AssemblyParameterTerm> terms)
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
                        var s=SectionCatalogService.TryFindByName(values[d.Name]);
                        switch(t.Dimension){case "H":val=s.H;break;case "B":val=s.B;break;case "Tw":val=s.Tw;break;case "Tf":val=s.Tf;break;default:throw Bad("invalid catalog dimension");}
                    }
                    else
                    {
                        if(!string.IsNullOrEmpty(t.Dimension))throw Bad("numeric parameter has no section dimension");
                        val=double.Parse(values[d.Name],Inv);
                    }
                    result+=t.Coefficient*val;
                }
                if(!Finite(result)||Math.Abs(result)>1e8)throw Bad("expression result out of bounds");
                return result;
            }
            foreach(var c in recipe.Constraints??new List<AssemblyParameterConstraint>())
                if(c==null||!Finite(c.Minimum)||Evaluate(c.Constant,c.Terms)<c.Minimum-1e-7)throw Bad("constraint failed: "+c?.Description);
            var source=ParseXml(sourceJson); var root=source.DocumentElement;
            Keys(root,"$schema dslVersion minSuiteVersion metadata validationPolicy axisGrids gridModelings structures connections assemblyGroups");
            var nodes=new Dictionary<string,XmlElement>(StringComparer.Ordinal);
            foreach(var node in Elements(Child(root,"structures")))
            {
                string id=Child(node,"id")?.InnerText;
                if(string.IsNullOrEmpty(id)||nodes.ContainsKey(id))throw Bad("invalid source node id");
                nodes.Add(id,node);
            }
            var slots=new HashSet<string>(StringComparer.Ordinal);
            var contactKeys=new HashSet<string>(StringComparer.Ordinal);
            foreach(var pair in recipe.Contacts??new List<List<string>>())
                if(pair==null||pair.Count!=2||pair[0]==null||pair[1]==null||pair[0]==pair[1]||!nodes.ContainsKey(pair[0])||!nodes.ContainsKey(pair[1])||
                    !contactKeys.Add(string.Join("\n",pair.OrderBy(x=>x,StringComparer.Ordinal))))throw Bad("invalid or duplicate declared contact");
            foreach(var b in recipe.Bindings)
            {
                if(b==null||string.IsNullOrEmpty(b.NodeId)||!nodes.TryGetValue(b.NodeId,out var node)||!slots.Add(b.NodeId+"\n"+b.Target))throw Bad("unknown or duplicate binding target");
                XmlElement slot;
                switch(b.Target)
                {
                    case "originX":case "originY":case "originZ":
                        var xyz=Elements(Child(Child(node,"placement"),"origin")).ToList();
                        if(xyz.Count!=3)throw Bad("source placement lacks explicit origin");
                        slot=xyz[b.Target=="originX"?0:b.Target=="originY"?1:2];break;
                    case "span":case "length":case "height":case "plateThicknessMm":case "bayCount":
                        slot=Child(Child(node,"geometry"),b.Target);break;
                    case "columnSection":case "beamSection":case "braceSection":
                        slot=Child(Child(node,"sections"),b.Target);break;
                    default:throw Bad("unsupported target "+b.Target);
                }
                if(slot==null)throw Bad("binding requires explicitly defined source field "+b.Target);
                bool sectionTarget=b.Target.EndsWith("Section",StringComparison.Ordinal);
                if(sectionTarget)
                {
                    if(string.IsNullOrEmpty(b.Parameter)||!definitions.TryGetValue(b.Parameter,out var d)||d.Type!="section"||
                        b.Terms!=null||b.Constant!=0||slot.GetAttribute("type")!="string")throw Bad("section target requires section parameter");
                    slot.InnerText=values[b.Parameter];
                }
                else
                {
                    if(!string.IsNullOrEmpty(b.Parameter)||slot.GetAttribute("type")!="number")throw Bad("number target requires terms");
                    double n=Evaluate(b.Constant,b.Terms);
                    if(b.Target=="bayCount"&&n!=Math.Truncate(n))throw Bad("bayCount must be integer");
                    slot.InnerText=n.ToString("R",Inv);
                }
            }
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
            using(var stream=new MemoryStream())
            {
                using(var w=JsonReaderWriterFactory.CreateJsonWriter(stream,Encoding.UTF8,false,true,"  "))source.WriteTo(w);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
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
    }
    [DataContract] public sealed class AssemblyParameterDefinition
    {
        [DataMember(Name="name")] public string Name{get;set;}
        [DataMember(Name="type")] public string Type{get;set;}
        [DataMember(Name="defaultValue")] public string DefaultValue{get;set;}
        [DataMember(Name="min",EmitDefaultValue=false)] public double? Min{get;set;}
        [DataMember(Name="max",EmitDefaultValue=false)] public double? Max{get;set;}
        [DataMember(Name="choices",EmitDefaultValue=false)] public List<string> Choices{get;set;}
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
    }
    [DataContract] public sealed class AssemblyParameterConstraint
    {
        [DataMember(Name="description")] public string Description{get;set;}
        [DataMember(Name="minimum")] public double Minimum{get;set;}
        [DataMember(Name="constant",EmitDefaultValue=false)] public double Constant{get;set;}
        [DataMember(Name="terms")] public List<AssemblyParameterTerm> Terms{get;set;}
    }
}
