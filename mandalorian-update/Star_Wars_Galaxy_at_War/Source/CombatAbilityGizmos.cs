using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace SWGalactic
{
    // One catalogue for the read-only guide and for the live pawn commands.
    internal static class Powers
    {
        public const int Hero = 12, Dance = 21;
        public static readonly int[] Levels = { 0, 0, 80, 180, 350, 600 };
        public static readonly int[] Ranks = { 0, 0, 20, 50, 100 };
        private static readonly Texture2D[] icons = new Texture2D[Dance + 1];
        public static Texture2D Icon(int id) => icons[id] ??= ContentFinder<Texture2D>.Get("SWGAW/UI/Powers/" + id, false) ?? TexCommand.Attack;
        public static string Title(int id) => id < Hero ? Words.A((AbilityId)id) : id == Dance ? "Призрачный танец" : Heroes.SpecialName(id - Hero);
        public static int Cost(int id) => id < Hero ? Rules.Cost((AbilityId)id) : id == Dance ? 10 : Rules.HeroCost(id - Hero);
        public static int Cost(int id, Progress s)
        {
            int cost = Cost(id);
            return id < Hero ? Rules.SoulCost(Rules.DisciplineCost(cost, s?.discipline ?? ForceDiscipline.None, (AbilityId)id), s?.soulPractice ?? 0, (AbilityId)id) : cost;
        }
        public static int Duration(int id) => id < Hero ? Rules.Cooldown((AbilityId)id) : id == Dance ? Rules.TicksPerDay / 2 : 5000;
        public static int Duration(int id, Progress s)
        {
            int duration = Duration(id);
            return id < Hero ? Rules.SoulCooldown(Rules.DisciplineCooldown(duration, s?.discipline ?? ForceDiscipline.None, (AbilityId)id), s?.soulPractice ?? 0, (AbilityId)id) : duration;
        }
        // One source of truth for gameplay range, tooltip text and the on-map preview.
        public static float Range(int id) => id switch
        {
            0 => 8f, 1 => 0f, 2 => 5f, 3 => 12f, 4 => 12f, 5 => 12f,
            6 => 12f, 7 => 7f, 8 => 0f, 9 => 12f, 10 => 12f, 11 => 8f,
            12 => 12f, 13 => 7f, 14 => 12f, 15 => 7f, 16 => 7f, 17 => 12f,
            18 => 0f, 19 => 12f, 20 => 7f, 21 => 0f,
            _ => 0f
        };
        public static bool IsAreaTarget(int id) => id switch
        {
            2 or 7 or 9 or 12 or 14 or 15 or 16 or 17 or 20 => true,
            _ => false
        };
        public static float AreaRadius(int id) => id switch
        {
            2 => 5f, 7 => 3f, 9 => 4f, 12 => 3f, 14 => 4f,
            15 => 7f, 16 => 7f, 17 => 3f, 20 => 7f, _ => 0f
        };
        // Only non-self abilities need a map selection.
        public static bool NeedsManualTarget(int id) => id >= 0 && id <= Dance && !SelfTarget(id);
        public static bool SelfTarget(int id) => id is 1 or 8 or 18 or 21;
        public static bool FriendlyTarget(int id) => id is 0 or 11 or 13 or 15 or 16 or 20 || SelfTarget(id);
        public static string TargetGuide(int id) => SelfTarget(id)
            ? "Действует автоматически на самого исполнителя."
            : IsAreaTarget(id) ? "Выберите клетку или персонажа в центре области; радиус эффекта " + AreaRadius(id) + " кл."
            : FriendlyTarget(id) ? "Выберите подходящего союзника." : "Выберите видимого противника.";
        internal static bool TargetKindAllowed(Pawn owner, int id, LocalTargetInfo target)
        {
            if (owner == null || !owner.Spawned || owner.Map == null || !target.IsValid) return false;
            Pawn pawn = target.Thing as Pawn;
            if (IsAreaTarget(id))
                return target.Thing == null || (pawn != null && pawn.Spawned && !pawn.Dead && pawn.Map == owner.Map);
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Map != owner.Map) return false;
            if (SelfTarget(id)) return pawn == owner && !pawn.Downed;
            if (FriendlyTarget(id)) return pawn.Faction == Faction.OfPlayer && pawn.IsFreeColonist && (id != 11 || (pawn != owner && !pawn.Downed));
            return !pawn.Downed && pawn != owner && pawn.HostileTo(owner);
        }
        internal static string TargetError(Pawn owner, int id, LocalTargetInfo target)
        {
            if (!TargetKindAllowed(owner, id, target)) return "Неподходящая цель способности.";
            if (SelfTarget(id)) return null;
            if (!target.Cell.InBounds(owner.Map) || target.Cell.DistanceTo(owner.Position) > Range(id))
                return "Цель находится вне радиуса способности.";
            if (!GenSight.LineOfSight(owner.Position, target.Cell, owner.Map))
                return "До выбранной цели нет прямой видимости.";
            return null;
        }
        public static string RangeText(int id)
        {
            float range = Range(id);
            return range > 0f ? "Дальность: " + range.ToString("0.#").Replace('.', ',') + " кл." + (IsAreaTarget(id) ? " · область " + AreaRadius(id).ToString("0.#").Replace('.', ',') + " кл." : "") : "Действует на самого персонажа.";
        }
        public static int Next(Progress s, int id) => id < Hero ? s.cooldowns[id] : id == Dance ? Math.Max(s.nextDance, s.danceUntil) : s.nextSpecial;
        // Single authoritative cooldown gate shared by UI and every execution path.
        // A missing/short cooldown list is treated as NOT ready, never as a free cast.
        public static bool CooldownReady(Progress s, int id, int now)
        {
            if (s == null || id < 0 || id > Dance) return false;
            if (id < Hero) return s.cooldowns != null && id < s.cooldowns.Count && now >= s.cooldowns[id];
            if (id == Dance) return now >= s.nextDance && now >= s.danceUntil;
            return now >= s.nextSpecial;
        }
        public static bool Open(Progress s, int id) => id < Hero
            ? s.cooldowns != null && id >= 0 && id < s.cooldowns.Count && Rules.Qualified((AbilityId)id, s.side, s.xp, s.pact, s.souls)
            : id == Dance ? s.pact : id < Dance && s.heroIndex == id - Hero;
        public static string Time(int ticks)
        {
            if (ticks <= 0) return "готово";
            if (ticks >= 60000) return (ticks / 60000) + " дн. " + (ticks % 60000 / 2500) + " ч.";
            if (ticks >= 7500) return (ticks / 2500) + " ч. " + (ticks % 2500 * 60 / 2500) + " мин.";
            return ((ticks + 59) / 60) + " с";
        }
        public static string Status(Progress s, int id)
        {
            if (!Open(s, id))
            {
                if (id >= Hero) return id == Dance ? "Нужен договор" : "Только для героя";
                var a = (AbilityId)id;
                int r = Rules.NeedRank(a);
                if (Rules.IsSoul(a) && !s.pact) return "Нужен договор душ";
                return Rules.IsSoul(a) ? "Ранг " + r + " · душ " + Ranks[r] : Words.Side(Rules.RequiredSide(a)) + " · ур. " + r + " · опыт " + Levels[r];
            }
            int left = Next(s, id) - GalacticGame.Now;
            if (!CooldownReady(s, id, GalacticGame.Now)) return "Осталось " + Time(Math.Max(1, left));
            if (s.energy < Cost(id, s)) return "Не хватает энергии · " + (Cost(id, s) - s.energy);
            if (!GalacticGame.Active(s.pawn)) return "Персонаж недоступен";
            return s.pawn.Drafted ? "Готово" : "Открыто · «К бою»";
        }
        public static string Details(int id, Progress s = null)
        {
            int lv = Rules.Level(s?.xp ?? 0), souls = s?.souls ?? 0, r = Rules.SoulLevel(souls);
            if (id < Hero && (s == null || !Open(s, id)))
            {
                lv = Rules.NeedRank((AbilityId)id);
                r = lv;
                souls = Ranks[r];
            }
            string details = id switch
            {
                0 => $"Лечит самую тяжёлую рану выбранного раненого поселенца на {9 + 3 * lv} ед. Радиус 8 клеток. Можно исцелить себя.",
                1 => "Снижает входящий урон на 36% на 36,7 с. Действует на самого адепта.",
                2 => s?.discipline == ForceDiscipline.Guardian ? $"До 8 врагов в радиусе 5 клеток получают дробящий урон ({9 + 3 * lv}) и оглушение на 2,5 с." : $"До 6 врагов в радиусе 5 клеток получают дробящий урон ({9 + 3 * lv}) и оглушение на 1,7 с.",
                3 => $"Обжигает выбранного врага в пределах 12 клеток. Урон огнём — {12 + 4 * lv}.",
                4 => $"Наносит выбранному врагу {11 + 3 * lv} ед. дробящего урона и лечит одну свою рану на {8 + lv} ед. Дальность 12 клеток.",
                5 => s?.discipline == ForceDiscipline.Inquisitor ? "Оглушает выбранного врага в пределах 12 клеток на 7,5 с. Урона не наносит." : "Оглушает выбранного врага в пределах 12 клеток на 5 с. Урона не наносит.",
                6 => $"Бьёт выбранного врага в пределах 12 клеток. Дробящий урон растёт с числом душ и рангом. Сейчас — {(12 + 5 * r + 0.08f * souls).ToString("0.##").Replace('.', ',')}.",
                7 => $"Выберите точку в пределах 7 клеток. Обжигает до 5 врагов в радиусе 3 клеток от точки. Каждая цель получает {11 + 4 * r} ед. урона.",
                8 => "На 45 с снижает входящий урон на 28%, повышает скорость на 0,45 и шанс уклонения в ближнем бою на 10 п. п.",
                9 => "На высшем ранге наносит 42 ед. огненного урона и оглушает на 2,5 с до 6 врагов в радиусе 4 клеток от выбранной точки (дальность 12).",
                10 => $"Выбранный враг в пределах 12 клеток получает на 18% больше урона в течение 25 с. Сразу после метки следует удар силой {5 + 3 * r}.",
                11 => $"Передаёт до {Rules.SoulRelayTransfer} энергии выбранному другому адепту в пределах 8 клеток, если у него менее {Rules.SoulRelayThreshold} энергии.",
                12 => "До 3 врагов в радиусе 3 клеток от выбранной точки получают 22 ед. дробящего урона и оглушение на 2,2 с.",
                13 => "Лечит одну рану на 24 ед. у поселенца в радиусе 7 клеток и даёт ему «Эгиду» на 36,7 с.",
                14 => "Наносит по 28 ед. огненного урона до четырёх врагов в радиусе 4 клеток от выбранной точки.",
                15 => "До 3 других поселенцев того же пути в радиусе 7 клеток от выбранной точки получают до 20 энергии и 10 опыта.",
                16 => "Лечит по одной ране на 16 ед. у пяти самых тяжело раненых поселенцев в радиусе 7 клеток от выбранной точки, включая героя.",
                17 => "До двух врагов в радиусе 3 клеток от выбранной точки получают по 35 ед. режущего урона.",
                18 => "Герой одновременно получает «Эгиду» на 36,7 с и «Призрачную мантию» на 45 с. Защита, уклонение и скорость растут.",
                19 => "Наносит 32 ед. огненного урона выбранному врагу в пределах 12 клеток. На 50 с повышает точность героя и ускоряет прицеливание.",
                20 => "На 50 с снижает порог нервного срыва и повышает социальное влияние у группы до 8 поселенцев в радиусе 7 клеток от выбранной точки.",
                21 => "Танец длится 6 с и даёт исполнителю +4 к настроению на половину игровых суток. Повторный танец не суммирует эффект.",
                _ => throw new ArgumentOutOfRangeException(nameof(id))
            };

            if (s?.discipline == ForceDiscipline.Guardian && id == (int)AbilityId.Ward)
                details += " Специализация «Страж Света»: перезарядка сокращена на 20%.";
            else if (s?.discipline == ForceDiscipline.Consular && id == (int)AbilityId.Mend)
                details += " Специализация «Консул Света»: лечение усилено на 40%, расход энергии снижен на 5.";
            else if (s?.discipline == ForceDiscipline.Consular && (id == (int)AbilityId.Mend || id == (int)AbilityId.Ward))
                details += " Специализация «Консул Света»: расход энергии снижен на 5.";
            else if (s?.discipline == ForceDiscipline.Marauder && (id == (int)AbilityId.DarkBolt || id == (int)AbilityId.Drain || id == (int)AbilityId.Rift || id == (int)AbilityId.Eclipse))
                details += " Специализация «Мародёр Тьмы»: урон усилен на 20%.";
            else if (s?.discipline == ForceDiscipline.Inquisitor && id == (int)AbilityId.SoulSeal)
                details += " Специализация «Инквизитор Тьмы»: дополнительное оглушение 2 с и +20% урона.";
            if (s != null && s.pact && id >= 6 && id < Hero)
            {
                int level = Rules.Level(s.soulPractice);
                if (level >= 2) details += " Мастерство душ: −3 энергии.";
                if (level >= 3) details += " Перезарядка −10%.";
                if (level >= 4 && (id == 6 || id == 7 || id == 9 || id == 10)) details += " Урон ×1,15.";
                if (level >= 5 && id == 6) details += " При успешном ударе исцеляет одну свою рану на 6 ед.";
            }
            return details;
        }
        public static string Stats(int id, Progress s = null) => RangeText(id) + "   ·   Энергия " + Cost(id, s) + "   ·   Перезарядка " + Time(Duration(id, s));
        public static string NoTarget(int id) => id switch
        {
            0 or 13 or 16 => "В зоне видимости нет раненого поселенца.",
            11 => "Рядом нужен другой адепт с запасом энергии меньше 85.",
            15 => "Рядом нужен другой поселенец того же пути Силы.",
            1 or 8 or 18 or 20 or 21 => "Персонаж сейчас не может применить способность.",
            _ => "В радиусе действия нет видимого противника на ногах."
        };
    }

    [StaticConstructorOnStartup]
    internal static class CombatAbilityGizmos
    {
        private static Pawn previewPawn;
        private static float previewRadius;
        private static float previewUntil;

        static CombatAbilityGizmos()
        {
            var harmony = new Harmony("OpenAI.StarWarsGalaxyAtWar.CombatAbilityGizmos");
            Compatibility.Attach(harmony, typeof(Pawn), nameof(Pawn.GetGizmos), Type.EmptyTypes,
                typeof(CombatAbilityGizmos), nameof(Postfix), false);
            // The ring is drawn in the pawn's normal selection overlay, like vanilla range previews.
            Compatibility.Attach(harmony, typeof(Thing), "DrawExtraSelectionOverlays", Type.EmptyTypes,
                typeof(CombatAbilityGizmos), nameof(DrawRangePreview), false);
        }
        public static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance == null || !GalacticGame.Active(__instance)) return;
            var g = GalacticGame.Get;
            if (g == null) return;
            var s = g.states.Find(x => x != null && x.pawn == __instance);
            bool selected = Find.Selector.SingleSelectedThing == __instance;
            bool addDroids = selected && !__instance.Drafted && (s?.Droids > 0 || GalacticGame.HasResearch("SW_DroidEngineering"));
            bool addProfiles = selected && s != null && (s.side != PathSide.None || s.pact || s.heroIndex >= 0);

            // Class counters and training sit directly after the base-game gizmos,
            // before this mod's combat commands.
            if (addDroids || addProfiles)
                __result = WithExtras(__result, g, __instance, s, addDroids, addProfiles);
            if (__instance.Drafted && s != null)
                __result = Append(__result, g, s);
            if (selected && s != null && __instance.Drafted && s.pact && Powers.Open(s, (int)AbilityId.Mantle))
                __result = WithSoulDefense(__result, g, s);
            if(selected && __instance.Drafted && ModContent.Own(__instance.kindDef) && Rules.TrooperKindRole(__instance.kindDef.defName)==TrooperRole.Officer)
                __result=WithTrooperRally(__result,g,__instance);
            if (selected && __instance.Drafted && MandalorianCombat.Eligible(__instance))
                __result = MandalorianCombat.Append(__result, g, __instance);
        }
        private static IEnumerable<Gizmo> WithTrooperRally(IEnumerable<Gizmo> original,GalacticGame g,Pawn officer)
        {
            if(original!=null)foreach(var x in original)yield return x;
            var s=g.For(officer);
            var cmd=new Command_Action {
                groupable=false,defaultLabel="Боевой приказ",
                defaultDesc="Укажите область в пределах 8 клеток. До пяти своих штурмовиков в радиусе 4 клеток получат бонус к точности, прицеливанию и выдержке на 30 с. Перезарядка 60 с.",
                icon=ContentFinder<Texture2D>.Get("SWGAW/Weapons/TrooperOfficerPistol",false)??TexCommand.Attack,
                action=()=>{
                    if(g!=GalacticGame.Get || !Rules.CanRally(Rules.TrooperKindRole(officer.kindDef?.defName),GalacticGame.Active(officer),officer.Drafted,GalacticGame.Now,s.nextTrooperRally))return;
                    Map map=officer.Map;
                    Find.Targeter.BeginTargeting(new TargetingParameters{canTargetLocations=true,canTargetPawns=true,canTargetSelf=true,
                        canTargetAnimals=false,canTargetHumans=true,canTargetMechs=false,canTargetBuildings=false,canTargetItems=false,canTargetFires=false,
                        validator=target=>officer.Map==map && target.Cell.InBounds(map) && target.Cell.DistanceTo(officer.Position)<=Rules.TrooperRallyRange && GenSight.LineOfSight(officer.Position,target.Cell,map)},
                        t=>{
                            if(g!=GalacticGame.Get||officer.Map!=map)return;
                            if(!g.RallyTroopers(officer,t))Messages.Message("Нет подходящих штурмовиков или цель недоступна.",new LookTargets(officer),MessageTypeDefOf.RejectInput,false);
                        },officer);
                }
            };
            if(GalacticGame.Now<s.nextTrooperRally)cmd.Disable("Осталось "+Powers.Time(s.nextTrooperRally-GalacticGame.Now));
            yield return cmd;
        }
        private static IEnumerable<Gizmo> WithSoulDefense(IEnumerable<Gizmo> original, GalacticGame g, Progress s)
        {
            if (original != null) foreach (var item in original) yield return item;
            yield return new Command_Toggle
            {
                groupable = false,
                defaultLabel = "Авто-мантия",
                defaultDesc = "При появлении видимого врага в пределах 7 клеток автоматически защищает адепта, оставляя не менее 30 энергии. Только в режиме «К бою».",
                icon = Powers.Icon((int)AbilityId.Mantle),
                isActive = () => s.autoSoulMantle,
                toggleAction = () => g.ToggleSoulDefense(s)
            };
        }
        private static IEnumerable<Gizmo> WithExtras(IEnumerable<Gizmo> original, GalacticGame g, Pawn owner, Progress s, bool addDroids, bool addProfiles)
        {
            if (original != null) foreach (var item in original) yield return item;
            if (addProfiles)
            {
                foreach (var profile in Enum.GetValues<AdeptClass>())
                {
                    if (!Rules.HasProfile(profile, s.side, s.pact, s.heroIndex)) continue;
                    var kind = profile;
                    string label = ProfileName(kind);
                    string progress = kind == AdeptClass.ShadowFiend ? "Души " + s.souls + "/100"
                        : kind == AdeptClass.Hero ? "Досье" : "Опыт " + s.xp + "/600";
                    yield return new Command_Action
                    {
                        groupable = false,
                        defaultLabel = label + "\n" + progress,
                        defaultDesc = label + " · " + owner.LabelShort + "\n" + progress
                            + (kind == AdeptClass.ShadowFiend ? "\nМастерство душ: " + s.soulPractice + "/600" : "")
                            + "\nОткрыть развитие класса, способности и испытания. Наведите курсор на карточки для подсказок.",
                        icon = ProfileIcon(kind, s),
                        action = () =>
                        {
                            if (g == GalacticGame.Get && GalacticGame.Active(owner) && Rules.HasProfile(kind, s.side, s.pact, s.heroIndex))
                                Find.WindowStack.Add(new ForceUserWindow(owner, kind));
                        }
                    };
                }
                if (s.side != PathSide.None)
                {
                    bool meditating = MeditationTrainingUtility.HasMeditationJob(owner);
                    string blocked = g.TrainingBlock(s);
                    var command = new Command_Action
                    {
                        groupable = false,
                        defaultLabel = meditating ? "Тренировка\n" + (s.meditationTrainingTicks * 100 / Rules.MeditationTrainingTicks) + "%" : "Тренировка",
                        defaultDesc = "Медитация " + ProfileName(s.side == PathSide.Light ? AdeptClass.Jedi : AdeptClass.Sith)
                            + "\nОдин игровой час: +35 опыта, с наставником +65. Ручной приказ на тренировку стоит 15 энергии за цикл. "
                            + "Прогресс сохраняется при прерывании. Упражнение для испытания спокойствия возможно и на максимальном уровне."
                            + "\n" + (blocked ?? (meditating ? "Медитация уже идёт." : "Нажмите, чтобы начать медитацию. Наставника можно выбрать в профиле класса.")),
                        icon = TrainingIcon,
                        action = () =>
                        {
                            if (g != GalacticGame.Get || !GalacticGame.Active(owner) || owner.Drafted) return;
                            if (MeditationTrainingUtility.HasMeditationJob(owner)) return;
                            if (!g.StartMeditationTraining(s, false))
                                Messages.Message(g.TrainingBlock(s) ?? "Не удалось начать медитацию. Проверьте состояние персонажа.", new LookTargets(owner), MessageTypeDefOf.RejectInput, false);
                        }
                    };
                    if (blocked != null) command.Disable(blocked);
                    yield return command;
                }
            }
            if (addDroids) yield return ColonyTabs.Droids(owner, s?.Droids ?? 0);
        }
        private static Texture2D jediIcon, sithIcon, shadowIcon, meditationIcon;
        private static Texture2D TrainingIcon => meditationIcon ??= ContentFinder<Texture2D>.Get("SWGAW/Resources/Holocron", false) ?? Powers.Icon(1);
        private static Texture2D ProfileIcon(AdeptClass profile, Progress s) => profile switch
        {
            AdeptClass.Jedi => jediIcon ??= ContentFinder<Texture2D>.Get("SWGAW/UI/Disciplines/Guardian", false) ?? Powers.Icon(0),
            AdeptClass.Sith => sithIcon ??= ContentFinder<Texture2D>.Get("SWGAW/UI/Disciplines/Marauder", false) ?? Powers.Icon(3),
            AdeptClass.ShadowFiend => shadowIcon ??= ContentFinder<Texture2D>.Get("SWGAW/Resources/SoulPrism", false) ?? Powers.Icon(6),
            _ => Powers.Icon(Powers.Hero + s.heroIndex)
        };
        internal static string ProfileName(AdeptClass profile) => profile switch
        {
            AdeptClass.Jedi => "Джедай",
            AdeptClass.Sith => "Ситх",
            AdeptClass.ShadowFiend => "Шадоу Финд",
            _ => "Герой"
        };
        public static void DrawRangePreview(Thing __instance)
        {
            Pawn pawn = __instance as Pawn;
            if (pawn == null || pawn != previewPawn || !pawn.Spawned || pawn.Map != Find.CurrentMap ||
                Find.Selector.SingleSelectedThing != pawn || Time.realtimeSinceStartup > previewUntil || previewRadius <= 0f)
                return;
            GenDraw.DrawRadiusRing(pawn.Position, previewRadius);
        }
        private static IEnumerable<Gizmo> Append(IEnumerable<Gizmo> original, GalacticGame g, Progress s)
        {
            if (original != null) foreach (var item in original) yield return item;
            for (int i = 0; i <= Powers.Dance; i++)
                if (Powers.Open(s, i)) yield return Make(g, s, i);
        }
        private sealed class PowerButton : Command_Action
        {
            public int until;
            public Pawn owner;
            public float radius;
            public override string TopRightLabel => until > GalacticGame.Now ? Powers.Time(until - GalacticGame.Now) : null;
            public override void GizmoUpdateOnMouseover()
            {
                base.GizmoUpdateOnMouseover();
                if (owner == null || radius <= 0f) return;
                previewPawn = owner;
                previewRadius = radius;
                previewUntil = Time.realtimeSinceStartup + .25f;
            }
        }
        private static Gizmo Make(GalacticGame g, Progress s, int id)
        {
            int left = Powers.Next(s, id) - GalacticGame.Now;
            var cmd = new PowerButton
            {
                until = Powers.Next(s, id),
                owner = s.pawn,
                radius = Powers.Range(id),
                groupable = false,
                defaultLabel = Powers.Title(id),
                defaultDesc = Powers.Title(id) + "\n" + Powers.Details(id, s) + "\n\n" + Powers.Stats(id, s) + "\nЗапас энергии " + s.energy + " / 100\n" + Powers.Status(s, id) + "\n" + Powers.TargetGuide(id) + "\nНаведите курсор на значок, чтобы увидеть радиус действия на карте.",
                icon = Powers.Icon(id),
                action = () => Use(g, s, id)
            };
            if (!Powers.CooldownReady(s, id, GalacticGame.Now) || s.energy < Powers.Cost(id, s)) cmd.Disable(Powers.Status(s, id));
            return cmd;
        }
        internal static void Use(GalacticGame g, Progress s, int id)
        {
            if (g != GalacticGame.Get || s == null || !GalacticGame.Active(s.pawn) || !s.pawn.Drafted
                || !Powers.Open(s, id) || !Powers.CooldownReady(s, id, GalacticGame.Now) || s.energy < Powers.Cost(id,s)) return;
            Pawn owner = s.pawn;
            // Self-only abilities (including Aegis) should never open a map targeter.
            // They are applied directly to the caster, avoiding the misleading target cursor.
            if (Powers.SelfTarget(id))
            {
                Execute(g, s, id, new LocalTargetInfo(owner));
                return;
            }
            var map = owner.Map;
            bool area = Powers.IsAreaTarget(id);
            var parameters = new TargetingParameters
            {
                canTargetPawns = true,
                canTargetLocations = area,
                canTargetSelf = Powers.SelfTarget(id) || area || id == 0 || id == 13,
                canTargetAnimals = true,
                canTargetHumans = true,
                canTargetMechs = true,
                canTargetBuildings = false,
                canTargetItems = false,
                canTargetFires = false,
                targetSpecificThing = Powers.SelfTarget(id) ? owner : null,
                validator = target => Powers.TargetKindAllowed(owner, id, target.Thing is Pawn p ? new LocalTargetInfo(p) : new LocalTargetInfo(target.Cell))
            };
            Find.Targeter.BeginTargeting(parameters, target =>
            {
                // A stale targeting session must not cast after map/character/state changes.
                if (g != GalacticGame.Get || s.pawn != owner || !GalacticGame.Active(owner)
                    || owner.Map != map || !owner.Drafted || !Powers.Open(s,id)
                    || !Powers.CooldownReady(s, id, GalacticGame.Now) || s.energy < Powers.Cost(id,s))
                    return;
                string error=Powers.TargetError(owner,id,target);
                if (error != null)
                {
                    Messages.Message(error, new LookTargets(owner), MessageTypeDefOf.RejectInput, false);
                    return;
                }
                Execute(g, s, id, target);
            }, owner);
        }

        private static void Execute(GalacticGame g, Progress s, int id, LocalTargetInfo target)
        {
            bool ok = id < Powers.Hero
                ? g.Cast(s, (AbilityId)id, target)
                : id == Powers.Dance ? g.Dance(s) : g.HeroSpecial(s, target);
            if (!ok)
                Messages.Message(Powers.Title(id) + " — " + (s.energy < Powers.Cost(id, s) || Powers.Next(s, id) > GalacticGame.Now ? Powers.Status(s, id) : Powers.NoTarget(id)), new LookTargets(s.pawn), MessageTypeDefOf.RejectInput, false);
        }
    }
}
