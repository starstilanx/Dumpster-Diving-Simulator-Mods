using System.Collections.Generic;
using DDS.Jobs;
using DDS_CustomJobs.Core;
using HarmonyLib;

namespace DDS_CustomJobs.Patches
{
    [HarmonyPatch]
    internal static class CustomJobsPatches
    {
        [HarmonyPatch(typeof(JobBoardManager), "Start")]
        [HarmonyPrefix]
        private static void PrefixBoardStart(JobBoardManager __instance)
        {
            CustomJobsManager.EnsureRegisteredOnBoard(__instance);
        }

        [HarmonyPatch(typeof(JobBoardUI), "VisibleDefs")]
        [HarmonyPostfix]
        private static void PostfixVisibleDefs(ref List<JobDef> __result)
        {
            if (__result == null) return;
            foreach (var spec in CustomJobsManager.Specs)
            {
                if (__result.Find(d => d.id == spec.Id) == null)
                {
                    var def = JobBoardManager.Defs.Find(d => d.id == spec.Id);
                    if (def != null) __result.Add(def);
                }
            }
        }

        [HarmonyPatch(typeof(JobBoardManager), "OnModuleCompleted")]
        [HarmonyPostfix]
        private static void PostfixModuleCompleted(IJobModule m)
        {
            if (m != null && CustomJobsManager.IsCustomJob(m.JobId))
            {
                var def = JobBoardManager.Defs.Find(d => d.id == m.JobId);
                CustomJobsManager.OnJobCompleted(def);
            }
        }

        [HarmonyPatch(typeof(JobBoardManager), nameof(JobBoardManager.CancelActive))]
        [HarmonyPrefix]
        private static void PrefixCancelActive(JobBoardManager __instance)
        {
            if (__instance != null && __instance.ActiveJob != null && CustomJobsManager.IsCustomJob(__instance.ActiveJob.id))
            {
                CustomJobsManager.OnCustomJobCancelled();
            }
        }
    }
}
