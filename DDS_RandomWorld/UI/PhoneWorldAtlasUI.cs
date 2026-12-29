using System;
using System.Collections.Generic;
using System.Linq;
using DDS.Phone;
using DDS_ModFramework.UI;
using DDS_RandomWorld.Core;
using DDS_RandomWorld.WorldGen;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DDS_RandomWorld.UI
{
    /// <summary>
    /// Native DDS Tablet app ("World Atlas") hooked into DDS_ModFramework.
    /// Lets players visually watch landscape & structure generation in a live preview,
    /// tune biome/size/relief/seed, save favorite worlds for later, and travel between worlds.
    /// </summary>
    public sealed class PhoneWorldAtlasUI : MonoBehaviour
    {
        private static PhoneWorldAtlasUI _inst;

        private PhoneController _phone;
        private RectTransform _screen;
        private RectTransform _content;
        private RectTransform _govde;
        private GameObject _homeScreen;
        private GameObject _page;
        private TextMeshProUGUI _headerRight;
        private bool _built;

        // Preview widgets
        private RawImage _previewImage;
        private Texture2D _previewTex;
        private RectTransform _pinsLayer;
        private TextMeshProUGUI _stageBadgeText;
        private Image _stageBadgeBg;
        private TextMeshProUGUI _statsText;

        // Controls
        private TMP_InputField _nameInput;
        private TMP_InputField _seedInput;
        private bool _suppressInputEvents;
        private readonly List<(WorldBiome biome, Image bg, TextMeshProUGUI txt)> _biomeBtns = new List<(WorldBiome, Image, TextMeshProUGUI)>();
        private readonly List<(WorldSizePreset size, Image bg, TextMeshProUGUI txt)> _sizeBtns = new List<(WorldSizePreset, Image, TextMeshProUGUI)>();
        private readonly List<(TerrainRelief relief, Image bg, TextMeshProUGUI txt)> _reliefBtns = new List<(TerrainRelief, Image, TextMeshProUGUI)>();
        private readonly List<(PreviewViewMode mode, Image bg, TextMeshProUGUI txt)> _modeBtns = new List<(PreviewViewMode, Image, TextMeshProUGUI)>();
        private Image _labelsToggleBg;
        private TextMeshProUGUI _labelsToggleTxt;

        private Button _saveBtn;
        private Image _saveBtnBg;
        private TextMeshProUGUI _saveBtnTxt;
        private Button _visitBtn;
        private TextMeshProUGUI _visitBtnTxt;

        // Saved worlds scroll container
        private RectTransform _savedListContent;
        private TextMeshProUGUI _savedCountHeader;

        // Current draft / preview state
        private WorldBlueprint _draft;
        private ProceduralTownLayout _previewLayout;
        private PreviewViewMode _viewMode = PreviewViewMode.Satellite;
        private bool _showLabels = true;

        // Animated 3-stage preview reveal (Landscape -> Roads -> Structures)
        private PreviewGenStage _animStage = PreviewGenStage.CompleteWithStructures;
        private float _animTimer;
        private bool _animating;

        // Palette
        private static readonly Color AppCol = new Color(0.14f, 0.64f, 0.62f, 1f);
        private static readonly Color TealCol = new Color(0.20f, 0.82f, 0.68f, 1f);
        private static readonly Color AmberCol = new Color(0.94f, 0.75f, 0.23f, 1f);
        private static readonly Color GreenCol = new Color(0.20f, 0.74f, 0.46f, 1f);
        private static readonly Color BlueCol = new Color(0.24f, 0.56f, 0.88f, 1f);
        private static readonly Color RedCol = new Color(0.84f, 0.30f, 0.32f, 1f);
        private static readonly Color DarkWell = new Color(0.055f, 0.075f, 0.115f, 1f);
        private static readonly Color PillInactive = new Color(0.14f, 0.18f, 0.26f, 1f);
        private static readonly Color PillActive = new Color(0.18f, 0.56f, 0.54f, 1f);

        public static PhoneWorldAtlasUI Get()
        {
            if (_inst == null)
                _inst = FindFirstObjectByType<PhoneWorldAtlasUI>();
            if (_inst == null)
                _inst = new GameObject("PhoneWorldAtlasUI").AddComponent<PhoneWorldAtlasUI>();
            _inst.EnsureBuilt();
            return _inst;
        }

        private void OnEnable()
        {
            WorldLibraryManager.Changed += OnLibraryChanged;
        }

        private void OnDisable()
        {
            WorldLibraryManager.Changed -= OnLibraryChanged;
        }

        private void OnDestroy()
        {
            if (_previewTex != null) Destroy(_previewTex);
            if (_inst == this) _inst = null;
        }

        private void OnLibraryChanged()
        {
            if (_built && _page != null && _page.activeSelf)
            {
                RebuildSavedWorldsList();
                RefreshActionButtons();
            }
        }

        public void Open()
        {
            EnsureBuilt();
            if (!_built || _page == null) return;
            PhoneUiKit.ShowPage(_page, _homeScreen);
            OnPageOpened();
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
            OnPageOpened();
        }

        private void OnPageOpened()
        {
            WorldLibraryManager.EnsureLoaded();
            if (_draft == null)
            {
                var active = RandomWorldPlugin.CurrentWorld.ToActiveBlueprint();
                _draft = active.isVanilla ? WorldLibraryManager.CreateRandomDraft() : active.Clone();
            }

            RefreshHeader();
            SyncInputsFromDraft();
            RefreshOptionPills();
            RebuildSavedWorldsList();
            StartPreviewGeneration(animate: true);
        }

        private void Update()
        {
            if (!_built || _page == null || !_page.activeSelf) return;

            if (_animating)
            {
                _animTimer += Time.unscaledDeltaTime;
                if (_animStage == PreviewGenStage.LandscapeOnly && _animTimer >= 0.14f)
                {
                    _animStage = PreviewGenStage.LandscapeAndRoads;
                    RenderCurrentStage();
                }
                else if (_animStage == PreviewGenStage.LandscapeAndRoads && _animTimer >= 0.28f)
                {
                    _animStage = PreviewGenStage.CompleteWithStructures;
                    _animating = false;
                    RenderCurrentStage();
                    RebuildLandmarkPins();
                }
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
            _content = PhoneUiKit.BuildPage(_screen, _homeScreen, "World Atlas", AppCol, out _page);
            _content.offsetMin = Vector2.zero;
            _content.offsetMax = new Vector2(0f, -92f);
            _headerRight = PhoneUiKit.MockupHeader(_page, "World Atlas");

            _govde = PhoneUiKit.Rect("Govde", _content);
            PhoneUiKit.Stretch(_govde);

            BuildLayout();
            _built = true;
        }

        private void BuildLayout()
        {
            ClearChildren(_govde);
            _biomeBtns.Clear();
            _sizeBtns.Clear();
            _reliefBtns.Clear();
            _modeBtns.Clear();

            float pageW = ((RectTransform)_page.transform).sizeDelta.x;
            if (pageW < 200f) pageW = 1240f;
            float availH = (_content.rect.height > 100f ? _content.rect.height : 675f) - 16f;

            float pad = 18f;
            float gap = 14f;
            float fullW = pageW - pad * 2f;
            float leftW = Mathf.Round((fullW - gap) * 0.50f);
            float rightX = pad + leftW + gap;
            float rightW = fullW - leftW - gap;

            // ============================================================
            // LEFT COLUMN: LIVE LANDSCAPE & STRUCTURE PREVIEW
            // ============================================================
            RectTransform previewCard = TL(_govde, "PreviewCard", pad, 6f, leftW, availH);
            PhoneUiKit.Round(previewCard, PhoneUiKit.Card, 16);

            LabelTL(previewCard, "LIVE LANDSCAPE & STRUCTURE PREVIEW", 11.5f, TealCol, TextAlignmentOptions.MidlineLeft, true, 16f, 10f, leftW - 32f, 18f);

            // Square-ish preview map frame maximized to fit cleanly
            float footerH = 92f;
            float mapTop = 34f;
            float maxMapH = availH - mapTop - footerH;
            float mapSide = Mathf.Min(leftW - 28f, maxMapH);
            float mapLeft = (leftW - mapSide) * 0.5f;

            RectTransform mapFrame = TL(previewCard, "MapFrame", mapLeft, mapTop, mapSide, mapSide);
            PhoneUiKit.Round(mapFrame, DarkWell, 14);

            RectTransform rawRt = PhoneUiKit.Rect("PreviewRaw", mapFrame);
            PhoneUiKit.Stretch(rawRt, 4f, 4f, 4f, 4f);
            _previewImage = rawRt.gameObject.AddComponent<RawImage>();
            _previewImage.color = Color.white;
            _previewImage.raycastTarget = false;

            // Landmark pin overlay layer matching the RawImage exact rect
            _pinsLayer = PhoneUiKit.Rect("PinsLayer", rawRt);
            PhoneUiKit.Stretch(_pinsLayer);
            _pinsLayer.gameObject.AddComponent<RectMask2D>();

            // Top-left live generation stage badge
            RectTransform stageBadge = TL(mapFrame, "StageBadge", 12f, 12f, 210f, 26f);
            _stageBadgeBg = PhoneUiKit.Round(stageBadge, new Color(0.05f, 0.08f, 0.13f, 0.86f), 10);
            _stageBadgeText = LabelTL(stageBadge, "Preview Ready", 11.5f, TealCol, TextAlignmentOptions.MidlineLeft, true, 10f, 0f, 190f, 26f);

            // Top-right compass rose pill
            RectTransform compass = TL(mapFrame, "Compass", mapSide - 44f, 12f, 32f, 32f);
            PhoneUiKit.Round(compass, new Color(0.05f, 0.08f, 0.13f, 0.84f), 16);
            LabelTL(compass, "N", 13f, AmberCol, TextAlignmentOptions.Center, true, 0f, 0f, 32f, 32f);

            // View Mode toggle bar below map
            float ctrlY = mapTop + mapSide + 10f;
            float btnW = (leftW - 28f - 24f) / 4f;
            CreateViewModeBtn(previewCard, "Satellite", PreviewViewMode.Satellite, 14f, ctrlY, btnW);
            CreateViewModeBtn(previewCard, "Districts", PreviewViewMode.Districts, 14f + (btnW + 8f), ctrlY, btnW);
            CreateViewModeBtn(previewCard, "Topo", PreviewViewMode.Topographic, 14f + (btnW + 8f) * 2f, ctrlY, btnW);

            RectTransform lblBtnRt = TL(previewCard, "Btn_Labels", 14f + (btnW + 8f) * 3f, ctrlY, btnW, 30f);
            _labelsToggleBg = PhoneUiKit.Round(lblBtnRt, PillActive, 8, raycast: true);
            _labelsToggleTxt = PhoneUiKit.Label(lblBtnRt, "T", "Pins: ON", 12f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            PhoneUiKit.Stretch(_labelsToggleTxt.rectTransform, 4f, 0f, 4f);
            PhoneUiKit.MakeButton(lblBtnRt, _labelsToggleBg, () =>
            {
                _showLabels = !_showLabels;
                RefreshOptionPills();
                RebuildLandmarkPins();
            });

            // Telemetry stats bar at bottom of preview card
            RectTransform statsWell = TL(previewCard, "StatsWell", 14f, ctrlY + 38f, leftW - 28f, 38f);
            PhoneUiKit.Round(statsWell, DarkWell, 10);
            _statsText = LabelTL(statsWell, "Rolling landscape preview...", 12f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, false, 12f, 0f, leftW - 52f, 38f);

            // ============================================================
            // RIGHT COLUMN TOP: GENERATOR & SAVE / VISIT CONTROLS
            // ============================================================
            float genH = 304f;
            RectTransform genCard = TL(_govde, "GeneratorCard", rightX, 6f, rightW, genH);
            PhoneUiKit.Round(genCard, PhoneUiKit.Card, 16);

            LabelTL(genCard, "WORLD GENERATOR & INSPECTOR", 11.5f, AmberCol, TextAlignmentOptions.MidlineLeft, true, 16f, 10f, rightW - 140f, 18f);
            MakeBtn(genCard, "ROLL NEW", rightW - 122f, 7f, 108f, 28f, AmberCol, Color.black, OnRollNewWorld);

            // Row 1: World Name + Seed inputs
            float r1Y = 40f;
            float nameW = Mathf.Round((rightW - 40f) * 0.56f);
            float seedX = 14f + nameW + 10f;
            float seedW = rightW - seedX - 14f;

            LabelTL(genCard, "WORLD NAME", 10f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, true, 16f, r1Y, nameW, 14f);
            _nameInput = CreateInputField(genCard, "NameInput", 14f, r1Y + 15f, nameW, 34f, TMP_InputField.ContentType.Standard, 26, OnNameEdited);

            LabelTL(genCard, "WORLD SEED", 10f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, true, seedX + 2f, r1Y, seedW, 14f);
            _seedInput = CreateInputField(genCard, "SeedInput", seedX, r1Y + 15f, seedW, 34f, TMP_InputField.ContentType.IntegerNumber, 10, OnSeedEdited);

            // Row 2: Biome selector (6 pills across 2 neat rows of 3)
            float r2Y = 98f;
            LabelTL(genCard, "LANDSCAPE BIOME", 10f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, true, 16f, r2Y, rightW - 32f, 14f);
            var biomes = new (WorldBiome b, string label)[]
            {
                (WorldBiome.Auto, "Auto"),
                (WorldBiome.CoastalHarbor, "Coastal Harbor"),
                (WorldBiome.HighlandValley, "Highland Valley"),
                (WorldBiome.TwinCoves, "Twin Coves"),
                (WorldBiome.IndustrialBasin, "Industrial Basin"),
                (WorldBiome.CanyonMesa, "Canyon Mesa")
            };
            float bpW = (rightW - 28f - 12f) / 3f;
            for (int i = 0; i < biomes.Length; i++)
            {
                int col = i % 3;
                int rowIdx = i / 3;
                float bx = 14f + col * (bpW + 6f);
                float by = r2Y + 16f + rowIdx * 31f;
                CreateBiomeBtn(genCard, biomes[i].label, biomes[i].b, bx, by, bpW, 27f);
            }

            // Row 3: Town Size & Terrain Relief side-by-side
            float r3Y = 182f;
            float halfCtrlW = (rightW - 28f - 10f) * 0.5f;
            LabelTL(genCard, "TOWN SIZE", 10f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, true, 16f, r3Y, halfCtrlW, 14f);
            LabelTL(genCard, "TERRAIN RELIEF", 10f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, true, 14f + halfCtrlW + 12f, r3Y, halfCtrlW, 14f);

            float subBtnW = (halfCtrlW - 8f) / 3f;
            CreateSizeBtn(genCard, "Compact", WorldSizePreset.Compact, 14f, r3Y + 16f, subBtnW);
            CreateSizeBtn(genCard, "Standard", WorldSizePreset.Standard, 14f + (subBtnW + 4f), r3Y + 16f, subBtnW);
            CreateSizeBtn(genCard, "Large", WorldSizePreset.Sprawling, 14f + (subBtnW + 4f) * 2f, r3Y + 16f, subBtnW);

            float relX = 14f + halfCtrlW + 10f;
            CreateReliefBtn(genCard, "Gentle", TerrainRelief.Gentle, relX, r3Y + 16f, subBtnW);
            CreateReliefBtn(genCard, "Rolling", TerrainRelief.Rolling, relX + (subBtnW + 4f), r3Y + 16f, subBtnW);
            CreateReliefBtn(genCard, "Dramatic", TerrainRelief.Dramatic, relX + (subBtnW + 4f) * 2f, r3Y + 16f, subBtnW);

            // Row 4: SAVE WORLD & VISIT WORLD primary action buttons
            float actY = 244f;
            float actW = (rightW - 28f - 10f) * 0.5f;

            RectTransform saveRt = TL(genCard, "Btn_SaveWorld", 14f, actY, actW, 44f);
            _saveBtnBg = PhoneUiKit.Round(saveRt, BlueCol, 12, raycast: true);
            _saveBtnTxt = PhoneUiKit.Label(saveRt, "T", "SAVE FOR LATER", 14f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            PhoneUiKit.Stretch(_saveBtnTxt.rectTransform, 6f, 0f, 6f);
            _saveBtn = PhoneUiKit.MakeButton(saveRt, _saveBtnBg, OnSaveDraftWorld);

            RectTransform visitRt = TL(genCard, "Btn_VisitWorld", 14f + actW + 10f, actY, actW, 44f);
            Image visitBg = PhoneUiKit.Round(visitRt, GreenCol, 12, raycast: true);
            _visitBtnTxt = PhoneUiKit.Label(visitRt, "T", "VISIT THIS WORLD", 14f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            PhoneUiKit.Stretch(_visitBtnTxt.rectTransform, 6f, 0f, 6f);
            _visitBtn = PhoneUiKit.MakeButton(visitRt, visitBg, OnVisitDraftWorld);

            // ============================================================
            // RIGHT COLUMN BOTTOM: SAVED WORLDS LIBRARY (SCROLLABLE)
            // ============================================================
            float listY = 6f + genH + 12f;
            float listH = availH - genH - 12f;
            RectTransform listCard = TL(_govde, "SavedWorldsCard", rightX, listY, rightW, listH);
            PhoneUiKit.Round(listCard, PhoneUiKit.Card, 16);

            _savedCountHeader = LabelTL(listCard, "SAVED WORLDS — CLICK TO PREVIEW OR VISIT", 11.5f, TealCol, TextAlignmentOptions.MidlineLeft, true, 16f, 10f, rightW - 32f, 18f);

            // ScrollRect inside listCard
            RectTransform scrollRt = TL(listCard, "Scroll", 12f, 34f, rightW - 24f, listH - 44f);
            PhoneUiKit.Round(scrollRt, DarkWell, 12);

            RectTransform viewportRt = PhoneUiKit.Rect("Viewport", scrollRt);
            PhoneUiKit.Stretch(viewportRt, 4f, 4f, 4f, 4f);
            viewportRt.gameObject.AddComponent<RectMask2D>();
            var vpImg = viewportRt.gameObject.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.001f);
            vpImg.raycastTarget = true;

            _savedListContent = PhoneUiKit.Rect("Content", viewportRt);
            _savedListContent.anchorMin = new Vector2(0f, 1f);
            _savedListContent.anchorMax = new Vector2(1f, 1f);
            _savedListContent.pivot = new Vector2(0.5f, 1f);
            _savedListContent.anchoredPosition = Vector2.zero;
            _savedListContent.sizeDelta = new Vector2(0f, 100f);

            var vlg = _savedListContent.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 6, 6);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = _savedListContent.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollRt.gameObject.AddComponent<ScrollRect>();
            sr.viewport = viewportRt;
            sr.content = _savedListContent;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 32f;
        }

        private void OnRollNewWorld()
        {
            WorldBiome keepBiome = _draft != null && !_draft.isVanilla ? _draft.BiomeEnum : WorldBiome.Auto;
            WorldSizePreset keepSize = _draft != null && !_draft.isVanilla ? _draft.SizeEnum : WorldSizePreset.Standard;
            TerrainRelief keepRelief = _draft != null && !_draft.isVanilla ? _draft.ReliefEnum : TerrainRelief.Rolling;

            _draft = WorldLibraryManager.CreateRandomDraft(keepBiome, keepSize, keepRelief);
            SyncInputsFromDraft();
            RefreshOptionPills();
            StartPreviewGeneration(animate: true);
        }

        private void OnNameEdited(string text)
        {
            if (_suppressInputEvents || _draft == null || _draft.isVanilla) return;
            _draft.name = string.IsNullOrWhiteSpace(text)
                ? WorldNameGenerator.Generate(_draft.seed, _draft.ResolvedBiome)
                : text.Trim();
            RefreshActionButtons();
        }

        private void OnSeedEdited(string text)
        {
            if (_suppressInputEvents || _draft == null) return;
            if (!int.TryParse(text, out int parsed) || parsed <= 0) return;

            _draft.isVanilla = false;
            _draft.seed = parsed;
            _draft.name = WorldNameGenerator.Generate(parsed, _draft.ResolvedBiome);
            _draft.id = WorldLibraryManager.MakeBlueprintId(_draft);
            SyncInputsFromDraft();
            RefreshOptionPills();
            StartPreviewGeneration(animate: true);
        }

        private void OnSaveDraftWorld()
        {
            if (_draft == null || _draft.isVanilla)
            {
                DDSUIKit.Toast("Vanilla Island is always available in your library.", ScreenToast.Tone.Info);
                return;
            }

            if (_nameInput != null && !string.IsNullOrWhiteSpace(_nameInput.text))
                _draft.name = _nameInput.text.Trim();

            var saved = WorldLibraryManager.SaveBlueprint(_draft, out bool updated);
            if (saved != null)
            {
                _draft = saved.Clone();
                DDSUIKit.Toast(updated ? $"Updated '{saved.name}' in Saved Worlds." : $"Saved '{saved.name}' — visit anytime!", ScreenToast.Tone.Done);
                RebuildSavedWorldsList();
                RefreshActionButtons();
            }
        }

        private void OnVisitDraftWorld()
        {
            if (_draft == null) return;
            VisitBlueprint(_draft);
        }

        private void VisitBlueprint(WorldBlueprint bp)
        {
            if (bp == null) return;

            // Close the Tablet cleanly so the player immediately sees the new world
            if (_page != null && _page.activeSelf)
                PhoneUiKit.ClosePage(_page);
            if (_phone != null && _phone.IsOpen)
                _phone.SetOpen(false);

            string status = ProceduralWorldBuilder.VisitWorld(bp);
            RandomWorldDebugUI.SetStatus(status);
            RefreshHeader();
            RebuildSavedWorldsList();
        }

        private void SelectWorldForPreview(WorldBlueprint bp, bool animate)
        {
            if (bp == null) return;
            _draft = bp.Clone();
            SyncInputsFromDraft();
            RefreshOptionPills();
            StartPreviewGeneration(animate);
            RebuildSavedWorldsList();
        }

        private void StartPreviewGeneration(bool animate)
        {
            if (_draft == null || _draft.isVanilla)
            {
                _previewLayout = null;
                _animating = false;
                _animStage = PreviewGenStage.CompleteWithStructures;
                RenderCurrentStage();
                RebuildLandmarkPins();
                UpdateTelemetry();
                RefreshActionButtons();
                return;
            }

            _previewLayout = new ProceduralTownLayout(_draft);
            UpdateTelemetry();
            RefreshActionButtons();

            if (animate)
            {
                _animStage = PreviewGenStage.LandscapeOnly;
                _animTimer = 0f;
                _animating = true;
                ClearChildren(_pinsLayer);
                RenderCurrentStage();
            }
            else
            {
                _animStage = PreviewGenStage.CompleteWithStructures;
                _animating = false;
                RenderCurrentStage();
                RebuildLandmarkPins();
            }
        }

        private void RenderCurrentStage()
        {
            _previewTex = WorldPreviewRenderer.RenderPreview(_previewLayout, _viewMode, _animStage, _previewTex);
            if (_previewImage != null)
                _previewImage.texture = _previewTex;

            if (_stageBadgeText != null)
            {
                if (_draft != null && _draft.isVanilla)
                {
                    _stageBadgeText.text = "● Vanilla Island (Original)";
                    _stageBadgeText.color = AmberCol;
                }
                else
                {
                    switch (_animStage)
                    {
                        case PreviewGenStage.LandscapeOnly:
                            _stageBadgeText.text = "1/3 Sculpting Landscape...";
                            _stageBadgeText.color = AmberCol;
                            break;
                        case PreviewGenStage.LandscapeAndRoads:
                            _stageBadgeText.text = "2/3 Paving Road Network...";
                            _stageBadgeText.color = BlueCol;
                            break;
                        default:
                            _stageBadgeText.text = $"● {_draft?.name ?? "Preview"} (Ready)";
                            _stageBadgeText.color = TealCol;
                            break;
                    }
                }
            }
        }

        private void RebuildLandmarkPins()
        {
            if (_pinsLayer == null) return;
            ClearChildren(_pinsLayer);

            if (!_showLabels || _previewLayout == null || _animStage < PreviewGenStage.CompleteWithStructures)
                return;

            // Show the most iconic landmark labels so the map is crisp & readable without clutter
            var importantPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "PawnShop",
                "Hastane",
                "Unique_Buildings/Belediye",
                "Unique_Buildings/HurdaKantar",
                "Unique_Buildings/BitPazari",
                "Unique_Buildings/DepoMezat",
                "Unique_Buildings/Benzinlik_GuneyDogu",
                "Unique_Buildings/Motel",
                "Sanayi sitesi",
                "Unique_Buildings/GreenwoodMarket",
                "Fener burnu",
                "CaddeParki"
            };

            foreach (var s in _previewLayout.PlannedStructures)
            {
                if (!s.IsLandmark || !importantPaths.Contains(s.ScenePath)) continue;

                Vector2 uv = WorldPreviewRenderer.WorldToPreviewUv(_previewLayout, s.Center.x, s.Center.z);
                Color dotCol = s.Category switch
                {
                    DistrictKind.Commercial => AmberCol,
                    DistrictKind.Civic => BlueCol,
                    DistrictKind.Industrial => new Color(0.95f, 0.50f, 0.24f, 1f),
                    DistrictKind.Park => GreenCol,
                    _ => Color.white
                };

                CreatePinMarker(uv, s.DisplayLabel, dotCol);
            }

            // Spawn marker pin
            Vector2 spUv = WorldPreviewRenderer.WorldToPreviewUv(_previewLayout, _previewLayout.PlayerSpawnPos.x, _previewLayout.PlayerSpawnPos.z);
            CreatePinMarker(spUv, "SPAWN", TealCol);
        }

        private void CreatePinMarker(Vector2 uv, string label, Color dotCol)
        {
            RectTransform pin = PhoneUiKit.Rect("Pin_" + label, _pinsLayer);
            pin.anchorMin = uv;
            pin.anchorMax = uv;
            pin.pivot = new Vector2(0.5f, 0.5f);
            pin.anchoredPosition = Vector2.zero;
            pin.sizeDelta = new Vector2(92f, 20f);

            RectTransform dot = PhoneUiKit.Rect("Dot", pin);
            dot.anchorMin = new Vector2(0.5f, 0.5f);
            dot.anchorMax = new Vector2(0.5f, 0.5f);
            dot.pivot = new Vector2(0.5f, 0.5f);
            dot.sizeDelta = new Vector2(8f, 8f);
            var dotImg = dot.gameObject.AddComponent<Image>();
            dotImg.sprite = PhoneUiKit.Circle();
            dotImg.color = dotCol;
            dotImg.raycastTarget = false;

            RectTransform tagBg = PhoneUiKit.Rect("Tag", pin);
            tagBg.anchorMin = new Vector2(0.5f, 0.5f);
            tagBg.anchorMax = new Vector2(0.5f, 0.5f);
            tagBg.pivot = new Vector2(0.5f, 0f);
            tagBg.anchoredPosition = new Vector2(0f, 6f);
            tagBg.sizeDelta = new Vector2(Mathf.Clamp(label.Length * 6.4f + 10f, 44f, 94f), 14f);
            PhoneUiKit.Round(tagBg, new Color(0.04f, 0.06f, 0.10f, 0.80f), 4);

            var tmp = PhoneUiKit.Label(tagBg, "L", label, 9.5f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            PhoneUiKit.Stretch(tmp.rectTransform, 2f, 0f, 2f);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
        }

        private void UpdateTelemetry()
        {
            if (_statsText == null) return;
            if (_draft == null || _draft.isVanilla || _previewLayout == null)
            {
                _statsText.text = "<b>Vanilla Island</b>  •  Original handcrafted DDS map  •  Harbor, Downtown, Hills & Resort";
                return;
            }

            string biome = WorldBlueprint.BiomeDisplayName(_previewLayout.ResolvedBiome);
            _statsText.text =
                $"<b>{biome}</b>  •  Peak <b>{_previewLayout.PeakElevation:F0}m</b>  •  Roads <b>{_previewLayout.Roads.Count}</b>  •  Landmarks <b>{_previewLayout.LandmarkCount}</b>  •  Houses <b>{_previewLayout.HouseCount}</b>  •  Parks <b>{_previewLayout.ParkLotCount}</b>";
        }

        private void RefreshHeader()
        {
            if (_headerRight == null) return;
            var cur = RandomWorldPlugin.CurrentWorld;
            if (cur.isProceduralWorld)
            {
                string biome = WorldBlueprint.BiomeDisplayName(((WorldBiome)cur.biome) == WorldBiome.Auto
                    ? cur.ToActiveBlueprint().ResolvedBiome
                    : (WorldBiome)cur.biome);
                _headerRight.text = $"Current: <color=#33D1AD><b>{cur.activeWorldName}</b></color>  •  {biome}  •  Seed <b>#{cur.seed}</b>";
            }
            else
            {
                _headerRight.text = "Current: <color=#F0BF3A><b>Vanilla Island</b></color>  •  Original Map";
            }
        }

        private void SyncInputsFromDraft()
        {
            _suppressInputEvents = true;
            try
            {
                if (_nameInput != null)
                {
                    _nameInput.text = _draft?.name ?? "";
                    _nameInput.interactable = _draft != null && !_draft.isVanilla;
                }
                if (_seedInput != null)
                {
                    _seedInput.text = (_draft != null && !_draft.isVanilla) ? _draft.seed.ToString() : "0";
                    _seedInput.interactable = _draft != null && !_draft.isVanilla;
                }
            }
            finally
            {
                _suppressInputEvents = false;
            }
        }

        private void RefreshOptionPills()
        {
            bool isVanilla = _draft == null || _draft.isVanilla;
            foreach (var item in _biomeBtns)
            {
                bool sel = !isVanilla && _draft.BiomeEnum == item.biome;
                item.bg.color = sel ? PillActive : PillInactive;
                item.txt.color = sel ? Color.white : PhoneUiKit.Sub;
            }
            foreach (var item in _sizeBtns)
            {
                bool sel = !isVanilla && _draft.SizeEnum == item.size;
                item.bg.color = sel ? PillActive : PillInactive;
                item.txt.color = sel ? Color.white : PhoneUiKit.Sub;
            }
            foreach (var item in _reliefBtns)
            {
                bool sel = !isVanilla && _draft.ReliefEnum == item.relief;
                item.bg.color = sel ? PillActive : PillInactive;
                item.txt.color = sel ? Color.white : PhoneUiKit.Sub;
            }
            foreach (var item in _modeBtns)
            {
                bool sel = _viewMode == item.mode;
                item.bg.color = sel ? PillActive : PillInactive;
                item.txt.color = sel ? Color.white : PhoneUiKit.Sub;
            }

            if (_labelsToggleBg != null && _labelsToggleTxt != null)
            {
                _labelsToggleBg.color = _showLabels ? PillActive : PillInactive;
                _labelsToggleTxt.text = _showLabels ? "Pins: ON" : "Pins: OFF";
                _labelsToggleTxt.color = _showLabels ? Color.white : PhoneUiKit.Sub;
            }
        }

        private void RefreshActionButtons()
        {
            if (_saveBtnTxt == null || _visitBtnTxt == null) return;

            if (_draft == null || _draft.isVanilla)
            {
                _saveBtnTxt.text = "BUILT-IN WORLD";
                _saveBtnBg.color = PillInactive;
                _visitBtnTxt.text = RandomWorldPlugin.CurrentWorld.isProceduralWorld
                    ? "RETURN TO VANILLA"
                    : "CURRENTLY HERE";
                return;
            }

            bool saved = WorldLibraryManager.IsSaved(_draft);
            _saveBtnTxt.text = saved ? "SAVED ✓ (UPDATE)" : "SAVE FOR LATER";
            _saveBtnBg.color = saved ? new Color(0.18f, 0.44f, 0.62f, 1f) : BlueCol;

            bool isHere = RandomWorldPlugin.CurrentWorld.isProceduralWorld &&
                          RandomWorldPlugin.CurrentWorld.seed == _draft.seed &&
                          RandomWorldPlugin.CurrentWorld.biome == _draft.biome &&
                          RandomWorldPlugin.CurrentWorld.sizePreset == _draft.sizePreset &&
                          RandomWorldPlugin.CurrentWorld.relief == _draft.relief;

            _visitBtnTxt.text = isHere ? "REBUILD & VISIT" : "VISIT THIS WORLD";
        }

        private void RebuildSavedWorldsList()
        {
            if (_savedListContent == null) return;
            ClearChildren(_savedListContent);

            var saved = WorldLibraryManager.SavedWorlds;
            if (_savedCountHeader != null)
            {
                _savedCountHeader.text = $"SAVED WORLDS ({saved.Count})  —  CLICK ANY WORLD TO PREVIEW OR VISIT";
            }

            // 1. Pinned Vanilla Island row
            AddSavedWorldRow(WorldBlueprintDefaults.CreateVanilla(), canDelete: false);

            // 2. All user-saved procedural worlds
            foreach (var w in saved)
            {
                AddSavedWorldRow(w, canDelete: true);
            }
        }

        private void AddSavedWorldRow(WorldBlueprint bp, bool canDelete)
        {
            RectTransform row = PhoneUiKit.Rect("WorldRow_" + bp.id, _savedListContent);
            row.sizeDelta = new Vector2(0f, 52f);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 52f;
            le.minHeight = 52f;

            bool isSelected = _draft != null && (
                (bp.isVanilla && _draft.isVanilla) ||
                (!bp.isVanilla && !_draft.isVanilla && bp.seed == _draft.seed && bp.biome == _draft.biome && bp.sizePreset == _draft.sizePreset && bp.relief == _draft.relief));

            bool isCurrent = bp.isVanilla
                ? !RandomWorldPlugin.CurrentWorld.isProceduralWorld
                : (RandomWorldPlugin.CurrentWorld.isProceduralWorld &&
                   RandomWorldPlugin.CurrentWorld.seed == bp.seed &&
                   RandomWorldPlugin.CurrentWorld.biome == bp.biome &&
                   RandomWorldPlugin.CurrentWorld.sizePreset == bp.sizePreset &&
                   RandomWorldPlugin.CurrentWorld.relief == bp.relief);

            Color rowBgCol = isSelected
                ? new Color(0.14f, 0.25f, 0.34f, 1f)
                : new Color(0.09f, 0.12f, 0.18f, 1f);

            Image rowBg = PhoneUiKit.Round(row, rowBgCol, 10, raycast: true);
            var captured = bp.Clone();
            PhoneUiKit.MakeButton(row, rowBg, () => SelectWorldForPreview(captured, animate: false));

            string badge = isCurrent ? "  <color=#3DDC84><b>[CURRENT]</b></color>" : "";
            string title = $"<b>{bp.name}</b>{badge}";
            string sub = bp.isVanilla
                ? "Original Island  •  Default DDS World"
                : $"{bp.GetSubtitle()}  •  Seed #{bp.seed}";

            // Left text column (anchors stretch horizontally with right padding for buttons)
            RectTransform txtBox = PhoneUiKit.Rect("TxtBox", row);
            PhoneUiKit.Stretch(txtBox, 12f, 4f, canDelete ? 114f : 82f, 4f);

            var t1 = PhoneUiKit.Label(txtBox, "Title", title, 13.5f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            t1.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            t1.rectTransform.anchorMax = new Vector2(1f, 1f);
            t1.rectTransform.offsetMin = Vector2.zero;
            t1.rectTransform.offsetMax = Vector2.zero;
            t1.richText = true;
            t1.overflowMode = TextOverflowModes.Ellipsis;
            t1.textWrappingMode = TextWrappingModes.NoWrap;
            t1.raycastTarget = false;

            var t2 = PhoneUiKit.Label(txtBox, "Sub", sub, 11f, PhoneUiKit.Sub, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            t2.rectTransform.anchorMin = new Vector2(0f, 0f);
            t2.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            t2.rectTransform.offsetMin = Vector2.zero;
            t2.rectTransform.offsetMax = Vector2.zero;
            t2.overflowMode = TextOverflowModes.Ellipsis;
            t2.textWrappingMode = TextWrappingModes.NoWrap;
            t2.raycastTarget = false;

            // Right-aligned VISIT button
            RectTransform vRt = PhoneUiKit.Rect("VisitBtn", row);
            vRt.anchorMin = new Vector2(1f, 0.5f);
            vRt.anchorMax = new Vector2(1f, 0.5f);
            vRt.pivot = new Vector2(1f, 0.5f);
            vRt.anchoredPosition = new Vector2(canDelete ? -42f : -10f, 0f);
            vRt.sizeDelta = new Vector2(64f, 30f);
            Image vImg = PhoneUiKit.Round(vRt, GreenCol, 8, raycast: true);
            var vLbl = PhoneUiKit.Label(vRt, "T", "VISIT", 11.5f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            PhoneUiKit.Stretch(vLbl.rectTransform);
            PhoneUiKit.MakeButton(vRt, vImg, () => VisitBlueprint(captured));

            // Optional delete button
            if (canDelete)
            {
                RectTransform dRt = PhoneUiKit.Rect("DelBtn", row);
                dRt.anchorMin = new Vector2(1f, 0.5f);
                dRt.anchorMax = new Vector2(1f, 0.5f);
                dRt.pivot = new Vector2(1f, 0.5f);
                dRt.anchoredPosition = new Vector2(-8f, 0f);
                dRt.sizeDelta = new Vector2(28f, 30f);
                Image dImg = PhoneUiKit.Round(dRt, RedCol, 8, raycast: true);
                var dLbl = PhoneUiKit.Label(dRt, "T", "X", 12f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                PhoneUiKit.Stretch(dLbl.rectTransform);
                PhoneUiKit.MakeButton(dRt, dImg, () =>
                {
                    WorldLibraryManager.DeleteWorld(captured.id);
                    DDSUIKit.Toast($"Removed '{captured.name}' from Saved Worlds.", ScreenToast.Tone.Info);
                    RebuildSavedWorldsList();
                    RefreshActionButtons();
                });
            }
        }

        private void CreateBiomeBtn(Transform parent, string label, WorldBiome biome, float x, float y, float w, float h)
        {
            RectTransform rt = TL(parent, "Biome_" + biome, x, y, w, h);
            Image bg = PhoneUiKit.Round(rt, PillInactive, 8, raycast: true);
            var txt = PhoneUiKit.Label(rt, "T", label, 11.5f, PhoneUiKit.Sub, TextAlignmentOptions.Center, FontStyles.Bold);
            PhoneUiKit.Stretch(txt.rectTransform, 4f, 0f, 4f);
            PhoneUiKit.MakeButton(rt, bg, () =>
            {
                if (_draft == null || _draft.isVanilla) _draft = WorldLibraryManager.CreateRandomDraft(biome);
                else
                {
                    _draft.BiomeEnum = biome;
                    _draft.name = WorldNameGenerator.Generate(_draft.seed, _draft.ResolvedBiome);
                    _draft.id = WorldLibraryManager.MakeBlueprintId(_draft);
                }
                SyncInputsFromDraft();
                RefreshOptionPills();
                StartPreviewGeneration(animate: true);
            });
            _biomeBtns.Add((biome, bg, txt));
        }

        private void CreateSizeBtn(Transform parent, string label, WorldSizePreset size, float x, float y, float w)
        {
            RectTransform rt = TL(parent, "Size_" + size, x, y, w, 28f);
            Image bg = PhoneUiKit.Round(rt, PillInactive, 8, raycast: true);
            var txt = PhoneUiKit.Label(rt, "T", label, 11f, PhoneUiKit.Sub, TextAlignmentOptions.Center, FontStyles.Bold);
            PhoneUiKit.Stretch(txt.rectTransform, 2f, 0f, 2f);
            PhoneUiKit.MakeButton(rt, bg, () =>
            {
                if (_draft == null || _draft.isVanilla) _draft = WorldLibraryManager.CreateRandomDraft(size: size);
                else
                {
                    _draft.SizeEnum = size;
                    _draft.id = WorldLibraryManager.MakeBlueprintId(_draft);
                }
                RefreshOptionPills();
                StartPreviewGeneration(animate: true);
            });
            _sizeBtns.Add((size, bg, txt));
        }

        private void CreateReliefBtn(Transform parent, string label, TerrainRelief relief, float x, float y, float w)
        {
            RectTransform rt = TL(parent, "Relief_" + relief, x, y, w, 28f);
            Image bg = PhoneUiKit.Round(rt, PillInactive, 8, raycast: true);
            var txt = PhoneUiKit.Label(rt, "T", label, 11f, PhoneUiKit.Sub, TextAlignmentOptions.Center, FontStyles.Bold);
            PhoneUiKit.Stretch(txt.rectTransform, 2f, 0f, 2f);
            PhoneUiKit.MakeButton(rt, bg, () =>
            {
                if (_draft == null || _draft.isVanilla) _draft = WorldLibraryManager.CreateRandomDraft(relief: relief);
                else
                {
                    _draft.ReliefEnum = relief;
                    _draft.id = WorldLibraryManager.MakeBlueprintId(_draft);
                }
                RefreshOptionPills();
                StartPreviewGeneration(animate: true);
            });
            _reliefBtns.Add((relief, bg, txt));
        }

        private void CreateViewModeBtn(Transform parent, string label, PreviewViewMode mode, float x, float y, float w)
        {
            RectTransform rt = TL(parent, "Mode_" + mode, x, y, w, 30f);
            Image bg = PhoneUiKit.Round(rt, PillInactive, 8, raycast: true);
            var txt = PhoneUiKit.Label(rt, "T", label, 12f, PhoneUiKit.Sub, TextAlignmentOptions.Center, FontStyles.Bold);
            PhoneUiKit.Stretch(txt.rectTransform, 4f, 0f, 4f);
            PhoneUiKit.MakeButton(rt, bg, () =>
            {
                _viewMode = mode;
                RefreshOptionPills();
                RenderCurrentStage();
            });
            _modeBtns.Add((mode, bg, txt));
        }

        private static TMP_InputField CreateInputField(
            Transform parent, string name, float x, float y, float w, float h,
            TMP_InputField.ContentType contentType, int charLimit, Action<string> onEndEdit)
        {
            RectTransform rt = TL(parent, name, x, y, w, h);
            Image bg = PhoneUiKit.Round(rt, DarkWell, 10, raycast: true);

            RectTransform textArea = PhoneUiKit.Rect("TextArea", rt);
            PhoneUiKit.Stretch(textArea, 10f, 2f, 10f, 2f);
            textArea.gameObject.AddComponent<RectMask2D>();

            var txt = PhoneUiKit.Label(textArea, "Text", "", 14f, PhoneUiKit.Text, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            PhoneUiKit.Stretch(txt.rectTransform);
            txt.textWrappingMode = TextWrappingModes.NoWrap;

            var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = textArea;
            input.textComponent = txt;
            input.contentType = contentType;
            input.characterLimit = charLimit;
            input.customCaretColor = true;
            input.caretColor = TealCol;
            input.selectionColor = new Color(TealCol.r, TealCol.g, TealCol.b, 0.35f);
            if (onEndEdit != null) input.onEndEdit.AddListener(s => onEndEdit(s));
            return input;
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

        private static void ClearChildren(RectTransform rt)
        {
            if (rt == null) return;
            for (int i = rt.childCount - 1; i >= 0; i--)
            {
                GameObject go = rt.GetChild(i).gameObject;
                go.SetActive(false);
                Destroy(go);
            }
        }
    }
}
