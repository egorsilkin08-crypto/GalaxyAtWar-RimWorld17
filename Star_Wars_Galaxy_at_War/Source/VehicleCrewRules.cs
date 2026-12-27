namespace SWGalactic
{
    internal static class VehicleCrewRules
    {
        internal const int Capacity = 2;
        internal static bool IsVehicle(string kind, bool repulsor) =>
            kind == "SW_MobileKindWalker" || (repulsor && kind == "SW_MobileKindCombat");
        internal static bool RequiresCrew(bool vehicle, bool player) => vehicle && player;
        internal static bool CanOperate(bool requiresCrew, int ready) => !requiresCrew || ready > 0;
        internal static bool CanBoard(bool requiresCrew, int occupied, bool eligible) =>
            requiresCrew && eligible && occupied >= 0 && occupied < Capacity;
        internal static bool CanFold(int occupied) => occupied == 0;
        internal static int ShotInterval(int normalInterval, bool requiresCrew, int ready) =>
            requiresCrew && ready == 1 ? normalInterval + ((normalInterval / 2 + 59) / 60) * 60 : normalInterval;
    }
}
