using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

// Uses PE metadata only: never tries to execute the reference assembly.
if (args.Length != 2) throw new ArgumentException("Pass Assembly-CSharp.dll and overlay Defs directory.");
using var stream = File.OpenRead(args[0]);
using var pe = new PEReader(stream);
var md = pe.GetMetadataReader();
if(args[1]=="--assembly-version")
{
    var assembly=md.GetAssemblyDefinition();
    Console.WriteLine(md.GetString(assembly.Name)+" "+assembly.Version);
    return md.GetString(assembly.Name)=="GalaxyAtWar" && assembly.Version==new Version(1,8,0,0)?0:1;
}
var names = new Dictionary<string, List<TypeDefinitionHandle>>(StringComparer.Ordinal);
foreach (var handle in md.TypeDefinitions)
{
    var type = md.GetTypeDefinition(handle);
    string name = md.GetString(type.Name), ns = md.GetString(type.Namespace);
    if (!names.TryGetValue(name, out var list)) names[name] = list = new();
    list.Add(handle);
    if (ns.Length > 0) names[ns+"."+name] = new(){handle};
}
IEnumerable<TypeDefinitionHandle> Resolve(string name)
{
    if(names.TryGetValue(name,out var handles)) return handles;
    if(name.Contains('.')) return Resolve(name.Split('.').Last());
    return Array.Empty<TypeDefinitionHandle>();
}
bool HasMember(TypeDefinitionHandle h,string name,HashSet<TypeDefinitionHandle> visited)
{
    if (h.IsNil || !visited.Add(h)) return false;
    var t=md.GetTypeDefinition(h);
    if(t.GetFields().Any(f=>md.GetString(md.GetFieldDefinition(f).Name)==name)) return true;
    // A few custom XML handlers accept non-field properties; flag neither a known field nor property.
    if(t.GetProperties().Any(p=>md.GetString(md.GetPropertyDefinition(p).Name)==name)) return true;
    if(t.BaseType.Kind==HandleKind.TypeDefinition) return HasMember((TypeDefinitionHandle)t.BaseType,name,visited);
    if(t.BaseType.Kind==HandleKind.TypeReference)
    {
        var tr=md.GetTypeReference((TypeReferenceHandle)t.BaseType);
        var baseName=md.GetString(tr.Namespace)+"."+md.GetString(tr.Name);
        return Resolve(baseName).Any(x=>HasMember(x,name,visited));
    }
    return false;
}
var errors=new SortedSet<string>();
int members=0;
void CheckMember(string type,XElement field,string context)
{
    members++;
    var handles=Resolve(type).ToArray();
    if(handles.Length==0){errors.Add("Missing metadata type: "+type+" ("+context+")");return;}
    if(!handles.Any(h=>HasMember(h,field.Name.LocalName,new())))
    {
        errors.Add(context+": "+type+"."+field.Name.LocalName);
        foreach(var h in handles)
        {
            var metadata=md.GetTypeDefinition(h);
            var fields=metadata.GetFields().Select(x=>md.GetString(md.GetFieldDefinition(x).Name)).Order();
            Console.WriteLine("Known members of "+type+": "+string.Join(", ",fields));
        }
    }
}
void CheckType(string type,string context)
{
    if(type.StartsWith("SWGalactic.",StringComparison.Ordinal)) return; // Custom code is compiled in a separate step.
    if(!Resolve(type).Any()) errors.Add(context+": unknown runtime class "+type);
}
var nested=new Dictionary<string,string>
{
    ["graphicData"]="GraphicData",["bodyGraphicData"]="GraphicData",["race"]="RaceProperties",
    ["building"]="BuildingProperties",["apparel"]="ApparelProperties",["projectile"]="ProjectileProperties",
    ["plant"]="PlantProperties",["ingestible"]="IngestibleProperties",["lifeStages/li"]="PawnKindLifeStage",
    ["verbs/li"]="VerbProperties",["tools/li"]="Tool",["race/lifeStageAges/li"]="LifeStageAge",
    ["building/defaultStorageSettings"]="StorageSettings",["building/fixedStorageSettings"]="StorageSettings",
    ["pawnGroupMakers/li"]="PawnGroupMaker",
    ["stages/li"]="HediffStage"
};
foreach(var f in Directory.EnumerateFiles(args[1],"*.xml",SearchOption.AllDirectories).Order())
{
    var xml=XDocument.Load(f);
    foreach(var def in xml.Root?.Elements()??Enumerable.Empty<XElement>())
    {
        string kind=def.Name.LocalName, id=def.Element("defName")?.Value??"(abstract)";
        if(id=="(abstract)") continue;
        string ctx=Path.GetFileName(f)+":"+id;
        foreach(var field in def.Elements()) CheckMember(kind,field,ctx);
        foreach(var item in nested)
        {
            IEnumerable<XElement> nodes=new[]{def};
            foreach(string segment in item.Key.Split('/')) nodes=nodes.SelectMany(n=>n.Elements(segment));
            foreach(var n in nodes)
                foreach(var child in n.Elements()) CheckMember(item.Value,child,ctx+"/"+item.Key);
        }
        foreach(var n in def.DescendantsAndSelf())
        {
            var cls=n.Attribute("Class")?.Value;
            if(!string.IsNullOrWhiteSpace(cls)) CheckType(cls,ctx);
            if(n.Name.LocalName is "thingClass" or "graphicClass" or "verbClass" or "driverClass" or "hediffClass" or "compClass")
                CheckType(n.Value.Trim(),ctx);
            // Verify fields of explicit comp/stock-generator classes rather than silently accepting misspellings.
            if(n.Name.LocalName=="li" && cls!=null && !cls.StartsWith("SWGalactic.",StringComparison.Ordinal) &&
                (cls.StartsWith("CompProperties",StringComparison.Ordinal) || cls.StartsWith("StockGenerator",StringComparison.Ordinal) ||
                 cls.StartsWith("HediffCompProperties",StringComparison.Ordinal)))
                foreach(var child in n.Elements()) CheckMember(cls,child,ctx+"/"+cls);
        }
    }
}
Console.WriteLine($"Metadata checked {members} XML members.");
foreach(var n in new[]{"Faction","FactionRelation","ThingOwner","ThingOwner`1","Building_TrapExplosive","CompProperties_Explosive"})
foreach(var h in Resolve(n))
{
    var t=md.GetTypeDefinition(h);
    var methods=t.GetMethods().Select(x=>md.GetString(md.GetMethodDefinition(x).Name))
        .Where(x=>x.Contains("Relation")||x.Contains("Tick")||x.Contains("Destroy")||x.Contains("Spring")).Distinct().Order();
    Console.WriteLine(n+": "+string.Join(", ",methods));
}
foreach(string error in errors) Console.WriteLine("XML_MEMBER_ERROR "+error);
return errors.Count==0?0:1;
