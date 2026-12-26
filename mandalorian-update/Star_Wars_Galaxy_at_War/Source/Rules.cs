using System;
using System.Collections.Generic;

namespace SWGalactic
{
    public enum PathSide
    {
        None,
        Light,
        Dark
    }

    public enum AdeptClass { Jedi, Sith, ShadowFiend, Hero }

    public enum AbilityId
    {
        Mend,
        Ward,
        Pulse,
        DarkBolt,
        Drain,
        Command,
        SoulStrike,
        Rift,
        Mantle,
        Eclipse,
        SoulSeal,
        SoulRelay
    }

    public enum TrooperRole { None, Line, Scout, Heavy, Officer }

    public enum DroidRole
    {
        Research,
        Repair,
        Combat,
        Walker,
        Probe
    }

    // Permanent combat doctrines unlocked at mastery level 3.
    // The enum is save-safe: old saves default to None.
    public enum ForceDiscipline
    {
        None,
        Guardian,
        Consular,
        Marauder,
        Inquisitor
    }

    // Save-safe personal trials: old saves default to None.
    public enum ForceTrialType
    {
        None,
        Serenity,
        Dominance,
        Echo
    }

    public static class Rules
    {
        // A complete, immutable debit plan is calculated before any map stack is changed.
        public static int[] PlanDebit(IReadOnlyList<int> stacks, int wanted)
        {
            if (stacks == null || wanted <= 0) return null;
            var plan = new int[stacks.Count];
            int remaining = wanted;
            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i] < 0) return null;
                int take = Math.Min(remaining, stacks[i]);
                plan[i] = take;
                remaining -= take;
            }
            return remaining == 0 ? plan : null;
        }
        public static List<int> NormalizeCooldowns(IReadOnlyList<int> old)
        {
            var result = new List<int>(AbilityCount);
            for (int i = 0; i < AbilityCount; i++) result.Add(old != null && i < old.Count ? Math.Max(0, old[i]) : 0);
            return result;
        }
        public static bool BallotOpen(int vote, int now, int opened) => vote == -2 && now >= opened && (long)now < (long)opened + 10 * TicksPerDay;
        public static bool MountValid(bool riderSpawned, bool riderPlayer, bool mountSpawned, bool mountPlayer, bool mountHealthy, bool sameMap, float distance) => riderSpawned && riderPlayer && mountSpawned && mountPlayer && mountHealthy && sameMap && distance >= 0 && distance <= 14;
        public static bool ValidReport(int observed, int due, string en, string ru) => observed >= 0 && (long)due-observed >= 7L*TicksPerDay && (long)due-observed <= 14L*TicksPerDay && !string.IsNullOrWhiteSpace(en) && !string.IsNullOrWhiteSpace(ru);

        public const int MobileDroidLimit = 3;
        public const int TrooperRecruitInterval = 5 * TicksPerDay;
        public const int MandalorianBoostCooldown = 2400;
        public const int MandalorianPulseCooldown = 3000;
        public const int MandalorianPulseStun = 180;
        public const float MandalorianBoostRange = 8f, MandalorianPulseRange = 10f;
        public static int MandalorianRaidCeiling(int era) => era < 2 ? 260 : era < 4 ? 420 : era < 6 ? 620 : 800;
        public static bool MandalorianAbilityReady(bool active, bool drafted, bool geared, int now, int next) =>
            active && drafted && geared && now >= next;
        public const int TrooperRallyCooldown = 3600;
        public const int TrooperRallyDuration = 1800;
        public const int TrooperRallyTargets = 5;
        public const float TrooperRallyRange = 8f, TrooperRallyRadius = 4f;
        public static TrooperRole TrooperKindRole(string kind) => kind switch {
            "SW_TrooperLine"=>TrooperRole.Line, "SW_TrooperScout"=>TrooperRole.Scout, "SW_TrooperHeavy"=>TrooperRole.Heavy,
            "SW_TrooperOfficer"=>TrooperRole.Officer, _=>TrooperRole.None
        };
        public static string TrooperKind(TrooperRole role) => role switch {
            TrooperRole.Line=>"SW_TrooperLine", TrooperRole.Scout=>"SW_TrooperScout", TrooperRole.Heavy=>"SW_TrooperHeavy", TrooperRole.Officer=>"SW_TrooperOfficer", _=>null };
        public static string TrooperWeapon(TrooperRole role) => role switch {
            TrooperRole.Line=>"SW_TrooperLineRifle", TrooperRole.Scout=>"SW_TrooperScoutCarbine", TrooperRole.Heavy=>"SW_TrooperHeavyRepeater", TrooperRole.Officer=>"SW_TrooperOfficerPistol", _=>null };
        public static string TrooperArmor(TrooperRole role) => role switch {
            TrooperRole.Line or TrooperRole.Officer=>"SW_TrooperLineArmor", TrooperRole.Scout=>"SW_TrooperScoutArmor", TrooperRole.Heavy=>"SW_TrooperHeavyArmor", _=>null };
        public static string TrooperHelmet(TrooperRole role) => role switch {
            TrooperRole.Line=>"SW_TrooperLineHelmet", TrooperRole.Scout=>"SW_TrooperScoutHelmet", TrooperRole.Heavy=>"SW_TrooperHeavyHelmet", TrooperRole.Officer=>"SW_TrooperOfficerHelmet", _=>null };
        public static string TrooperName(TrooperRole role) => role switch {
            TrooperRole.Line=>"Штурмовик", TrooperRole.Scout=>"Разведчик", TrooperRole.Heavy=>"Тяжёлый штурмовик", TrooperRole.Officer=>"Офицер", _=>"" };
        public static string TrooperDescription(TrooperRole role) => role switch {
            TrooperRole.Line=>"Универсальная пехота: винтовка «Дозор», три импульса, 29 клеток, средняя броня.",
            TrooperRole.Scout=>"Дальняя стрельба (38 клеток) из карабина «Горизонт», лёгкая броня и высокая мобильность. Штатные приказы пешки.",
            TrooperRole.Heavy=>"Повторитель «Бастион» выстреливает пять импульсов с дальностью 25 клеток. Усиленная броня, медленное движение.",
            TrooperRole.Officer=>"Пистолет «Сигнал», связь и командование. Умение «Боевой приказ» поддерживает до пяти своих штурмовиков на 30 секунд.",
            _=>"" };
        public static int TrooperPrice(TrooperRole role) => role switch {
            TrooperRole.Line=>1950, TrooperRole.Scout=>1850, TrooperRole.Heavy=>3650, TrooperRole.Officer=>2100, _=>0 };
        public static string TrooperResearch(TrooperRole role) => role switch {
            TrooperRole.Line or TrooperRole.Scout=>"SW_BlasterEngineering", TrooperRole.Heavy or TrooperRole.Officer=>"SW_WarEngineering", _=>null };
        public static int TrooperShooting(TrooperRole role) => role switch { TrooperRole.Line=>8, TrooperRole.Scout=>10, TrooperRole.Heavy=>9, TrooperRole.Officer=>8, _=>0 };
        public static bool CanHireTrooper(TrooperRole role, bool home, bool research, int now, int next, int silver) =>
            TrooperKind(role)!=null && home && research && now>=next && silver>=TrooperPrice(role);
        public static bool CanRally(TrooperRole role,bool active,bool drafted,int now,int next) =>
            role==TrooperRole.Officer && active && drafted && now>=next;
        // Hero array order is persisted; mapping changes only future arrivals. Old ship defs remain.
        public static string HeroShip(int hero) => hero switch {
            0 or 5=>"SW_ShipDarkWingIncoming", 1=>"SW_ShipExplorerIncoming", 2=>"SW_ShipCrimsonIncoming",
            3 or 4 or 8=>"SW_ShipEnvoyIncoming", 6=>"SW_ShipCourierIncoming", 7=>"SW_ShipSmugglerIncoming", _=>null };
        public static string ShipTexture(string id) => id switch {
            "SW_ShipSmugglerIncoming"=>"SWGAW/Ships/Smuggler", "SW_ShipDarkWingIncoming"=>"SWGAW/Ships/DarkWing",
            "SW_ShipCrimsonIncoming"=>"SWGAW/Ships/Crimson", "SW_ShipExplorerIncoming"=>"SWGAW/Ships/Explorer",
            "SW_ShipEnvoyIncoming"=>"SWGAW/Ships/Envoy", "SW_ShipCourierIncoming"=>"SWGAW/Ships/Courier", _=>null };
        public static int ShipClearance(string id) => id=="SW_ShipSmugglerIncoming" || id=="SW_ShipCrimsonIncoming" || id=="SW_ShipEnvoyIncoming" ? 3 : 2;
        public static bool LandingClear(int radius,Func<int,int,bool> cell) {
            if(radius<1 || radius>4 || cell==null)return false;
            for(int x=-radius;x<=radius;x++)for(int z=-radius;z<=radius;z++)
                if(!cell(x,z))return false;
            return true;
        }
        public const int MobileDroidInterval = 900; // legacy migration timer
        public const int ExpeditionPrice = 650;
        public const int ExpeditionInterval = 5 * TicksPerDay;
        public const int SoulRelayTransfer = 25;
        public const int SoulRelayThreshold = 85;
        public const int EclipseTargets = 6;
        public const int MentorTargets = 3;
        public const int MentorEnergy = 20;
        public const int MentorXP = 10;
        public const int SageTargets = 5;
        public const int CouncilTargets = 8;
        public static int HeroCost(int index) => index switch { 0=>40,1=>35,2=>45,3=>40,4=>40,5=>35,6=>40,7=>30,8=>25,_=>40 };
        public static int AnimalPrice(string kind) => kind switch
        {
            "SW_KindDunehorn"=>400, "SW_KindSandskink"=>350,"SW_KindFroststrider"=>375,
            "SW_KindGravtusk"=>750,"SW_KindSnowclaw"=>600,"SW_KindSparkcat"=>180,
            "SW_KindBantha"=>750,"SW_KindTauntaun"=>500,"SW_KindDewback"=>700,
            "SW_KindNexu"=>650,"SW_KindRancor"=>2800,"SW_KindVaractyl"=>900,_=>0
        };
        public static int MobileActionInterval(DroidRole role) => role switch { DroidRole.Combat=>300,DroidRole.Walker=>300,_=>750 };
        public const int ProbeRadius = 9;
        public const float ProbeDamageMultiplier = 1.2f;
        public const float MobileResearchProgress = 3f;
        public const int MobileBuildingRepair = 5;
        public const int MobilePawnRepair = 4;
        public const float StationResearchProgress = 2.5f;
        public static int StationActionInterval(DroidRole role) => MobileArmed(role) ? 500 : StationInterval;
        public static int StationDamage(DroidRole role) => role==DroidRole.Walker?15:role==DroidRole.Combat?9:0;
        public static string DroidModule(DroidRole role) => role switch
        {
            DroidRole.Research => "SW_ResearchDroid", DroidRole.Repair => "SW_RepairDroid",
            DroidRole.Combat => "SW_CombatDroid", DroidRole.Walker => "SW_WalkerDroid",
            DroidRole.Probe => "SW_ProbeDroid", _ => null
        };
        public static string DroidKind(DroidRole role) => role switch
        { DroidRole.Research=>"SW_MobileKindResearch", DroidRole.Repair=>"SW_MobileKindRepair",
            DroidRole.Combat=>"SW_MobileKindCombat", DroidRole.Walker=>"SW_MobileKindWalker",
            DroidRole.Probe=>"SW_MobileKindProbe", _=>null };
        public static bool MobileArmed(DroidRole role) => role == DroidRole.Combat || role == DroidRole.Walker;
        public static float MobileRange(DroidRole role) => role == DroidRole.Walker ? 12 : role == DroidRole.Combat ? 10 : role == DroidRole.Repair ? 12 : 0;
        public static int MobileDamage(DroidRole role) => role == DroidRole.Walker ? 14 : role == DroidRole.Combat ? 9 : 0;
        public static float MobileDamage(DroidRole role,bool marked) => MobileDamage(role) * (marked ? ProbeDamageMultiplier : 1f);
        public static bool DroidDeployAllowed(int count, DroidRole role, bool research, bool war) =>
            count >= 0 && count < MobileDroidLimit && DroidModule(role) != null && research && (role != DroidRole.Walker || war);
        public const int StationInterval = 1000;
        public static bool StationReady(bool power, int now, int next) => power && now >= next;
        public static DroidRole StationRole(string name)
        {
            switch (name)
            {
                case "SW_StationRepair": return DroidRole.Repair;
                case "SW_StationCombat": return DroidRole.Combat;
                case "SW_StationWalker": return DroidRole.Walker;
                default: return DroidRole.Research;
            }
        }
        public static bool CanClaimSoulLook(bool pact, int souls, bool ascended, bool alreadyClaimed) => pact && !alreadyClaimed && (!ascended || souls >= MaxSouls);
        public const int TicksPerDay = 60000;
        // Intro is exactly 302 numbered frames at 15 frames/s.
        public const int IntroFrameCount = 302;
        public const int IntroFramesPerSecond = 15;
        public const double IntroDuration = (double)IntroFrameCount / IntroFramesPerSecond;
        public static int IntroFrameAt(double elapsedSeconds) =>
            Math.Min(IntroFrameCount - 1, (int)(Math.Clamp(elapsedSeconds, 0d, IntroDuration) * IntroFramesPerSecond));
        public static string IntroFramePath(int index) => "SWGAW/Intro/" +
            index.ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
        // One in-game hour of actual vanilla meditation is required for a training reward.
        public const int MeditationTrainingTicks = 2500;
        public const int MeditationTrainingEnergyCost = 15;
        public const int MeditationTrainingSelfXP = 35;
        public const int MeditationTrainingMentorXP = 65;
        public const int MeditationMentorRadius = 8;
        public const int ForceTrialGoal = 3;
        public const int ForceTrialDuration = 8 * TicksPerDay;
        public const int ForceTrialCooldown = 14 * TicksPerDay;
        public const int ForceComboWindow = 1800;
        public const int ForceComboThreshold = 3;
        public const int ForceComboEnergyRefund = 12;
        public static int AbilityCount => Enum.GetValues(typeof(AbilityId)).Length;
        public const int MaxSouls = 100;
        public static bool HasProfile(AdeptClass profile, PathSide side, bool pact, int hero) => profile switch
        {
            AdeptClass.Jedi => side == PathSide.Light,
            AdeptClass.Sith => side == PathSide.Dark,
            AdeptClass.ShadowFiend => pact,
            AdeptClass.Hero => side == PathSide.None && !pact && hero >= 0,
            _ => false
        };
        public static bool ProfileAbility(AdeptClass profile, AbilityId ability) =>
            Enum.IsDefined(typeof(AbilityId), ability) && (profile switch
            {
                AdeptClass.Jedi => RequiredSide(ability) == PathSide.Light,
                AdeptClass.Sith => RequiredSide(ability) == PathSide.Dark,
                AdeptClass.ShadowFiend => IsSoul(ability),
                _ => false
            });
        public static ForceTrialType ProfileTrial(AdeptClass profile) => profile switch
        {
            AdeptClass.Jedi => ForceTrialType.Serenity,
            AdeptClass.Sith => ForceTrialType.Dominance,
            AdeptClass.ShadowFiend => ForceTrialType.Echo,
            _ => ForceTrialType.None
        };
        // One shared gate for the quick command and every training menu.
        public static bool TrainingEligible(PathSide side, int xp, bool active, bool drafted, bool meditating,
            int now, int next, bool paid, int energy, bool serenity) =>
            active && !drafted && side != PathSide.None &&
            ((xp < MaxXP && now >= next && (meditating || paid || energy >= MeditationTrainingEnergyCost))
                || (serenity && (xp >= MaxXP || now < next)));

        public const int SoulPracticePerCast = 10;
        public const int SoulPracticePerTrial = 30;
        public const int AutoMantleReserve = 30;
        public const int HolocronStudyCooldown = 3 * TicksPerDay;
        public static int InitialSoulPractice(bool pact, int souls) => pact ? Clamp(souls, 0, MaxSouls) * 2 : 0;
        public static int SoulPracticeGain(int current, int gain) => (int)Math.Min(MaxXP, (long)Clamp(current, 0, MaxXP) + Math.Max(0, gain));
        public static int SoulPracticeFromKills(int animals, int humans, int slaughter) =>
            (int)Math.Min(MaxXP, 2L * (Math.Max(Math.Max(0, animals), Math.Max(0, slaughter)) + 2L * Math.Max(0, humans)));
        public static int SoulCost(int cost, int practice, AbilityId ability) =>
            IsSoul(ability) && Level(practice) >= 2 ? Math.Max(5, cost - 3) : cost;
        public static int SoulCooldown(int ticks, int practice, AbilityId ability) =>
            IsSoul(ability) && Level(practice) >= 3 ? (int)(ticks * 9L / 10) : ticks;
        public static float SoulDamage(float damage, int practice, AbilityId ability) =>
            IsSoul(ability) && Level(practice) >= 4 ? damage * 1.15f : damage;
        public static int SoulStrikeHeal(int practice) => Level(practice) >= 5 ? 6 : 0;
        public static bool CanAutoMantle(bool enabled, bool active, bool drafted, bool qualified, bool hasMantle, bool threat, int energy, int cost, int now, int next) =>
            enabled && active && drafted && qualified && !hasMantle && threat && energy >= cost + AutoMantleReserve && now >= next;
        public static bool TrialAvailable(PathSide side, bool pact, ForceTrialType trial) =>
            trial == ForceTrialType.Serenity ? side == PathSide.Light :
            trial == ForceTrialType.Dominance ? side == PathSide.Dark : trial == ForceTrialType.Echo && pact;
        public static bool CanStudyHolocron(PathSide side, bool sith, bool pact, int xp, int practice) =>
            side != PathSide.None && (!sith || side == PathSide.Dark) &&
            (xp < MaxXP || (sith && pact && practice < MaxXP));
        public const int MaxXP = 600;
        public const int MaxEnergy = 100;
        public const int PendingLimit = 64;
        public const int ArchiveLimit = 20;
        public static bool WindowOpen(bool enabled, int now, int deadline) => enabled && (deadline <= 0 || now < deadline);
        public static bool CanAwaken(bool enabled, int now, int deadline, PathSide current, PathSide desired, int nextSwitch) => WindowOpen(enabled, now, deadline) && CanChoose(current, desired) && now >= nextSwitch;
        public static bool CanAcceptGift(int now, int expiry, bool hasPact) => expiry > 0 && now < expiry && !hasPact;
        public static int RetrospectiveObserved(int now, int reviewDays) => checked(now + Clamp(reviewDays, 35, 55) * TicksPerDay);
        public static bool CanQueueReport(int count) => count >= 0 && count < PendingLimit;
        public static int ArchiveTrimCount(int count) => Math.Max(0, count - ArchiveLimit);
        public static int EnvoyGoodwillDelta(int current, bool peace) => peace ? Math.Max(0, 75 - Clamp(current, -100, 100)) : Math.Min(0, -100 - Clamp(current, -100, 100));
        public const int OfferDuration = 10 * TicksPerDay;
        public static int Clamp(int x, int min, int max) => Math.Max(min, Math.Min(max, x));
        public static int Level(int xp) => xp >= 600 ? 5 : xp >= 350 ? 4 : xp >= 180 ? 3 : xp >= 80 ? 2 : 1;
        public static int SoulLevel(int souls) => souls >= 100 ? 4 : souls >= 50 ? 3 : souls >= 20 ? 2 : 1;
        public static bool DisciplineMatches(PathSide side, ForceDiscipline discipline) =>
            side == PathSide.Light
                ? discipline == ForceDiscipline.Guardian || discipline == ForceDiscipline.Consular
                : side == PathSide.Dark
                    && (discipline == ForceDiscipline.Marauder || discipline == ForceDiscipline.Inquisitor);

        public static string DisciplineName(ForceDiscipline discipline) => discipline switch
        {
            ForceDiscipline.Guardian => "Страж Света",
            ForceDiscipline.Consular => "Консул Света",
            ForceDiscipline.Marauder => "Мародёр Тьмы",
            ForceDiscipline.Inquisitor => "Инквизитор Тьмы",
            _ => "Не выбрана"
        };

        public static string DisciplineDescription(ForceDiscipline discipline) => discipline switch
        {
            ForceDiscipline.Guardian => "Сосредоточен на удержании линии: Эгида перезаряжается быстрее, а Ударная волна поражает больше врагов и дольше оглушает.",
            ForceDiscipline.Consular => "Мастер поддержки: Исцеление восстанавливает больше ран, а Исцеление и Эгида требуют меньше энергии.",
            ForceDiscipline.Marauder => "Агрессивный боец: тёмные атакующие способности наносят больше урона.",
            ForceDiscipline.Inquisitor => "Охотник за адептами: Захват и Печать эха сильнее контролируют отмеченные цели.",
            _ => "На третьем уровне мастерства можно выбрать одну постоянную специализацию."
        };

        public static int DisciplineCost(int baseCost, ForceDiscipline discipline, AbilityId ability) =>
            discipline == ForceDiscipline.Consular && (ability == AbilityId.Mend || ability == AbilityId.Ward)
                ? Math.Max(5, baseCost - 5) : baseCost;

        public static int DisciplineCooldown(int baseTicks, ForceDiscipline discipline, AbilityId ability) =>
            discipline == ForceDiscipline.Guardian && ability == AbilityId.Ward ? baseTicks * 4 / 5 : baseTicks;

        public static float DisciplineDamage(float baseDamage, ForceDiscipline discipline, AbilityId ability) =>
            ((discipline == ForceDiscipline.Marauder
                && (ability == AbilityId.DarkBolt || ability == AbilityId.Drain || ability == AbilityId.Rift || ability == AbilityId.Eclipse))
             || (discipline == ForceDiscipline.Inquisitor && ability == AbilityId.SoulSeal))
                ? baseDamage * 1.2f : baseDamage;

        public static int DisciplineTargets(int baseTargets, ForceDiscipline discipline, AbilityId ability) =>
            discipline == ForceDiscipline.Guardian && ability == AbilityId.Pulse ? Math.Max(baseTargets, 8) : baseTargets;

        public static int DisciplineStunTicks(int baseTicks, ForceDiscipline discipline, AbilityId ability) =>
            discipline == ForceDiscipline.Guardian && ability == AbilityId.Pulse ? baseTicks * 3 / 2
            : discipline == ForceDiscipline.Inquisitor && (ability == AbilityId.Command || ability == AbilityId.Eclipse) ? baseTicks * 3 / 2
            : baseTicks;

        public static int DisciplineExtraStunTicks(ForceDiscipline discipline, AbilityId ability) =>
            discipline == ForceDiscipline.Inquisitor && ability == AbilityId.SoulSeal ? 120 : 0;

        public static ForceTrialType TrialFor(PathSide side, bool pact) =>
            side == PathSide.Light ? ForceTrialType.Serenity
            : side == PathSide.Dark ? ForceTrialType.Dominance
            : pact ? ForceTrialType.Echo : ForceTrialType.None;

        public static int TrialTarget(ForceTrialType type) =>
            type == ForceTrialType.Serenity ? MeditationTrainingTicks : ForceTrialGoal;

        public static string TrialName(ForceTrialType type) => type switch
        {
            ForceTrialType.Serenity => "Испытание спокойствия",
            ForceTrialType.Dominance => "Испытание господства",
            ForceTrialType.Echo => "Испытание эха",
            _ => "Нет активного испытания"
        };

        public static string TrialDescription(ForceTrialType type) => type switch
        {
            ForceTrialType.Serenity => "Проведите один игровой час в настоящей медитации. Засчитывается только фактическая работа медитации, а не ожидание рядом с объектом.",
            ForceTrialType.Dominance => "Успешно примените три боевые способности тёмного пути. Попадания по нескольким врагам одним применением считаются за один шаг.",
            ForceTrialType.Echo => "Успешно примените три способности ветви душ. Энергия расходуется только при успешном применении.",
            _ => "Выберите путь Силы или заключите договор душ."
        };

        public static bool TrialCastMatches(ForceTrialType type, AbilityId ability) =>
            type == ForceTrialType.Dominance
                ? ability == AbilityId.DarkBolt || ability == AbilityId.Drain || ability == AbilityId.Command
                    || ability == AbilityId.Rift || ability == AbilityId.Eclipse || ability == AbilityId.SoulSeal
                : type == ForceTrialType.Echo && IsSoul(ability);

        public static bool TrialExpired(ForceTrialType type, int now, int deadline, bool rewardReady) =>
            type != ForceTrialType.None && !rewardReady && deadline > 0 && now >= deadline;

        public static int NextComboCount(int current, int now, int lastCastTick) =>
            lastCastTick >= 0 && now >= lastCastTick && now - lastCastTick <= ForceComboWindow
                ? Math.Min(ForceComboThreshold, Math.Max(0, current) + 1)
                : 1;

        public static int GainSouls(int current, int animals, int humans, int slaughter = 0)
        {
            // Records differ by game version; slaughter is credited only to the extent it exceeds kill accounting.
            long animalCredit = Math.Max(Math.Max(0, animals), Math.Max(0, slaughter));
            return (int)Math.Min(MaxSouls, (long)Math.Max(0, current) + animalCredit + 2L * Math.Max(0, humans));
        }

        public static bool CanChoose(PathSide current, PathSide desired) => current == PathSide.None && (desired == PathSide.Light || desired == PathSide.Dark);
        public static bool IsSoul(AbilityId a) => a >= AbilityId.SoulStrike;
        public static PathSide RequiredSide(AbilityId a) => a <= AbilityId.Pulse ? PathSide.Light : a <= AbilityId.Command ? PathSide.Dark : PathSide.None;
        public static int NeedRank(AbilityId a)
        {
            switch (a)
            {
                case AbilityId.Mend:
                case AbilityId.DarkBolt:
                case AbilityId.SoulStrike:
                    return 1;
                case AbilityId.Ward:
                case AbilityId.Drain:
                case AbilityId.Rift:
                case AbilityId.SoulSeal:
                    return 2;
                case AbilityId.Pulse:
                case AbilityId.Command:
                case AbilityId.Mantle:
                case AbilityId.SoulRelay:
                    return 3;
                default:
                    return 4;
            }
        }

        public static int Cost(AbilityId a)
        {
            switch (a)
            {
                case AbilityId.Mend:
                    return 25;
                case AbilityId.Ward:
                    return 30;
                case AbilityId.Pulse:
                    return 40;
                case AbilityId.DarkBolt:
                case AbilityId.SoulSeal:
                    return 20;
                case AbilityId.Drain:
                    return 30;
                case AbilityId.Command:
                    return 25;
                case AbilityId.SoulStrike:
                    return 20;
                case AbilityId.Rift:
                    return 30;
                case AbilityId.Mantle:
                    return 35;
                case AbilityId.SoulRelay:
                    return 28;
                default:
                    return 50;
            }
        }

        public static int Cooldown(AbilityId a) => (a == AbilityId.Eclipse ? 3600 : a == AbilityId.Ward || a == AbilityId.Mantle || a == AbilityId.SoulRelay ? 2400 : a == AbilityId.Pulse ? 1800 : a == AbilityId.Command ? 1500 : 900);
        public static bool Qualified(AbilityId a, PathSide side, int xp, bool pact, int souls) => IsSoul(a) ? pact && SoulLevel(souls) >= NeedRank(a) : side == RequiredSide(a) && Level(xp) >= NeedRank(a);
        public static bool CanCast(AbilityId a, PathSide side, int xp, bool pact, int souls, int energy, int now, int next) => Qualified(a, side, xp, pact, souls) && energy >= Cost(a) && now >= next;
        public static int ReportDue(int observed, int delayDays) => checked(observed + Clamp(delayDays, 7, 14) * TicksPerDay);
        public static bool Due(int now, int due) => now >= due;
        public static int DaysOld(int now, int observed) => Math.Max(0, (now - observed) / TicksPerDay);
        public static bool OfferExpired(int now, int expires) => now >= expires;
    }
}
