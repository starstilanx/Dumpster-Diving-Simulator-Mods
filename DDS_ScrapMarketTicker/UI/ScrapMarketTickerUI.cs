using System;
using System.Collections.Generic;
using DDS.Phone;
using DDS_ModFramework.UI;
using DDS_ScrapMarketTicker.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DDS_ScrapMarketTicker.UI
{
    /// <summary>
    /// Native DDS Tablet/Phone app page for ScrapEx (ScrapCrypto, Commodities & Stocks).
    /// Built directly inside PhoneController's Screen via PhoneUiKit.BuildPage — zero stray overlays or menu conflicts.
    /// </summary>
    public sealed class PhoneScrapExUI : MonoBehaviour
    {
        private static PhoneScrapExUI _inst;

        private PhoneController _phone;
        private RectTransform _screen;
        private RectTransform _content;
        private RectTransform _govde;
        private GameObject _homeScreen;
        private GameObject _page;
        private TextMeshProUGUI _paraT;
        private bool _built;
        private bool _dirty;

        private string _selectedSymbol = "COPR";
        private int _lastCash = -1;
        private int _lastCard = -1;
        private int _lastHour = -1;

        private static readonly Color AppCol = new Color(0.14f, 0.56f, 0.88f, 1f);
        private static readonly Color GreenCol = new Color(0.24f, 0.86f, 0.52f, 1f);
        private static readonly Color RedCol = new Color(1f, 0.45f, 0.45f, 1f);
        private static readonly Color AmberCol = new Color(0.95f, 0.76f, 0.22f, 1f);
        private static readonly Color SelectedBg = new Color(0.19f, 0.27f, 0.40f, 1f);
        private static readonly Color DarkWell = new Color(0.055f, 0.075f, 0.115f, 1f);

        private static int Cash => PlayerEconomy.Instance != null ? PlayerEconomy.Instance.Money : 0;
        private static int Card => CreditCard.Instance != null ? CreditCard.Instance.Balance : 0;

        public bool IsPageVisible => _page != null && _page.activeInHierarchy;

        public static PhoneScrapExUI Get()
        {
            if (_inst == null)
                _inst = FindFirstObjectByType<PhoneScrapExUI>();
            if (_inst == null)
                _inst = new GameObject("PhoneScrapExUI").AddComponent<PhoneScrapExUI>();
            _inst.EnsureBuilt();
            return _inst;
        }

        private void OnEnable()
        {
            ScrapMarketEngine.Changed += MarkDirty;
        }

        private void OnDisable()
        {
            ScrapMarketEngine.Changed -= MarkDirty;
        }

        private void OnDestroy()
        {
            if (_inst == this) _inst = null;
        }

        private void MarkDirty() => _dirty = true;

        /// <summary>
        /// Opens ScrapEx inside the Tablet (used when clicking the ScrapEx app icon on PhoneHomeUI).
        /// </summary>
        public void Open()
        {
            EnsureBuilt();
            if (!_built || _page == null) return;
            PhoneUiKit.ShowPage(_page, _homeScreen);
            RebuildBody();
        }

        /// <summary>
        /// Opens the Tablet directly to the ScrapEx page (or closes ScrapEx if already viewing it).
        /// Safe to call from optional gameplay hotkey.
        /// </summary>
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

            if (!_phone.IsOpen)
            {
                _phone.OpenHome();
            }
            PhoneUiKit.ShowPage(_page, _homeScreen);
            RebuildBody();
        }

        private void Update()
        {
            if (_page == null || !_page.activeSelf) return;

            int hr = TimeOfDay.Instance != null ? TimeOfDay.Instance.Hour : -1;
            if (_dirty || Cash != _lastCash || Card != _lastCard || hr != _lastHour)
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
            _content = PhoneUiKit.BuildPage(_screen, _homeScreen, "ScrapEx", AppCol, out _page);
            _content.offsetMin = Vector2.zero;
            _content.offsetMax = new Vector2(0f, -92f);
            _paraT = PhoneUiKit.MockupHeader(_page, "ScrapEx");
            _govde = PhoneUiKit.Rect("Govde", _content);
            PhoneUiKit.Stretch(_govde);
            _built = true;
        }

        private void RebuildBody()
        {
            if (!_built || _page == null || _govde == null) return;

            _lastCash = Cash;
            _lastCard = Card;
            _lastHour = TimeOfDay.Instance != null ? TimeOfDay.Instance.Hour : -1;

            ClearChildren(_govde);

            if (_paraT != null)
            {
                _paraT.text = $"Card  <size=125%><b><color=#3DDC84>${Card:N0}</color></b></size>      Cash  <size=125%><b><color=#3DDC84>${Cash:N0}</color></b></size>";
            }

            float pageW = ((RectTransform)_page.transform).sizeDelta.x;
            if (pageW < 100f) pageW = 1240f;
            float availH = (_content.rect.height > 10f ? _content.rect.height : 675f) - 16f;

            float pad = 22f;
            float gap = 16f;
            float leftW = 410f;
            float rightX = pad + leftW + gap;
            float rightW = Mathf.Max(420f, pageW - pad * 2f - leftW - gap);

            // --- LEFT COLUMN: Watchlist (6 assets) + Portfolio Summary ---
            float portH = 132f;
            float listH = availH - portH - 12f;
            int count = ScrapMarketEngine.Catalog.Count;
            float rowGap = 8f;
            float rowH = (listH - rowGap * (count - 1)) / count;

            for (int i = 0; i < count; i++)
            {
                var def = ScrapMarketEngine.Catalog[i];
                var st = ScrapMarketEngine.GetState(def.Symbol);
                float pct = ScrapMarketEngine.GetChangePercent(def.Symbol);
                bool selected = string.Equals(def.Symbol, _selectedSymbol, StringComparison.OrdinalIgnoreCase);

                float ry = 4f + i * (rowH + rowGap);
                RectTransform row = TL(_govde, $"Row_{def.Symbol}", pad, ry, leftW, rowH);
                Image bg = PhoneUiKit.Round(row, selected ? SelectedBg : PhoneUiKit.Card, 14, raycast: true);

                // Accent pill on left edge
                RectTransform strip = TL(row, "Accent", 0f, 8f, 5f, rowH - 16f);
                PhoneUiKit.Round(strip, def.Accent, 3);

                // Symbol & Name
                LabelTL(row, $"<b>{def.Symbol}</b>  <color=#94A3B8>{def.Name}</color>", 16f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, false, 16f, 6f, 235f, rowH * 0.5f);
                LabelTL(row, def.Kind.ToString().ToUpperInvariant() + (def.LinkedToScrap ? "  •  YARD LINKED" : ""), 10.5f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, true, 16f, rowH * 0.5f, 235f, rowH * 0.42f);

                // Price & Change
                string hex = pct >= 0f ? "#3DDC84" : "#FF7373";
                string arrow = pct >= 0f ? "▲" : "▼";
                string ownedTag = st.sharesOwned > 0 ? $" <color=#F2C238>[{st.sharesOwned}]</color>" : "";
                LabelTL(row, $"${st.price:F2}{ownedTag}", 16f, PhoneUiKit.Text, TextAlignmentOptions.MidlineRight, true, leftW - 170f, 6f, 156f, rowH * 0.5f);
                LabelTL(row, $"<color={hex}>{arrow} {pct:+0.0;-0.0}%</color>", 12.5f, PhoneUiKit.Text, TextAlignmentOptions.MidlineRight, true, leftW - 170f, rowH * 0.5f, 156f, rowH * 0.42f);

                string captured = def.Symbol;
                PhoneUiKit.MakeButton(row, bg, () =>
                {
                    _selectedSymbol = captured;
                    RebuildBody();
                });
            }

            // Portfolio Summary Card (bottom-left)
            RectTransform portCard = TL(_govde, "Portfolio", pad, 4f + listH + 12f, leftW, portH);
            PhoneUiKit.Round(portCard, PhoneUiKit.Card, 16);
            float totalVal = ScrapMarketEngine.GetTotalPortfolioValue();
            float unreal = ScrapMarketEngine.GetTotalUnrealizedPnL();
            int real = ScrapMarketEngine.RealizedProfit;
            string uHex = unreal >= 0f ? "#3DDC84" : "#FF7373";
            string rHex = real >= 0 ? "#3DDC84" : "#FF7373";

            LabelTL(portCard, "PORTFOLIO SUMMARY", 11.5f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, true, 16f, 10f, leftW - 32f, 18f);
            LabelTL(portCard, $"Holdings: <b>${totalVal:N0}</b>   ({ScrapMarketEngine.TotalTrades} trades)", 16f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, false, 16f, 34f, leftW - 32f, 26f);
            LabelTL(portCard, $"Unrealized P/L:  <color={uHex}><b>{unreal:+$0;-$0}</b></color>", 14.5f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, false, 16f, 66f, leftW - 32f, 24f);
            LabelTL(portCard, $"Realized P/L:    <color={rHex}><b>{real:+$0;-$0}</b></color>", 14.5f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, false, 16f, 94f, leftW - 32f, 24f);

            // --- RIGHT COLUMN: Chart + Trade Deck + Market Wire ---
            var selDef = ScrapMarketEngine.GetDef(_selectedSymbol) ?? ScrapMarketEngine.Catalog[0];
            var selState = ScrapMarketEngine.GetState(selDef.Symbol);
            float selPct = ScrapMarketEngine.GetChangePercent(selDef.Symbol);

            float chartH = Mathf.Round(availH * 0.50f);
            float tradeH = 148f;
            float wireH = Mathf.Max(110f, availH - chartH - tradeH - 24f);

            // 1) Chart Card
            RectTransform chartCard = TL(_govde, "ChartCard", rightX, 4f, rightW, chartH);
            PhoneUiKit.Round(chartCard, PhoneUiKit.Card, 18);

            string linkBadge = selDef.LinkedToScrap ? "   <size=12><color=#3DDC84>● LIVE SCRAP YARD LINKED</color></size>" : "";
            LabelTL(chartCard, $"{selDef.Symbol}  —  {selDef.Name}{linkBadge}", 20f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, true, 18f, 12f, rightW * 0.68f, 30f);

            Color priceCol = selPct >= 0f ? GreenCol : RedCol;
            LabelTL(chartCard, $"${selState.price:F2}  ({selPct:+0.0;-0.0}%)", 20f, priceCol, TextAlignmentOptions.MidlineRight, true, rightW * 0.58f, 12f, rightW * 0.42f - 18f, 30f);

            float plotW = rightW - 36f;
            float plotH = chartH - 64f;
            RectTransform plotWell = TL(chartCard, "PlotWell", 18f, 48f, plotW, plotH);
            PhoneUiKit.Round(plotWell, DarkWell, 12);
            DrawLineChart(plotWell, selState, plotW, plotH);

            // 2) Trade Deck Card
            float tradeY = 4f + chartH + 12f;
            RectTransform tradeCard = TL(_govde, "TradeCard", rightX, tradeY, rightW, tradeH);
            PhoneUiKit.Round(tradeCard, PhoneUiKit.Card, 16);

            string posText;
            if (selState.sharesOwned > 0)
            {
                float holdVal = selState.sharesOwned * selState.price;
                float pnl = selState.sharesOwned * (selState.price - selState.avgBuyPrice);
                string pnlHex = pnl >= 0f ? "#3DDC84" : "#FF7373";
                posText = $"POSITION: <b>{selState.sharesOwned} {selDef.Symbol}</b>   |   AVG: <b>${selState.avgBuyPrice:F2}</b>   |   VALUE: <b>${holdVal:N0}</b>   |   P/L: <color={pnlHex}><b>{pnl:+$0;-$0}</b></color>";
            }
            else
            {
                posText = $"NO POSITION IN {selDef.Symbol}   |   2% EXCHANGE FEE   |   52-TICK RANGE: ${selDef.MinPrice:F0} – ${selDef.MaxPrice:F0}";
            }
            LabelTL(tradeCard, posText, 14f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, false, 18f, 14f, rightW - 36f, 26f);

            float btnY = 56f;
            float btnH = 44f;
            float btnGap = 10f;
            float btnW = (rightW - 36f - btnGap * 4f) / 5f;

            MakeActionBtn(tradeCard, "BUY 1", 18f + (btnW + btnGap) * 0f, btnY, btnW, btnH, new Color(0.16f, 0.64f, 0.39f, 1f), Color.white, () => DoBuy(1));
            MakeActionBtn(tradeCard, "BUY 5", 18f + (btnW + btnGap) * 1f, btnY, btnW, btnH, new Color(0.14f, 0.54f, 0.36f, 1f), Color.white, () => DoBuy(5));
            MakeActionBtn(tradeCard, "SELL 1", 18f + (btnW + btnGap) * 2f, btnY, btnW, btnH, new Color(0.76f, 0.27f, 0.27f, 1f), Color.white, () => DoSell(1));
            MakeActionBtn(tradeCard, "SELL ALL", 18f + (btnW + btnGap) * 3f, btnY, btnW, btnH, new Color(0.64f, 0.20f, 0.22f, 1f), Color.white, () => DoSell(999999));
            MakeActionBtn(tradeCard, "SIM TICK", 18f + (btnW + btnGap) * 4f, btnY, btnW, btnH, AmberCol, Color.black, () =>
            {
                ScrapMarketEngine.SimulateTick(announceBigMoves: false);
                RebuildBody();
            });

            LabelTL(tradeCard, "Trades settle automatically via AdaBank Card (or Cash fallback) and log to Bank Ledger.", 11.5f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, false, 18f, 110f, rightW - 36f, 22f);

            // 3) Market Wire Card
            float wireY = tradeY + tradeH + 12f;
            RectTransform wireCard = TL(_govde, "WireCard", rightX, wireY, rightW, wireH);
            PhoneUiKit.Round(wireCard, PhoneUiKit.Card, 16);

            LabelTL(wireCard, "MARKET WIRE & CATALYSTS", 11.5f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, true, 16f, 10f, rightW - 32f, 18f);
            LabelTL(wireCard, $"<color=#F2C238><b>LATEST:</b></color> {ScrapMarketEngine.LatestHeadline}", 14f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, false, 16f, 32f, rightW - 32f, 24f);

            var feed = ScrapMarketEngine.NewsFeed;
            int maxLines = Mathf.Min(3, feed.Count);
            for (int i = 0; i < maxLines; i++)
            {
                LabelTL(wireCard, "• " + feed[i], 12.5f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, false, 16f, 58f + i * 22f, rightW - 32f, 20f);
            }
        }

        private void DrawLineChart(RectTransform container, AssetStateSave st, float w, float h)
        {
            if (st == null || st.history == null || st.history.Count < 2) return;

            float min = float.MaxValue;
            float max = float.MinValue;
            for (int i = 0; i < st.history.Count; i++)
            {
                if (st.history[i] < min) min = st.history[i];
                if (st.history[i] > max) max = st.history[i];
            }
            if (max - min < 1f) { min -= 2f; max += 2f; }

            // Horizontal subtle guide lines
            for (int g = 0; g <= 2; g++)
            {
                float gy = Mathf.Lerp(-h * 0.38f, h * 0.38f, g / 2f);
                DDSUIKit.DrawLine(container, new Vector2(-w * 0.46f, gy), new Vector2(w * 0.46f, gy), 1f, new Color(1f, 1f, 1f, 0.08f));
            }

            int n = st.history.Count;
            Color lineCol = st.history[n - 1] >= st.history[0] ? GreenCol : RedCol;
            for (int i = 0; i < n - 1; i++)
            {
                float x0 = Mathf.Lerp(-w * 0.44f, w * 0.44f, i / (float)(n - 1));
                float x1 = Mathf.Lerp(-w * 0.44f, w * 0.44f, (i + 1) / (float)(n - 1));
                float y0 = Mathf.Lerp(-h * 0.36f, h * 0.36f, (st.history[i] - min) / (max - min));
                float y1 = Mathf.Lerp(-h * 0.36f, h * 0.36f, (st.history[i + 1] - min) / (max - min));
                DDSUIKit.DrawLine(container, new Vector2(x0, y0), new Vector2(x1, y1), 3f, lineCol);
            }

            LabelTL(container, $"HIGH: ${max:F2}   •   LOW: ${min:F2}", 11.5f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineRight, true, w - 260f, h - 26f, 246f, 20f);
        }

        private void DoBuy(int qty)
        {
            bool ok = ScrapMarketEngine.TryBuy(_selectedSymbol, qty, out string msg);
            DDSUIKit.Toast(msg, ok ? ScreenToast.Tone.Done : ScreenToast.Tone.Warn);
            RebuildBody();
        }

        private void DoSell(int qty)
        {
            bool ok = ScrapMarketEngine.TrySell(_selectedSymbol, qty, out string msg);
            DDSUIKit.Toast(msg, ok ? ScreenToast.Tone.Money : ScreenToast.Tone.Warn);
            RebuildBody();
        }

        private static void MakeActionBtn(Transform parent, string label, float x, float y, float w, float h, Color bgCol, Color txtCol, Action onClick)
        {
            RectTransform rt = TL(parent, "Btn_" + label, x, y, w, h);
            Image bg = PhoneUiKit.Round(rt, bgCol, 12, raycast: true);
            var lbl = PhoneUiKit.Label(rt, "T", label, 14f, txtCol, TextAlignmentOptions.Center, FontStyles.Bold);
            PhoneUiKit.Stretch(lbl.rectTransform);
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

    /// <summary>
    /// Lightweight background ticker (no UI, no Canvas) that advances market hours while in gameplay.
    /// </summary>
    internal sealed class ScrapMarketClockBehaviour : MonoBehaviour
    {
        private void Update()
        {
            if (ModalFocusManager.IsInGameplayScene)
            {
                ScrapMarketEngine.PollClockTick();
            }
        }
    }
}
