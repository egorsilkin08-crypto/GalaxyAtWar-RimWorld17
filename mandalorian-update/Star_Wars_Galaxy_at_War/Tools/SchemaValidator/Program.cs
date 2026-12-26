using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;

if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: SchemaValidator <mod-root> <RimWorld-reference-dll-directory> <external-def-report>");
    return 2;
}

var root = args[0];
var refs = args[1];
var mod = Path.Combine(root, "1.7", "Assemblies", "GalaxyAtWar.dll");
var paths = Directory.GetFiles(refs, "*.dll").Concat(Directory.GetFiles(Path.GetDirectoryName(typeof(object).Assembly.Location), "*.dll")).DistinctBy(p => Path.GetFileName(p)).Append(mod).ToArray();
using var ctx = new MetadataLoadContext(new PathAssemblyResolver(paths), "System.Private.CoreLib");
var all = new List<Type>();
foreach (var path in paths)
{
    try
    {
        var a = ctx.LoadFromAssemblyPath(Path.GetFullPath(path));
        if (Path.GetFileName(path) == "Assembly-CSharp.dll" || path == mod)
            all.AddRange(a.GetTypes());
    }
    catch (ReflectionTypeLoadException e)
    {
        all.AddRange(e.Types.Where(t => t != null));
    }
    catch (Exception)
    {
    }
}

