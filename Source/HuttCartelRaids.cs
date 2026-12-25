using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SWGalactic
{
    // Periodic, save-persistent Hutt Cartel retaliation. The Cartel remains neutral
    // to Force alignment; only its own goodwill controls this system.
    public sealed partial class GalacticGame
    {
        internal int nextHuttCartelRaid;
    }

    [StaticConstructorOnStartup]
    internal static class HuttCartelRaids
    {
        private const string CartelFactionDef = "SW_FactionSyndicate";
        private const string HarmonyId = "GalaxyAtWar.1_8.HuttCartelRaids";

        static HuttCartelRaids()
        {
            var harmony = new Harmony(HarmonyId);
            var expose = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.ExposeData));
            var tick = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.GameComponentTick));
            var save = AccessTools.Method(typeof(HuttCartelRaids), nameof(BeforeExposeData));
            var afterTick = AccessTools.Method(typeof(HuttCartelRaids), nameof(AfterGameComponentTick));

            if (expose == null || tick == null || save == null || afterTick == null)
            {
                Log.Error("[Galaxy at War] Hutt Cartel raid system could not find required game methods.");
                return;
            }

            harmony.Patch(expose, prefix: new HarmonyMethod(save));
            harmony.Patch(tick, postfix: new HarmonyMethod(afterTick));
            Log.Message("[Galaxy at War] Hutt Cartel periodic raid system connected.");
        }

        private static void BeforeExposeData(GalacticGame __instance)
        {
            if (__instance == null) return;
            Scribe_Values.Look(ref __instance.nextHuttCartelRaid, "swNextHuttCartelRaid", 0);
        }

        private static void AfterGameComponentTick(GalacticGame __instance)
        {
            if (__instance == null || Find.TickManager == null || Find.TickManager.TicksGame % 250 != 0)
                return;

            int now = Find.TickManager.TicksGame;
            Map home = Find.Maps?.FirstOrDefault(m => m != null && m.IsPlayerHome);
            if (home == null) return;

            Faction cartel = Find.FactionManager?.AllFactionsVisible?.FirstOrDefault(f =>
                f != null && !f.defeated && f.def?.defName == CartelFactionDef);
            if (cartel == null) return;

            // A first check is delayed, avoiding an immediate attack when a new colony starts.
            if (__instance.nextHuttCartelRaid <= 0)
            {
                __instance.nextHuttCartelRaid = now + Rand.RangeInclusive(18, 24) * GenDate.TicksPerDay;
                return;
            }
            if (now < __instance.nextHuttCartelRaid) return;

            if (!HuttCartelRules.CanLaunchCartelRaid(cartel.PlayerGoodwill))
            {
                __instance.nextHuttCartelRaid = now + Rand.RangeInclusive(5, 9) * GenDate.TicksPerDay;
                return;
            }

            // Do not attack a tiny starting colony or repeatedly punish a wiped settlement.
            int colonists = home.mapPawns.FreeColonistsCount;
            if (now < 14 * GenDate.TicksPerDay || colonists < 3)
            {
                __instance.nextHuttCartelRaid = now + 5 * GenDate.TicksPerDay;
                return;
            }

            // Wealth and researched era both matter; points are capped to avoid runaway raids.
            float wealth = home.wealthWatcher?.WealthTotal ?? 0f;
            int era = 0;
            if (Find.ResearchManager?.GetProject("SW_BlasterEngineering")?.IsFinished == true) era++;
            if (Find.ResearchManager?.GetProject("SW_WarEngineering")?.IsFinished == true) era++;
            if (Find.ResearchManager?.GetProject("SW_DroidEngineering")?.IsFinished == true) era++;
            if (Find.ResearchManager?.GetProject("SW_SpaceLogistics")?.IsFinished == true) era++;
            if (Find.ResearchManager?.GetProject("SW_MaterialEngineering")?.IsFinished == true) era++;
            if (Find.ResearchManager?.GetProject("SW_LightsaberEngineering")?.IsFinished == true) era++;

            float wealthPoints = wealth * 0.035f;
            float eraCap = era < 2 ? 380f : era < 4 ? 600f : era < 6 ? 850f : 1100f;
            float points = Mathf.Clamp(wealthPoints, 180f, eraCap);
            int band = points < 360f ? 0 : points < 650f ? 1 : 2;

            IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, home);
            parms.faction = cartel;
            parms.points = points;

            bool launched = IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
            // Persist a long cooldown even on a failed incident attempt to avoid retry spam.
            __instance.nextHuttCartelRaid = now + (launched
                ? band == 0 ? Rand.RangeInclusive(24, 34) * GenDate.TicksPerDay
                : band == 1 ? Rand.RangeInclusive(30, 42) * GenDate.TicksPerDay
                : Rand.RangeInclusive(38, 52) * GenDate.TicksPerDay
                : Rand.RangeInclusive(8, 12) * GenDate.TicksPerDay);

            if (launched)
            {
                string bandName = band == 0 ? "small" : band == 1 ? "medium" : "dangerous";
                Messages.Message(
                    "The Hutt Cartel has sent a " + bandName + " mercenary raid.",
                    home,
                    MessageTypeDefOf.ThreatBig);
            }
        }
    }
}
