using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SWGalactic
{
    // RimWorld 1.7 does not expose per-FactionDef hostility threshold fields.
    // Reconcile the actual native mutual FactionRelation after goodwill changes,
    // not a parallel flag or a second diplomacy UI. Other factions stay untouched.
    [StaticConstructorOnStartup]
    internal static class NativeFactionThresholds
    {
        static NativeFactionThresholds()
        {
            var h = new Harmony("GalaxyAtWar.1_8.NativeFactionThresholds");
            var goodwill = AccessTools.Method(typeof(Faction), nameof(Faction.TryAffectGoodwillWith));
            var tick = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.GameComponentTick));
            if (goodwill != null) h.Patch(goodwill, postfix: new HarmonyMethod(AccessTools.Method(typeof(NativeFactionThresholds), nameof(AfterGoodwill))));
            if (tick != null) h.Patch(tick, postfix: new HarmonyMethod(AccessTools.Method(typeof(NativeFactionThresholds), nameof(AfterTick))));
        }
        private static bool Ours(Faction f) => f != null && !f.defeated &&
            (f.def?.defName == "SW_FactionSyndicate" || f.def?.defName == CisFactionSystems.FactionId) && ModContent.Own(f.def);
        private static void Reconcile(Faction f)
        {
            Faction player = Faction.OfPlayer;
            if (!Ours(f) || player == null || f == player) return;
            // Preserve the engine's base goodwill and its positive ally threshold.
            FactionRelation relation = f.RelationWith(player, true);
            FactionRelation reciprocal = player.RelationWith(f, true);
            if (relation == null || reciprocal == null) return;
            int goodwill = f.PlayerGoodwill;
            FactionRelationKind desired = goodwill <= -50 ? FactionRelationKind.Hostile :
                relation.kind == FactionRelationKind.Hostile ? FactionRelationKind.Neutral : relation.kind;
            bool changed = relation.kind != desired || reciprocal.kind != desired;
            if (!changed) return;
            relation.kind = desired;
            reciprocal.kind = desired;
            if (GalacticGame.Get != null)
                GalacticGame.Notice(f.Name + (desired == FactionRelationKind.Hostile
                    ? ": объявлена вражда (−50 или ниже)." : ": нормальные контакты восстановлены."));
        }
        private static void AfterGoodwill(Faction __instance, object[] __args)
        {
            var other = __args?.OfType<Faction>().FirstOrDefault();
            if (other == Faction.OfPlayer && Ours(__instance)) Reconcile(__instance);
            else if (__instance == Faction.OfPlayer && Ours(other)) Reconcile(other);
        }
        private static void AfterTick()
        {
            if (GalacticGame.Now % 2500 != 0 || Find.FactionManager == null) return;
            foreach (Faction faction in Find.FactionManager.AllFactionsVisible.Where(Ours)) Reconcile(faction);
        }
    }
}
