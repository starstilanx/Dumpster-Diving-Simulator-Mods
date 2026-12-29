using System;
using System.Collections.Generic;
using DDS.Phone;
using DDS_ModFramework.UI;
using DDS_StorageWars.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DDS_StorageWars.UI
{
    /// <summary>
    /// Native DDS Tablet app page for StorageWars Expanded ("Auction+").
    /// </summary>
    public sealed class PhoneStorageWarsUI : MonoBehaviour
    {
        private static PhoneStorageWarsUI _inst;

        private PhoneController _phone;
        private RectTransform _screen;
        private RectTransform _content;
        private RectTransform _govde;
        private GameObject _homeScreen;
        private GameObject _page;
        private TextMeshProUGUI _headerRight;
        private bool _built;
        private bool _dirty;
        private float _pollTimer;

        private static readonly Color AppCol = new Color(0.88f, 0.66f, 0.18f, 1f);
        private static readonly Color GreenCol = new Color(0.20f, 0.72f, 0.44f, 1f);
        private static readonly Color TealCol = new Color(0.22f, 0.85f, 0.66f, 1f);
        private static readonly Color AmberCol = new Color(0.95f, 0.76f, 0.22f, 1f);
        private static readonly Color BlueCol = new Color(0.22f, 0.46f, 0.76f, 1f);

        public static PhoneStorageWarsUI Get()
        {
            if (_inst == null)
                _inst = FindFirstObjectByType<PhoneStorageWarsUI>();
            if (_inst == null)
                _inst = new GameObject("PhoneStorageWarsUI").AddComponent<PhoneStorageWarsUI>();
            _inst.EnsureBuilt();
            return _inst;
        }

        private void OnEnable()
        {
            StorageWarsManager.Changed += MarkDirty;
        }

        private void OnDisable()
        {
            StorageWarsManager.Changed -= MarkDirty;
        }

        private void OnDestroy()
        {
            if (_inst == this) _inst = null;
        }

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

            _pollTimer += Time.unscaledDeltaTime;
            float interval = (StorageAuction.Instance != null && StorageAuction.Instance.IsLive) ? 0.30f : 1.0f;
            if (_dirty || _pollTimer >= interval)
            {
                _dirty = false;
                _pollTimer = 0f;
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
            _content = PhoneUiKit.BuildPage(_screen, _homeScreen, "Auction+", AppCol, out _page);
            _content.offsetMin = Vector2.zero;
            _content.offsetMax = new Vector2(0f, -92f);
            _headerRight = PhoneUiKit.MockupHeader(_page, "Auction+");
            _govde = PhoneUiKit.Rect("Govde", _content);
            PhoneUiKit.Stretch(_govde);
            _built = true;
        }

        private void RebuildBody()
        {
            if (!_built || _page == null || _govde == null) return;
            ClearChildren(_govde);

            var a = StorageAuction.Instance;
            if (_headerRight != null)
            {
                string funds = a != null ? $"Funds: <color=#3DDC84><b>${StorageAuction.PlayerFunds():N0}</b></color>   •   " : "";
                _headerRight.text = $"{funds}Won: <b>{StorageWarsManager.UnitsWonExpanded}</b>   •   Jackpots: <color=#F2C238><b>{StorageWarsManager.JackpotsWon}</b></color>";
            }

            float pageW = ((RectTransform)_page.transform).sizeDelta.x;
            if (pageW < 100f) pageW = 1240f;
            float availH = (_content.rect.height > 10f ? _content.rect.height : 675f) - 16f;

            float pad = 22f;
            float gap = 16f;
            float leftW = Mathf.Round((pageW - pad * 2f - gap) * 0.55f);
            float rightX = pad + leftW + gap;
            float rightW = Mathf.Max(360f, pageW - pad * 2f - leftW - gap);

            // --- LEFT TOP: Scout Appraisal Report ---
            float scoutH = Mathf.Round(availH * 0.42f);
            RectTransform scoutCard = TL(_govde, "ScoutCard", pad, 4f, leftW, scoutH);
            PhoneUiKit.Round(scoutCard, PhoneUiKit.Card, 18);

            if (a == null)
            {
                LabelTL(scoutCard, "NO AUCTION INSTANCE IN SCENE", 18f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, true, 18f, 18f, leftW - 36f, 28f);
                WrapLabelTL(scoutCard, "Load into town to scout storage lockers, check rival bidder profiles, and join live StorageWars auctions.", 14f, PhoneUiKit.Sub, 18f, 54f, leftW - 36f, scoutH - 70f);
            }
            else
            {
                var theme = StorageWarsManager.CurrentTheme;
                StorageWarsManager.GetScoutEstimate(a, out int estMin, out int estMax);
                string themeName = theme != null ? theme.Title : "Standard Storage Unit";
                string hint = theme != null ? theme.ScoutHint : "Standard abandoned storage locker.";
                Color accent = theme != null ? theme.Accent : AmberCol;

                RectTransform bar = TL(scoutCard, "TopBar", 0f, 0f, leftW, 6f);
                PhoneUiKit.Round(bar, accent, 3);

                LabelTL(scoutCard, $"UNIT #{a.UnitNo}  •  {a.Current.ToString().ToUpperInvariant()}", 11.5f, accent, TextAlignmentOptions.MidlineLeft, true, 18f, 14f, leftW - 36f, 18f);
                LabelTL(scoutCard, themeName, 22f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, true, 18f, 34f, leftW - 36f, 30f);
                LabelTL(scoutCard, $"Scout Appraisal Est.: <color=#3DDC84><b>${estMin:N0} – ${estMax:N0}</b></color>   (Start: ${a.StartPrice})", 15.5f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, false, 18f, 70f, leftW - 36f, 24f);
                LabelTL(scoutCard, $"Boxes: <b>{a.InfoBoxes}</b>   •   Chests: <b>{a.InfoChests}</b>   •   Bags: <b>{a.InfoBags}</b>   •   Heavy: <b>{a.InfoBigItems}</b>", 14f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, false, 18f, 100f, leftW - 36f, 22f);
                WrapLabelTL(scoutCard, $"<i>\"{hint}\"</i>", 14f, PhoneUiKit.Text, 18f, 134f, leftW - 36f, scoutH - 148f);
            }

            // --- LEFT BOTTOM: Live Auction Status, Feed & Quick Bid Deck ---
            float bidY = 4f + scoutH + 12f;
            float bidH = availH - scoutH - 12f;
            RectTransform bidCard = TL(_govde, "BidCard", pad, bidY, leftW, bidH);
            PhoneUiKit.Round(bidCard, PhoneUiKit.Card, 18);

            string bidHdr;
            if (a != null && a.IsLive)
            {
                string leader = string.IsNullOrEmpty(a.Leader) ? "No bids yet" : a.Leader;
                bidHdr = $"<color=#F2C238><b>LIVE: ${a.CurrentBid}</b></color>  ({leader})   •   NEXT: <b>${a.NextBid}</b>   •   <color=#FF7373>{a.TimeLeft:F1}s</color>";
            }
            else if (a != null && a.Current == StorageAuction.Phase.WonByPlayer)
            {
                bidHdr = $"<color=#3DDC84><b>WON UNIT #{a.UnitNo} FOR ${a.PaidBid}!</b></color>   Code: <b>{a.LockCode}</b>  ({a.LootHoursLeft:F1}h)";
            }
            else
            {
                bidHdr = "LIVE BID ROOM  —  Tap any Theme on the right to start an auction!";
            }
            LabelTL(bidCard, bidHdr, 15.5f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, false, 18f, 14f, leftW - 36f, 26f);

            // Feed well
            float feedWellH = bidH - 110f;
            RectTransform feedWell = TL(bidCard, "FeedWell", 16f, 46f, leftW - 32f, feedWellH);
            PhoneUiKit.Round(feedWell, new Color(0.055f, 0.075f, 0.115f, 1f), 12);

            var feedLines = new List<string>();
            if (a != null && a.Feed != null && a.Feed.Count > 0)
            {
                foreach (var entry in a.Feed)
                {
                    if (entry.system)
                        feedLines.Add($"<color=#F2C238>{entry.chat}</color>");
                    else if (!string.IsNullOrEmpty(entry.chat))
                        feedLines.Add($"<color=#94A3B8>{entry.name}:</color> \"{entry.chat}\"");
                    else
                        feedLines.Add($"<b>{entry.name}</b> bid <color=#3DDC84><b>${entry.amount}</b></color>");
                }
            }
            else
            {
                feedLines.Add("<color=#7A92B0>Live rival bids & trash talk will stream here...</color>");
            }
            WrapLabelTL(feedWell, string.Join("\n", feedLines), 13.5f, PhoneUiKit.Text, 12f, 10f, leftW - 56f, feedWellH - 18f);

            // Quick Bid Buttons
            float btnY = bidH - 52f;
            float btnGap = 8f;
            float bw = (leftW - 32f - btnGap * 3f) / 4f;
            MakeBtn(bidCard, "BID NEXT", 16f + (bw + btnGap) * 0f, btnY, bw, 40f, GreenCol, Color.white, () => DoBid(1));
            MakeBtn(bidCard, "RAISE +2x", 16f + (bw + btnGap) * 1f, btnY, bw, 40f, TealCol, Color.black, () => DoBid(2));
            MakeBtn(bidCard, "RAISE +5x", 16f + (bw + btnGap) * 2f, btnY, bw, 40f, AmberCol, Color.black, () => DoBid(5));
            MakeBtn(bidCard, "GPS DEPOT", 16f + (bw + btnGap) * 3f, btnY, bw, 40f, BlueCol, Color.white, () =>
            {
                if (StorageAuction.Instance != null)
                {
                    StorageAuction.Instance.GuideToDepot();
                    DDSUIKit.Toast("GPS waypoint set to active storage unit!", ScreenToast.Tone.Info);
                }
            });

            // --- RIGHT TOP: Active Rivals ---
            float rivalH = Mathf.Round(availH * 0.30f);
            RectTransform rivalCard = TL(_govde, "RivalsCard", rightX, 4f, rightW, rivalH);
            PhoneUiKit.Round(rivalCard, PhoneUiKit.Card, 16);

            var rLines = new List<string> { "<b>RIVAL BIDDERS</b>" };
            if (StorageWarsManager.ActiveRivalLabels.Count > 0)
            {
                foreach (var r in StorageWarsManager.ActiveRivalLabels) rLines.Add("• " + r);
            }
            else
            {
                foreach (var r in StorageWarsManager.Rivals)
                    rLines.Add($"• <b>{r.Name}</b> — <color=#94A3B8>{r.Archetype}</color>");
            }
            WrapLabelTL(rivalCard, string.Join("\n", rLines), 13f, PhoneUiKit.Text, 16f, 12f, rightW - 32f, rivalH - 22f);

            // --- RIGHT MIDDLE: Launch Themed Auction (Bulk Testing) ---
            float optH = 88f;
            float themeY = 4f + rivalH + 12f;
            float themeH = availH - rivalH - optH - 24f;
            RectTransform themeCard = TL(_govde, "ThemeCard", rightX, themeY, rightW, themeH);
            PhoneUiKit.Round(themeCard, PhoneUiKit.Card, 16);

            LabelTL(themeCard, "START THEMED LIVE AUCTION", 11.5f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, true, 16f, 10f, rightW - 32f, 18f);

            float gTop = 36f;
            float gH = themeH - 48f;
            int cols = 2;
            int rows = 3;
            float gGap = 8f;
            float gw = (rightW - 32f - gGap) / cols;
            float gh = (gH - gGap * (rows - 1)) / rows;

            for (int i = 0; i < StorageWarsManager.Themes.Count; i++)
            {
                var theme = StorageWarsManager.Themes[i];
                int col = i % cols;
                int row = i / cols;
                string capturedId = theme.Id;
                MakeBtn(themeCard, theme.Title, 16f + col * (gw + gGap), gTop + row * (gh + gGap), gw, gh, theme.Accent, Color.black, () =>
                {
                    StorageWarsManager.ForceTestLiveAuction(capturedId);
                    RebuildBody();
                });
            }

            // --- RIGHT BOTTOM: Options & Native Mezat Jump ---
            float optY = themeY + themeH + 12f;
            RectTransform optCard = TL(_govde, "OptCard", rightX, optY, rightW, optH);
            PhoneUiKit.Round(optCard, PhoneUiKit.Card, 16);

            LabelTL(optCard,
                $"24/7 QR Pass: {(StorageWarsManager.Allow24hQrScan ? "<color=#3DDC84><b>ON</b></color>" : "OFF")}   •   Skip Reveal Cutscene: {(StorageWarsManager.SkipRevealCinematic ? "<color=#3DDC84><b>ON</b></color>" : "OFF")}",
                12.5f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, false, 16f, 10f, rightW - 32f, 20f);

            float obw = (rightW - 32f - 16f) / 3f;
            MakeBtn(optCard, "24/7 QR", 16f, 38f, obw, 38f, new Color(0.22f, 0.30f, 0.42f, 1f), Color.white, () =>
            {
                StorageWarsManager.Allow24hQrScan = !StorageWarsManager.Allow24hQrScan;
                RebuildBody();
            });
            MakeBtn(optCard, "SKIP INTRO", 16f + obw + 8f, 38f, obw, 38f, new Color(0.22f, 0.30f, 0.42f, 1f), Color.white, () =>
            {
                StorageWarsManager.SkipRevealCinematic = !StorageWarsManager.SkipRevealCinematic;
                RebuildBody();
            });
            MakeBtn(optCard, "MEZAT APP", 16f + (obw + 8f) * 2f, 38f, obw, 38f, BlueCol, Color.white, () =>
            {
                PhoneMezatUI.Get()?.Open();
            });
        }

        private void DoBid(int mult)
        {
            var a = StorageAuction.Instance;
            if (a == null || !a.IsLive)
            {
                DDSUIKit.Toast("No live auction right now — tap a Theme button on the right!", ScreenToast.Tone.Warn);
                return;
            }
            if (mult <= 1) a.PlayerBid();
            else a.PlayerBidRaise(a.Increment * mult);
            RebuildBody();
        }

        private static void MakeBtn(Transform parent, string label, float x, float y, float w, float h, Color bgCol, Color txtCol, Action onClick)
        {
            RectTransform rt = TL(parent, "Btn_" + label, x, y, w, h);
            Image bg = PhoneUiKit.Round(rt, bgCol, 10, raycast: true);
            var lbl = PhoneUiKit.Label(rt, "T", label, 12.5f, txtCol, TextAlignmentOptions.Center, FontStyles.Bold);
            lbl.textWrappingMode = TextWrappingModes.Normal;
            PhoneUiKit.Stretch(lbl.rectTransform, 6f, 2f, 6f, 2f);
            PhoneUiKit.MakeButton(rt, bg, onClick);
        }

        private static RectTransform TL(Transform parent, string name, float x, float y, float w, float h)
        {
            RectTransform rt = PhoneUiKit.Rect(name, parent);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static TextMeshProUGUI LabelTL(Transform parent, string text, float size, Color color, TextAlignmentOptions align, bool bold, float x, float y, float w, float h)
        {
            var tmp = PhoneUiKit.Label(parent, "T", text, size, color, align, bold ? FontStyles.Bold : FontStyles.Normal);
            RectTransform rt = tmp.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.richText = true;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static TextMeshProUGUI WrapLabelTL(Transform parent, string text, float size, Color color, float x, float y, float w, float h)
        {
            var tmp = PhoneUiKit.Label(parent, "W", text, size, color, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            RectTransform rt = tmp.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.richText = true;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void ClearChildren(RectTransform rt)
        {
            for (int i = rt.childCount - 1; i >= 0; i--)
            {
                GameObject go = rt.GetChild(i).gameObject;
                go.SetActive(false);
                Destroy(go);
            }
        }
    }
}
