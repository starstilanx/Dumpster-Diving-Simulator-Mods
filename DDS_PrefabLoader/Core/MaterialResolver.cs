using System;
using System.Collections.Generic;
using System.IO;
using DDS_PrefabLoader.Loaders;
using UnityEngine;
using UnityEngine.Rendering;

namespace DDS_PrefabLoader.Core
{
    /// <summary>
    /// Resolves PBR textures inside each asset pack folder and builds cached Unity URP/Lit materials
    /// with proper BaseColor, Normal, packed Metallic+Smoothness, AO, Emission, and Transparency support.
    /// </summary>
    public static class MaterialResolver
    {
        private static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg" };

        private static readonly Dictionary<string, Dictionary<string, string>> _packTextureIndex =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, Texture2D> _textureCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, Material> _materialCache =
            new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        private static Shader _urpLit;

        public static void ClearCaches()
        {
            _packTextureIndex.Clear();
            _materialCache.Clear();
            // Keep textures alive if existing prefabs still reference them
        }

        private static Shader GetLitShader()
        {
            if (_urpLit == null)
            {
                _urpLit = Shader.Find("Universal Render Pipeline/Lit")
                          ?? Shader.Find("Standard")
                          ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            }
            return _urpLit;
        }

        private static Dictionary<string, string> GetPackIndex(string packFolder)
        {
            if (string.IsNullOrWhiteSpace(packFolder) || !Directory.Exists(packFolder))
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (_packTextureIndex.TryGetValue(packFolder, out var existing))
                return existing;

            var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.GetFiles(packFolder, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(file);
                if (!IsImageExt(ext)) continue;

                string fileName = Path.GetFileName(file);
                string stem = Path.GetFileNameWithoutExtension(file);
                if (!index.ContainsKey(fileName)) index[fileName] = file;
                if (!index.ContainsKey(stem)) index[stem] = file;
            }

            _packTextureIndex[packFolder] = index;
            return index;
        }

