using System;
using System.Linq;
using RimWorld;
using Verse;

namespace SWGalactic
{
    public sealed partial class GalacticGame
    {
        private bool senateVersion, senateActive;
        private int senateTrade, senateAmnesty, senateTradeUntil;
        private string senateDelegates, senateLastResult;

        private void ExposeSenate()
        {
            Scribe_Values.Look(ref senateVersion, "swSenateVersion");
            Scribe_Values.Look(ref senateActive, "swSenateActive");
            Scribe_Values.Look(ref senateTrade, "swSenateTrade");
            Scribe_Values.Look(ref senateAmnesty, "swSenateAmnesty");
            Scribe_Values.Look(ref senateTradeUntil, "swSenateTradeUntil");
            Scribe_Values.Look(ref senateDelegates, "swSenateDelegates");
            Scribe_Values.Look(ref senateLastResult, "swSenateLastResult");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (!senateVersion)
                {
                    // Old nonbinding joke ballots were not real resolutions.
                    vote = -1;
                    senateActive = false;
                    nextCouncil = 0;
                }
                senateVersion = true;
                senateTrade = PoliticsRules.Clamp(senateTrade, 0, 4);
                senateAmnesty = PoliticsRules.Clamp(senateAmnesty, 0, 4 - senateTrade);
                senateTradeUntil = Math.Max(0, senateTradeUntil);
                if ((vote < -2 || vote > 1 || vote == -1) && senateActive) senateActive = false;
            }
        }

        public string SenateSummary()
        {
            string result = senateActive
                ? "Делегаты: " + (senateDelegates ?? "—") + "\nТорговый коридор: " + senateTrade + " · Амнистия: " + senateAmnesty
                    + (vote >= 0 ? "\nВаш голос принят: " + SenateResolutionName(vote) + ". Итог после закрытия." : "")
                : "Следующее заседание: " + Powers.Time(Math.Max(0, nextCouncil - Now)) + ".";
            if (senateTradeUntil > Now) result += "\nЗащита торгового коридора: " + Powers.Time(senateTradeUntil - Now) + ".";
            if (!string.IsNullOrEmpty(senateLastResult)) result += "\nПоследнее решение: " + senateLastResult;
            return result;
        }

        public static string SenateResolutionName(int choice) =>
            choice == 0 ? "Торговый коридор" : "Амнистия и деэскалация";

        private void OpenSenate(Map home)
        {
            senateVersion = true;
            senateActive = true;
            vote = -2;
            lastCouncil = Now;
            var factions = PoliticalFactions();
            var choices = factions.Select((f, i) => f == null ? -1 : PoliticsRules.DelegateVote(i, f.PlayerGoodwill)).ToArray();
            senateTrade = choices.Count(c => c == 0);
            senateAmnesty = choices.Count(c => c == 1);
            senateDelegates = string.Join(" · ", Enumerable.Range(0, 4).Where(i => factions[i] != null)
                .Select(i => PoliticsRules.Names[i] + ": " + (choices[i] < 0 ? "воздержалась" : SenateResolutionName(choices[i]))));
            nextCouncil = Now + 30 * Rules.TicksPerDay;
            Letter("Заседание Галактического сената", "Голосуйте в «Галактика → Сенат» в течение 10 дней. Торговый коридор снимает блокаду поставок мода на 10 дней, амнистия снижает розыск и улучшает отношения с Империей. При равенстве решение не принимается.\n" + senateDelegates, home);
        }

        private void SenateTick(Map home, int now)
        {
            if (home == null) return;
            if (senateActive && (long)now >= (long)lastCouncil + 10 * Rules.TicksPerDay)
            {
                int choice = PoliticsRules.SenateWinner(senateTrade, senateAmnesty, vote);
                int a = senateTrade + (vote == 0 ? 1 : 0), b = senateAmnesty + (vote == 1 ? 1 : 0);
                // Retire ballot before applying effects, preventing duplicate results after reload.
                senateActive = false;
                vote = -1;
                nextCouncil = Math.Max(nextCouncil, now + 20 * Rules.TicksPerDay);
                foreach (var map in Find.Maps.Where(m => m.IsPlayerHome)) Sector(map, true);
                string effect;
                if (choice == 0)
                {
                    senateTradeUntil = now + 10 * Rules.TicksPerDay;
                    foreach (var sector in politicalSectors) { sector.blockadeUntil = 0; sector.standing = PoliticsRules.Clamp(sector.standing + 3, 0, 100); }
                    nextSupply = Math.Min(nextSupply, now + 3 * Rules.TicksPerDay);
                    effect = "Блокада поставок мода снята, коридор защищён 10 дней. Следующая автоматическая поставка не позднее трёх дней, если домашняя карта доступна.";
                }
                else if (choice == 1)
                {
                    foreach (var sector in politicalSectors) { sector.wanted = Math.Max(0, sector.wanted - 20); sector.standing = PoliticsRules.Clamp(sector.standing + 3, 0, 100); }
                    var empire = PoliticalFactions()[PoliticsRules.Empire];
                    int delta = empire == null ? 0 : PoliticsRules.ActualDelta(empire.PlayerGoodwill, 5);
                    if (delta != 0 && empire.CanChangeGoodwillFor(Faction.OfPlayer, delta)) empire.TryAffectGoodwillWith(Faction.OfPlayer, delta, true, true);
                    effect = "Имперский розыск снижен на 20. Дипломатия с Империей улучшена до +5, если отношения допускают изменение.";
                }
                else effect = "Голоса разделились. Резолюция не принята.";
                senateLastResult = (choice < 0 ? "Ничья" : SenateResolutionName(choice)) + " (" + a + ":" + b + "). " + effect;
                Letter("Решение Галактического сената", senateLastResult, home);
                QueueReport(now, "A Senate resolution was concluded.", senateLastResult);
            }
            else if (!senateActive && now >= nextCouncil) OpenSenate(home);
        }
    }
}
