using System.Collections.Generic;

namespace SWGalactic
{
    // Canonical Hutt Cartel hunter roster. This is intentionally data-only until each
    // character has bespoke equipment defs and approved four-direction art. The hiring
    // UI must not spawn generic pawns as substitutes for these named characters.
    internal sealed class HuttMercenaryProfile
    {
        internal readonly string Id;
        internal readonly string Name;
        internal readonly string Role;
        internal readonly string SignatureEquipment;
        internal readonly int Price;
        internal readonly bool Elite;

        internal HuttMercenaryProfile(string id, string name, string role,
            string signatureEquipment, int price, bool elite)
        {
            Id = id;
            Name = name;
            Role = role;
            SignatureEquipment = signatureEquipment;
            Price = price;
            Elite = elite;
        }
    }

    internal static class HuttMercenaryRoster
    {
        internal const int MinimumHiringGoodwill = -49;
        internal const int MaximumHiringGoodwill = 100;

        internal static readonly IReadOnlyList<HuttMercenaryProfile> All =
            new List<HuttMercenaryProfile>
            {
                new HuttMercenaryProfile("BobaFett", "Боба Фетт", "Штурмовик / мобильный охотник",
                    "EE-3, реактивный ранец, наручные устройства, мандалорская броня", 24000, true),
                new HuttMercenaryProfile("Bossk", "Босск", "Тяжёлый охотник",
                    "Тяжёлая бластерная винтовка, броня трандошанского охотника", 15500, true),
                new HuttMercenaryProfile("CadBane", "Кэд Бейн", "Точный дуэлянт",
                    "Два бластера, реактивные ботинки, устройства обездвиживания", 22000, true),
                new HuttMercenaryProfile("AurraSing", "Орра Синг", "Снайпер",
                    "Дальнобойная снайперская винтовка, лёгкое снаряжение", 14500, true),
                new HuttMercenaryProfile("Dengar", "Денгар", "Универсальный боец",
                    "Тяжёлый бластер, гранаты, средняя броня", 9500, false),
                new HuttMercenaryProfile("IG88", "IG-88", "Механический убийца",
                    "Встроенные системы вооружения, механическое тело", 25000, true),
                new HuttMercenaryProfile("FourLOM", "4-LOM", "Аналитик / стрелок",
                    "Бластерный пистолет, механическое тело, оптические сенсоры", 12500, false),
                new HuttMercenaryProfile("Zuckuss", "Закусс", "Следопыт",
                    "Бластерный пистолет, гранаты, снаряжение выслеживания", 11500, false),
                new HuttMercenaryProfile("Embo", "Эмбо", "Мобильный стрелок",
                    "Лук-бластер, шляпа-щит, лёгкое снаряжение", 16000, true),
                new HuttMercenaryProfile("ZamWesell", "Зам Уэссел", "Скрытный охотник",
                    "Бластерный пистолет, маскировка, ловушки и гаджеты", 17000, true)
            };

        internal static bool IsHireableAt(int goodwill)
        {
            return HuttCartelRules.CanHire(goodwill) &&
                   goodwill <= MaximumHiringGoodwill;
        }

        internal static HuttMercenaryProfile FindById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var profile in All)
                if (profile.Id == id) return profile;
            return null;
        }
    }
}
