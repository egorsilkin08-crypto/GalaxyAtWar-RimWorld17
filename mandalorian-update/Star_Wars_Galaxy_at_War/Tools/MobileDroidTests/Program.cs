using SWGalactic;
using Verse;
using Verse.AI;
using RimWorld;

static class Test
{
    static int checks;
    static void Check(bool value,string label){checks++;if(!value)throw new Exception(label);}
    static MobileDroid Make(DroidRole role,Map map,Pawn owner,IntVec3 cell)=>new(){def=new ThingDef{defName="SW_Mobile"+role},Map=map,owner=owner,Position=cell};
    static Command_Action Cmd(MobileDroid d,string text)=>d.GetGizmos().OfType<Command_Action>().Single(x=>x.defaultLabel==text);
    static void Main()
    {
        var map=new Map();var owner=new Pawn(){Map=map,Position=new(14,14),Drafted=true};
        foreach(DroidRole role in Enum.GetValues<DroidRole>())
        {
            var d=Make(role,map,owner,new(2,2));
            Check(d.Role==role,"kind maps to role");
            var list=d.GetGizmos().OfType<Command_Action>().ToList();
            Check(list.Count== (Rules.MobileArmed(role)?5:4),"correct commands available");
            Check(d.NextJob().def==JobDefOf.Goto,"follows distant owner");
            d.Position=new(13,13);Check(d.NextJob().def==JobDefOf.Wait,"does not chase when adjacent");
            Cmd(d,"Переместить").action();
            Check(Find.Targeter.Select(new LocalTargetInfo(new IntVec3(24,22))) && d.order==DroidOrder.Move,"native targeter assigns destination");
            var job=d.NextJob();Check(job.def==JobDefOf.Goto && job.target.Cell==new IntVec3(24,22),"Goto uses exact chosen cell");
            d.Position=new(24,22);Check(d.NextJob().def==JobDefOf.Wait && d.order==DroidOrder.Hold,"arrival holds position");
            Cmd(d,"Переместить").action();Find.Targeter.Select(new LocalTargetInfo(new IntVec3(99,99)));Check(d.order==DroidOrder.Hold,"out of bounds leaves order intact");
            Cmd(d,"Следовать").action();Check(d.order==DroidOrder.Follow,"follow command");
            Cmd(d,"Удерживать").action();Check(d.order==DroidOrder.Hold && d.NextJob().def==JobDefOf.Wait,"hold command");
            Check(d.CanFold,"healthy droid recoverable");
            d.health.hediffSet.hediffs.Add(new Hediff_Injury());Check(!d.CanFold && Cmd(d,"Свернуть в модуль").disabled,"damaged droid cannot be folded");
            d.health.hediffSet.hediffs.Clear();Check(d.CanFold,"healthy restored");
            d.owner=null;Check(Cmd(d,"Следовать").disabled,"orphan cannot follow absent owner");
            d.owner=owner;d.Downed=true;Check(!d.GetGizmos().Any() && d.NextJob().def==JobDefOf.Wait,"disabled unit cannot move");
            d.Downed=false;d.owner=owner;d.Position=new(5,5);
            if(Rules.MobileArmed(role))
            {
                var foe=new Pawn{Faction=new Faction(),Map=map,Position=new(30,30)};
                var ally=new Pawn{Map=map,Position=new(6,5)};
                Cmd(d,"Атаковать цель").action();
                Check(!Find.Targeter.Select(new LocalTargetInfo(ally)),"cannot target ally");
                Check(Find.Targeter.Select(new LocalTargetInfo(foe))&&d.attackTarget==foe && d.order==DroidOrder.Attack,"attack targets exact enemy");
                Check(d.NextJob().def==JobDefOf.Goto,"out of range orders movement");
                Find.TickManager.Now=1000;GalacticGame.Now=1000;d.RunTick();
                Check(foe.damage==0,"cannot deal remote damage");
                d.Position=new(29,30);GalacticGame.Now=2000;d.RunTick();
                Check(foe.damage==Rules.MobileDamage(role),"attack measured from actual mobile pawn position");
                d.RunTick();Check(foe.damage==Rules.MobileDamage(role),"cooldown blocks repeat damage");
                GenSight.clear=false;GalacticGame.Now=3000;d.RunTick();Check(foe.damage==Rules.MobileDamage(role),"cannot hit through wall");GenSight.clear=true;
                foe.Dead=true;d.NextJob();Check(d.attackTarget==null && d.order==DroidOrder.Follow,"dead target clears attack");
            }
        }
        var researcher=Make(DroidRole.Research,map,owner,new(5,5));
        GalacticGame.Now=10000;researcher.RunTick();Check(Find.ResearchManager.progress==Rules.MobileResearchProgress,"research pulse");
        var repair=Make(DroidRole.Repair,map,owner,new(5,5));
        var nearby=new Building{Map=map,Position=new(6,5),HitPoints=10,MaxHitPoints=50};
        var far=new Building{Map=map,Position=new(35,35),HitPoints=1,MaxHitPoints=50};
        map.listerBuildings.allBuildingsColonist.AddRange(new[]{nearby,far});repair.RunTick();
        Check(nearby.HitPoints==15 && far.HitPoints==1,"repair radius uses unit position");
        // A visible probe adds exactly one 20% bonus regardless of how many probes are present.
        var combat=Make(DroidRole.Combat,map,owner,new(8,8));
        var probe=Make(DroidRole.Probe,map,owner,new(9,8));
        var probe2=Make(DroidRole.Probe,map,owner,new(10,8));
        var foe2=new Pawn{Faction=new Faction(),Map=map,Position=new(11,8)};
        map.mapPawns.AllPawnsSpawned.AddRange(new Pawn[]{combat,probe,probe2,foe2});
        combat.order=DroidOrder.Attack;combat.attackTarget=foe2;GalacticGame.Now=12000;combat.RunTick();
        Check(Math.Abs(foe2.damage-Rules.MobileDamage(DroidRole.Combat,true))<.001,"Probe benefit works and does not stack");
        GalacticGame.Now+=Rules.MobileActionInterval(DroidRole.Combat)-1;combat.RunTick();
        Check(Math.Abs(foe2.damage-Rules.MobileDamage(DroidRole.Combat,true))<.001,"Combat cadence exact");
        probe.Downed=true;probe2.Position=new(40,40);GalacticGame.Now++;combat.RunTick();
        Check(Math.Abs(foe2.damage-Rules.MobileDamage(DroidRole.Combat,true)-Rules.MobileDamage(DroidRole.Combat))<.001,"Disabled or remote probe does not mark");
        // Repair droids prioritise wounded friendly robots; never repair hostile damaged robots.
        var friend=Make(DroidRole.Walker,map,owner,new(6,5));
        var injured=new Hediff_Injury{Severity=12};friend.health.hediffSet.hediffs.Add(injured);friend.Downed=true;
        var enemyBot=Make(DroidRole.Walker,map,owner,new(6,6));enemyBot.Faction=new Faction();
        var hostileInjury=new Hediff_Injury{Severity=20};enemyBot.health.hediffSet.hediffs.Add(hostileInjury);
        map.mapPawns.AllPawnsSpawned.AddRange(new Pawn[]{friend,enemyBot});
        GalacticGame.Now=14000;repair.RunTick();
        Check(injured.Severity==8 && hostileInjury.Severity==20 && nearby.HitPoints==15,"Robot repair only friendly and prioritizes injury");
        GalacticGame.Now+=Rules.MobileActionInterval(DroidRole.Repair)-1;repair.RunTick();
        Check(injured.Severity==8,"Robot repair cooldown");
        GalacticGame.Now++;repair.RunTick();Check(injured.Severity==4,"Robot repair resumes after cooldown");
        // Hostile settlement AT-STs automatically enter patrol mode, walk the route,
        // stop to attack visible player pawns, and continue patrolling afterwards.
        var hostileMap = new Map();
        var colonist = new Pawn { Map = hostileMap, Position = new IntVec3(25,25), Faction = Faction.OfPlayer };
        hostileMap.mapPawns.AllPawnsSpawned.Add(colonist);
        hostileMap.listerBuildings.allBuildingsColonist.Add(new Building { Map = hostileMap, Position = new IntVec3(25,25) });
        var hostileWalker = Make(DroidRole.Walker, hostileMap, null, new IntVec3(12,12));
        hostileWalker.Faction = new Faction();
        hostileWalker.SpawnSetup(hostileMap, false);
        Check(hostileWalker.order == DroidOrder.Patrol, "hostile settlement walker auto-starts patrol");
        Check(hostileWalker.NextJob().def == JobDefOf.Goto, "hostile walker receives patrol movement job");
        var defendingColonist = new Pawn { Map = hostileMap, Position = new IntVec3(13,12), Faction = Faction.OfPlayer };
        hostileMap.mapPawns.AllPawnsSpawned.Add(hostileWalker);
        hostileMap.mapPawns.AllPawnsSpawned.Add(defendingColonist);
        Check(hostileWalker.NextJob().def == JobDefOf.Wait, "hostile walker holds firing position near visible colonist");
        GalacticGame.Now = 50000; hostileWalker.RunTick();
        Check(defendingColonist.damage == Rules.MobileDamage(DroidRole.Walker), "hostile walker attacks player pawn during patrol");
        defendingColonist.Dead = true;
        Check(hostileWalker.NextJob().def == JobDefOf.Goto, "hostile walker resumes patrol after combat");
        Console.WriteLine($"PASS: {checks} mobile droid command / job / attack / support assertions; simulated host, actual MobileDroid.cs.");
    }
}

