using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace SWGalactic
{
    public sealed class GalacticContract : IExposable
    {
        public string factionDef;
        public int kind = -1;
        public int expiry;

        public void ExposeData()
        {
            Scribe_Values.Look(ref factionDef, "swContractFaction");
            Scribe_Values.Look(ref kind, "swContractKind", -1);
            Scribe_Values.Look(ref expiry, "swContractExpiry");
        }
    }

    // All campaign deadlines are absolute game ticks and survive save/load.
    public sealed partial class GalacticGame
    {
        public bool startChoice, startAnnounced;
        public int startDeadline, giftUntil, nextGift, giftsAccepted;
        public int nextEnvoy, envoyUntil;
        public bool envoyResolved;
        public int observedMap = -1, observedColonists = -1, observedHostiles = -1;
        public int deliveredReports;
        public List<DelayedReport> reportArchive = new List<DelayedReport>();
        public GalacticContract activeContract;
        public int nextContract;
        // Imperial stormtrooper reprisals are deliberately rare and save-persistent.
        public int nextImperialRaid;
        public int nextMandalorianRaid;

        private void ExposeCampaign()
        {
            Scribe_Values.Look(ref startChoice, "swStartChoice");
            Scribe_Values.Look(ref startAnnounced, "swStartAnnounced");
            Scribe_Values.Look(ref startDeadline, "swStartDeadline");
            Scribe_Values.Look(ref giftUntil, "swGiftUntil");
            Scribe_Values.Look(ref nextGift, "swNextGift");
            Scribe_Values.Look(ref giftsAccepted, "swGiftsAccepted");
            Scribe_Values.Look(ref nextEnvoy, "swNextEnvoy");
            Scribe_Values.Look(ref envoyUntil, "swEnvoyUntil");
            Scribe_Values.Look(ref envoyResolved, "swEnvoyResolved");
            Scribe_Values.Look(ref observedMap, "swObservedMap", -1);
            Scribe_Values.Look(ref observedColonists, "swObservedColonists", -1);
            Scribe_Values.Look(ref observedHostiles, "swObservedHostiles", -1);
            Scribe_Values.Look(ref deliveredReports, "swDeliveredReports");
            Scribe_Collections.Look(ref reportArchive, "swReportArchive", LookMode.Deep);
            Scribe_Deep.Look(ref activeContract, "swActiveContract");
            Scribe_Values.Look(ref nextContract, "swNextContract");
            Scribe_Values.Look(ref nextImperialRaid, "swNextImperialRaid");
            Scribe_Values.Look(ref nextMandalorianRaid, "swNextMandalorianRaid");
            ExposePolitics();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                reportArchive = reportArchive ?? new List<DelayedReport>();
                reportArchive.RemoveAll(x => x == null || !Rules.ValidReport(x.observed, x.due, x.en, x.ru));
                int trim = Rules.ArchiveTrimCount(reportArchive.Count);
                if (trim > 0) reportArchive.RemoveRange(0, trim);
                if (activeContract != null && (string.IsNullOrWhiteSpace(activeContract.factionDef)
                    || !PoliticsRules.IsValidContract(activeContract.kind) || activeContract.expiry <= 0))
                    activeContract = null;
                nextContract = Math.Max(0, nextContract);
            }
        }

        private void OpenNewCampaign()
        {
            startChoice = true;
            startAnnounced = false;
            startDeadline = 0;
            nextGift = Now + Rand.RangeInclusive(10, 16) * Rules.TicksPerDay;
        }

        public bool StartingChoiceAvailable => Rules.WindowOpen(startChoice, Now, startDeadline);
        public bool GiftAvailable => giftUntil > 0 && Now < giftUntil;

        public bool StartPath(Progress s, PathSide side)
        {
            if (s == null || !Active(s.pawn) || !s.pawn.Map.IsPlayerHome || !Rules.CanAwaken(startChoice, Now, startDeadline, s.side, side, s.nextSwitch))
                return false;
            startChoice = false;
            SetPath(s, side);
            Notice(T("An ancient relic awakened the Force in your founder.", "Древний реликт пробудил Силу в основателе колонии."), s.pawn);
            return true;
        }

        public bool SkipStart()
        {
            if (!StartingChoiceAvailable) return false;
            startChoice = false;
            return true;
        }

        public bool AcceptGift(Progress s)
        {
            if (s == null || !Active(s.pawn) || !s.pawn.Map.IsPlayerHome || !Rules.CanAcceptGift(Now, giftUntil, s.pact))
                return false;
            giftUntil = 0;
            giftsAccepted++;
            BeginPact(s);
            Apply(s.pawn, "SW_PhantomMantle");
            Letter(T("Gift of the Hollow", "Дар демонов"), s.pawn.LabelShort + T(" accepted the mysterious pact. The Force path remains intact.", " принял таинственный дар. Путь Силы сохраняется. Открыта ветка душ."), s.pawn.Map);
            return true;
        }

        public bool RefuseGift()
        {
            if (!GiftAvailable) return false;
            giftUntil = 0;
            return true;
        }

        private void BeginPact(Progress s)
        {
            Baseline(s);
            s.pact = true;
            s.souls = 0;
            s.soulPractice = 0;
            s.autoSoulMantle = false;
            SyncSoulRank(s);
            QueueReport(Now, s.pawn.LabelShort + " sealed a soul pact. Intelligence suspects a dramatic career change.", s.pawn.LabelShort + " заключил договор душ. Разведка подозревает кардинальную смену профессии.");
            QueueReport(Rules.RetrospectiveObserved(Now, Rand.RangeInclusive(35, 55)),
                "A newly reviewed old record says " + s.pawn.LabelShort + " accepted a demon's gift. This is apparently breaking news.",
                "Изучили старые документы: " + s.pawn.LabelShort + " получил дар демонов. Срочная новость, судя по всему.");
        }

        private void SetPath(Progress s, PathSide side)
        {
            s.side = side;
            s.discipline = ForceDiscipline.None;
            s.xp = 0;
            s.nextTraining = 0;
            s.meditationTrainingTicks = 0;
            s.meditationMentor = null;
            s.meditationCostPaid = false;
            s.trialType = ForceTrialType.None;
            s.trialProgress = 0;
            s.trialDeadline = 0;
            s.trialRewardReady = false;
            s.forceCombo = 0;
            s.lastForceCastTick = -1;
            string name = s.pawn.LabelShort;
            string pathEn = side == PathSide.Light ? "Light" : "Dark";
            string pathRu = side == PathSide.Light ? "Света" : "Тьмы";
            QueueReport(Now, name + " chose the " + pathEn + " path of the Force.", name + " избрал путь " + pathRu + ".");
            QueueReport(Rules.RetrospectiveObserved(Now, Rand.RangeInclusive(35, 55)), "A months-old record was finally reviewed. " + name + " chose the " + pathEn + " path. Headquarters demands an immediate reaction to this ancient news.",
                "Наконец изучили старый архив. " + name + " избрал путь " + pathRu + ". Штаб требует немедленно отреагировать на эту давнюю новость.");
        }

        private void QueueReport(int observed, string en, string ru)
        {
            if (!Rules.CanQueueReport(reports.Count)) return;
            reports.Add(new DelayedReport { observed = observed, due = Rules.ReportDue(observed, Rand.RangeInclusive(7, 14)), en = en, ru = ru });
        }

        private void ArchiveReport(DelayedReport r)
        {
            deliveredReports++;
            reportArchive.Add(r);
            int trim = Rules.ArchiveTrimCount(reportArchive.Count);
            if (trim > 0) reportArchive.RemoveRange(0, trim);
        }

        private void CampaignTick(Map home, int now)
        {
            if (startChoice && !startAnnounced)
            {
                startAnnounced = true;
                startDeadline = now + 3 * Rules.TicksPerDay;
                Letter(T("A founder's choice", "Выбор основателя"), T("For 3 days, open Galaxy → Force to awaken one starting colonist to Light or Dark for free. Or decline and progress normally.", "В течение трёх дней откройте Галактика → Сила: один основатель может бесплатно избрать Свет или Тьму. Можно отказаться и развиваться обычно."), home);
            }
            if (startChoice && !StartingChoiceAvailable) startChoice = false;
            if (nextGift <= 0) nextGift = now + Rand.RangeInclusive(10, 16) * Rules.TicksPerDay;
            if (giftUntil > 0 && !GiftAvailable) giftUntil = 0;
            if (now >= nextGift)
            {
                if (Colonists().Any(p => Active(p) && p.Map == home && !For(p).pact))
                {
                    giftUntil = now + 10 * Rules.TicksPerDay;
                    Letter(T("Gift of demons", "Дар демонов"), T("A spectral emissary offers one willing colonist a pact. Open Galaxy → Souls within ten days; no research or crystal needed.", "Призрачный посланник предлагает одному желающему заключить договор. В течение десяти дней откройте Галактика → Души. Исследование и призма не нужны."), home);
                }
                nextGift = now + Rand.RangeInclusive(25, 35) * Rules.TicksPerDay;
            }
            EnvoyTick(home, now);
            ContractTick(home, now);
            ImperialRaidTick(home, now);
            MandalorianRaidTick(home, now);
            PoliticsTick(home, now);
            int colonists = home.mapPawns.FreeColonistsCount;
            int hostiles = home.mapPawns.AllPawnsSpawned.Count(p => p.HostileTo(Faction.OfPlayer) && !p.Dead && !p.Downed);
            if (observedMap == home.uniqueID && observedColonists >= 0)
            {
                if (colonists != observedColonists)
                    QueueReport(now, "Population changed from " + observedColonists + " to " + colonists + ". A full committee was convened.", "Население изменилось: " + observedColonists + " → " + colonists + ". Созвали целую комиссию.");
                if (observedHostiles == 0 && hostiles > 0)
                    QueueReport(now, "Hostiles detected near the colony (" + hostiles + "). Urgent dispatch. Please do not panic until this letter arrives.", "Замечены противники у колонии (" + hostiles + "). Срочная депеша. Просьба не паниковать до доставки письма.");
                if (observedHostiles > 0 && hostiles == 0)
                    QueueReport(now, "No active hostile pawns remain on the map. Intelligence is considering whether to send reinforcements anyway.", "На карте больше нет активных противников. Разведка всё ещё обсуждает отправку подкрепления.");
            }
            observedMap = home.uniqueID;
            observedColonists = colonists;
            observedHostiles = hostiles;
        }


        // A single, save-persistent Imperial reprisal check. The long cooldown prevents
        // repeated raids; the point ceiling follows the mod's research era, not colony wealth.
        private void ImperialRaidTick(Map home, int now)
        {
            if (home == null || !home.IsPlayerHome) return;
            if (nextImperialRaid <= 0)
            {
                nextImperialRaid = now + Rand.RangeInclusive(18, 24) * Rules.TicksPerDay;
                return;
            }
            if (now < nextImperialRaid) return;

            Faction empire = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f =>
                f != null && !f.defeated && f.def != null && f.def.defName == "SW_FactionDominion");
            if (empire == null)
            {
                nextImperialRaid = now + 10 * Rules.TicksPerDay;
                return;
            }
            if (empire.PlayerGoodwill > -50)
            {
                nextImperialRaid = now + Rand.RangeInclusive(4, 7) * Rules.TicksPerDay;
                return;
            }
            // No attacks during the opening days or against a one-person starting camp.
            if (now < 14 * Rules.TicksPerDay || home.mapPawns.FreeColonistsCount < 3)
            {
                nextImperialRaid = now + 5 * Rules.TicksPerDay;
                return;
            }

            int researchEra = 0;
            if (HasResearch("SW_BlasterEngineering")) researchEra++;
            if (HasResearch("SW_WarEngineering")) researchEra++;
            if (HasResearch("SW_DroidEngineering")) researchEra++;
            if (HasResearch("SW_SpaceLogistics")) researchEra++;
            if (HasResearch("SW_MaterialEngineering")) researchEra++;
            if (HasResearch("SW_LightsaberEngineering")) researchEra++;

            float eraCeiling = researchEra < 2 ? 300f
                : researchEra < 4 ? 480f
                : researchEra < 6 ? 700f : 900f;
            float raidPoints = Rand.Range(eraCeiling * 0.82f, eraCeiling) * PoliticsRules.RaidMultiplier(empire.PlayerGoodwill);

            // A neutral faction at -50 cannot always produce a hostile raid. The reprisal itself
            // therefore declares open hostilities; restore goodwill if raid generation fails.
            int oldGoodwill = empire.PlayerGoodwill;
            int hostilityDelta = -75 - oldGoodwill;
            if (hostilityDelta < 0 && !empire.CanChangeGoodwillFor(Faction.OfPlayer, hostilityDelta))
            {
                nextImperialRaid = now + 10 * Rules.TicksPerDay;
                return;
            }
            if (hostilityDelta < 0)
                empire.TryAffectGoodwillWith(Faction.OfPlayer, hostilityDelta, true, true);

            IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, home);
            parms.faction = empire;
            parms.points = raidPoints;
            bool launched = ImperialRaidComposition.TryExecute(parms);
            if (!launched && hostilityDelta < 0)
                empire.TryAffectGoodwillWith(Faction.OfPlayer, -hostilityDelta, true, true);

            nextImperialRaid = now + (launched
                ? PoliticsRules.RaidCooldownDays(Rand.RangeInclusive(30, 45), Sector(home, false)?.wanted ?? 0)
                : Rand.RangeInclusive(7, 12)) * Rules.TicksPerDay;
        }


        // Mandalorian reprisals mirror the Imperial cadence but use their own save-persistent timer.
        // The -50 threshold is checked before any raid is generated; peaceful relations never trigger it.
        private void MandalorianRaidTick(Map home, int now)
        {
            if (home == null || !home.IsPlayerHome) return;
            if (nextMandalorianRaid <= 0)
            {
                nextMandalorianRaid = now + Rand.RangeInclusive(22, 30) * Rules.TicksPerDay;
                return;
            }
            if (now < nextMandalorianRaid) return;
            Faction clans = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f =>
                f != null && !f.defeated && f.def != null && f.def.defName == "SW_FactionMandalorians");
            if (clans == null)
            {
                nextMandalorianRaid = now + 10 * Rules.TicksPerDay;
                return;
            }
            if (clans.PlayerGoodwill > -50)
            {
                nextMandalorianRaid = now + Rand.RangeInclusive(5, 9) * Rules.TicksPerDay;
                return;
            }
            if (now < 18 * Rules.TicksPerDay || home.mapPawns.FreeColonistsCount < 3)
            {
                nextMandalorianRaid = now + 5 * Rules.TicksPerDay;
                return;
            }
            int era = 0;
            if (HasResearch("SW_BlasterEngineering")) era++;
            if (HasResearch("SW_WarEngineering")) era++;
            if (HasResearch("SW_DroidEngineering")) era++;
            if (HasResearch("SW_SpaceLogistics")) era++;
            if (HasResearch("SW_MaterialEngineering")) era++;
            if (HasResearch("SW_LightsaberEngineering")) era++;
            float ceiling = era < 2 ? 260f : era < 4 ? 420f : era < 6 ? 620f : 800f;
            float points = Rand.Range(ceiling * 0.78f, ceiling);

            // RaidEnemy requires an actually hostile faction (normally -75 goodwill),
            // not merely an unfriendly one. Turn a feud into open hostilities only when
            // the scheduled reprisal is ready; if the incident cannot start, roll it back.
            int oldGoodwill = clans.PlayerGoodwill;
            int hostilityDelta = -75 - oldGoodwill;
            if (hostilityDelta < 0 && !clans.CanChangeGoodwillFor(Faction.OfPlayer, hostilityDelta))
            {
                nextMandalorianRaid = now + 10 * Rules.TicksPerDay;
                return;
            }
            if (hostilityDelta < 0)
                clans.TryAffectGoodwillWith(Faction.OfPlayer, hostilityDelta, true, true);

            IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, home);
            parms.faction = clans;
            parms.points = points;
            bool launched = IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
            if (!launched && hostilityDelta < 0)
                clans.TryAffectGoodwillWith(Faction.OfPlayer, -hostilityDelta, true, true);
            nextMandalorianRaid = now + (launched ? Rand.RangeInclusive(35, 50) : Rand.RangeInclusive(8, 14)) * Rules.TicksPerDay;
        }

        public Faction ContractFaction => activeContract == null ? null
            : Find.FactionManager.AllFactionsVisible.FirstOrDefault(x =>
                ModContent.OurFaction(x) && x.def.defName == activeContract.factionDef && !x.defeated);

        public string ContractTitle => activeContract == null ? "Нет активного контракта" : activeContract.kind >= PoliticsRules.FirstNewContract ? (ActivePoliticalSpec()?.Title ?? "Политический контракт") : activeContract.kind switch
        {
            0 => "Гуманитарный конвой",
            1 => "Военные комплектующие",
            2 => "Обмен разведданными",
            _ => "Галактический контракт"
        };

        public string ContractDescription => activeContract == null ? ""
            : activeContract.kind >= PoliticsRules.FirstNewContract ? (ActivePoliticalSpec()?.Description ?? "Условия недоступны.") : activeContract.kind switch
        {
            0 => "Альянс повстанцев просит медикаменты и серебро для эвакуационного конвоя. За помощь колония получит редкий кристалл и улучшит отношения с Альянсом.",
            1 => "Галактической Империи нужны промышленные детали и пластиаль для ремонта корабельных систем. Взамен она передаст кайбер-кристалл и серебро.",
            2 => "Джабба Хатт предлагает обмен: серебро и электронные детали на голокрон с разведданными.",
            _ => "Условия контракта неизвестны."
        };

        public string ContractCostText => activeContract == null ? ""
            : activeContract.kind >= PoliticsRules.FirstNewContract ? (ActivePoliticalSpec() is PoliticsRules.Spec costSpec ? ItemText(costSpec.Costs) : "Условия недоступны.") : activeContract.kind switch
        {
            0 => "4 промышленных медикамента и 150 серебра.",
            1 => "5 промышленных компонентов и 3 пластиали.",
            2 => "350 серебра и 2 улучшенные электронные детали.",
            _ => "Неизвестные требования."
        };

        public string ContractRewardText => activeContract == null ? ""
            : activeContract.kind >= PoliticsRules.FirstNewContract ? (ActivePoliticalSpec() is PoliticsRules.Spec rewardSpec ? PoliticalRewardText(activeContract.kind, rewardSpec) + "; отношения до +" + rewardSpec.Goodwill + "; влияние региона." : "Условия недоступны.") : activeContract.kind switch
        {
            0 => "1 редкий кристалл Силы, 200 серебра и до +15 к отношениям.",
            1 => "1 кайбер-кристалл, 250 серебра и до +15 к отношениям.",
            2 => "1 голокрон, 150 серебра и до +15 к отношениям.",
            _ => "Награда неизвестна."
        };

        private static Dictionary<string, int> ContractCosts(int kind) => kind switch
        {
            0 => new Dictionary<string, int> { { "MedicineIndustrial", 4 }, { "Silver", 150 } },
            1 => new Dictionary<string, int> { { "ComponentIndustrial", 5 }, { "Plasteel", 3 } },
            2 => new Dictionary<string, int> { { "Silver", 350 }, { "SW_ElectronicParts", 2 } },
            _ => null
        };

        private void ContractTick(Map home, int now)
        {
            if (activeContract != null)
            {
                if (now < activeContract.expiry)
                    return;
                if (activeContract.kind >= PoliticsRules.FirstNewContract) RejectPoliticalContract(home);
                activeContract = null;
                nextContract = now + 14 * Rules.TicksPerDay;
                Letter(T("Contract expired", "Контракт истёк"),
                    T("The faction's request expired. Another contract may arrive in two weeks.",
                      "Срок запроса фракции истёк. Следующий контракт может поступить через две недели."), home);
                return;
            }

            if (now < nextContract)
                return;

            var factions = Find.FactionManager.AllFactionsVisible
                .Where(x => ModContent.OurFaction(x) && !x.IsPlayer && !x.defeated
                    && (x.def.defName == "SW_FactionAlliance" || x.def.defName == "SW_FactionDominion" || x.def.defName == "SW_FactionSyndicate"))
                .ToList();
            if (factions.Count == 0)
            {
                nextContract = now + 7 * Rules.TicksPerDay;
                return;
            }

            var syndicate = factions.FirstOrDefault(f => f.def.defName == "SW_FactionSyndicate");
            bool hunterOffer = politicalDebt == 0 && syndicate != null && syndicate.PlayerGoodwill >= 20 && now >= nextHunterOffer;
            var faction = ((politicalDebt > 0 || hunterOffer) ? syndicate : null) ?? factions[Rand.Range(0, factions.Count)];
            int kind = hunterOffer ? ChooseHunterOffer(now) : PoliticalContractChoice(faction, home);
            if (kind < 0) { nextContract = now + 7 * Rules.TicksPerDay; return; }
            activeContract = new GalacticContract
            {
                factionDef = faction.def.defName,
                kind = kind,
                expiry = now + 8 * Rules.TicksPerDay
            };
            nextContract = now + 35 * Rules.TicksPerDay;
            Letter(T("Galactic contract", "Галактический контракт"),
                T(faction.Name + " requests a contract: " + ContractTitle + ". Review the requirements and rewards under Factions → Contracts. Expires in 8 days.",
                  faction.Name + " предлагает контракт «" + ContractTitle + "». Условия и награды доступны во вкладке «Фракции → Контракты». Срок — 8 дней."),
                home);
        }

        public string ContractBlockReason(Map map)
        {
            if (activeContract == null) return "Нет активного контракта.";
            if (activeContract.kind >= PoliticsRules.FirstNewContract) return PoliticalContractBlock(map);
            if (map == null || !map.IsPlayerHome) return "Откройте домашнюю карту колонии.";
            if (Now >= activeContract.expiry) return "Срок контракта истёк.";
            var faction = ContractFaction;
            if (faction == null) return "Фракция больше недоступна.";
            int goodwillDelta = Math.Max(0, Math.Min(15, 100 - faction.PlayerGoodwill));
            if (goodwillDelta > 0 && !faction.CanChangeGoodwillFor(Faction.OfPlayer, goodwillDelta))
                return "Фракция сейчас не принимает помощь.";
            string rewardDef = activeContract.kind == 0 ? "SW_ForceCrystal"
                : activeContract.kind == 1 ? "SW_KyberCrystal"
                : activeContract.kind == 2 ? "SW_Holocron" : null;
            if (rewardDef == null || DefDatabase<ThingDef>.GetNamedSilentFail(rewardDef) == null)
                return "Награда контракта отсутствует в установленных Def.";
            var costs = ContractCosts(activeContract.kind);
            if (costs == null) return "Неизвестный тип контракта.";
            foreach (var cost in costs)
            {
                int available = Count(map, cost.Key);
                if (available < cost.Value)
                {
                    string label = DefDatabase<ThingDef>.GetNamedSilentFail(cost.Key)?.label ?? cost.Key;
                    return "Не хватает: " + label + " — " + available + " / " + cost.Value + ".";
                }
            }
            return null;
        }

        public bool CompleteContract(Map map)
        {
            if (activeContract != null && activeContract.kind >= PoliticsRules.FirstNewContract) return CompletePoliticalContract(map);
            if (ContractBlockReason(map) != null)
                return false;
            var faction = ContractFaction;
            int delta = faction == null ? 0 : Math.Max(0, Math.Min(15, 100 - faction.PlayerGoodwill));
            if (delta > 0 && !faction.CanChangeGoodwillFor(Faction.OfPlayer, delta))
                return false;
            if (!Consume(map, ContractCosts(activeContract.kind)))
                return false;

            int kind = activeContract.kind;
            if (delta > 0)
                faction.TryAffectGoodwillWith(Faction.OfPlayer, delta, true, true);
            if (kind == 0)
            {
                Give(map, map.Center, "SW_ForceCrystal", 1);
                Give(map, map.Center, "Silver", 200);
            }
            else if (kind == 1)
            {
                Give(map, map.Center, "SW_KyberCrystal", 1);
                Give(map, map.Center, "Silver", 250);
            }
            else
            {
                Give(map, map.Center, "SW_Holocron", 1);
                Give(map, map.Center, "Silver", 150);
            }

            string name = faction?.Name ?? activeContract.factionDef;
            ShiftPolitics(map, faction, 6, kind == 0 ? 3 : kind == 1 ? -3 : 0, 3);
            activeContract = null;
            nextContract = Now + 18 * Rules.TicksPerDay;
            Letter(T("Contract completed", "Контракт выполнен"),
                T("The contract with " + name + " is complete. Relations improved by +" + delta + ". The reward was delivered to the home map.",
                  "Контракт с фракцией «" + name + "» выполнен. Отношения улучшены на +" + delta + ". Награда доставлена на домашнюю карту."),
                map);
            return true;
        }

        public bool DeclineContract()
        {
            if (activeContract == null)
                return false;
            if (activeContract.kind >= PoliticsRules.FirstNewContract) RejectPoliticalContract(Home());
            activeContract = null;
            nextContract = Now + 14 * Rules.TicksPerDay;
            Notice("Контракт отклонён. Новый запрос может поступить через две недели.");
            return true;
        }

        private Faction Dominion() => Find.FactionManager.AllFactionsVisible.FirstOrDefault(x => ModContent.OurFaction(x) && x.def.defName == "SW_FactionDominion" && !x.defeated);

        public bool EnvoyAvailable => !envoyResolved && envoyUntil > 0 && Now < envoyUntil;

        private void EnvoyTick(Map home, int now)
        {
            if (envoyResolved) return;
            if (nextEnvoy <= 0) nextEnvoy = now + 7 * Rules.TicksPerDay;
            if (envoyUntil > 0 && !EnvoyAvailable)
            {
                envoyUntil = 0;
                envoyResolved = true;
                return;
            }
            if (envoyUntil > 0 || now < nextEnvoy) return;
            var f = Dominion();
            if (f == null)
            {
                nextEnvoy = now + 10 * Rules.TicksPerDay;
                return;
            }
            envoyUntil = now + 8 * Rules.TicksPerDay;
            Letter(T("Envoy of the Galactic Empire", "Посланник Галактической Империи"), Heroes.Nickname(0) + T(" (Imperial Regent) has sent an ultimatum. Negotiate an alliance or openly declare hostility using Factions → Galactic diplomacy. Offer expires in 8 days.", " (Имперский регент) прислал ультиматум. Договоритесь о союзе или объявите войну во вкладке Фракции → Дипломатия галактики. Предложение действует восемь дней."), home);
        }

        public bool ResolveEnvoy(Map map, bool peace)
        {
            if (!EnvoyAvailable || map == null || !map.IsPlayerHome) return false;
            var f = Dominion();
            if (f == null) return false;
            int delta = Rules.EnvoyGoodwillDelta(f.PlayerGoodwill, peace);
            if (delta != 0 && !f.CanChangeGoodwillFor(Faction.OfPlayer, delta)) return false;
            if (peace && delta != 0 && !Pay(map, "Silver", 450)) return false;
            if (delta != 0) f.TryAffectGoodwillWith(Faction.OfPlayer, delta, true, true);
            envoyResolved = true;
            envoyUntil = 0;
            PoliticsDiplomacy(map, f, peace);
            QueueReport(Now, peace ? "The colony chose diplomacy with the Galactic Empire." : "The colony declared hostility to the Galactic Empire.", peace ? "Колония выбрала дипломатию с Галактической Империей." : "Колония объявила войну Галактической Империи.");
            Letter(T("Diplomatic response", "Ответ посланнику"), peace ? T("An agreement was made with the Galactic Empire.", "С Галактической Империей заключено соглашение.") : T("The Galactic Empire is now hostile. Imperial reprisals may follow.", "Галактическая Империя теперь враждебна: возможны имперские ответные рейды."), map);
            return true;
        }

        public bool ClaimSoulLook(Progress s, bool ascended)
        {
            if (s == null || !Active(s.pawn) || !s.pact || (ascended && s.souls < Rules.MaxSouls)) return false;
            var p = s.pawn;
            bool changed = false;
            if (ascended)
            {
                changed |= AwardLookPiece(s, true, ref s.ascMantleAwarded, "SW_HollowAscendantMantle");
                changed |= AwardLookPiece(s, true, ref s.ascCrownAwarded, "SW_HollowAscendantCrown");
            }
            else
            {
                changed |= AwardLookPiece(s, false, ref s.baseMantleAwarded, "SW_HollowFormMantle");
                changed |= AwardLookPiece(s, false, ref s.baseCrownAwarded, "SW_HollowFormCrown");
            }
            if (changed) Notice(T("Appearance items delivered beside the colonist. Equip them from apparel.", "Предметы облика появились рядом с колонистом. Наденьте их вручную."), p);
            return changed;
        }
        private bool AwardLookPiece(Progress s, bool ascended, ref bool awarded, string id)
        {
            if (!Rules.CanClaimSoulLook(s.pact, s.souls, ascended, awarded) || !TryGiveStack(s.pawn.Map, s.pawn.Position, id, 1)) return false;
            awarded = true;
            return true;
        }

        private static void SyncSoulRank(Progress s)
        {
            if (s.pawn == null || s.pawn.Dead || s.pawn.health == null) return;
            var def = DefDatabase<HediffDef>.GetNamedSilentFail("SW_SoulResonance");
            if (!ModContent.Own(def)) return;
            var h = s.pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (!s.pact)
            {
                if (h != null) s.pawn.health.RemoveHediff(h);
                return;
            }
            if (h == null) h = s.pawn.health.AddHediff(def);
            int rank = Rules.SoulLevel(s.souls);
            if (h != null && h.Severity != rank) h.Severity = rank;
        }
    }
}
