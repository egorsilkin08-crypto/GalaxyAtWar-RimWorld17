namespace SWGalactic
{
    internal enum HuttCartelAccess
    {
        Hostile,
        NeutralHiring,
        BlackMarket
    }

    // Centralized boundaries. Jedi/Sith alignment is deliberately not an input:
    // the Cartel is an independent criminal power.
    internal static class HuttCartelRules
    {
        internal static HuttCartelAccess AccessForGoodwill(int goodwill)
        {
            if (goodwill <= -50) return HuttCartelAccess.Hostile;
            if (goodwill >= 20) return HuttCartelAccess.BlackMarket;
            return HuttCartelAccess.NeutralHiring;
        }

        internal static bool CanHire(int goodwill)
        {
            return goodwill >= -49;
        }

        internal static bool CanUseBlackMarketResearch(int goodwill)
        {
            return goodwill >= 20;
        }

        internal static bool CanLaunchCartelRaid(int goodwill)
        {
            return goodwill <= -50;
        }

        internal static int ClampGoodwill(int goodwill)
        {
            return goodwill < -100 ? -100 : goodwill > 100 ? 100 : goodwill;
        }
    }
}
