using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SWGalactic
{
    internal static class ModContent
    {
        private const string Id = "OpenAI.StarWarsGalaxyAtWar";
        internal static bool Own(Def d) => d != null && string.Equals(
            d.modContentPack?.PackageIdPlayerFacing, Id, StringComparison.OrdinalIgnoreCase);
        public static bool OurFaction(Faction f) => Own(f?.def) && f.def.defName is
            "SW_FactionDominion" or "SW_FactionAlliance" or "SW_FactionSyndicate" or "SW_FactionMandalorians" or "SW_FactionCIS";
        public static bool Animal(ThingDef race) => Own(race) && race.defName is
            "SW_AnimalDunehorn" or "SW_AnimalSandskink" or "SW_AnimalFroststrider" or
            "SW_AnimalGravtusk" or "SW_AnimalSnowclaw" or "SW_AnimalSparkcat" or
            "SW_AnimalBantha" or "SW_AnimalTauntaun" or "SW_AnimalDewback" or
            "SW_AnimalNexu" or "SW_AnimalRancor" or "SW_AnimalVaractyl";
        public static bool Kind(PawnKindDef k) => Own(k) && Animal(k.race) &&
            k.defName is "SW_KindDunehorn" or "SW_KindSandskink" or "SW_KindFroststrider"
            or "SW_KindGravtusk" or "SW_KindSnowclaw" or "SW_KindSparkcat" or
            "SW_KindBantha" or "SW_KindTauntaun" or "SW_KindDewback" or
            "SW_KindNexu" or "SW_KindRancor" or "SW_KindVaractyl";
        public static bool Treatable(Def d) => Own(d) && d.defName is
            "SW_TolNebulaTonic" or "SW_TolStarbrew" or "SW_TolDreamVapor" or "SW_TolCantinaAlcohol" or "SW_TolCloudTobacco"
            or "SW_AddNebulaTonic" or "SW_AddStarbrew" or "SW_AddDreamVapor" or "SW_AddCantinaAlcohol" or "SW_AddCloudTobacco";
    }

    // Patch targets independently. A failed hook must not take the other tabs down with it.
    internal static class Compatibility
    {
        private static readonly List<(MethodInfo target, string owner, MethodInfo handler, bool before)> installed = new();
        private static readonly List<string> failures = new();
        internal static bool Attach(Harmony h, Type type, string name, Type[] parameters, Type patchClass, string hook, bool before)
        {
            try
            {
                MethodInfo target = type.GetMethod(name, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, parameters, null);
                MethodInfo handler = AccessTools.DeclaredMethod(patchClass, hook);
                if (target == null || handler == null) throw new MissingMethodException(type.FullName, name);
                var patch = new HarmonyMethod(handler);
                if (before) h.Patch(target, prefix: patch);
                else h.Patch(target, postfix: patch);
                installed.Add((target, h.Id, handler, before));
                return true;
            }
            catch (Exception e)
            {
                string key = type.Name + "." + name;
                failures.Add(key);
                Log.Warning("[Galaxy at War] Не удалось подключить " + key + "\n" + e);
                return false;
            }
        }
        internal static string Inspect(List<string> issues)
        {
            int active = 0, shared = 0;
            var details = new List<string>();
            foreach (string item in failures) issues.Add("Не подключено " + item);
            foreach (var entry in installed)
            {
                string name = entry.target.DeclaringType.Name + "." + entry.target.Name;
                try
                {
                    var patches = Harmony.GetPatchInfo(entry.target);
                    int n = patches == null ? 0 : (entry.before ? patches.Prefixes : patches.Postfixes)
                        .Count(p => p.owner == entry.owner && p.PatchMethod == entry.handler);
                    if (n != 1) issues.Add(name + " • найдено подключений мода " + n);
                    else active++;
                    var others = patches?.Owners.Where(owner => owner != entry.owner).Distinct().OrderBy(x => x).ToArray() ?? Array.Empty<string>();
                    if (others.Length > 0) shared++;
                    details.Add(name + " • " + n + " • " + (others.Length == 0 ? "только мод" : string.Join(", ", others)));
                }
                catch (Exception e) { issues.Add(name + " • " + e.GetType().Name); }
            }
            if (installed.Count + failures.Count != 7) issues.Add("Не все обработчики интерфейса инициализированы.");
            Log.Message("[Galaxy at War] Harmony • список обработчиков\n" + string.Join("\n", details));
            return "Подключения интерфейса " + active + " / 7. Общих с другими модами методов — " + shared +
                ". Совпадение само по себе не означает конфликт. Подробности в Player.log.";
        }
    }
}
