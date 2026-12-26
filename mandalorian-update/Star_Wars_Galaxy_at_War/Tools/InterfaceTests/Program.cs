// Exercise the real Harmony patches with minimal substitute host objects. No game assets required.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using System.Runtime.CompilerServices;
using SWGalactic;
using Verse;
using Verse.AI;
using UnityEngine;
using RimWorld;

class Test
{
    static int checks;
    static void Check(bool value,string label){ checks++; if(!value)throw new Exception(label); }
    static readonly Gizmo externalCommand=new Gizmo();
    static int externalFactions;
    static void ExternalFactions(){externalFactions++;}
    static void ExternalGizmos(ref IEnumerable<Gizmo> __result){__result=__result.Append(externalCommand);}
    static void ExternalHeight(ref float __result){__result+=12f;}
    static void ExternalQuests(ref Rect __0){__0.height-=31;}
    static void AttachOther(){
        var other=new Harmony("tests.other.colony");
        other.Patch(AccessTools.Method(typeof(Pawn),"GetGizmos"),postfix:new HarmonyMethod(typeof(Test),nameof(ExternalGizmos)));
        other.Patch(AccessTools.Method(typeof(MainTabWindow_Factions),"DoWindowContents"),postfix:new HarmonyMethod(typeof(Test),nameof(ExternalFactions)));
        other.Patch(AccessTools.PropertyGetter(typeof(MainTabWindow_PawnTable),"ExtraBottomSpace"),postfix:new HarmonyMethod(typeof(Test),nameof(ExternalHeight)));
        other.Patch(AccessTools.Method(typeof(MainTabWindow_Quests),"DoWindowContents"),prefix:new HarmonyMethod(typeof(Test),nameof(ExternalQuests)));
    }
    static void Main(string[] args)
    {
        if (args.Contains("layout")) { LayoutProbe.Run(args.SkipWhile(x=>x!="layout").Skip(1).FirstOrDefault()); return; }
        bool before=args.Contains("before");
        if(before)AttachOther();
        RuntimeHelpers.RunClassConstructor(typeof(CombatAbilityGizmos).TypeHandle);

        RuntimeHelpers.RunClassConstructor(typeof(ColonyTabs).TypeHandle);
        var issues=new List<string>();
        var report=Compatibility.Inspect(issues);
        Check(issues.Count==0 && report.Contains("7 / 7") && report.Contains("методов — "+(before?4:0)),report);
        Check(!ModContent.OurFaction(new Faction{defName="SW_Outside"}),"foreign prefix");
        var otherFaction=new Faction();otherFaction.modContentPack.PackageIdPlayerFacing="another.mod";
        Check(!ModContent.OurFaction(otherFaction),"foreign identical name");
        Check(ModContent.OurFaction(new Faction()),"our faction");
        Check(!ModContent.Treatable(new Def{defName="SW_AddUnknown"})," чужое состояние");
        Check(ModContent.Treatable(new Def{defName="SW_TolStarbrew"}),"own condition");
        Check(!ModContent.Animal(new ThingDef{defName="SW_AnimalNotOurs"}),"unrelated animal");
        Check(ModContent.Animal(new ThingDef{defName="SW_AnimalBantha"}) && ModContent.Animal(new ThingDef{defName="SW_AnimalRancor"}),"expanded animals");
        Check(ModContent.Animal(new ThingDef{defName="SW_AnimalSparkcat"}),"our animal");
        Check(!ModContent.Own(new Def{modContentPack=null}),"no owner");
        var g=GalacticGame.Get;
        Check(Powers.Details((int)AbilityId.Mend, new Progress{side=PathSide.Light,discipline=ForceDiscipline.Consular,xp=180}).Contains("расход энергии снижен на 5"),"consular tooltip");
        var s=new Progress{pawn=new Pawn()};
        g.states.Add(s);
        Command_Action[] Commands()=>s.pawn.GetGizmos().Skip(1).OfType<Command_Action>().ToArray();
        Check(s.pawn.GetGizmos().First()==s.pawn.vanilla,"original");
        s.side=PathSide.Light;
        Check(Commands().Length==0,"undrafted");
        s.pawn.Drafted=true;
        foreach(var side in Enum.GetValues<PathSide>())
        foreach(int xp in new[]{0,79,80,179,180,600})
        foreach(int souls in new[]{-1,0,19,20,49,50,99,100})
        foreach(int hero in Enumerable.Range(-1,10))
        {
            s.side=side;s.xp=xp;s.pact=souls>=0;s.souls=Math.Max(0,souls);s.heroIndex=hero;
            int force=side==PathSide.None?0:xp<80?1:xp<180?2:3;
            int pact=souls<0?0:souls<20?2:souls<50?4:souls<100?6:7;
            var list=Commands();
            Check(list.Length==force+pact+(hero<0?0:1),"gates");
            Check(list.All(x=>!x.disabled && x.icon!=null && x.defaultDesc.Contains("Перезарядка")),"descriptions");
            Check(list.Select(x=>x.icon).Distinct().Count()==list.Length,"icons");
            Check(list.Select(x=>x.defaultLabel).Distinct().Count()==list.Length,"labels");
            foreach(var x in list)
            {
                int id=Enumerable.Range(0,Powers.Dance+1).Single(i=>Powers.Title(i)==x.defaultLabel);
                g.used=-1;
                x.action();
                if(Powers.NeedsManualTarget(id))
                {
                    Check(g.used==-1 && Find.Targeter.Active,"manual ability waits for selection");
                    var target=Powers.SelfTarget(id) ? new LocalTargetInfo(s.pawn) : Powers.IsAreaTarget(id)
                        ? new LocalTargetInfo(new IntVec3(3,3))
                        : new LocalTargetInfo(new Pawn{Faction=Powers.FriendlyTarget(id)?Faction.OfPlayer:new Faction(),Position=new IntVec3(3,3)});
                    Check(Find.Targeter.Select(target),"valid manual target");
                }
                Check(g.used==id,"action");
            }
        }
        // Deliberate invalid selections exercise the live gizmo target validation,
        // not an automatic success stub: no cast is allowed before a valid selection.
        var savedSide=s.side;var savedXp=s.xp;
        s.side=PathSide.Light;s.xp=180;
        var mend=Commands().Single(x=>x.defaultLabel==Powers.Title((int)AbilityId.Mend));
        var ally=new Pawn{Position=new IntVec3(3,3)};
        var enemy=new Pawn{Faction=new Faction(),Position=new IntVec3(3,3)};
        g.used=-1;mend.action();
        Check(!Find.Targeter.Select(new LocalTargetInfo(enemy)) && g.used==-1,"reject hostile healing target");
        ally.Downed=true;
        Check(Find.Targeter.Select(new LocalTargetInfo(ally)) && g.used==(int)AbilityId.Mend,"allow downed friendly healing target"); g.used=-1; mend.action();
        ally.Downed=false;ally.Position=new IntVec3(99,99);
        Check(Find.Targeter.Select(new LocalTargetInfo(ally)) && g.used==-1,"reject out-of-range target without cast");
        ally.Position=new IntVec3(3,3);GenSight.clear=false;mend.action();
        Check(Find.Targeter.Select(new LocalTargetInfo(ally)) && g.used==-1,"reject blocked line of sight");
        GenSight.clear=true;mend.action();
        Check(Find.Targeter.Select(new LocalTargetInfo(ally)) && g.used==(int)AbilityId.Mend,"accept valid nearby ally");
        var ward=Commands().Single(x=>x.defaultLabel==Powers.Title((int)AbilityId.Ward));
        g.used=-1;ward.action();
        Check(!Find.Targeter.Active && g.used==(int)AbilityId.Ward,"self-only power casts without targeting");
        g.used=-1;mend.action();Find.Targeter.Cancel();Check(!Find.Targeter.Active && g.used==-1,"cancel without cast");
        g.used=-1;mend.action();s.pawn.Drafted=false;Check(Find.Targeter.Select(new LocalTargetInfo(ally)) && g.used==-1,"undraft during targeting prevents cast");s.pawn.Drafted=true;
        g.used=-1;mend.action();s.energy=0;Check(Find.Targeter.Select(new LocalTargetInfo(ally)) && g.used==-1,"energy changed during targeting prevents cast");s.energy=100;
        s.side=savedSide;s.xp=savedXp;
        s.energy=0;
        Check(Commands().All(x=>x.disabled),"energy");
        s.energy=100;s.cooldowns[3]=910;s.nextSpecial=70;s.nextDance=3010;
        var a=Commands();
        Check(a[0].disabled && a[0].TopRightLabel=="15 с" && a[^2].disabled && a[^1].disabled,"timers");
        GalacticGame.Now=3010;
        Check(Commands().All(x=>!x.disabled),"expiry");
        s.pawn.Drafted=false;g.used=-1;a[1].action();Check(g.used==-1,"stale button");
        if(!before)AttachOther();
        Check(Compatibility.Inspect(issues).Contains("методов — 4") && issues.Count==0,"four shared hooks");
        s.pawn.Drafted=true;
        var coexist=s.pawn.GetGizmos().ToList();
        Check(coexist.Count==13 && coexist.Contains(s.pawn.vanilla) && coexist.Count(x=>x==externalCommand)==1,"combined commands");
        s.pawn.Drafted=false;
        var area=new Rect(0,0,700,520);
        var tab=new MainTabWindow_Factions();
        void Draw()=>tab.DoWindowContents(new Rect(0,0,900,600));
        tab.PreOpen();Draw();Check(tab.n==1 && tab.height==556 && Widgets.groups==0,"vanilla");
        Widgets.invisibleClick=1;Draw();
        Check(tab.n==2 && externalFactions==2 && Widgets.groups==0,"diplomacy preserves both handlers");
        Render("Галактические фракции");
        tab.ScrollToFaction(new Faction());Draw();tab.PreOpen();Draw();
        Check(tab.n==4 && externalFactions==4,"vanilla external scroll/reopen");
        var map=Find.CurrentMap;
        map.FreeColonistsSpawned.Add(s.pawn);
        Find.Selector.SingleSelectedThing=s.pawn;
        Check(Commands().All(x=>!x.defaultLabel.StartsWith("Дроиды")) && Commands().Any(x=>x.defaultLabel.StartsWith("Ситх")),"profile but no droids before research");
        s.xp=180; s.energy=100; s.souls=50;
        Command_Action Button(string prefix)=>Commands().Single(x=>x.defaultLabel.StartsWith(prefix));
        ForceUserWindow OpenProfile(string prefix)
        {
            Button(prefix).action();
            var window=Find.WindowStack.last as ForceUserWindow;
            Check(window!=null,"class profile opens: "+prefix);
            Widgets.labels.Clear(); TooltipHandler.tips.Clear();
            window.DoWindowContents(area);
            Check(Widgets.groups==0 && Widgets.labels.Any(x=>x.Contains("Развитие")),"profile development default");
            return window;
        }
        void Abilities(ForceUserWindow window)
        {
            Widgets.labels.Clear(); TooltipHandler.tips.Clear();
            Widgets.invisibleClick=2; window.DoWindowContents(area);
            Check(Widgets.groups==0,"profile balanced scroll");
        }
        Check(Button("Ситх").defaultLabel.Contains("180/600") && Button("Шадоу Финд").defaultLabel.Contains("50/100"),"live class counters");
        var dark=OpenProfile("Ситх");
        Check(Widgets.labels.Any(x=>x.Contains("Мародёр Тьмы")) && !Widgets.labels.Any(x=>x.Contains("Страж Света")),"dark specialization only");
        Abilities(dark);
        Check(Widgets.labels.Contains(Powers.Title(3)) && !Widgets.labels.Contains(Powers.Title(0)) && !Widgets.labels.Contains(Powers.Title(6)),"sith abilities filtered");
        Check(TooltipHandler.tips.Any(x=>x.Contains(Powers.Title(3)) && x.Contains("Перезарядка") && x.Contains("Открывается")),"actual card guide tooltip");
        var shadow=OpenProfile("Шадоу Финд");
        Check(Widgets.labels.Any(x=>x.Contains("50 / 100")) && Widgets.labels.Any(x=>x.Contains("Авто-мантия")) && !Widgets.labels.Any(x=>x.Contains("Мародёр Тьмы")),"soul tree isolated");
        Abilities(shadow);
        Check(Widgets.labels.Contains(Powers.Title(6)) && Widgets.labels.Contains(Powers.Title(Powers.Dance)) && !Widgets.labels.Contains(Powers.Title(3)),"soul abilities filtered");
        var stale=Button("Ситх"); s.side=PathSide.Light; Find.WindowStack.last=null; stale.action();
        Check(Find.WindowStack.last==null,"stale sith profile cannot open for Jedi");
        var light=OpenProfile("Джедай");
        Check(Widgets.labels.Any(x=>x.Contains("Страж Света")) && !Widgets.labels.Any(x=>x.Contains("Мародёр Тьмы")),"light specialization only");
        Abilities(light);
        Check(Widgets.labels.Contains(Powers.Title(0)) && !Widgets.labels.Contains(Powers.Title(3)) && !Widgets.labels.Contains(Powers.Title(6)),"Jedi abilities filtered");
        Check(!Button("Тренировка").disabled,"quick training enabled"); Button("Тренировка").action();
        Check(s.meditating && Button("Тренировка").defaultLabel.Contains("%"),"quick training starts and shows live progress");
        Check(s.pawn.jobs.curJob.def.defName=="SW_ForceMeditate" && MeditationTrainingUtility.IsActuallyMeditating(s.pawn),"no Royalty fallback is timed job");
        Check(s.pawn.jobs.curDriver is JobDriver_ForceMeditate && s.pawn.jobs.curDriver.Toils().Single().duration>=Rules.MeditationTrainingTicks,"fallback toil duration");
        Check(MeditationUtility.attempts==0,"no vanilla meditation call without DLC");
        s.pawn.jobs.Clear();
        ModsConfig.RoyaltyActive=true; MeditationUtility.focusAvailable=true;
        Check(MeditationTrainingUtility.TryStart(s.pawn) && s.pawn.jobs.curJob.def.defName=="Meditate","use vanilla meditation when available");
        Check(!MeditationTrainingUtility.IsActuallyMeditating(s.pawn),"walking to vanilla focus not counted");
        s.pawn.psychicEntropy.IsCurrentlyMeditating=true;
        Check(MeditationTrainingUtility.IsActuallyMeditating(s.pawn),"real vanilla meditation counts");
        s.pawn.jobs.Clear(); MeditationUtility.focusAvailable=false;
        Check(MeditationTrainingUtility.TryStart(s.pawn) && s.pawn.jobs.curJob.def.defName=="SW_ForceMeditate","no available focus fallback");
        ModsConfig.RoyaltyActive=false;
        s.pawn.jobs.Clear(); s.pawn.Drafted=true;
        Check(Button("Тренировка").disabled,"training disabled drafted"); Button("Тренировка").action();
        Check(!s.meditating,"stale training cannot start during combat");
        s.pawn.Drafted=false;
        s.side=PathSide.None;
        Check(!Commands().Any(x=>x.defaultLabel.StartsWith("Тренировка")) && Commands().Any(x=>x.defaultLabel.StartsWith("Шадоу Финд")),"soul only has no Force meditation");
        s.side=PathSide.Dark; s.souls=100;
        GalacticGame.researched=true;
        var droid=Commands().Single(x=>x.defaultLabel.StartsWith("Дроиды"));
        Check(droid.defaultLabel=="Дроиды 0/3","droid action");
        droid.action();

        void Render(string needle){
            Widgets.labels.Clear();
            var dialog=Find.WindowStack.last as ColonyDialog;
            Check(dialog!=null,"added window");
            dialog.DoWindowContents(area);
            Check(Widgets.groups==0 && Widgets.labels.Any(x=>x.Contains(needle,StringComparison.OrdinalIgnoreCase)),"section "+needle);
        }
        Render("Личные дроиды");
        s.pawn.Drafted=true;
        Check(!Commands().Any(x=>x.defaultLabel.StartsWith("Дроиды")) && Commands().Any(x=>x.defaultLabel.StartsWith("Ситх")),"no logistics in combat, profile remains available");
        var auto = s.pawn.GetGizmos().OfType<Command_Toggle>().Single();
        Check(auto.defaultLabel == "Авто-мантия" && !auto.isActive() && auto.icon != null, "auto mantle available and off");
        auto.toggleAction(); Check(auto.isActive() && s.autoSoulMantle, "auto mantle enabled");
        auto.toggleAction(); Check(!auto.isActive(), "auto mantle disabled");
        s.souls=49;
        Check(!s.pawn.GetGizmos().OfType<Command_Toggle>().Any(), "auto mantle locked below 50 souls");
        s.souls=100; s.pact=false;
        Check(!s.pawn.GetGizmos().OfType<Command_Toggle>().Any(), "auto mantle requires pact");
        s.pact=true;
        var mastered=new Progress{pact=true,souls=100,soulPractice=600};
        var untrained=new Progress{pact=true,souls=100};
        Check(Powers.Cost((int)AbilityId.SoulStrike,mastered)==Powers.Cost((int)AbilityId.SoulStrike,untrained)-3,"mastery gizmo energy");
        Check(Powers.Duration((int)AbilityId.Mantle,mastered)==Powers.Duration((int)AbilityId.Mantle,untrained)*9/10,"mastery gizmo cooldown");
        Check(Powers.Details((int)AbilityId.SoulStrike,mastered).Contains("исцеляет"),"mastery gizmo tooltip");
        s.pawn.Drafted=false;
        Check(!s.pawn.GetGizmos().OfType<Command_Toggle>().Any(),"no auto mantle combat gizmo while undrafted");
        s.pawn.kindDef=new PawnKindDef{defName="SW_TrooperOfficer"};
        s.pawn.Drafted=true;g.used=-1;s.nextTrooperRally=0;
        var rally=Commands().Single(x=>x.defaultLabel=="Боевой приказ");
        Check(!rally.disabled,"officer rally ready");
        rally.action();Check(Find.Targeter.Active && g.used==-1,"officer targets before casting");
        Check(!Find.Targeter.Select(new LocalTargetInfo(new IntVec3(99,99))) && g.used==-1,"officer rejects distant target");
        Check(Find.Targeter.Select(new LocalTargetInfo(s.pawn)) && g.used==22,"officer target delivered");
        s.nextTrooperRally=GalacticGame.Now+60;Check(Commands().Single(x=>x.defaultLabel=="Боевой приказ").disabled,"officer cooldown");
        s.nextTrooperRally=0;s.pawn.kindDef=new PawnKindDef{defName="SW_TrooperLine"};
        Check(!Commands().Any(x=>x.defaultLabel=="Боевой приказ"),"ordinary trooper no officer skill");
        // Actual technology command code; simulate the native targeter, gear and map restrictions.
        s.pawn.kindDef=new PawnKindDef{defName="SW_DinDjarin"};
        var boost=Commands().Single(x=>x.defaultLabel=="Реактивный рывок");
        var pulse=Commands().Single(x=>x.defaultLabel=="Импульсный разряд");
        Check(boost.disabled && pulse.disabled,"technology requires armour");
        s.pawn.apparel.WornApparel.Add(new Apparel{def=new ThingDef{defName="SW_MandalorianBeskarArmor"}});
        boost=Commands().Single(x=>x.defaultLabel=="Реактивный рывок");
        pulse=Commands().Single(x=>x.defaultLabel=="Импульсный разряд");
        Check(!boost.disabled && !pulse.disabled,"Din gains both commands with armour");
        var landing=new IntVec3(5,5);boost.action();
        Check(!Find.Targeter.Select(new LocalTargetInfo(new IntVec3(99,99))),"reject distant boost");
        map.roofed.Add(landing);Check(!Find.Targeter.Select(new LocalTargetInfo(landing)),"reject roofed boost");map.roofed.Clear();
        map.blocked.Add(landing);Check(!Find.Targeter.Select(new LocalTargetInfo(landing)),"reject blocked boost");map.blocked.Clear();
        map.fogged.Add(landing);Check(!Find.Targeter.Select(new LocalTargetInfo(landing)),"reject fog boost");map.fogged.Clear();
        int energyBefore=s.energy;
        Check(Find.Targeter.Select(new LocalTargetInfo(landing)) && s.pawn.Position==landing && s.pawn.teleports==1 &&
            s.nextMandalorianBoost==GalacticGame.Now+Rules.MandalorianBoostCooldown && s.energy==energyBefore,"boost succeeds once, no Force cost");
        Check(Commands().Single(x=>x.defaultLabel=="Реактивный рывок").disabled,"boost cooldown");
        var pulseEnemy=new Pawn{Faction=new Faction(),Position=new IntVec3(6,5)};
        pulse.action();Check(!Find.Targeter.Select(new LocalTargetInfo(new Pawn{Position=new IntVec3(6,5)})),"pulse rejects ally");
        GenSight.clear=false;Check(!Find.Targeter.Select(new LocalTargetInfo(pulseEnemy)),"pulse rejects blocked sight");GenSight.clear=true;
        Check(Find.Targeter.Select(new LocalTargetInfo(pulseEnemy)) && pulseEnemy.stances.stunner.ticks==Rules.MandalorianPulseStun &&
            s.nextMandalorianPulse==GalacticGame.Now+Rules.MandalorianPulseCooldown && s.energy==energyBefore,"pulse delivers stun and cooldown");
        s.nextMandalorianPulse=0;pulse.action();s.pawn.Drafted=false;
        Check(Find.Targeter.Select(new LocalTargetInfo(pulseEnemy)) && s.nextMandalorianPulse==0,"undraft cancels stale pulse");s.pawn.Drafted=true;
        s.pawn.kindDef=new PawnKindDef{defName="SW_MandalorianWarrior_Red"};GalacticGame.researched=false;
        Check(!Commands().Any(x=>x.defaultLabel=="Импульсный разряд"),"regular clan needs research");GalacticGame.researched=true;
        Check(Commands().Any(x=>x.defaultLabel=="Импульсный разряд") && !Commands().Any(x=>x.defaultLabel=="Реактивный рывок"),"ordinary clan only gets pulse");
        s.pawn.apparel.WornApparel.Clear();
        s.pawn.Position=new IntVec3(1,1);
        s.pawn.kindDef=new PawnKindDef{defName="Colonist"};
        s.pawn.Drafted=false; Find.WindowStack.last=null;
        Find.Selector.SingleSelectedThing=null;
        Check(Commands().Length==0,"no duplicate for group selection");
        var animals=new MainTabWindow_Animals();
        Check(animals.ExtraBottomSpace==66 && new MainTabWindow_PawnTable().ExtraBottomSpace==22,"only animals taller");
        Widgets.invisibleClick=1; animals.DoWindowContents(area);
        Check(animals.n==1 && animals.h==520,"animals stays visible");
        Render("Ездовые спутники");
        map.FreeColonistsSpawned.Clear();Render("нет доступных");
        map.FreeColonistsSpawned.Add(s.pawn);
        var q=new MainTabWindow_Quests();
        Widgets.invisibleClick=1;q.DoWindowContents(area);Render("Новых предложений");
        g.offers.Add(new Offer{hero=0,expiry=60000});
        Widgets.invisibleClick=1;q.DoWindowContents(area);Render("Дарт Вейдер");
        s.loyaltyDue=6000;
        Widgets.invisibleClick=2;q.DoWindowContents(area);Render("до решения");
        Widgets.invisibleClick=3;q.DoWindowContents(area);Render("На экспедицию");
        Check(q.n==4 && q.h==445,"quests stays visible");
        var history=new MainTabWindow_History();
        Widgets.invisibleClick=1;history.DoWindowContents(area);Render("Пока нет доставленных");
        g.reportArchive.Add(new Report{ru="Дежурный сообщил о дроидах."});g.deliveredReports=1;
        g.reports.Add(new Report{due=9600});
        Widgets.input="ДРОИД";Render("Дежурный");
        Widgets.input="КРИСТАЛЛ";Render("Совпадений нет");
        Widgets.click="Сбросить";Render("Дежурный");Widgets.input=null;
        Check(history.n==1 && history.h==476,"history stays visible");
        Widgets.click="Галактические задания";q.DoWindowContents(new Rect(0,0,300,450));
        Check(Find.WindowStack.last is FloatMenu,"compact layout");
        GalacticGame.Get=null;
        q.DoWindowContents(area);
        Check(q.h==489 && animals.ExtraBottomSpace==22,"no game");
        Console.WriteLine($"PASS: {checks} checks using real Harmony and simulated pawn, faction and GUI objects.");
    }
}
namespace UnityEngine
{
    public class Texture2D { public string Path; }
    public struct Color{public float r,g,b,a; public Color(float r,float g,float b,float a=1){this.r=r;this.g=g;this.b=b;this.a=a;} public static Color white=new(1,1,1);}
    public struct Vector2{public float x,y;public Vector2(float x,float y){this.x=x;this.y=y;}public static Vector2 zero;}
    public struct Rect
    {
        public float x,y,width,height;
        public Rect(float a,float b,float c,float d){x=a;y=b;width=c;height=d;}
        public float yMin{get=>y;set{height-=value-y;y=value;}}
        public float yMax=>y+height; public float xMax=>x+width;
        public Vector2 center=>new(x+width/2,y+height/2);
        public Rect ContractedBy(float d)=>new(x+d,y+d,width-2*d,height-2*d);
    }
    public enum ScaleMode { ScaleToFit }
    public static class Time { public static float realtimeSinceStartup; }
    public static class GUI{public static Color color=Color.white; public static void DrawTexture(Rect r,Texture2D t,ScaleMode mode=ScaleMode.ScaleToFit){LayoutProbe.Add("image",r,color,t?.Path);} }
    public enum TextAnchor{MiddleLeft,MiddleCenter,UpperLeft}
}
namespace RimWorld
{
    public class SkillDefOf{public static SkillDef Melee=new(),Social=new(),Shooting=new(),Intellectual=new();}
    public class SkillDef{public string LabelCap=>"Навык";}
    public static class MeditationUtility
    {
        public static bool focusAvailable;
        public static int attempts;
        public static Job GetMeditationJob(Pawn pawn,bool forJoy=false){attempts++;return focusAvailable?JobMaker.MakeJob(new JobDef{defName="Meditate"},pawn):null;}
    }
    public class ResearchProjectDef{public string label="исследование";}
    public class MainTabWindow{public int n;public float h;}
    public class MainTabWindow_PawnTable:MainTabWindow
    {
        public virtual float ExtraBottomSpace{[MethodImpl(MethodImplOptions.NoInlining)]get=>10f;}
    }
    public class MainTabWindow_Animals:MainTabWindow_PawnTable
    {
        [MethodImpl(MethodImplOptions.NoInlining)]public void DoWindowContents(Rect r){n++;h=r.height;}
    }
    public class MainTabWindow_Quests:MainTabWindow
    {
        [MethodImpl(MethodImplOptions.NoInlining)]public void DoWindowContents(Rect r){n++;h=r.height;}
    }
    public class MainTabWindow_History:MainTabWindow
    {
        [MethodImpl(MethodImplOptions.NoInlining)]public void DoWindowContents(Rect r){n++;h=r.height;}
    }
    public class MainTabWindow_Factions:MainTabWindow
    {
        public float height;
        [MethodImpl(MethodImplOptions.NoInlining)]public void DoWindowContents(Rect r){n++;height=r.height;}
        [MethodImpl(MethodImplOptions.NoInlining)]public void PreOpen(){}
        [MethodImpl(MethodImplOptions.NoInlining)]public void ScrollToFaction(Faction f){}
    }
    public enum FactionRelationKind{Ally,Hostile,Neutral}
    public class Faction:Def{ public Faction(){defName="SW_FactionDominion";} public Faction def=>this;public string description="описание",label="название",Name="название";public bool defeated=false,IsPlayer=false;public int PlayerGoodwill=0;public static Faction OfPlayer=new();public FactionRelationKind PlayerRelationKind=>FactionRelationKind.Neutral;public bool CanChangeGoodwillFor(Faction f,int x)=>true;}
    public class TexCommand{public static Texture2D Attack=new();}
    public class MessageTypeDefOf{public static object RejectInput=new();}
}
namespace Verse
{
    public class StaticConstructorOnStartup:Attribute{}
    public class Thing
    {
        [MethodImpl(MethodImplOptions.NoInlining)] public virtual void DrawExtraSelectionOverlays(){}
    }
    public struct IntVec3
    {
        public int x,z;
        public IntVec3(int x,int z){this.x=x;this.z=z;}
        public bool IsValid=>x>=0 && z>=0;
        public bool InBounds(Map map)=>map!=null && IsValid && x<100 && z<100;
        public float DistanceTo(IntVec3 p)=>MathF.Sqrt((x-p.x)*(x-p.x)+(z-p.z)*(z-p.z));
        public override bool Equals(object obj)=>obj is IntVec3 p && p.x==x && p.z==z;
        public override int GetHashCode()=>HashCode.Combine(x,z);
        public static bool operator ==(IntVec3 a,IntVec3 b)=>a.Equals(b);
        public static bool operator !=(IntVec3 a,IntVec3 b)=>!a.Equals(b);
        public bool Standable(Map map)=>!map.blocked.Contains(this);
        public bool Fogged(Map map)=>map.fogged.Contains(this);
        public bool Roofed(Map map)=>map.roofed.Contains(this);
        public Thing GetFirstBuilding(Map map)=>map.blocked.Contains(this)?new Thing():null;
        public Pawn GetFirstPawn(Map map){var cell=this;return map.FreeColonistsSpawned.FirstOrDefault(p=>p.Position==cell);}
    }
    public struct LocalTargetInfo
    {
        public Thing Thing;
        public IntVec3 Cell;
        public bool IsValid=>Cell.IsValid;
        public LocalTargetInfo(IntVec3 cell){Thing=null;Cell=cell;}
        public LocalTargetInfo(Pawn pawn){Thing=pawn;Cell=pawn.Position;}
        public static LocalTargetInfo Invalid=>new(new IntVec3(-1,-1));
    }
    public class TargetingParameters
    {
        public bool canTargetPawns,canTargetLocations,canTargetBuildings,canTargetSelf,canTargetAnimals,canTargetHumans,canTargetMechs,canTargetItems,canTargetFires;
        public Thing targetSpecificThing;
        public Func<LocalTargetInfo,bool> validator;
    }
    public class Targeter
    {
        TargetingParameters parameters; Action<LocalTargetInfo> action;
        public bool Active=>action!=null;
        public void BeginTargeting(TargetingParameters p,Action<LocalTargetInfo> callback,Pawn caster=null){parameters=p;action=callback;}
        public bool Select(LocalTargetInfo target)
        {
            if(!Active || !target.IsValid || (target.Thing==null?!parameters.canTargetLocations:!parameters.canTargetPawns) || (parameters.targetSpecificThing!=null && target.Thing!=parameters.targetSpecificThing) || !parameters.validator(target))return false;
            var callback=action;action=null;callback(target);return true;
        }
        public void Cancel()=>action=null;
    }
    public static class GenSight{public static bool clear=true;public static bool LineOfSight(IntVec3 from,IntVec3 to,Map map)=>clear;}
    public static class GenDraw { public static void DrawRadiusRing(IntVec3 position,float radius){} }
    public class Apparel{public ThingDef def=new();}
    public class ApparelTracker{public List<Apparel> WornApparel=new();}
    public class Stunner{public int ticks;public Pawn source;public void StunFor(int duration,Pawn caster){ticks=duration;source=caster;}}
    public class StanceTracker{public Stunner stunner=new();}
    public class Pawn:Thing
    {
        public ApparelTracker apparel=new();
        public StanceTracker stances=new();
        public int teleports;
        public void Notify_Teleported(){teleports++;}
        public bool Drafted,Dead=false,Downed=false,Spawned=true,Destroyed=false,IsFreeColonist=true;
        public Pawn_JobTracker jobs=new();
        public PsychicTracker psychicEntropy=new();
        public string LabelShort="Поселенец";
        public Faction Faction=Faction.OfPlayer;
        public bool HostileTo(Pawn p)=>Faction!=p.Faction;
        public Map Map=>Find.CurrentMap;
        public IntVec3 Position=new(1,1);
        public ThingDef def=new(); public PawnKindDef kindDef;
        public Gizmo vanilla=new Gizmo();
        [MethodImpl(MethodImplOptions.NoInlining)] public virtual IEnumerable<Gizmo> GetGizmos()=>new[]{vanilla};
    }
    public class PsychicTracker{public bool IsCurrentlyMeditating;}
    public class JobDef:Def{}
    public static class ModsConfig{public static bool RoyaltyActive;}
    public class Gizmo{public bool disabled;public void Disable(string t)=>disabled=true;}
    public class Command_Action:Gizmo{public virtual string TopRightLabel=>null;public virtual void GizmoUpdateOnMouseover(){} public bool groupable;public string defaultLabel,defaultDesc;public Texture2D icon;public Action action;}
    public class Command_Toggle:Gizmo{public bool groupable;public string defaultLabel,defaultDesc;public Texture2D icon;public Func<bool> isActive;public Action toggleAction;}
    public class ContentFinder<T> where T:new(){public static T Get(string path,bool warn){var t=new T();if(t is Texture2D tex)tex.Path=path;return t;}}
    public class Messages{public static void Message(params object[] o){}}
    public class LookTargets{public LookTargets(Pawn p){}}
    public static class UI{public static int screenWidth=1200,screenHeight=700;}
    public class FloatMenu{public FloatMenu(List<FloatMenuOption> opts){}}
    public class FloatMenuOption{public FloatMenuOption(string label,Action a){}}
    public class DefDatabase<T> where T:new(){public static List<T> AllDefsListForReading=new(); public static T GetNamedSilentFail(string id){var d=new T();if(d is Def def)def.defName=id;return d;}}
    public class ModContentPack{public string PackageIdPlayerFacing="openai.starwarsgalaxyatwar";}
    public class Def{public string defName;public ModContentPack modContentPack=new();}
    public static class Log{public static void Warning(string msg){Console.WriteLine(msg);}public static void Message(string msg){}}
    public class ThingDef:Def{public string label="вещь";public ThingDef race=>this;public bool packAnimal=true;}
    public class PawnKindDef:ThingDef{public string LabelCap=>label;}
    public abstract class Window{
        public bool doCloseX,doCloseButton,closeOnClickedOutside,absorbInputAroundWindow,forcePause;
        public abstract Vector2 InitialSize{get;} public abstract void DoWindowContents(Rect r);
        public bool Closed; public void Close(){Closed=true;}
    }
    public class Map{public bool IsPlayerHome=true;public Map mapPawns=>this;public List<Pawn> FreeColonistsSpawned=new();public HashSet<IntVec3> blocked=new(),fogged=new(),roofed=new();}
    public class Find
    {
        public static Map CurrentMap=new();
        public static Targeter Targeter=new();
        public static Find FactionManager=new(),WindowStack=new();
        public static Find Selector=new();public Pawn SingleSelectedThing;public object last;public void Add(object x){ last=x; }
        public List<Faction> AllFactionsVisible=new(){new Faction()};
    }
    public static class Widgets
    {
        public static int groups, invisibleClick;
        // Actual current UI uses invisible buttons with separately drawn labels.
        // 1 selects the next button; 2 skips one, then selects the following button.
        public static bool ButtonInvisible(Rect r){LayoutProbe.Add("hit",r,Color.white);return invisibleClick>0 && --invisibleClick==0;}
        public static void DrawHighlightIfMouseover(Rect r){}
        public static string click;
        public static bool ButtonText(Rect r,string s){LayoutProbe.Add("button",r,new Color(.28f,.22f,.12f),s);if(s!=click)return false;click=null;return true;}
        public static void BeginGroup(Rect r)=>groups++;
        public static void EndGroup()=>groups--;
        public static void BeginScrollView(Rect r,ref Vector2 v,Rect a){groups++; LayoutProbe.Begin(r,ref v,a);}
        public static void EndScrollView(){groups--; LayoutProbe.End();}
        public static void DrawBoxSolid(Rect r,Color c){LayoutProbe.Add("box",r,c);}
        public static void DrawLine(Vector2 a,Vector2 b,Color c,float width=1){LayoutProbe.Line(a,b,c,width);}
        public static List<string> labels=new();
        public static string input;
        public static string TextField(Rect r,string value)=>input??value;
        public static void Label(Rect r,string s){labels.Add(s);LayoutProbe.Add("text",r,GUI.color,s,Text.Anchor.ToString());}
    }
    public enum GameFont{Small}
    public static class Text{public static GameFont Font;public static TextAnchor Anchor; public static float CalcHeight(string s,float w)=>LayoutProbe.Enabled?LayoutProbe.Height(s,w):24;}
    public class TooltipHandler{public static List<string> tips=new();public static void TipRegion(Rect r,string s){tips.Add(s);}}
    public class Dialog_MessageBox{public static object CreateConfirmation(string s,Action a)=>new();}
}
namespace SWGalactic
{
    public class Progress
    {
        public Pawn pawn,mount=null;
        public int Droids=0,loyaltyDue=0,researchDroids=0,repairDroids=0,combatDroids=0,walkerDroids=0;
        public int DroidCount(DroidRole role)=>role switch{DroidRole.Research=>researchDroids,DroidRole.Repair=>repairDroids,DroidRole.Combat=>combatDroids,DroidRole.Walker=>walkerDroids,_=>0};
        public List<int> cooldowns=Rules.NormalizeCooldowns(null);
        public bool baseMantleAwarded,baseCrownAwarded,ascMantleAwarded,ascCrownAwarded,trialRewardReady,meditationCostPaid; public bool meditating=>MeditationTrainingUtility.HasMeditationJob(pawn); public int trialProgress,trialDeadline,trialCooldown,meditationTrainingTicks,nextTraining,forceCombo; public ForceTrialType trialType;
        public PathSide side; public ForceDiscipline discipline;public bool pact;public bool autoSoulMantle;public int soulPractice;public int xp,energy=100,souls,heroIndex=-1,nextDance,danceUntil,nextSpecial,nextTrooperRally,nextMandalorianBoost,nextMandalorianPulse;
    }
    public class Offer{public int hero,expiry;}
    public class Report{public int observed=0,due;public string ru;}
    public class GalacticContract{public string factionDef;public int kind,expiry;}
    public class GalacticGame
    {
        public static GalacticGame Get=new();
        public int used=-1;
        public static bool researched;
        public static bool HasResearch(string id)=>researched;
        public List<Offer> offers=new();
        public List<Report> reportArchive=new(),reports=new();
        public List<int> recruited=new();
        public int deliveredReports,explored=0,nextAnimal=0,nextExploration=0,nextContract=0,nextTrooperRecruit=0;
        public GalacticContract activeContract;
        public Faction ContractFaction=>null;
        public string ContractTitle=>"Контракт";
        public string ContractDescription=>"Описание";
        public string ContractCostText=>"Требования";
        public string ContractRewardText=>"Награда";
        public string ContractBlockReason(Map m)=>null;
        public bool CompleteContract(Map m)=>true;
        public bool DeclineContract()=>true;
        public Progress For(Pawn p)=>states.Single(x=>x.pawn==p);
        public bool Deploy(Progress p,DroidRole r)=>true;
        public bool RecoverDroid(Progress p,DroidRole r)=>true;
        public IEnumerable<Pawn> AvailableMounts(Progress p)=>Array.Empty<Pawn>();
        public bool Mount(Progress p,Pawn a)=>true;
        public bool Dismount(Progress p)=>true;
        public bool AcquireAnimal(Pawn p,string name)=>true;
        public bool ReinforceLoyalty(Progress p)=>true;
        public bool Recruit(Offer o, Map m)=>true;
        public bool RecruitTrooper(Map m,TrooperRole role)=>true;
        public bool DinAlreadyJoined=>false;
        public bool RecruitDinDjarin(Map m)=>true;
        public bool RallyTroopers(Pawn officer,LocalTargetInfo target){used=22;return true;}
        public bool Explore(Pawn p)=>true;
        public static int Now=10;
        public bool EnvoyAvailable=>false;
        public int nextDiplomacy=0,envoyUntil=0;
        public List<Progress> states=new();
        public static bool Active(Pawn p)=>p!=null;
        public bool Cast(Progress s,AbilityId a,LocalTargetInfo target){used=(int)a;return true;}
        public bool HeroSpecial(Progress s,LocalTargetInfo target){used=12+s.heroIndex;return true;}
        public bool Dance(Progress s){used=21;return true;}
        public string TrainingBlock(Progress s)=>Rules.TrainingEligible(s.side,s.xp,true,s.pawn.Drafted,s.meditating,Now,s.nextTraining,s.meditationCostPaid,s.energy,s.trialType==ForceTrialType.Serenity&&!s.trialRewardReady&&Now<s.trialDeadline)?null:"Тренировка недоступна";
        public bool StartMeditationTraining(Progress s,bool mentor){if(TrainingBlock(s)!=null)return false;return MeditationTrainingUtility.TryStart(s.pawn);}
        public Progress MeditationMentor(Progress s)=>null;
        public bool StartForceTrial(Progress s,ForceTrialType t){s.trialType=t;return true;}
        public bool AbandonForceTrial(Progress s)=>true;
        public bool ClaimForceTrial(Progress s)=>true;
        public bool ClaimSoulLook(Progress s,bool asc)=>true;
        public bool ChooseDiscipline(Progress s,ForceDiscipline d){s.discipline=d;return true;}
        public bool StudyHolocron(Progress s,bool sith)=>true;
        public string HolocronStudyBlock(Progress s,bool sith)=>null;
        public bool ToggleSoulDefense(Progress s){s.autoSoulMantle=!s.autoSoulMantle;return true;}
        public static int Count(Map m,string id)=>999;
        public bool Diplomacy(Map m,Faction f,bool gift)=>true;
        public bool ResolveEnvoy(Map m,bool offer)=>true;
    }
}

namespace Verse.AI
{
    public enum TargetIndex { A }
    public class Job {public JobDef def; public bool playerForced;}
    public static class JobMaker{public static Job MakeJob(JobDef d,Pawn target)=>new Job{def=d}; public static Job MakeJob(JobDef d,IntVec3 target)=>new Job{def=d};}
    public class Pawn_JobTracker
    {
        public Job curJob;public JobDriver curDriver;
        public bool TryTakeOrderedJob(Job j){curJob=j;curDriver=j.def.defName=="SW_ForceMeditate"?new JobDriver_ForceMeditate():null;return true;}
        public void Clear(){curJob=null;curDriver=null;}
    }
    public abstract class JobDriver
    {
        protected Pawn pawn;
        public abstract bool TryMakePreToilReservations(bool errorOnFailed);
        protected abstract IEnumerable<Toil> MakeNewToils();
        public IEnumerable<Toil> Toils()=>MakeNewToils();
    }
    public class Toil{public int duration;public Toil WithProgressBarToilDelay(TargetIndex t)=>this;}
    public static class Toils_General{public static Toil Wait(int ticks)=>new Toil{duration=ticks};}
    public static class JobDriverExtensions{public static void FailOn(this JobDriver d,Func<bool> predicate){}}
}
