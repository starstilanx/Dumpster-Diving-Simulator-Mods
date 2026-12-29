using DDS.Phone;
using DDS_StorageWars.Core;
using HarmonyLib;
using UnityEngine;

namespace DDS_StorageWars.Patches
{
    [HarmonyPatch]
    internal static class StorageWarsPatches
    {
        [HarmonyPatch(typeof(StorageAuction), "PlanLoot")]
        [HarmonyPostfix]
        private static void PostfixPlanLoot(StorageAuction __instance)
        {
            StorageWarsManager.ApplyThemeToPlannedLoot(__instance);
        }

        [HarmonyPatch(typeof(StorageAuction), "BeginLive")]
        [HarmonyPostfix]
        private static void PostfixBeginLive(StorageAuction __instance)
        {
            StorageWarsManager.ApplyRivalsToLiveAuction(__instance);
        }

        [HarmonyPatch(typeof(StorageAuction), "TickBotChat")]
        [HarmonyPostfix]
        private static void PostfixTickBotChat(StorageAuction __instance)
        {
            StorageWarsManager.TryInjectRivalTrashTalk(__instance);
        }

        [HarmonyPatch(typeof(StorageAuction), "ResolveLive")]
        [HarmonyPostfix]
        private static void PostfixResolveLive(StorageAuction __instance)
        {
            StorageWarsManager.OnAuctionResolved(__instance);
        }

        [HarmonyPatch(typeof(StorageAuction), nameof(StorageAuction.GunHedef), MethodType.Getter)]
        [HarmonyPostfix]
        private static void PostfixDailyAuctionCount(ref int __result)
        {
            int bonus = StorageWarsPlugin.ExtraDailyAuctions != null ? Mathf.Clamp(StorageWarsPlugin.ExtraDailyAuctions.Value, 0, 5) : 2;
            __result += bonus;
        }

        [HarmonyPatch(typeof(StorageAuction), nameof(StorageAuction.QrHoursOpen), MethodType.Getter)]
        [HarmonyPostfix]
        private static void PostfixQrHoursOpen(ref bool __result)
        {
            if (!__result && StorageWarsManager.Allow24hQrScan)
            {
                __result = true;
            }
        }

        [HarmonyPatch(typeof(DepotRevealCinematic), "OnDoorOpened")]
        [HarmonyPrefix]
        private static bool PrefixSkipRevealCinematic()
        {
            return !StorageWarsManager.SkipRevealCinematic;
        }
    }
}
