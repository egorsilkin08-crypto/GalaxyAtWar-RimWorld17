// Minimal deterministic host for the real crew component. Does not emulate game internals.
using Verse;
using RimWorld;
using Verse.AI;
namespace SWGalactic
{
    public sealed class MobileDroid:Pawn
    {
        public PawnKindDef kindDef=new(){defName="SW_MobileKindWalker"};
        public CompVehicleCrew Crew;
        public bool Operational=>Spawned&&!Dead&&!Downed&&!Destroyed&&Faction==Faction.OfPlayer;
        public T TryGetComp<T>() where T:ThingComp=>Crew as T;
        public void CrewChanged(){}
    }
    public class GalacticGame
    {
        public static GalacticGame Get=new();
        public static bool Active(Pawn p)=>p!=null&&p.Spawned&&!p.Downed&&!p.Dead&&!p.Destroyed&&p.Faction==Faction.OfPlayer&&!p.InMentalState;
        public object For(Pawn p)=>p;public void Dismount(object p){}
    }
    public static class ModContent { public static bool Own(JobDef d)=>d!=null; }
}
namespace Verse
{
    public enum LookMode{Deep} public enum LoadSaveMode{PostLoadInit} public static class Scribe{public static LoadSaveMode mode;} public static class Scribe_Deep{public static void Look<T>(ref T x,string key,params object[] args){}}
    public interface IThingHolder{IThingHolder ParentHolder{get;} ThingOwner GetDirectlyHeldThings();void GetChildHolders(List<IThingHolder> x);}
    public class CompProperties{public Type compClass;}
    public class ThingComp{public ThingWithComps parent;public virtual void PostExposeData(){} public virtual void PostDestroy(DestroyMode mode,Map previousMap){}}
    public enum DestroyMode{Vanish} public enum ThingPlaceMode{Near,Direct}
    public class ThingOwner:List<Thing>{public static bool FailAdd,BlockNear;}
    public class ThingOwner<T>:ThingOwner where T:Thing
    {
        public ThingOwner(IThingHolder parent,bool single,LookMode mode){}
        public bool TryAdd(Thing t,bool stack){if(FailAdd||Contains(t)||t.Spawned)return false;Add(t);t.holdingOwner=this;return true;}
        public bool TryDrop(Thing t, IntVec3 cell,Map map,ThingPlaceMode mode,out Thing result,Action<Thing,int> placedAction=null,Predicate<IntVec3> nearPlaceValidator=null)
        {result=null;if(mode==ThingPlaceMode.Near&&BlockNear)return false;if(!Remove(t))return false;t.holdingOwner=null;GenSpawn.Spawn(t,cell,map,t.Rotation);result=t;return true;}
    }
    public static class ThingOwnerUtility{public static void AppendThingHoldersFromThings(List<IThingHolder> list,ThingOwner owner){}}
    public struct IntVec3
    {
        public int x,z;public IntVec3(int x,int z){this.x=x;this.z=z;}
        public float DistanceToSquared(IntVec3 p)=>(x-p.x)*(x-p.x)+(z-p.z)*(z-p.z);
        public bool InBounds(Map map)=>map!=null&&x>=0&&z>=0&&x<60&&z<60;
        public bool Standable(Map map)=>InBounds(map);
        public Pawn GetFirstPawn(Map map)=>null;
    }
    public struct IntVec2{} public struct Rot4{}
    public class CellRect{public IntVec3 Center;public int Radius;public CellRect ExpandedBy(int v)=>new(){Center=Center,Radius=Radius+v};public bool Contains(IntVec3 p)=>Math.Abs(p.x-Center.x)<=Radius&&Math.Abs(p.z-Center.z)<=Radius;}
    public static class GenAdj{public static CellRect OccupiedRect(IntVec3 origin,Rot4 rot,IntVec2 size)=>new(){Center=origin,Radius=0};}
    public class Map{public MapPawns mapPawns=new();}
    public class MapPawns{public List<Pawn> FreeColonists=new();}
    public class PawnKindDef{public string defName;}
    public class ThingDef{public IntVec2 size;}
    public class Thing
    {
        public ThingDef def=new();public bool Spawned,Destroyed;public Map Map;public IntVec3 Position;public Rot4 Rotation;public ThingOwner holdingOwner;public Faction Faction=Faction.OfPlayer;public IThingHolder ParentHolder=>null;public string LabelShort="pawn";public int Ticks;
        public void DeSpawn(){Spawned=false;Map=null;}public void DoTick(){Ticks++;}
    }
    public class ThingWithComps:Thing{}
    public class Pawn:ThingWithComps
    {
        public bool Dead,Downed,InMentalState,ViolentDisabled;
        public RaceProperties RaceProps=new();public CarryTracker carryTracker=new();public Pawn_JobTracker jobs=new();
        public bool WorkTagIsDisabled(WorkTags tag)=>ViolentDisabled;
        public bool CanReach(Thing destination,PathEndMode mode,Danger danger)=>Spawned&&Map==destination.Map;
    }
    public class CarryTracker{public Thing CarriedThing;}
    public class RaceProperties{public bool Humanlike=true;}
    public static class GenSpawn{public static Thing Spawn(Thing p,IntVec3 cell,Map m,Rot4 rot){p.Map=m;p.Spawned=true;p.Position=cell;p.Rotation=rot;return p;}}
    public static class DefDatabase<T> where T:new(){public static T GetNamedSilentFail(string id)=>new();}
    public static class ModsConfig{public static bool Repulsor;public static bool IsActive(string id)=>Repulsor;}
    public static class Log{public static void Warning(string msg){}}
    public class FloatMenuOption{public string Label;public Action action;public FloatMenuOption(string label,Action action){Label=label;this.action=action;}}
    public class FloatMenu{public FloatMenu(List<FloatMenuOption> options){}}
    public class WindowStack{public void Add(FloatMenu m){}}
    public static class Find{public static WindowStack WindowStack=new();}
    public class LookTargets{public LookTargets(Thing t){}}
    public static class Messages{public static void Message(params object[] args){}}
    public enum Danger{Some}
    public enum WorkTags{Violent}
}
namespace RimWorld
{
    public class Faction{public static Faction OfPlayer=new();}
    public static class MessageTypeDefOf{public static object RejectInput=new();}
}
namespace Verse.AI
{
    public enum TargetIndex{A}public enum PathEndMode{Touch}public enum JobCondition{Incompletable}
    public class JobDef{}public class LocalTargetInfo{public Thing Thing;}public class Job{public LocalTargetInfo targetA;public bool playerForced;}
    public static class JobMaker{public static Job MakeJob(JobDef def,Thing parent)=>new(){targetA=new(){Thing=parent}};}
    public class Pawn_JobTracker{public Job curJob;public bool TryTakeOrderedJob(Job j){curJob=j;return true;}}
    public class Toil{}
    public abstract class JobDriver{protected Job job;protected Pawn pawn;public abstract bool TryMakePreToilReservations(bool errorOnFailed);protected abstract IEnumerable<Toil> MakeNewToils();protected void EndJobWith(JobCondition c){} }
    public static class JobDriverExt{public static void FailOn(this JobDriver d,Func<bool> fail){}}
    public static class Toils_Goto{public static Toil GotoThing(TargetIndex a,PathEndMode path)=>new();}
    public static class Toils_General{public static Toil Do(Action a)=>new();}
}
