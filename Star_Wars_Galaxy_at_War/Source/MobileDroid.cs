using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace SWGalactic
{
    // The pawn itself owns its orders and cooldown, which are scribed independently of the colonist.
    public enum DroidOrder { Follow, Hold, Move, Attack, Patrol }
    public sealed class MobileDroid : Pawn
    {
        public Pawn owner;
        public Pawn attackTarget;
        public DroidOrder order = DroidOrder.Follow;
        public IntVec3 destination = IntVec3.Invalid;
        public int nextAction;
        private List<IntVec3> patrolPoints = new List<IntVec3>();
        private int patrolIndex;
        private IntVec3 patrolCenter = IntVec3.Invalid;
        public DroidRole Role => def?.defName switch
        {
            "SW_MobileResearch" => DroidRole.Research,
            "SW_MobileRepair" => DroidRole.Repair,
            "SW_MobileCombat" => DroidRole.Combat,
            "SW_MobileWalker" => DroidRole.Walker,
            _ => DroidRole.Probe
        };
        private bool IsHunterRobot => kindDef?.defName == "SW_MobileKindHunterRobot";
        private float EffectiveRange => IsHunterRobot ? PoliticsRules.HunterRobotRange : Rules.MobileRange(Role);
        private int EffectiveInterval => IsHunterRobot ? PoliticsRules.HunterRobotInterval : Rules.MobileActionInterval(Role);
        private float EffectiveDamage(bool marked) => IsHunterRobot
            ? PoliticsRules.HunterRobotDamage * (marked ? Rules.ProbeDamageMultiplier : 1f)
            : Rules.MobileDamage(Role, marked);
        public bool Operational => Spawned && !Destroyed && !Dead && !Downed && Faction == Faction.OfPlayer;
        // All mobile armed droids (combat units and walkers) that enter a hostile
        // player settlement patrol autonomously. Utility and probe droids are excluded.
        private bool HostileSettlementCombatant => Rules.MobileArmed(Role) && Spawned && !Destroyed && !Dead && !Downed
            && Faction != null && Faction != Faction.OfPlayer && Faction.HostileTo(Faction.OfPlayer)
            && Map != null && Map.mapPawns.AllPawnsSpawned.Any(p => p != this && !p.Dead && p.Faction == Faction.OfPlayer);
        private bool CanRunDroidAI => Operational || HostileSettlementCombatant;
        internal CompVehicleCrew Crew => this.TryGetComp<CompVehicleCrew>();
        private bool CanOperateVehicle => Crew?.CanOperate != false;
        public bool OwnerHere => owner != null && owner.Spawned && !owner.Dead && !owner.Destroyed && owner.Faction == Faction.OfPlayer && owner.Map == Map;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            // Enemy mobile combat droids and walkers begin patrolling as soon as they enter a player settlement.
            if (Rules.MobileArmed(Role) && Faction != null && Faction != Faction.OfPlayer
                && Faction.HostileTo(Faction.OfPlayer) && map.mapPawns.AllPawnsSpawned.Any(p => p != this && !p.Dead && p.Faction == Faction.OfPlayer))
            {
                order = DroidOrder.Patrol;
                attackTarget = null;
                EnsurePatrolRoute(true);
            }
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref owner, "swDroidOwner");
            Scribe_References.Look(ref attackTarget, "swDroidTarget");
            Scribe_Values.Look(ref order, "swDroidOrder", DroidOrder.Follow);
            Scribe_Values.Look(ref destination, "swDroidDestination", IntVec3.Invalid);
            Scribe_Values.Look(ref nextAction, "swDroidActionTick");
            Scribe_Collections.Look(ref patrolPoints, "swDroidPatrolPoints", LookMode.Value);
            Scribe_Values.Look(ref patrolIndex, "swDroidPatrolIndex", 0);
            Scribe_Values.Look(ref patrolCenter, "swDroidPatrolCenter", IntVec3.Invalid);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (!Enum.IsDefined(typeof(DroidOrder),order)) order=DroidOrder.Hold;
                nextAction=Math.Max(0,nextAction);
                patrolPoints ??= new List<IntVec3>();
                patrolPoints.RemoveAll(c => !c.IsValid);
                if (patrolPoints.Count == 0) patrolIndex = 0;
                else patrolIndex = ((patrolIndex % patrolPoints.Count) + patrolPoints.Count) % patrolPoints.Count;
            }
        }

        internal bool Enemy(Pawn p) => p != null && p != this && p.Spawned && p.Map == Map && !p.Dead && !p.Downed && p.HostileTo(this);
        internal bool VisibleEnemy(Pawn p) => Enemy(p) && p.Position.DistanceTo(Position)<=EffectiveRange
            && GenSight.LineOfSight(Position,p.Position,Map);
        internal bool Walkable(IntVec3 cell)
        {
            if (!CanRunDroidAI || !CanOperateVehicle || !cell.IsValid || !cell.InBounds(Map) || cell.Fogged(Map) || !cell.Standable(Map))
                return false;

            // A walker has a 2x2 definition footprint. Validate every occupied tile at
            // candidate destinations so it cannot be ordered into a one-cell gap.
            if (Role == DroidRole.Walker)
            {
                foreach (IntVec3 occupied in GenAdj.OccupiedRect(cell, Rotation, new IntVec2(2, 2)))
                {
                    if (!occupied.InBounds(Map) || occupied.Fogged(Map) || !occupied.Standable(Map))
                        return false;
                }
            }
            return this.CanReach(cell, PathEndMode.OnCell, Danger.Deadly);
        }
        private void ChangeOrder(DroidOrder next, IntVec3 cell, Pawn target)
        {
            if (!Operational) return;
            if (!CanOperateVehicle && next != DroidOrder.Hold) { Reject("Сначала посадите пилота."); return; }
            order=next;
            destination=cell;
            attackTarget=target;
            if(jobs?.curJob != null) jobs.EndCurrentJob(JobCondition.InterruptForced);
        }
        internal void CrewChanged()
        {
            if (!Spawned || !Operational || CanOperateVehicle) return;
            order = DroidOrder.Hold;
            attackTarget = null;
            destination = IntVec3.Invalid;
            pather?.StopDead();
            if (jobs?.curJob != null) jobs.EndCurrentJob(JobCondition.InterruptForced);
        }
        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            if (Spawned && Crew?.Count > 0) Crew.Evacuate(Map, Position);
            base.DeSpawn(mode);
        }
        public override void Kill(DamageInfo? dinfo, Hediff exactCulprit = null)
        {
            if (Spawned && Crew?.Count > 0) Crew.Evacuate(Map, Position);
            base.Kill(dinfo, exactCulprit);
        }
        private void EnsurePatrolRoute(bool force = false)
        {
            if (!CanRunDroidAI) return;
            IntVec3 center = HostileSettlementCombatant ? PlayerSettlementCenter() : (OwnerHere ? owner.Position : Position);
            if (!force && patrolPoints != null && patrolPoints.Count >= 3 && patrolCenter.IsValid
                && patrolCenter.DistanceTo(center) <= 12)
                return;

            patrolPoints = new List<IntVec3>();
            patrolIndex = 0;
            patrolCenter = center;
            // A compact local route: keep combat droids and walkers near their owner/base,
            // rather than sending them wandering across the whole map.
            for (int i = 0; i < 4; i++)
            {
                if (!CellFinder.TryFindRandomCellNear(center, Map, 9,
                    c => c.DistanceTo(center) >= 4 && c.DistanceTo(center) <= 10
                        && Walkable(c) && !patrolPoints.Contains(c), out IntVec3 cell))
                    continue;
                patrolPoints.Add(cell);
            }
            if (patrolPoints.Count < 2)
                patrolPoints.Clear();
        }

        private IntVec3 PlayerSettlementCenter()
        {
            if (Map == null) return Position;
            // Prefer the center of the player's built settlement; fall back to the
            // center of the map if the raid arrives before any buildings exist.
            var buildings = Map.listerBuildings.allBuildingsColonist.Where(b => b.Spawned && !b.Destroyed).ToList();
            if (buildings.Count == 0) return Map.Center;
            int x = 0, z = 0;
            foreach (var building in buildings) { x += building.Position.x; z += building.Position.z; }
            IntVec3 center = new IntVec3(x / buildings.Count, 0, z / buildings.Count);
            return center.InBounds(Map) ? center : Map.Center;
        }

        private IntVec3 NextPatrolCell()
        {
            EnsurePatrolRoute();
            if (patrolPoints == null || patrolPoints.Count == 0) return IntVec3.Invalid;
            if (patrolIndex < 0 || patrolIndex >= patrolPoints.Count) patrolIndex = 0;
            IntVec3 current = patrolPoints[patrolIndex];
            if (!Walkable(current))
            {
                EnsurePatrolRoute(true);
                if (patrolPoints.Count == 0) return IntVec3.Invalid;
                current = patrolPoints[patrolIndex];
            }
            if (Position.DistanceTo(current) <= 1.5f)
            {
                patrolIndex = (patrolIndex + 1) % patrolPoints.Count;
                current = patrolPoints[patrolIndex];
            }
            return current;
        }

        private void Reject(string reason) => Messages.Message(reason,new LookTargets(this),MessageTypeDefOf.RejectInput,false);
        private Texture2D Icon(string path) => ContentFinder<Texture2D>.Get(path,false) ?? TexCommand.Attack;
        private void OpenControlMenu()
        {
            if (!Operational) return;
            var options = new List<FloatMenuOption>();
            Crew?.AddOptions(options);
            options.Add(new FloatMenuOption("Переместить — указать клетку", () => BeginMoveTargeting()));
            options.Add(new FloatMenuOption("Следовать за владельцем", () =>
            {
                if (OwnerHere) ChangeOrder(DroidOrder.Follow, IntVec3.Invalid, null);
                else Reject("Владелец должен находиться на этой карте.");
            }));
            options.Add(new FloatMenuOption("Удерживать позицию", () => ChangeOrder(DroidOrder.Hold, IntVec3.Invalid, null)));
            if (Role == DroidRole.Combat || Role == DroidRole.Walker)
            {
                options.Add(new FloatMenuOption(order == DroidOrder.Patrol ? "Перестроить патруль" : "Начать патрулирование", () =>
                {
                    EnsurePatrolRoute(true);
                    ChangeOrder(DroidOrder.Patrol, IntVec3.Invalid, null);
                }));
            }
            if (Rules.MobileArmed(Role))
                options.Add(new FloatMenuOption("Атаковать выбранную цель", () => BeginAttackTargeting()));
            options.Add(new FloatMenuOption("Свернуть в модуль", () =>
            {
                if (!GalacticGame.TryFoldMobile(this))
                    Reject(Crew?.Count > 0 ? "Сначала высадите весь экипаж." : "Не удалось свернуть дроида: он повреждён или место недоступно.");
            }));
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void BeginMoveTargeting()
        {
            if (!Operational) return;
            if (!CanOperateVehicle) { Reject("Сначала посадите пилота."); return; }
            Map map = Map;
            Find.Targeter.BeginTargeting(new TargetingParameters
            {
                canTargetLocations = true,
                canTargetPawns = false,
                canTargetBuildings = false
            }, t =>
            {
                if (!Operational || Map != map) return;
                if (!Walkable(t.Cell)) { Reject("Клетка недоступна для дроида."); return; }
                ChangeOrder(DroidOrder.Move, t.Cell, null);
            });
        }

        private void BeginAttackTargeting()
        {
            if (!Operational || !Rules.MobileArmed(Role)) return;
            if (!CanOperateVehicle) { Reject("Сначала посадите пилота."); return; }
            Map map = Map;
            Find.Targeter.BeginTargeting(new TargetingParameters
            {
                canTargetLocations = false,
                canTargetPawns = true,
                canTargetBuildings = false,
                canTargetAnimals = true,
                canTargetHumans = true,
                canTargetMechs = true,
                validator = t => Enemy(t.Thing as Pawn)
            }, t =>
            {
                Pawn target = t.Thing as Pawn;
                if (!Operational || Map != map || !Enemy(target)) return;
                ChangeOrder(DroidOrder.Attack, IntVec3.Invalid, target);
            });
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            // The control entry is shown in the same selected-pawn command bar as hero abilities.
            // Hostile AI-controlled droids are not player-commandable and keep their native gizmos.
            if (Faction != Faction.OfPlayer)
            {
                foreach (var gizmo in base.GetGizmos()) yield return gizmo;
                yield break;
            }
            if (!Operational) yield break;

            yield return new Command_Action
            {
                defaultLabel = "Управление дроидом",
                defaultDesc = "Открыть приказы выбранного дроида: перемещение, следование, удержание, патруль и атака. Для техники здесь же посадка и высадка экипажа.",
                icon = Icon("SWGAW/Resources/CombatDroid"),
                groupable = false,
                action = OpenControlMenu
            };
        }
        public bool CanFold => Operational && VehicleCrewRules.CanFold(Crew?.Count ?? 0) && health!=null && health.summaryHealth.SummaryHealthPercent>=.999f
            && !health.hediffSet.hediffs.Any(h=>h is Hediff_Injury || h is Hediff_MissingPart);
        public override string GetInspectString()
        {
            string original=base.GetInspectString();
            string command=order switch {DroidOrder.Follow=>"Следование",DroidOrder.Hold=>"Удержание позиции",DroidOrder.Move=>"Перемещение",DroidOrder.Patrol=>"Автопатруль",_=>"Атака"};
            return original+(Crew != null && (Crew.Supported || Crew.Count > 0) && Faction == Faction.OfPlayer ? "\n" + Crew.Summary() : "")+(IsHunterRobot ? "\nМодель: ИГ-11 · импульсный карабин ИГ · 11 урона / 4 с · дальность 12 клеток" : "")+"\nПриказ: "+command+"\nВладелец: "+(owner!=null && !owner.Destroyed && !owner.Dead?owner.LabelShort:"нет");
        }

        internal Job NextJob()
        {
            if(!CanRunDroidAI || !CanOperateVehicle) return Idle();
            IntVec3 desired=IntVec3.Invalid;
            if(order==DroidOrder.Move)
            {
                if(destination==Position)order=DroidOrder.Hold;
                else if(Walkable(destination))desired=destination;
                else order=DroidOrder.Hold;
            }
            else if (order == DroidOrder.Patrol)
            {
                // Enemy mobile combat droids and walkers stop at a firing position when a player
                // pawn is visible, then resume their saved route once the area is clear.
                if (HostileSettlementCombatant)
                {
                    Pawn target = Map.mapPawns.AllPawnsSpawned.Where(VisibleEnemy)
                        .OrderBy(x => x.Position.DistanceToSquared(Position)).FirstOrDefault();
                    if (target != null)
                    {
                        if (target.Position.DistanceTo(Position) <= EffectiveRange
                            && GenSight.LineOfSight(Position, target.Position, Map)) return Idle();
                        if (CellFinder.TryFindRandomCellNear(target.Position, Map, Math.Max(2, (int)EffectiveRange - 2),
                            c => Walkable(c) && c.DistanceTo(target.Position) <= EffectiveRange
                                && GenSight.LineOfSight(c, target.Position, Map), out desired))
                            return JobMaker.MakeJob(JobDefOf.Goto, desired);
                    }
                }
                desired = NextPatrolCell();
            }
            else if(order==DroidOrder.Attack)
            {
                if(!Enemy(attackTarget)){order=OwnerHere?DroidOrder.Follow:DroidOrder.Hold;attackTarget=null;}
                else if(!VisibleEnemy(attackTarget))
                {
                    // The native pathfinder selects a reachable firing position near the moving target.
                    if(!CellFinder.TryFindRandomCellNear(attackTarget.Position,Map,Math.Max(2,(int)EffectiveRange-2),
                        c=>c.DistanceTo(attackTarget.Position)<=EffectiveRange && Walkable(c)
                        && GenSight.LineOfSight(c,attackTarget.Position,Map),out desired))desired=IntVec3.Invalid;
                }
            }
            if(order==DroidOrder.Follow && OwnerHere && Position.DistanceTo(owner.Position)>3.5f
                && !CellFinder.TryFindRandomCellNear(owner.Position,Map,3,c=>c.DistanceTo(owner.Position)>=1 && Walkable(c),out desired))
                desired=IntVec3.Invalid;
            if(desired.IsValid && desired!=Position && Walkable(desired))
            {
                var job=JobMaker.MakeJob(JobDefOf.Goto,desired);
                job.expiryInterval=order==DroidOrder.Move?2500:(order==DroidOrder.Patrol?300:150);
                job.checkOverrideOnExpire=true;
                return job;
            }
            return Idle();
        }
        private static Job Idle()
        {
            var job=JobMaker.MakeJob(JobDefOf.Wait, new LocalTargetInfo(IntVec3.Invalid));
            job.expiryInterval=75;job.checkOverrideOnExpire=true;
            return job;
        }
        protected override void Tick()
        {
            // Personal droids in the original mod did not need grid power. Do not let a
            // Biotech battery slowly disable this independently controlled mobile unit.
            if(Faction==Faction.OfPlayer && ModsConfig.BiotechActive && needs?.TryGetNeed<Need_MechEnergy>() is Need_MechEnergy energy)
                energy.CurLevelPercentage=1f;
            base.Tick();
            Crew?.TickCrew();
            if (!CanOperateVehicle) { if (order != DroidOrder.Hold || pather?.Moving == true) CrewChanged(); return; }
            if(!CanRunDroidAI || !this.IsHashIntervalTick(60))return;
            int now=GalacticGame.Now;
            if(now<nextAction)return;
            nextAction=now+(Crew?.Interval(EffectiveInterval) ?? EffectiveInterval);
            switch(Role)
            {
                case DroidRole.Research:
                    var project=Find.ResearchManager.GetProject();
                    if(project!=null && !project.IsFinished && OwnerHere && owner.skills?.GetSkill(SkillDefOf.Intellectual)?.TotallyDisabled==false)
                        Find.ResearchManager.AddProgress(project,Rules.MobileResearchProgress);
                    break;
                case DroidRole.Repair:
                    // Repair damaged friendly mobile droids, including downed ones, before buildings.
                    var damaged = Map.mapPawns.AllPawnsSpawned.OfType<MobileDroid>()
                        .Where(x=>x!=this && !x.Dead && !x.Destroyed && x.Faction==Faction.OfPlayer &&
                            x.Position.DistanceTo(Position)<=EffectiveRange && GenSight.LineOfSight(Position,x.Position,Map))
                        .SelectMany(x=>x.health.hediffSet.hediffs.OfType<Hediff_Injury>())
                        .Where(h=>h.Severity>0).OrderByDescending(h=>h.Severity).FirstOrDefault();
                    if(damaged!=null){damaged.Heal(Rules.MobilePawnRepair);break;}
                    var b=Map.listerBuildings.allBuildingsColonist
                        .Where(x=>x.Spawned && !x.Destroyed && x.def.useHitPoints && x.MaxHitPoints>0
                            && x.HitPoints<x.MaxHitPoints && x.Position.DistanceTo(Position)<=EffectiveRange
                            && GenSight.LineOfSight(Position,x.Position,Map))
                        .OrderBy(x=>x.HitPoints/(float)x.MaxHitPoints).FirstOrDefault();
                    if(b!=null)b.HitPoints=Math.Min(b.MaxHitPoints,b.HitPoints+Rules.MobileBuildingRepair);
                    break;
                case DroidRole.Combat:
                case DroidRole.Walker:
                    if (Crew?.CanFire == false) break;
                    // Armed companion droids defend their owner even when the owner is not drafted.
                    // Requiring Drafted here made them stand idle during ordinary colony raids.
                    Pawn foe=order==DroidOrder.Attack ? (VisibleEnemy(attackTarget)?attackTarget:null)
                        : (OwnerHere || Crew?.HasPilot == true || HostileSettlementCombatant)?Map.mapPawns.AllPawnsSpawned.Where(VisibleEnemy)
                            .OrderBy(x=>x.Position.DistanceToSquared(Position)).FirstOrDefault():null;
                    if(foe!=null)
                    {
                        Rotation=Rot4.FromAngleFlat((foe.Position-Position).AngleFlat);
                        bool marked=Map.mapPawns.AllPawnsSpawned.OfType<MobileDroid>().Any(d=>d.Role==DroidRole.Probe && d.Operational && d.Faction==Faction
                            && d.Position.DistanceTo(foe.Position)<=Rules.ProbeRadius && GenSight.LineOfSight(d.Position,foe.Position,Map));
                        LaserTraces.Fire(this, foe, Role == DroidRole.Walker);
                        foe.TakeDamage(new DamageInfo(DamageDefOf.Burn,EffectiveDamage(marked),.15f,-1,this, weapon: IsHunterRobot ? DefDatabase<ThingDef>.GetNamedSilentFail("SW_HunterRobotWeapon") : null));
                    }
                    break;
            }
        }
    }

    // Main think tree is deliberately separate from vanilla hostile and mechanitor AI.
    public sealed class JobGiver_MobileDroid : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn) => pawn is MobileDroid d ? d.NextJob() : null;
    }
}
