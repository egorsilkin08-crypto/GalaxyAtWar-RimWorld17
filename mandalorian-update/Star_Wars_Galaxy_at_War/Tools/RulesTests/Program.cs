using System;
using System.Linq;
using System.Collections.Generic;
using SWGalactic;

static class RulesTests
{
    static int checks;
    static void Check(bool condition, string message)
    {
        checks++;
        if (!condition)
            throw new Exception(message);
    }

    static void Main()
    {
        foreach (bool active in new[]{true,false})
        foreach (bool drafted in new[]{true,false})
        foreach (bool geared in new[]{true,false})
        foreach (int now in new[]{0,99,100,101})
            Check(Rules.MandalorianAbilityReady(active,drafted,geared,now,100)==(active&&drafted&&geared&&now>=100),"Mandalorian cooldown and gear gate");
        Check(Enumerable.Range(0,7).Select(Rules.MandalorianRaidCeiling).SequenceEqual(new[]{260,260,420,420,620,620,800}),"Mandalorian raid ceilings");
        Check(Rules.MandalorianBoostCooldown==2400 && Rules.MandalorianPulseCooldown==3000 && Rules.MandalorianPulseStun==180,"Mandalorian timings");
        var roles=Enum.GetValues<TrooperRole>().Where(x=>x!=TrooperRole.None).ToArray();
        Check(roles.Select(Rules.TrooperKind).Distinct().Count()==4 && roles.Select(Rules.TrooperWeapon).Distinct().Count()==4 && roles.Select(Rules.TrooperHelmet).Distinct().Count()==4,"Four role loadouts");
        foreach(var role in roles)
        {
            int cost=Rules.TrooperPrice(role);
            Check(Rules.TrooperKindRole(Rules.TrooperKind(role))==role && Rules.TrooperArmor(role)!=null && Rules.TrooperResearch(role)!=null,"Role configuration");
            foreach(bool home in new[]{true,false})foreach(bool research in new[]{true,false})foreach(int now in new[]{0,99,100})foreach(int silver in new[]{0,cost-1,cost})
                Check(Rules.CanHireTrooper(role,home,research,now,100,silver)==(home&&research&&now>=100&&silver>=cost),"Hire gate");
            foreach(bool active in new[]{true,false})foreach(bool drafted in new[]{true,false})foreach(int now in new[]{0,99,100})
                Check(Rules.CanRally(role,active,drafted,now,100)==(role==TrooperRole.Officer&&active&&drafted&&now>=100),"Officer gate");
        }
        Check(!Rules.CanHireTrooper(TrooperRole.None,true,true,100,0,int.MaxValue),"Invalid role");
        Check(Rules.HeroShip(-1)==null && Rules.HeroShip(9)==null,"Hero index bounds");
        Check(Enumerable.Range(0,9).Select(Rules.HeroShip).Distinct().Count()==6,"Six personal ship types");
        foreach(int i in Enumerable.Range(0,9))
        {
            string ship=Rules.HeroShip(i);int rad=Rules.ShipClearance(ship);int cells=0;
            Check(Rules.ShipTexture(ship)!=null && (rad==2||rad==3),"Hero ship texture and clearance");
            Check(Rules.LandingClear(rad,(x,z)=>{cells++;return true;}) && cells==(2*rad+1)*(2*rad+1),"Checks all landing cells");
            for(int x=-rad;x<=rad;x++)for(int z=-rad;z<=rad;z++){int a=x,b=z;Check(!Rules.LandingClear(rad,(dx,dz)=>dx!=a||dz!=b),"Landing blocked by any occupied cell");}
        }
        Check(!Rules.LandingClear(0,(x,z)=>true)&&!Rules.LandingClear(5,(x,z)=>true)&&!Rules.LandingClear(2,null),"Invalid landing radius");
        Check(Rules.IntroFrameAt(0d) == 0, "First frame");
        Check(Rules.IntroFrameAt(301.5 / 15) == 301, "Last frame is reachable");
        Check(Rules.IntroFrameAt(Rules.IntroDuration) == 301, "Frame index does not exceed assets");
        Check(Rules.IntroFramePath(301) == "SWGAW/Intro/0301", "Last frame path");
        Check(Rules.IntroFrameAt(-1) == 0, "Negative elapsed time");
        for (int practice = 0; practice <= Rules.MaxXP; practice++)
        {
            int lvl = Rules.Level(practice);
            foreach (var ability in Enum.GetValues<AbilityId>())
            {
                Check(Rules.SoulCost(30, practice, ability)==(Rules.IsSoul(ability) && lvl >= 2 ? 27 : 30), "Soul cost gate");
                Check(Rules.SoulCooldown(1000, practice, ability)==(Rules.IsSoul(ability) && lvl >= 3 ? 900 : 1000), "Soul cooldown gate");
                Check(Math.Abs(Rules.SoulDamage(100, practice, ability)-(Rules.IsSoul(ability) && lvl >= 4 ? 115 : 100)) < .001f, "Soul damage gate");
            }
            Check(Rules.SoulStrikeHeal(practice)==(lvl>=5?6:0), "Master siphon gate");
        }
        Check(Rules.SoulPracticeGain(590, 30)==600 && Rules.SoulPracticeGain(10,int.MaxValue)==600,"Practice capped and overflow safe");
        Check(Rules.SoulPracticeFromKills(2,1,2)==8 && Rules.SoulPracticeFromKills(int.MaxValue,int.MaxValue,0)==600,"Kill credit, no slaughter duplication");
        Check(Rules.InitialSoulPractice(true,100)==200 && Rules.InitialSoulPractice(false,100)==0,"Existing soul rank migration");
        Check(Rules.TrialAvailable(PathSide.Light,true,ForceTrialType.Echo) && Rules.TrialAvailable(PathSide.Dark,true,ForceTrialType.Echo) && !Rules.TrialAvailable(PathSide.Dark,false,ForceTrialType.Echo),"Echo for hybrid adepts");
        Check(Rules.CanStudyHolocron(PathSide.Dark,true,true,600,0) && !Rules.CanStudyHolocron(PathSide.Light,true,true,0,0) && !Rules.CanStudyHolocron(PathSide.None,false,false,0,0),"Sith holocron gate");
        Check(Rules.CanAutoMantle(true,true,true,true,false,true,65,35,10,10),"Auto mantle exact reserve");
        Check(!Rules.CanAutoMantle(true,true,true,true,false,true,64,35,10,10) && !Rules.CanAutoMantle(true,true,true,true,true,true,100,35,10,10) && !Rules.CanAutoMantle(true,true,true,true,false,false,100,35,10,10),"Auto mantle energy, no refresh, threat");
        foreach (var side in Enum.GetValues<PathSide>())
        foreach(bool pact in new[]{false,true})
        foreach(int hero in new[]{-1,0,8})
        foreach(var profile in Enum.GetValues<AdeptClass>())
        {
            bool want = profile == AdeptClass.Jedi ? side == PathSide.Light : profile == AdeptClass.Sith ? side == PathSide.Dark :
                profile == AdeptClass.ShadowFiend ? pact : side == PathSide.None && !pact && hero >= 0;
            Check(Rules.HasProfile(profile,side,pact,hero)==want,"class profile gate");
        }
        foreach (var a in Enum.GetValues<AbilityId>())
        {
            Check(Rules.ProfileAbility(AdeptClass.Jedi,a)==((int)a<3),"Jedi ability filter");
            Check(Rules.ProfileAbility(AdeptClass.Sith,a)==((int)a>=3 && (int)a<6),"Sith ability filter");
            Check(Rules.ProfileAbility(AdeptClass.ShadowFiend,a)==((int)a>=6),"Soul ability filter");
            Check(!Rules.ProfileAbility(AdeptClass.Hero,a),"Hero standalone ability");
        }
        Check(Rules.ProfileTrial(AdeptClass.Jedi)==ForceTrialType.Serenity && Rules.ProfileTrial(AdeptClass.Sith)==ForceTrialType.Dominance && Rules.ProfileTrial(AdeptClass.ShadowFiend)==ForceTrialType.Echo,"class trials");
        foreach(var side in Enum.GetValues<PathSide>())
        foreach(int xp in new[]{0,599,600})
        foreach(bool active in new[]{false,true})
        foreach(bool drafted in new[]{false,true})
        foreach(bool meditating in new[]{false,true})
        foreach(int next in new[]{0,11})
        foreach(bool paid in new[]{false,true})
        foreach(int energy in new[]{0,14,15,100})
        foreach(bool serenity in new[]{false,true})
        {
            bool xpReady=xp<600 && next<=10;
            bool expected=active && !drafted && side!=PathSide.None && (xpReady ? meditating || paid || energy>=15 : serenity);
            Check(Rules.TrainingEligible(side,xp,active,drafted,meditating,10,next,paid,energy,serenity)==expected,"training gate");
        }
        var sides = (PathSide[])Enum.GetValues(typeof(PathSide));
        var abilities = (AbilityId[])Enum.GetValues(typeof(AbilityId));
        foreach (var current in sides)
            foreach (var wanted in sides)
                Check(Rules.CanChoose(current, wanted) == (current == PathSide.None && wanted != PathSide.None), "Mutually exclusive paths");
        for (int xp = 0; xp <= 600; xp++)
        {
            int level = Rules.Level(xp);
            int expected = xp >= 600 ? 5 : xp >= 350 ? 4 : xp >= 180 ? 3 : xp >= 80 ? 2 : 1;
            Check(level == expected, "Mastery thresholds");
        }

        for (int souls = 0; souls <= 100; souls++)
        {
            int rank = souls >= 100 ? 4 : souls >= 50 ? 3 : souls >= 20 ? 2 : 1;
            Check(Rules.SoulLevel(souls) == rank, "Soul rank");
            Check(Rules.GainSouls(souls, 1, 0) == Math.Min(souls + 1, 100), "One soul per animal");
            Check(Rules.GainSouls(souls, 0, 1) == Math.Min(souls + 2, 100), "Two souls per humanlike");
            Check(Rules.GainSouls(souls, 1, 0, 1) == Math.Min(souls + 1, 100), "Duplicate slaughter accounting");
            Check(Rules.GainSouls(souls, 0, 0, 1) == Math.Min(souls + 1, 100), "Slaughter counted");
            Check(Rules.GainSouls(souls, -5, -5, -5) == souls, "Negative record delta ignored");
            Check(Rules.GainSouls(souls, int.MaxValue, int.MaxValue, int.MaxValue) == 100, "Overflow-safe saturation");
        }

        Check(Rules.GainSouls(0, 0, 0, 0) == 0, "No phantom souls");
        Check(Rules.GainSouls(99, 0, 1) == 100, "Hard cap");
        Check(Rules.GainSouls(1, int.MaxValue, 0) == 100, "Animal-only overflow saturation");
        foreach (var a in abilities)
            foreach (var side in sides)
                foreach (int xp in new[]
                {
                    0,
                    79,
                    80,
                    179,
                    180,
                    349,
                    350,
                    599,
                    600
                }

                )
                    foreach (bool pact in new[]
                    {
                        false,
                        true
                    }

                    )
                        foreach (int souls in new[]
                        {
                            0,
                            19,
                            20,
                            49,
                            50,
                            99,
                            100
                        }

                        )
                        {
                            bool expected = Rules.IsSoul(a) ? pact && Rules.SoulLevel(souls) >= Rules.NeedRank(a) : side == Rules.RequiredSide(a) && Rules.Level(xp) >= Rules.NeedRank(a);
                            Check(Rules.Qualified(a, side, xp, pact, souls) == expected, "Ability path/rank gate");
                            Check(Rules.CanCast(a, side, xp, pact, souls, Rules.Cost(a), 1000, 1000) == expected, "Exact energy and cooldown boundary");
                            Check(!Rules.CanCast(a, side, xp, pact, souls, Rules.Cost(a) - 1, 1000, 1000), "Insufficient energy");
                            Check(!Rules.CanCast(a, side, xp, pact, souls, 100, 999, 1000), "Unelapsed cooldown");
                        }

        foreach (var side in sides)
            foreach (var a in abilities)
                if (Rules.IsSoul(a))
                    Check(Rules.Qualified(a, side, 600, true, 100), "Soul coexistence with light and dark");
        foreach (var a in abilities)
        {
            Check(Rules.Cost(a) > 0 && Rules.Cost(a) <= 100, "Energy cost range");
            Check(Rules.Cooldown(a) > 0, "Positive timer");
        }

        for (int delay = -5; delay <= 25; delay++)
            foreach (int observed in new[]
            {
                0,
                250,
                60000,
                1234500
            }

            )
            {
                int due = Rules.ReportDue(observed, delay);
                int days = Math.Max(7, Math.Min(14, delay));
                Check(due - observed == days * 60000, "Bounded report delay");
                Check(!Rules.Due(due - 1, due), "Not premature");
                Check(Rules.Due(due, due), "Deliver at deadline");
                Check(Rules.DaysOld(due, observed) == days, "Report snapshot age");
            }

        Check(!Rules.OfferExpired(99, 100) && Rules.OfferExpired(100, 100), "Recruit offer expiry");
        Check(Rules.OfferDuration == 600000, "Ten-day offer");
        foreach (bool enabled in new[] { false, true })
        foreach (var current in sides)
        foreach (var wanted in sides)
        foreach (int now in new[] { 0, 99, 100, 101, 1000 })
        foreach (int deadline in new[] { 0, 100 })
        foreach (int nextSwitch in new[] { 0, 100 })
        {
            bool expected = enabled && (deadline == 0 || now < deadline) && current == PathSide.None && wanted != PathSide.None && now >= nextSwitch;
            Check(Rules.CanAwaken(enabled, now, deadline, current, wanted, nextSwitch) == expected, "Founder choice, one-use gate, deadline and cooldown");
        }
        foreach (bool pact in new[] { false, true })
        foreach (int now in new[] { 0, 99, 100, 101, 1000 })
        foreach (int expiry in new[] { 0, 100, 1000 })
            Check(Rules.CanAcceptGift(now, expiry, pact) == (expiry > now && !pact), "Gift expires and cannot reset an established pact");
        for (int review = 20; review <= 65; review++)
        for (int delay = 7; delay <= 14; delay++)
        {
            int origin = 1000000, observed = Rules.RetrospectiveObserved(origin, review), due = Rules.ReportDue(observed, delay);
            Check(observed - origin == 60000 * Math.Clamp(review, 35, 55), "Retrospective timestamp");
            Check(due - observed >= 7 * 60000 && due - observed <= 14 * 60000, "Retrospective delivery bounds");
            Check(due - origin >= 42 * 60000 && due - origin <= 69 * 60000, "Late discovery total delay");
        }
        for (int n = 0; n <= 120; n++)
        {
            Check(Rules.CanQueueReport(n) == (n < 64), "Queue capacity");
            Check(n - Rules.ArchiveTrimCount(n) == Math.Min(n, 20), "Archive trim");
        }
        for (int i = -100; i <= 100; i++)
        {
            Check(i + Rules.EnvoyGoodwillDelta(i, true) == Math.Max(i, 75), "Peace reaches goodwill 75 or better");
            Check(i + Rules.EnvoyGoodwillDelta(i, false) == -100, "War reaches goodwill -100");
        }
        Check(Rules.AbilityCount == 12 && (int)AbilityId.Eclipse == 9, "Original save slots remain stable; two new abilities append");
        var rng = new Random(271828);
        for (int i = 0; i < 12000; i++)
        {
            int[] stacks = Enumerable.Range(0, rng.Next(0, 20)).Select(_ => rng.Next(0, 150)).ToArray();
            int wanted = rng.Next(-5, 2000);
            var before = (int[])stacks.Clone();
            var plan = Rules.PlanDebit(stacks, wanted);
            bool possible = wanted > 0 && stacks.Sum(x => (long)x) >= wanted;
            Check((plan != null) == possible, "Complete debit plan or rejection");
            Check(stacks.SequenceEqual(before), "No mutation during transaction planning");
            if (plan != null)
            {
                Check(plan.Sum() == wanted, "Exact price");
                Check(plan.Length == stacks.Length && plan.Select((n,j) => n >= 0 && n <= stacks[j]).All(x=>x), "No overdraw");
            }
        }
        Check(Rules.PlanDebit(null,1)==null && Rules.PlanDebit(new[]{-1,10},2)==null, "Invalid stack data rejected");
        Check(Rules.PlanDebit(new[]{int.MaxValue, int.MaxValue},int.MaxValue).Sum(x=>(long)x)==int.MaxValue,"Overflow-safe large debit");
        for(int count=0;count<=32;count++)
        {
            var old=Enumerable.Range(0,count).Select(i=>i%3==0?-i:i*100).ToArray();
            var normalized=Rules.NormalizeCooldowns(old);
            Check(normalized.Count==Rules.AbilityCount,"Cooldown migration size");
            for(int i=0;i<normalized.Count;i++)Check(normalized[i]==(i<count?Math.Max(0,old[i]):0),"Cooldown migration preserves valid slots");
        }
        Check(Rules.NormalizeCooldowns(null).All(x=>x==0),"Missing cooldowns repaired");
        foreach(int ballot in new[]{-3,-2,-1,0,1,2})
        foreach(int tick in new[]{0,99,100,101,600099,600100,600101,int.MaxValue})
            Check(Rules.BallotOpen(ballot,tick,100)==(ballot==-2&&tick>=100&&tick<600100),"Ballot checked at call time");
        for(int bits=0;bits<64;bits++)
        foreach(float distance in new[]{-1f,0f,7f,14f,14.01f,float.NaN,float.PositiveInfinity})
            Check(Rules.MountValid((bits&1)!=0,(bits&2)!=0,(bits&4)!=0,(bits&8)!=0,(bits&16)!=0,(bits&32)!=0,distance)==(bits==63&&distance>=0&&distance<=14),"Mount validity and distance");
        for(int days=0;days<=25;days++)
        {
            Check(Rules.ValidReport(12345,12345+days*Rules.TicksPerDay,"en","ru")== (days>=7 && days<=14),"Saved report delay validity");
            Check(!Rules.ValidReport(0,days*Rules.TicksPerDay,"", "ru"),"Empty report sanitized");
        }
        foreach(bool power in new[]{false,true})
        foreach(int now in new[]{0,999,1000,1001,5000})
            Check(Rules.StationReady(power,now,Rules.StationInterval)==(power&&now>=1000),"Standalone droid power and cadence");
        Check(Rules.StationRole("SW_StationRepair")==DroidRole.Repair&&Rules.StationRole("SW_StationCombat")==DroidRole.Combat&&Rules.StationRole("SW_StationWalker")==DroidRole.Walker&&Rules.StationRole("SW_StationResearch")==DroidRole.Research,"Station role mapping");
        foreach(DroidRole role in Enum.GetValues<DroidRole>())
        {
            Check(Rules.DroidKind(role)=="SW_MobileKind"+role && Rules.DroidModule(role)!=null,"All five mobile roles have module and pawn kind");
            Check(Rules.MobileArmed(role)==(role==DroidRole.Combat||role==DroidRole.Walker),"Only combat roles can attack");
            foreach(int count in new[]{-1,0,1,2,3,4})
            foreach(bool researched in new[]{false,true})
            foreach(bool war in new[]{false,true})
                Check(Rules.DroidDeployAllowed(count,role,researched,war)==(count>=0 && count<3 && researched && (role!=DroidRole.Walker||war)),"Mobile limit and research gate");
        }
        Check(!Rules.DroidDeployAllowed(0,(DroidRole)99,true,true),"Invalid mobile role rejected");
        Check(Rules.MobileRange(DroidRole.Walker)==12 && Rules.MobileDamage(DroidRole.Walker)==14,"Walker retains heavy mobile combat stats");
        Check(Rules.MobileDamage(DroidRole.Research)==0 && Rules.MobileDamage(DroidRole.Repair)==0 && Rules.MobileDamage(DroidRole.Probe)==0,"Unarmed droids do not deal weapon damage");
        var animalPrices = new[] { "Dunehorn","Sandskink","Froststrider","Gravtusk","Snowclaw","Sparkcat","Bantha","Tauntaun","Dewback","Nexu","Rancor","Varactyl" };
        foreach(string animal in animalPrices) Check(Rules.AnimalPrice("SW_Kind"+animal)>0,"Every animal has a valid order price "+animal);
        Check(Rules.AnimalPrice("SW_KindRancor")>=2400 && Rules.AnimalPrice("SW_KindSparkcat")<Rules.AnimalPrice("SW_KindRancor"),"Powerful animal no longer flat-price exploit");
        Check(Rules.AnimalPrice("invalid")==0,"Invalid animal price rejected");
        Check(Rules.ExpeditionPrice==650 && Rules.ExpeditionInterval==5*Rules.TicksPerDay,"Expedition balanced gate");
        foreach(int practice in new[]{0,80,180,350,600})
            Check(Rules.SoulCost(Rules.Cost(AbilityId.SoulRelay),practice,AbilityId.SoulRelay)>=Rules.SoulRelayTransfer,"Relay cannot generate energy through itself");
        Check(Rules.Cost(AbilityId.Command)==25 && Rules.Cost(AbilityId.SoulStrike)==20 && Rules.Cost(AbilityId.Rift)==30,"Adjusted ability costs");
        foreach(int hero in Enumerable.Range(0,9))Check(Rules.HeroCost(hero)>=25 && Rules.HeroCost(hero)<=45,"Hero cost bounded");
        Check(Rules.EclipseTargets==6 && Rules.MentorTargets==3 && Rules.SageTargets==5 && Rules.CouncilTargets==8,"Area support cap");
        Check(Rules.MobileDamage(DroidRole.Combat,true)>Rules.MobileDamage(DroidRole.Combat) && Rules.MobileDamage(DroidRole.Probe,true)==0,"Probe damage support");
        foreach(DroidRole role in Enum.GetValues<DroidRole>())
        {
            Check(Rules.MobileActionInterval(role)>=300 && Rules.MobileActionInterval(role)<=750,"Mobile cadence bounded");
            Check(Rules.StationActionInterval(role)>=500 && Rules.StationActionInterval(role)<=1000,"Station cadence bounded");
        }
        foreach (bool pact in new[] { false, true })
        foreach (bool ascended in new[] { false, true })
        foreach (bool claimed in new[] { false, true })
        foreach (int souls in new[] { 0, 20, 50, 99, 100 })
            Check(Rules.CanClaimSoulLook(pact,souls,ascended,claimed)==(pact&&!claimed&&(!ascended||souls==100)),"Appearance reward one-time gate and 100-soul unlock");
        foreach (PathSide side in new[] { PathSide.None, PathSide.Light, PathSide.Dark })
        foreach (ForceDiscipline discipline in Enum.GetValues(typeof(ForceDiscipline)))
        {
            bool expected = (side == PathSide.Light && (discipline == ForceDiscipline.Guardian || discipline == ForceDiscipline.Consular))
                || (side == PathSide.Dark && (discipline == ForceDiscipline.Marauder || discipline == ForceDiscipline.Inquisitor));
            Check(Rules.DisciplineMatches(side, discipline) == expected, "Discipline is restricted to its matching Force path");
        }
        Check(Rules.DisciplineName(ForceDiscipline.Guardian) == "Страж Света", "Guardian specialization label");
        Check(Rules.DisciplineName(ForceDiscipline.Consular) == "Консул Света", "Consular specialization label");
        Check(Rules.DisciplineName(ForceDiscipline.Marauder) == "Мародёр Тьмы", "Marauder specialization label");
        Check(Rules.DisciplineName(ForceDiscipline.Inquisitor) == "Инквизитор Тьмы", "Inquisitor specialization label");
        Check(Rules.DisciplineCost(25, ForceDiscipline.Consular, AbilityId.Mend) == 20, "Consular Mend cost");
        Check(Rules.DisciplineCost(30, ForceDiscipline.Consular, AbilityId.Ward) == 25, "Consular Ward cost");
        Check(Rules.DisciplineCost(25, ForceDiscipline.Guardian, AbilityId.Mend) == 25, "Other discipline cost unchanged");
        Check(Rules.DisciplineCooldown(2400, ForceDiscipline.Guardian, AbilityId.Ward) == 1920, "Guardian Ward cooldown");
        Check(Rules.DisciplineCooldown(2400, ForceDiscipline.Consular, AbilityId.Ward) == 2400, "Other Ward cooldown unchanged");
        Check(Math.Abs(Rules.DisciplineDamage(100f, ForceDiscipline.Marauder, AbilityId.DarkBolt) - 120f) < .001f, "Marauder damage bonus");
        Check(Math.Abs(Rules.DisciplineDamage(100f, ForceDiscipline.Inquisitor, AbilityId.SoulSeal) - 120f) < .001f, "Inquisitor seal damage bonus");
        Check(Math.Abs(Rules.DisciplineDamage(100f, ForceDiscipline.Marauder, AbilityId.Command) - 100f) < .001f, "Marauder does not buff control ability damage");
        Check(Rules.DisciplineTargets(6, ForceDiscipline.Guardian, AbilityId.Pulse) == 8, "Guardian pulse target cap");
        Check(Rules.DisciplineStunTicks(100, ForceDiscipline.Guardian, AbilityId.Pulse) == 150, "Guardian pulse stun");
        Check(Rules.DisciplineStunTicks(240, ForceDiscipline.Inquisitor, AbilityId.Command) == 360, "Inquisitor command stun");
        Check(Rules.DisciplineExtraStunTicks(ForceDiscipline.Inquisitor, AbilityId.SoulSeal) == 120, "Inquisitor soul seal stun");
        foreach (PathSide side in sides)
        foreach (bool pact in new[] { false, true })
        {
            ForceTrialType expected = side == PathSide.Light ? ForceTrialType.Serenity
                : side == PathSide.Dark ? ForceTrialType.Dominance
                : pact ? ForceTrialType.Echo : ForceTrialType.None;
            Check(Rules.TrialFor(side, pact) == expected, "Force trial follows the active path and pact");
        }
        Check(Rules.TrialTarget(ForceTrialType.Serenity) == Rules.MeditationTrainingTicks, "Serenity trial uses actual meditation time");
        foreach (ForceTrialType type in Enum.GetValues(typeof(ForceTrialType)))
        {
            Check(Rules.TrialTarget(type) > 0, "Trial target is positive");
            Check(!Rules.TrialExpired(type, 99, 100, true), "Completed trial never expires before reward claim");
            Check(Rules.TrialExpired(type, 100, 100, false) == (type != ForceTrialType.None), "Unfinished trial expires at its deadline");
        }
        Check(Rules.TrialCastMatches(ForceTrialType.Dominance, AbilityId.DarkBolt), "Dark bolt advances dominance trial");
        Check(Rules.TrialCastMatches(ForceTrialType.Dominance, AbilityId.SoulSeal), "Soul seal advances dark path trial");
        Check(!Rules.TrialCastMatches(ForceTrialType.Dominance, AbilityId.Mend), "Light ability does not advance dark trial");
        Check(Rules.TrialCastMatches(ForceTrialType.Echo, AbilityId.SoulStrike), "Soul strike advances echo trial");
        Check(!Rules.TrialCastMatches(ForceTrialType.Echo, AbilityId.DarkBolt), "Dark path ability does not advance echo trial");
        Check(Rules.NextComboCount(0, 1000, -1) == 1, "First ability starts a combo");
        Check(Rules.NextComboCount(1, 1500, 1000) == 2, "Second ability inside combo window");
        Check(Rules.NextComboCount(2, 2000, 1500) == 3, "Third ability completes combo");
        Check(Rules.NextComboCount(2, 3301, 1500) == 1, "Combo resets after its time window");
        Check(Rules.NextComboCount(2, 1499, 1500) == 1, "Combo resets if ticks move backwards");
        Check(Rules.ForceComboEnergyRefund == 12 && Rules.ForceComboThreshold == 3, "Combo reward is bounded");
        Console.WriteLine($"PASS: {checks} assertions; path choice, rank gates, soul cap, energy, cooldown, report delays, offer expiry, startup, gifts, archive, diplomatic branches, cooldown migration, resource transactions, save sanitation, mount cleanup, ballots and independent station gating, one-time appearance rewards, specialization balance, Force trials, and combat combo rules. Tests run against exact production Rules.cs.");
    }
}