Type Resolve(string name) => all.FirstOrDefault(t => t.FullName == name) ?? all.FirstOrDefault(t => t.Name == name);
var errors = new List<string>();
var externals = new HashSet<string>();
var nodes = XDocument.Load(Path.Combine(root, "About", "About.xml"));
int count = 0;
var defs = Directory.GetFiles(Path.Combine(root, "Defs"), "*.xml", SearchOption.AllDirectories).Concat(Directory.Exists(Path.Combine(root, "Biotech", "Defs")) ? Directory.GetFiles(Path.Combine(root, "Biotech", "Defs"), "*.xml", SearchOption.AllDirectories) : Array.Empty<string>()).SelectMany(p => XDocument.Load(p).Root.Elements()).ToArray();
var known = defs.ToLookup(x => x.Element("defName")?.Value ?? "");
FieldInfo Field(Type t, string name)
{
    while (t != null)
    {
        var f = t.GetField(name, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (f != null)
            return f;
        t = t.BaseType;
    }

    return null;
}

bool IsDef(Type t)
{
    while (t != null)
    {
        if (t.FullName == "Verse.Def")
            return true;
        t = t.BaseType;
    }

    return false;
}

void Check(XElement e, Type type, string path)
{
    count++;
    if (type == null)
    {
        errors.Add(path + ": no type");
        return;
    }

    var cls = e.Attribute("Class")?.Value;
    if (cls != null)
    {
        var ct = Resolve(cls);
        if (ct == null)
        {
            errors.Add(path + ": missing class " + cls);
            return;
        }

        if (!type.IsAssignableFrom(ct))
            errors.Add(path + ": incompatible class " + cls + " vs " + type.FullName);
        type = ct;
    }

    if (type.IsEnum)
    {
        var vs = Enum.GetNames(type);
        foreach (var v in e.Value.Split(',').Select(s => s.Trim()))
            if (!vs.Contains(v) && !int.TryParse(v, out _))
                errors.Add(path + ": unknown enum " + type.Name + "." + v);
        return;
    }

    if (type.FullName == "System.Type")
    {
        var t = Resolve(e.Value.Trim());
        if (t == null)
            errors.Add(path + ": missing type " + e.Value);
        return;
    }

    if (IsDef(type) && !e.HasElements)
    {
        var txt = e.Value.Trim();
        if (txt.StartsWith("SW_"))
        {
            if (!known[txt].Any(n => Resolve(n.Name.LocalName) != null && type.IsAssignableFrom(Resolve(n.Name.LocalName))))
                errors.Add(path + ": wrong or undefined Def " + txt + " expected " + type.Name);
        }
        else if (txt.Length > 0)
            externals.Add(type.Name + ":" + txt);
        return;
    }

    if (!e.HasElements)
        return;
    if (type.IsGenericType)
    {
        var g = type.GetGenericTypeDefinition().FullName;
        var a = type.GetGenericArguments();
        if (g == "System.Collections.Generic.List`1" || g == "System.Collections.Generic.HashSet`1")
        {
            foreach (var l in e.Elements())
            {
                if (l.Name.LocalName != "li")
                {
                    string elementName = a[0].Name;
                    string defType = elementName switch
                    {
                        "StatModifier" => "StatDef",
                        "PawnGenOption" => "PawnKindDef",
                        "XenotypeChance" => "XenotypeDef",
                        "BiomeDefCommonalityRecord" => "BiomeDef",
                        "AnimalBiomeRecord" => "BiomeDef",
                        "ThingDefCountClass" => "ThingDef",
                        "ThingDefCount" => "ThingDef",
                        _ => null
                    };
                    if (defType == null)
                    {
                        errors.Add(path + ": list entry not li: " + l.Name + " element type " + a[0].FullName);
                    }
                    else
                    {
                        var key = l.Name.LocalName;
                        var kt = Resolve(defType);
                        if (key.StartsWith("SW_"))
                        {
                            if (!known[key].Any(n => kt.IsAssignableFrom(Resolve(n.Name.LocalName))))
                                errors.Add(path + ": undefined compact Def key " + key);
                        }
                        else
                            externals.Add(defType + ":" + key);
                        if (!float.TryParse(l.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))
                            errors.Add(path + ": invalid numeric compact value " + l.Value);
                        count++;
                    }

                    continue;
                }

                Check(l, a[0], path + "/li");
            }

            return;
        }

        if (g == "System.Collections.Generic.Dictionary`2")
        {
            foreach (var l in e.Elements())
            {
                var key = l.Name.LocalName;
                if (IsDef(a[0]))
                {
                    if (key.StartsWith("SW_"))
                    {
                        if (!known[key].Any(n => a[0].IsAssignableFrom(Resolve(n.Name.LocalName))))
                            errors.Add(path + ": undefined key " + key);
                    }
                    else
                        externals.Add(a[0].Name + ":" + key);
                }

                Check(l, a[1], path + "/" + key);
            }

            return;
        }
    }

    // These RimWorld classes implement custom compact XML syntax (child tags identify Def keys).
    if (new[]
    {
        "Verse.StatModifier",
        "Verse.ThingDefCountClass",
        "RimWorld.PawnGenOption",
        "RimWorld.PawnKindDefCountClass",
        "Verse.ThingDefCountRangeClass",
        "Verse.SimpleCurve",
        "Verse.CurvePoint",
        "Verse.IntRange",
        "Verse.FloatRange",
        "Verse.FloatRange",
        "Verse.SkillRequirement",
        "RimWorld.BiomeDefCommonalityRecord"
    }.Contains(type.FullName))
        return;
    foreach (var child in e.Elements())
    {
        string name = child.Name.LocalName;
        var f = Field(type, name);
        if (f == null)
        {
            errors.Add(path + ": unknown field '" + name + "' on " + type.FullName);
            continue;
        }

        try
        {
            Check(child, f.FieldType, path + "/" + name);
        }
        catch (Exception ex)
        {
            errors.Add(path + "/" + name + ": " + ex.GetType().Name + " " + ex.Message);
        }
    }
}

foreach (var n in defs)
{
    var t = Resolve(n.Name.LocalName);
    if (t == null)
    {
        errors.Add("undefined top level class " + n.Name);
        continue;
    }

    Check(n, t, n.Element("defName")?.Value ?? n.Name.LocalName);
}

Console.WriteLine($"Metadata field/type checks: {count}; {errors.Count} findings; external Def name references: {externals.Count}");
foreach (var e in errors)
    Console.WriteLine(e);
File.WriteAllLines(args[2], externals.OrderBy(x => x));
return errors.Count == 0 ? 0 : 1;
