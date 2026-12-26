using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace SWGalactic
{
    // A real impassable 2x2 Building, not a pawn with a decorative large sprite.
    // Native building registration, hit points, repair, selection and explosion damage.
    public sealed class CisSiegeVehicle : Building, IThingHolder
    {
        internal const string VehicleId = "SW_CIS_SiegeVehicle";
        internal const string ModuleId = "SW_CIS_SiegeModule";
        internal const string ResearchId = "SW_CIS_ResearchSiege";
        private const int Reload = 900;
        private const float Range = 25f, BlastRadius = 2.5f, ScatterRadius = 4f;
        private ThingOwner<Thing> crew;
        private Thing attackTarget;
        private IntVec3 destination = IntVec3.Invalid;
        private int nextMove, nextShot, blockedSteps;
        private bool unsafeFire;
        private readonly Queue<IntVec3> route = new Queue<IntVec3>();
        private static readonly IntVec3[] Steps = { IntVec3.North, IntVec3.East, IntVec3.South, IntVec3.West };
        private static readonly System.Reflection.MethodInfo OwnerTick =
            AccessTools.Method(typeof(ThingOwner), "DoTick", Type.EmptyTypes) ??
            AccessTools.Method(typeof(ThingOwner), "ThingOwnerTick", Type.EmptyTypes) ??
            AccessTools.Method(typeof(ThingOwner), "ThingOwnerTick", new[] { typeof(bool) });
        private static readonly System.Reflection.MethodInfo PawnTick = AccessTools.Method(typeof(Pawn), "Tick", Type.EmptyTypes);
        private static bool tickFailed;

        public CisSiegeVehicle() { crew = new ThingOwner<Thing>(this); }
        internal Pawn Pilot => crew?.OfType<Pawn>().FirstOrDefault();
        private bool Controlled => Spawned && !Destroyed && Faction == Faction.OfPlayer;
        private bool Ready => Controlled && Pilot != null && !Pilot.Dead && !Pilot.Downed &&
            Pilot.Faction == Faction.OfPlayer;
        ThingOwner IThingHolder.GetDirectlyHeldThings() => crew;
        void IThingHolder.GetChildHolders(List<IThingHolder> outChildren) =>
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, crew);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref crew, "swSiegeCrew", this);
            Scribe_References.Look(ref attackTarget, "swSiegeAttack");
            Scribe_Values.Look(ref destination, "swSiegeDestination", IntVec3.Invalid);
            Scribe_Values.Look(ref nextMove, "swSiegeNextMove", 0);
            Scribe_Values.Look(ref nextShot, "swSiegeNextShot", 0);
            Scribe_Values.Look(ref blockedSteps, "swSiegeBlocked", 0);
            Scribe_Values.Look(ref unsafeFire, "swSiegeUnsafeFire", false);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) crew ??= new ThingOwner<Thing>(this);
        }

        internal static bool ClearFootprint(Map map, IntVec3 anchor, CisSiegeVehicle self = null)
        {
            if (map == null || !anchor.IsValid) return false;
            foreach (IntVec3 c in GenAdj.OccupiedRect(anchor, Rot4.North, new IntVec2(2, 2)))
            {
                if (!c.InBounds(map) || c.Fogged(map) || map.terrainGrid.TerrainAt(c).passability != Traversability.Standable)
                    return false;
                foreach (Thing t in c.GetThingList(map))
                {
                    if (t == self) continue;
                    // Never wipe or clip pawns, plants, furniture, structures, or ground items.
                    if (t.def.category == ThingCategory.Pawn || t.def.category == ThingCategory.Building ||
                        t.def.category == ThingCategory.Item || t.def.category == ThingCategory.Plant ||
                        t is Blueprint || t is Frame) return false;
                }
            }
            return true;
        }

        internal static string DeployReason(Pawn pawn)
        {
            if (!GalacticGame.Active(pawn) || !pawn.Map.IsPlayerHome) return "Нужен свободный поселенец на домашней карте.";
            if (!GalacticGame.HasResearch(ResearchId)) return "Нужно исследование тяжёлой машины.";
            if (GalacticGame.Count(pawn.Map, ModuleId) < 1) return "Нет собранного шасси на складе.";
            var def = DefDatabase<ThingDef>.GetNamedSilentFail(VehicleId);
            if (def == null) return "Определение машины не загружено.";
            if (pawn.Map.listerThings.ThingsOfDef(def).Count >= 2)
                return "Лимит: две тяжёлые машины на карте.";
            return null;
        }

        internal static bool Deploy(Pawn pawn)
        {
            if (DeployReason(pawn) != null) return false;
            Map map = pawn.Map;
            var def = DefDatabase<ThingDef>.GetNamedSilentFail(VehicleId);
            if (def == null || !CellFinder.TryFindRandomCellNear(pawn.Position, map, 8,
                c => ClearFootprint(map, c), out IntVec3 cell)) return false;
            CisSiegeVehicle tank = ThingMaker.MakeThing(def) as CisSiegeVehicle;
            if (tank == null) return false;
            try
            {
                tank.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(tank, cell, map, Rot4.North);
                if (tank.Spawned && GalacticGame.Pay(map, ModuleId, 1)) return true;
            }
            catch (Exception e) { Log.Warning("[Galaxy at War] Vehicle deployment failed: " + e.Message); }
            if (!tank.Destroyed) tank.Destroy(DestroyMode.Vanish);
            return false;
        }

        internal bool CanBoard(Pawn pawn) => Controlled && crew.Count == 0 && pawn != null && pawn.Spawned &&
            pawn.Map == Map && pawn.Faction == Faction.OfPlayer && !pawn.Dead && !pawn.Downed &&
            (GalacticGame.Active(pawn) || pawn is CisDroid d && d.PlayerControlled);

        internal bool Board(Pawn pawn)
        {
            if (!CanBoard(pawn) || pawn.Position.DistanceTo(Position) > 3f) return false;
            var map = Map; var cell = pawn.Position; var rot = pawn.Rotation;
            try
            {
                // Transfer the original pawn into the native deep-scribed container, not a copy.
                pawn.DeSpawn(DestroyMode.Vanish);
                if (!crew.TryAdd(pawn, false)) { GenSpawn.Spawn(pawn, cell, map, rot); return false; }
                destination = IntVec3.Invalid; attackTarget = null; route.Clear();
                return true;
            }
            catch (Exception e)
            {
                Log.Warning("[Galaxy at War] Vehicle boarding failed: " + e.Message);
                if (!pawn.Spawned && !pawn.Destroyed && pawn.holdingOwner == null) GenSpawn.Spawn(pawn, cell, map, rot);
                return false;
            }
        }

        private bool ExitCrew()
        {
            Thing pilot = crew.FirstOrDefault();
            if (pilot == null || !Spawned) return false;
            Map map = Map;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(Position, 5f, true))
            {
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.Fogged(map) || cell.GetFirstPawn(map) != null) continue;
                if (crew.TryDrop(pilot, cell, map, ThingPlaceMode.Direct, out Thing dropped))
                {
                    destination = IntVec3.Invalid; attackTarget = null; route.Clear();
                    return dropped == pilot;
                }
            }
            return false;
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            if (crew.Count > 0 && !ExitCrew())
            {
                Thing pilot = crew.FirstOrDefault();
                Map map = MapHeld; IntVec3 cell = PositionHeld;
                // Map destruction fallback: preserve the real pawn in the world rather than deleting a crew member.
                crew.Remove(pilot);
                if (map != null && CellFinder.TryFindRandomCellNear(cell, map, 12,
                    c => c.Standable(map) && c.GetFirstPawn(map) == null, out IntVec3 safe))
                    GenSpawn.Spawn(pilot, safe, map);
                else if (pilot is Pawn pawn && !pawn.Dead && !pawn.Destroyed) Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.KeepForever);
                else if (!pilot.Destroyed) pilot.Destroy(DestroyMode.Vanish);
            }
            base.Destroy(mode);
        }

        private bool BuildRoute(IntVec3 aim)
        {
            route.Clear();
            if (!Ready || !ClearFootprint(Map, aim, this)) return false;
            // Cardinal path search: validate the entire rectangle of every intermediate anchor.
            var queue = new Queue<IntVec3>(); var prev = new Dictionary<IntVec3, IntVec3>();
            queue.Enqueue(Position); prev[Position] = IntVec3.Invalid;
            while (queue.Count > 0 && prev.Count < 6000)
            {
                IntVec3 current = queue.Dequeue();
                if (current == aim)
                {
                    var ordered = new Stack<IntVec3>();
                    for (IntVec3 p = aim; p != Position; p = prev[p]) ordered.Push(p);
                    foreach (IntVec3 p in ordered) route.Enqueue(p);
                    return true;
                }
                foreach (IntVec3 d in Steps)
                {
                    IntVec3 n = current + d;
                    if (prev.ContainsKey(n) || !ClearFootprint(Map, n, this)) continue;
                    prev[n] = current; queue.Enqueue(n);
                }
            }
            return false;
        }

        private void Step()
        {
            if (!destination.IsValid || destination == Position) { route.Clear(); destination = IntVec3.Invalid; return; }
            if (route.Count == 0 && !BuildRoute(destination))
            {
                if (++blockedSteps >= 3) { destination = IntVec3.Invalid; GalacticGame.Notice("Тяжёлая машина: нет свободного пути шириной 2 клетки."); }
                return;
            }
            if (route.Count == 0) return;
            IntVec3 next = route.Peek();
            if (Position.DistanceToSquared(next) != 1 || !ClearFootprint(Map, next, this))
            { route.Clear(); return; }
            Map map = Map; IntVec3 old = Position; bool selected = Find.Selector.IsSelected(this);
            // Re-register native building occupancy after checking all four destination cells.
            DeSpawn(DestroyMode.Vanish);
            try
            {
                GenSpawn.Spawn(this, next, map, Rot4.North);
                route.Dequeue(); blockedSteps = 0;
                if (selected && Find.CurrentMap == map) Find.Selector.Select(this);
            }
            catch (Exception e)
            {
                Log.Warning("[Galaxy at War] Vehicle relocation failed: " + e.Message);
                if (!Spawned && !Destroyed) GenSpawn.Spawn(this, old, map, Rot4.North);
                route.Clear(); destination = IntVec3.Invalid;
            }
        }

        private bool ValidTarget(Thing thing) => Ready && thing != null && !thing.Destroyed &&
            thing.Spawned && thing.Map == Map && thing.Faction != null && thing.HostileTo(this) &&
            (thing is not Pawn p || !p.Dead && !p.Downed);
        private bool FriendlyInBlast(IntVec3 center, float radius) =>
            GenRadial.RadialCellsAround(center, radius, true).Where(c => c.InBounds(Map))
                .SelectMany(c => c.GetThingList(Map))
                .Any(t => (t is Pawn || t is Building) && t.Faction != null && !t.HostileTo(this));
        private void Fire()
        {
            if (!ValidTarget(attackTarget)) { attackTarget = null; return; }
            IntVec3 aim = attackTarget.Position;
            float distance = Position.DistanceTo(aim);
            if (distance > Range || distance < 7 || !GenSight.LineOfSight(Position, aim, Map)) return;
            // Default interlock protects all friendly/neutral occupants across the whole possible impact zone.
            if (!unsafeFire && FriendlyInBlast(aim, BlastRadius + ScatterRadius)) return;
            int shooting = Pilot is CisDroid ? 8 : Pilot.skills?.GetSkill(SkillDefOf.Shooting)?.Level ?? 0;
            float hitChance = Math.Clamp(.25f + shooting * .0225f - distance * .003f, .18f, .68f);
            IntVec3 impact = aim;
            if (!Rand.Chance(hitChance))
            {
                var candidates = GenRadial.RadialCellsAround(aim, ScatterRadius, true)
                    .Where(c => c.InBounds(Map) && c.DistanceTo(aim) >= 2f).ToList();
                if (candidates.Count > 0) impact = candidates.RandomElement();
            }
            nextShot = GalacticGame.Now + Reload;
            // One genuine native explosion; heat, buildings and friendly fire follow game rules.
            GenExplosion.DoExplosion(impact, Map, BlastRadius, DamageDefOf.Bomb, this, damAmount: 30, armorPenetration: .18f);
        }

        protected override void Tick()
        {
            base.Tick();
            if (!Controlled) return;
            if (Pilot != null && !Pilot.Dead && !tickFailed)
            {
                try
                {
                    if (OwnerTick != null) OwnerTick.Invoke(crew, OwnerTick.GetParameters().Length == 0 ? null : new object[] { true });
                    else PawnTick?.Invoke(Pilot, null);
                }
                catch (Exception e) { tickFailed = true; Log.Warning("[Galaxy at War] Vehicle crew tick failed: " + e.Message); }
            }
            if (!Ready) { destination = IntVec3.Invalid; attackTarget = null; route.Clear(); return; }
            int now = GalacticGame.Now;
            if (now >= nextMove) { nextMove = now + 35; Step(); }
            if (now >= nextShot && !destination.IsValid && attackTarget != null) Fire();
        }

        private void BeginBoard()
        {
            var map = Map;
            Find.Targeter.BeginTargeting(new TargetingParameters { canTargetPawns = true, canTargetLocations = false,
                canTargetBuildings = false, canTargetMechs = true, validator = t => t.Thing is Pawn p && CanBoard(p) }, t =>
            {
                if (Map != map || t.Thing is not Pawn p || !CanBoard(p)) return;
                var jobDef = DefDatabase<JobDef>.GetNamedSilentFail("SW_CIS_BoardSiege");
                if (jobDef != null) p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(jobDef, this));
            });
        }
        private void MoveCommand()
        {
            var map = Map;
            Find.Targeter.BeginTargeting(new TargetingParameters { canTargetLocations = true, canTargetPawns = false, canTargetBuildings = false }, t =>
            {
                if (Map != map || !Ready || !BuildRoute(t.Cell)) { GalacticGame.Notice("Требуется непрерывный проход шириной 2 клетки."); return; }
                destination = t.Cell; blockedSteps = 0; attackTarget = null;
            });
        }
        private void AttackCommand()
        {
            var map = Map;
            Find.Targeter.BeginTargeting(new TargetingParameters { canTargetPawns = true, canTargetBuildings = true, canTargetMechs = true,
                validator = t => ValidTarget(t.Thing) }, t =>
            {
                if (Map != map || !ValidTarget(t.Thing)) return;
                destination = IntVec3.Invalid; route.Clear(); attackTarget = t.Thing;
            });
        }
        private Command_Action Command(string title, string detail, Action action, bool needCrew = false)
        {
            var result = new Command_Action { defaultLabel = title, defaultDesc = detail, icon = TexCommand.Attack, groupable = false, action = action };
            if (needCrew && !Ready) result.Disable("Нужен боеспособный экипаж.");
            return result;
        }
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (var g in base.GetGizmos()) yield return g;
            if (!Controlled) yield break;
            if (crew.Count == 0) yield return Command("Посадить экипаж", "Выбрать поселенца или своего дроида КНС; он подойдёт к машине.", BeginBoard);
            else yield return Command("Высадить экипаж", "Высадить настоящего пилота на свободную клетку.", () => { if (!ExitCrew()) GalacticGame.Notice("Нет свободного места для высадки."); });
            yield return Command("Переместить", "Полный проход шириной 2 клетки; нельзя переезжать пешек или здания.", MoveCommand, true);
            yield return Command("Атаковать", "Дальность 7–25; взрыв 2,5 клетки; разброс до 4; перезарядка 15 секунд.", AttackCommand, true);
            yield return Command("Удерживать", "Прекратить движение и стрельбу.", () => { destination = IntVec3.Invalid; attackTarget = null; route.Clear(); });
            yield return new Command_Toggle { defaultLabel = "Разрешить дружественный огонь", defaultDesc = "ВНИМАНИЕ: взрыв может повредить своих и нейтральных пешек и постройки.",
                icon = TexCommand.Attack, isActive = () => unsafeFire, toggleAction = () =>
                {
                    if (unsafeFire) unsafeFire = false;
                    else Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("Разрешить стрельбу с риском повреждения союзников?", () => unsafeFire = true));
                } };
        }
        public override string GetInspectString() => base.GetInspectString() + "\nЭкипаж: " + (crew?.FirstOrDefault()?.LabelShort.ToString() ?? "нет") +
            "\nОрудие: " + (GalacticGame.Now >= nextShot ? "готово" : Powers.Time(nextShot - GalacticGame.Now)) +
            (attackTarget != null && ValidTarget(attackTarget) && !unsafeFire && FriendlyInBlast(attackTarget.Position, BlastRadius + ScatterRadius)
                ? "\nОгонь заблокирован: союзник в зоне разброса." : "");
    }

    public sealed class JobDriver_CisBoardSiege : JobDriver
    {
        private CisSiegeVehicle Tank => job.targetA.Thing as CisSiegeVehicle;
        public override bool TryMakePreToilReservations(bool errorOnFailed) => Tank != null &&
            pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => Tank == null || !Tank.CanBoard(pawn));
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Do(() =>
            {
                if (Tank?.Board(pawn) != true) EndJobWith(JobCondition.Incompletable);
            });
        }
    }
}
