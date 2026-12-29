using DDS_BlackMarket.Core;
using DDS_ModFramework.Modifiers;
using HarmonyLib;
using UnityEngine;

namespace DDS_BlackMarket.Patches
{
    [HarmonyPatch]
    internal static class BlackMarketPatches
    {
        [HarmonyPatch(typeof(PoliceCatalog), nameof(PoliceCatalog.FineFor))]
        [HarmonyPostfix]
        private static void PostfixPoliceFine(ref int __result)
        {
            if (__result <= 0) return;

            float fineMult = DDSModifiers.GetMultiplier(ModifierKeys.PoliceFine, 0.35f, 2.5f);
            // Extra heat surcharge if player is running hot on ShadowNet
            if (BlackMarketManager.HeatLevel >= 50)
            {
                fineMult *= 1.20f;
            }
            __result = Mathf.Max(25, Mathf.RoundToInt(__result * fineMult));
        }

        [HarmonyPatch(typeof(PawnAlimNoktasi), nameof(PawnAlimNoktasi.Teklif))]
        [HarmonyPostfix]
        private static void PostfixPawnOffer(ref int __result)
        {
            if (__result <= 0) return;
            float mult = DDSModifiers.GetMultiplier(ModifierKeys.PawnPrice, 0.5f, 2.5f);
            if (!Mathf.Approximately(mult, 1f))
            {
                __result = Mathf.Max(1, Mathf.RoundToInt(__result * mult));
            }
        }
    }
}
