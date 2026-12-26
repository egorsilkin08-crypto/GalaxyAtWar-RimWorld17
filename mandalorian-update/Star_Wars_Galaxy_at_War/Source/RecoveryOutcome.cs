using System.Linq;
using RimWorld;
using Verse;

namespace SWGalactic
{
    public sealed class RecoveryOutcome : IngestionOutcomeDoer
    {
        protected override void DoIngestionOutcomeSpecial(Pawn pawn, Thing ingested, int ingestedCount)
        {
            if (pawn == null || pawn.Dead || pawn.health == null)
                return;
            foreach (var h in pawn.health.hediffSet.hediffs.Where(h => ModContent.Treatable(h.def)).ToList())
            {
                h.Severity = System.Math.Max(0, h.Severity - .15f * System.Math.Min(ingestedCount, 1));
                if (h.Severity <= .001f && pawn.health.hediffSet.hediffs.Contains(h))
                    pawn.health.RemoveHediff(h);
            }
        }
    }
}
