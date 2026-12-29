using System;
using System.Collections.Generic;
using DDS.Phone;
using DDS_DynamicEvents.Core;
using DDS_DynamicEvents.Data;
using DDS_ModFramework.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DDS_DynamicEvents.UI
{
    /// <summary>
    /// Native DDS Tablet app page for Dynamic Events ("Events+").
    /// </summary>
    public sealed class PhoneDynamicEventsUI : MonoBehaviour
    {
        private static PhoneDynamicEventsUI _inst;

        private PhoneController _phone;
        private RectTransform _screen;
        private RectTransform _content;
        private RectTransform _govde;
        private GameObject _homeScreen;
        private GameObject _page;
        private TextMeshProUGUI _headerRight;
        private bool _built;
        private bool _dirty;
        private float _refreshTimer;

        private static readonly Color AppCol = new Color(0.94f, 0.56f, 0.16f, 1f);
        private static readonly Color GreenCol = new Color(0.24f, 0.86f, 0.52f, 1f);
        private static readonly Color AmberCol = new Color(0.95f, 0.76f, 0.22f, 1f);
        private static readonly Color RedCol = new Color(0.84f, 0.30f, 0.30f, 1f);
        private static readonly Color BlueCol = new Color(0.20f, 0.52f, 0.80f, 1f);

        public static PhoneDynamicEventsUI Get()
        {
            if (_inst == null)
                _inst = FindFirstObjectByType<PhoneDynamicEventsUI>();
            if (_inst == null)
                _inst = new GameObject("PhoneDynamicEventsUI").AddComponent<PhoneDynamicEventsUI>();
            _inst.EnsureBuilt();
            return _inst;
        }

        private void OnEnable()
        {
            DynamicEventManager.Changed += MarkDirty;
        }

        private void OnDisable()
        {
            DynamicEventManager.Changed -= MarkDirty;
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

            _refreshTimer += Time.unscaledDeltaTime;
            if (_dirty || _refreshTimer >= 1.0f)
            {
                _dirty = false;
                _refreshTimer = 0f;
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
            _content = PhoneUiKit.BuildPage(_screen, _homeScreen, "Events+", AppCol, out _page);
            _content.offsetMin = Vector2.zero;
            _content.offsetMax = new Vector2(0f, -92f);
            _headerRight = PhoneUiKit.MockupHeader(_page, "Events+");
            _govde = PhoneUiKit.Rect("Govde", _content);
            PhoneUiKit.Stretch(_govde);
            _built = true;
        }

        private void RebuildBody()
        {
            if (!_built || _page == null || _govde == null) return;
            ClearChildren(_govde);

            var active = DynamicEventManager.ActiveEvent;
            int day = TimeOfDay.Instance != null ? TimeOfDay.Instance.Day : 1;
            if (_headerRight != null)
            {
                _headerRight.text = active != null
                    ? $"Day {day}   •   <color=#F2C238><b>{active.Title} ({DynamicEventManager.HoursRemaining:F1}h left)</b></color>"
                    : $"Day {day}   •   <color=#94A3B8>Standby  ({DynamicEventManager.TotalEventsExperienced} events logged)</color>";
            }

            float pageW = ((RectTransform)_page.transform).sizeDelta.x;
            if (pageW < 100f) pageW = 1240f;
            float availH = (_content.rect.height > 10f ? _content.rect.height : 675f) - 16f;

            float pad = 22f;
            float gap = 16f;
            float leftW = 450f;
            float rightX = pad + leftW + gap;
            float rightW = Mathf.Max(420f, pageW - pad * 2f - leftW - gap);

            // --- LEFT TOP: Active Event Card ---
            float activeH = Mathf.Round(availH * 0.56f);
            RectTransform activeCard = TL(_govde, "ActiveCard", pad, 4f, leftW, activeH);
            PhoneUiKit.Round(activeCard, PhoneUiKit.Card, 18);

            RectTransform topBar = TL(activeCard, "TopBar", 0f, 0f, leftW, 6f);
            PhoneUiKit.Round(topBar, active != null ? active.Accent : new Color(1f, 1f, 1f, 0.14f), 3);

            if (active != null)
            {
                LabelTL(activeCard, "ACTIVE DYNAMIC EVENT", 11.5f, active.Accent, TextAlignmentOptions.MidlineLeft, true, 18f, 16f, leftW - 36f, 18f);
                LabelTL(activeCard, active.Title, 24f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, true, 18f, 36f, leftW - 36f, 32f);
                LabelTL(activeCard, $"Time Remaining: <b>{DynamicEventManager.HoursRemaining:F1} in-game hours</b>", 14f, GreenCol, TextAlignmentOptions.MidlineLeft, false, 18f, 70f, leftW - 36f, 22f);
                WrapLabelTL(activeCard, active.Description, 13.5f, PhoneUiKit.Sub, 18f, 96f, leftW - 36f, 64f);
                WrapLabelTL(activeCard, "<b>EFFECTS:</b>\n• " + string.Join("\n• ", active.EffectLines), 13.5f, PhoneUiKit.Text, 18f, 164f, leftW - 36f, activeH - 224f);
            }
            else
            {
                LabelTL(activeCard, "TOWN STATUS", 11.5f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, true, 18f, 16f, leftW - 36f, 18f);
                LabelTL(activeCard, "Calm Town Schedule", 23f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, true, 18f, 38f, leftW - 36f, 32f);
                WrapLabelTL(activeCard,
                    "No dynamic town event is active right now. Daily forecasts roll automatically each morning, or click any event on the right to launch it immediately.\n\nActive dynamic events also appear natively inside the Phone Events calendar and drive real weather, power outages, dumpster refills, scrap surges, and customer rushes.",
                    14f, PhoneUiKit.Sub, 18f, 84f, leftW - 36f, activeH - 146f);
            }

            float actBtnY = activeH - 52f;
            float actBtnW = (leftW - 36f - 16f) / 3f;
            MakeBtn(activeCard, "+6h EXTEND", 18f, actBtnY, actBtnW, 38f, BlueCol, Color.white, () =>
            {
                DynamicEventManager.ExtendActiveEvent(6f);
                RebuildBody();
            });
            MakeBtn(activeCard, "ROLL RANDOM", 18f + actBtnW + 8f, actBtnY, actBtnW, 38f, AmberCol, Color.black, () =>
            {
                DynamicEventManager.StartRandomEvent();
                RebuildBody();
            });
            MakeBtn(activeCard, "END EVENT", 18f + (actBtnW + 8f) * 2f, actBtnY, actBtnW, 38f, RedCol, Color.white, () =>
            {
                DynamicEventManager.EndActiveEvent();
                RebuildBody();
            });

            // --- LEFT BOTTOM: Forecast & History Card ---
            float lowerY = 4f + activeH + 12f;
            float lowerH = availH - activeH - 12f;
            RectTransform lowerCard = TL(_govde, "LowerCard", pad, lowerY, leftW, lowerH);
            PhoneUiKit.Round(lowerCard, PhoneUiKit.Card, 16);

            bool autoOn = DynamicEventManager.AutoScheduleEnabled;
            MakeBtn(lowerCard, autoOn ? "AUTO DAILY EVENTS: ON" : "AUTO DAILY EVENTS: OFF",
                16f, 14f, leftW - 32f, 34f,
                autoOn ? new Color(0.15f, 0.50f, 0.36f, 1f) : new Color(0.32f, 0.36f, 0.44f, 1f),
                Color.white, () =>
                {
                    DynamicEventManager.AutoScheduleEnabled = !DynamicEventManager.AutoScheduleEnabled;
                    RebuildBody();
                });

            var forecastLines = new List<string> { "<b>3-DAY FORECAST</b>" };
            for (int d = 1; d <= 3; d++)
            {
                var f = DynamicEventManager.ForecastEventForDay(day + d);
                forecastLines.Add($"Day {day + d}: " + (f != null ? $"<color=#F2C238><b>{f.Title}</b></color>" : "<color=#94A3B8>Calm / Standard</color>"));
            }
            WrapLabelTL(lowerCard, string.Join("\n", forecastLines), 13.5f, PhoneUiKit.Text, 16f, 58f, leftW - 32f, 94f);

            var hist = DynamicEventManager.RecentHistory;
            var histLines = new List<string> { "<b>RECENT LOG</b>" };
            if (hist.Count == 0) histLines.Add("No events logged yet.");
            else
            {
                int show = Mathf.Min(4, hist.Count);
                for (int i = 0; i < show; i++) histLines.Add("• " + hist[i]);
            }
            WrapLabelTL(lowerCard, string.Join("\n", histLines), 12.5f, PhoneUiKit.Sub, 16f, 156f, leftW - 32f, Mathf.Max(60f, lowerH - 166f));

            // --- RIGHT COLUMN: 2x4 Event Catalog Cards ---
            LabelTL(_govde, "EVENT CATALOG  —  TAP ANY EVENT TO LAUNCH IMMEDIATELY", 11.5f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, true, rightX, 4f, rightW, 20f);

            float gridTop = 28f;
            float gridH = availH - 24f;
            int cols = 2;
            int rows = 4;
            float cellGap = 10f;
            float cellW = (rightW - cellGap * (cols - 1)) / cols;
            float cellH = (gridH - cellGap * (rows - 1)) / rows;

            for (int i = 0; i < DynamicEventCatalog.All.Count; i++)
            {
                var def = DynamicEventCatalog.All[i];
                int col = i % cols;
                int row = i / cols;

                float cx = rightX + col * (cellW + cellGap);
                float cy = gridTop + row * (cellH + cellGap);
                RectTransform card = TL(_govde, $"Evt_{def.Id}", cx, cy, cellW, cellH);
                bool isThisActive = active != null && active.Id == def.Id;
                PhoneUiKit.Round(card, isThisActive ? new Color(0.19f, 0.27f, 0.39f, 1f) : PhoneUiKit.Card, 15);

                RectTransform accent = TL(card, "Accent", 0f, 10f, 5f, cellH - 20f);
                PhoneUiKit.Round(accent, def.Accent, 3);

                LabelTL(card, def.Title, 16f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, true, 16f, 10f, cellW - 28f, 24f);
                WrapLabelTL(card, def.ShortSummary, 12.5f, PhoneUiKit.Sub, 16f, 36f, cellW - 28f, cellH - 82f);

                string capturedId = def.Id;
                MakeBtn(card, isThisActive ? "RESTART EVENT" : $"TRIGGER ({def.DefaultDurationHours:F0}h)",
                    16f, cellH - 42f, cellW - 28f, 32f, def.Accent, Color.black, () =>
                    {
                        DynamicEventManager.StartEvent(capturedId, -1f, isManual: true);
                        RebuildBody();
                    });
            }
        }

        private static void MakeBtn(Transform parent, string label, float x, float y, float w, float h, Color bgCol, Color txtCol, Action onClick)
        {
            RectTransform rt = TL(parent, "Btn_" + label, x, y, w, h);
            Image bg = PhoneUiKit.Round(rt, bgCol, 10, raycast: true);
            var lbl = PhoneUiKit.Label(rt, "T", label, 13f, txtCol, TextAlignmentOptions.Center, FontStyles.Bold);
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
