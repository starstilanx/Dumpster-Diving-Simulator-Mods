using System;
using System.Collections.Generic;
using System.Reflection;
using DDS.Phone;
using DDS.SaveSystem;
using DDS_ModFramework.Assets;
using DDS_ModFramework.Events;
using DDS_ModFramework.Phone;
using DDS_ModFramework.Save;
using DDS_ModFramework.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DDS_ModFramework.Patches
{
    [HarmonyPatch]
    internal static class SaveLifecyclePatches
    {
        [HarmonyPatch(typeof(SaveOrchestrator), nameof(SaveOrchestrator.ResetRuntimeStaticsForNewGame))]
        [HarmonyPostfix]
        private static void OnResetNewGame()
        {
            ModSaveRegistry.ResetAll();
            DDSEvents.RaiseNewGameStarted();
        }

        [HarmonyPatch(typeof(SaveOrchestrator), nameof(SaveOrchestrator.ApplyPhase1))]
        [HarmonyPostfix]
        private static void OnApplyPhase1(SaveData d)
        {
            int slot = (d != null && d.meta != null) ? d.meta.slotIndex : SaveManager.ActiveSlot;
            ModSaveRegistry.LoadAllForSlot(slot);
            DDSEvents.RaiseGameLoaded(slot);
        }
    }

    /// <summary>
    /// Injects custom apps registered via PhoneAppRegistry into PhoneHomeUI's home screen
    /// with native rounded corners and clean 12-apps-per-page (4x3) pagination.
    /// </summary>
    [HarmonyPatch(typeof(PhoneHomeUI))]
    internal static class PhoneHomeAppPatches
    {
        private const int AppsPerPage = 12; // 4 columns x 3 rows

        private sealed class InjectedAppVisual
        {
            public PhoneAppDef Def;
            public RectTransform Slot;
            public RectTransform Label;
            public GameObject BadgeDot;
        }

        private sealed class PhonePageState
        {
            public int CurrentPage;
            public int TotalPages = 1;
            public RectTransform PagerRoot;
            public RectTransform DotsContainer;
            public Button PrevBtn;
            public Button NextBtn;
            public readonly List<Image> Dots = new List<Image>();
            public readonly List<InjectedAppVisual> ModApps = new List<InjectedAppVisual>();
        }

        private static readonly Dictionary<int, PhonePageState> _states = new Dictionary<int, PhonePageState>();
        private static readonly FieldInfo _homeField = AccessTools.Field(typeof(PhoneHomeUI), "home");
        private static readonly MethodInfo _gxMethod = AccessTools.Method(typeof(PhoneHomeUI), "GX");
        private static readonly MethodInfo _gyMethod = AccessTools.Method(typeof(PhoneHomeUI), "GY");
        private static readonly FieldInfo _izgaraField = AccessTools.Field(typeof(PhoneHomeUI), "IzgaraSira");
        private static readonly FieldInfo _uygField = AccessTools.Field(typeof(PhoneHomeUI), "uyg");

        [HarmonyPatch("BuildApps")]
        [HarmonyPostfix]
        private static void AfterBuildApps(PhoneHomeUI __instance)
        {
            BuildInjectedAppsAndPager(__instance);
        }

        [HarmonyPatch("Diz")]
        [HarmonyPostfix]
        private static void AfterDiz(PhoneHomeUI __instance)
        {
            ApplyPageLayout(__instance);
        }

        [HarmonyPatch("Update")]
        [HarmonyPostfix]
        private static void AfterUpdate(PhoneHomeUI __instance)
        {
            if (!_states.TryGetValue(__instance.GetInstanceID(), out var state)) return;
            for (int i = 0; i < state.ModApps.Count; i++)
            {
                var item = state.ModApps[i];
                if (item.BadgeDot != null && item.Def.ShowBadgeDot != null)
                {
                    bool show = item.Def.ShowBadgeDot();
                    if (item.BadgeDot.activeSelf != show)
                        item.BadgeDot.SetActive(show);
                }
            }
        }

        [HarmonyPatch("OnDestroy")]
        [HarmonyPostfix]
        private static void AfterDestroy(PhoneHomeUI __instance)
        {
            _states.Remove(__instance.GetInstanceID());
        }

        private static void BuildInjectedAppsAndPager(PhoneHomeUI phone)
        {
            if (phone == null || _homeField == null) return;
            var home = _homeField.GetValue(phone) as RectTransform;
            if (home == null) return;

            int id = phone.GetInstanceID();
            if (_states.TryGetValue(id, out var oldState))
            {
                foreach (var v in oldState.ModApps)
                {
                    if (v.Slot != null) UnityEngine.Object.Destroy(v.Slot.gameObject);
                    if (v.Label != null) UnityEngine.Object.Destroy(v.Label.gameObject);
                }
                if (oldState.PagerRoot != null) UnityEngine.Object.Destroy(oldState.PagerRoot.gameObject);
            }

            var state = new PhonePageState();
            _states[id] = state;

            foreach (var app in PhoneAppRegistry.Apps)
            {
                // Match vanilla PhoneHomeUI.MakeIcon geometry exactly:
                // anchor (0,1), size 76x76 scaled 1.3684211f (= 104x104)
                RectTransform slotRt = PhoneUiKit.Rect($"ModSlot_{app.Id}", home);
                slotRt.anchorMin = new Vector2(0f, 1f);
                slotRt.anchorMax = new Vector2(0f, 1f);
                slotRt.pivot = new Vector2(0.5f, 0.5f);
                slotRt.sizeDelta = new Vector2(76f, 76f);
                slotRt.localScale = Vector3.one * 1.3684211f;

                RectTransform appRt = PhoneUiKit.Rect($"ModApp_{app.Id}", slotRt);
                appRt.anchorMin = new Vector2(0.5f, 0.5f);
                appRt.anchorMax = new Vector2(0.5f, 0.5f);
                appRt.pivot = new Vector2(0.5f, 0.5f);
                appRt.anchoredPosition = Vector2.zero;
                appRt.sizeDelta = new Vector2(76f, 76f);

                Sprite roundedSprite = app.IconSprite != null
                    ? SpriteAssetLoader.RoundCorners(app.IconSprite, 0.23f)
                    : null;

                Image bg;
                if (roundedSprite != null)
                {
                    bg = appRt.gameObject.AddComponent<Image>();
                    bg.sprite = roundedSprite;
                    bg.color = Color.white;
                    bg.preserveAspect = true;
                    bg.raycastTarget = true;
                }
                else
                {
                    bg = PhoneUiKit.Round(appRt, app.AccentColor, 22, raycast: true);
                }

                var capturedApp = app;
                PhoneUiKit.MakeButton(appRt, bg, () =>
                {
                    try { capturedApp.OnClick?.Invoke(); }
                    catch (Exception ex) { FrameworkPlugin.Log?.LogError($"[PhoneAppRegistry] App '{capturedApp.Id}' click error: {ex}"); }
                });

                // Optional notification badge dot (top-right, matching e-CityHall style)
                GameObject dotGo = null;
                if (app.ShowBadgeDot != null)
                {
                    RectTransform dotRt = PhoneUiKit.Rect("BadgeDot", appRt);
                    dotRt.anchorMin = new Vector2(1f, 1f);
                    dotRt.anchorMax = new Vector2(1f, 1f);
                    dotRt.pivot = new Vector2(0.5f, 0.5f);
                    dotRt.anchoredPosition = new Vector2(-4f, -4f);
                    dotRt.sizeDelta = new Vector2(18f, 18f);
                    var dotImg = dotRt.gameObject.AddComponent<Image>();
                    dotImg.sprite = PhoneUiKit.Circle();
                    dotImg.color = app.BadgeColor;
                    dotImg.raycastTarget = false;
                    dotGo = dotRt.gameObject;
                    dotGo.SetActive(app.ShowBadgeDot());
                }

                // Label beneath icon matching vanilla PhoneHomeUI.MakeIcon
                TextMeshProUGUI lbl = PhoneUiKit.Label(home, $"ModLbl_{app.Id}", app.Label ?? app.Id, 19f, PhoneUiKit.Text, TextAlignmentOptions.Center);
                RectTransform lblRt = lbl.rectTransform;
                lblRt.anchorMin = new Vector2(0f, 1f);
                lblRt.anchorMax = new Vector2(0f, 1f);
                lblRt.pivot = new Vector2(0.5f, 0.5f);
                lblRt.sizeDelta = new Vector2(200f, 28f);

                state.ModApps.Add(new InjectedAppVisual
                {
                    Def = app,
                    Slot = slotRt,
                    Label = lblRt,
                    BadgeDot = dotGo
                });
            }

            BuildPagerBar(phone, home, state);
        }

        private static void BuildPagerBar(PhoneHomeUI phone, RectTransform home, PhonePageState state)
        {
            // Centered horizontally under the 4-column grid: GX(0)=640 .. GX(3)=1300 -> center = 970
            // Placed cleanly between row 2 labels (-576) and the dock (~-740)
            RectTransform pager = PhoneUiKit.Rect("ModPagerBar", home);
            pager.anchorMin = new Vector2(0f, 1f);
            pager.anchorMax = new Vector2(0f, 1f);
            pager.pivot = new Vector2(0.5f, 0.5f);
            pager.anchoredPosition = new Vector2(970f, -638f);
            pager.sizeDelta = new Vector2(220f, 36f);

            PhoneUiKit.Round(pager, new Color(0.08f, 0.11f, 0.17f, 0.72f), 18, raycast: false);

            // Prev button (<)
            RectTransform prevRt = PhoneUiKit.Rect("PrevBtn", pager);
            prevRt.anchorMin = new Vector2(0f, 0.5f);
            prevRt.anchorMax = new Vector2(0f, 0.5f);
            prevRt.pivot = new Vector2(0f, 0.5f);
            prevRt.anchoredPosition = new Vector2(8f, 0f);
            prevRt.sizeDelta = new Vector2(36f, 28f);
            Image prevImg = PhoneUiKit.Round(prevRt, new Color(1f, 1f, 1f, 0.08f), 10, raycast: true);
            PhoneUiKit.Label(prevRt, "Txt", "<", 18f, Color.white, TextAlignmentOptions.Center);
            state.PrevBtn = PhoneUiKit.MakeButton(prevRt, prevImg, () => ChangePage(phone, -1));

            // Next button (>)
            RectTransform nextRt = PhoneUiKit.Rect("NextBtn", pager);
            nextRt.anchorMin = new Vector2(1f, 0.5f);
            nextRt.anchorMax = new Vector2(1f, 0.5f);
            nextRt.pivot = new Vector2(1f, 0.5f);
            nextRt.anchoredPosition = new Vector2(-8f, 0f);
            nextRt.sizeDelta = new Vector2(36f, 28f);
            Image nextImg = PhoneUiKit.Round(nextRt, new Color(1f, 1f, 1f, 0.08f), 10, raycast: true);
            PhoneUiKit.Label(nextRt, "Txt", ">", 18f, Color.white, TextAlignmentOptions.Center);
            state.NextBtn = PhoneUiKit.MakeButton(nextRt, nextImg, () => ChangePage(phone, +1));

            // Dots container
            RectTransform dotsRt = PhoneUiKit.Rect("Dots", pager);
            dotsRt.anchorMin = new Vector2(0.5f, 0.5f);
            dotsRt.anchorMax = new Vector2(0.5f, 0.5f);
            dotsRt.pivot = new Vector2(0.5f, 0.5f);
            dotsRt.anchoredPosition = Vector2.zero;
            dotsRt.sizeDelta = new Vector2(120f, 24f);

            state.PagerRoot = pager;
            state.DotsContainer = dotsRt;
        }

        private static void ChangePage(PhoneHomeUI phone, int delta)
        {
            if (phone == null || !_states.TryGetValue(phone.GetInstanceID(), out var state)) return;
            if (state.TotalPages <= 1) return;

            int next = (state.CurrentPage + delta + state.TotalPages) % state.TotalPages;
            SetPage(phone, next);
        }

        private static void SetPage(PhoneHomeUI phone, int page)
        {
            if (phone == null || !_states.TryGetValue(phone.GetInstanceID(), out var state)) return;
            state.CurrentPage = Mathf.Clamp(page, 0, Mathf.Max(0, state.TotalPages - 1));
            ApplyPageLayout(phone);
        }

        private static void ApplyPageLayout(PhoneHomeUI phone)
        {
            if (phone == null || !_states.TryGetValue(phone.GetInstanceID(), out var state)) return;

            // Gather all active vanilla grid apps in their canonical IzgaraSira order
            var visibleEntries = new List<(RectTransform slot, RectTransform label)>();
            try
            {
                var order = _izgaraField?.GetValue(null) as string[];
                var dict = _uygField?.GetValue(phone) as System.Collections.IDictionary;
                if (order != null && dict != null)
                {
                    foreach (string key in order)
                    {
                        if (!dict.Contains(key)) continue;
                        object entry = dict[key];
                        if (entry == null) continue;
                        var slotRt = entry.GetType().GetField("slot")?.GetValue(entry) as RectTransform;
                        var labelRt = entry.GetType().GetField("etiket")?.GetValue(entry) as RectTransform;
                        if (slotRt == null) continue;

                        bool installed = (key == "Mağaza") ? TabletMagaza.Etkin : TabletMagaza.Yuklu(key);
                        if (installed)
                        {
                            visibleEntries.Add((slotRt, labelRt));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                FrameworkPlugin.Log?.LogWarning($"[PhoneHomeAppPatches] Failed reading vanilla apps: {ex.Message}");
            }

            // Append all mod apps registered through PhoneAppRegistry
            foreach (var modApp in state.ModApps)
            {
                if (modApp.Slot != null)
                {
                    visibleEntries.Add((modApp.Slot, modApp.Label));
                }
            }

            state.TotalPages = Mathf.Max(1, Mathf.CeilToInt(visibleEntries.Count / (float)AppsPerPage));
            state.CurrentPage = Mathf.Clamp(state.CurrentPage, 0, state.TotalPages - 1);

            for (int i = 0; i < visibleEntries.Count; i++)
            {
                int pageOfItem = i / AppsPerPage;
                bool onCurrentPage = (pageOfItem == state.CurrentPage);

                var (slot, label) = visibleEntries[i];
                if (slot != null) slot.gameObject.SetActive(onCurrentPage);
                if (label != null) label.gameObject.SetActive(onCurrentPage);

                if (onCurrentPage)
                {
                    int localIdx = i % AppsPerPage;
                    int col = localIdx % 4;
                    int row = localIdx / 4;
                    float x = InvokeGridCoord(_gxMethod, col, 640f + col * 220f);
                    float y = InvokeGridCoord(_gyMethod, row, -148f - row * 176f);

                    if (slot != null) slot.anchoredPosition = new Vector2(x, y);
                    if (label != null) label.anchoredPosition = new Vector2(x, y - 76f);
                }
            }

            RefreshPagerVisuals(phone, state);
        }

        private static void RefreshPagerVisuals(PhoneHomeUI phone, PhonePageState state)
        {
            if (state.PagerRoot == null) return;

            bool showPager = state.TotalPages > 1;
            state.PagerRoot.gameObject.SetActive(showPager);
            if (!showPager) return;

            // Rebuild dots if page count changed
            if (state.Dots.Count != state.TotalPages && state.DotsContainer != null)
            {
                for (int i = state.DotsContainer.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.Destroy(state.DotsContainer.GetChild(i).gameObject);
                state.Dots.Clear();

                float spacing = 22f;
                float startX = -0.5f * (state.TotalPages - 1) * spacing;
                for (int p = 0; p < state.TotalPages; p++)
                {
                    RectTransform dotRt = PhoneUiKit.Rect($"Dot_{p}", state.DotsContainer);
                    dotRt.anchorMin = new Vector2(0.5f, 0.5f);
                    dotRt.anchorMax = new Vector2(0.5f, 0.5f);
                    dotRt.pivot = new Vector2(0.5f, 0.5f);
                    dotRt.anchoredPosition = new Vector2(startX + p * spacing, 0f);
                    dotRt.sizeDelta = new Vector2(11f, 11f);
                    Image img = dotRt.gameObject.AddComponent<Image>();
                    img.sprite = PhoneUiKit.Circle();
                    int capturedPage = p;
                    PhoneUiKit.MakeButton(dotRt, img, () => SetPage(phone, capturedPage));
                    state.Dots.Add(img);
                }
            }

            for (int p = 0; p < state.Dots.Count; p++)
            {
                bool active = (p == state.CurrentPage);
                state.Dots[p].color = active ? Color.white : new Color(1f, 1f, 1f, 0.32f);
                state.Dots[p].rectTransform.localScale = active ? Vector3.one * 1.15f : Vector3.one * 0.85f;
            }
        }

        private static float InvokeGridCoord(MethodInfo mi, int index, float fallback)
        {
            if (mi == null) return fallback;
            try { return (float)mi.Invoke(null, new object[] { index }); }
            catch { return fallback; }
        }
    }
}
