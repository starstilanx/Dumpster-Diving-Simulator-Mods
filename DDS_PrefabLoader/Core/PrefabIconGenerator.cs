using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DDS_PrefabLoader.Core
{
    /// <summary>
    /// Renders clean 128x128 3D thumbnail sprites for custom loaded prefabs using an isolated offscreen
    /// Unity Camera + RenderTexture and caches them on disk so subsequent boots are instant.
    /// </summary>
    public static class PrefabIconGenerator
    {
        private const int IconSize = 128;
        private const int PreviewLayer = 30;
        private static readonly Vector3 StageOrigin = new Vector3(0f, -4500f, 0f);

        private static readonly Dictionary<string, Sprite> _byDisplayName =
            new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        private static Camera _cam;
        private static Light _keyLight;
        private static Light _fillLight;
        private static GameObject _rigRoot;

        public static Sprite GetIcon(string displayName)
        {
            if (string.IsNullOrEmpty(displayName)) return null;
            return _byDisplayName.TryGetValue(displayName, out var sp) ? sp : null;
        }

        public static void RegisterIcon(string displayName, Sprite sprite)
        {
            if (!string.IsNullOrEmpty(displayName) && sprite != null)
                _byDisplayName[displayName] = sprite;
        }

        public static void ClearMemory()
        {
            _byDisplayName.Clear();
        }

        public static Sprite GetOrRenderIcon(string prefabId, string displayName, GameObject template, string cacheDir)
        {
            if (_byDisplayName.TryGetValue(displayName, out var existing) && existing != null)
                return existing;

            try
            {
                if (!string.IsNullOrEmpty(cacheDir))
                {
                    Directory.CreateDirectory(cacheDir);
                    string cachedPng = Path.Combine(cacheDir, SanitizeFileName(prefabId) + ".png");
                    if (File.Exists(cachedPng))
                    {
                        var loaded = LoadSpriteFromPng(cachedPng, displayName);
                        if (loaded != null)
                        {
                            _byDisplayName[displayName] = loaded;
                            return loaded;
                        }
                    }
                }

                Sprite rendered = RenderSnapshot(template, displayName, out byte[] pngBytes);
                if (rendered != null)
                {
                    _byDisplayName[displayName] = rendered;
                    if (pngBytes != null && !string.IsNullOrEmpty(cacheDir))
                    {
                        string cachedPng = Path.Combine(cacheDir, SanitizeFileName(prefabId) + ".png");
                        try { File.WriteAllBytes(cachedPng, pngBytes); } catch { }
                    }
                }
                return rendered;
            }
            catch (Exception ex)
            {
                PrefabLoaderPlugin.Log?.LogWarning($"[PrefabIconGenerator] Icon render failed for '{displayName}': {ex.Message}");
                return null;
            }
        }

        public static void ShutdownRig()
        {
            if (_rigRoot != null)
            {
                UnityEngine.Object.Destroy(_rigRoot);
                _rigRoot = null;
                _cam = null;
                _keyLight = null;
                _fillLight = null;
            }
        }

        private static void EnsureRig()
        {
            if (_rigRoot != null && _cam != null) return;

            _rigRoot = new GameObject("DDS_PrefabIconRig");
            UnityEngine.Object.DontDestroyOnLoad(_rigRoot);
            _rigRoot.transform.position = StageOrigin;

            var camGo = new GameObject("IconCam");
            camGo.transform.SetParent(_rigRoot.transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.enabled = false;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.08f, 0.11f, 0.16f, 0f);
            _cam.cullingMask = 1 << PreviewLayer;
            _cam.fieldOfView = 32f;
            _cam.nearClipPlane = 0.01f;
            _cam.farClipPlane = 100f;
            _cam.allowHDR = false;
            _cam.allowMSAA = true;

            var keyGo = new GameObject("KeyLight");
            keyGo.transform.SetParent(_rigRoot.transform, false);
            keyGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            _keyLight = keyGo.AddComponent<Light>();
            _keyLight.type = LightType.Directional;
            _keyLight.color = new Color(1f, 0.97f, 0.92f);
            _keyLight.intensity = 1.6f;
            _keyLight.cullingMask = 1 << PreviewLayer;

            var fillGo = new GameObject("FillLight");
            fillGo.transform.SetParent(_rigRoot.transform, false);
            fillGo.transform.rotation = Quaternion.Euler(20f, 145f, 0f);
            _fillLight = fillGo.AddComponent<Light>();
            _fillLight.type = LightType.Directional;
            _fillLight.color = new Color(0.68f, 0.80f, 1f);
            _fillLight.intensity = 0.75f;
            _fillLight.cullingMask = 1 << PreviewLayer;
        }

        private static Sprite RenderSnapshot(GameObject template, string displayName, out byte[] pngBytes)
        {
            pngBytes = null;
            if (template == null) return null;

            EnsureRig();

            var clone = UnityEngine.Object.Instantiate(template, StageOrigin, Quaternion.Euler(0f, 28f, 0f));
            clone.SetActive(true);

            // Strip gameplay behaviours/physics from temporary preview clone
            foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
                UnityEngine.Object.DestroyImmediate(mb);
            foreach (var rb in clone.GetComponentsInChildren<Rigidbody>(true))
                UnityEngine.Object.DestroyImmediate(rb);
            foreach (var col in clone.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);

            SetLayerRecursive(clone, PreviewLayer);

            var renderers = clone.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                UnityEngine.Object.DestroyImmediate(clone);
                return null;
            }

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);

            float radius = Mathf.Max(0.05f, b.extents.magnitude);
            float dist = radius / Mathf.Sin(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.18f;
            Vector3 dir = new Vector3(0.55f, 0.42f, -0.78f).normalized;
            _cam.transform.position = b.center + dir * dist;
            _cam.transform.LookAt(b.center, Vector3.up);
            _cam.nearClipPlane = Mathf.Max(0.005f, dist * 0.05f);
            _cam.farClipPlane = dist * 6f;

            var rt = RenderTexture.GetTemporary(IconSize, IconSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            _cam.targetTexture = rt;
            _cam.Render();
            _cam.targetTexture = null;

            RenderTexture.active = rt;
            var tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, mipChain: false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.ReadPixels(new Rect(0, 0, IconSize, IconSize), 0, 0);
            tex.Apply();

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(clone);

            pngBytes = ImageConversion.EncodeToPNG(tex);
            var sp = Sprite.Create(tex, new Rect(0, 0, IconSize, IconSize), new Vector2(0.5f, 0.5f), 100f);
            sp.name = "Icon_" + displayName;
            return sp;
        }

        private static Sprite LoadSpriteFromPng(string pngPath, string displayName)
        {
            byte[] bytes = File.ReadAllBytes(pngPath);
            if (bytes == null || bytes.Length == 0) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            if (!ImageConversion.LoadImage(tex, bytes, markNonReadable: false))
            {
                UnityEngine.Object.Destroy(tex);
                return null;
            }
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.name = "Icon_" + displayName;
            return sp;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursive(child.gameObject, layer);
        }

        private static string SanitizeFileName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "icon";
            char[] invalid = Path.GetInvalidFileNameChars();
            var chars = id.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (Array.IndexOf(invalid, chars[i]) >= 0 || chars[i] == ' ')
                    chars[i] = '_';
            }
            return new string(chars);
        }
    }
}
