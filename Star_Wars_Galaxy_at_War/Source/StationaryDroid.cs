using System;
using System.Linq;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace SWGalactic
{
    // Native map building: owns its own hit points, electricity connection and saved action timer.
    // It is not a mobile pawn. Existing deployable companion modules remain supported.
    public sealed class StationaryDroid : Building
    {
        private int nextAction;
        private DroidRole Role => Rules.StationRole(def.defName);
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref nextAction, "swNextAction");
        }
        public override void TickRare()
        {
            base.TickRare();
            if (!Spawned || Destroyed || Faction != Faction.OfPlayer) return;
            var power = GetComp<CompPowerTrader>();
            int now = Find.TickManager.TicksGame;
            if (!Rules.StationReady(power != null && power.PowerOn, now, nextAction)) return;
            nextAction = now + Rules.StationActionInterval(Role);
            var map = Map;
            switch (Role)
            {
                case DroidRole.Research:
                    var project = Find.ResearchManager.GetProject();
                    if (project != null && !project.IsFinished)
                        Find.ResearchManager.AddProgress(project, Rules.StationResearchProgress);
                    break;
                case DroidRole.Repair:
                    var building = map.listerBuildings.allBuildingsColonist
                        .Where(x => x != this && !(x is StationaryDroid) && x.Spawned && x.def.useHitPoints && x.MaxHitPoints > 0 && x.HitPoints < x.MaxHitPoints && x.Position.DistanceTo(Position)<=8f && GenSight.LineOfSight(Position,x.Position,map))
                        .OrderBy(x => (float)x.HitPoints/x.MaxHitPoints).FirstOrDefault();
                    if (building != null) building.HitPoints = Math.Min(building.MaxHitPoints, building.HitPoints+4);
                    break;
                case DroidRole.Combat:
                case DroidRole.Walker:
                    float range = Role == DroidRole.Walker ? 12 : 9;
                    var target = map.mapPawns.AllPawnsSpawned.Where(p => !p.Dead && !p.Downed && p.HostileTo(Faction.OfPlayer) && p.Position.DistanceTo(Position)<=range && GenSight.LineOfSight(Position,p.Position,map))
                        .OrderBy(p=>p.Position.DistanceToSquared(Position)).FirstOrDefault();
                    if (target != null) { LaserTraces.Fire(this, target, Role == DroidRole.Walker); target.TakeDamage(new DamageInfo(DamageDefOf.Burn,Rules.StationDamage(Role),.15f,-1,this)); }
                    break;
            }
        }
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach(var g in base.GetGizmos())yield return g;
            if(Faction!=Faction.OfPlayer || !Spawned)yield break;
            var cmd=new Command_Action
            {
                defaultLabel="Активировать мобильного",
                defaultDesc="Выберите поселенца в пределах 7 клеток со свободным личным местом. Исправная станция превратится в мобильного дроида; материалы корпуса станции не возвращаются.",
                icon=TexCommand.Attack,groupable=false,
                action=()=>
                {
                    if(!Spawned || Destroyed)return;
                    Map map=Map;
                    Find.Targeter.BeginTargeting(new TargetingParameters {canTargetPawns=true,canTargetLocations=false,canTargetBuildings=false,
                        validator=t=>t.Thing is Pawn p && GalacticGame.Active(p) && p.Map==map},t=>
                    {
                        if(!Spawned || Destroyed || Map!=map)return;
                        if(GalacticGame.Get?.ActivateStation(this,t.Thing as Pawn)!=true)
                            Messages.Message("Нужен исправный корпус, поселенец рядом, исследование и свободное место.",new LookTargets(this),MessageTypeDefOf.RejectInput,false);
                    });
                }
            };
            if(HitPoints<MaxHitPoints)cmd.Disable("Сначала отремонтируйте станцию.");
            yield return cmd;
        }
        public override string GetInspectString()
        {
            string baseText = base.GetInspectString();
            var power = GetComp<CompPowerTrader>();
            return (string.IsNullOrEmpty(baseText)?"":baseText+"\n") + Words.T("Autonomous stationary support: ","Автономная стационарная поддержка: ") + (power != null && power.PowerOn ? Words.T("online","в сети") : Words.T("unpowered","нет питания"));
        }
    }
}