        private static bool IsImageExt(string ext)
        {
            for (int i = 0; i < ImageExtensions.Length; i++)
            {
                if (string.Equals(ext, ImageExtensions[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static Material ResolveMaterial(string packFolder, ParsedMaterialData matData, string materialKeyOverride = null)
        {
            string matName = !string.IsNullOrWhiteSpace(materialKeyOverride)
                ? materialKeyOverride
                : (matData?.Name ?? "Default");

            string cacheKey = $"{packFolder}::{matName}";
            if (_materialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var index = GetPackIndex(packFolder);
            var mat = new Material(GetLitShader());
            mat.name = "DDS_Custom_" + matName;

            Color baseColor = matData != null ? matData.BaseColor : Color.white;
            bool isTransparent = (matData != null && matData.IsTransparent)
                                 || matName.IndexOf("transparent", StringComparison.OrdinalIgnoreCase) >= 0;

            string baseStem = StripMaterialPrefix(matName);
            string diffuseHint = FilterBogusHint(matData?.DiffuseTextureHint);

            string diffusePath = FindTexture(index, diffuseHint, baseStem,
                new[] { "", "_AlbedoTransparency", "_BaseColor", "_Base_Color", "_BaseColorOpacity", "_Albedo", "_Diffuse", "_D", "_Color" });
            string normalPath = FindTexture(index, FilterBogusHint(matData?.NormalTextureHint), baseStem,
                new[] { "_Normal", "_Normal_OpenGL", "_NOpenGL", "_N", "_Bump" });
            string metSmoothPath = FindTexture(index, null, baseStem,
                new[] { "_MetallicSmoothness" });
            string metallicPath = metSmoothPath == null ? FindTexture(index, FilterBogusHint(matData?.MetallicTextureHint), baseStem,
                new[] { "_Metallic", "_Metalness", "_M" }) : null;
            string roughnessPath = metSmoothPath == null ? FindTexture(index, FilterBogusHint(matData?.RoughnessTextureHint), baseStem,
                new[] { "_Roughness", "_Roughnes", "_Rough", "_R" }) : null;
            string aoPath = FindTexture(index, FilterBogusHint(matData?.AoTextureHint), baseStem,
                new[] { "_AO", "_Mixed_AO", "_Occlusion" });
            string emissionPath = FindTexture(index, FilterBogusHint(matData?.EmissionTextureHint), baseStem,
                new[] { "_Emissor", "_Emissor_04", "_Emission", "_Emissive" });

            // Pack-wide single-atlas PBR fallback (e.g. kitchen-tools-pack DefaultMaterial_*, old-sofas low_old sofa_*, vintage-books prop_books_01_mt_*, old-pc ibm_lp_None_*)
            if (diffusePath == null)
                diffusePath = FindSingleAtlasChannel(index, new[] { "_AlbedoTransparency", "_BaseColorOpacity", "_BaseColor", "_Base_Color", "_Albedo", "_Diffuse" });
            if (normalPath == null)
                normalPath = FindSharedChannel(index, baseStem, new[] { "_Normal_OpenGL", "_NOpenGL", "_Normal", "_N" });
            if (metSmoothPath == null && metallicPath == null)
                metallicPath = FindSharedChannel(index, baseStem, new[] { "_Metallic", "_Metalness" });
            if (metSmoothPath == null && roughnessPath == null)
                roughnessPath = FindSharedChannel(index, baseStem, new[] { "_Roughness", "_Roughnes", "_R" });
            if (aoPath == null)
                aoPath = FindSharedChannel(index, baseStem, new[] { "_Mixed_AO", "_AO" });
            if (emissionPath == null)
                emissionPath = FindSharedChannel(index, baseStem, new[] { "_Emissive" });

            // Special-case dark glossy screen / glass / mirror / glow materials
            string matLower = (matName ?? "").ToLowerInvariant();
            if (matLower == "pantalla" || matLower == "tv_screenoff")
            {
                diffusePath = null; normalPath = null; metSmoothPath = null;
                metallicPath = null; roughnessPath = null; aoPath = null; emissionPath = null;
                baseColor = new Color(0.05f, 0.07f, 0.10f, 1f);
                mat.SetFloat("_Metallic", 0.18f);
                mat.SetFloat("_Smoothness", 0.88f);
            }
            else if (matLower.Contains("glass") && diffusePath == null)
            {
                isTransparent = true;
                baseColor = new Color(0.82f, 0.90f, 0.95f, 0.36f);
                mat.SetFloat("_Metallic", 0.05f);
                mat.SetFloat("_Smoothness", 0.92f);
            }
            else if (matLower.Contains("mirror") && diffusePath == null)
            {
                baseColor = new Color(0.88f, 0.92f, 0.95f, 1f);
                mat.SetFloat("_Metallic", 0.96f);
                mat.SetFloat("_Smoothness", 0.96f);
            }
            else if (matLower.Contains("glow") && diffusePath == null)
            {
                mat.SetColor("_EmissionColor", baseColor * 1.8f);
                mat.EnableKeyword("_EMISSION");
            }

            if (diffusePath != null)
            {
                var tex = LoadTexture(diffusePath, isNormal: false, linear: false);
                if (tex != null)
                {
                    mat.SetTexture("_BaseMap", tex);
                    mat.mainTexture = tex;
                    baseColor = Color.white; // Don't tint textured albedo unless transparent
                    if (isTransparent) baseColor.a = 0.85f;
                }
            }

            mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);

            if (normalPath != null)
            {
                var ntex = LoadTexture(normalPath, isNormal: true, linear: true);
                if (ntex != null)
                {
                    mat.SetTexture("_BumpMap", ntex);
                    mat.SetFloat("_BumpScale", 1f);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }

            if (metSmoothPath != null)
            {
                var msTex = LoadTexture(metSmoothPath, isNormal: false, linear: true);
                if (msTex != null)
                {
                    mat.SetTexture("_MetallicGlossMap", msTex);
                    mat.SetFloat("_Metallic", 1f);
                    mat.SetFloat("_Smoothness", 1f);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
            }
            else if (metallicPath != null || roughnessPath != null)
            {
                var packed = GetOrBuildMetallicGlossMap(metallicPath, roughnessPath, matData?.Metallic ?? 0f, matData?.Roughness ?? 0.65f);
                if (packed != null)
                {
                    mat.SetTexture("_MetallicGlossMap", packed);
                    mat.SetFloat("_Metallic", 1f);
                    mat.SetFloat("_Smoothness", 1f);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
            }
            else if (matLower != "pantalla" && matLower != "tv_screenoff" && !matLower.Contains("glass") && !matLower.Contains("mirror"))
            {
                mat.SetFloat("_Metallic", matData != null ? matData.Metallic : 0.05f);
                mat.SetFloat("_Smoothness", matData != null ? Mathf.Clamp01(1f - matData.Roughness) : 0.35f);
            }

            if (aoPath != null)
            {
                var aoTex = LoadTexture(aoPath, isNormal: false, linear: true);
                if (aoTex != null)
                {
                    mat.SetTexture("_OcclusionMap", aoTex);
                    mat.SetFloat("_OcclusionStrength", 0.8f);
                }
            }

            if (emissionPath != null)
            {
                var emTex = LoadTexture(emissionPath, isNormal: false, linear: false);
                if (emTex != null)
                {
                    mat.SetTexture("_EmissionMap", emTex);
                    mat.SetColor("_EmissionColor", Color.white * 1.35f);
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
            }

            if (isTransparent)
            {
                ConfigureTransparent(mat);
            }

            _materialCache[cacheKey] = mat;
            return mat;
        }

        private static void ConfigureTransparent(Material mat)
        {
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        private static string FilterBogusHint(string hint)
        {
            if (string.IsNullOrWhiteSpace(hint)) return null;
            if (hint.IndexOf("UV_Checker", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            if (hint == "." || hint == "..") return null;
            return hint;
        }

        private static string StripMaterialPrefix(string matName)
        {
            string s = (matName ?? "").Trim();
            if (s.StartsWith("MI_", StringComparison.OrdinalIgnoreCase)) s = s.Substring(3);
            else if (s.StartsWith("M_", StringComparison.OrdinalIgnoreCase)) s = s.Substring(2);
            else if (s.StartsWith("Mat_", StringComparison.OrdinalIgnoreCase)) s = s.Substring(4);

            // Strip Blender duplicate suffix like ".001", ".003"
            int dot = s.LastIndexOf('.');
            if (dot > 0 && dot == s.Length - 4 &&
                char.IsDigit(s[dot + 1]) && char.IsDigit(s[dot + 2]) && char.IsDigit(s[dot + 3]))
            {
                s = s.Substring(0, dot);
            }

            // Handle transparent suffix (e.g. Dishes_transparent -> Dishes, Dishes_Dirty_transparent -> Dishes_Dirty)
            if (s.EndsWith("_transparent", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(0, s.Length - "_transparent".Length);

            return s;
        }

        private static string FindTexture(Dictionary<string, string> index, string hint, string stem, string[] suffixes)
        {
            if (index.Count == 0) return null;

            // 1. Direct hint match (exact filename or stem match across jpg/jpeg/png)
            if (!string.IsNullOrWhiteSpace(hint))
            {
                string fileName = Path.GetFileName(hint.Replace('\\', '/'));
                string hintStem = Path.GetFileNameWithoutExtension(fileName);
                if (index.TryGetValue(fileName, out var exact)) return exact;
                if (index.TryGetValue(hintStem, out var byStem)) return byStem;

                // Handle BaseColor -> BaseColorOpacity variant (Dishpile.fbx!)
                if (hintStem.EndsWith("_BaseColor", StringComparison.OrdinalIgnoreCase))
                {
                    if (index.TryGetValue(hintStem + "Opacity", out var byOp)) return byOp;
                }

                // Handle 4K -> 2K / 1K texture downres renames (utensils-clutter!)
                if (hintStem.IndexOf("_4K", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string h2k = hintStem.Replace("_4K", "_2K").Replace("_4k", "_2K");
                    if (index.TryGetValue(h2k, out var by2k)) return by2k;
                    string h1k = hintStem.Replace("_4K", "_1K").Replace("_4k", "_1K");
                    if (index.TryGetValue(h1k, out var by1k)) return by1k;
                }
            }

            if (string.IsNullOrWhiteSpace(stem)) return null;

            // 2. Material stem + suffix matches (both plain and T_-prefixed)
            string[] prefixes = { "", "T_" };
            foreach (string pfx in prefixes)
            {
                foreach (string sfx in suffixes)
                {
                    string candidate = pfx + stem + sfx;
                    if (index.TryGetValue(candidate, out var found))
                        return found;
                }
            }

            // 3. Try trimmed stem for shared textures like disk_uk -> disk (T_disk_N, T_disk_R, T_disk_AO)
            int lastUs = stem.LastIndexOf('_');
            if (lastUs > 1)
            {
                string shorter = stem.Substring(0, lastUs);
                foreach (string pfx in prefixes)
                {
                    foreach (string sfx in suffixes)
                    {
                        if (string.IsNullOrEmpty(sfx)) continue;
                        if (index.TryGetValue(pfx + shorter + sfx, out var found))
                            return found;
                    }
                }
            }

            // 4. Case-insensitive fuzzy match ignoring spaces/underscores, plus pack-prefixed & Cabin/Cabine variants
            string normStem = NormalizeKey(stem);
            string stemNoShader = stem.EndsWith("_shader", StringComparison.OrdinalIgnoreCase)
                ? NormalizeKey(stem.Substring(0, stem.Length - 7))
                : normStem;

            foreach (var kv in index)
            {
                if (kv.Key.Contains(".")) continue;
                string normKey = NormalizeKey(kv.Key);
                foreach (string sfx in suffixes)
                {
                    string normSfx = NormalizeKey(sfx);
                    if (normKey == normStem + normSfx || normKey == "t" + normStem + normSfx)
                        return kv.Value;

                    if (normSfx.Length > 0 && normKey.EndsWith(normSfx, StringComparison.Ordinal))
                    {
                        string prefixPart = normKey.Substring(0, normKey.Length - normSfx.Length);
                        // Matches Kitchen_set_03_Material_01_BaseColor, Blazer_Blazer_shader_Diffuse, PacManCabin_Diffuse, BlenderCabine_Diffuse
                        if (prefixPart.EndsWith(normStem, StringComparison.Ordinal) ||
                            prefixPart == stemNoShader + "cabin" ||
                            prefixPart == stemNoShader + "cabine" ||
                            (stemNoShader.Length >= 4 && prefixPart == stemNoShader))
                            return kv.Value;
                    }
                }
            }

            return null;
        }

        private static string FindSingleAtlasChannel(Dictionary<string, string> index, string[] suffixes)
        {
            string match = null;
            var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in index)
            {
                if (kv.Key.Contains(".")) continue;
                if (!seenFiles.Add(kv.Value)) continue;
                foreach (string sfx in suffixes)
                {
                    if (kv.Key.EndsWith(sfx, StringComparison.OrdinalIgnoreCase))
                    {
                        if (match != null && !string.Equals(match, kv.Value, StringComparison.OrdinalIgnoreCase))
                            return null; // Multiple distinct texture sets in pack; don't guess blindly
                        match = kv.Value;
                        break;
                    }
                }
            }
            return match;
        }

        private static string FindSharedChannel(Dictionary<string, string> index, string stem, string[] suffixes)
        {
            // Only fall back to a pack-wide channel if there is uniquely one matching file in the pack
            return FindSingleAtlasChannel(index, suffixes);
        }

        private static string NormalizeKey(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var chars = new char[s.Length];
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsLetterOrDigit(c))
                    chars[n++] = char.ToLowerInvariant(c);
            }
            return new string(chars, 0, n);
        }

        private static Texture2D LoadTexture(string path, bool isNormal, bool linear)
        {
            string key = $"{path}|{(linear ? "L" : "S")}|{(isNormal ? "N" : "C")}";
            if (_textureCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: true, linear: linear);
                tex.name = Path.GetFileNameWithoutExtension(path);
                if (!ImageConversion.LoadImage(tex, bytes, markNonReadable: false))
                {
                    UnityEngine.Object.Destroy(tex);
                    return null;
                }

                int maxRes = PrefabLoaderPlugin.MaxTextureSize != null ? PrefabLoaderPlugin.MaxTextureSize.Value : 1024;
                if (maxRes >= 128 && (tex.width > maxRes || tex.height > maxRes))
                {
                    tex = DownscaleTexture(tex, maxRes, linear);
                }

                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = 4;
                tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);

                _textureCache[key] = tex;
                return tex;
            }
            catch (Exception ex)
            {
                PrefabLoaderPlugin.Log?.LogWarning($"[MaterialResolver] Failed to load texture '{path}': {ex.Message}");
                return null;
            }
        }

        private static Texture2D GetOrBuildMetallicGlossMap(string metallicPath, string roughnessPath, float fallbackMetal, float fallbackRough)
        {
            string key = $"METGLOSS|{metallicPath ?? ""}|{roughnessPath ?? ""}|{fallbackMetal:F2}|{fallbackRough:F2}";
            if (_textureCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            Texture2D mTex = metallicPath != null ? LoadTexture(metallicPath, isNormal: false, linear: true) : null;
            Texture2D rTex = roughnessPath != null ? LoadTexture(roughnessPath, isNormal: false, linear: true) : null;
            if (mTex == null && rTex == null) return null;

            int w = Mathf.Min(512, mTex != null ? mTex.width : rTex.width);
            int h = Mathf.Min(512, mTex != null ? mTex.height : rTex.height);
            var outTex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: true, linear: true);
            outTex.name = "PackedMetallicGloss";

            Color32[] mPx = mTex != null ? SamplePixels(mTex, w, h) : null;
            Color32[] rPx = rTex != null ? SamplePixels(rTex, w, h) : null;
            var dst = new Color32[w * h];

            byte fbM = (byte)Mathf.RoundToInt(Mathf.Clamp01(fallbackMetal) * 255f);
            byte fbS = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - fallbackRough) * 255f);

            for (int i = 0; i < dst.Length; i++)
            {
                byte m = mPx != null ? mPx[i].r : fbM;
                byte smooth = rPx != null ? (byte)(255 - rPx[i].r) : fbS;
                dst[i] = new Color32(m, 0, 0, smooth);
            }

            outTex.SetPixels32(dst);
            outTex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            _textureCache[key] = outTex;
            return outTex;
        }

        private static Color32[] SamplePixels(Texture2D src, int w, int h)
        {
            if (src.width == w && src.height == h)
            {
                try { return src.GetPixels32(); } catch { }
            }

            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var tmp = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            tmp.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tmp.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = tmp.GetPixels32();
            UnityEngine.Object.Destroy(tmp);
            return px;
        }

        private static Texture2D DownscaleTexture(Texture2D src, int maxSize, bool linear)
        {
            float scale = maxSize / (float)Mathf.Max(src.width, src.height);
            int nw = Mathf.Max(4, Mathf.RoundToInt(src.width * scale));
            int nh = Mathf.Max(4, Mathf.RoundToInt(src.height * scale));

            var rt = RenderTexture.GetTemporary(nw, nh, 0, RenderTextureFormat.ARGB32,
                linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;

            var resized = new Texture2D(nw, nh, TextureFormat.RGBA32, mipChain: true, linear: linear);
            resized.name = src.name;
            resized.ReadPixels(new Rect(0, 0, nw, nh), 0, 0);
            resized.Apply(updateMipmaps: true, makeNoLongerReadable: false);

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(src);
            return resized;
        }
    }
}