namespace UnityEngine{public class Texture2D{}}
namespace Verse
{
    using UnityEngine;
    public struct IntVec3 : IEquatable<IntVec3>
    {
        public int x,z;public IntVec3(int x,int z){this.x=x;this.z=z;}
        public bool IsValid=>x>=0&&z>=0;public static IntVec3 Invalid=>new(-1,-1);
        public bool InBounds(Map map)=>map!=null&&IsValid&&x<50&&z<50;
        public bool Fogged(Map map)=>false;public bool Standable(Map map)=>InBounds(map);
        public float DistanceTo(IntVec3 other)=>MathF.Sqrt(DistanceToSquared(other));
        public float DistanceToSquared(IntVec3 other)=>(x-other.x)*(x-other.x)+(z-other.z)*(z-other.z);
        public float AngleFlat=>0;public static IntVec3 operator -(IntVec3 a,IntVec3 b)=>new(a.x-b.x,a.z-b.z);
        public bool Equals(IntVec3 b)=>x==b.x&&z==b.z;public override bool Equals(object o)=>o is IntVec3 v&&Equals(v);public override int GetHashCode()=>HashCode.Combine(x,z);public static bool operator ==(IntVec3 a,IntVec3 b)=>a.Equals(b);public static bool operator !=(IntVec3 a,IntVec3 b)=>!a.Equals(b);
    }
    public struct LocalTargetInfo
    {
        public Thing Thing;public IntVec3 Cell;
        public LocalTargetInfo(IntVec3 c){Cell=c;Thing=null;}
        public LocalTargetInfo(Pawn p){Thing=p;Cell=p.Position;}
        public static implicit operator LocalTargetInfo(IntVec3 c)=>new(c);
    }
    public class TargetingParameters{public bool canTargetLocations,canTargetPawns,canTargetBuildings,canTargetAnimals,canTargetHumans,canTargetMechs;public Func<LocalTargetInfo,bool> validator;}
    public class Targeter
    {
        TargetingParameters p;Action<LocalTargetInfo> cb;
        public void BeginTargeting(TargetingParameters parameters,Action<LocalTargetInfo> callback){p=parameters;cb=callback;}
        public bool Select(LocalTargetInfo t){if(cb==null||(t.Thing==null?!p.canTargetLocations:!p.canTargetPawns)||(p.validator!=null&&!p.validator(t)))return false;var c=cb;cb=null;c(t);return true;}
    }
    public class TickManager{public int Now;}
    public static class Find{public static Targeter Targeter=new();public static ResearchManager ResearchManager=new();public static TickManager TickManager=new();}
    public class Map{public MapPawns mapPawns=new();public ListerBuildings listerBuildings=new();public IntVec3 Center=>new(25,25);}
    public class MapPawns{public List<Pawn> AllPawnsSpawned=new();}
    public class ListerBuildings{public List<Building> allBuildingsColonist=new();}
    public class Faction{public static Faction OfPlayer=new();public bool HostileTo(Faction other)=>this!=other;}
    public class ThingDef{public string defName;public bool useHitPoints=true;}
    public class Thing { public ThingDef def=new(); public bool Spawned=true,Destroyed=false;public Map Map;public IntVec3 Position;public Faction Faction=Faction.OfPlayer;public virtual void SpawnSetup(Map map,bool respawningAfterLoad){Map=map;Spawned=true;} }
    public class Building:Thing{public int HitPoints,MaxHitPoints;}
    public class Pawn:Thing
    {
        public bool Dead,Downed,Drafted;public string LabelShort="pawn";public HealthTracker health=new();public SkillTracker skills=new();public NeedTracker needs=new();public Pawn_JobTracker jobs=new();
        public Rot4 Rotation;public float damage;
        public virtual void ExposeData(){} public virtual IEnumerable<Gizmo> GetGizmos()=>Array.Empty<Gizmo>();public virtual string GetInspectString()=>"";protected virtual void Tick(){}public void RunTick()=>Tick();
        public bool HostileTo(Pawn other)=>Faction!=other.Faction;public bool CanReach(IntVec3 cell,PathEndMode mode,Danger danger)=>cell.InBounds(Map);
        public bool IsHashIntervalTick(int interval)=>true;
        public void TakeDamage(DamageInfo info){damage+=info.amount;}
    }
    public struct Rot4 {public static Rot4 FromAngleFlat(float x)=>new();}
    public struct DamageInfo {public float amount;public DamageInfo(object def,float value,float penetration,int angle,Pawn instigator){amount=value;}}
    public static class DamageDefOf{public static object Burn=new();}
    public class HealthTracker{public SummaryHealth summaryHealth=new();public HediffSet hediffSet=new();}
    public class SummaryHealth{public float SummaryHealthPercent=1;}
    public class HediffSet{public List<object> hediffs=new();}
    public class Hediff_Injury{public float Severity=10; public void Heal(float amount){Severity=Math.Max(0,Severity-amount);}} public class Hediff_MissingPart{}
    public class SkillTracker {public Skill GetSkill(object s)=>new();}
    public class Skill{public bool TotallyDisabled=false;}
    public class NeedTracker{public T TryGetNeed<T>() where T:class=>null;}
    public static class ModsConfig{public static bool BiotechActive=false;}
    public static class GenSight{public static bool clear=true;public static bool LineOfSight(IntVec3 a,IntVec3 b,Map map)=>clear;}
    public static class CellFinder
    {
        public static bool TryFindRandomCellNear(IntVec3 center,Map map,int radius,Func<IntVec3,bool> predicate,out IntVec3 result)
        {
            for(int x=center.x-radius;x<=center.x+radius;x++)
            for(int z=center.z-radius;z<=center.z+radius;z++)
            {var c=new IntVec3(x,z);if(c.InBounds(map)&&c.DistanceTo(center)<=radius&&predicate(c)){result=c;return true;}}
            result=IntVec3.Invalid;return false;
        }
    }
    public class Gizmo{} public class Command_Action:Gizmo
    {public string defaultLabel,defaultDesc;public Texture2D icon;public bool groupable,disabled;public Action action;public void Disable(string t)=>disabled=true;}
    public class ContentFinder<T> where T:new(){public static T Get(string path,bool warn)=>new();}
    public class LookTargets{public LookTargets(Pawn p){}}
    public class Messages{public static void Message(params object[] o){}}
    public enum LoadSaveMode{PostLoadInit,Inactive}
    public static class Scribe{public static LoadSaveMode mode=LoadSaveMode.Inactive;}
    public static class Scribe_References{public static void Look<T>(ref T obj,string name){}}
    public static class Scribe_Values{public static void Look<T>(ref T value,string key,T defaultValue=default){}}
    public enum Danger{Deadly}
}
namespace RimWorld
{
    using UnityEngine;
    public static class TexCommand{public static Texture2D Attack=new();}
    public static class MessageTypeDefOf{public static object RejectInput=new();}
    public static class SkillDefOf{public static object Intellectual=new();}
    public class Need_MechEnergy{public float CurLevelPercentage;}
    public class ResearchProjectDef{public bool IsFinished;}
    public class ResearchManager{public float progress;public ResearchProjectDef GetProject()=>new();public void AddProgress(ResearchProjectDef project,float amount){progress+=amount;}}
}
namespace Verse.AI
{
    public enum PathEndMode{OnCell}
    public enum JobCondition{InterruptForced}
    public class JobDef{}
    public static class JobDefOf{public static JobDef Goto=new(),Wait=new();}
    public class Job{public JobDef def;public LocalTargetInfo target;public int expiryInterval;public bool checkOverrideOnExpire;}
    public static class JobMaker{public static Job MakeJob(JobDef def,LocalTargetInfo target)=>new(){def=def,target=target};}
    public class Pawn_JobTracker{public Job curJob;public void EndCurrentJob(JobCondition reason){curJob=null;}}
    public abstract class ThinkNode_JobGiver{protected abstract Job TryGiveJob(Pawn pawn);}
}
namespace SWGalactic
{
    public class GalacticGame{public static int Now;public static bool TryFoldMobile(MobileDroid d)=>d.CanFold;}
}
