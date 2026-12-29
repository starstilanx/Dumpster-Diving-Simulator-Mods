using System;
using System.Collections.Generic;
using System.Reflection;
using DDS.Jobs;
using DDS.Phone;
using DDS_CustomJobs.Core;
using DDS_ModFramework.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DDS_CustomJobs.UI
{
    /// <summary>
    /// Native DDS Tablet app page for SideGigs (Custom Job Modules & Streaks).
    /// </summary>
    public sealed class PhoneCustomJobsUI : MonoBehaviour
    {
        private static PhoneCustomJobsUI _inst;
        private static readonly FieldInfo _cooldownsField = AccessTools.Field(typeof(JobBoardManager), "cooldownUntil");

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

        private static readonly Color AppCol = new Color(0.16f, 0.74f, 0.62f, 1f);
        private static readonly Color TealCol = new Color(0.22f, 0.85f, 0.66f, 1f);
        private static readonly Color AmberCol = new Color(0.95f, 0.76f, 0.22f, 1f);
        private static readonly Color GreenCol = new Color(0.20f, 0.72f, 0.44f, 1f);
        private static readonly Color BlueCol = new Color(0.20f, 0.52f, 0.78f, 1f);
        private static readonly Color RedCol = new Color(0.82f, 0.30f, 0.30f, 1f);

        public static PhoneCustomJobsUI Get()
        {
            if (_inst == null)
                _inst = FindFirstObjectByType<PhoneCustomJobsUI>();
            if (_inst == null)
                _inst = new GameObject("PhoneCustomJobsUI").AddComponent<PhoneCustomJobsUI>();
            _inst.EnsureBuilt();
            return _inst;
        }

        private void OnEnable()
        {
            CustomJobsManager.Changed += MarkDirty;
            JobBoardManager.Changed += MarkDirty;
        }

        private void OnDisable()
        {
            CustomJobsManager.Changed -= MarkDirty;
            JobBoardManager.Changed -= MarkDirty;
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
            if (_dirty || _pollTimer >= 0.75f)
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
            _content = PhoneUiKit.BuildPage(_screen, _homeScreen, "SideGigs", AppCol, out _page);
            _content.offsetMin = Vector2.zero;
            _content.offsetMax = new Vector2(0f, -92f);
            _headerRight = PhoneUiKit.MockupHeader(_page, "SideGigs");
            _govde = PhoneUiKit.Rect("Govde", _content);
            PhoneUiKit.Stretch(_govde);
            _built = true;
        }

        private void RebuildBody()
        {
            if (!_built || _page == null || _govde == null) return;
            ClearChildren(_govde);

            if (_headerRight != null)
            {
                int bonusPct = Mathf.RoundToInt(CustomJobsManager.StreakBonusPercent * 100f);
                _headerRight.text = $"Completed: <b>{CustomJobsManager.CompletedCount}</b>   •   Streak: <color=#F2C238><b>x{CustomJobsManager.CurrentStreak} (+{bonusPct}% Pay)</b></color>";
            }

            float pageW = ((RectTransform)_page.transform).sizeDelta.x;
            if (pageW < 100f) pageW = 1240f;
            float availH = (_content.rect.height > 10f ? _content.rect.height : 675f) - 16f;

            float pad = 22f;
            float fullW = pageW - pad * 2f;

            // --- TOP STRIP: Active Contract + Quick Test Buttons ---
            float stripH = 104f;
            RectTransform strip = TL(_govde, "ActiveStrip", pad, 4f, fullW, stripH);
            PhoneUiKit.Round(strip, PhoneUiKit.Card, 16);

            var mgr = JobBoardManager.Instance;
            float prog = 0f;
            string activeLabel = "NO ACTIVE CONTRACT — Accept any gig below (also listed on the Town Job Board)";
            if (mgr != null && mgr.ActiveJob != null && mgr.ActiveModule != null)
            {
                prog = Mathf.Clamp01(mgr.ActiveModule.Progress);
                activeLabel = $"<color=#38D9A9><b>ACTIVE:</b></color>  {mgr.ActiveModule.Objective}   ({Mathf.RoundToInt(prog * 100f)}%)";
            }

            float barW = fullW * 0.56f;
            LabelTL(strip, activeLabel, 16f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, false, 18f, 14f, barW, 30f);

            // Progress bar
            RectTransform track = TL(strip, "BarTrack", 18f, 56f, barW, 14f);
            PhoneUiKit.Round(track, new Color(1f, 1f, 1f, 0.10f), 7);
            if (prog > 0.001f)
            {
                RectTransform fill = TL(track, "Fill", 0f, 0f, barW * prog, 14f);
                PhoneUiKit.Round(fill, TealCol, 7);
            }

            LabelTL(strip, $"Best Streak: x{CustomJobsManager.BestStreak}   •   Total Streak Bonus Earned: ${CustomJobsManager.TotalBonusCash:N0}", 12f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, false, 18f, 76f, barW, 20f);

            // Strip action buttons (right side)
            float bx = barW + 34f;
            float bRem = fullW - bx - 18f;
            float bw = (bRem - 16f) / 3f;
            MakeBtn(strip, "+1 STEP", bx, 28f, bw, 46f, BlueCol, Color.white, () =>
            {
                var mod = CustomJobsManager.GetActiveCustomModule();
                if (mod != null) mod.DebugAdvance(Mathf.Max(1, mod.TargetAmount / 4));
                else DDSUIKit.Toast("Accept a SideGigs contract first!", ScreenToast.Tone.Warn);
                RebuildBody();
            });
            MakeBtn(strip, "FINISH", bx + bw + 8f, 28f, bw, 46f, GreenCol, Color.white, () =>
            {
                var mod = CustomJobsManager.GetActiveCustomModule();
                if (mod != null) mod.DebugCompleteNow();
                else DDSUIKit.Toast("Accept a SideGigs contract first!", ScreenToast.Tone.Warn);
                RebuildBody();
            });
            MakeBtn(strip, "RESET CD", bx + (bw + 8f) * 2f, 28f, bw, 46f, AmberCol, Color.black, ClearAllCooldowns);

            // --- 2x3 CONTRACT CARDS ---
            float gridTop = 4f + stripH + 14f;
            float gridH = availH - stripH - 14f;
            int cols = 2;
            int rows = 3;
            float gapX = 14f;
            float gapY = 12f;
            float cw = (fullW - gapX * (cols - 1)) / cols;
            float ch = (gridH - gapY * (rows - 1)) / rows;

            for (int i = 0; i < CustomJobsManager.Specs.Count; i++)
            {
                var spec = CustomJobsManager.Specs[i];
                int col = i % cols;
                int row = i / cols;

                RectTransform card = TL(_govde, $"Gig_{spec.Id}", pad + col * (cw + gapX), gridTop + row * (ch + gapY), cw, ch);
                var def = JobBoardManager.Defs.Find(d => d.id == spec.Id);
                bool isActive = mgr != null && mgr.ActiveJob != null && mgr.ActiveJob.id == spec.Id;
                PhoneUiKit.Round(card, isActive ? new Color(0.16f, 0.28f, 0.34f, 1f) : PhoneUiKit.Card, 16);

                LabelTL(card, spec.Category.ToUpperInvariant(), 11.5f, TealCol, TextAlignmentOptions.MidlineLeft, true, 18f, 12f, cw * 0.45f, 18f);
                LabelTL(card, $"${spec.BasePay}  +  {spec.RepReward} REP", 15f, AmberCol, TextAlignmentOptions.MidlineRight, true, cw * 0.45f, 10f, cw * 0.55f - 18f, 22f);
                LabelTL(card, spec.Title, 18.5f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, true, 18f, 34f, cw - 36f, 26f);
                WrapLabelTL(card, spec.Description, 13.5f, PhoneUiKit.Sub, 18f, 64f, cw - 36f, ch - 114f);

                string status = $"Goal: {spec.TargetAmount} {spec.UnitLabel}";
                string btnLbl = "ACCEPT";
                Color btnCol = TealCol;
                Color btnTxt = Color.black;

                if (mgr != null && def != null)
                {
                    if (isActive)
                    {
                        status = $"<color=#38D9A9><b>IN PROGRESS ({Mathf.RoundToInt(mgr.ActiveModule.Progress * 100f)}%)</b></color>";
                        btnLbl = "CANCEL";
                        btnCol = RedCol;
                        btnTxt = Color.white;
                    }
                    else if (mgr.IsOnCooldown(def, out float cd))
                    {
                        status = $"<color=#FF7373>Cooldown: {cd:F1}h remaining</color>";
                        btnLbl = "COOLDOWN";
                        btnCol = new Color(0.28f, 0.32f, 0.40f, 1f);
                        btnTxt = PhoneUiKit.Sub;
                    }
                    else
                    {
                        int actualPay = JobBoardManager.PayFor(def);
                        int bonus = Mathf.RoundToInt(spec.BasePay * CustomJobsManager.StreakBonusPercent);
                        status = bonus > 0
                            ? $"Est. Payout: <b>${actualPay}</b> (+${bonus} streak)"
                            : $"Est. Payout: <b>${actualPay}</b>  •  CD {spec.CooldownHours:F1}h";
                    }
                }

                LabelTL(card, status, 13f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, false, 18f, ch - 42f, cw - 170f, 30f);

                string capturedId = spec.Id;
                MakeBtn(card, btnLbl, cw - 146f, ch - 44f, 128f, 34f, btnCol, btnTxt, () => OnCardAction(capturedId));
            }
        }

        private void OnCardAction(string jobId)
        {
            var mgr = JobBoardManager.Instance;
            if (mgr == null)
            {
                DDSUIKit.Toast("Load into town before accepting contracts!", ScreenToast.Tone.Warn);
                return;
            }

            CustomJobsManager.EnsureRegisteredOnBoard(mgr);

            if (mgr.ActiveJob != null && mgr.ActiveJob.id == jobId)
            {
                mgr.CancelActive();
                RebuildBody();
                return;
            }

            if (mgr.ActiveJob != null)
            {
                DDSUIKit.Toast($"Finish or cancel '{mgr.ActiveJob.title}' first!", ScreenToast.Tone.Warn);
                return;
            }

            if (mgr.Accept(jobId))
            {
                DDSUIKit.Toast($"Accepted contract: {mgr.ActiveJob?.title}", ScreenToast.Tone.Done);
            }
            else
            {
                var def = JobBoardManager.Defs.Find(d => d.id == jobId);
                string reason = "Cannot accept right now.";
                if (def != null) mgr.CanAccept(def, out reason);
                DDSUIKit.Toast(reason, ScreenToast.Tone.Warn);
            }
            RebuildBody();
        }

        private void ClearAllCooldowns()
        {
            var mgr = JobBoardManager.Instance;
            if (mgr == null) return;
            var dict = _cooldownsField?.GetValue(mgr) as Dictionary<string, float>;
            dict?.Clear();
            DDSUIKit.Toast("All job board cooldowns cleared!", ScreenToast.Tone.Info);
            RebuildBody();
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
