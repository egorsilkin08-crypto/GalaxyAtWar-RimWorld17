using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.Sound;
using Verse.AI;
using UnityEngine;

namespace SWGalactic
{
    public sealed class Progress : IExposable
    {
        public Pawn pawn;
        public PathSide side;
        public ForceDiscipline discipline;
        public int xp;
        public bool pact;
        public bool baseMantleAwarded, baseCrownAwarded, ascMantleAwarded, ascCrownAwarded;
        public int souls;
        public int soulPractice, nextHolocronStudy;
        public bool autoSoulMantle;
        public int energy = 100;
        public int animalKills, humanKills, slaughter, nextTraining, nextSwitch, danceUntil, nextDrone, nextDance;
        public int meditationTrainingTicks;
        public Pawn meditationMentor;
        public bool meditationCostPaid;
        public ForceTrialType trialType;
        public int trialProgress, trialDeadline, trialCooldown;
        public bool trialRewardReady;
        public int lastForceCastTick = -1, forceCombo;
        // These four legacy counters hold pending deployments from older saves.
        public int researchDroids, repairDroids, combatDroids, walkerDroids;
        public List<Pawn> mobileDroids = new List<Pawn>();
        public int heroIndex = -1, loyaltyDue, nextSpecial;
        public int nextTrooperRally;
        public int nextMandalorianBoost, nextMandalorianPulse;
        public Pawn mount;
        public bool assignedMountMaster;
        public bool mentored;
        public List<int> cooldowns = Enumerable.Repeat(0, Rules.AbilityCount).ToList();
        public int PendingDroids(DroidRole role) => role switch
        { DroidRole.Research=>researchDroids, DroidRole.Repair=>repairDroids, DroidRole.Combat=>combatDroids, DroidRole.Walker=>walkerDroids,_=>0 };
        public void ConsumePending(DroidRole role)
        {
            if(PendingDroids(role)<=0)return;
            switch(role){case DroidRole.Research:researchDroids--;break;case DroidRole.Repair:repairDroids--;break;
                case DroidRole.Combat:combatDroids--;break;case DroidRole.Walker:walkerDroids--;break;}
        }
        public IEnumerable<MobileDroid> LiveDroids => (mobileDroids ?? new List<Pawn>()).OfType<MobileDroid>()
            .Where(d=>!d.Destroyed && !d.Dead && d.owner==pawn && d.Faction==Faction.OfPlayer).Distinct();
        public int DroidCount(DroidRole role) => PendingDroids(role)+LiveDroids.Count(d=>d.Role==role);
        public int Droids => researchDroids + repairDroids + combatDroids + walkerDroids + LiveDroids.Count();

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_References.Look(ref mount, "mount");
            Scribe_Values.Look(ref assignedMountMaster, "swAssignedMountMaster");
            Scribe_Values.Look(ref side, "side", PathSide.None);
            Scribe_Values.Look(ref discipline, "swForceDiscipline", ForceDiscipline.None);
            Scribe_Values.Look(ref xp, "xp");
            Scribe_Values.Look(ref pact, "pact");
            Scribe_Values.Look(ref baseMantleAwarded, "swBaseMantleAwarded");
            Scribe_Values.Look(ref baseCrownAwarded, "swBaseCrownAwarded");
            Scribe_Values.Look(ref ascMantleAwarded, "swAscMantleAwarded");
            Scribe_Values.Look(ref ascCrownAwarded, "swAscCrownAwarded");
            Scribe_Values.Look(ref souls, "souls");
            Scribe_Values.Look(ref soulPractice, "swSoulPractice", -1);
            Scribe_Values.Look(ref autoSoulMantle, "swAutoSoulMantle");
            Scribe_Values.Look(ref nextHolocronStudy, "swNextHolocronStudy");
            Scribe_Values.Look(ref energy, "energy", 100);
            Scribe_Values.Look(ref animalKills, "animalKills");
            Scribe_Values.Look(ref humanKills, "humanKills");
            Scribe_Values.Look(ref slaughter, "slaughter");
            Scribe_Values.Look(ref nextTraining, "nextTraining");
            Scribe_Values.Look(ref meditationTrainingTicks, "swMeditationTrainingTicks");
            Scribe_References.Look(ref meditationMentor, "swMeditationMentor");
            Scribe_Values.Look(ref meditationCostPaid, "swMeditationCostPaid");
            Scribe_Values.Look(ref trialType, "swForceTrialType", ForceTrialType.None);
            Scribe_Values.Look(ref trialProgress, "swForceTrialProgress");
            Scribe_Values.Look(ref trialDeadline, "swForceTrialDeadline");
            Scribe_Values.Look(ref trialCooldown, "swForceTrialCooldown");
            Scribe_Values.Look(ref trialRewardReady, "swForceTrialRewardReady");
            Scribe_Values.Look(ref lastForceCastTick, "swLastForceCastTick", -1);
            Scribe_Values.Look(ref forceCombo, "swForceCombo");
            Scribe_Values.Look(ref nextSwitch, "nextSwitch");
            Scribe_Values.Look(ref danceUntil, "danceUntil");
            Scribe_Values.Look(ref nextDance, "nextDance");
            Scribe_Values.Look(ref nextDrone, "nextDrone");
            Scribe_Values.Look(ref researchDroids, "researchDroids");
            Scribe_Values.Look(ref repairDroids, "repairDroids");
            Scribe_Values.Look(ref combatDroids, "combatDroids");
            Scribe_Values.Look(ref walkerDroids, "walkerDroids");
            Scribe_Collections.Look(ref mobileDroids, "swMobileDroids", LookMode.Reference);
            Scribe_Values.Look(ref heroIndex, "heroIndex", -1);
            Scribe_Values.Look(ref loyaltyDue, "loyaltyDue");
            Scribe_Values.Look(ref nextSpecial, "nextSpecial");
            Scribe_Values.Look(ref nextTrooperRally, "swNextTrooperRally", 0);
            Scribe_Values.Look(ref nextMandalorianBoost, "swNextMandalorianBoost", 0);
            Scribe_Values.Look(ref nextMandalorianPulse, "swNextMandalorianPulse", 0);
            Scribe_Values.Look(ref mentored, "mentored");
            Scribe_Collections.Look(ref cooldowns, "cooldowns", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                xp = Rules.Clamp(xp, 0, Rules.MaxXP);
                souls = Rules.Clamp(souls, 0, Rules.MaxSouls);
                soulPractice = !pact ? 0 : soulPractice < 0 ? Rules.InitialSoulPractice(pact, souls) : Rules.Clamp(soulPractice, 0, Rules.MaxXP);
                if (!pact) autoSoulMantle = false;
                nextHolocronStudy = Math.Max(0, nextHolocronStudy);
                nextTrooperRally = Math.Max(0, nextTrooperRally);
                nextMandalorianBoost = Math.Max(0, nextMandalorianBoost);
                nextMandalorianPulse = Math.Max(0, nextMandalorianPulse);
                energy = Rules.Clamp(energy, 0, 100);
                meditationTrainingTicks = Rules.Clamp(meditationTrainingTicks, 0, Rules.MeditationTrainingTicks);
                if (!Enum.IsDefined(typeof(ForceTrialType), trialType))
                    trialType = ForceTrialType.None;
                trialProgress = Rules.Clamp(trialProgress, 0, Rules.TrialTarget(trialType));
                trialDeadline = Math.Max(0, trialDeadline);
                trialCooldown = Math.Max(0, trialCooldown);
                if (trialType == ForceTrialType.None)
                {
                    trialProgress = 0;
                    trialDeadline = 0;
                    trialRewardReady = false;
                }
                else if (trialRewardReady)
                    trialProgress = Rules.TrialTarget(trialType);
                else if (trialDeadline <= 0)
                {
                    trialType = ForceTrialType.None;
                    trialProgress = 0;
                }
                lastForceCastTick = Math.Max(-1, lastForceCastTick);
                forceCombo = Rules.Clamp(forceCombo, 0, Rules.ForceComboThreshold - 1);
                if (!Enum.IsDefined(typeof(PathSide), side))
                    side = PathSide.None;
                if (!Enum.IsDefined(typeof(ForceDiscipline), discipline) || !Rules.DisciplineMatches(side, discipline))
                    discipline = ForceDiscipline.None;
                researchDroids = Rules.Clamp(researchDroids, 0, 3);
                repairDroids = Rules.Clamp(repairDroids, 0, 3 - researchDroids);
                combatDroids = Rules.Clamp(combatDroids, 0, 3 - researchDroids - repairDroids);
                walkerDroids = Rules.Clamp(walkerDroids, 0, 3 - researchDroids - repairDroids - combatDroids);
                mobileDroids ??= new List<Pawn>();
                cooldowns = Rules.NormalizeCooldowns(cooldowns);
                heroIndex = heroIndex < 0 || heroIndex >= Heroes.All.Length ? -1 : heroIndex;
                if (!pact) souls = 0;
                if (side == PathSide.None)
                {
                    xp = 0;
                    meditationTrainingTicks = 0;
                    meditationMentor = null;
                    meditationCostPaid = false;
                }
                if (meditationMentor == pawn || (meditationMentor != null && (meditationMentor.Destroyed || meditationMentor.Dead)))
                    meditationMentor = null;
            }
        }
    }

    public sealed class DelayedReport : IExposable
    {
        public int observed, due;
        public string ru, en;
        public void ExposeData()
        {
            Scribe_Values.Look(ref observed, "observed");
            Scribe_Values.Look(ref due, "due");
            Scribe_Values.Look(ref ru, "ru");
            Scribe_Values.Look(ref en, "en");
        }
    }

    public sealed class RecruitOffer : IExposable
    {
        public int hero, expiry;
        public void ExposeData()
        {
            Scribe_Values.Look(ref hero, "hero");
            Scribe_Values.Look(ref expiry, "expiry");
        }
    }

    public sealed partial class GalacticGame : GameComponent
    {
        public List<Progress> states = new List<Progress>();
        public List<DelayedReport> reports = new List<DelayedReport>();
        public List<RecruitOffer> offers = new List<RecruitOffer>();
        public List<int> recruited = new List<int>();
        public int nextReport, nextOffer, nextSupply, nextCouncil, nextExploration;
        // Throttle Estonian Intelligence letters to one delivery every 14 in-game days.
        public int nextIntelligenceMessage;
        public int vote = -1;
        public int lastCouncil;
        public int explored;
        public int nextDiplomacy;
        public int nextAnimal, nextLoyalty;
        public int nextTrooperRecruit;
        public bool dinDjarinRecruited;
        public int councilVotes;
        public int nextFestival;
        public GalacticGame(Game game)
        {
        }

        public static GalacticGame Get => Current.Game?.GetComponent<GalacticGame>();
        public static int Now => Find.TickManager.TicksGame;

        public static string T(string en, string ru) => Words.T(en, ru);
        public override void ExposeData()
        {
            ExposeCampaign();
            Scribe_Collections.Look(ref states, "swStates", LookMode.Deep);
            Scribe_Collections.Look(ref reports, "swReports", LookMode.Deep);
            Scribe_Collections.Look(ref offers, "swOffers", LookMode.Deep);
            Scribe_Collections.Look(ref recruited, "swRecruited", LookMode.Value);
            Scribe_Values.Look(ref nextReport, "nextReport");
            Scribe_Values.Look(ref nextIntelligenceMessage, "swNextIntelligenceMessage");
            Scribe_Values.Look(ref nextOffer, "nextOffer");
            Scribe_Values.Look(ref nextSupply, "nextSupply");
            Scribe_Values.Look(ref nextCouncil, "nextCouncil");
            Scribe_Values.Look(ref vote, "vote", -1);
            Scribe_Values.Look(ref lastCouncil, "lastCouncil");
            Scribe_Values.Look(ref nextExploration, "nextExploration");
            Scribe_Values.Look(ref explored, "explored");
            Scribe_Values.Look(ref nextDiplomacy, "nextDiplomacy");
            Scribe_Values.Look(ref nextAnimal, "nextAnimal");
            Scribe_Values.Look(ref nextLoyalty, "nextLoyalty");
            Scribe_Values.Look(ref nextTrooperRecruit, "swNextTrooperRecruit", 0);
            Scribe_Values.Look(ref dinDjarinRecruited, "swDinDjarinRecruited", false);
            Scribe_Values.Look(ref councilVotes, "councilVotes");
            Scribe_Values.Look(ref nextFestival, "nextFestival");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                states = states ?? new List<Progress>();
                reports = reports ?? new List<DelayedReport>();
                offers = offers ?? new List<RecruitOffer>();
                recruited = recruited ?? new List<int>();
                states.RemoveAll(x => x == null || x.pawn == null);
                states = states.GroupBy(x => x.pawn).Select(g => g.First()).ToList();
                nextTrooperRecruit = Math.Max(0, nextTrooperRecruit);
                recruited = recruited.Where(x => x >= 0 && x < Heroes.All.Length).Distinct().ToList();
                reports = reports.Where(x => x != null && Rules.ValidReport(x.observed, x.due, x.en, x.ru)).OrderBy(x => x.due).Take(Rules.PendingLimit).ToList();
                offers = offers.Where(x => x != null && x.hero >= 0 && x.hero < Heroes.All.Length && !recruited.Contains(x.hero)).GroupBy(x => x.hero).Select(g => g.OrderByDescending(x => x.expiry).First()).ToList();
                if (vote < -2 || vote > 1) vote = -1;
            }
        }

        public override void StartedNewGame()
        {
            Initialize();
            OpenNewCampaign();
        }

        public override void LoadedGame()
        {
            Initialize();
        }

        private void Initialize()
        {
            int now = Now;
            if (nextReport <= 0)
                nextReport = now + 3 * Rules.TicksPerDay;
            // Old saves have no throttle timestamp; allow one pending report immediately.
            if (nextIntelligenceMessage <= 0)
                nextIntelligenceMessage = now;
            if (nextOffer <= 0)
                nextOffer = now + 5 * Rules.TicksPerDay;
            if (nextSupply <= 0)
                nextSupply = now + 9 * Rules.TicksPerDay;
            if (nextCouncil <= 0)
                nextCouncil = now + 18 * Rules.TicksPerDay;
            if (nextFestival <= 0)
                nextFestival = now + 60 * Rules.TicksPerDay;
            if (nextLoyalty <= 0)
                nextLoyalty = now + 20 * Rules.TicksPerDay;
            if (nextContract <= 0)
                nextContract = now + 22 * Rules.TicksPerDay;
        }

        public IEnumerable<Pawn> Colonists()
        {
            return Find.Maps.SelectMany(x => x.mapPawns.FreeColonists).Where(p => p != null && !p.Dead && p.Faction == Faction.OfPlayer).Distinct();
        }

        public Progress For(Pawn p)
        {
            var s = states.FirstOrDefault(x => x.pawn == p);
            if (s != null)
                return s;
            s = new Progress
            {
                pawn = p
            };
            Baseline(s);
            states.Add(s);
            return s;
        }

        private static void Baseline(Progress s)
        {
            var r = s.pawn.records;
            if (r == null)
                return;
            s.animalKills = r.GetAsInt(RecordDefOf.KillsAnimals);
            s.humanKills = r.GetAsInt(RecordDefOf.KillsHumanlikes);
            s.slaughter = r.GetAsInt(RecordDefOf.AnimalsSlaughtered);
        }

        private static void UpdateKills(Progress s)
        {
            var r = s.pawn.records;
            if (r == null)
                return;
            int a = r.GetAsInt(RecordDefOf.KillsAnimals), h = r.GetAsInt(RecordDefOf.KillsHumanlikes), b = r.GetAsInt(RecordDefOf.AnimalsSlaughtered);
            if (s.pact && s.pawn.Faction == Faction.OfPlayer)
            {
                int da = a - s.animalKills, dh = h - s.humanKills, db = b - s.slaughter;
                s.souls = Rules.GainSouls(s.souls, da, dh, db);
                AddSoulPractice(s, Rules.SoulPracticeFromKills(da, dh, db));
            }
            s.animalKills = a;
            s.humanKills = h;
            s.slaughter = b;
        }

        public static bool HasResearch(string id)
        {
            var d = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(id);
            return d != null && d.IsFinished;
        }

        public static bool Active(Pawn p) => p != null && !p.Destroyed && !p.Dead && !p.Downed && p.Spawned && p.Faction == Faction.OfPlayer && !p.InMentalState && p.IsFreeColonist && p.health != null;
        public static void Notice(string msg, Pawn p = null)
        {
            Messages.Message(msg, p == null ? LookTargets.Invalid : new LookTargets(p), MessageTypeDefOf.NeutralEvent, false);
        }

        public static void Letter(string title, string body, Map map = null)
        {
            Find.LetterStack.ReceiveLetter(title, body, LetterDefOf.NeutralEvent, map == null ? LookTargets.Invalid : new LookTargets(map.Center, map));
        }

        // Use the actual delivery cell for letters that point to a spawned shipment.
        public static void LetterAt(string title, string body, IntVec3 cell, Map map)
        {
            Find.LetterStack.ReceiveLetter(title, body, LetterDefOf.NeutralEvent, map == null ? LookTargets.Invalid : new LookTargets(cell, map));
        }

        // Spending uses unreserved, visible, permitted stacks in the player's storage only.
        private static bool EligibleStack(Thing t, Map map) => t != null && t.Spawned && t.Map == map && !t.Destroyed && t.stackCount > 0 && !t.IsForbidden(Faction.OfPlayer) && (t.Faction == null || t.Faction == Faction.OfPlayer) && !t.Position.Fogged(map) && StoreUtility.IsInAnyStorage(t) && !map.reservationManager.IsReserved(t);
        private static List<Thing> PaymentStacks(Map map, string id)
        {
            var d = string.IsNullOrEmpty(id) ? null : DefDatabase<ThingDef>.GetNamedSilentFail(id);
            if (d == null || map == null || !map.IsPlayerHome) return new List<Thing>();
            return map.listerThings.ThingsOfDef(d).Where(x => EligibleStack(x, map)).OrderBy(x => x.stackCount).ThenBy(x => x.thingIDNumber).ToList();
        }
        public static int Count(Map map, string id)
        {
            long total = PaymentStacks(map, id).Sum(x => (long)x.stackCount);
            return (int)Math.Min(int.MaxValue, total);
        }
        public static bool Consume(Map map, Dictionary<string, int> costs)
        {
            if (map == null || !map.IsPlayerHome || costs == null || costs.Count == 0) return false;
            var changes = new List<KeyValuePair<Thing,int>>();
            foreach (var c in costs)
            {
                var items = PaymentStacks(map, c.Key);
                var plan = Rules.PlanDebit(items.Select(t => t.stackCount).ToArray(), c.Value);
                if (plan == null) return false;
                for (int i=0;i<plan.Length;i++) if (plan[i]>0) changes.Add(new KeyValuePair<Thing,int>(items[i], plan[i]));
            }
            if (changes.Any(x => !EligibleStack(x.Key,map) || x.Key.stackCount < x.Value)) return false;
            foreach (var x in changes)
            {
                if (x.Key.stackCount == x.Value) x.Key.Destroy(DestroyMode.Vanish);
                else x.Key.SplitOff(x.Value).Destroy(DestroyMode.Vanish);
            }
            return true;
        }

        public static bool Pay(Map map, string id, int count) => Consume(map, new Dictionary<string, int> { { id, count } });
        public bool Choose(Progress s, PathSide side)
        {
            if (s == null || !Active(s.pawn) || !HasResearch("SW_ForceStudies") || !Rules.CanChoose(s.side, side) || Now < s.nextSwitch)
                return false;
            if (!Pay(s.pawn.Map, "SW_Holocron", 1))
                return false;
            SetPath(s, side);
            Notice(T("The path has been chosen.", "Путь Силы выбран."), s.pawn);
            return true;
        }

        public bool ChooseDiscipline(Progress s, ForceDiscipline discipline)
        {
            if (s == null || !Active(s.pawn) || s.pawn.Drafted || s.discipline != ForceDiscipline.None
                || Rules.Level(s.xp) < 3 || !Rules.DisciplineMatches(s.side, discipline))
                return false;

            s.discipline = discipline;
            string name = Rules.DisciplineName(discipline);
            Notice(s.pawn.LabelShort + " выбрал специализацию «" + name + "».", s.pawn);
            QueueReport(Now,
                s.pawn.LabelShort + " has adopted the " + name + " discipline.",
                s.pawn.LabelShort + " выбрал специализацию «" + name + "».");
            return true;
        }

        public bool Renounce(Progress s)
        {
            if (s == null || !Active(s.pawn) || s.side == PathSide.None || Now < s.nextSwitch)
                return false;
            s.side = PathSide.None;
            s.discipline = ForceDiscipline.None;
            s.xp = 0;
            s.meditationTrainingTicks = 0;
            s.meditationMentor = null;
            s.meditationCostPaid = false;
            s.trialType = ForceTrialType.None;
            s.trialProgress = 0;
            s.trialDeadline = 0;
            s.trialRewardReady = false;
            s.forceCombo = 0;
            s.lastForceCastTick = -1;
            s.nextTraining = 0;
            s.nextSwitch = Now + 3 * Rules.TicksPerDay;
            return true;
        }

        public bool Pact(Progress s)
        {
            if (s == null || !Active(s.pawn) || s.pact || !HasResearch("SW_SoulStudies") || !Pay(s.pawn.Map, "SW_SoulPrism", 1))
                return false;
            BeginPact(s);
            Notice(T("The soul pact is sealed.", "Договор Пустоты заключён."), s.pawn);
            return true;
        }

        public Progress MeditationMentor(Progress s)
        {
            if (s == null || s.pawn == null || s.pawn.Map == null || s.side == PathSide.None)
                return null;

            return states.FirstOrDefault(x =>
                x != s
                && x.side == s.side
                && Active(x.pawn)
                && !x.pawn.Drafted
                && x.pawn.Map == s.pawn.Map
                && x.pawn.Position.DistanceTo(s.pawn.Position) <= Rules.MeditationMentorRadius
                && Rules.Level(x.xp) >= 3);
        }

        private static bool SerenityTraining(Progress s) => s.trialType == ForceTrialType.Serenity && !s.trialRewardReady && Now < s.trialDeadline;

        public string TrainingBlock(Progress s)
        {
            if (s == null || !Active(s.pawn)) return "Персонаж недоступен.";
            if (s.side == PathSide.None) return "Сначала выберите путь Силы.";
            if (s.pawn.Drafted) return "Снимите режим «К бою».";
            if (SerenityTraining(s) && (s.xp >= Rules.MaxXP || Now < s.nextTraining)) return null;
            if (s.xp >= Rules.MaxXP) return "Достигнут максимум опыта.";
            if (Now < s.nextTraining) return "Следующая тренировка через " + Powers.Time(s.nextTraining - Now);
            if (!MeditationTrainingUtility.HasMeditationJob(s.pawn) && !s.meditationCostPaid && s.energy < Rules.MeditationTrainingEnergyCost)
                return "Нужно 15 энергии.";
            return null;
        }

        public bool StartMeditationTraining(Progress s, bool withMentor)
        {
            if (s == null || !Rules.TrainingEligible(s.side, s.xp, Active(s.pawn),
                s.pawn?.Drafted == true, MeditationTrainingUtility.HasMeditationJob(s.pawn), Now, s.nextTraining,
                s.meditationCostPaid, s.energy, SerenityTraining(s)))
                return false;

            Progress mentor = withMentor ? MeditationMentor(s) : null;
            if (withMentor && mentor == null) return false;
            bool xpTraining = s.xp < Rules.MaxXP && Now >= s.nextTraining;
            bool canPay = s.meditationCostPaid || s.energy >= Rules.MeditationTrainingEnergyCost;
            if (!MeditationTrainingUtility.HasMeditationJob(s.pawn))
            {
                if (!MeditationTrainingUtility.TryStart(s.pawn)) return false;
                // Trial-only practice can continue even when the daily XP reward is unavailable.
                if (xpTraining && canPay && !s.meditationCostPaid)
                {
                    s.energy -= Rules.MeditationTrainingEnergyCost;
                    s.meditationCostPaid = true;
                }
            }
            s.meditationMentor = mentor == null ? null : mentor.pawn;
            return true;
        }

        public bool StartForceTrial(Progress s)
        {
            return s != null && StartForceTrial(s, Rules.TrialFor(s.side, s.pact));
        }

        public bool StartForceTrial(Progress s, ForceTrialType type)
        {
            if (s == null || !Active(s.pawn) || s.pawn.Drafted || s.trialType != ForceTrialType.None
                || Now < s.trialCooldown)
                return false;

            if (!Rules.TrialAvailable(s.side, s.pact, type))
                return false;

            s.trialType = type;
            s.trialProgress = 0;
            s.trialDeadline = Now + Rules.ForceTrialDuration;
            s.trialCooldown = Now + Rules.ForceTrialCooldown;
            s.trialRewardReady = false;
            Notice("Начато испытание: «" + Rules.TrialName(type) + "».", s.pawn);
            return true;
        }

        public bool AbandonForceTrial(Progress s)
        {
            if (s == null || s.trialType == ForceTrialType.None || s.trialRewardReady)
                return false;
            s.trialType = ForceTrialType.None;
            s.trialProgress = 0;
            s.trialDeadline = 0;
            Notice("Испытание отменено. Повторная попытка будет доступна после окончания ожидания.", s.pawn);
            return true;
        }

        public bool ClaimForceTrial(Progress s)
        {
            if (s == null || !Active(s.pawn) || !s.trialRewardReady || s.trialType == ForceTrialType.None)
                return false;

            ForceTrialType completed = s.trialType;
            int oldLevel = Rules.Level(s.xp);
            if (completed == ForceTrialType.Echo)
            {
                s.souls = Rules.Clamp(s.souls + 8, 0, Rules.MaxSouls);
                AddSoulPractice(s, Rules.SoulPracticePerTrial);
                SyncSoulRank(s);
            }
            else
                s.xp = Rules.Clamp(s.xp + 45, 0, Rules.MaxXP);

            s.energy = Math.Min(Rules.MaxEnergy, s.energy + 25);
            s.trialType = ForceTrialType.None;
            s.trialProgress = 0;
            s.trialDeadline = 0;
            s.trialRewardReady = false;
            Notice("Испытание завершено: +25 энергии Силы" + (completed == ForceTrialType.Echo ? " и +8 душ, +30 опыта ветки душ." : " и +45 опыта мастерства."), s.pawn);
            if (completed != ForceTrialType.Echo && Rules.Level(s.xp) > oldLevel)
                Notice("Уровень мастерства Силы повышен до " + Rules.Level(s.xp) + ".", s.pawn);
            return true;
        }

        private void AdvanceForceTrial(Progress s, int amount)
        {
            if (s == null || s.trialType == ForceTrialType.None || s.trialRewardReady
                || s.trialDeadline <= 0 || Now >= s.trialDeadline || amount <= 0)
                return;

            int target = Rules.TrialTarget(s.trialType);
            s.trialProgress = Math.Min(target, s.trialProgress + amount);
            if (s.trialProgress >= target)
            {
                s.trialProgress = target;
                s.trialRewardReady = true;
                Notice("Испытание «" + Rules.TrialName(s.trialType) + "» завершено. Заберите награду в личном окне адепта.", s.pawn);
            }
        }

        private void ForceTrialTick(Progress s, int now)
        {
            if (!Rules.TrialExpired(s.trialType, now, s.trialDeadline, s.trialRewardReady))
                return;
            string name = Rules.TrialName(s.trialType);
            s.trialType = ForceTrialType.None;
            s.trialProgress = 0;
            s.trialDeadline = 0;
            s.trialRewardReady = false;
            Notice("Срок испытания «" + name + "» истёк.", s.pawn);
        }

        private void MeditationTrainingTick(Progress s, int now)
        {
            bool actuallyMeditating = Active(s.pawn) && !s.pawn.Drafted
                && MeditationTrainingUtility.IsActuallyMeditating(s.pawn);
            if (actuallyMeditating && s.trialType == ForceTrialType.Serenity)
                AdvanceForceTrial(s, 250);

            if (s.side == PathSide.None || s.xp >= Rules.MaxXP)
            {
                s.meditationTrainingTicks = 0;
                s.meditationMentor = null;
                s.meditationCostPaid = false;
                return;
            }

            if (!actuallyMeditating || now < s.nextTraining)
                return;

            s.meditationTrainingTicks = Math.Min(
                Rules.MeditationTrainingTicks,
                s.meditationTrainingTicks + 250);

            // One in-game hour of actual meditation; the daily reward cooldown is preserved.
            if (s.meditationTrainingTicks < Rules.MeditationTrainingTicks || now < s.nextTraining)
                return;

            bool mentorValid = s.meditationMentor != null
                && states.Any(x =>
                    x.pawn == s.meditationMentor
                    && x.side == s.side
                    && Active(x.pawn)
                    && !x.pawn.Drafted
                    && x.pawn.Map == s.pawn.Map
                    && x.pawn.Position.DistanceTo(s.pawn.Position) <= Rules.MeditationMentorRadius
                    && Rules.Level(x.xp) >= 3);

            int gain = mentorValid ? Rules.MeditationTrainingMentorXP : Rules.MeditationTrainingSelfXP;
            int actualGain = Math.Min(gain, Rules.MaxXP - s.xp);
            int oldLevel = Rules.Level(s.xp);
            s.xp = Rules.Clamp(s.xp + actualGain, 0, Rules.MaxXP);
            s.nextTraining = now + Rules.TicksPerDay;
            s.meditationTrainingTicks = 0;
            s.meditationMentor = null;
            s.meditationCostPaid = false;

            Notice("Медитация завершена: +" + actualGain + " опыта Силы.", s.pawn);
            if (Rules.Level(s.xp) > oldLevel)
                Notice("Уровень мастерства Силы повышен до " + Rules.Level(s.xp) + ".", s.pawn);
        }

        private static MobileDroid SpawnDroid(Progress s,DroidRole role)
        {
            if(s==null || !Active(s.pawn) || Rules.DroidKind(role)==null)return null;
            Pawn owner=s.pawn;Map map=owner.Map;
            var kind=DefDatabase<PawnKindDef>.GetNamedSilentFail(Rules.DroidKind(role));
            if(!ModContent.Own(kind) || kind.race?.thingClass!=typeof(MobileDroid))return null;
            if(!CellFinder.TryFindRandomCellNear(owner.Position,map,5,
                c=>c.Standable(map) && !c.Fogged(map) && c.GetFirstPawn(map)==null
                    && owner.CanReach(c,Verse.AI.PathEndMode.OnCell,Danger.Some),out IntVec3 cell))return null;
            Pawn generated=null;
            try
            {
                generated=PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,Faction.OfPlayer,
                    forceGenerateNewPawn:true,canGeneratePawnRelations:false,developmentalStages:DevelopmentalStage.Adult));
                if(generated is not MobileDroid droid)
                {
                    if(generated!=null && !generated.Destroyed)generated.Destroy(DestroyMode.Vanish);
                    return null;
                }
                droid.owner=owner;
                // Armed droids and walkers begin local autonomous patrols. Utility droids
                // continue following their owner so they can perform their assigned jobs.
                droid.order = (role == DroidRole.Combat || role == DroidRole.Walker)
                    ? DroidOrder.Patrol : DroidOrder.Follow;
                GenSpawn.Spawn(droid,cell,map,Rot4.South);
                return droid;
            }
            catch(Exception e)
            {
                if(generated!=null && !generated.Destroyed)generated.Destroy(DestroyMode.Vanish);
                Log.Error("[Galaxy at War] Mobile droid spawn failed: "+e);
                return null;
            }
        }

        public bool Deploy(Progress s, DroidRole role)
        {
            if(s==null || !Active(s.pawn) || !Rules.DroidDeployAllowed(s.Droids,role,
                HasResearch("SW_DroidEngineering"),HasResearch("SW_WarEngineering")))return false;
            string id=Rules.DroidModule(role);Map map=s.pawn.Map;
            if(Count(map,id)<1)return false;
            // Prepare the actual pawn before debiting a module; rollback on a payment failure.
            var droid=SpawnDroid(s,role);
            if(droid==null)return false;
            if(!Pay(map,id,1)){droid.Destroy(DestroyMode.Vanish);return false;}
            (s.mobileDroids??=new List<Pawn>()).Add(droid);
            return true;
        }

        internal bool ActivateStation(StationaryDroid station,Pawn owner)
        {
            if(station==null || !station.Spawned || station.Faction!=Faction.OfPlayer || station.Destroyed
                || station.HitPoints<station.MaxHitPoints || !Active(owner) || owner.Map!=station.Map
                || owner.Position.DistanceTo(station.Position)>7)return false;
            var s=For(owner);
            DroidRole role=Rules.StationRole(station.def.defName);
            if(!Rules.DroidDeployAllowed(s.Droids,role,HasResearch("SW_DroidEngineering"),HasResearch("SW_WarEngineering")))return false;
            var droid=SpawnDroid(s,role);
            if(droid==null)return false;
            (s.mobileDroids??=new List<Pawn>()).Add(droid);
            station.Destroy(DestroyMode.Vanish);
            return true;
        }

        internal static bool TryFoldMobile(MobileDroid droid)
        {
            if(droid==null || !droid.CanFold || !TryGiveStack(droid.Map,droid.Position,Rules.DroidModule(droid.Role),1))return false;
            var g=Get;
            if(g!=null)foreach(var s in g.states)
                s?.mobileDroids?.RemoveAll(p=>p==droid);
            droid.Destroy(DestroyMode.Vanish);
            return true;
        }
        public bool RecoverDroid(Progress s,DroidRole role)
        {
            if(s==null || !Active(s.pawn) || Rules.DroidModule(role)==null)return false;
            // Recover only on the owner's map; the droid folds at its own position.
            var droid=s.LiveDroids.FirstOrDefault(d=>d.Role==role && d.Map==s.pawn.Map && d.CanFold);
            if(droid!=null)return TryFoldMobile(droid);
            if(s.PendingDroids(role)<=0 || !TryGiveStack(s.pawn.Map,s.pawn.Position,Rules.DroidModule(role),1))return false;
            s.ConsumePending(role);
            return true;
        }

        private static bool TryGiveStack(Map map, IntVec3 cell, string id, int count)
        {
            var d = DefDatabase<ThingDef>.GetNamedSilentFail(id);
            if (map == null || d == null || count <= 0 || count > d.stackLimit || !cell.InBounds(map)) return false;
            Thing th = ThingMaker.MakeThing(d);
            th.stackCount = count;
            if (GenPlace.TryPlaceThing(th, cell, map, ThingPlaceMode.Near)) return true;
            th.Destroy(DestroyMode.Vanish);
            return false;
        }
        public static void Give(Map m, IntVec3 cell, string id, int count)
        {
            var d = DefDatabase<ThingDef>.GetNamedSilentFail(id);
            if (d == null || m == null || d.stackLimit <= 0) return;
            while (count > 0)
            {
                int stack = Math.Min(count, d.stackLimit);
                if (!TryGiveStack(m, cell, id, stack) && (cell == m.Center || !TryGiveStack(m, m.Center, id, stack)))
                {
                    Log.Warning("[Galaxy at War] Could not place item " + id);
                    return;
                }
                count -= stack;
            }
        }

        private Map Home() => Find.Maps.FirstOrDefault(m => m.IsPlayerHome);
        public override void GameComponentTick()
        {
            int now = Now;
            if (now % 250 != 0)
                return;
            Map home = Home();
            if (!dinDjarinRecruited && DinAlreadyJoined) dinDjarinRecruited = true;
            if (nextReport <= 0 || nextLoyalty <= 0)
                Initialize();
            foreach (var s in states.ToList())
            {
                if (s == null) { states.Remove(s); continue; }
                if (s.pawn == null || s.pawn.Destroyed)
                {
                    // A permanently lost rider must not reserve its animal forever.
                    Dismount(s);
                    states.Remove(s);
                    continue;
                }
                if (s.pawn.Dead) { Dismount(s); continue; }
                MountTick(s);
                int oldRank = Rules.SoulLevel(s.souls);
                UpdateKills(s);
                SyncSoulRank(s);
                if (s.pact && Rules.SoulLevel(s.souls) > oldRank)
                {
                    Notice(T("Soul resonance increased!", "Ранг душ повышен!"), s.pawn);
                    QueueReport(now, s.pawn.LabelShort + " increased soul resonance to rank " + Rules.SoulLevel(s.souls) + ".", s.pawn.LabelShort + " повысил ранг душ до " + Rules.SoulLevel(s.souls) + ".");
                }
                if (s.pawn.Faction != Faction.OfPlayer)
                    continue;
                ForceTrialTick(s, now);
                s.energy = Math.Min(Rules.MaxEnergy, s.energy + 1);
                if (Active(s.pawn))
                {
                    MeditationTrainingTick(s, now);
                    AutoSoulMantleTick(s, now);
                    DroidTick(s, now);
                    if (s.loyaltyDue > 0 && now >= s.loyaltyDue)
                        ResolveLoyalty(s);
                }
            }

            DeliverReports(home, now);
            offers.RemoveAll(x => Rules.OfferExpired(now, x.expiry));
            if (vote == -2 && !Rules.BallotOpen(vote, now, lastCouncil))
            {
                vote = -1;
                Letter(T("Ballot expired", "Голосование завершено"), T("The fictional ballot closed without a vote.", "Шуточное голосование закрыто без участия."), home);
            }
            if (home == null) return;
            CampaignTick(home, now);

            // Keep a finite queue; snapshots are recorded before delivery, and absolute due ticks survive reloads.
            if (now >= nextReport)
            {
                CaptureReport(home, now);
                nextReport = now + Rand.RangeInclusive(3, 5) * Rules.TicksPerDay;
            }

            if (now >= nextLoyalty)
            {
                CheckLoyalty(home);
                nextLoyalty = now + Rand.RangeInclusive(15, 24) * Rules.TicksPerDay;
            }

            if (now >= nextOffer)
            {
                Offer(home);
                nextOffer = now + Rand.RangeInclusive(15, 22) * Rules.TicksPerDay;
            }

            if (now >= nextSupply)
            {
                Supply(home);
                nextSupply = now + Rand.RangeInclusive(12, 18) * Rules.TicksPerDay;
            }

            if (now >= nextCouncil)
            {
                if (vote == -1)
                    OpenCouncil(home);
                else if (vote >= 0)
                {
                    Letter(T("Council decision", "Решение сената"), T("Your fictional council vote was counted. The committee celebrates another perfectly pointless meeting.", "Ваш игровой голос учтён. Комитет отметил ещё одно совершенно бессмысленное заседание."), home);
                    vote = -1;
                }

                nextCouncil = now + 30 * Rules.TicksPerDay;
            }

            if (now >= nextFestival)
            {
                var jokes = new[]
                {
                    T("An archivist forgot his own door code.", "Архивариус забыл пароль от собственной двери."),
                    T("A master of meditation has been assigned to cook potatoes.", "Мастера медитации назначили варить картошку."),
                    T("The Senate sent an apology for the apology it forgot to send.", "Сенат прислал извинения за извинения, которые забыл прислать."),
                    T("The droid discovered a button labeled Do not press and called a committee.", "Дроид нашёл кнопку «Не нажимать» и созвал комитет."),
                    T("A mysterious cigar envoy says: 'Blorpp, dignity, fiscal nebula.'", "Таинственный посланник с сигарой заявил: «Блорп, достоинство, фискальная туманность». ")
                };
                Letter(T("Galactic bulletin", "Галактический бюллетень"), jokes[Rand.Range(0, jokes.Length)] + "  Автор — Черчиль", home);
                nextFestival = now + Rand.RangeInclusive(45, 60) * Rules.TicksPerDay;
            }
        }

        private void DeliverReports(Map home, int now)
        {
            // Deliver one digest per fortnight. Coalescing due reports prevents an old queue
            // from producing one notification every fortnight for months after a long session.
            if (now < nextIntelligenceMessage)
                return;

            var due = reports.Where(x => x != null && now >= x.due).OrderBy(x => x.due).ToList();
            if (due.Count == 0)
                return;

            const int visibleItems = 5;
            string enBody;
            string ruBody;
            if (due.Count == 1)
            {
                var item = due[0];
                enBody = "Historical report (" + Rules.DaysOld(now, item.observed) + " days old): " + item.en;
                ruBody = "Доклад (давность: " + Rules.DaysOld(now, item.observed) + " дн.): " + item.ru;
            }
            else
            {
                var enLines = due.Take(visibleItems).Select(x => "• " + x.en).ToList();
                var ruLines = due.Take(visibleItems).Select(x => "• " + x.ru).ToList();
                if (due.Count > visibleItems)
                {
                    enLines.Add("…and " + (due.Count - visibleItems) + " older reports were archived.");
                    ruLines.Add("…ещё " + (due.Count - visibleItems) + " донесений помещено в архив.");
                }
                enBody = "Intelligence digest · " + due.Count + " reports\n\n" + string.Join("\n\n", enLines);
                ruBody = "Сводка разведки · донесений: " + due.Count + "\n\n" + string.Join("\n\n", ruLines);
            }

            Letter(T("Estonian Intelligence", "Эстонская разведка"), T(enBody, ruBody), home);
            foreach (var item in due)
            {
                ArchiveReport(item);
                reports.Remove(item);
            }
            nextIntelligenceMessage = now + 14 * Rules.TicksPerDay;
        }

        private void CheckLoyalty(Map m)
        {
            var candidates = states.Where(s => s.heroIndex >= 0 && s.loyaltyDue == 0 && Active(s.pawn) && s.pawn.Map == m && s.pawn.needs?.mood != null && s.pawn.needs.mood.CurLevelPercentage < .25f).ToList();
            if (candidates.Count == 0)
                return;
            var q = candidates[Rand.Range(0, candidates.Count)];
            q.loyaltyDue = Now + 5 * Rules.TicksPerDay;
            Letter(T("Loyalty warning", "Предупреждение о лояльности"), q.pawn.LabelShort + T(" is unhappy and may defect in 5 days. Raise morale or resolve loyalty in Quests → Loyalty.", " недоволен и может уйти через 5 дней. Улучшите настроение или укрепите лояльность через «Задания → Лояльность»."), m);
        }

        public bool ReinforceLoyalty(Progress s)
        {
            if (s == null || s.loyaltyDue <= 0 || !Active(s.pawn) || !Pay(s.pawn.Map, "Silver", 200))
                return false;
            s.loyaltyDue = 0;
            Notice(T("Loyalty restored.", "Лояльность восстановлена."), s.pawn);
            return true;
        }

        private void ResolveLoyalty(Progress s)
        {
            s.loyaltyDue = 0;
            if (s.pawn.needs?.mood == null || s.pawn.needs.mood.CurLevelPercentage >= .30f)
                return;
            var f = Find.FactionManager.AllFactionsVisible.FirstOrDefault(x => ModContent.OurFaction(x) && x.def.defName == "SW_FactionSyndicate" && !x.HostileTo(Faction.OfPlayer));
            if (f == null)
                return;
            if (s.mount != null)
                Dismount(s);
            s.pawn.SetFaction(f);
            Letter(T("Defection", "Предательство"), s.pawn.LabelShort + T(" left the colony allegiance and joined the Syndicate.", " отказался от верности колонии и присоединился к Синдикату."), s.pawn.MapHeld);
        }

        public bool AcquireAnimal(Pawn p, string kindName)
        {
            if (!Active(p) || !HasResearch("SW_Xenobiology") || Now < nextAnimal)
                return false;
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(kindName);
            if (!ModContent.Kind(kind))
                return false;
            int price = Rules.AnimalPrice(kindName);
            if (price <= 0 || Count(p.Map, "Silver") < price) return false;
            if (!CellFinder.TryFindRandomCellNear(p.Position,p.Map,6,
                c=>c.Standable(p.Map) && !c.Fogged(p.Map) && c.GetFirstBuilding(p.Map)==null && c.GetFirstPawn(p.Map)==null,out IntVec3 c))
                return false;
            var animal = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,Faction.OfPlayer,
                forceGenerateNewPawn:true,developmentalStages:DevelopmentalStage.Adult));
            if (animal == null)
                return false;
            if (!Pay(p.Map, "Silver", price))
            {
                animal.Destroy();
                return false;
            }

            GenSpawn.Spawn(animal, c, p.Map);
            nextAnimal = Now + 5 * Rules.TicksPerDay;
            return true;
        }

        private void CaptureReport(Map m, int now)
        {
            int colonists = m.mapPawns.FreeColonistsCount, wounded = m.mapPawns.FreeColonists.Count(p => p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(i => i.IsTended() == false)), force = states.Count(s => s.pawn != null && s.pawn.MapHeld == m && s.side != PathSide.None), soul = states.Where(s => s.pawn != null && s.pawn.MapHeld == m && s.pact).Sum(s => s.souls);
            string en, ru;
            switch (Rand.Range(0, 11))
            {
                case 0:
                    en = "The colony has " + colonists + " colonists. Intelligence has confirmed the population figure.";
                    ru = "В колонии " + colonists + " поселенцев. Разведка подтвердила численность.";
                    break;
                case 1:
                    en = "Medical inspection spotted " + wounded + " injured colonists.";
                    ru = "Медицинская проверка обнаружила раненых: " + wounded + ".";
                    break;
                case 2:
                    en = "Force users recorded: " + force + ". Collected souls reported: " + soul + ".";
                    ru = "Обнаружено адептов Силы: " + force + ". Собрано душ: " + soul + ".";
                    break;
                case 3:
                    en = "Somewhere in the west, an artist gathers strength.";
                    ru = "Где-то на западе художник набирает силы.";
                    break;
                case 4:
                    int animals = m.mapPawns.AllPawnsSpawned.Count(p => p.RaceProps.Animal && p.Faction == Faction.OfPlayer);
                    en = "Tamed animals counted: " + animals + ". The sheep have declined to comment.";
                    ru = "Ручных животных насчитали: " + animals + ". Животные отказались комментировать.";
                    break;
                case 5:
                    en = "There were " + m.mapPawns.FreeColonists.Count(p => p.Drafted) + " mobilized colonists. The department requests a coffee break.";
                    ru = "Мобилизованных поселенцев: " + m.mapPawns.FreeColonists.Count(p => p.Drafted) + ". Ведомство просит перерыв на кофе.";
                    break;
                case 6:
                    int drones = states.Where(x => x.pawn != null && x.pawn.MapHeld == m && x.pawn.Faction == Faction.OfPlayer).Sum(x => x.Droids);
                    en = "Service droids deployed: " + drones + ". Paperwork will be forwarded by horse.";
                    ru = "Развёрнуто дроидов: " + drones + ". Бумаги отправят почтовой лошадью.";
                    break;
                case 7:
                    en = "Current weather observed: " + (m.weatherManager.curWeather?.label ?? "—") + ". Take an umbrella, eventually.";
                    ru = "Наблюдаемая погода: " + (m.weatherManager.curWeather?.label ?? "—") + ". Возьмите зонтик, когда-нибудь.";
                    break;
                case 8:
                    en = "Silver counted: " + Count(m, "Silver") + ". Accounting asks not to spend the money already spent.";
                    ru = "Серебра учтено: " + Count(m, "Silver") + ". Бухгалтерия просит не тратить уже потраченное.";
                    break;
                case 9:
                    en = "A report about a report was filed. Further reports will report on this report.";
                    ru = "Подготовлен доклад о докладе. Следующий доклад доложит об этом докладе.";
                    break;
                default:
                    en = "The warehouse contains " + Count(m, "SW_KyberCrystal") + " kyber crystals.";
                    ru = "На складе кайбер-кристаллов: " + Count(m, "SW_KyberCrystal") + ".";
                    break;
            }

            QueueReport(now, en, ru);
        }

        private void OpenCouncil(Map m)
        {
            vote = -2;
            lastCouncil = Now;
            Letter(T("Galactic Senate: ceremonial vote", "Галактический сенат: церемониальное голосование"), T("Open the Galactic tab to cast one purely fictional, non-binding vote for Donald Trump or Vladimir Putin. This is a colony joke, not a real election.", "Откройте «Галактика → Сенат» и отдайте один шуточный, ни на что не влияющий голос за Дональда Трампа или Владимира Путина. Это вымышленное событие, не настоящие выборы."), m);
        }

        public bool Vote(int selection)
        {
            if (!Rules.BallotOpen(vote, Now, lastCouncil) || (selection != 0 && selection != 1))
                return false;
            vote = selection;
            councilVotes++;
            return true;
        }

        private void Supply(Map m)
        {
            int crystals = Rand.RangeInclusive(1, 2), alloy = Rand.RangeInclusive(10, 25);
            var ship = DefDatabase<ThingDef>.GetNamedSilentFail("SW_ShipFreighterIncoming");
            IntVec3 cell;
            if (ship != null && CellFinder.TryFindRandomCellNear(m.Center, m, 25, c => c.Standable(m) && !c.Roofed(m) && !c.Fogged(m) && c.GetFirstBuilding(m) == null, out cell))
            {
                var a = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("SW_ForceCrystal"));
                a.stackCount = crystals;
                var b = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("SW_Durasteel"));
                b.stackCount = alloy;
                SkyfallerMaker.SpawnSkyfaller(ship, new List<Thing> { a, b }, cell, m);
                LetterAt(T("Galactic shipment", "Галактическая поставка"), T("A cargo shuttle carrying rare crystals and alloy is landing near the colony.", "Грузовой челнок с редкими кристаллами и сплавом приземляется у колонии."), cell, m);
            }
            else
            {
                Give(m, m.Center, "SW_ForceCrystal", crystals);
                Give(m, m.Center, "SW_Durasteel", alloy);
                Letter(T("Galactic shipment", "Галактическая поставка"), T("Cargo was delivered by ground team because no clear landing site was found.", "Груз доставила наземная команда: не найдено свободное место для посадки."), m);
            }
        }

        private void Offer(Map m)
        {
            var ids = Enumerable.Range(0, Heroes.All.Length).Where(index => !recruited.Contains(index) && offers.All(o => o.hero != index)).ToList();
            if (ids.Count == 0)
                return;
            var ordinary = ids.Where(x => x != Heroes.All.Length - 1).ToList();
            int i = ids.Contains(Heroes.All.Length - 1) && (ordinary.Count == 0 || Rand.Chance(.07f)) ? Heroes.All.Length - 1 : ordinary[Rand.Range(0, ordinary.Count)];
            offers.Add(new RecruitOffer { hero = i, expiry = Now + Rules.OfferDuration });
            Letter(T("A shuttle requests landing", "Челнок запрашивает посадку"), Heroes.Nickname(i) + T(" offers to join. Open Quests → Recruitment.", " предлагает присоединиться. Откройте «Задания → Вербовка»."), m);
        }

        public bool Explore(Pawn p)
        {
            if (!Active(p) || !HasResearch("SW_ForceStudies") || Now < nextExploration || !Pay(p.Map, "Silver", Rules.ExpeditionPrice))
                return false;
            nextExploration = Now + Rules.ExpeditionInterval;
            explored++;
            Give(p.Map, p.Position, "SW_ForceCrystal", 1);
            Give(p.Map, p.Position, "SW_Holocron", Rand.RangeInclusive(1, 2));
            if (Rand.Chance(.35f))
                Give(p.Map, p.Position, "SW_SoulPrism", 1);
            if (Rand.Chance(.25f))
            {
                Give(p.Map, p.Position, "SW_SithHolocron", 1);
                Notice("В руинах найден ситхский голокрон.", p);
            }
            Letter(T("Temple expedition", "Экспедиция в храм"), T("The expedition recovered artifacts from a distant ruin. Supplies are beside the expedition leader.", "Экспедиция нашла артефакты в далёких руинах. Находки находятся рядом с руководителем."), p.Map);
            return true;
        }

        private static bool LandingSpot(Map map,string shipId,out IntVec3 result)
        {
            result=IntVec3.Invalid;
            if(map==null || !map.IsPlayerHome)return false;
            int radius=Rules.ShipClearance(shipId);
            return CellFinder.TryFindRandomCellNear(map.Center,map,25,c=>Rules.LandingClear(radius,(dx,dz)=>
            {
                var cell=new IntVec3(c.x+dx,c.y,c.z+dz);
                return cell.InBounds(map) && cell.Standable(map) && !cell.Roofed(map) && !cell.Fogged(map)
                    && cell.GetFirstBuilding(map)==null && cell.GetFirstPawn(map)==null;
            }),out result);
        }

        // Hire independently of the hero offer list; a single shared payment/cooldown gate.
        public bool RecruitTrooper(Map map,TrooperRole role)
        {
            string kindId=Rules.TrooperKind(role),research=Rules.TrooperResearch(role);
            int price=Rules.TrooperPrice(role);
            if(!Rules.CanHireTrooper(role,map!=null&&map.IsPlayerHome,research!=null&&HasResearch(research),Now,nextTrooperRecruit,Count(map,"Silver")))return false;
            var kind=DefDatabase<PawnKindDef>.GetNamedSilentFail(kindId);
            var weapon=DefDatabase<ThingDef>.GetNamedSilentFail(Rules.TrooperWeapon(role));
            var armor=DefDatabase<ThingDef>.GetNamedSilentFail(Rules.TrooperArmor(role));
            var helmet=DefDatabase<ThingDef>.GetNamedSilentFail(Rules.TrooperHelmet(role));
            string shipId="SW_ShipEnvoyIncoming";
            var ship=DefDatabase<ThingDef>.GetNamedSilentFail(shipId);
            if(!ModContent.Own(kind)||!ModContent.Own(weapon)||!ModContent.Own(armor)||!ModContent.Own(helmet)||!ModContent.Own(ship)
                ||!LandingSpot(map,shipId,out IntVec3 cell))return false;
            var pawn=PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,
                mustBeCapableOfViolence:true,developmentalStages:DevelopmentalStage.Adult,
                validatorPreGear:q=>q.skills?.GetSkill(SkillDefOf.Shooting)?.TotallyDisabled==false && (role!=TrooperRole.Officer||q.skills.GetSkill(SkillDefOf.Social).TotallyDisabled==false)));
            if(pawn==null)return false;
            if(pawn.equipment==null||pawn.apparel==null){pawn.Destroy();return false;}
            try
            {
                if(pawn.equipment.Primary?.def!=weapon){pawn.equipment.DestroyAllEquipment();pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(weapon));}
                if(!pawn.apparel.WornApparel.Any(x=>x.def==armor))pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(armor),false);
                if(!pawn.apparel.WornApparel.Any(x=>x.def==helmet))pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(helmet),false);
                var shooting=pawn.skills.GetSkill(SkillDefOf.Shooting);shooting.Level=Math.Max(shooting.Level,Rules.TrooperShooting(role));
                if(role==TrooperRole.Officer){var social=pawn.skills.GetSkill(SkillDefOf.Social);social.Level=Math.Max(social.Level,10);}
            }
            catch(Exception e){Log.Warning("[Galaxy at War] Trooper gear could not be issued: "+e);pawn.Destroy();return false;}
            if(!Pay(map,"Silver",price)){pawn.Destroy();return false;}
            try { SkyfallerMaker.SpawnSkyfaller(ship,pawn,cell,map); }
            catch(Exception e)
            {
                // Refund only if the pawn was not placed in a ship or map; otherwise the delivery already owns it.
                Log.Warning("[Galaxy at War] Trooper arrival error: "+e);
                if(pawn.Spawned || pawn.holdingOwner!=null){nextTrooperRecruit=Now+Rules.TrooperRecruitInterval;return true;}
                pawn.Destroy();Give(map,cell,"Silver",price);return false;
            }
            nextTrooperRecruit=Now+Rules.TrooperRecruitInterval;
            LetterAt("Пополнение штурмовиков",Rules.TrooperName(role)+" прибывает в транспортном шаттле. После посадки это обычный управляемый поселенец.",cell,map);
            return true;
        }

        // Din Djarin is a dedicated one-time Mandalorian recruit, not a Force hero.
        // Keeping him outside Heroes.All preserves every legacy hero index and saved ability ID.
        public bool DinAlreadyJoined => dinDjarinRecruited || Colonists().Any(MandalorianCombat.IsDin)
            || states.Any(s => s?.pawn != null && s.pawn.Faction == Faction.OfPlayer && MandalorianCombat.IsDin(s.pawn));

        public bool RecruitDinDjarin(Map map)
        {
            const int price = 4200;
            const string researchId = "SW_MandalorianTraditions";
            if (DinAlreadyJoined || map == null || !map.IsPlayerHome || !HasResearch(researchId)
                || Count(map, "Silver") < price) return false;

            Faction clans = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f =>
                f != null && !f.defeated && f.def?.defName == "SW_FactionMandalorians");
            if (clans == null || clans.PlayerGoodwill < 0) return false;

            const string pawnKindId = "SW_DinDjarin";
            const string armorId = "SW_MandalorianBeskarArmor";
            const string helmetId = "SW_MandalorianHelmet_DinDjarin";
            const string weaponId = "SW_WESTAR34";
            const string shipId = "SW_ShipSmugglerIncoming";
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(pawnKindId);
            var armor = DefDatabase<ThingDef>.GetNamedSilentFail(armorId);
            var helmet = DefDatabase<ThingDef>.GetNamedSilentFail(helmetId);
            var weapon = DefDatabase<ThingDef>.GetNamedSilentFail(weaponId);
            var ship = DefDatabase<ThingDef>.GetNamedSilentFail(shipId);
            if (!ModContent.Own(kind) || !ModContent.Own(armor) || !ModContent.Own(helmet)
                || !ModContent.Own(weapon) || !ModContent.Own(ship)
                || !LandingSpot(map, shipId, out IntVec3 cell)) return false;

            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, mustBeCapableOfViolence: true,
                developmentalStages: DevelopmentalStage.Adult, validatorPreGear: candidate =>
                    candidate.skills?.GetSkill(SkillDefOf.Shooting)?.TotallyDisabled == false));
            if (pawn == null) return false;
            try
            {
                pawn.Name = new NameTriple("Дин", "Дин Джарин", "Мандалор");
                if (pawn.skills != null)
                {
                    pawn.skills.GetSkill(SkillDefOf.Shooting).Level = Math.Max(16, pawn.skills.GetSkill(SkillDefOf.Shooting).Level);
                    pawn.skills.GetSkill(SkillDefOf.Melee).Level = Math.Max(12, pawn.skills.GetSkill(SkillDefOf.Melee).Level);
                    pawn.skills.GetSkill(SkillDefOf.Crafting).Level = Math.Max(8, pawn.skills.GetSkill(SkillDefOf.Crafting).Level);
                }
                if (pawn.equipment == null || pawn.apparel == null) throw new InvalidOperationException("Pawn equipment trackers are missing.");
                pawn.equipment.DestroyAllEquipment();
                pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(weapon));
                if (!pawn.apparel.WornApparel.Any(x => x.def == armor)) pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(armor), false);
                if (!pawn.apparel.WornApparel.Any(x => x.def == helmet)) pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(helmet), false);
            }
            catch (Exception e)
            {
                Log.Warning("[Galaxy at War] Din Djarin recruitment setup failed: " + e);
                pawn.Destroy();
                return false;
            }

            if (!Pay(map, "Silver", price))
            {
                pawn.Destroy();
                return false;
            }
            try
            {
                SkyfallerMaker.SpawnSkyfaller(ship, pawn, cell, map);
            }
            catch (Exception e)
            {
                Log.Warning("[Galaxy at War] Din Djarin arrival failed: " + e);
                if (!pawn.Spawned && pawn.holdingOwner == null)
                {
                    pawn.Destroy();
                    Give(map, cell, "Silver", price);
                    return false;
                }
            }
            dinDjarinRecruited = true;
            LetterAt("Мандалорский охотник прибыл", "Дин Джарин прибыл в транспортном шаттле. Он вступает в колонию как обычный управляемый поселенец; бескаровый доспех, шлем и ВЕСТАР-34 уже экипированы.", cell, map);
            return true;
        }

        // Targeted temporary support for recruited/captured officers only, no Force energy or new ability index.
        public bool RallyTroopers(Pawn officer,LocalTargetInfo chosen)
        {
            TrooperRole role=Rules.TrooperKindRole(officer?.kindDef?.defName);
            if(!Active(officer)||!ModContent.Own(officer.kindDef)||!chosen.IsValid)return false;
            var s=For(officer);
            if(!Rules.CanRally(role,true,officer.Drafted,Now,s.nextTrooperRally))return false;
            Map map=officer.Map;IntVec3 center=chosen.Cell;
            if(!center.InBounds(map)||center.Fogged(map)||center.DistanceTo(officer.Position)>Rules.TrooperRallyRange
                ||!GenSight.LineOfSight(officer.Position,center,map))return false;
            var allies=map.mapPawns.FreeColonistsSpawned.Where(x=>Active(x)&&ModContent.Own(x.kindDef)&&Rules.TrooperKindRole(x.kindDef.defName)!=TrooperRole.None
                && x.Position.DistanceTo(center)<=Rules.TrooperRallyRadius && GenSight.LineOfSight(center,x.Position,map))
                .OrderBy(x=>x.Position.DistanceToSquared(center)).Take(Rules.TrooperRallyTargets).ToList();
            bool done=false;
            foreach(var x in allies)done|=Apply(x,"SW_TrooperRally");
            if(!done)return false;
            s.nextTrooperRally=Now+Rules.TrooperRallyCooldown;return true;
        }

        public bool Recruit(RecruitOffer offer, Map map)
        {
            if (map == null || !map.IsPlayerHome || offer == null || offer.hero < 0 || offer.hero >= Heroes.All.Length || !offers.Contains(offer) || Rules.OfferExpired(Now, offer.expiry) || recruited.Contains(offer.hero))
                return false;
            var h = Heroes.All[offer.hero];
            if (Count(map, "Silver") < h.Price)
                return false;
            string shipId=Rules.HeroShip(offer.hero);
            var ship=DefDatabase<ThingDef>.GetNamedSilentFail(shipId);
            if(!ModContent.Own(ship) || !LandingSpot(map,shipId,out IntVec3 cell))return false;
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false, mustBeCapableOfViolence: true, developmentalStages: DevelopmentalStage.Adult, validatorPreGear: candidate => h.Skills.All(skill => candidate.skills?.GetSkill(skill.Key)?.TotallyDisabled == false)));
            if (pawn == null)
                return false;
            try
            {
                pawn.Name = new NameTriple(h.Name, Heroes.Nickname(offer.hero), h.Clan);
                if (pawn.skills != null)
                {
                    foreach (var v in h.Skills)
                        pawn.skills.GetSkill(v.Key).Level = v.Value;
                }

                var w = DefDatabase<ThingDef>.GetNamedSilentFail(h.Weapon);
                if (w != null && pawn.equipment != null)
                {
                    pawn.equipment.DestroyAllEquipment();
                    pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(w));
                }

                if (pawn.apparel != null)
                {
                    string armorId = h.Armor ?? (h.Side == PathSide.Dark ? "SW_HollowMantle" : "SW_FieldArmor");
                    var armor = DefDatabase<ThingDef>.GetNamedSilentFail(armorId);
                    if (armor != null)
                        pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(armor), false);
                    var helmet = DefDatabase<ThingDef>.GetNamedSilentFail(h.Headgear ?? (h.Side == PathSide.Dark ? "SW_HollowCrown" : "SW_PilotHelmet"));
                    if (helmet != null)
                        pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(helmet), false);
                }

            }
            catch(Exception e){Log.Warning("[Galaxy at War] Hero equipment error: "+e);pawn.Destroy();return false;}
            if (!Pay(map, "Silver", h.Price))
            {
                pawn.Destroy();
                return false;
            }

            try { SkyfallerMaker.SpawnSkyfaller(ship,pawn,cell,map); }
            catch(Exception e)
            {
                Log.Warning("[Galaxy at War] Hero ship arrival error: "+e);
                if(!pawn.Spawned && pawn.holdingOwner==null){pawn.Destroy();Give(map,cell,"Silver",h.Price);return false;}
            }
            var s = For(pawn);
            s.heroIndex = offer.hero;
            s.side = h.Side;
            s.xp = h.XP;
            if (h.Hediff != null)
                Apply(pawn, h.Hediff);
            Give(map, cell, "SW_LandingBeacon", 1);
            Give(map, cell, "SW_ShuttleModel", 1);
            if (offer.hero == Heroes.All.Length - 1)
            {
                var voice = DefDatabase<SoundDef>.GetNamedSilentFail("SW_CouncilVoice");
                voice?.PlayOneShotOnCamera();
            }

            recruited.Add(offer.hero);
            offers.Remove(offer);
            Letter(T("Recruit arrived", "Новобранец прибыл"), Heroes.Nickname(offer.hero) + T(" arrives aboard ", " прибывает на корабле ") + ship.label + T(". A landing beacon marks their arrival.", ". Место прибытия отмечено посадочным маяком."), map);
            return true;
        }

        public bool ApplyHeroNickname(Progress s)
        {
            if (s == null || !Active(s.pawn) || s.heroIndex < 0 || s.heroIndex >= Heroes.All.Length) return false;
            var oldName = s.pawn.Name as NameTriple;
            if (oldName == null) return false;
            // Keep the pawn's own first/last names; only its player-visible nickname changes on request.
            s.pawn.Name = new NameTriple(oldName.First, Heroes.Nickname(s.heroIndex), oldName.Last);
            return true;
        }

        public bool Diplomacy(Map map, Faction faction, bool ally)
        {
            if (map == null || !map.IsPlayerHome || faction == null || faction.defeated || faction.IsPlayer || !ModContent.OurFaction(faction) || Now < nextDiplomacy)
                return false;
            if (!faction.CanChangeGoodwillFor(Faction.OfPlayer, ally ? 25 : -50))
                return false;
            if (ally)
            {
                if (faction.PlayerGoodwill >= 100 || !Pay(map, "Silver", 350))
                    return false;
                faction.TryAffectGoodwillWith(Faction.OfPlayer, 25, true, true);
            }
            else
            {
                if (faction.PlayerGoodwill <= -100)
                    return false;
                faction.TryAffectGoodwillWith(Faction.OfPlayer, -50, true, true);
            }

            nextDiplomacy = Now + 5 * Rules.TicksPerDay;
            return true;
        }

        private static bool Apply(Pawn p, string id)
        {
            var d = DefDatabase<HediffDef>.GetNamedSilentFail(id);
            if (!ModContent.Own(d) || p?.health == null || p.Dead)
                return false;
            var h = p.health.hediffSet.GetFirstHediffOfDef(d);
            if (h != null)
                p.health.RemoveHediff(h);
            return p.health.AddHediff(d) != null;
        }

        private static List<Pawn> Enemies(Pawn p, float radius)
        {
            return p.Map.mapPawns.AllPawnsSpawned.Where(x => x != p && !x.Dead && !x.Downed && x.HostileTo(p) && x.Position.DistanceTo(p.Position) <= radius && GenSight.LineOfSight(p.Position, x.Position, p.Map)).OrderBy(x => x.Position.DistanceToSquared(p.Position)).ToList();
        }

        private static void Damage(Pawn target, Pawn caster, float amount, DamageDef damage)
        {
            if (target != null && !target.Dead && !target.Downed)
                target.TakeDamage(new DamageInfo(damage, amount, .25f, -1, caster));
        }

        private static bool Heal(Pawn target, float amount)
        {
            var injury = target.health.hediffSet.hediffs.OfType<Hediff_Injury>().OrderByDescending(x => x.Severity).FirstOrDefault();
            if (injury == null)
                return false;
            injury.Heal(amount);
            return true;
        }

        public bool Cast(Progress s, AbilityId a) => Powers.SelfTarget((int)a) && s?.pawn != null && Cast(s, a, new LocalTargetInfo(s.pawn));

        public bool Cast(Progress s, AbilityId a, LocalTargetInfo chosen)
        {
            if (s == null || !Enum.IsDefined(typeof(AbilityId), a) || s.cooldowns == null || s.cooldowns.Count <= (int)a) return false;
            Pawn p = s.pawn;
            int now = Now;
            int abilityCost = Powers.Cost((int)a, s);
            if (!Active(p) || !p.Drafted || !Rules.Qualified(a, s.side, s.xp, s.pact, s.souls)
                || s.energy < abilityCost || !Powers.CooldownReady(s, (int)a, now) || Powers.TargetError(p,(int)a,chosen) != null)
                return false;
            float range = Powers.Range((int)a);
            IntVec3 center = chosen.IsValid ? chosen.Cell : p.Position;
            bool area = Powers.IsAreaTarget((int)a);
            var foes = range > 0f ? Enemies(p, range) : new List<Pawn>();
            if (area && chosen.IsValid)
                foes = p.Map.mapPawns.AllPawnsSpawned.Where(x => x != p && !x.Dead && !x.Downed
                    && x.HostileTo(p) && x.Position.DistanceTo(center) <= Powers.AreaRadius((int)a)
                    && GenSight.LineOfSight(center, x.Position, p.Map)).OrderBy(x => x.Position.DistanceToSquared(center)).ToList();
            Pawn target = chosen.Thing as Pawn;
            if (target == null && !area && chosen.IsValid)
                target = p.Map.mapPawns.AllPawnsSpawned.Where(x => x.Position == chosen.Cell && x is Pawn).Cast<Pawn>().FirstOrDefault();
            int level = Rules.Level(s.xp), rank = Rules.SoulLevel(s.souls);
            bool done = false;
            switch (a)
            {
                case AbilityId.Mend:
                    var friend = target != null && target.Faction == Faction.OfPlayer
                        ? target
                        : (chosen.IsValid ? null : p.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(p.Position) <= Powers.Range((int)a) && GenSight.LineOfSight(p.Position, x.Position, p.Map)).OrderBy(x => x.Position.DistanceToSquared(p.Position)).FirstOrDefault(x => x.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any()));
                    float mend = 9 + 3 * level;
                    if (s.discipline == ForceDiscipline.Consular) mend *= 1.4f;
                    done = friend != null && Heal(friend, mend);
                    break;
                case AbilityId.Ward:
                    done = Apply(p, "SW_ForceWard");
                    break;
                case AbilityId.Pulse:
                    int pulseTargets = Rules.DisciplineTargets(6, s.discipline, a);
                    int pulseStun = Rules.DisciplineStunTicks(100, s.discipline, a);
                    foreach (var x in foes.Where(x => x.Position.DistanceTo(center) <= (chosen.IsValid ? Powers.AreaRadius((int)a) : Powers.Range((int)a))).Take(pulseTargets))
                    {
                        Damage(x, p, 9 + 3 * level, DamageDefOf.Blunt);
                        if (!x.Dead && x.stances != null)
                            x.stances.stunner.StunFor(pulseStun, p);
                        done = true;
                    }

                    break;
                case AbilityId.DarkBolt:
                    if (target != null)
                    {
                        Damage(target, p, Rules.DisciplineDamage(12 + 4 * level, s.discipline, a), DamageDefOf.Burn);
                        done = true;
                    }

                    break;
                case AbilityId.Drain:
                    if (target != null)
                    {
                        Damage(target, p, Rules.DisciplineDamage(11 + 3 * level, s.discipline, a), DamageDefOf.Blunt);
                        Heal(p, 8 + level);
                        done = true;
                    }

                    break;
                case AbilityId.Command:
                    if (target?.stances?.stunner != null)
                    {
                        target.stances.stunner.StunFor(Rules.DisciplineStunTicks(300, s.discipline, a), p);
                        done = true;
                    }

                    break;
                case AbilityId.SoulStrike:
                    if (target != null)
                    {
                        Damage(target, p, Rules.SoulDamage(12 + rank * 5 + s.souls * .08f, s.soulPractice, a), DamageDefOf.Blunt);
                        int siphon = Rules.SoulStrikeHeal(s.soulPractice);
                        if (siphon > 0) Heal(p, siphon);
                        done = true;
                    }

                    break;
                case AbilityId.Rift:
                    foreach (var x in foes.Where(x => x.Position.DistanceTo(center) <= (chosen.IsValid ? Powers.AreaRadius((int)a) : Powers.Range((int)a))).Take(5))
                    {
                        Damage(x, p, Rules.SoulDamage(Rules.DisciplineDamage(11 + rank * 4, s.discipline, a), s.soulPractice, a), DamageDefOf.Burn);
                        done = true;
                    }

                    break;
                case AbilityId.Mantle:
                    done = Apply(p, "SW_PhantomMantle");
                    break;
                case AbilityId.SoulSeal:
                    if (target != null)
                    {
                        Apply(target, "SW_SoulSeal");
                        Damage(target, p, Rules.SoulDamage(Rules.DisciplineDamage(5 + rank * 3, s.discipline, a), s.soulPractice, a), DamageDefOf.Blunt);
                        int extraStun = Rules.DisciplineExtraStunTicks(s.discipline, a);
                        if (extraStun > 0 && !target.Dead)
                            target.stances?.stunner.StunFor(extraStun, p);
                        done = true;
                    }
                    break;
                case AbilityId.SoulRelay:
                    foreach (var ally in (target != null
                        ? states.Where(q => q != s && q.pawn == target && (q.pact || q.side != PathSide.None) && q.energy < Rules.SoulRelayThreshold && Active(q.pawn) && q.pawn.Map == p.Map)
                        : chosen.IsValid ? Enumerable.Empty<Progress>()
                        : states.Where(q => q != s && (q.pact || q.side != PathSide.None) && q.energy < Rules.SoulRelayThreshold && Active(q.pawn) && q.pawn.Map == p.Map && q.pawn.Position.DistanceTo(p.Position) <= Powers.Range((int)a) && GenSight.LineOfSight(p.Position, q.pawn.Position, p.Map)).OrderBy(q => q.energy).Take(2).ToList()))
                    {
                        ally.energy = Math.Min(Rules.MaxEnergy, ally.energy + Rules.SoulRelayTransfer);
                        done = true;
                    }
                    break;
                case AbilityId.Eclipse:
                    foreach (var x in foes.Take(Rules.EclipseTargets))
                    {
                        Damage(x, p, Rules.SoulDamage(Rules.DisciplineDamage(30 + s.souls * .12f, s.discipline, a), s.soulPractice, a), DamageDefOf.Burn);
                        if (!x.Dead && x.stances != null)
                            x.stances.stunner.StunFor(Rules.DisciplineStunTicks(150, s.discipline, a), p);
                        done = true;
                    }

                    break;
            }

            if (!done)
                return false;
            s.energy -= abilityCost;
            s.cooldowns[(int)a] = now + Powers.Duration((int)a, s);
            if (!Rules.IsSoul(a))
                s.xp = Math.Min(Rules.MaxXP, s.xp + 8);
            else AddSoulPractice(s, Rules.SoulPracticePerCast);

            if (Rules.TrialCastMatches(s.trialType, a))
                AdvanceForceTrial(s, 1);

            s.forceCombo = Rules.NextComboCount(s.forceCombo, now, s.lastForceCastTick);
            s.lastForceCastTick = now;
            if (s.forceCombo >= Rules.ForceComboThreshold)
            {
                s.energy = Math.Min(Rules.MaxEnergy, s.energy + Rules.ForceComboEnergyRefund);
                s.forceCombo = 0;
                Notice("Синергия Силы: серия из трёх способностей вернула " + Rules.ForceComboEnergyRefund + " энергии.", p);
            }

            if (p.Spawned && !p.Destroyed && FleckDefOf.PsycastAreaEffect != null)
                FleckMaker.Static(p.Position, p.Map, FleckDefOf.PsycastAreaEffect, 1.8f);
            return true;
        }

        public bool HeroSpecial(Progress s) => s?.pawn != null && s.heroIndex == 6 && HeroSpecial(s, new LocalTargetInfo(s.pawn));

        public bool HeroSpecial(Progress s, LocalTargetInfo chosen)
        {
            if (s == null || s.heroIndex < 0 || s.heroIndex >= Heroes.All.Length || !Active(s.pawn) || !s.pawn.Drafted || s.energy < Rules.HeroCost(s.heroIndex) || !Powers.CooldownReady(s, Powers.Hero+s.heroIndex, Now) || Powers.TargetError(s.pawn,Powers.Hero+s.heroIndex,chosen) != null)
                return false;
            var p = s.pawn;
            float range = Powers.Range(Powers.Hero + s.heroIndex);
            var foes = range > 0f ? Enemies(p, range) : new List<Pawn>();
            bool area = Powers.IsAreaTarget(Powers.Hero + s.heroIndex);
            IntVec3 center = chosen.IsValid ? chosen.Cell : p.Position;
            if (area && chosen.IsValid)
                foes = p.Map.mapPawns.AllPawnsSpawned.Where(x => x != p && !x.Dead && !x.Downed
                    && x.HostileTo(p) && x.Position.DistanceTo(center) <= Powers.AreaRadius(Powers.Hero + s.heroIndex)
                    && GenSight.LineOfSight(center, x.Position, p.Map)).OrderBy(x => x.Position.DistanceToSquared(center)).ToList();
            var friends = p.Map.mapPawns.FreeColonistsSpawned.Where(x =>
                x.Position.DistanceTo(area && chosen.IsValid ? center : p.Position) <= (area ? Powers.AreaRadius(Powers.Hero + s.heroIndex) : range)
                && GenSight.LineOfSight(area && chosen.IsValid ? center : p.Position, x.Position, p.Map)).ToList();
            Pawn target = chosen.Thing as Pawn;
            if (target == null && !area && chosen.IsValid)
                target = p.Map.mapPawns.AllPawnsSpawned.Where(x => x.Position == chosen.Cell && x is Pawn).Cast<Pawn>().FirstOrDefault();
            bool done = false;
            switch (s.heroIndex)
            {
                case 0:
                    foreach (var x in foes.Take(3))
                    {
                        Damage(x, p, 22, DamageDefOf.Blunt);
                        if (!x.Dead && x.stances != null)
                            x.stances.stunner.StunFor(130, p);
                        done = true;
                    }

                    break;
                case 1:
                    var wounded = target != null && target.Faction == Faction.OfPlayer ? target : (chosen.IsValid ? null : friends.FirstOrDefault(x => x.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any()));
                    if (wounded != null)
                    {
                        Heal(wounded, 24);
                        Apply(wounded, "SW_ForceWard");
                        done = true;
                    }

                    break;
                case 2:
                    foreach (var x in foes.Take(4))
                    {
                        Damage(x, p, 28, DamageDefOf.Burn);
                        done = true;
                    }

                    break;
                case 3:
                    foreach (var friend in friends.Where(x => x != p).OrderBy(x => For(x).energy).Where(x => { var st=For(x); return s.side != PathSide.None && st.side==s.side && (st.energy < Rules.MaxEnergy || st.xp < Rules.MaxXP); }).Take(Rules.MentorTargets))
                    {
                        var st = For(friend);
                        if (s.side != PathSide.None && st.side == s.side)
                        {
                            st.energy = Math.Min(100, st.energy + Rules.MentorEnergy);
                            st.xp = Math.Min(Rules.MaxXP, st.xp + Rules.MentorXP);
                            done = true;
                        }
                    }

                    break;
                case 4:
                    foreach (var friend in friends.Where(x => x.health?.hediffSet.hediffs.OfType<Hediff_Injury>().Any() == true).OrderByDescending(x => x.health.hediffSet.hediffs.OfType<Hediff_Injury>().Max(h => h.Severity)).Take(Rules.SageTargets))
                        done = Heal(friend, 16) || done;
                    break;
                case 5:
                    foreach (var x in foes.Take(2))
                    {
                        Damage(x, p, 35, DamageDefOf.Cut);
                        done = true;
                    }

                    break;
                case 6:
                    done = Apply(p, "SW_PhantomMantle") | Apply(p, "SW_ForceWard");
                    break;
                case 7:
                    if (target != null)
                    {
                        Damage(target, p, 32, DamageDefOf.Burn);
                        Apply(p, "SW_PilotFocus");
                        done = true;
                    }

                    break;
                case 8:
                    foreach (var friend in friends.OrderBy(x => x.Position.DistanceToSquared(center)).Take(Rules.CouncilTargets))
                        done |= Apply(friend, "SW_CouncilResolve");
                    if (!done) break;
                    var voice = DefDatabase<SoundDef>.GetNamedSilentFail("SW_CouncilVoice");
                    voice?.PlayOneShotOnCamera();
                    done = true;
                    break;
            }

            if (!done)
                return false;
            s.energy -= Rules.HeroCost(s.heroIndex);
            s.nextSpecial = Now + Powers.Duration(Powers.Hero + s.heroIndex, s);
            return true;
        }

        private void DroidTick(Progress s, int now)
        {
            s.mobileDroids ??= new List<Pawn>();
            s.mobileDroids.RemoveAll(p=>p is not MobileDroid d || d.Dead || d.Destroyed || d.owner!=s.pawn || d.Faction!=Faction.OfPlayer);
            // Old personal drones were integer counters. Materialize each exactly once,
            // without a second payment. Failed spawns leave the pending counter intact.
            if(now<s.nextDrone)return;
            s.nextDrone=now+Rules.MobileDroidInterval;
            foreach(DroidRole role in Enum.GetValues<DroidRole>())
            {
                while(s.PendingDroids(role)>0 && s.LiveDroids.Count()<Rules.MobileDroidLimit)
                {
                    MobileDroid d=SpawnDroid(s,role);
                    if(d==null)return;
                    s.mobileDroids.Add(d);
                    s.ConsumePending(role);
                }
            }
        }

        public bool Dance(Progress s)
        {
            if (s == null || !Active(s.pawn) || !s.pawn.Drafted || !s.pact || !Powers.CooldownReady(s, Powers.Dance, Now) || s.energy < 10)
                return false;
            s.danceUntil = Now + 360;
            s.energy -= 10;
            s.nextDance = Now + Rules.TicksPerDay / 2;
            var thought = DefDatabase<ThoughtDef>.GetNamedSilentFail("SW_SpectralDanceThought");
            if (thought != null) s.pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(thought);
            return true;
        }

        public IEnumerable<Pawn> AvailableMounts(Progress s)
        {
            if (s == null || !Active(s.pawn) || s.mount != null) return Enumerable.Empty<Pawn>();
            var p = s.pawn;
            return p.Map.mapPawns.AllPawnsSpawned.Where(a => a != p && a.Faction == Faction.OfPlayer
                && a.RaceProps.Animal && a.RaceProps.packAnimal && !a.Downed && !a.Dead
                && ModContent.Animal(a.def) && a.Position.DistanceTo(p.Position) <= 7
                && (a.playerSettings?.Master == null || a.playerSettings.Master == p)
                && states.All(x => x.mount != a))
                .OrderBy(a => a.Position.DistanceToSquared(p.Position));
        }

        public bool Mount(Progress s, Pawn animal)
        {
            if (animal == null || !AvailableMounts(s).Contains(animal)) return false;
            var p = s.pawn;
            if (!Apply(p, "SW_Mounted")) return false;
            s.mount = animal;
            // Preserve a handler and follow settings already assigned in the vanilla Animals table.
            s.assignedMountMaster = animal.playerSettings != null && animal.playerSettings.RespectsMaster && animal.playerSettings.Master == null;
            if (s.assignedMountMaster)
            {
                animal.playerSettings.Master = p;
                animal.playerSettings.followDrafted = true;
                animal.playerSettings.followFieldwork = true;
            }

            return true;
        }

        public bool Dismount(Progress s)
        {
            if (s == null) return false;
            bool hadMount = s.mount != null;
            if (s.assignedMountMaster && s.mount?.playerSettings != null && s.mount.playerSettings.Master == s.pawn)
            {
                s.mount.playerSettings.Master = null;
                s.mount.playerSettings.followDrafted = false;
                s.mount.playerSettings.followFieldwork = false;
            }
            s.assignedMountMaster = false;
            s.mount = null;
            var d = DefDatabase<HediffDef>.GetNamedSilentFail("SW_Mounted");
            var h = d == null || s.pawn?.health == null ? null : s.pawn.health.hediffSet.GetFirstHediffOfDef(d);
            if (h != null && ModContent.Own(d)) s.pawn.health.RemoveHediff(h);
            return hadMount || h != null;
        }

        private void MountTick(Progress s)
        {
            var p = s.pawn; var mount = s.mount;
            bool same = p.Spawned && mount != null && mount.Spawned && p.Map == mount.Map;
            float distance = same ? p.Position.DistanceTo(mount.Position) : float.PositiveInfinity;
            bool reassigned = mount?.playerSettings?.Master != null && mount.playerSettings.Master != p;
            if (mount == null || reassigned || !Rules.MountValid(p.Spawned, p.Faction == Faction.OfPlayer && p.IsFreeColonist, mount.Spawned, mount.Faction == Faction.OfPlayer, !mount.Dead && !mount.Downed && !mount.Destroyed, same, distance))
            {
                Dismount(s); return;
            }
            var d = DefDatabase<HediffDef>.GetNamedSilentFail("SW_Mounted");
            if (d != null && p.health != null && p.health.hediffSet.GetFirstHediffOfDef(d) == null) Apply(p,"SW_Mounted");
        }

        public override void GameComponentUpdate()
        {
            if (Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null)
                return;
            var map = Find.CurrentMap;
            foreach (var s in states)
            {
                Pawn p = s.pawn;
                if (p == null || p.Destroyed || !p.Spawned || p.Map != map || p.Dead || p.Downed || p.Faction != Faction.OfPlayer)
                    continue;
                if (s.pact && Rules.SoulLevel(s.souls) >= 2)
                {
                    bool finalRank = Rules.SoulLevel(s.souls) == 4;
                    DrawOverlay(p, finalRank ? "SoulAscendant" : "SoulHalo", Vector3.zero, finalRank ? 1.48f : 1.1f, (Now % 3600) * .1f);
                }
                // A subtle path aura appears only for selected or drafted adepts to avoid map clutter.
                if (s.discipline != ForceDiscipline.None && (p.Drafted || Find.Selector.SingleSelectedThing == p))
                {
                    string aura = s.side == PathSide.Light ? "ForceLightAura" : "ForceDarkAura";
                    float pulse = 1.16f + .035f * Mathf.Sin((Now % 3600) * .01f);
                    DrawOverlay(p, aura, Vector3.zero, pulse, 0f);
                }
                if (Now < s.danceUntil)
                {
                    float t = (360 - (s.danceUntil - Now)) / 60f;
                    float wave = Mathf.Sin(t * 7f);
                    DrawOverlay(p, "DanceHand", new Vector3(-.44f - .15f * wave, 0, .15f + .26f * Mathf.Cos(t * 7f)), .42f, 18 + wave * 45);
                    DrawOverlay(p, "DanceHand", new Vector3(.44f + .15f * wave, 0, .15f - .26f * Mathf.Cos(t * 7f)), .42f, -18 - wave * 45);
                }


            }
        }

        private static void DrawOverlay(Pawn p, string texture, Vector3 offset, float scale, float angle)
        {
            Vector3 loc = p.DrawPos + offset;
            loc.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            Material mat = MaterialPool.MatFrom("SWGAW/Effects/" + texture, ShaderDatabase.Cutout);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(loc, Quaternion.Euler(0, angle, 0), new Vector3(scale, 1, scale)), mat, 0);
        }
    }
}
