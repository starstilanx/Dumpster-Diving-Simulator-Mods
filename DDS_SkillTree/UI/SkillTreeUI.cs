using System.Collections.Generic;
using DDS_ModFramework.Assets;
using DDS_ModFramework.UI;
using DDS_SkillTree.Core;
using DDS_SkillTree.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DDS_SkillTree.UI
{
    public sealed class SkillTreeUI : MonoBehaviour
    {
        private const string ModalId = "DDS_SkillTree_UI";

        public static SkillTreeUI Instance { get; private set; }
        public bool IsOpen => _root != null && _root.activeSelf;

        private Canvas _canvas;
        private GameObject _root;

        private SkillCategory _selectedCategory = SkillCategory.Scavenging;
        private SkillNodeDef _selectedNode;

        // Header widgets
        private TextMeshProUGUI _levelText;
        private TextMeshProUGUI _xpText;
        private Image _xpFill;
        private TextMeshProUGUI _spText;

        // Category sidebar
        private readonly Dictionary<SkillCategory, Image> _tabBgs = new Dictionary<SkillCategory, Image>();
        private readonly Dictionary<SkillCategory, TextMeshProUGUI> _tabCounts = new Dictionary<SkillCategory, TextMeshProUGUI>();

        // Graph canvas
        private TextMeshProUGUI _catTitle;
        private TextMeshProUGUI _catSubtitle;
        private RectTransform _graphContainer;

        // Inspector panel
        private Image _inspIcon;
        private TextMeshProUGUI _inspBadge;
        private TextMeshProUGUI _inspTitle;
        private TextMeshProUGUI _inspDesc;
        private TextMeshProUGUI _inspStatus;
        private Button _unlockBtn;
        private TextMeshProUGUI _unlockBtnText;

        public static SkillTreeUI Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("DDS_SkillTree_UI_Host");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<SkillTreeUI>();
            Instance.BuildUI();
            return Instance;
        }

        private void OnEnable()
        {
            ExperienceManager.Changed += RefreshAll;
        }

        private void OnDisable()
        {
            ExperienceManager.Changed -= RefreshAll;
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (_root == null) BuildUI();
            _root.SetActive(true);
            ModalFocusManager.Push(ModalId);
            SelectCategory(_selectedCategory);
            RefreshAll();
        }

        public void Close()
        {
            if (_root != null) _root.SetActive(false);
            ModalFocusManager.Pop(ModalId);
        }

        private void BuildUI()
        {
            _canvas = DDSUIKit.CreateOverlayCanvas("DDS_SkillTree_Canvas", sortOrder: 140);

            // Dimmed fullscreen backdrop
            var backdrop = DDSUIKit.CreatePanel("Backdrop", _canvas.transform, new Color(0.02f, 0.04f, 0.08f, 0.78f));
            DDSUIKit.Stretch(backdrop.rectTransform);
            _root = backdrop.gameObject;

            // Main window card (1440 x 860)
            var win = DDSUIKit.CreatePanel("Window", _root.transform, DDSUIKit.BgDark);
            var winRt = win.rectTransform;
            winRt.anchorMin = new Vector2(0.5f, 0.5f);
            winRt.anchorMax = new Vector2(0.5f, 0.5f);
            winRt.pivot = new Vector2(0.5f, 0.5f);
            winRt.sizeDelta = new Vector2(1460f, 860f);

            BuildHeader(winRt);
            BuildCategorySidebar(winRt);
            BuildGraphArea(winRt);
            BuildInspectorPanel(winRt);

            _root.SetActive(false);
        }

        private void BuildHeader(RectTransform parent)
        {
            var header = DDSUIKit.CreatePanel("Header", parent, DDSUIKit.PanelBg);
            var rt = header.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, 84f);
            rt.anchoredPosition = Vector2.zero;

            var title = DDSUIKit.CreateText("Title", rt, "SKILL TREE", 28f, DDSUIKit.Amber, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            title.rectTransform.anchorMin = new Vector2(0f, 0f);
            title.rectTransform.anchorMax = new Vector2(0f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 0.5f);
            title.rectTransform.anchoredPosition = new Vector2(28f, 0f);
            title.rectTransform.sizeDelta = new Vector2(260f, 0f);

            // Level + XP Bar
            _levelText = DDSUIKit.CreateText("Level", rt, "LV. 1", 20f, DDSUIKit.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            _levelText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _levelText.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _levelText.rectTransform.pivot = new Vector2(0f, 0.5f);
            _levelText.rectTransform.anchoredPosition = new Vector2(290f, 12f);
            _levelText.rectTransform.sizeDelta = new Vector2(120f, 30f);

            _xpText = DDSUIKit.CreateText("XpText", rt, "0 / 100 XP", 14f, DDSUIKit.TextMuted, TextAlignmentOptions.MidlineRight);
            _xpText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _xpText.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _xpText.rectTransform.pivot = new Vector2(0f, 0.5f);
            _xpText.rectTransform.anchoredPosition = new Vector2(410f, 12f);
            _xpText.rectTransform.sizeDelta = new Vector2(260f, 26f);

            var xpTrack = DDSUIKit.CreatePanel("XpTrack", rt, DDSUIKit.CardBg);
            xpTrack.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            xpTrack.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            xpTrack.rectTransform.pivot = new Vector2(0f, 0.5f);
            xpTrack.rectTransform.anchoredPosition = new Vector2(290f, -14f);
            xpTrack.rectTransform.sizeDelta = new Vector2(380f, 14f);

            _xpFill = DDSUIKit.CreatePanel("XpFill", xpTrack.transform, DDSUIKit.Teal);
            _xpFill.rectTransform.anchorMin = new Vector2(0f, 0f);
            _xpFill.rectTransform.anchorMax = new Vector2(0f, 1f);
            _xpFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _xpFill.rectTransform.offsetMin = Vector2.zero;
            _xpFill.rectTransform.offsetMax = Vector2.zero;

            // Skill Points badge
            _spText = DDSUIKit.CreateText("SP", rt, "1 SP AVAILABLE", 20f, DDSUIKit.Teal, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            _spText.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            _spText.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _spText.rectTransform.pivot = new Vector2(1f, 0.5f);
            _spText.rectTransform.anchoredPosition = new Vector2(-260f, 0f);
            _spText.rectTransform.sizeDelta = new Vector2(260f, 40f);

            // Respec button
            int respecCost = SkillTreePlugin.RespecCost != null ? SkillTreePlugin.RespecCost.Value : 250;
            string respecLabel = respecCost > 0 ? $"RESPEC (${respecCost})" : "RESPEC";
            var respecBtn = DDSUIKit.CreateButton("RespecBtn", rt, respecLabel, new Color(0.24f, 0.16f, 0.18f, 1f), DDSUIKit.TextPrimary, () =>
            {
                int cost = SkillTreePlugin.RespecCost != null ? SkillTreePlugin.RespecCost.Value : 250;
                if (!ExperienceManager.TryRespec(cost, out string msg))
                {
                    DDSUIKit.Toast(msg, ScreenToast.Tone.Warn);
                }
            }, 14f);
            var respecRt = respecBtn.GetComponent<RectTransform>();
            respecRt.anchorMin = new Vector2(1f, 0.5f);
            respecRt.anchorMax = new Vector2(1f, 0.5f);
            respecRt.pivot = new Vector2(1f, 0.5f);
            respecRt.anchoredPosition = new Vector2(-92f, 0f);
            respecRt.sizeDelta = new Vector2(150f, 42f);

            // Close button
            var closeBtn = DDSUIKit.CreateButton("CloseBtn", rt, "X", new Color(0.28f, 0.14f, 0.16f, 1f), DDSUIKit.TextPrimary, Close, 20f);
            var closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 0.5f);
            closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-24f, 0f);
            closeRt.sizeDelta = new Vector2(52f, 42f);
        }

        private void BuildCategorySidebar(RectTransform parent)
        {
            var side = DDSUIKit.CreatePanel("Sidebar", parent, DDSUIKit.PanelBg);
            var rt = side.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(0f, 0f);
            rt.offsetMax = new Vector2(280f, -86f);

            for (int i = 0; i < SkillTreeCatalog.Categories.Length; i++)
            {
                var meta = SkillTreeCatalog.Categories[i];
                var tabImg = DDSUIKit.CreatePanel($"Tab_{meta.Category}", rt, DDSUIKit.CardBg);
                var tabRt = tabImg.rectTransform;
                tabRt.anchorMin = new Vector2(0f, 1f);
                tabRt.anchorMax = new Vector2(1f, 1f);
                tabRt.pivot = new Vector2(0.5f, 1f);
                tabRt.sizeDelta = new Vector2(-24f, 102f);
                tabRt.anchoredPosition = new Vector2(0f, -18f - i * 116f);

                var btn = tabImg.gameObject.AddComponent<Button>();
                btn.targetGraphic = tabImg;
                var cat = meta.Category;
                btn.onClick.AddListener(() => SelectCategory(cat));

                // Icon
                var iconRt = DDSUIKit.CreateRect("Icon", tabRt);
                iconRt.anchorMin = new Vector2(0f, 0.5f);
                iconRt.anchorMax = new Vector2(0f, 0.5f);
                iconRt.pivot = new Vector2(0f, 0.5f);
                iconRt.anchoredPosition = new Vector2(14f, 0f);
                iconRt.sizeDelta = new Vector2(64f, 64f);
                var iconImg = iconRt.gameObject.AddComponent<Image>();
                iconImg.sprite = SpriteAssetLoader.LoadEmbeddedSprite(typeof(SkillTreePlugin).Assembly, meta.IconFile);
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                // Category name
                var nameT = DDSUIKit.CreateText("Name", tabRt, meta.DisplayName, 18f, DDSUIKit.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                nameT.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                nameT.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                nameT.rectTransform.offsetMin = new Vector2(90f, 4f);
                nameT.rectTransform.offsetMax = new Vector2(-10f, 32f);

                // Count
                var countT = DDSUIKit.CreateText("Count", tabRt, "0 / 8 Unlocked", 14f, DDSUIKit.TextMuted, TextAlignmentOptions.MidlineLeft);
                countT.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                countT.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                countT.rectTransform.offsetMin = new Vector2(90f, -26f);
                countT.rectTransform.offsetMax = new Vector2(-10f, 0f);

                _tabBgs[cat] = tabImg;
                _tabCounts[cat] = countT;
            }
        }

        private void BuildGraphArea(RectTransform parent)
        {
            var area = DDSUIKit.CreatePanel("GraphArea", parent, new Color(0.062f, 0.092f, 0.148f, 1f));
            var rt = area.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(284f, 0f);
            rt.offsetMax = new Vector2(-384f, -86f);

            _catTitle = DDSUIKit.CreateText("CatTitle", rt, "Scavenging", 24f, DDSUIKit.Amber, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            _catTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            _catTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            _catTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            _catTitle.rectTransform.sizeDelta = new Vector2(-48f, 36f);
            _catTitle.rectTransform.anchoredPosition = new Vector2(0f, -18f);

            _catSubtitle = DDSUIKit.CreateText("CatSub", rt, "Dumpsters, Loot Luck & Tools", 15f, DDSUIKit.TextMuted, TextAlignmentOptions.MidlineLeft);
            _catSubtitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            _catSubtitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            _catSubtitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            _catSubtitle.rectTransform.sizeDelta = new Vector2(-48f, 24f);
            _catSubtitle.rectTransform.anchoredPosition = new Vector2(0f, -54f);

            _graphContainer = DDSUIKit.CreateRect("GraphContainer", rt);
            _graphContainer.anchorMin = new Vector2(0f, 0f);
            _graphContainer.anchorMax = new Vector2(1f, 1f);
            _graphContainer.offsetMin = new Vector2(24f, 24f);
            _graphContainer.offsetMax = new Vector2(-24f, -86f);
        }

        private void BuildInspectorPanel(RectTransform parent)
        {
            var panel = DDSUIKit.CreatePanel("Inspector", parent, DDSUIKit.PanelBg);
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.offsetMin = new Vector2(-380f, 0f);
            rt.offsetMax = new Vector2(0f, -86f);

            var iconFrame = DDSUIKit.CreatePanel("IconFrame", rt, DDSUIKit.CardBg);
            iconFrame.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            iconFrame.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            iconFrame.rectTransform.pivot = new Vector2(0.5f, 1f);
            iconFrame.rectTransform.anchoredPosition = new Vector2(0f, -32f);
            iconFrame.rectTransform.sizeDelta = new Vector2(136f, 136f);

            var iconRt = DDSUIKit.CreateRect("Icon", iconFrame.transform);
            DDSUIKit.Stretch(iconRt, 8f, 8f);
            _inspIcon = iconRt.gameObject.AddComponent<Image>();
            _inspIcon.preserveAspect = true;

            _inspBadge = DDSUIKit.CreateText("Badge", rt, "TIER 1 · MINOR NODE", 13f, DDSUIKit.Amber, TextAlignmentOptions.Center, FontStyles.Bold);
            _inspBadge.rectTransform.anchorMin = new Vector2(0f, 1f);
            _inspBadge.rectTransform.anchorMax = new Vector2(1f, 1f);
            _inspBadge.rectTransform.pivot = new Vector2(0.5f, 1f);
            _inspBadge.rectTransform.anchoredPosition = new Vector2(0f, -184f);
            _inspBadge.rectTransform.sizeDelta = new Vector2(-40f, 24f);

            _inspTitle = DDSUIKit.CreateText("NodeTitle", rt, "Select a Node", 24f, DDSUIKit.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            _inspTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            _inspTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            _inspTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            _inspTitle.rectTransform.anchoredPosition = new Vector2(0f, -214f);
            _inspTitle.rectTransform.sizeDelta = new Vector2(-40f, 40f);

            _inspDesc = DDSUIKit.CreateText("NodeDesc", rt, "", 16f, DDSUIKit.TextMuted, TextAlignmentOptions.TopLeft);
            _inspDesc.rectTransform.anchorMin = new Vector2(0f, 0f);
            _inspDesc.rectTransform.anchorMax = new Vector2(1f, 1f);
            _inspDesc.rectTransform.offsetMin = new Vector2(28f, 160f);
            _inspDesc.rectTransform.offsetMax = new Vector2(-28f, -270f);

            _inspStatus = DDSUIKit.CreateText("NodeStatus", rt, "", 15f, DDSUIKit.Amber, TextAlignmentOptions.Center, FontStyles.Bold);
            _inspStatus.rectTransform.anchorMin = new Vector2(0f, 0f);
            _inspStatus.rectTransform.anchorMax = new Vector2(1f, 0f);
            _inspStatus.rectTransform.pivot = new Vector2(0.5f, 0f);
            _inspStatus.rectTransform.anchoredPosition = new Vector2(0f, 104f);
            _inspStatus.rectTransform.sizeDelta = new Vector2(-40f, 36f);

            _unlockBtn = DDSUIKit.CreateButton("UnlockBtn", rt, "UNLOCK (1 SP)", DDSUIKit.Green, Color.white, () =>
            {
                if (_selectedNode != null)
                {
                    ExperienceManager.TryUnlock(_selectedNode.Id);
                }
            }, 18f);
            var uRt = _unlockBtn.GetComponent<RectTransform>();
            uRt.anchorMin = new Vector2(0.5f, 0f);
            uRt.anchorMax = new Vector2(0.5f, 0f);
            uRt.pivot = new Vector2(0.5f, 0f);
            uRt.anchoredPosition = new Vector2(0f, 34f);
            uRt.sizeDelta = new Vector2(310f, 54f);
            _unlockBtnText = _unlockBtn.GetComponentInChildren<TextMeshProUGUI>();
        }

        private void SelectCategory(SkillCategory cat)
        {
            _selectedCategory = cat;
            var nodes = SkillTreeCatalog.GetCategory(cat);
            if (_selectedNode == null || _selectedNode.Category != cat)
            {
                _selectedNode = nodes.Count > 0 ? nodes[0] : null;
            }
            RefreshAll();
        }

        private void RefreshAll()
        {
            if (_root == null || !_root.activeSelf) return;

            // Header
            _levelText.text = $"LV. {ExperienceManager.Level}";
            _xpText.text = $"{ExperienceManager.CurrentXp} / {ExperienceManager.XpForNextLevel} XP";
            _xpFill.rectTransform.anchorMax = new Vector2(ExperienceManager.LevelProgress01, 1f);
            _spText.text = $"{ExperienceManager.UnspentPoints} SP AVAILABLE";
            _spText.color = ExperienceManager.UnspentPoints > 0 ? DDSUIKit.Teal : DDSUIKit.TextMuted;

            // Sidebar tabs
            foreach (var meta in SkillTreeCatalog.Categories)
            {
                var catNodes = SkillTreeCatalog.GetCategory(meta.Category);
                int unlocked = 0;
                for (int i = 0; i < catNodes.Count; i++)
                    if (ExperienceManager.IsUnlocked(catNodes[i].Id)) unlocked++;

                if (_tabCounts.TryGetValue(meta.Category, out var cText))
                    cText.text = $"{unlocked} / {catNodes.Count} Unlocked";

                if (_tabBgs.TryGetValue(meta.Category, out var bg))
                {
                    bool active = meta.Category == _selectedCategory;
                    bg.color = active ? Color.Lerp(DDSUIKit.CardBg, meta.AccentColor, 0.25f) : DDSUIKit.CardBg;
                }
            }

            RebuildGraph();
            RefreshInspector();
        }

        private void RebuildGraph()
        {
            for (int i = _graphContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_graphContainer.GetChild(i).gameObject);
            }

            var meta = SkillTreeCatalog.GetMeta(_selectedCategory);
            _catTitle.text = meta.DisplayName.ToUpperInvariant();
            _catTitle.color = meta.AccentColor;
            _catSubtitle.text = meta.Subtitle;

            var nodes = SkillTreeCatalog.GetCategory(_selectedCategory);
            var positions = new Dictionary<string, Vector2>();

            float halfW = 320f;
            float height = 540f;

            foreach (var n in nodes)
            {
                float x = n.GraphPos.x * halfW;
                float y = (0.5f - n.GraphPos.y) * height;
                positions[n.Id] = new Vector2(x, y);
            }

            // 1. Draw connecting edges first
            foreach (var n in nodes)
            {
                if (n.AnyParentIds == null) continue;
                Vector2 end = positions[n.Id];
                bool childUnlocked = ExperienceManager.IsUnlocked(n.Id);

                foreach (string parentId in n.AnyParentIds)
                {
                    if (!positions.TryGetValue(parentId, out Vector2 start)) continue;
                    bool parentUnlocked = ExperienceManager.IsUnlocked(parentId);
                    Color lineColor = (parentUnlocked && childUnlocked)
                        ? meta.AccentColor
                        : (parentUnlocked ? new Color(meta.AccentColor.r, meta.AccentColor.g, meta.AccentColor.b, 0.45f) : DDSUIKit.Border);

                    DDSUIKit.DrawLine(_graphContainer, start, end, (parentUnlocked && childUnlocked) ? 5f : 3f, lineColor);
                }
            }

            // 2. Draw nodes on top
            foreach (var n in nodes)
            {
                Vector2 pos = positions[n.Id];
                bool unlocked = ExperienceManager.IsUnlocked(n.Id);
                bool canUnlock = ExperienceManager.CanUnlock(n, out _);
                bool selected = _selectedNode != null && _selectedNode.Id == n.Id;

                float size = n.IsKeystone ? 96f : 74f;
                Color borderCol = unlocked
                    ? meta.AccentColor
                    : (canUnlock ? DDSUIKit.Teal : DDSUIKit.Border);
                if (selected) borderCol = Color.white;

                var frame = DDSUIKit.CreatePanel($"Node_{n.Id}", _graphContainer, borderCol);
                var fRt = frame.rectTransform;
                fRt.anchorMin = new Vector2(0.5f, 0.5f);
                fRt.anchorMax = new Vector2(0.5f, 0.5f);
                fRt.pivot = new Vector2(0.5f, 0.5f);
                fRt.anchoredPosition = pos;
                fRt.sizeDelta = new Vector2(size, size);

                var inner = DDSUIKit.CreatePanel("Inner", fRt, DDSUIKit.CardBg);
                DDSUIKit.Stretch(inner.rectTransform, selected ? 4f : 3f, selected ? 4f : 3f);

                var iconRt = DDSUIKit.CreateRect("Icon", inner.transform);
                DDSUIKit.Stretch(iconRt, 4f, 4f);
                var iconImg = iconRt.gameObject.AddComponent<Image>();
                iconImg.sprite = SpriteAssetLoader.LoadEmbeddedSprite(typeof(SkillTreePlugin).Assembly, n.IconFile);
                iconImg.preserveAspect = true;
                iconImg.color = unlocked ? Color.white : (canUnlock ? new Color(0.85f, 0.9f, 0.95f, 0.9f) : new Color(0.45f, 0.5f, 0.58f, 0.65f));
                iconImg.raycastTarget = false;

                var btn = frame.gameObject.AddComponent<Button>();
                btn.targetGraphic = frame;
                var captured = n;
                btn.onClick.AddListener(() =>
                {
                    if (_selectedNode != null && _selectedNode.Id == captured.Id && ExperienceManager.CanUnlock(captured, out _))
                    {
                        ExperienceManager.TryUnlock(captured.Id);
                    }
                    else
                    {
                        _selectedNode = captured;
                        RefreshAll();
                    }
                });

                // Node title below icon
                var lbl = DDSUIKit.CreateText("Lbl", fRt, n.Title, n.IsKeystone ? 14f : 13f,
                    unlocked ? DDSUIKit.TextPrimary : DDSUIKit.TextMuted, TextAlignmentOptions.Top,
                    n.IsKeystone ? FontStyles.Bold : FontStyles.Normal);
                lbl.rectTransform.anchorMin = new Vector2(0.5f, 0f);
                lbl.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
                lbl.rectTransform.anchoredPosition = new Vector2(0f, -6f);
                lbl.rectTransform.sizeDelta = new Vector2(150f, 36f);
            }
        }

        private void RefreshInspector()
        {
            if (_selectedNode == null) return;

            var meta = SkillTreeCatalog.GetMeta(_selectedNode.Category);
            _inspIcon.sprite = SpriteAssetLoader.LoadEmbeddedSprite(typeof(SkillTreePlugin).Assembly, _selectedNode.IconFile);
            _inspBadge.text = _selectedNode.IsKeystone
                ? $"TIER {_selectedNode.Tier} · KEYSTONE"
                : $"TIER {_selectedNode.Tier} · {meta.DisplayName.ToUpperInvariant()}";
            _inspBadge.color = _selectedNode.IsKeystone ? DDSUIKit.Amber : meta.AccentColor;
            _inspTitle.text = _selectedNode.Title;
            _inspDesc.text = _selectedNode.Description;

            bool unlocked = ExperienceManager.IsUnlocked(_selectedNode.Id);
            bool canUnlock = ExperienceManager.CanUnlock(_selectedNode, out string reason);

            if (unlocked)
            {
                _inspStatus.text = "UNLOCKED";
                _inspStatus.color = DDSUIKit.Green;
                _unlockBtn.interactable = false;
                _unlockBtnText.text = "ACTIVE";
            }
            else if (canUnlock)
            {
                _inspStatus.text = $"READY TO UNLOCK · COST: {_selectedNode.PointCost} SP";
                _inspStatus.color = DDSUIKit.Teal;
                _unlockBtn.interactable = true;
                _unlockBtnText.text = $"UNLOCK ({_selectedNode.PointCost} SP)";
            }
            else
            {
                _inspStatus.text = reason ?? "LOCKED";
                _inspStatus.color = DDSUIKit.Amber;
                _unlockBtn.interactable = false;
                _unlockBtnText.text = $"LOCKED ({_selectedNode.PointCost} SP)";
            }
        }
    }
}
