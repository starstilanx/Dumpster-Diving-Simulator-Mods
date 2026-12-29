using System;
using System.Collections.Generic;
using DDS.Phone;
using DDS_BlackMarket.Core;
using DDS_ModFramework.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DDS_BlackMarket.UI
{
    /// <summary>
    /// Native DDS Tablet app page for ShadowNet (Midnight Fence & Underground Market).
    /// </summary>
    public sealed class PhoneBlackMarketUI : MonoBehaviour
    {
        private static PhoneBlackMarketUI _inst;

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

        private static readonly Color AppCol = new Color(0.62f, 0.28f, 0.92f, 1f);
        private static readonly Color NeonPurple = new Color(0.68f, 0.36f, 0.96f, 1f);
        private static readonly Color GreenCol = new Color(0.20f, 0.72f, 0.44f, 1f);
        private static readonly Color TealCol = new Color(0.22f, 0.85f, 0.66f, 1f);
        private static readonly Color AmberCol = new Color(0.95f, 0.76f, 0.22f, 1f);
        private static readonly Color RedCol = new Color(0.84f, 0.30f, 0.30f, 1f);
        private static readonly Color DarkWell = new Color(0.055f, 0.065f, 0.11f, 1f);

        public static PhoneBlackMarketUI Get()
        {
            if (_inst == null)
                _inst = FindFirstObjectByType<PhoneBlackMarketUI>();
            if (_inst == null)
                _inst = new GameObject("PhoneBlackMarketUI").AddComponent<PhoneBlackMarketUI>();
            _inst.EnsureBuilt();
            return _inst;
        }

        private void OnEnable()
        {
            BlackMarketManager.Changed += MarkDirty;
        }

        private void OnDisable()
        {
            BlackMarketManager.Changed -= MarkDirty;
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
            if (_dirty || _pollTimer >= 1.0f)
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
            _content = PhoneUiKit.BuildPage(_screen, _homeScreen, "ShadowNet", AppCol, out _page);
            _content.offsetMin = Vector2.zero;
            _content.offsetMax = new Vector2(0f, -92f);
            _headerRight = PhoneUiKit.MockupHeader(_page, "ShadowNet");
            _govde = PhoneUiKit.Rect("Govde", _content);
            PhoneUiKit.Stretch(_govde);
            _built = true;
        }

        private void RebuildBody()
        {
            if (!_built || _page == null || _govde == null) return;
            ClearChildren(_govde);

            int cash = PlayerEconomy.Instance != null ? PlayerEconomy.Instance.Money : 0;
            if (_headerRight != null)
            {
                string wanted = WantedSystem.Wanted ? "  •  <color=#FF5A5A><b>WANTED</b></color>" : "";
                _headerRight.text = $"Rank <b>{BlackMarketManager.Rank}</b> ({BlackMarketManager.StreetCred} Cred)   •   Heat <b>{BlackMarketManager.HeatLevel}%</b>   •   Cash <color=#3DDC84><b>${cash:N0}</b></color>{wanted}";
            }

            float pageW = ((RectTransform)_page.transform).sizeDelta.x;
            if (pageW < 100f) pageW = 1240f;
            float availH = (_content.rect.height > 10f ? _content.rect.height : 675f) - 16f;

            float pad = 22f;
            float fullW = pageW - pad * 2f;

            // --- TOP STATUS & ACCESS STRIP ---
            float stripH = 54f;
            RectTransform strip = TL(_govde, "AccessStrip", pad, 4f, fullW, stripH);
            PhoneUiKit.Round(strip, new Color(0.13f, 0.10f, 0.22f, 1f), 14);

            bool open = BlackMarketManager.IsMarketOpen;
            string accessTxt = open
                ? $"<color=#3DDC84><b>● ENCRYPTED CHANNEL ONLINE</b></color>   (Fence Rate: <b>{Mathf.RoundToInt(BlackMarketManager.FenceRate * 100f)}%</b>  •  Fenced: {BlackMarketManager.ItemsFenced})"
                : "<color=#FF7373><b>● DAYLIGHT LOCKOUT</b></color>  —  Opens 20:00–06:00, Rank 3+, or enable 24/7 Override";
            LabelTL(strip, accessTxt, 14f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, false, 16f, 0f, fullW * 0.62f, stripH);

            float sbx = fullW * 0.63f;
            float sbw = (fullW - sbx - 16f - 16f) / 3f;
            MakeBtn(strip, BlackMarketManager.Burner24hOverride ? "24/7: ON" : "24/7: OFF", sbx, 9f, sbw, 36f, NeonPurple, Color.white, () =>
            {
                BlackMarketManager.Burner24hOverride = !BlackMarketManager.Burner24hOverride;
                RebuildBody();
            });
            MakeBtn(strip, "TEST STING", sbx + sbw + 8f, 9f, sbw, 36f, RedCol, Color.white, () =>
            {
                BlackMarketManager.TriggerSting("ShadowNet Sting! Patrols notified!");
                RebuildBody();
            });
            MakeBtn(strip, "NEW GIGS", sbx + (sbw + 8f) * 2f, 9f, sbw, 36f, AmberCol, Color.black, () =>
            {
                BlackMarketManager.RollContracts();
                DDSUIKit.Toast("ShadowNet midnight contracts refreshed!", ScreenToast.Tone.Info);
                RebuildBody();
            });

            // --- TWO COLUMNS BELOW STRIP ---
            float colY = 4f + stripH + 12f;
            float colH = availH - stripH - 12f;
            float gap = 16f;
            float leftW = Mathf.Round((fullW - gap) * 0.50f);
            float rightX = pad + leftW + gap;
            float rightW = fullW - leftW - gap;

            // --- LEFT TOP: Stolen Goods Fence ---
            float fenceH = Mathf.Round(colH * 0.56f);
            RectTransform fenceCard = TL(_govde, "FenceCard", pad, colY, leftW, fenceH);
            PhoneUiKit.Round(fenceCard, PhoneUiKit.Card, 16);

            LabelTL(fenceCard, "HOT MERCHANDISE FENCE (HELD OR WITHIN 14m)", 11.5f, NeonPurple, TextAlignmentOptions.MidlineLeft, true, 16f, 12f, leftW - 120f, 20f);
            MakeBtn(fenceCard, "RESCAN", leftW - 102f, 8f, 86f, 28f, new Color(0.22f, 0.30f, 0.44f, 1f), Color.white, RebuildBody);

            var candidates = BlackMarketManager.ScanNearbyStolenItems(14f);
            if (candidates.Count == 0)
            {
                WrapLabelTL(fenceCard,
                    "No stolen items detected in hand or within 14m.\n\n<color=#94A3B8>Steal any owned heavy item in town (hold pickup until the theft ring fills), keep it in hand or nearby, then tap RESCAN to fence it off the books for cash.</color>",
                    13.5f, PhoneUiKit.Sub, 18f, 56f, leftW - 36f, fenceH - 72f);
            }
            else
            {
                int maxShow = Mathf.Min(4, candidates.Count);
                float listTop = 44f;
                float rowH = (fenceH - listTop - 16f - (maxShow - 1) * 8f) / 4f;
                for (int i = 0; i < maxShow; i++)
                {
                    var cand = candidates[i];
                    RectTransform row = TL(fenceCard, $"Fence_{i}", 14f, listTop + i * (rowH + 8f), leftW - 28f, rowH);
                    PhoneUiKit.Round(row, DarkWell, 12);

                    string tag = cand.Secured ? "<color=#3DDC84>[SECURED]</color>" : "<color=#FF7373>[HOT]</color>";
                    LabelTL(row, $"<b>{cand.Name}</b>  {tag}", 14.5f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, false, 12f, 6f, leftW - 170f, rowH * 0.48f);
                    LabelTL(row, $"Base: ${cand.BaseValue}  •  Fence Offer: ${cand.OfferPrice} Cash", 12f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, false, 12f, rowH * 0.48f, leftW - 170f, rowH * 0.44f);

                    var captured = cand;
                    MakeBtn(row, $"FENCE ${cand.OfferPrice}", leftW - 156f, (rowH - 34f) * 0.5f, 118f, 34f, NeonPurple, Color.white, () =>
                    {
                        bool ok = BlackMarketManager.FenceItem(captured, out string msg);
                        ToastResult(ok, msg);
                        RebuildBody();
                    });
                }
            }

            // --- LEFT BOTTOM: Midnight Contracts ---
            float contY = colY + fenceH + 12f;
            float contH = colH - fenceH - 12f;
            RectTransform contCard = TL(_govde, "ContractsCard", pad, contY, leftW, contH);
            PhoneUiKit.Round(contCard, PhoneUiKit.Card, 16);

            var cLines = new List<string> { "<b>MIDNIGHT CONTRACTS  (OFF-THE-BOOKS CASH + CRED)</b>" };
            foreach (var c in BlackMarketManager.Contracts)
            {
                string st = c.completed ? "<color=#3DDC84><b>[DONE]</b></color>" : $"<color=#F2C238>[{c.progress}/{c.target}]</color>";
                cLines.Add($"{st} <b>{c.title}</b> — ${c.cashReward} + {c.credReward} Cred\n<size=12><color=#94A3B8>  {c.desc}</color></size>");
            }
            WrapLabelTL(contCard, string.Join("\n", cLines), 13.5f, PhoneUiKit.Text, 16f, 12f, leftW - 32f, contH - 22f);

            // --- RIGHT COLUMN: Underground Gear & Shady Services ---
            RectTransform shopCard = TL(_govde, "ShopCard", rightX, colY, rightW, colH);
            PhoneUiKit.Round(shopCard, PhoneUiKit.Card, 16);

            LabelTL(shopCard, "UNDERGROUND GEAR & SERVICES (CASH ONLY)", 11.5f, AmberCol, TextAlignmentOptions.MidlineLeft, true, 16f, 12f, rightW - 32f, 18f);
            LabelTL(shopCard,
                $"Owned: Jammer [{YesNo(BlackMarketManager.OwnJammer)}]  •  Night Ops [{YesNo(BlackMarketManager.OwnNightOps)}]  •  Forged [{YesNo(BlackMarketManager.OwnForgedReceipts)}]",
                12.5f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, false, 16f, 34f, rightW - 32f, 20f);

            var offers = new (string title, string sub, string btnText, Color col, Color txtCol, Action act)[]
            {
                ("Police Scanner Jammer — $240", "Permanent: +35% Escape Rate, -20% Fines, Lower Sting Risk",
                    BlackMarketManager.OwnJammer ? "OWNED" : "BUY $240",
                    new Color(0.22f, 0.46f, 0.76f, 1f), Color.white,
                    () => { bool ok = BlackMarketManager.BuyPerk("jammer", out var m); ToastResult(ok, m); RebuildBody(); }),

                ("Night Ops Gear — $300", "Permanent: +12% Walk/Sprint Speed, -35% Night Fatigue",
                    BlackMarketManager.OwnNightOps ? "OWNED" : "BUY $300",
                    new Color(0.28f, 0.36f, 0.72f, 1f), Color.white,
                    () => { bool ok = BlackMarketManager.BuyPerk("night_ops", out var m); ToastResult(ok, m); RebuildBody(); }),

                ("Forged Pawn Receipts — $350", "Permanent: +20% Pawn Shop Payouts, +15% Door Sale Prices",
                    BlackMarketManager.OwnForgedReceipts ? "OWNED" : "BUY $350",
                    new Color(0.56f, 0.30f, 0.78f, 1f), Color.white,
                    () => { bool ok = BlackMarketManager.BuyPerk("forged", out var m); ToastResult(ok, m); RebuildBody(); }),

                ("Bribe Dispatch (Clear Wanted) — $120", "Instant: Wipes active Police Wanted status & drops -20 Heat",
                    "BRIBE", GreenCol, Color.white,
                    () => { bool ok = BlackMarketManager.BribeDispatchClearWanted(out var m); ToastResult(ok, m); RebuildBody(); }),

                ("Launder $200 Cash -> $180 Card", "Moves cash to clean bank balance (-10% fee) & drops -10 Heat",
                    "LAUNDER", TealCol, Color.black,
                    () => { bool ok = BlackMarketManager.LaunderCash(200, out var m); ToastResult(ok, m); RebuildBody(); }),

                ("Contraband Mystery Crate — $160", "High Risk: Cash jackpot up to $460 + Cred, or a Police Sting!",
                    "GAMBLE", AmberCol, Color.black,
                    () => { bool ok = BlackMarketManager.BuyContrabandCrate(out var m); ToastResult(ok, m); RebuildBody(); })
            };

            float sTop = 62f;
            float sGap = 8f;
            float sRowH = (colH - sTop - 14f - sGap * (offers.Length - 1)) / offers.Length;

            for (int i = 0; i < offers.Length; i++)
            {
                var o = offers[i];
                RectTransform row = TL(shopCard, $"Offer_{i}", 14f, sTop + i * (sRowH + sGap), rightW - 28f, sRowH);
                PhoneUiKit.Round(row, DarkWell, 12);

                LabelTL(row, o.title, 14.5f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, true, 12f, 6f, rightW - 164f, sRowH * 0.46f);
                LabelTL(row, o.sub, 12f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, false, 12f, sRowH * 0.46f, rightW - 164f, sRowH * 0.46f);

                MakeBtn(row, o.btnText, rightW - 144f, (sRowH - 36f) * 0.5f, 106f, 36f, o.col, o.txtCol, o.act);
            }
        }

        private static string YesNo(bool v) => v ? "<color=#3DDC84><b>YES</b></color>" : "NO";

        private static void ToastResult(bool ok, string msg)
        {
            if (!string.IsNullOrEmpty(msg))
                DDSUIKit.Toast(msg, ok ? ScreenToast.Tone.Done : ScreenToast.Tone.Warn);
        }

        private static void MakeBtn(Transform parent, string label, float x, float y, float w, float h, Color bgCol, Color txtCol, Action onClick)
        {
            RectTransform rt = TL(parent, "Btn_" + label, x, y, w, h);
            Image bg = PhoneUiKit.Round(rt, bgCol, 10, raycast: true);
            var lbl = PhoneUiKit.Label(rt, "T", label, 12.5f, txtCol, TextAlignmentOptions.Center, FontStyles.Bold);
            PhoneUiKit.Stretch(lbl.rectTransform, 4f, 0f, 4f);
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
