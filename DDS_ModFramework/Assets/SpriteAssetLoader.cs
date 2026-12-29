using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace DDS_ModFramework.Assets
{
    /// <summary>
    /// Loads PNG images from embedded assembly resources or disk into cached Unity Sprites.
    /// </summary>
    public static class SpriteAssetLoader
    {
        private static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        public static Sprite LoadEmbeddedSprite(Assembly assembly, string fileName, float pixelsPerUnit = 100f)
        {
            if (assembly == null || string.IsNullOrWhiteSpace(fileName))
                return null;

            string cacheKey = $"{assembly.GetName().Name}::{fileName}";
            if (_cache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            string matchedResource = null;
            string[] names = assembly.GetManifestResourceNames();
            foreach (string name in names)
            {
                if (name.EndsWith(fileName, StringComparison.OrdinalIgnoreCase))
                {
                    matchedResource = name;
                    break;
                }
            }

            if (matchedResource == null)
            {
                FrameworkPlugin.Log?.LogWarning($"[SpriteAssetLoader] Embedded resource '{fileName}' not found in {assembly.GetName().Name}.");
                return null;
            }

            using Stream stream = assembly.GetManifestResourceStream(matchedResource);
            if (stream == null) return null;

            byte[] bytes = new byte[stream.Length];
            int read = 0;
            while (read < bytes.Length)
            {
                int n = stream.Read(bytes, read, bytes.Length - read);
                if (n <= 0) break;
                read += n;
            }

            return CreateSpriteFromPng(cacheKey, bytes, pixelsPerUnit);
        }

        public static Sprite CreateSpriteFromPng(string cacheKey, byte[] pngBytes, float pixelsPerUnit = 100f)
        {
            if (pngBytes == null || pngBytes.Length == 0) return null;

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            if (!ImageConversion.LoadImage(tex, pngBytes, markNonReadable: false))
            {
                UnityEngine.Object.Destroy(tex);
                return null;
            }

            var sprite = Sprite.Create(
                tex,
                new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit
            );
            sprite.name = cacheKey;
            _cache[cacheKey] = sprite;
            return sprite;
        }

        /// <summary>
        /// Returns a cached copy of the sprite with smooth anti-aliased rounded corners
        /// matching DDS's native phone/tablet app icons.
        /// </summary>
        public static Sprite RoundCorners(Sprite source, float radiusFraction = 0.23f)
        {
            if (source == null || source.texture == null) return source;

            string key = $"rounded::{source.name}::{radiusFraction:F2}";
            if (_cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            Texture2D srcTex = source.texture;
            int w = srcTex.width;
            int h = srcTex.height;
            Color32[] pixels;
            try
            {
                pixels = srcTex.GetPixels32();
            }
            catch
            {
                return source;
            }

            float r = Mathf.Min(w, h) * Mathf.Clamp(radiusFraction, 0.05f, 0.48f);
            float aa = 1.5f;

            for (int y = 0; y < h; y++)
            {
                float dy = 0f;
                if (y < r) dy = r - y;
                else if (y > h - 1 - r) dy = y - (h - 1 - r);

                for (int x = 0; x < w; x++)
                {
                    float dx = 0f;
                    if (x < r) dx = r - x;
                    else if (x > w - 1 - r) dx = x - (w - 1 - r);

                    if (dx > 0f && dy > 0f)
                    {
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        if (dist > r + aa)
                        {
                            int idx = y * w + x;
                            pixels[idx].a = 0;
                        }
                        else if (dist > r - aa)
                        {
                            int idx = y * w + x;
                            float t = Mathf.Clamp01((r + aa - dist) / (2f * aa));
                            pixels[idx].a = (byte)Mathf.RoundToInt(pixels[idx].a * t);
                        }
                    }
                }
            }

            var outTex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false);
            outTex.wrapMode = TextureWrapMode.Clamp;
            outTex.filterMode = FilterMode.Bilinear;
            outTex.SetPixels32(pixels);
            outTex.Apply();

            var rounded = Sprite.Create(outTex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), source.pixelsPerUnit);
            rounded.name = key;
            _cache[key] = rounded;
            return rounded;
        }

        /// <summary>
        /// Generates a crisp 128x128 procedural phone app icon with a vertical gradient and custom glyph.
        /// Pattern names: "bolt", "briefcase", "chart", "gavel", "mask", "globe", "star".
        /// </summary>
        public static Sprite CreateProceduralAppIcon(string cacheKey, Color bgTop, Color bgBottom, Color glyphColor, string pattern)
        {
            if (string.IsNullOrWhiteSpace(cacheKey)) cacheKey = $"proc_{pattern}";
            string fullKey = $"proc_icon::{cacheKey}";
            if (_cache.TryGetValue(fullKey, out var cached) && cached != null)
                return cached;

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1); // 0 bottom .. 1 top
                Color rowBg = Color.Lerp(bgBottom, bgTop, ny);
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1); // 0 left .. 1 right
                    // Subtle radial highlight near top-left
                    float dx = nx - 0.35f;
                    float dy = ny - 0.72f;
                    float glow = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 1.35f) * 0.14f;
                    Color c = new Color(
                        Mathf.Clamp01(rowBg.r + glow),
                        Mathf.Clamp01(rowBg.g + glow),
                        Mathf.Clamp01(rowBg.b + glow),
                        1f);

                    float alpha = EvaluateGlyph(pattern, nx, ny);
                    if (alpha > 0f)
                    {
                        c = Color.Lerp(c, glyphColor, Mathf.Clamp01(alpha));
                    }

                    // Thin subtle inner rim
                    float edge = Mathf.Min(Mathf.Min(nx, 1f - nx), Mathf.Min(ny, 1f - ny));
                    if (edge < 0.035f)
                    {
                        c = Color.Lerp(c, Color.white, 0.12f);
                    }

                    pixels[y * size + x] = (Color32)c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = fullKey;
            _cache[fullKey] = sprite;
            return sprite;
        }

        private static float EvaluateGlyph(string pattern, float x, float y)
        {
            switch ((pattern ?? "").ToLowerInvariant())
            {
                case "bolt":
                {
                    // Lightning bolt polygon (two skewed triangles)
                    bool upper = y >= 0.46f && y <= 0.84f &&
                                 x >= Mathf.Lerp(0.32f, 0.55f, (y - 0.46f) / 0.38f) &&
                                 x <= Mathf.Lerp(0.56f, 0.68f, (y - 0.46f) / 0.38f);
                    bool lower = y >= 0.16f && y <= 0.54f &&
                                 x >= Mathf.Lerp(0.35f, 0.45f, (y - 0.16f) / 0.38f) &&
                                 x <= Mathf.Lerp(0.45f, 0.70f, (y - 0.16f) / 0.38f);
                    return (upper || lower) ? 1f : 0f;
                }
                case "briefcase":
                {
                    // Main body
                    bool body = x >= 0.20f && x <= 0.80f && y >= 0.24f && y <= 0.64f;
                    // Cut latch stripe
                    bool stripe = x >= 0.20f && x <= 0.80f && y >= 0.45f && y <= 0.49f;
                    bool buckle = x >= 0.45f && x <= 0.55f && y >= 0.41f && y <= 0.53f;
                    // Handle
                    bool handleOuter = x >= 0.36f && x <= 0.64f && y >= 0.64f && y <= 0.78f;
                    bool handleInner = x >= 0.42f && x <= 0.58f && y >= 0.64f && y <= 0.72f;
                    if (buckle) return 1f;
                    if (body && !stripe) return 1f;
                    if (handleOuter && !handleInner) return 1f;
                    return 0f;
                }
                case "chart":
                {
                    // 3 rising bars + trend arrow
                    bool b1 = x >= 0.20f && x <= 0.32f && y >= 0.22f && y <= 0.46f;
                    bool b2 = x >= 0.42f && x <= 0.54f && y >= 0.22f && y <= 0.60f;
                    bool b3 = x >= 0.64f && x <= 0.76f && y >= 0.22f && y <= 0.78f;
                    bool baseLine = x >= 0.16f && x <= 0.84f && y >= 0.18f && y <= 0.22f;
                    // Diagonal trend line above bars
                    float lineY = 0.42f + (x - 0.18f) * 0.62f;
                    bool trend = x >= 0.18f && x <= 0.80f && Mathf.Abs(y - lineY) < 0.032f;
                    return (b1 || b2 || b3 || baseLine || trend) ? 1f : 0f;
                }
                case "gavel":
                {
                    // Storage lock + hammer silhouette
                    bool basePlate = x >= 0.22f && x <= 0.78f && y >= 0.20f && y <= 0.29f;
                    // Slanted gavel head
                    float cx = x - 0.48f;
                    float cy = y - 0.62f;
                    float rx = cx * 0.707f + cy * 0.707f;
                    float ry = -cx * 0.707f + cy * 0.707f;
                    bool head = Mathf.Abs(rx) <= 0.22f && Mathf.Abs(ry) <= 0.10f;
                    bool handle = Mathf.Abs(rx) <= 0.045f && ry <= -0.08f && ry >= -0.38f;
                    return (basePlate || head || handle) ? 1f : 0f;
                }
                case "mask":
                {
                    // Hooded diamond / eye emblem
                    float dx = Mathf.Abs(x - 0.5f);
                    float dy = Mathf.Abs(y - 0.5f);
                    bool outerDiamond = (dx * 1.15f + dy * 0.95f) <= 0.36f;
                    bool innerCut = (dx * 1.15f + dy * 0.95f) <= 0.24f;
                    // Glowing pupil / visor
                    float eyeD = Mathf.Sqrt((x - 0.5f) * (x - 0.5f) * 0.6f + (y - 0.5f) * (y - 0.5f) * 2.2f);
                    bool eye = eyeD <= 0.13f;
                    bool pupil = Mathf.Sqrt((x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f)) <= 0.055f;
                    if (outerDiamond && !innerCut) return 1f;
                    if (eye && !pupil) return 0.95f;
                    return 0f;
                }
                case "globe":
                case "world":
                {
                    // Clean globe with latitude/longitude rings + compass pin
                    float dx = x - 0.5f;
                    float dy = y - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 0.34f) return 0f;

                    bool outerRing = r >= 0.285f && r <= 0.34f;
                    bool equator = Mathf.Abs(dy) <= 0.024f && r <= 0.31f;
                    bool upperLat = Mathf.Abs(dy - 0.145f) <= 0.020f && r <= 0.31f;
                    bool lowerLat = Mathf.Abs(dy + 0.145f) <= 0.020f && r <= 0.31f;
                    bool meridian = Mathf.Abs(dx) <= 0.024f && r <= 0.31f;

                    // Elliptical longitude arc
                    float ellip = Mathf.Sqrt((dx / 0.17f) * (dx / 0.17f) + (dy / 0.31f) * (dy / 0.31f));
                    bool longArc = Mathf.Abs(ellip - 1f) <= 0.12f && r <= 0.31f;

                    if (outerRing || equator || upperLat || lowerLat || meridian || longArc)
                        return 0.96f;
                    return 0f;
                }
                default:
                {
                    float d = Mathf.Sqrt((x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f));
                    return d <= 0.28f ? 1f : 0f;
                }
            }
        }
    }
}
