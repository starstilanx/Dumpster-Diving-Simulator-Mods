using DDS_ScrapMarketTicker.Core;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace DDS_ScrapMarketTicker.Patches
{
    [HarmonyPatch]
    internal static class ScrapMarketTickerPatches
    {
        [HarmonyPatch(typeof(ScrapMarket), nameof(ScrapMarket.Multiplier))]
        [HarmonyPostfix]
        private static void PostfixScrapMultiplier(ScrapMaterial m, int day, ref float __result)
        {
            if (day == ScrapMarket.Today)
            {
                float bias = ScrapMarketEngine.GetScrapMarketBias(m);
                __result = Mathf.Clamp(__result * bias, 0.45f, 2.35f);
            }
        }

        [HarmonyPatch(typeof(ScrapYardPriceBoard), "Refresh")]
        [HarmonyPostfix]
        private static void PostfixPriceBoardRefresh(ScrapYardPriceBoard __instance)
        {
            if (__instance == null || __instance.boards == null || __instance.materials == null) return;
            int n = Mathf.Min(__instance.boards.Length, __instance.materials.Length);
            for (int i = 0; i < n; i++)
            {
                TMP_Text t = __instance.boards[i];
                if (t == null) continue;
                ScrapMaterial mat = __instance.materials[i];
                string sym = mat == ScrapMaterial.Bakir ? "COPR"
                    : mat == ScrapMaterial.Aluminyum ? "ALUM"
                    : mat == ScrapMaterial.Elektronik ? "EWST"
                    : null;

                if (sym != null)
                {
                    float pct = ScrapMarketEngine.GetChangePercent(sym);
                    string color = pct >= 0f ? "#38D9A9" : "#FF6B6B";
                    string arrow = pct >= 0f ? "▲" : "▼";
                    t.text += $"\n<size=70%><color={color}>{sym} {arrow}{Mathf.Abs(pct):F1}%</color></size>";
                }
            }
        }

        [HarmonyPatch(typeof(UsedCarMarket), "PriceFor")]
        [HarmonyPostfix]
        private static void PostfixUsedCarPriceFor(ref int __result)
        {
            if (__result > 0)
            {
                __result = Mathf.Max(50, Mathf.RoundToInt(__result * ScrapMarketEngine.GetUsedCarIndexMultiplier()));
            }
        }
    }
}
