using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SWGalactic
{
    // Freeze only Mandalorian projects while clan goodwill is below +20.
    // ResearchManager.AddProgress is the common path for benches, pawns and research droids.
    [StaticConstructorOnStartup]
    internal static class MandalorianResearchGate
    {
        static MandalorianResearchGate()
        {
            var harmony = new Harmony("OpenAI.StarWarsGalaxyAtWar.MandalorianResearchGate");
            var target = AccessTools.Method(typeof(ResearchManager), "AddProgress");
            var prefix = AccessTools.Method(typeof(MandalorianResearchGate), nameof(BeforeAddProgress));
            if (target != null && prefix != null)
                harmony.Patch(target, prefix: new HarmonyMethod(prefix));
            else
                Log.Error("[Galaxy at War] Не удалось подключить блокировку мандалорских исследований: ResearchManager.AddProgress не найден.");
        }

        private static bool BeforeAddProgress(object[] __args)
        {
            ResearchProjectDef project = __args?.OfType<ResearchProjectDef>().FirstOrDefault();
            if (project == null || !project.defName.StartsWith("SW_" + "Mandalorian", System.StringComparison.Ordinal)) return true;
            Faction clans = Find.FactionManager?.AllFactionsVisible?.FirstOrDefault(f =>
                f != null && !f.defeated && f.def?.defName == "SW_FactionMandalorians");
            return clans != null && clans.PlayerGoodwill >= 20;
        }
    }
}
