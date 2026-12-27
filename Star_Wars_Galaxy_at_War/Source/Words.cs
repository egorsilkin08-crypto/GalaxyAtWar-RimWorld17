namespace SWGalactic;

public static class Words
{
    public static bool Russian => true;

    public static string T(string en, string ru) => Russian ? ru : en;
    public static string Side(PathSide side) => side == PathSide.Light ? T("Light", "Свет") : side == PathSide.Dark ? T("Dark", "Тьма") : T("Unchosen", "Не выбран");
    public static string A(AbilityId a)
    {
        switch (a)
        {
            case AbilityId.Mend:
                return T("Restore", "Исцеление");
            case AbilityId.Ward:
                return T("Aegis", "Эгида");
            case AbilityId.Pulse:
                return T("Repulse", "Ударная волна");
            case AbilityId.DarkBolt:
                return T("Arc bolt", "Дуговой разряд");
            case AbilityId.Drain:
                return T("Vital siphon", "Поглощение");
            case AbilityId.Command:
                return T("Grasp", "Захват");
            case AbilityId.SoulStrike:
                return T("Soul thrust", "Укол души");
            case AbilityId.Rift:
                return T("Shadow rift", "Разлом теней");
            case AbilityId.Mantle:
                return T("Phantom mantle", "Призрачная мантия");
            case AbilityId.SoulSeal:
                return T("Seal of echoes", "Печать эха");
            case AbilityId.SoulRelay:
                return T("Soul relay", "Обмен энергией");
            default:
                return T("Eclipse", "Затмение");
        }
    }
}
