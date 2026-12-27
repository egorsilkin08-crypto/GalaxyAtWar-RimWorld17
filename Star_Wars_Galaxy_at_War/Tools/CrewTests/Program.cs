using SWGalactic;
using Verse;
using Verse.AI;
using RimWorld;

static class Tests
{
    static int checks;
    static void Check(bool ok, string description)
    {
        checks++;
        if (!ok) throw new Exception(description);
    }
    static Pawn Colonist(Map map, int x=2) => new Pawn { Map=map, Position=new IntVec3(x,2), Spawned=true };
    static void Main()
    {
        foreach (var kind in new[] { "SW_MobileKindWalker", "SW_MobileKindCombat", "SW_MobileKindHunterRobot", "SW_MobileKindRepair", "SW_MobileKindProbe", null })
        foreach (bool addon in new[] { false, true })
        foreach (bool player in new[] { false, true })
        for (int count = 0; count <= 3; count++)
        for (int ready = 0; ready <= count; ready++)
        {
            bool vehicle=kind=="SW_MobileKindWalker" || addon && kind=="SW_MobileKindCombat";
            bool required=vehicle && player;
            Check(VehicleCrewRules.IsVehicle(kind,addon)==vehicle,"vehicle kind and optional addon");
            Check(VehicleCrewRules.RequiresCrew(vehicle,player)==required,"AI/player split");
            Check(VehicleCrewRules.CanBoard(required,count,true)==(required&&count<2),"seat limit");
            Check(!VehicleCrewRules.CanBoard(required,count,false),"ineligible denied");
            Check(VehicleCrewRules.CanOperate(required,ready)==(!required||ready>0),"driver necessary");
            Check(VehicleCrewRules.ShotInterval(300,required,ready)==(required&&ready==1?480:300),"cadence");
            Check(VehicleCrewRules.CanFold(count)==(count==0),"fold gate");
        }

        var map=new Map();var vehiclePawn=new MobileDroid { Map=map, Position=new IntVec3(2,2), Spawned=true };
        var crew=new CompVehicleCrew { parent=vehiclePawn };vehiclePawn.Crew=crew;
        var first=Colonist(map);var second=Colonist(map);var third=Colonist(map);
        Check(crew.Count==0&&!crew.CanOperate&&!crew.CanFire,"empty walker blocked");
        Check(!crew.Board(Colonist(new Map())),"different map rejected");
        Check(!crew.Board(Colonist(map,20)),"must approach before transfer");
        var hurt=Colonist(map);hurt.Downed=true;
        Check(!crew.Board(hurt),"downed cannot board");
        var carrying=Colonist(map);carrying.carryTracker.CarriedThing=new Thing();
        Check(!crew.Board(carrying),"cannot board while carrying");
        Check(crew.OrderBoard(first)&&first.jobs.curJob.targetA.Thing==vehiclePawn,"native boarding job targeted at vehicle");
        Check(first.Spawned,"order alone does not teleport");
        ThingOwner.FailAdd=true;
        Check(!crew.Board(first)&&first.Spawned&&first.Map==map&&crew.Count==0,"failed transfer rolls back");
        ThingOwner.FailAdd=false;
        Check(crew.Board(first)&&!first.Spawned&&crew.Count==1,"first passenger transferred");
        Check(ReferenceEquals(crew.GetDirectlyHeldThings().First(),first),"original pawn identity");
        Check(crew.CanOperate&&crew.CanFire&&crew.Interval(300)==480,"pilot solo");
        Check(crew.Board(second)&&crew.Count==2&&!second.Spawned,"second aboard");
        Check(crew.Interval(300)==300&&crew.Summary().Contains("Стрелок"),"gunner restores cadence");
        Check(!crew.Board(third)&&third.Spawned,"third denied");
        Check(!crew.Board(first),"duplicate denied");
        first.Downed=true;
        Check(crew.CanOperate&&crew.Interval(300)==480,"second takes over after pilot downed");
        first.Downed=false;first.ViolentDisabled=true;second.ViolentDisabled=true;
        Check(crew.CanOperate&&!crew.CanFire,"pacifists may drive, not fire");
        second.ViolentDisabled=false;
        Check(crew.CanFire&&crew.Interval(300)==300,"dedicated capable gunner");
        var options=new List<FloatMenuOption>();crew.AddOptions(options);
        ThingOwner.BlockNear=true;
        options.First(o=>o.Label.StartsWith("Высадить: ")).action();
        Check(crew.Count==2,"ordinary exit failure retains occupants");
        ThingOwner.BlockNear=false;
        options.First(o=>o.Label.StartsWith("Высадить: ")).action();
        Check(crew.Count==1&&first.Spawned&&second.holdingOwner==crew.GetDirectlyHeldThings(),"individual exit and ownership");
        Check(crew.CanOperate&&crew.Interval(300)==480,"gunner automatic promotion");
        crew.TickCrew();Check(second.Ticks==1,"held pawn ticked");
        second.Downed=true;crew.TickCrew();
        Check(crew.Count==0&&second.Spawned,"no capable pilot triggers evacuation");
        second.Downed=false;
        Check(crew.Board(first)&&crew.Board(second),"reboard after exit");
        ThingOwner.BlockNear=true;
        crew.Evacuate(map,vehiclePawn.Position);
        Check(crew.Count==0&&first.Spawned&&second.Spawned,"emergency direct fallback");
        ThingOwner.BlockNear=false;
        ModsConfig.Repulsor=true;vehiclePawn.kindDef.defName="SW_MobileKindCombat";
        Check(crew.Required&&crew.Board(first),"repulsor accepts crew");
        ModsConfig.Repulsor=false;crew.TickCrew();
        Check(crew.Count==0&&first.Spawned&&crew.CanOperate,"disable skin safely evacuates");
        ModsConfig.Repulsor=true;vehiclePawn.kindDef.defName="SW_MobileKindHunterRobot";
        Check(crew.CanOperate&&!crew.Required&&!crew.Board(first),"IG-11 remains autonomous");
        vehiclePawn.kindDef.defName="SW_MobileKindWalker";vehiclePawn.Faction=new Faction();
        Check(!crew.Required&&crew.CanOperate&&crew.CanFire&&crew.Interval(300)==300,"enemy walker autonomous");
        Console.WriteLine("PASS: "+checks+" crew rule and container-transition assertions in simulated map; actual VehicleCrew.cs linked.");
    }
}
