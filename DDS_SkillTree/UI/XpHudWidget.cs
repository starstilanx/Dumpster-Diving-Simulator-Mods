using DDS_ModFramework.UI;
using DDS_SkillTree.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DDS_SkillTree.UI
{
    /// <summary>
    /// Subtle, non-intrusive XP progress pill that fades in briefly whenever Skill XP is gained.
    /// </summary>
    public sealed class XpHudWidget : MonoBehaviour
    {
        public static XpHudWidget Instance { get; private set; }

        private CanvasGroup _cg;
        private TextMeshProUGUI _label;
        private Image _fill;
        private float _showTimer;

        public static XpHudWidget Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("DDS_SkillTree_XpHud");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<XpHudWidget>();
            Instance.Build();
            return Instance;
        }

        private void OnEnable()
        {
            ExperienceManager.XpGained += OnXpGained;
        }

        private void OnDisable()
        {
            ExperienceManager.XpGained -= OnXpGained;
        }

        private void Build()
        {
            var canvas = DDSUIKit.CreateOverlayCanvas("DDS_SkillTree_XpHudCanvas", sortOrder: 80);
            var panel = DDSUIKit.CreatePanel("XpPill", canvas.transform, new Color(0.055f, 0.082f, 0.133f, 0.88f));
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -18f);
            rt.sizeDelta = new Vector2(340f, 44f);
            panel.raycastTarget = false;

            _cg = panel.gameObject.AddComponent<CanvasGroup>();
            _cg.alpha = 0f;
            _cg.blocksRaycasts = false;

            _label = DDSUIKit.CreateText("Label", rt, "Lv. 1  ·  +4 XP", 14f, DDSUIKit.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            _label.rectTransform.anchorMin = new Vector2(0f, 0.4f);
            _label.rectTransform.anchorMax = new Vector2(1f, 1f);
            _label.rectTransform.offsetMin = new Vector2(10f, 0f);
            _label.rectTransform.offsetMax = new Vector2(-10f, -2f);

            var track = DDSUIKit.CreatePanel("Track", rt, DDSUIKit.CardBg);
            track.raycastTarget = false;
            track.rectTransform.anchorMin = new Vector2(0f, 0f);
            track.rectTransform.anchorMax = new Vector2(1f, 0f);
            track.rectTransform.pivot = new Vector2(0.5f, 0f);
            track.rectTransform.anchoredPosition = new Vector2(0f, 7f);
            track.rectTransform.sizeDelta = new Vector2(-24f, 8f);

            _fill = DDSUIKit.CreatePanel("Fill", track.transform, DDSUIKit.Amber);
            _fill.raycastTarget = false;
            _fill.rectTransform.anchorMin = new Vector2(0f, 0f);
            _fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            _fill.rectTransform.offsetMin = Vector2.zero;
            _fill.rectTransform.offsetMax = Vector2.zero;
        }

        private void OnXpGained(int amount, string source)
        {
            if (SkillTreePlugin.ShowXpHud != null && !SkillTreePlugin.ShowXpHud.Value) return;
            if (_label == null || _fill == null) return;

            _label.text = $"Lv. {ExperienceManager.Level}  ·  +{amount} XP ({source})  ·  {ExperienceManager.CurrentXp}/{ExperienceManager.XpForNextLevel}";
            _fill.rectTransform.anchorMax = new Vector2(ExperienceManager.LevelProgress01, 1f);
            _showTimer = 3.2f;
        }

        private void Update()
        {
            if (_cg == null) return;
            if (_showTimer > 0f)
            {
                _showTimer -= Time.unscaledDeltaTime;
                _cg.alpha = Mathf.MoveTowards(_cg.alpha, 1f, Time.unscaledDeltaTime * 6f);
            }
            else if (_cg.alpha > 0f)
            {
                _cg.alpha = Mathf.MoveTowards(_cg.alpha, 0f, Time.unscaledDeltaTime * 2.5f);
            }
        }
    }
}
