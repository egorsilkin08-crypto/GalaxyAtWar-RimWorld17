using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SWGalactic
{
    // Cartel research is available only while goodwill is at least +20.
    // ResearchManager retains accumulated progress when AddProgress is blocked.
    [StaticConstructorOnStartup]
    internal static class HuttCartelResearchGate
    {
        private const string ResearchPrefix = "SW_HuttCartel";
        private const string CartelFactionDef = "SW_FactionSyndicate";

        static HuttCartelResearchGate()
        {
            var harmony = new Harmony("OpenAI.StarWarsGalaxyAtWar.HuttCartelResearchGate");
            var target = AccessTools.Method(typeof(ResearchManager), "AddProgress");
            var prefix = AccessTools.Method(typeof(HuttCartelResearchGate), nameof(BeforeAddProgress));
            if (target != null && prefix != null)
            {
                harmony.Patch(target, prefix: new HarmonyMethod(prefix));
                Log.Message("[Galaxy at War] Hutt Cartel research gate connected.");
            }
            else
            {
                Log.Error("[Galaxy at War] Could not connect Hutt Cartel research gate: ResearchManager.AddProgress was not found.");
            }
        }

        private static bool BeforeAddProgress(object[] __args)
        {
            ResearchProjectDef project = __args?.OfType<ResearchProjectDef>().FirstOrDefault();
            if (project == null || !project.defName.StartsWith(ResearchPrefix, StringComparison.Ordinal))
                return true;

            Faction cartel = Find.FactionManager?.AllFactionsVisible?.FirstOrDefault(f =>
                f != null && !f.defeated && f.def?.defName == CartelFactionDef);

            // No generated Cartel faction means no black-market access.
            // At +19 and below, only this research branch is paused; progress is not reset.
            return cartel != null && HuttCartelRules.CanUseBlackMarketResearch(cartel.PlayerGoodwill);
        }
    }
}
