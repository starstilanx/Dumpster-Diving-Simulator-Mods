using System;
using System.Collections.Generic;
using System.Linq;
using DDS.Phone;
using DDS_ModFramework.UI;
using DDS_PrefabLoader.Catalog;
using DDS_PrefabLoader.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DDS_PrefabLoader.UI
{
    /// <summary>
    /// Native DDS Tablet app page for Prefab Studio: browse every loaded .FBX / .OBJ / .BLEND
    /// prefab by pack or item type, inspect its assigned values/profiles, hot-reload CustomPrefabs/,
    /// or spawn any model directly in front of the player for testing & decoration.
    /// </summary>
    public sealed class PhonePrefabLoaderUI : MonoBehaviour
    {
        private static PhonePrefabLoaderUI _inst;

        private PhoneController _phone;
        private RectTransform _screen;
        private RectTransform _content;
        private RectTransform _govde;
        private GameObject _homeScreen;
        private GameObject _page;
        private TextMeshProUGUI _headerRight;
        private bool _built;
        private bool _dirty;

        private string _selectedPack = "ALL";
        private int _packPage = 0;
        private int _kindFilter = 0; // 0=All, 1=SmallItem, 2=HeavyItem
        private int _pageIndex = 0;
        private const int ItemsPerPage = 8;
        private const int PacksPerPage = 8;

        private static readonly Color AppCol = new Color(0.16f, 0.68f, 0.84f, 1f);
        private static readonly Color AccentCyan = new Color(0.22f, 0.82f, 0.94f, 1f);
        private static readonly Color GreenCol = new Color(0.20f, 0.76f, 0.48f, 1f);
        private static readonly Color AmberCol = new Color(0.95f, 0.76f, 0.22f, 1f);
        private static readonly Color PurpleCol = new Color(0.68f, 0.36f, 0.96f, 1f);
        private static readonly Color DarkWell = new Color(0.055f, 0.078f, 0.120f, 1f);
        private static readonly Color PillBg = new Color(0.13f, 0.18f, 0.27f, 1f);

        public static PhonePrefabLoaderUI Get()
        {
            if (_inst == null)
                _inst = FindFirstObjectByType<PhonePrefabLoaderUI>();
            if (_inst == null)
                _inst = new GameObject("PhonePrefabLoaderUI").AddComponent<PhonePrefabLoaderUI>();
            _inst.EnsureBuilt();
            return _inst;
        }

        private void OnEnable() => PrefabRegistry.Changed += MarkDirty;
        private void OnDisable() => PrefabRegistry.Changed -= MarkDirty;
        private void OnDestroy() { if (_inst == this) _inst = null; }

        private void MarkDirty() => _dirty = true;

        public void Open()
        {
            EnsureBuilt();
            if (!_built || _page == null) return;
            PhoneUiKit.ShowPage(_page, _homeScreen);
            RebuildBody();
        }

        public void ToggleInTablet()
        {
            if (!ModalFocusManager.IsInGameplayScene) return;
            EnsureBuilt();
            if (!_built || _phone == null || _page == null) return;

            if (_phone.IsOpen && _page.activeSelf)
            {
                PhoneUiKit.ClosePage(_page);
                return;
            }

            if (!_phone.IsOpen) _phone.OpenHome();
            PhoneUiKit.ShowPage(_page, _homeScreen);
            RebuildBody();
        }

        private void Update()
        {
            if (_page == null || !_page.activeSelf) return;
            if (_dirty)
            {
                _dirty = false;
                RebuildBody();
            }
        }

        private void EnsureBuilt()
        {
            if (_built && _page != null && _phone != null) return;

            _built = false;
            _phone = FindFirstObjectByType<PhoneController>(FindObjectsInactive.Include);
            if (_phone == null) return;

            _screen = _phone.transform.Find("Screen") as RectTransform;
            if (_screen == null) return;

            Transform homeTr = _screen.Find("HomeScreen");
            if (homeTr == null) return;

            _homeScreen = homeTr.gameObject;
            PhoneUiKit.NextPageWide = true;
            _content = PhoneUiKit.BuildPage(_screen, _homeScreen, "Prefab Studio", AppCol, out _page);
            _content.offsetMin = Vector2.zero;
            _content.offsetMax = new Vector2(0f, -92f);
            _headerRight = PhoneUiKit.MockupHeader(_page, "Prefab Studio");
            _govde = PhoneUiKit.Rect("Govde", _content);
            PhoneUiKit.Stretch(_govde);
            _built = true;
        }

        private void RebuildBody()
        {
            if (!_built || _page == null || _govde == null) return;
            ClearChildren(_govde);

            var all = PrefabRegistry.All;
            int smallTotal = all.Count(e => e.GarbageComponent != null);
            int heavyTotal = all.Count(e => e.HeavyComponent != null);

            if (_headerRight != null)
            {
                _headerRight.text = $"Loaded <b>{all.Count}</b> Prefabs   •   <color=#3DDC84><b>{smallTotal}</b> Small Loot</color>   •   <color=#F5C238><b>{heavyTotal}</b> Heavy Items</color>";
            }

            float pageW = ((RectTransform)_page.transform).sizeDelta.x;
            if (pageW < 100f) pageW = 1240f;
            float availH = (_content.rect.height > 10f ? _content.rect.height : 675f) - 12f;

            float pad = 20f;
            float fullW = pageW - pad * 2f;

            // --- TOP BAR: Type Filter + Reload ---
            float topH = 48f;
            RectTransform topBar = TL(_govde, "TopBar", pad, 4f, fullW, topH);
            PhoneUiKit.Round(topBar, new Color(0.08f, 0.13f, 0.20f, 1f), 14);

            MakeBtn(topBar, _kindFilter == 0 ? "ALL TYPES" : "All Types", 10f, 7f, 118f, 34f,
                _kindFilter == 0 ? AppCol : PillBg, Color.white, () => { _kindFilter = 0; _pageIndex = 0; RebuildBody(); });
            MakeBtn(topBar, _kindFilter == 1 ? "SMALL LOOT" : "Small Loot", 136f, 7f, 126f, 34f,
                _kindFilter == 1 ? GreenCol : PillBg, Color.white, () => { _kindFilter = 1; _pageIndex = 0; RebuildBody(); });
            MakeBtn(topBar, _kindFilter == 2 ? "HEAVY ITEMS" : "Heavy Items", 270f, 7f, 126f, 34f,
                _kindFilter == 2 ? AmberCol : PillBg, _kindFilter == 2 ? Color.black : Color.white, () => { _kindFilter = 2; _pageIndex = 0; RebuildBody(); });

            LabelTL(topBar, "Formats: <b>.FBX  .OBJ  .BLEND  .ZIP</b>  (Auto-injected into Dumpsters & Catalog)", 13f, PhoneUiKit.Sub,
                TextAlignmentOptions.MidlineLeft, false, 412f, 0f, fullW - 590f, topH);

            MakeBtn(topBar, "RELOAD PACKS", fullW - 158f, 7f, 146f, 34f, PurpleCol, Color.white, () =>
            {
                PrefabRegistry.LoadAll(forceReload: true);
                DDSUIKit.Toast($"Reloaded {PrefabRegistry.All.Count} custom prefabs from CustomPrefabs/", ScreenToast.Tone.Info);
                RebuildBody();
            });

            // --- PACK FILTER BAR (paginated so all 26+ packs remain reachable) ---
            var packNames = new List<string> { "ALL" };
            foreach (var e in all)
            {
                string p = e.Definition.PackName ?? "custom";
                if (!packNames.Contains(p)) packNames.Add(p);
            }

            int totalPackPages = Mathf.Max(1, Mathf.CeilToInt(packNames.Count / (float)PacksPerPage));
            _packPage = Mathf.Clamp(_packPage, 0, totalPackPages - 1);

            float packBarY = 4f + topH + 8f;
            float packBarH = 38f;
            RectTransform packBar = TL(_govde, "PackBar", pad, packBarY, fullW, packBarH);
            PhoneUiKit.Round(packBar, DarkWell, 10);

            float navW = totalPackPages > 1 ? 38f : 0f;
            if (totalPackPages > 1)
            {
                MakeBtn(packBar, "<", 6f, 4f, navW - 4f, 30f, _packPage > 0 ? AppCol : PillBg, Color.white, () =>
                {
                    if (_packPage > 0) { _packPage--; RebuildBody(); }
                });
                MakeBtn(packBar, ">", fullW - navW - 2f, 4f, navW - 4f, 30f, _packPage < totalPackPages - 1 ? AppCol : PillBg, Color.white, () =>
                {
                    if (_packPage < totalPackPages - 1) { _packPage++; RebuildBody(); }
                });
            }

            int pStart = _packPage * PacksPerPage;
            int pCount = Mathf.Min(PacksPerPage, packNames.Count - pStart);
            float pillGap = 6f;
            float innerX = navW + 8f;
            float innerW = fullW - innerX * 2f;
            float pillW = (innerW - (pCount - 1) * pillGap) / Mathf.Max(1, pCount);
            for (int i = 0; i < pCount; i++)
            {
                string pack = packNames[pStart + i];
                bool sel = string.Equals(_selectedPack, pack, StringComparison.OrdinalIgnoreCase);
                string label = ShortPackLabel(pack);
                string captured = pack;
                MakeBtn(packBar, label, innerX + i * (pillW + pillGap), 4f, pillW, 30f,
                    sel ? AccentCyan : PillBg, sel ? Color.black : PhoneUiKit.Text,
                    () => { _selectedPack = captured; _pageIndex = 0; RebuildBody(); });
            }

            // --- FILTERED LIST ---
            var filtered = all.Where(e =>
            {
                if (_kindFilter == 1 && e.GarbageComponent == null) return false;
                if (_kindFilter == 2 && e.HeavyComponent == null) return false;
                if (!string.Equals(_selectedPack, "ALL", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(e.Definition.PackName, _selectedPack, StringComparison.OrdinalIgnoreCase))
                    return false;
                return true;
            }).ToList();

            int totalPages = Mathf.Max(1, Mathf.CeilToInt(filtered.Count / (float)ItemsPerPage));
            _pageIndex = Mathf.Clamp(_pageIndex, 0, totalPages - 1);

            float gridY = packBarY + packBarH + 10f;
            float footerH = 44f;
            float gridH = availH - gridY - footerH - 8f;

            if (filtered.Count == 0)
            {
                RectTransform emptyCard = TL(_govde, "Empty", pad, gridY, fullW, gridH);
                PhoneUiKit.Round(emptyCard, PhoneUiKit.Card, 16);
                LabelTL(emptyCard,
                    "No prefabs match this filter.\n<color=#94A3B8>Drop .zip, .fbx, .obj, or .blend files into BepInEx/plugins/DDS_PrefabLoader/CustomPrefabs/ and click RELOAD PACKS.</color>",
                    15f, PhoneUiKit.Sub, TextAlignmentOptions.Center, false, 24f, 24f, fullW - 48f, gridH - 48f);
            }
            else
            {
                int start = _pageIndex * ItemsPerPage;
                int count = Mathf.Min(ItemsPerPage, filtered.Count - start);
                int cols = 2;
                int rows = 4;
                float gapX = 12f;
                float gapY = 10f;
                float cardW = (fullW - gapX) / cols;
                float cardH = (gridH - gapY * (rows - 1)) / rows;

                for (int i = 0; i < count; i++)
                {
                    var entry = filtered[start + i];
                    int col = i % cols;
                    int row = i / cols;
                    float cx = pad + col * (cardW + gapX);
                    float cy = gridY + row * (cardH + gapY);

                    BuildPrefabCard(_govde, entry, cx, cy, cardW, cardH);
                }
            }

            // --- PAGINATION FOOTER ---
            float footY = gridY + gridH + 8f;
            RectTransform footer = TL(_govde, "Footer", pad, footY, fullW, footerH);
            PhoneUiKit.Round(footer, DarkWell, 12);

            MakeBtn(footer, "< PREV", 10f, 6f, 110f, 32f, _pageIndex > 0 ? AppCol : PillBg, Color.white, () =>
            {
                if (_pageIndex > 0) { _pageIndex--; RebuildBody(); }
            });

            LabelTL(footer, $"Showing <b>{filtered.Count}</b> prefabs   •   Page <b>{_pageIndex + 1}</b> / <b>{totalPages}</b>",
                14f, PhoneUiKit.Text, TextAlignmentOptions.Center, false, 130f, 0f, fullW - 260f, footerH);

            MakeBtn(footer, "NEXT >", fullW - 120f, 6f, 110f, 32f, _pageIndex < totalPages - 1 ? AppCol : PillBg, Color.white, () =>
            {
                if (_pageIndex < totalPages - 1) { _pageIndex++; RebuildBody(); }
            });
        }

        private void BuildPrefabCard(RectTransform parent, LoadedPrefabEntry entry, float x, float y, float w, float h)
        {
            var def = entry.Definition;
            RectTransform card = TL(parent, "Card_" + def.Id, x, y, w, h);
            PhoneUiKit.Round(card, PhoneUiKit.Card, 14);

            // Thumbnail box
            float iconSize = Mathf.Min(h - 16f, 84f);
            RectTransform iconBg = TL(card, "IconBg", 10f, (h - iconSize) * 0.5f, iconSize, iconSize);
            PhoneUiKit.Round(iconBg, DarkWell, 10);

            if (entry.Icon != null)
            {
                RectTransform iconRt = TL(iconBg, "IconImg", 4f, 4f, iconSize - 8f, iconSize - 8f);
                var img = iconRt.gameObject.AddComponent<Image>();
                img.sprite = entry.Icon;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }

            float textX = 10f + iconSize + 12f;
            float btnW = 92f;
            float textW = w - textX - btnW - 18f;

            string kindTag = def.Kind == PrefabKind.HeavyItem
                ? "<color=#F5C238>[HEAVY]</color>"
                : "<color=#3DDC84>[LOOT]</color>";
            string fmtTag = $"<color=#60A5FA>[{entry.SourceFormat}]</color>";
            string rarHex = RarityHex(def.Rarity);

            LabelTL(card, $"<b>{def.DisplayName}</b>  {kindTag} {fmtTag}", 14.5f, PhoneUiKit.Text,
                TextAlignmentOptions.MidlineLeft, false, textX, 6f, textW, h * 0.34f);

            string stats = $"<color={rarHex}><b>${def.BaseValue:N0}</b></color>  •  {def.MassKg:0.#} kg  •  " +
                           $"{entry.SortedDimensionsMeters.z:0.00}m" +
                           (def.Repairable ? "  •  <color=#5EC8FF>Repairable</color>" : "") +
                           (def.CollectionStars > 0 ? $"  •  <color=#FFD54A>{def.CollectionStars}★ Relic</color>" : "");
            LabelTL(card, stats, 12.5f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, false, textX, h * 0.36f, textW, h * 0.30f);

            string profs = def.Profiles != null && def.Profiles.Length > 0
                ? string.Join(", ", def.Profiles)
                : "general";
            LabelTL(card, $"Pack: {def.PackName}   •   Zones: {profs}", 11.5f, new Color(0.55f, 0.64f, 0.76f),
                TextAlignmentOptions.MidlineLeft, false, textX, h * 0.66f, textW, h * 0.28f);

            var captured = entry;
            MakeBtn(card, "SPAWN", w - btnW - 10f, (h - 36f) * 0.5f, btnW, 36f,
                def.Kind == PrefabKind.HeavyItem ? AmberCol : GreenCol,
                def.Kind == PrefabKind.HeavyItem ? Color.black : Color.white,
                () =>
                {
                    var spawned = PrefabRegistry.SpawnInFrontOfPlayer(captured);
                    if (spawned != null)
                    {
                        DDSUIKit.Toast($"Spawned <b>{captured.Definition.DisplayName}</b> (${captured.Definition.BaseValue})", ScreenToast.Tone.Info);
                    }
                    else
                    {
                        DDSUIKit.Toast("Could not spawn prefab right now.", ScreenToast.Tone.Danger);
                    }
                });
        }

        private static string ShortPackLabel(string pack)
        {
            switch ((pack ?? "").ToLowerInvariant())
            {
                case "all": return "ALL";
                case "elegan-old-book-pack": return "Old Books";
                case "vintage-books": return "Vintage Books";
                case "exploration-objects": return "Exploration";
                case "gramophone-disk": return "Vinyl";
                case "kitchen-tools-pack": return "Kitchen";
                case "restaurant-kitchen-set": return "Restaurant";
                case "old-sofas": return "Sofas";
                case "halloween": return "Halloween";
                case "kerosene-desk-lamps": return "1800s Lamps";
                case "railroad-oil-lamps": return "Rail Lamps";
                case "antique-globe": return "Globe";
                case "arcade-cabinets": return "Arcades";
                case "old-pc": return "IBM PC";
                case "keyboard-set": return "Keyboards";
                case "air-conditioner": return "AC Unit";
                case "ammo-boxes": return "Ammo Boxes";
                case "chinese-restaurant": return "Chinese Rest.";
                case "perfume-pack": return "Perfumes";
                case "office-assets": return "Office";
                case "utensils-clutter": return "Clutter";
                case "kitchen-set-03": return "Kitchen 03";
                case "industrial-free-props": return "Industrial";
                case "home-kitchen-v3": return "Appliances";
                case "tiny-living": return "Tiny Living";
                case "village-interior": return "Village";
                case "trailer-park-props": return "Trailer Park";
                default: return pack.Length > 13 ? pack.Substring(0, 13) : pack;
            }
        }

        private static string RarityHex(ItemRarity r)
        {
            return r switch
            {
                ItemRarity.Yaygin => "#AEB6C2",
                ItemRarity.AzBulunur => "#66F29A",
                ItemRarity.Nadir => "#4DA6FF",
                ItemRarity.CokNadir => "#FF9E3D",
                ItemRarity.Efsane => "#FF5A52",
                _ => "#AEB6C2"
            };
        }

        // ---- Layout helpers matching PhoneBlackMarketUI ----

        private static RectTransform TL(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = PhoneUiKit.Rect(name, parent);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static TextMeshProUGUI LabelTL(Transform parent, string text, float size, Color color, TextAlignmentOptions align, bool bold, float x, float y, float w, float h)
        {
            var rt = TL(parent, "Txt", x, y, w, h);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button MakeBtn(Transform parent, string label, float x, float y, float w, float h, Color bg, Color fg, Action onClick)
        {
            var rt = TL(parent, "Btn_" + label, x, y, w, h);
            var img = PhoneUiKit.Round(rt, bg, 10);
            img.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() =>
            {
                GameAudio.Click();
                onClick?.Invoke();
            });

            var txtRt = PhoneUiKit.Rect("Label", rt);
            PhoneUiKit.Stretch(txtRt);
            var tmp = txtRt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 12.5f;
            tmp.color = fg;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            return btn;
        }

        private static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                Destroy(t.GetChild(i).gameObject);
        }
    }
}
