using System;
using System.Collections.Generic;
using DDS.FirstPerson;
using DDS.Phone;
using DDS.SaveSystem;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DDS_ModFramework.UI
{
    /// <summary>
    /// Reference-counted modal focus helper so multiple mod overlays cleanly lock/unlock DDS camera & cursor.
    /// </summary>
    public static class ModalFocusManager
    {
        private static readonly HashSet<string> _activeModals = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool _lockedByUs;

        public static bool AnyModalOpen => _activeModals.Count > 0;
        public static bool IsInGameplayScene =>
            SceneManager.GetActiveScene().name == GameSession.GameSceneName;

        public static void Push(string modalId)
        {
            if (string.IsNullOrWhiteSpace(modalId)) return;
            if (_activeModals.Add(modalId) && !_lockedByUs && IsInGameplayScene)
            {
                _lockedByUs = true;
                FirstPersonController.LockCount++;
                FirstPersonController.MoveLockCount++;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public static void Pop(string modalId)
        {
            if (string.IsNullOrWhiteSpace(modalId)) return;
            if (_activeModals.Remove(modalId) && _activeModals.Count == 0 && _lockedByUs)
            {
                _lockedByUs = false;
                FirstPersonController.LockCount = Mathf.Max(0, FirstPersonController.LockCount - 1);
                FirstPersonController.MoveLockCount = Mathf.Max(0, FirstPersonController.MoveLockCount - 1);
                if (IsInGameplayScene && FirstPersonController.LockCount == 0 && !PhoneController.OpenOrInCall)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        public static void ResetAll()
        {
            if (_lockedByUs)
            {
                _lockedByUs = false;
                FirstPersonController.LockCount = Mathf.Max(0, FirstPersonController.LockCount - 1);
                FirstPersonController.MoveLockCount = Mathf.Max(0, FirstPersonController.MoveLockCount - 1);
            }
            _activeModals.Clear();
            if (!IsInGameplayScene)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        internal static void Tick()
        {
            if (_lockedByUs)
            {
                if (!IsInGameplayScene)
                {
                    ResetAll();
                    return;
                }
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                if (!Cursor.visible) Cursor.visible = true;
            }
        }
    }

    /// <summary>
    /// Shared UGUI styling helpers matching DDS's dark-slate, amber, and teal aesthetic.
    /// </summary>
    public static class DDSUIKit
    {
        public static readonly Color BgDark = new Color(0.055f, 0.082f, 0.133f, 0.96f);
        public static readonly Color PanelBg = new Color(0.082f, 0.118f, 0.184f, 0.98f);
        public static readonly Color CardBg = new Color(0.114f, 0.161f, 0.243f, 1f);
        public static readonly Color Border = new Color(0.21f, 0.29f, 0.40f, 1f);
        public static readonly Color TextPrimary = new Color(0.95f, 0.965f, 1f, 1f);
        public static readonly Color TextMuted = new Color(0.65f, 0.74f, 0.85f, 1f);
        public static readonly Color Amber = new Color(0.941f, 0.753f, 0.227f, 1f);
        public static readonly Color Teal = new Color(0.22f, 0.85f, 0.66f, 1f);
        public static readonly Color Green = new Color(0.20f, 0.76f, 0.47f, 1f);
        public static readonly Color Red = new Color(0.90f, 0.34f, 0.32f, 1f);

        private static Sprite _whiteSprite;

        public static Sprite WhiteSprite
        {
            get
            {
                if (_whiteSprite == null)
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                    tex.Apply();
                    _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
                }
                return _whiteSprite;
            }
        }

        public static void Toast(string message, ScreenToast.Tone tone = ScreenToast.Tone.Info)
        {
            if (!string.IsNullOrWhiteSpace(message))
            {
                ScreenToast.Show(message, tone);
            }
        }

        public static Canvas CreateOverlayCanvas(string name, int sortOrder = 120)
        {
            var go = new GameObject(name);
            UnityEngine.Object.DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        public static Image CreatePanel(string name, Transform parent, Color color)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = WhiteSprite;
            img.color = color;
            return img;
        }

        public static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, FontStyles style = FontStyles.Normal)
        {
            var rt = CreateRect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Button CreateButton(string name, Transform parent, string label, Color bgColor, Color textColor,
            Action onClick, float fontSize = 16f)
        {
            var img = CreatePanel(name, parent, bgColor);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.65f);
            btn.colors = colors;

            var lbl = CreateText("Label", img.transform, label, fontSize, textColor, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(lbl.rectTransform, 6f, 4f);

            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        public static void Stretch(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        public static Image DrawLine(Transform parent, Vector2 start, Vector2 end, float thickness, Color color)
        {
            var img = CreatePanel("Line", parent, color);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            Vector2 diff = end - start;
            float dist = diff.magnitude;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(dist, thickness);
            rt.anchoredPosition = (start + end) * 0.5f;
            float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            return img;
        }
    }
}
