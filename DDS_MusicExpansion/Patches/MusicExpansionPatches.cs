using System;
using System.Collections.Generic;
using System.Reflection;
using DDS.Phone;
using DDS_MusicExpansion.Core;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DDS_MusicExpansion.Patches
{
    [HarmonyPatch(typeof(MuzikCalar))]
    internal static class MuzikCalarPatches
    {
        private static readonly FieldInfo KaynakAlbumField = AccessTools.Field(typeof(MuzikCalar), "kaynakAlbum");
        private static readonly FieldInfo KaynakTurField = AccessTools.Field(typeof(MuzikCalar), "kaynakTur");
        private static readonly FieldInfo KuyrukField = AccessTools.Field(typeof(MuzikCalar), "kuyruk");
        private static readonly FieldInfo SiraField = AccessTools.Field(typeof(MuzikCalar), "sira");
        private static readonly FieldInfo SrcField = AccessTools.Field(typeof(MuzikCalar), "src");
        private static readonly FieldInfo BasladiField = AccessTools.Field(typeof(MuzikCalar), "basladi");
        private static readonly MethodInfo BildirMethod = AccessTools.Method(typeof(MuzikCalar), "Bildir");
        private static bool _syncingCatalog;

        [HarmonyPatch(nameof(MuzikCalar.Katalog), MethodType.Getter)]
        [HarmonyPostfix]
        private static void AfterGetKatalog(MuzikKatalog __result)
        {
            if (_syncingCatalog || __result == null) return;
            if (CustomMusicManager.CustomAlbumCount <= 0) return;

            bool alreadyPresent = false;
            for (int i = 0; i < __result.albumler.Count; i++)
            {
                if (CustomMusicManager.IsCustomAlbum(__result.albumler[i]))
                {
                    alreadyPresent = true;
                    break;
                }
            }

            if (!alreadyPresent)
            {
                _syncingCatalog = true;
                try
                {
                    CustomMusicManager.SyncIntoCatalog(__result);
                }
                finally
                {
                    _syncingCatalog = false;
                }
            }
        }

        [HarmonyPatch(nameof(MuzikCalar.TurAd))]
        [HarmonyPrefix]
        private static bool BeforeTurAd(string tur, ref string __result)
        {
            if (string.Equals(tur, CustomMusicManager.CustomGenreKey, StringComparison.Ordinal))
            {
                __result = CustomMusicManager.LocalizedSectionName;
                return false;
            }
            return true;
        }

        [HarmonyPatch(nameof(MuzikCalar.TurRenk))]
        [HarmonyPrefix]
        private static bool BeforeTurRenk(string tur, ref Color __result)
        {
            if (string.Equals(tur, CustomMusicManager.CustomGenreKey, StringComparison.Ordinal))
            {
                __result = CustomMusicManager.CustomAccent;
                return false;
            }
            return true;
        }

        [HarmonyPatch("KuyrukKur")]
        [HarmonyPostfix]
        private static void AfterKuyrukKur(MuzikCalar __instance, MuzikCalar.Parca? ilk)
        {
            if (MusicExpansionPlugin.IncludeInShuffleAll == null || MusicExpansionPlugin.IncludeInShuffleAll.Value)
            {
                return;
            }

            int kaynakAlbum = (int)(KaynakAlbumField?.GetValue(__instance) ?? -1);
            string kaynakTur = KaynakTurField?.GetValue(__instance) as string ?? "";
            if (kaynakAlbum >= 0 || !string.IsNullOrEmpty(kaynakTur))
            {
                return;
            }

            var katalog = MuzikCalar.Katalog;
            var kuyruk = KuyrukField?.GetValue(__instance) as List<MuzikCalar.Parca>;
            if (katalog == null || kuyruk == null || kuyruk.Count == 0) return;

            // Keep custom tracks out of global "Shuffle All" when disabled in config
            kuyruk.RemoveAll(p =>
                (!ilk.HasValue || p.a != ilk.Value.a || p.p != ilk.Value.p) &&
                p.a >= 0 && p.a < katalog.albumler.Count &&
                CustomMusicManager.IsCustomAlbum(katalog.albumler[p.a]));
        }

        [HarmonyPatch("Baslat")]
        [HarmonyPrefix]
        private static bool BeforeBaslat(MuzikCalar __instance)
        {
            var katalog = MuzikCalar.Katalog;
            var kuyruk = KuyrukField?.GetValue(__instance) as List<MuzikCalar.Parca>;
            if (katalog == null || kuyruk == null || kuyruk.Count == 0)
            {
                CustomMusicManager.CancelPendingLazyPlay();
                return true;
            }

            int sira = (int)(SiraField?.GetValue(__instance) ?? 0);
            if (sira < 0 || sira >= kuyruk.Count)
            {
                CustomMusicManager.CancelPendingLazyPlay();
                return true;
            }

            var parca = kuyruk[sira];
            if (parca.a < 0 || parca.a >= katalog.albumler.Count)
            {
                CustomMusicManager.CancelPendingLazyPlay();
                return true;
            }

            var album = katalog.albumler[parca.a];
            if (album == null || album.parcalar == null || parca.p < 0 || parca.p >= album.parcalar.Length)
            {
                CustomMusicManager.CancelPendingLazyPlay();
                return true;
            }

            AudioClip clip = album.parcalar[parca.p];
            if (CustomMusicManager.IsLazySentinel(clip))
            {
                var src = SrcField?.GetValue(__instance) as AudioSource;
                if (src != null)
                {
                    src.Stop();
                    src.clip = null;
                }
                BasladiField?.SetValue(__instance, true);
                BildirMethod?.Invoke(null, null);

                CustomMusicManager.RequestPlayLazyTrack(__instance, album, parca.p);
                return false;
            }

            CustomMusicManager.CancelPendingLazyPlay();
            if (CustomMusicManager.IsCustomAlbum(album))
            {
                CustomMusicManager.NotifyCustomTrackStarted(__instance, album, parca.p);
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(PhoneMuzikUI))]
    internal static class PhoneMuzikUIPatches
    {
        private static readonly FieldInfo PageField = AccessTools.Field(typeof(PhoneMuzikUI), "page");
        private static readonly FieldInfo ContentField = AccessTools.Field(typeof(PhoneMuzikUI), "content");
        private static readonly FieldInfo GovdeField = AccessTools.Field(typeof(PhoneMuzikUI), "govde");
        private static readonly FieldInfo TurField = AccessTools.Field(typeof(PhoneMuzikUI), "tur");
        private static readonly FieldInfo AcikField = AccessTools.Field(typeof(PhoneMuzikUI), "acik");
        private static readonly FieldInfo KaydirField = AccessTools.Field(typeof(PhoneMuzikUI), "kaydir");
        private static readonly MethodInfo KurMethod = AccessTools.Method(typeof(PhoneMuzikUI), "Kur");

        [HarmonyPatch("AlbumSure")]
        [HarmonyPrefix]
        private static bool BeforeAlbumSure(MuzikKatalog.Album a, ref float __result)
        {
            if (CustomMusicManager.IsCustomAlbum(a))
            {
                __result = CustomMusicManager.GetAlbumDuration(a);
                return false;
            }
            return true;
        }

        [HarmonyPatch("Turler")]
        [HarmonyPostfix]
        private static void AfterTurler(ref List<string> __result)
        {
            if (__result == null) return;
            __result.RemoveAll(t => string.Equals(t, CustomMusicManager.CustomGenreKey, StringComparison.Ordinal));
            __result.Add(CustomMusicManager.CustomGenreKey);
        }

        [HarmonyPatch("KapakKoy")]
        [HarmonyPostfix]
        private static void AfterKapakKoy(int a, bool yazili, RectTransform __result)
        {
            if (__result == null) return;
            var katalog = MuzikCalar.Katalog;
            if (katalog == null || a < 0 || a >= katalog.albumler.Count) return;

            if (CustomMusicManager.TryGetCover(katalog.albumler[a], out Sprite customCover))
            {
                var img = __result.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = customCover;
                    img.color = Color.white;
                    img.preserveAspect = false;
                }

                if (yazili)
                {
                    // Hide default text overlay so custom album artwork stays clean
                    Transform titleChild = __result.Find("T");
                    if (titleChild != null)
                    {
                        titleChild.gameObject.SetActive(false);
                    }
                }
            }
        }

        [HarmonyPatch("Kur")]
        [HarmonyPostfix]
        private static void AfterKur(PhoneMuzikUI __instance)
        {
            var govde = GovdeField?.GetValue(__instance) as RectTransform;
            var page = PageField?.GetValue(__instance) as GameObject;
            var content = ContentField?.GetValue(__instance) as RectTransform;
            if (govde == null || page == null || content == null) return;

            string currentTur = TurField?.GetValue(__instance) as string ?? "";
            int openAlbum = (int)(AcikField?.GetValue(__instance) ?? -1);

            float W = ((RectTransform)page.transform).sizeDelta.x;
            float H = (content.rect.height > 10f) ? content.rect.height : 675f;
            float x0 = 280f;
            float mw = W - 250f - 60f;
            float mh = H - 96f;

            EnhanceSidebarSection(govde, H - 96f);

            if (openAlbum < 0 && string.Equals(currentTur, CustomMusicManager.CustomGenreKey, StringComparison.Ordinal))
            {
                EnhanceCustomLibraryView(__instance, govde, x0, mw, mh);
            }
            else if (openAlbum >= 0)
            {
                EnhanceCustomAlbumView(__instance, govde, openAlbum);
            }
        }

        private static void EnhanceSidebarSection(RectTransform govde, float sidebarHeight)
        {
            Transform sidebar = govde.Find("Turler");
            if (sidebar == null || sidebar.childCount == 0) return;

            // The last "Tur" button in the sidebar is always our Custom Music section
            RectTransform customBtn = null;
            for (int i = sidebar.childCount - 1; i >= 0; i--)
            {
                if (sidebar.GetChild(i).name == "Tur")
                {
                    customBtn = sidebar.GetChild(i) as RectTransform;
                    break;
                }
            }

            if (customBtn == null) return;

            float btnY = -customBtn.anchoredPosition.y;
            float btnH = customBtn.sizeDelta.y;
            float spaceBelow = sidebarHeight - (btnY + btnH);

            if (spaceBelow >= 28f)
            {
                // Add a crisp divider + "CUSTOM" section header above the Custom Music button
                float divY = btnY + 4f;
                var divRt = CreateTopLeft(sidebar, "CustomDivider", 18f, divY, 214f, 1f);
                PhoneUiKit.Img(divRt, new Color(1f, 1f, 1f, 0.12f)).raycastTarget = false;

                var hdrLbl = CreateLabel(
                    sidebar,
                    "CustomSectionHeader",
                    Loc.Language == "tr" ? "ÖZEL" : "CUSTOM",
                    11f,
                    new Color(CustomMusicManager.CustomAccent.r, CustomMusicManager.CustomAccent.g, CustomMusicManager.CustomAccent.b, 0.85f),
                    TextAlignmentOptions.MidlineLeft,
                    bold: true,
                    20f,
                    divY + 6f,
                    200f,
                    16f);
                hdrLbl.characterSpacing = 4f;

                customBtn.anchoredPosition = new Vector2(customBtn.anchoredPosition.x, -(btnY + 24f));
            }
            else
            {
                // Tight sidebar: add subtle divider line just above the Custom Music button
                var divRt = CreateTopLeft(sidebar, "CustomDivider", 18f, Mathf.Max(2f, btnY - 2f), 214f, 1f);
                PhoneUiKit.Img(divRt, new Color(1f, 1f, 1f, 0.14f)).raycastTarget = false;
            }

            // Shrink the sidebar label width slightly so it never overlaps the track-count pill
            Transform lblTr = customBtn.Find("T");
            if (lblTr is RectTransform lblRt)
            {
                lblRt.sizeDelta = new Vector2(134f, lblRt.sizeDelta.y);
            }

            // Add track count / scanning pill badge on the right side of the Custom Music sidebar item
            string badgeText = CustomMusicManager.IsScanning
                ? "..."
                : CustomMusicManager.CustomTrackCount.ToString();

            var pillRt = CreateTopLeft(customBtn, "CustomBadge", 178f, (btnH - 22f) * 0.5f, 36f, 22f);
            PhoneUiKit.Round(pillRt, new Color(CustomMusicManager.CustomAccent.r, CustomMusicManager.CustomAccent.g, CustomMusicManager.CustomAccent.b, 0.22f), 11, raycast: false);
            CreateLabel(pillRt, "BadgeTxt", badgeText, 12.5f, CustomMusicManager.CustomAccent, TextAlignmentOptions.Center, bold: true, 0f, 0f, 36f, 22f);
        }

        private static void EnhanceCustomLibraryView(PhoneMuzikUI ui, RectTransform govde, float x0, float mw, float mh)
        {
            bool isTr = Loc.Language == "tr";

            // Header action buttons: "Rescan", "Open Folder", and "Rebuild Cache" placed cleanly beside the "Custom Music" title
            float rescanX = x0 + 245f;
            float rescanW = 122f;
            string rescanLabel = CustomMusicManager.IsScanning
                ? (isTr ? "Taranıyor..." : "Scanning...")
                : (isTr ? "Yeniden Tara" : "Rescan");

            Color rescanBg = CustomMusicManager.IsScanning
                ? new Color(CustomMusicManager.CustomAccent.r, CustomMusicManager.CustomAccent.g, CustomMusicManager.CustomAccent.b, 0.28f)
                : new Color(1f, 1f, 1f, 0.09f);

            var rescanBtn = CreateButton(govde, "CustomRescanBtn", rescanX, 16f, rescanW, 36f, rescanBg, 18, () =>
            {
                if (!CustomMusicManager.IsScanning)
                {
                    CustomMusicManager.RequestRescan(showToast: true, forceFullRebuild: false);
                }
            });
            CreateLabel(rescanBtn, "Txt", rescanLabel, 14.5f,
                CustomMusicManager.IsScanning ? CustomMusicManager.CustomAccent : Color.white,
                TextAlignmentOptions.Center, bold: true, 8f, 0f, rescanW - 16f, 36f);

            float folderX = rescanX + rescanW + 10f;
            float folderW = 136f;
            string folderLabel = isTr ? "Klasörü Aç" : "Open Folder";
            var folderBtn = CreateButton(govde, "CustomFolderBtn", folderX, 16f, folderW, 36f, new Color(1f, 1f, 1f, 0.09f), 18, () =>
            {
                CustomMusicManager.OpenMusicFolder();
            });
            CreateLabel(folderBtn, "Txt", folderLabel, 14.5f, Color.white, TextAlignmentOptions.Center, bold: true, 8f, 0f, folderW - 16f, 36f);

            if (CustomMusicManager.CustomAlbumCount > 0 && !CustomMusicManager.IsScanning)
            {
                float cacheX = folderX + folderW + 10f;
                float cacheW = 148f;
                string cacheLabel = isTr ? "Önbelleği Yenile" : "Rebuild Cache";
                var cacheBtn = CreateButton(govde, "CustomRebuildCacheBtn", cacheX, 16f, cacheW, 36f, new Color(1f, 1f, 1f, 0.065f), 18, () =>
                {
                    CustomMusicManager.ClearCacheAndRescan();
                });
                CreateLabel(cacheBtn, "Txt", cacheLabel, 13.5f, new Color(0.75f, 0.81f, 0.90f, 1f), TextAlignmentOptions.Center, bold: true, 8f, 0f, cacheW - 16f, 36f);
            }

            // Scanning progress banner
            if (CustomMusicManager.IsScanning)
            {
                string progressText = CustomMusicManager.ScanTotalFiles > 0
                    ? (isTr
                        ? $"Özel müzik taranıyor... ({CustomMusicManager.ScanCompletedFiles} / {CustomMusicManager.ScanTotalFiles})"
                        : $"Scanning custom music... ({CustomMusicManager.ScanCompletedFiles} / {CustomMusicManager.ScanTotalFiles})")
                    : (isTr ? "Özel müzik klasörü taranıyor..." : "Scanning custom music folder...");

                var banner = CreateTopLeft(govde, "CustomScanBanner", x0, 62f, mw, 34f);
                PhoneUiKit.Round(banner, new Color(CustomMusicManager.CustomAccent.r, CustomMusicManager.CustomAccent.g, CustomMusicManager.CustomAccent.b, 0.16f), 10, raycast: false);
                CreateLabel(banner, "Txt", progressText, 14.5f, CustomMusicManager.CustomAccent, TextAlignmentOptions.MidlineLeft, bold: true, 16f, 0f, mw - 32f, 34f);
                return;
            }

            // Empty-state card when no custom albums exist yet
            if (CustomMusicManager.CustomAlbumCount == 0)
            {
                Transform shuffleBtn = govde.Find("Karisik");
                if (shuffleBtn != null)
                {
                    shuffleBtn.gameObject.SetActive(false);
                }

                float cardW = Mathf.Min(760f, mw - 20f);
                float cardH = 310f;
                float cardX = x0 + (mw - cardW) * 0.5f;
                float cardY = Mathf.Max(82f, (mh - cardH) * 0.45f);

                var card = CreateTopLeft(govde, "CustomEmptyCard", cardX, cardY, cardW, cardH);
                PhoneUiKit.Round(card, new Color(0.075f, 0.102f, 0.149f, 0.96f), 18, raycast: false);

                var accentBar = CreateTopLeft(card, "AccentBar", 0f, 0f, cardW, 4f);
                PhoneUiKit.Img(accentBar, CustomMusicManager.CustomAccent).raycastTarget = false;

                var eyebrow = CreateLabel(
                    card,
                    "Eyebrow",
                    isTr ? "ÖZEL MÜZİK KÜTÜPHANESİ" : "CUSTOM MUSIC LIBRARY",
                    12.5f,
                    CustomMusicManager.CustomAccent,
                    TextAlignmentOptions.Center,
                    bold: true,
                    24f,
                    26f,
                    cardW - 48f,
                    20f);
                eyebrow.characterSpacing = 3.5f;

                CreateLabel(
                    card,
                    "Title",
                    isTr ? "Henüz özel müzik eklenmedi" : "No Custom Music Found Yet",
                    26f,
                    Color.white,
                    TextAlignmentOptions.Center,
                    bold: true,
                    24f,
                    54f,
                    cardW - 48f,
                    36f);

                string instructions = isTr
                    ? "CustomMusic klasörüne .mp3, .ogg, .wav veya .aiff dosyaları bırakın.\nAlt klasörler ayrı albümler oluşturur; cover.png veya cover.jpg kapak resmi olarak kullanılır."
                    : "Drop .mp3, .ogg, .wav, or .aiff files into your CustomMusic folder.\nSubfolders automatically become albums, and cover.png / cover.jpg sets custom album art.";

                var body = CreateLabel(
                    card,
                    "Body",
                    instructions,
                    15.5f,
                    new Color(0.75f, 0.81f, 0.90f, 1f),
                    TextAlignmentOptions.Center,
                    bold: false,
                    36f,
                    100f,
                    cardW - 72f,
                    66f,
                    wrap: true);
                body.lineSpacing = 6f;

                string folderPath = MusicExpansionPlugin.GetResolvedMusicFolder();
                CreateLabel(
                    card,
                    "Path",
                    folderPath,
                    13f,
                    PhoneUiKit.Sub,
                    TextAlignmentOptions.Center,
                    bold: false,
                    28f,
                    178f,
                    cardW - 56f,
                    24f);

                float btnY = 228f;
                float openW = 240f;
                float scanW = 190f;
                float gap = 16f;
                float startX = (cardW - (openW + scanW + gap)) * 0.5f;

                var openBtn = CreateButton(card, "EmptyOpenBtn", startX, btnY, openW, 44f, CustomMusicManager.CustomAccent, 22, () =>
                {
                    CustomMusicManager.OpenMusicFolder();
                });
                CreateLabel(openBtn, "Txt", isTr ? "Müzik Klasörünü Aç" : "Open Music Folder", 16f, new Color(0.06f, 0.05f, 0.03f, 1f), TextAlignmentOptions.Center, bold: true, 12f, 0f, openW - 24f, 44f);

                var scanBtn = CreateButton(card, "EmptyRescanBtn", startX + openW + gap, btnY, scanW, 44f, new Color(1f, 1f, 1f, 0.1f), 22, () =>
                {
                    CustomMusicManager.RequestRescan(showToast: true);
                });
                CreateLabel(scanBtn, "Txt", isTr ? "Klasörü Tara" : "Rescan Folder", 16f, Color.white, TextAlignmentOptions.Center, bold: true, 12f, 0f, scanW - 24f, 44f);
            }
        }

        private static void EnhanceCustomAlbumView(PhoneMuzikUI ui, RectTransform govde, int openAlbum)
        {
            var katalog = MuzikCalar.Katalog;
            if (katalog == null || openAlbum < 0 || openAlbum >= katalog.albumler.Count) return;
            var album = katalog.albumler[openAlbum];
            if (!CustomMusicManager.IsCustomAlbum(album)) return;

            Transform backTr = govde.Find("Geri");
            if (backTr != null)
            {
                var tmp = backTr.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null)
                {
                    tmp.text = CustomMusicManager.LocalizedSectionName;
                }

                var btn = backTr.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() =>
                    {
                        TurField?.SetValue(ui, CustomMusicManager.CustomGenreKey);
                        AcikField?.SetValue(ui, -1);
                        KurMethod?.Invoke(ui, null);
                    });
                }
            }

            // Populate cached durations for lazy (unloaded) tracks in the track list
            int kaydir = (int)(KaydirField?.GetValue(ui) ?? 0);
            int rowIndex = 0;
            for (int i = 0; i < govde.childCount; i++)
            {
                Transform child = govde.GetChild(i);
                if (child.name != "Parca") continue;

                int trackIndex = kaydir + rowIndex;
                rowIndex++;

                if (trackIndex >= 0 && trackIndex < album.parcalar.Length)
                {
                    float dur = CustomMusicManager.GetTrackDuration(album, trackIndex);
                    if (dur > 0.01f)
                    {
                        var labels = child.GetComponentsInChildren<TextMeshProUGUI>();
                        if (labels != null && labels.Length > 0)
                        {
                            labels[labels.Length - 1].text = MuzikCalar.SureYazi(dur);
                        }
                    }
                }
            }
        }

        private static RectTransform CreateTopLeft(Transform parent, string name, float x, float y, float w, float h)
        {
            RectTransform rt = PhoneUiKit.Rect(name, parent);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static RectTransform CreateButton(Transform parent, string name, float x, float y, float w, float h, Color color, int radius, Action onClick)
        {
            RectTransform rt = CreateTopLeft(parent, name, x, y, w, h);
            Image img = PhoneUiKit.Round(rt, color, radius, raycast: true);
            PhoneUiKit.MakeButton(rt, img, onClick);
            return rt;
        }

        private static TextMeshProUGUI CreateLabel(
            Transform parent,
            string name,
            string text,
            float size,
            Color color,
            TextAlignmentOptions align,
            bool bold,
            float x,
            float y,
            float w,
            float h,
            bool wrap = false)
        {
            TextMeshProUGUI tmp = PhoneUiKit.Label(parent, name, text, size, color, align, bold ? FontStyles.Bold : FontStyles.Normal);
            RectTransform rt = tmp.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = wrap ? TextOverflowModes.Truncate : TextOverflowModes.Ellipsis;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMax = size;
            tmp.fontSizeMin = size * 0.65f;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
