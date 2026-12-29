using DDS_PrefabLoader.Core;
using HarmonyLib;
using UnityEngine;

namespace DDS_PrefabLoader.Patches
{
    /// <summary>
    /// Integrates custom loaded .OBJ / .FBX / .BLEND prefabs seamlessly into Dumpster Diver Simulator:
    /// - Dumpster loot pools (YeniGanimetSet, AgirEsyaKatalog, DumpsterHeavyLoot)
    /// - Cleaning & repair bench 3D visuals (TemizlikTezgahi.Sablon, EsyaDurum)
    /// - Tote box visuals & product lookup (ToteBox.FindTemplate, ProductLibrary.FindTemplate)
    /// - World save/restore persistence (RuntimeHeavyItem.FindTemplate)
    /// - Rendered 3D item icons (ItemIconLibrary.Get)
    /// - Themed dumpster categories (PileDigLoot.ItemCategory, PileDigLoot.HeavyCategory)
    /// </summary>
    [HarmonyPatch]
    internal static class PrefabInjectionPatches
    {
        private static bool _injecting;

        [HarmonyPatch(typeof(YeniGanimetSet), nameof(YeniGanimetSet.Instance), MethodType.Getter)]
        [HarmonyPostfix]
        private static void PostfixYeniGanimetInstance(YeniGanimetSet __result)
        {
            if (__result != null && PrefabRegistry.IsLoaded && !_injecting)
            {
                _injecting = true;
                try { PrefabRegistry.TryInjectIntoGameCatalogs(); }
                finally { _injecting = false; }
            }
        }

        [HarmonyPatch(typeof(AgirEsyaKatalog), nameof(AgirEsyaKatalog.Instance), MethodType.Getter)]
        [HarmonyPostfix]
        private static void PostfixAgirKatalogInstance(AgirEsyaKatalog __result)
        {
            if (__result != null && PrefabRegistry.IsLoaded && !_injecting)
            {
                _injecting = true;
                try { PrefabRegistry.TryInjectIntoGameCatalogs(); }
                finally { _injecting = false; }
            }
        }

        [HarmonyPatch(typeof(ProductLibrary), nameof(ProductLibrary.FindTemplate))]
        [HarmonyPostfix]
        private static void PostfixProductFindTemplate(string displayName, ref GarbageItem __result)
        {
            if (__result != null || string.IsNullOrEmpty(displayName)) return;
            var entry = PrefabRegistry.FindByDisplayName(displayName) ?? PrefabRegistry.FindById(displayName);
            if (entry != null && entry.GarbageComponent != null)
            {
                __result = entry.GarbageComponent;
            }
        }

        [HarmonyPatch(typeof(TemizlikTezgahi), nameof(TemizlikTezgahi.Sablon))]
        [HarmonyPostfix]
        private static void PostfixTemizlikSablon(string ad, ref GameObject __result)
        {
            if (__result != null || string.IsNullOrEmpty(ad)) return;
            string clean = StripStatusPrefixes(ad);
            var entry = PrefabRegistry.FindByDisplayName(clean)
                        ?? PrefabRegistry.FindByDisplayName(ad)
                        ?? PrefabRegistry.FindById(clean);
            if (entry != null && entry.Template != null)
            {
                __result = entry.Template;
            }
        }

        [HarmonyPatch(typeof(ToteBox), nameof(ToteBox.FindTemplate))]
        [HarmonyPostfix]
        private static void PostfixToteFindTemplate(string key, ref GameObject __result)
        {
            if (__result != null || string.IsNullOrEmpty(key)) return;
            var entry = PrefabRegistry.FindById(key) ?? PrefabRegistry.FindByDisplayName(key);
            if (entry != null && entry.Template != null)
            {
                __result = entry.Template;
            }
        }

        [HarmonyPatch(typeof(RuntimeHeavyItem), nameof(RuntimeHeavyItem.FindTemplate))]
        [HarmonyPostfix]
        private static void PostfixRuntimeHeavyFindTemplate(string key, ref HeavyItem __result)
        {
            if (__result != null || string.IsNullOrEmpty(key)) return;
            var entry = PrefabRegistry.FindById(key) ?? PrefabRegistry.FindByDisplayName(key);
            if (entry != null && entry.HeavyComponent != null)
            {
                __result = entry.HeavyComponent;
            }
        }

        [HarmonyPatch(typeof(ItemIconLibrary), nameof(ItemIconLibrary.Get))]
        [HarmonyPostfix]
        private static void PostfixItemIconGet(string displayName, ref Sprite __result)
        {
            if (__result != null || string.IsNullOrEmpty(displayName)) return;
            Sprite icon = PrefabIconGenerator.GetIcon(displayName);
            if (icon == null)
            {
                string clean = StripStatusPrefixes(displayName);
                if (clean != displayName) icon = PrefabIconGenerator.GetIcon(clean);
            }
            if (icon != null)
            {
                __result = icon;
            }
        }

        [HarmonyPatch(typeof(PileDigLoot), nameof(PileDigLoot.ItemCategory))]
        [HarmonyPostfix]
        private static void PostfixItemCategory(string displayName, ref string __result)
        {
            if (!string.IsNullOrEmpty(__result) || string.IsNullOrEmpty(displayName)) return;
            var entry = PrefabRegistry.FindByDisplayName(displayName);
            if (entry != null && !string.IsNullOrEmpty(entry.Definition.LootCategory))
            {
                __result = entry.Definition.LootCategory;
            }
        }

        [HarmonyPatch(typeof(PileDigLoot), nameof(PileDigLoot.HeavyCategory))]
        [HarmonyPostfix]
        private static void PostfixHeavyCategory(string prefabFile, ref string __result)
        {
            if (string.IsNullOrEmpty(prefabFile)) return;
            var entry = PrefabRegistry.FindById(prefabFile) ?? PrefabRegistry.FindByDisplayName(prefabFile);
            if (entry != null && !string.IsNullOrEmpty(entry.Definition.HeavyCategory))
            {
                __result = entry.Definition.HeavyCategory;
            }
        }

        [HarmonyPatch(typeof(EsyaDurum), nameof(EsyaDurum.TamirEdilir))]
        [HarmonyPostfix]
        private static void PostfixTamirEdilir(string ad, ref bool __result)
        {
            if (string.IsNullOrEmpty(ad)) return;
            string clean = StripStatusPrefixes(ad);
            var entry = PrefabRegistry.FindByDisplayName(clean);
            if (entry != null)
            {
                __result = entry.Definition.Repairable;
            }
        }

        [HarmonyPatch(typeof(EsyaDurum), nameof(EsyaDurum.Temizlenir))]
        [HarmonyPostfix]
        private static void PostfixTemizlenir(string ad, ref bool __result)
        {
            if (string.IsNullOrEmpty(ad)) return;
            string clean = StripStatusPrefixes(ad);
            var entry = PrefabRegistry.FindByDisplayName(clean);
            if (entry != null)
            {
                __result = entry.Definition.Cleanable;
            }
        }

        private static string StripStatusPrefixes(string ad)
        {
            if (string.IsNullOrEmpty(ad)) return "";
            string s = YeniGanimetSet.TestsizAd(ad);
            string[] prefixes = { "Arızalı ", "İkinci El ", "Mühürlü ", "Kutulu ", "Kullanılmış " };
            for (int i = 0; i < prefixes.Length; i++)
            {
                if (s.StartsWith(prefixes[i]))
                {
                    s = s.Substring(prefixes[i].Length);
                    break;
                }
            }
            return s;
        }
    }
}
