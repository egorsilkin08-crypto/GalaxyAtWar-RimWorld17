using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace SWGalactic
{
    public enum CisChassis { Line, Heavy, Bulwark, Command, CartelProwler, CartelOracle }
    public enum CisOrder { Hold, Move, Attack, Follow, Patrol }

    // Independent mechanical pawn implementation: no human bodies, apparel or human needs.
    public sealed class CisDroid : Pawn
    {
        private CisOrder order = CisOrder.Hold;
        private IntVec3 destination = IntVec3.Invalid;
        private Pawn attackTarget;
        internal Pawn owner;
        private IntVec3 patrolAnchor = IntVec3.Invalid;
        private int nextShot, nextRepair, arrivedAt, nextShieldRecharge;
        private bool deployed;
        private float shieldCharge = 60f;
        private IntVec3 retreatCell = IntVec3.Invalid;

        public CisChassis Chassis => def.defName switch
        {
            "SW_CIS_RaceHeavy" => CisChassis.Heavy,
            "SW_CIS_RaceBulwark" => CisChassis.Bulwark,
            "SW_CIS_RaceCommand" => CisChassis.Command,
            "SW_CartelEliteRaceProwler" => CisChassis.CartelProwler,
            "SW_CartelEliteRaceOracle" => CisChassis.CartelOracle,
            _ => CisChassis.Line
        };
        internal bool CartelHunter => Chassis == CisChassis.CartelProwler || Chassis == CisChassis.CartelOracle;
        internal bool PlayerControlled => Faction == Faction.OfPlayer && Spawned && !Destroyed && !Dead && !Downed;
        private bool Operational => Spawned && !Destroyed && !Dead && !Downed && Faction != null;
        private bool Retiring
        {
            get
            {
                if (Faction == Faction.OfPlayer || !Spawned || !Map.IsPlayerHome) return false;
                string duty = mindState?.duty?.def?.defName ?? "";
                return Faction == null || !Faction.HostileTo(Faction.OfPlayer)
                    || duty.IndexOf("Exit", StringComparison.OrdinalIgnoreCase) >= 0
                    || duty.IndexOf("Flee", StringComparison.OrdinalIgnoreCase) >= 0
                    || (arrivedAt > 0 && GalacticGame.Now - arrivedAt >= 120000);
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (!respawningAfterLoad || arrivedAt <= 0) arrivedAt = GalacticGame.Now;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref order, "swCisOrder", CisOrder.Hold);
            Scribe_Values.Look(ref destination, "swCisDestination", IntVec3.Invalid);
            Scribe_References.Look(ref attackTarget, "swCisAttackTarget");
            Scribe_References.Look(ref owner, "swCisOwner");
            Scribe_Values.Look(ref patrolAnchor, "swCisPatrolAnchor", IntVec3.Invalid);
            Scribe_Values.Look(ref nextShot, "swCisNextShot", 0);
            Scribe_Values.Look(ref nextRepair, "swCisNextRepair", 0);
            Scribe_Values.Look(ref arrivedAt, "swCisArrival", 0);
            Scribe_Values.Look(ref nextShieldRecharge, "swCisShieldRecharge", 0);
            Scribe_Values.Look(ref deployed, "swCisDeployed", false);
            Scribe_Values.Look(ref shieldCharge, "swCisShieldCharge", 60f);
            Scribe_Values.Look(ref retreatCell, "swCisRetreatCell", IntVec3.Invalid);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (!Enum.IsDefined(typeof(CisOrder), order)) order = CisOrder.Hold;
                shieldCharge = Math.Clamp(shieldCharge, 0f, 60f);
                if (Chassis != CisChassis.Bulwark) deployed = false;
            }
        }

        internal float Range => Chassis switch
        {
            CisChassis.Line => 13f, CisChassis.Heavy => 15f,
            CisChassis.Bulwark => 11f, CisChassis.CartelProwler => 16f, CisChassis.CartelOracle => 14f, _ => 12f
        };
        private float Damage => Chassis switch
        {
            CisChassis.Line => 8f, CisChassis.Heavy => 19f,
            CisChassis.Bulwark => 11f, CisChassis.CartelProwler => 17f, CisChassis.CartelOracle => 9f, _ => 6f
        };
        private int FireInterval => Chassis switch
        {
            CisChassis.Line => 240, CisChassis.Heavy => 420,
            CisChassis.Bulwark => 300, CisChassis.CartelProwler => 390, CisChassis.CartelOracle => 330, _ => 360
        };
        internal bool Enemy(Pawn p) => p != null && p != this && p.Spawned && p.Map == Map &&
            !p.Dead && !p.Downed && !p.Destroyed && p.Faction != Faction && p.HostileTo(this);
        private bool VisibleEnemy(Pawn p) => Enemy(p) && p.Position.DistanceTo(Position) <= Range &&
            GenSight.LineOfSight(Position, p.Position, Map);
        private Pawn NearestVisible() => Map.mapPawns.AllPawnsSpawned.Where(VisibleEnemy)
            .OrderBy(p => p.Position.DistanceToSquared(Position)).FirstOrDefault();
        private Pawn NearestEnemy() => Map.mapPawns.AllPawnsSpawned.Where(Enemy)
            .OrderBy(p => p.Position.DistanceToSquared(Position)).FirstOrDefault();
        private bool Walkable(IntVec3 c) => c.IsValid && c.InBounds(Map) && c.Standable(Map) &&
            (Faction != Faction.OfPlayer || !c.Fogged(Map)) && this.CanReach(c, PathEndMode.OnCell, Danger.Deadly);

        private bool EnemyBarrier(Building b) => b != null && b.Spawned && !b.Destroyed &&
            b.Faction != null && b.Faction != Faction && b.HostileTo(this) &&
            (b is Building_Door || b.def.passability == Traversability.Impassable);
        private Building VisibleBarrier()
        {
            if (Faction == Faction.OfPlayer || !Map.IsPlayerHome || !Faction.HostileTo(Faction.OfPlayer))
                return null;
            return Map.listerBuildings.allBuildingsColonist.Where(b => EnemyBarrier(b) &&
                b.Position.DistanceTo(Position) <= Range && GenSight.LineOfSight(Position, b.Position, Map))
                .OrderBy(b => b.Position.DistanceToSquared(Position)).FirstOrDefault();
        }

        private bool HasCoordinator()
        {
            return Chassis != CisChassis.Command && Chassis != CisChassis.CartelOracle && Map.mapPawns.AllPawnsSpawned.OfType<CisDroid>().Any(p =>
                p != this && p.Operational && p.Faction == Faction && (p.Chassis == CisChassis.Command || p.Chassis == CisChassis.CartelOracle)
                && p.Position.DistanceTo(Position) <= 8f);
        }

        private void CoordinateHumans()
        {
            if (Chassis != CisChassis.CartelOracle || !Operational) return;
            var focus = DefDatabase<HediffDef>.GetNamedSilentFail("SW_CartelHunterFocus");
            if (focus == null) return;
            foreach (var pawn in Map.mapPawns.AllPawnsSpawned.Where(p => p != this && !p.Dead && !p.Downed &&
                p.Faction == Faction && p.RaceProps.Humanlike && p.Position.DistanceTo(Position) <= 7f &&
                GenSight.LineOfSight(Position,p.Position,Map)))
                if (pawn.health?.hediffSet?.GetFirstHediffOfDef(focus) == null && pawn.health != null)
                    pawn.health.AddHediff(focus);
        }

        internal void Absorb(ref DamageInfo damage)
        {
            if (!Operational || Chassis != CisChassis.Bulwark || !deployed || shieldCharge <= 0 || damage.Amount <= 0)
                return;
            // Energy barrier protects against impact and weapon damage, not disease/ambient heat.
            if (damage.Def != DamageDefOf.Bullet && damage.Def != DamageDefOf.Burn &&
                damage.Def != DamageDefOf.Blunt && damage.Def != DamageDefOf.Cut) return;
            float absorbed = Math.Min(damage.Amount, shieldCharge);
            shieldCharge -= absorbed;
            damage.SetAmount(Math.Max(0f, damage.Amount - absorbed));
            nextShieldRecharge = GalacticGame.Now + 600;
        }

        protected override void Tick()
        {
            if (ModsConfig.BiotechActive && needs?.TryGetNeed<Need_MechEnergy>() is Need_MechEnergy energy)
                energy.CurLevelPercentage = 1f;
            base.Tick();
            if (!Operational || !this.IsHashIntervalTick(30)) return;
            int now = GalacticGame.Now;
            if (Chassis == CisChassis.Bulwark && now >= nextShieldRecharge)
                shieldCharge = Math.Min(60f, shieldCharge + (deployed ? 1f : 2f));
            if (Retiring)
            {
                deployed = false;
                // At the edge the NPC unit leaves the encounter. Never remove player-owned droids.
                if (Position.x <= 1 || Position.z <= 1 || Position.x >= Map.Size.x - 2 || Position.z >= Map.Size.z - 2)
                {
                    Destroy(DestroyMode.Vanish);
                    return;
                }
                return;
            }
            CoordinateHumans();
            Pawn enemy = order == CisOrder.Attack && Faction == Faction.OfPlayer
                ? (VisibleEnemy(attackTarget) ? attackTarget : null) : NearestVisible();
            Building barrier = enemy == null ? VisibleBarrier() : null;
            if (Chassis == CisChassis.Bulwark && Faction != Faction.OfPlayer)
            {
                bool shouldDeploy = enemy != null || barrier != null;
                if (deployed != shouldDeploy)
                {
                    deployed = shouldDeploy;
                    if (jobs?.curJob != null) jobs.EndCurrentJob(JobCondition.InterruptForced);
                }
            }
            if (now < nextShot || (enemy == null && barrier == null) || (Chassis == CisChassis.Bulwark && !deployed)) return;
            bool supported = HasCoordinator();
            nextShot = now + Math.Max(60, (int)(FireInterval * (supported ? .85f : 1f)));
            if (enemy == null)
            {
                if (EnemyBarrier(barrier))
                {
                    Rotation = Rot4.FromAngleFlat((barrier.Position - Position).AngleFlat);
                    barrier.TakeDamage(new DamageInfo(DamageDefOf.Burn, Damage * .75f, .1f, -1, this));
                }
                return;
            }
            Rotation = Rot4.FromAngleFlat((enemy.Position - Position).AngleFlat);
            // Actual faction relationship is rechecked immediately before damage.
            float baseChance = Chassis == CisChassis.Line ? .62f : Chassis == CisChassis.Heavy ? .75f : Chassis == CisChassis.CartelOracle ? .79f : .70f;
            float chance = Math.Clamp(baseChance - .17f * enemy.Position.DistanceTo(Position) / Range + (supported ? .10f : 0f), .10f, .95f);
            if (VisibleEnemy(enemy) && Rand.Chance(chance))
                enemy.TakeDamage(new DamageInfo(DamageDefOf.Burn, Damage, .20f, -1, this));
            // Bulwark fires a second lower-energy pulse in deployed mode, only against the same hostile.
            if (Chassis == CisChassis.Bulwark && VisibleEnemy(enemy) && Rand.Chance(chance * .85f))
                enemy.TakeDamage(new DamageInfo(DamageDefOf.Burn, Damage * .55f, .12f, -1, this));
        }

        private static Job WaitJob()
        {
            var job = JobMaker.MakeJob(JobDefOf.Wait, new LocalTargetInfo(IntVec3.Invalid));
            job.expiryInterval = 90; job.checkOverrideOnExpire = true; return job;
        }
        private Job Go(IntVec3 c)
        {
            var job = JobMaker.MakeJob(JobDefOf.Goto, c);
            job.expiryInterval = 300; job.checkOverrideOnExpire = true; return job;
        }

        private IntVec3 FindExit()
        {
            var edge = new List<IntVec3>();
            for (int x = 1; x < Map.Size.x - 1; x += 4)
            {
                edge.Add(new IntVec3(x, 0, 1));
                edge.Add(new IntVec3(x, 0, Map.Size.z - 2));
            }
            for (int z = 1; z < Map.Size.z - 1; z += 4)
            {
                edge.Add(new IntVec3(1, 0, z));
                edge.Add(new IntVec3(Map.Size.x - 2, 0, z));
            }
            foreach (IntVec3 c in edge.OrderBy(c => c.DistanceToSquared(Position)))
                if (Walkable(c)) return c;
            return IntVec3.Invalid;
        }

        private bool OwnerHere => owner != null && !owner.Dead && !owner.Destroyed && owner.Spawned &&
            owner.Faction == Faction.OfPlayer && owner.Map == Map;
        internal bool CanFold => !CartelHunter && PlayerControlled && health != null && health.summaryHealth.SummaryHealthPercent >= .999f &&
            !health.hediffSet.hediffs.Any(h => h is Hediff_Injury || h is Hediff_MissingPart);

        internal void InitializeOwner(Pawn colonist)
        {
            owner = colonist;
            order = CisOrder.Follow;
        }

        internal Job NextJob()
        {
            if (!Operational) return WaitJob();
            if (Retiring)
            {
                if (!Walkable(retreatCell)) retreatCell = FindExit();
                return Walkable(retreatCell) && retreatCell != Position ? Go(retreatCell) : WaitJob();
            }
            if (Chassis == CisChassis.Bulwark && deployed) return WaitJob();
            Pawn target = null;
            if (Faction == Faction.OfPlayer)
            {
                if (order == CisOrder.Follow)
                {
                    if (!OwnerHere) return WaitJob();
                    if (Position.DistanceTo(owner.Position) <= 4f) return WaitJob();
                    if (CellFinder.TryFindRandomCellNear(owner.Position, Map, 3, c => Walkable(c) &&
                        c.GetFirstPawn(Map) == null, out IntVec3 followCell)) return Go(followCell);
                    return WaitJob();
                }
                if (order == CisOrder.Patrol)
                {
                    if (!patrolAnchor.IsValid || !patrolAnchor.InBounds(Map)) { order = CisOrder.Hold; return WaitJob(); }
                    if (Walkable(destination) && destination != Position) return Go(destination);
                    if (CellFinder.TryFindRandomCellNear(patrolAnchor, Map, 6, c => c != Position && Walkable(c) &&
                        c.GetFirstPawn(Map) == null, out IntVec3 patrolCell))
                    { destination = patrolCell; return Go(patrolCell); }
                    return WaitJob();
                }
                if (order == CisOrder.Move)
                {
                    if (destination == Position || !Walkable(destination)) { order = CisOrder.Hold; return WaitJob(); }
                    return Go(destination);
                }
                if (order == CisOrder.Attack)
                {
                    if (!Enemy(attackTarget)) { order = CisOrder.Hold; attackTarget = null; return WaitJob(); }
                    target = attackTarget;
                }
            }
            else target = NearestVisible() ?? NearestEnemy();
            if (target == null || VisibleEnemy(target) || VisibleBarrier() != null) return WaitJob();
            if (CellFinder.TryFindRandomCellNear(target.Position, Map, Math.Max(2, (int)Range - 2),
                c => Walkable(c) && c.DistanceTo(target.Position) <= Range && GenSight.LineOfSight(c, target.Position, Map),
                out IntVec3 cell)) return Go(cell);
            return WaitJob();
        }

        private void SetOrder(CisOrder desired, IntVec3 cell, Pawn target)
        {
            if (!PlayerControlled) return;
            deployed = false;
            order = desired; destination = cell; attackTarget = target;
            if (jobs?.curJob != null) jobs.EndCurrentJob(JobCondition.InterruptForced);
        }

        private void MoveCommand()
        {
            Map map = Map;
            Find.Targeter.BeginTargeting(new TargetingParameters { canTargetLocations = true, canTargetPawns = false,
                canTargetBuildings = false }, t =>
            {
                if (PlayerControlled && Map == map && Walkable(t.Cell))
                    SetOrder(CisOrder.Move, t.Cell, null);
            });
        }
        private void AttackCommand()
        {
            Map map = Map;
            Find.Targeter.BeginTargeting(new TargetingParameters { canTargetLocations = false, canTargetPawns = true,
                canTargetBuildings = false, canTargetAnimals = true, canTargetHumans = true, canTargetMechs = true,
                validator = t => Enemy(t.Thing as Pawn) }, t =>
            {
                if (PlayerControlled && Map == map && Enemy(t.Thing as Pawn))
                    SetOrder(CisOrder.Attack, IntVec3.Invalid, t.Thing as Pawn);
            });
        }

        private bool RepairUnlocked => GalacticGame.HasResearch("SW_CIS_ResearchRepair") ||
            (CartelHunter && GalacticGame.HasResearch("SW_HuttCartelInfrastructure"));
        private bool Repair()
        {
            if (!PlayerControlled || !RepairUnlocked || GalacticGame.Now < nextRepair)
                return false;
            var injury = health?.hediffSet?.hediffs?.OfType<Hediff_Injury>().Where(h => h.Severity > 0)
                .OrderByDescending(h => h.Severity).FirstOrDefault();
            if (injury == null || !GalacticGame.Consume(Map, new Dictionary<string, int> { { "Steel", 2 }, { "SW_ElectronicParts", 1 } }))
                return false;
            nextRepair = GalacticGame.Now + 6000;
            injury.Heal(8f);
            return true;
        }

        private void ChooseOwner()
        {
            if (!PlayerControlled) return;
            var options = Map.mapPawns.FreeColonistsSpawned.Where(p => p.Faction == Faction.OfPlayer && !p.Dead && !p.Downed)
                .Select(p => new FloatMenuOption(p.LabelShort, () =>
                {
                    if (!PlayerControlled || p.Map != Map || p.Faction != Faction.OfPlayer) return;
                    owner = p;
                    SetOrder(CisOrder.Follow, IntVec3.Invalid, null);
                })).ToList();
            if (options.Count > 0) Find.WindowStack.Add(new FloatMenu(options));
            else GalacticGame.Notice("Нет доступного владельца на карте.");
        }
        private void Control()
        {
            var options = new List<FloatMenuOption>
            {
                new FloatMenuOption("Удерживать позицию", () => SetOrder(CisOrder.Hold, IntVec3.Invalid, null)),
                new FloatMenuOption("Переместить", MoveCommand),
                new FloatMenuOption("Следовать за владельцем", () =>
                {
                    if (OwnerHere) SetOrder(CisOrder.Follow, IntVec3.Invalid, null);
                    else ChooseOwner();
                }),
                new FloatMenuOption("Назначить владельца", ChooseOwner),
                new FloatMenuOption("Патрулировать вокруг позиции", () =>
                {
                    if (!PlayerControlled) return;
                    patrolAnchor = Position;
                    SetOrder(CisOrder.Patrol, IntVec3.Invalid, null);
                }),
                new FloatMenuOption("Атаковать вражескую цель", AttackCommand)
            };
            if (Chassis == CisChassis.Bulwark)
                options.Add(new FloatMenuOption(deployed ? "Свернуть энергетический барьер" : "Развернуть энергетический барьер", () =>
                {
                    if (!PlayerControlled) return;
                    deployed = !deployed; order = CisOrder.Hold; attackTarget = null;
                    if (jobs?.curJob != null) jobs.EndCurrentJob(JobCondition.InterruptForced);
                }));
            if (RepairUnlocked)
                options.Add(new FloatMenuOption("Ремонт: 2 стали + 1 микросхема", () =>
                {
                    if (!Repair()) GalacticGame.Notice("Ремонт недоступен: нет повреждений, материалов или не прошла перезарядка.");
                }));
            if (CanFold)
                options.Add(new FloatMenuOption("Свернуть в модуль", () =>
                {
                    if (GalacticGame.Get?.TryFoldCis(this) != true)
                        GalacticGame.Notice("Свернуть не удалось: проверьте здоровье дроида и место рядом.");
                }));
            Find.WindowStack.Add(new FloatMenu(options));
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            if (Faction != Faction.OfPlayer)
            {
                foreach (var item in base.GetGizmos()) yield return item;
                yield break;
            }
            if (!PlayerControlled) yield break;
            yield return new Command_Action { defaultLabel = "Управление дроидом", defaultDesc = "Следование, перемещение, патруль, удержание, атака и обслуживание.",
                icon = ContentFinder<Texture2D>.Get("SWGAW/CIS/Insignia", false) ?? TexCommand.Attack, groupable = false, action = Control };
        }

        public override string GetInspectString()
        {
            string allegiance = Faction == Faction.OfPlayer ? "свой" : Faction == null ? "без фракции" :
                Faction.HostileTo(Faction.OfPlayer) ? "вражеский" :
                Faction.PlayerRelationKind == FactionRelationKind.Ally ? "союзный" : "нейтральный";
            string result = base.GetInspectString() + (CartelHunter ? "\nМеханический охотник · " : "\nКНС · ") + allegiance + "\nДальность: " + Range;
            if (Faction == Faction.OfPlayer)
            {
                string mode = order == CisOrder.Follow ? "следование" : order == CisOrder.Patrol ? "патруль" :
                    order == CisOrder.Move ? "движение" : order == CisOrder.Attack ? "атака" : "удержание";
                result += "\nВладелец: " + (owner?.LabelShort.ToString() ?? "не назначен") + " · " + mode;
            }
            if (Chassis == CisChassis.Bulwark)
                result += "\nБарьер: " + Math.Round(shieldCharge) + "/60 · " + (deployed ? "развёрнут" : "свёрнут");
            if (Chassis == CisChassis.Command || Chassis == CisChassis.CartelOracle) result += "\nКоординация дроидов: радиус 8 клеток";
            if (Chassis == CisChassis.CartelOracle) result += "\nПоддержка людей: радиус 7 клеток, +0,08 к точности";
            return result;
        }
    }

    public sealed class JobGiver_CisDroid : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn) => pawn is CisDroid droid ? droid.NextJob() : null;
    }

    [StaticConstructorOnStartup]
    internal static class CisDroidHooks
    {
        static CisDroidHooks()
        {
            var harmony = new Harmony("GalaxyAtWar.1_8.CisDroidHooks");
            var damage = AccessTools.Method(typeof(Thing), nameof(Thing.TakeDamage), new[] { typeof(DamageInfo) });
            var selection = AccessTools.Method(typeof(Thing), "DrawExtraSelectionOverlays", Type.EmptyTypes);
            try
            {
                if (damage != null)
                    harmony.Patch(damage, prefix: new HarmonyMethod(AccessTools.Method(typeof(CisDroidHooks), nameof(BeforeDamage))));
                else Log.Warning("[Galaxy at War] CIS shield hook not found.");
            }
            catch (Exception e) { Log.Warning("[Galaxy at War] CIS shield hook failed: " + e.Message); }
            try
            {
                if (selection != null)
                    harmony.Patch(selection, postfix: new HarmonyMethod(AccessTools.Method(typeof(CisDroidHooks), nameof(Selection))));
            }
            catch (Exception e) { Log.Warning("[Galaxy at War] CIS marker hook failed: " + e.Message); }
        }
        private static void BeforeDamage(Thing __instance, ref DamageInfo dinfo)
        {
            if (__instance is CisDroid d) d.Absorb(ref dinfo);
        }
        private static void Selection(Thing __instance)
        {
            if (__instance is not CisDroid d || !d.Spawned || d.Map != Find.CurrentMap ||
                Find.Selector.SingleSelectedThing != d) return;
            Color color = d.Faction == Faction.OfPlayer || d.Faction?.PlayerRelationKind == FactionRelationKind.Ally
                ? new Color(.3f, .9f, .45f) : d.Faction?.HostileTo(Faction.OfPlayer) == true
                    ? new Color(.95f, .25f, .2f) : new Color(.95f, .72f, .2f);
            GenDraw.DrawRadiusRing(d.Position, .9f, color);
        }
    }
}
