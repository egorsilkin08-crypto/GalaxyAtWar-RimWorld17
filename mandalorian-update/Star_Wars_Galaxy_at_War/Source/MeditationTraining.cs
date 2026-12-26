using Verse.AI;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace SWGalactic
{
    // Uses RimWorld's own meditation job factory. Reflection keeps the mod tolerant of
    // installations where the Royalty meditation API is not loaded.
    internal static class MeditationTrainingUtility
    {
        private static bool searched;
        private static MethodInfo meditationJobFactory;

        private static MethodInfo FindFactory()
        {
            if (searched)
                return meditationJobFactory;

            Type utility = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("RimWorld.MeditationUtility", false))
                .FirstOrDefault(t => t != null);
            if (utility == null)
                return null;

            searched = true;
            meditationJobFactory = utility
                .GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(m => m.Name == "GetMeditationJob" && typeof(Job).IsAssignableFrom(m.ReturnType))
                .Where(m =>
                {
                    ParameterInfo[] parameters = m.GetParameters();
                    return parameters.Length > 0
                        && parameters[0].ParameterType == typeof(Pawn)
                        && parameters.Skip(1).All(p => p.IsOptional);
                })
                .OrderBy(m => m.GetParameters().Length)
                .FirstOrDefault();

            return meditationJobFactory;
        }

        public static bool HasMeditationJob(Pawn pawn)
        {
            return pawn != null
                && pawn.jobs != null
                && pawn.jobs.curJob != null
                && pawn.jobs.curJob.def != null
                && (pawn.jobs.curJob.def.defName == "Meditate" || pawn.jobs.curJob.def.defName == "SW_ForceMeditate");
        }

        private static object ReadMember(object target, string name)
        {
            if (target == null)
                return null;

            Type type = target.GetType();
            PropertyInfo property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null)
                return property.GetValue(target);

            FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return field == null ? null : field.GetValue(target);
        }

        public static bool IsActuallyMeditating(Pawn pawn)
        {
            if (!HasMeditationJob(pawn))
                return false;
            if (pawn.jobs.curJob.def.defName == "SW_ForceMeditate")
                return pawn.jobs.curDriver is JobDriver_ForceMeditate && !pawn.Drafted;

            // The Royalty tracker exposes the true meditation state, excluding the
            // walk to the focus object. Fall back to the vanilla job state only if
            // this tracker member is unavailable in the loaded game build.
            object tracker = ReadMember(pawn, "psychicEntropy");
            if (tracker == null)
                return HasMeditationJob(pawn);

            object value = ReadMember(tracker, "IsCurrentlyMeditating");
            return value is bool active ? active : HasMeditationJob(pawn);
        }

        public static Job CreateVanillaMeditationJob(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Map == null || pawn.jobs == null)
                return null;

            MethodInfo factory = FindFactory();
            if (factory == null)
                return null;

            ParameterInfo[] parameters = factory.GetParameters();
            object[] arguments = new object[parameters.Length];
            arguments[0] = pawn;
            for (int i = 1; i < parameters.Length; i++)
                arguments[i] = parameters[i].HasDefaultValue ? parameters[i].DefaultValue : Type.Missing;

            try
            {
                Job job = factory.Invoke(null, arguments) as Job;
                return job != null && job.def != null && job.def.defName == "Meditate" ? job : null;
            }
            catch (Exception ex)
            {
                Exception cause = ex is TargetInvocationException && ex.InnerException != null
                    ? ex.InnerException
                    : ex;
                Log.Warning("[Galaxy at War] Could not create the vanilla meditation job: " + cause.Message);
                return null;
            }
        }

        public static bool TryStart(Pawn pawn)
        {
            if (!GalacticGame.Active(pawn) || pawn.Drafted || pawn.jobs == null) return false;
            Job job = ModsConfig.RoyaltyActive ? CreateVanillaMeditationJob(pawn) : null;
            if (job == null)
            {
                JobDef fallback = DefDatabase<JobDef>.GetNamedSilentFail("SW_ForceMeditate");
                if (!ModContent.Own(fallback)) return false;
                // A real one-hour stationary training job; no Royalty focus required.
                job = JobMaker.MakeJob(fallback, pawn.Position);
            }
            job.playerForced = true;
            return pawn.jobs.TryTakeOrderedJob(job) && HasMeditationJob(pawn);
        }
    }

    // DLC-independent stationary substitute when vanilla cannot offer a focus.
    // The job takes time, can be interrupted, and shares the existing XP/energy gate.
    public sealed class JobDriver_ForceMeditate : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => !GalacticGame.Active(pawn) || pawn.Drafted);
            // 250 ticks of sampling margin ensures one full hour can be credited.
            var wait = Toils_General.Wait(Rules.MeditationTrainingTicks + 250);
            wait.WithProgressBarToilDelay(TargetIndex.A);
            yield return wait;
        }
    }
}
