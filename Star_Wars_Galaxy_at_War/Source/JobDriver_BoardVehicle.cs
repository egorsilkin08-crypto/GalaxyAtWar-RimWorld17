using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace SWGalactic
{
    public sealed class JobDriver_BoardVehicle : JobDriver
    {
        private Pawn Vehicle => job.targetA.Thing as Pawn;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => Vehicle == null || Vehicle.Faction != pawn.Faction);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);

            Toil board = ToilMaker.MakeToil("BoardVehicle");
            board.initAction = () =>
            {
                CompVehicleCrew crew = Vehicle?.GetComp<CompVehicleCrew>();
                VehicleCrewRole role = (VehicleCrewRole)job.count;
                if (crew == null || !crew.TryBoard(pawn, role))
                    pawn.jobs.EndCurrentJob(JobCondition.Incompletable);
            };
            board.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return board;
        }
    }
}