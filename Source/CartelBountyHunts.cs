using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace SWGalactic
{
    public sealed partial class GalacticGame
    {
        internal Pawn cartelHuntTarget;
        internal List<Pawn> cartelHuntRaiders = new List<Pawn>();
        internal int cartelHuntDue, cartelHuntEnds, nextCartelHunt, hanDebtSince;
        internal bool cartelHuntDebt, cartelHuntLaunched;
    }

    // Rare, warned hostile encounter coordinated with the regular Cartel raid scheduler.
    // Only real hostile pawns are used; kidnapping uses the game's own Kidnap job.
    [StaticConstructorOnStartup]
    internal static class CartelBountyHunts
    {
        private const int Day = 60000;
        static CartelBountyHunts()
        {
            var expose = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.ExposeData));
            var tick = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.GameComponentTick));
            if (expose == null || tick == null) return;
            var h = new Harmony("GalaxyAtWar.1_8.CartelBountyHunts");
            h.Patch(expose, prefix: new HarmonyMethod(AccessTools.Method(typeof(CartelBountyHunts), nameof(Expose))));
            h.Patch(tick, postfix: new HarmonyMethod(AccessTools.Method(typeof(CartelBountyHunts), nameof(Tick))));
        }
        private static void Expose(GalacticGame __instance)
        {
            Scribe_References.Look(ref __instance.cartelHuntTarget, "swCartelHuntTarget");
            Scribe_Collections.Look(ref __instance.cartelHuntRaiders, "swCartelHuntRaiders", LookMode.Reference);
            Scribe_Values.Look(ref __instance.cartelHuntDue, "swCartelHuntDue", 0);
            Scribe_Values.Look(ref __instance.cartelHuntEnds, "swCartelHuntEnds", 0);
            Scribe_Values.Look(ref __instance.nextCartelHunt, "swNextCartelHunt", 0);
            Scribe_Values.Look(ref __instance.hanDebtSince, "swHanDebtSince", 0);
            Scribe_Values.Look(ref __instance.cartelHuntDebt, "swCartelHuntDebt", false);
            Scribe_Values.Look(ref __instance.cartelHuntLaunched, "swCartelHuntLaunched", false);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) __instance.cartelHuntRaiders ??= new List<Pawn>();
        }
        private static bool ValidTarget(Pawn p) => p != null && !p.Dead && !p.Destroyed && p.Spawned &&
            p.Map != null && p.Map.IsPlayerHome && p.IsFreeColonist && p.Faction == Faction.OfPlayer &&
            !p.IsPrisonerOfColony && p.RaceProps.Humanlike;
        private static void End(GalacticGame g, bool warn = false)
        {
            Pawn target = g.cartelHuntTarget;
            // Stop only the special pursuit jobs that still target this pawn; normal hostile raids remain native.
            if (warn && target != null && target.Spawned)
                foreach (Pawn hunter in g.cartelHuntRaiders.Where(h => h != null && h.Spawned && !h.Dead && h.CurJob?.targetA.Thing == target))
                    if (hunter.CurJobDef == JobDefOf.AttackMelee || hunter.CurJobDef?.defName == "Kidnap")
                        hunter.jobs.EndCurrentJob(JobCondition.InterruptForced);
            g.cartelHuntTarget = null; g.cartelHuntRaiders.Clear();
            g.cartelHuntDue = 0; g.cartelHuntEnds = 0; g.cartelHuntDebt = false; g.cartelHuntLaunched = false;
            g.nextCartelHunt = GalacticGame.Now + 65 * Day;
            if (warn) GalacticGame.Notice("Охота картеля прекращена: цель недоступна или объявленный заказ отменён.");
        }
        internal static bool IsPending(GalacticGame g) => g != null && g.cartelHuntDue > 0 && !g.cartelHuntLaunched;
        internal static bool Active(GalacticGame g) => g != null && g.cartelHuntLaunched;
        internal static bool ReserveRaid(GalacticGame g, Faction cartel, Map home, int now, int band)
        {
            if (g == null || cartel == null || !cartel.HostileTo(Faction.OfPlayer) ||
                !HuttCartelRules.CanLaunchCartelRaid(cartel.PlayerGoodwill)) return false;
            if (IsPending(g) || Active(g)) return true;
            if (now < g.nextCartelHunt || now < 30 * Day || home == null ||
                home.mapPawns.FreeColonistsCount < 4) return false;
            Pawn pilot = HuttDebtOffice.Pilot(g);
            bool debt = g.hanDebtOpened && g.hanDebtBalance > 0 && g.hanDebtRefusals >= 2 &&
                g.hanDebtSince > 0 && now - g.hanDebtSince >= 30 * Day && ValidTarget(pilot) && !pilot.Downed;
            if (!debt && (band < 1 || !Rand.Chance(.25f))) return false;
            Pawn target = debt ? pilot : home.mapPawns.FreeColonistsSpawned
                .Where(p => ValidTarget(p) && !p.Downed)
                .OrderByDescending(p => p.MarketValue).FirstOrDefault();
            if (!ValidTarget(target)) return false;
            g.cartelHuntTarget = target;
            g.cartelHuntDebt = debt;
            g.cartelHuntDue = now + 2 * Day;
            g.cartelHuntEnds = g.cartelHuntDue + 2 * Day;
            g.cartelHuntLaunched = false;
            g.cartelHuntRaiders.Clear();
            // Reserve the shared scheduler rather than stack an additional raid.
            g.nextHuttCartelRaid = now + 10 * Day;
            GalacticGame.Letter(debt ? "Долг: за пилотом начали охоту" : "Картель объявил награду за колониста",
                "Цель: " + target.LabelShort + ". Через 2 дня может прибыть охотничий отряд картеля. Защитите цель" +
                (debt ? " или погасите долг до прибытия отряда." : " или восстановите отношения до нейтральных."), target.Map);
            return true;
        }
        private static void Tick(GalacticGame __instance)
        {
            var g = __instance;
            int now = GalacticGame.Now;
            if (g == null || now % 250 != 0) return;
            if (g.hanDebtOpened && g.hanDebtBalance > 0 && g.hanDebtSince == 0)
                g.hanDebtSince = Math.Max(1, now);
            if (!IsPending(g) && !Active(g)) return;
            Pawn target = g.cartelHuntTarget;
            Faction cartel = HuttDebtOffice.Cartel;
            // A carried target is temporarily despawned by the native kidnapping job.
            // Do not declare cancellation or issue a duplicate order while the exact target is carried.
            if (g.cartelHuntLaunched && target != null && !target.Dead && !target.Spawned &&
                g.cartelHuntRaiders.Any(h => h != null && h.Spawned && !h.Dead && h.carryTracker?.CarriedThing == target))
                return;
            if (g.cartelHuntLaunched && target != null && !target.Dead && !target.Spawned)
            {
                GalacticGame.Notice("Цель розыска покинула карту; проверьте штатные письма и статус персонажа.");
                End(g);
                return;
            }
            if (!ValidTarget(target) || cartel == null || !cartel.HostileTo(Faction.OfPlayer) ||
                !HuttCartelRules.CanLaunchCartelRaid(cartel.PlayerGoodwill) || now >= g.cartelHuntEnds ||
                (g.cartelHuntDebt && g.hanDebtBalance <= 0))
            { End(g, true); return; }
            Map home = target.Map;
            if (!g.cartelHuntLaunched && now >= g.cartelHuntDue)
            {
                if (home.mapPawns.AllPawnsSpawned.Any(p => p.Faction == cartel && !p.Dead && !p.Downed)) { End(g, true); return; }
                var parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, home);
                if (parms.points < 120) { End(g, true); return; }
                parms.faction = cartel;
                parms.points = Math.Min(parms.points, 620f + Math.Max(0, -cartel.PlayerGoodwill - 50) * 6f);
                parms.raidStrategy = RaidStrategyDefOf.ImmediateAttack;
                parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
                if (!IncidentDefOf.RaidEnemy.Worker.TryExecute(parms)) { End(g, true); return; }
                g.cartelHuntLaunched = true;
                g.cartelHuntRaiders = home.mapPawns.AllPawnsSpawned.Where(p => p.Faction == cartel &&
                    !p.Dead && !p.Downed && p.RaceProps.Humanlike && !p.IsPrisonerOfColony)
                    .OrderByDescending(p => p.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0).Take(2).ToList();
                g.nextHuttCartelRaid = now + 35 * Day;
                return;
            }
            if (!g.cartelHuntLaunched) return;
            g.cartelHuntRaiders.RemoveAll(p => p == null || p.Dead || p.Destroyed || !p.Spawned ||
                p.Map != home || p.Faction != cartel || p.IsPrisonerOfColony);
            if (g.cartelHuntRaiders.Count == 0) { End(g); return; }
            foreach (Pawn hunter in g.cartelHuntRaiders)
            {
                if (hunter.Downed || !hunter.HostileTo(target) || hunter.InMentalState || !hunter.CanReach(target, PathEndMode.Touch, Danger.Deadly)) continue;
                // Native rescue/capture is only possible for the exact downed target. Don't override a successful kidnapping.
                if (hunter.CurJobDef?.defName == "Kidnap") continue;
                if (target.Downed)
                {
                    var kidnap = DefDatabase<JobDef>.GetNamedSilentFail("Kidnap");
                    if (kidnap == null || target.holdingOwner != null) continue;
                    if (TryExit(hunter, out IntVec3 exit))
                    {
                        hunter.jobs.TryTakeOrderedJob(JobMaker.MakeJob(kidnap, target, exit));
                        break;
                    }
                }
                else if (hunter.CurJobDef != JobDefOf.AttackMelee || hunter.CurJob?.targetA.Thing != target)
                {
                    // One or two designated pursuers use normal melee jobs, not forced despawn or instant downing.
                    var job = JobMaker.MakeJob(JobDefOf.AttackMelee, target);
                    job.expiryInterval = 400;
                    hunter.jobs.TryTakeOrderedJob(job);
                }
            }
        }
        private static bool TryExit(Pawn pawn, out IntVec3 exit)
        {
            Map m = pawn.Map;
            var options = new List<IntVec3>();
            for (int x = 0; x < m.Size.x; x += 5)
            {
                options.Add(new IntVec3(x, 0, 0)); options.Add(new IntVec3(x, 0, m.Size.z - 1));
            }
            for (int z = 0; z < m.Size.z; z += 5)
            {
                options.Add(new IntVec3(0, 0, z)); options.Add(new IntVec3(m.Size.x - 1, 0, z));
            }
            foreach (var c in options.OrderBy(c => c.DistanceToSquared(pawn.Position)))
                if (c.Standable(m) && pawn.CanReach(c, PathEndMode.OnCell, Danger.Deadly)) { exit = c; return true; }
            exit = IntVec3.Invalid; return false;
        }
        internal static string Status(GalacticGame g)
        {
            if (!IsPending(g) && !Active(g)) return null;
            return "Розыск картеля: " + (g.cartelHuntTarget?.LabelShort.ToString() ?? "цель неизвестна") +
                (IsPending(g) ? " · прибытие через " + HuttBountyBoard.DaysLeft(g.cartelHuntDue) + " дн." : " · охотничий отряд активен.");
        }
    }
}
