using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace SWGalactic
{
    // Independent technology commands: never spend Force energy or alter the saved AbilityId array.
    internal static class MandalorianCombat
    {
        internal static bool IsDin(Pawn pawn) => ModContent.Own(pawn?.kindDef) && pawn.kindDef.defName == "SW_DinDjarin";

        internal static bool Eligible(Pawn pawn) => IsDin(pawn) || (ModContent.Own(pawn?.kindDef)
            && pawn.kindDef.defName.StartsWith("SW_MandalorianWarrior", System.StringComparison.Ordinal)
            && GalacticGame.HasResearch("SW_MandalorianOrdnance"));

        private static bool Geared(Pawn pawn) => pawn?.apparel?.WornApparel.Any(a => ModContent.Own(a.def)
            && (a.def.defName == "SW_MandalorianBeskarArmor" || a.def.defName.StartsWith("SW_" + "MandalorianArmor_Clan", System.StringComparison.Ordinal))) == true;

        private static bool Ready(GalacticGame g, Pawn owner, Progress s, bool boost) =>
            g == GalacticGame.Get && s.pawn == owner && Eligible(owner) && (!boost || (IsDin(owner) && s.mount == null))
            && Rules.MandalorianAbilityReady(GalacticGame.Active(owner), owner.Drafted, Geared(owner), GalacticGame.Now,
                boost ? s.nextMandalorianBoost : s.nextMandalorianPulse);

        // A short ground-to-ground relocation, not a flying PawnFlyer or a new animated asset.
        private static bool Landing(Pawn owner, IntVec3 cell, Map map) =>
            owner.Map == map && cell.InBounds(map) && cell != owner.Position
            && cell.DistanceTo(owner.Position) <= Rules.MandalorianBoostRange
            && cell.Standable(map) && !cell.Fogged(map) && !cell.Roofed(map) && !owner.Position.Roofed(map)
            && cell.GetFirstBuilding(map) == null
            && cell.GetFirstPawn(map) == null && GenSight.LineOfSight(owner.Position, cell, map);

        private static bool Enemy(Pawn owner, Pawn foe, Map map) =>
            foe != null && foe != owner && foe.Spawned && !foe.Dead && !foe.Downed && foe.Map == map
            && owner.Map == map && foe.HostileTo(owner) && foe.stances?.stunner != null
            && owner.Position.DistanceTo(foe.Position) <= Rules.MandalorianPulseRange
            && GenSight.LineOfSight(owner.Position, foe.Position, map);

        internal static IEnumerable<Gizmo> Append(IEnumerable<Gizmo> original, GalacticGame g, Pawn owner)
        {
            if (original != null) foreach (var x in original) yield return x;
            Progress s = g.For(owner);
            if (IsDin(owner)) yield return Make(g, owner, s, true);
            yield return Make(g, owner, s, false);
        }

        private static Command_Action Make(GalacticGame g, Pawn owner, Progress s, bool boost)
        {
            int next = boost ? s.nextMandalorianBoost : s.nextMandalorianPulse;
            var command = new Command_Action
            {
                groupable = false,
                defaultLabel = boost ? "Реактивный рывок" : "Импульсный разряд",
                defaultDesc = boost
                    ? "Мгновенный рывок на свободную клетку в пределах 8 клеток, на открытом воздухе и в зоне видимости. Перезарядка 40 с."
                    : "Оглушает одного видимого противника в пределах 10 клеток на 3 с. Перезарядка 50 с.",
                icon = boost ? Powers.Icon(1) : ContentFinder<Texture2D>.Get("SWGAW/Weapons/WESTAR34", false) ?? TexCommand.Attack,
                action = () =>
                {
                    if (!Ready(g, owner, s, boost)) return;
                    Map map = owner.Map;
                    Find.Targeter.BeginTargeting(new TargetingParameters
                    {
                        canTargetLocations = boost, canTargetPawns = !boost, canTargetSelf = false,
                        canTargetHumans = !boost, canTargetAnimals = !boost, canTargetMechs = !boost,
                        canTargetBuildings = false, canTargetItems = false, canTargetFires = false,
                        validator = t => boost ? Landing(owner, t.Cell, map) : Enemy(owner, t.Thing as Pawn, map)
                    }, t =>
                    {
                        // Revalidate after targeter delay; only a successful action starts the cooldown.
                        if (!Ready(g, owner, s, boost) || owner.Map != map) return;
                        if (boost && Landing(owner, t.Cell, map))
                        {
                            owner.Position = t.Cell;
                            owner.Notify_Teleported();
                            s.nextMandalorianBoost = GalacticGame.Now + Rules.MandalorianBoostCooldown;
                        }
                        else if (!boost && Enemy(owner, t.Thing as Pawn, map))
                        {
                            ((Pawn)t.Thing).stances.stunner.StunFor(Rules.MandalorianPulseStun, owner);
                            s.nextMandalorianPulse = GalacticGame.Now + Rules.MandalorianPulseCooldown;
                        }
                        else Messages.Message("Цель недоступна.", new LookTargets(owner), MessageTypeDefOf.RejectInput, false);
                    }, owner);
                }
            };
            if (!Geared(owner)) command.Disable("Нужен мандалорский доспех.");
            else if (boost && s.mount != null) command.Disable("Сначала спешьтесь.");
            else if (GalacticGame.Now < next) command.Disable("Осталось " + Powers.Time(next - GalacticGame.Now));
            return command;
        }
    }
}
