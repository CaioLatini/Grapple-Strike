namespace GrappleStrike
{
    /// <summary>Deaths without a weapon use these negative ids in the kill feed and the death screen.</summary>
    public static class DeathCause
    {
        public const int OutOfMap = -1, Fall = -2, Crash = -3, Hook = -4;

        public static string Name(int id)
        {
            switch (id)
            {
                case Fall: return Loc.T("queda");
                case Crash: return Loc.T("batida");
                case Hook: return Loc.T("arpão");
                default: return LapsoTemporalMap.Instance != null ? Loc.T("à deriva no espaço") : Loc.T("queda do mapa");
            }
        }

        public static string Screen(int id)
        {
            switch (id)
            {
                case Fall: return Loc.T("Caiu de muito alto");
                case Crash: return Loc.T("Bateu forte demais");
                case Hook: return Loc.T("Arpoado");
                default: return LapsoTemporalMap.Instance != null ? Loc.T("Ficou à deriva no espaço") : Loc.T("Caiu do mapa");
            }
        }
    }
}
