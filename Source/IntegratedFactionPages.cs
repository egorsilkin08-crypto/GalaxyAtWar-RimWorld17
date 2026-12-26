using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace SWGalactic
{
    // The existing colony pages are the only entry points for these services.
    internal static class IntegratedFactionPages
    {
        internal static void RenderMercenaries(GalacticGame g, Panel p, Map map)
        {
            p.Head("Наёмники картеля");
            if (HuttDebtOffice.Cartel == null) { p.Note("В мире нет действующего картеля.", true); return; }
            p.Note("Отношения: " + HuttMercenaryMarket.CartelGoodwill + " · Нанято обычных наёмников: " + g.ordinaryMercenariesHired + ". Постоянное пополнение раз в 5 дней, при отношениях выше −50.");
            foreach (var profile in CartelOrdinaryMercenaries.Profiles)
                p.ActionRow(profile.Label + " · " + profile.Price, profile.Description,
                    () => CartelOrdinaryMercenaries.Hire(map, profile), CartelOrdinaryMercenaries.BlockReason(map, profile),
                    "Нанять за " + profile.Price + " серебра?");
            p.Head("Индивидуальные охотники картеля · " + CartelEliteMercenaries.All.Count(e => !CartelEliteMercenaries.Used(g,e)) + " из " + CartelEliteMercenaries.All.Length + " ещё не встречались");
            p.Note("Оригинальные охотники. Каждый может появиться в кампании один раз — при найме или в редком опасном рейде.");
            foreach (var elite in CartelEliteMercenaries.All)
                p.ActionRow(elite.Name + " · " + elite.Price, elite.Detail, () => CartelEliteMercenaries.Hire(g, map, elite),
                    CartelEliteMercenaries.BlockReason(g, map, elite), "Нанять за " + elite.Price + " серебра?");
            var namedReady = HuttMercenaryRoster.All.Where(profile =>
                HuttMercenaryMarket.HasBeenRecruited(profile.Id) ||
                DefDatabase<PawnKindDef>.GetNamedSilentFail("SW_HuttMercenary_" + profile.Id) != null).ToList();
            if (namedReady.Count > 0)
            {
                p.Head("Именные досье");
                foreach (var profile in namedReady)
                {
                    if (HuttMercenaryMarket.HasBeenRecruited(profile.Id))
                        p.Note(profile.Name + " · уже нанят");
                    else
                        p.ActionRow(profile.Name + " · " + profile.Price, profile.Role + " · " + profile.SignatureEquipment + ".",
                            () => HuttMercenaryMarket.Hire(map, profile), HuttMercenaryMarket.BlockReason(map, profile),
                            "Нанять «" + profile.Name + "» за " + profile.Price + " серебра?");
                }
            }
            if (namedReady.Count < HuttMercenaryRoster.All.Count)
                p.Note("Справочные досье без собственных ресурсов не являются доступными наёмниками.");
        }

        internal static void RenderBounty(GalacticGame g, Panel p, Map map)
        {
            HuttBountyBoard.Refresh(g);
            p.Head("Заказы картеля");
            string hunt = CartelBountyHunts.Status(g);
            if (hunt != null) p.Note(hunt, true);
            p.Note("Выполнено: " + g.huttBountyCompletedCount + " · Репутация: " + g.huttBountyReputation + "/100. Один заказ одновременно.");
            string access = map == null || !map.IsPlayerHome ? "Откройте домашнюю карту."
                : HuttDebtOffice.Cartel == null || !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill) ? "Картель недоступен при отношениях −50 и ниже." : null;
            if (g.huttBountyState != 0)
            {
                int kind = g.huttBountyKind;
                p.Info(g.huttBountyLabel, (kind == 2 ? "Подавить вражеский гарнизон" : kind == 1 ? "Захватить живым и передать картелю" : kind == 3 ? "Устранить опасного охотника" : "Устранить вражескую цель") +
                    " · " + HuttBountyBoard.RewardFor(kind) + " серебра");
                if (g.huttBountyState == 1)
                {
                    p.Note("Осталось " + HuttBountyBoard.DaysLeft(g.huttBountyDeadline) + " дн.");
                    if (kind == 2 && g.huttBountyOutpost != null)
                    {
                        p.Note("Поселение: " + g.huttBountyOutpost.Label + " · сектор " + g.huttBountyOutpost.Tile + ". Используйте обычную карту мира и караван.");
                        p.Note(g.huttBountyOutpostEngaged ? "Гарнизон обнаружен." : "Необходимо присутствие ваших бойцов на карте поселения.");
                    }
                    else if (kind == 1) p.Note("Оглушите цель и захватите её стандартной командой игры.");
                    p.ActionRow("Отказаться от заказа", "Награда не начисляется, срок ожидания сохраняется.", () => HuttBountyBoard.Abandon(g), null, "Отменить текущий заказ?");
                    return;
                }
                bool transfer = kind == 1 && g.huttBountyState == 2;
                if (g.huttBountyState == 3) p.Note("Пленник передан. Награда ожидает доставки.");
                p.ActionRow(transfer ? "Передать пленника" : "Забрать награду",
                    transfer ? "Живой пленник покинет колонию; после передачи начисляется награда." : "Получить подтверждённую награду на домашней карте.",
                    () => g.TryDeliverHuttBounty(map), access ?? (transfer && g.huttBountyTarget?.Map != map ? "Откройте карту, где содержится пленник." : null),
                    transfer ? "Передать живого пленника картелю?" : null);
                return;
            }
            string blocked = access ?? (HuttBountyBoard.Ready ? null : "Система заказов недоступна.") ?? Panel.Wait(g.huttBountyNextOffer);
            var targets = HuttBountyBoard.FindTargets(map);
            foreach (int kind in new[] { 0, 1, 3 })
            {
                int choice = kind;
                p.ActionRow(kind == 0 ? "Заказ на устранение" : kind == 1 ? "Заказ на захват" : "Розыск опасной цели",
                    HuttBountyBoard.RewardFor(kind) + " серебра · выберите реальную видимую вражескую цель на домашней карте.",
                    () =>
                    {
                        var options = HuttBountyBoard.FindTargets(map, choice == 3).Select(t => new FloatMenuOption(t.LabelShort + " · " + t.Faction.Name, () =>
                        {
                            if (!HuttBountyBoard.Accept(map, t, choice)) GalacticGame.Notice("Цель или заказ больше недоступны.");
                        })).ToList();
                        if (options.Count == 0) return false;
                        Find.WindowStack.Add(new FloatMenu(options));
                        return true;
                    }, blocked ?? ((kind == 3 ? HuttBountyBoard.FindTargets(map, true).Count : targets.Count) == 0 ? "Нет подходящих целей." : null));
            }
            p.ActionRow("Заказ на гарнизон", "500 серебра · 12 суток · подавить защитников вражеского поселения с участием ваших бойцов.", () =>
            {
                var options = HuttBountyBoard.FindOutposts().Select(t => new FloatMenuOption(t.Label + " · " + t.Faction.Name + " · " + t.Tile, () =>
                {
                    if (!HuttBountyBoard.AcceptOutpost(map, t)) GalacticGame.Notice("Поселение или заказ больше недоступны.");
                })).ToList();
                if (options.Count == 0) return false;
                Find.WindowStack.Add(new FloatMenu(options));
                return true;
            }, blocked ?? (HuttBountyBoard.FindOutposts().Count == 0 ? "Нет подходящих вражеских поселений." : null));
        }

        internal static void RenderCisSupply(GalacticGame g, Panel p, Map map)
        {
            if (CisFactionSystems.CisFaction == null && !g.cisSupplyRewardPending) return;
            p.Head("Промышленные заказы КНС");
            if (g.cisSupplyRewardPending)
            {
                p.ActionRow("Забрать 420 серебра", "Ресурсы уже переданы; повторное списание не требуется.",
                    () => g.DeliverCisSupply(map), map == null || !map.IsPlayerHome ? "Откройте домашнюю карту." : null);
                return;
            }
            p.ActionRow("Поставить материалы", "10 дюрастали + 2 микросхемы → 420 серебра и до +8 к отношениям. Раз в 12 суток.",
                () => CisFactionSystems.Supply(g, map), CisFactionSystems.SupplyReason(g, map),
                "Передать материалы КНС?");
        }

        internal static void RenderDebt(GalacticGame g, Panel p, Map map)
        {
            HuttDebtOffice.Refresh(g);
            if (!g.hanDebtOpened) return;
            p.Info("Долг пилота", g.hanDebtBalance <= 0 ? "Погашен." :
                "Остаток: " + g.hanDebtBalance + " серебра · Отказов: " + g.hanDebtRefusals + "/3.");
            if (g.hanDebtBalance <= 0) return;
            string home = map == null || !map.IsPlayerHome ? "Откройте домашнюю карту." :
                !HuttDebtOffice.PilotAtHome(g) ? "Пилот должен быть в домашней колонии." : null;
            if (HuttDebtOffice.DemandActive(g))
                p.Note("До ответа на требование " + HuttBountyBoard.DaysLeft(g.hanDebtDemandUntil) + " дн.", true);
            p.ActionRow("Погасить долг", "Оплатить остаток и улучшить отношения на 5 (до максимума +100).", () => HuttDebtOffice.Pay(g, map),
                home ?? Panel.Stock(map, "Silver", g.hanDebtBalance), "Погасить долг?");
            if (HuttDebtOffice.DemandActive(g))
            {
                p.ActionRow("Договориться о скидке", "900 → 600 серебра. Отношения от −20; общение 10 или шифр. Один раз.",
                    () => HuttDebtOffice.Negotiate(g, map), home ?? (HuttDebtOffice.CanNegotiate(g, map) ? null : "Условия переговоров не выполнены."));
                p.ActionRow("Отказаться", "До −5 к отношениям. Не более трёх штрафных требований.",
                    () => HuttDebtOffice.Refuse(g), home, "Отказаться от требования?");
            }
        }

        internal static void RenderCisDeployment(Panel p, Pawn owner)
        {
            p.Head("Боевые дроиды КНС · " + CisFactionSystems.UnitCount(owner.Map) + "/" + CisFactionSystems.UnitLimit + " на карте");
            p.Note("Изготовьте модули на штатной линии сборки через список заданий верстака. Развернуть можно после исследования; команды — при выборе самого дроида.");
            foreach (var profile in CisFactionSystems.Profiles)
            {
                var def = DefDatabase<ThingDef>.GetNamedSilentFail(profile.Module);
                p.Info(profile.Name, profile.Role + " · Модулей на складе: " + GalacticGame.Count(owner.Map, profile.Module),
                    def?.uiIcon);
                p.ActionRow("Развернуть", "Создать дроида рядом с владельцем.", () => CisFactionSystems.Deploy(owner, profile), CisFactionSystems.DeployReason(owner, profile));
            }
            p.Head("Тяжёлая машина");
            var vehicle = DefDatabase<ThingDef>.GetNamedSilentFail(CisSiegeVehicle.ModuleId);
            p.Info("Вал-12 «Цитадель»", "Машина 2×2. Экипаж: поселенец или дроид КНС. Площадной урон, разброс и длительная перезарядка.",
                vehicle?.uiIcon);
            p.ActionRow("Развернуть машину", "Соберите шасси на сборочном терминале. Нужна свободная площадка 2×2.",
                () => CisSiegeVehicle.Deploy(owner), CisSiegeVehicle.DeployReason(owner));
        }
    }
}
