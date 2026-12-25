using System;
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
            if (expose == null || tick == null)
            {
                Log.Error("[Galaxy at War] Hutt Cartel raid system could not find required game methods.");
                return;
            }

            harmony.Patch(expose, prefix: new HarmonyMethod(
                AccessTools.Method(typeof(HuttCartelRaids), nameof(BeforeExposeData))));
            harmony.Patch(tick, postfix: new HarmonyMethod(
                AccessTools.Method(typeof(HuttCartelRaids), nameof(AfterGameComponentTick))));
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

            int colonists = home.mapPawns.FreeColonistsCount;
            if (now < 14 * GenDate.TicksPerDay || colonists < 3)
            {
                __instance.nextHuttCartelRaid = now + 5 * GenDate.TicksPerDay;
                return;
            }

            // Wealth plus colony age provide a conservative progression proxy.
            // Replace with the mod's verified tech-era service when that system is implemented.
            float wealth = home.wealthWatcher?.WealthTotal ?? 0f;
            int colonyDays = now / GenDate.TicksPerDay;
            int era = colonyDays < 45 ? 0 : colonyDays < 120 ? 1 : colonyDays < 240 ? 2 : 3;
            float wealthPoints = wealth * 0.035f;
            float eraCap = era == 0 ? 380f : era == 1 ? 600f : era == 2 ? 850f : 1100f;
            float points = Math.Max(180f, Math.Min(wealthPoints, eraCap));
            int band = points < 360f ? 0 : points < 650f ? 1 : 2;

            IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, home);
            parms.faction = cartel;
            parms.points = points;

            bool launched = IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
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
                    new LookTargets(home.mapPawns.FreeColonists.FirstOrDefault()),
                    MessageTypeDefOf.ThreatBig);
            }
        }
    }
}
