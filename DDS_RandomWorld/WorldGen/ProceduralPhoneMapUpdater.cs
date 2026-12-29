using System;
using System.Collections.Generic;
using System.Reflection;
using DDS.Phone;
using UnityEngine;
using UnityEngine.UI;

namespace DDS_RandomWorld.WorldGen
{
    /// <summary>
    /// Captures a fresh top-down orthographic snapshot of the procedural town, updates PhoneMapUI
    /// bounds & POIs cleanly across multiple world visits (hiding instead of destroying unused POIs!),
    /// and injects a procedural 256x256 organic road mask into MapRoute for street-accurate GPS routing.
    /// </summary>
    public static class ProceduralPhoneMapUpdater
    {
        private static Texture2D _generatedMapTex;
        private static Sprite _generatedMapSprite;

        // Preserve original POI list per PhoneMapUI instance so visiting multiple worlds never loses POIs!
        private static int _cachedMapId = -1;
        private static readonly List<PhoneMapUI.Poi> _allOriginalPois = new List<PhoneMapUI.Poi>();

        public static void ClearCache()
        {
            _cachedMapId = -1;
            _allOriginalPois.Clear();
        }

        public static void UpdatePhoneMap(ProceduralTownLayout layout, Dictionary<string, Vector3> poiPositionsByLabel, List<Vector3> recyclingPositions)
        {
            PhoneMapUI map = UnityEngine.Object.FindFirstObjectByType<PhoneMapUI>(FindObjectsInactive.Include);
            if (map == null)
            {
                RandomWorldPlugin.Log?.LogWarning("[ProceduralMap] PhoneMapUI not found.");
                return;
            }

            try
            {
                float half = Mathf.Max(layout.TownHalfExtentX, layout.TownHalfExtentZ) + 165f;
                float minX = -half;
                float maxX = half;
                float minZ = -half;
                float maxZ = half;
                float size = maxX - minX;

                BindingFlags bf = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                Type t = typeof(PhoneMapUI);
                t.GetField("minX", bf)?.SetValue(map, minX);
                t.GetField("maxX", bf)?.SetValue(map, maxX);
                t.GetField("minZ", bf)?.SetValue(map, minZ);
                t.GetField("maxZ", bf)?.SetValue(map, maxZ);

                // 1. Inject procedural 256x256 organic GPS road mask into MapRoute
                InjectProceduralGpsGrid(layout, minX, minZ, size, resolution: 256);

                // 2. Restore original POI pool & update positions without destroying unused POIs
                var pois = t.GetField("pois", bf)?.GetValue(map) as List<PhoneMapUI.Poi>;
                if (pois != null)
                {
                    int mapId = map.GetInstanceID();
                    if (_cachedMapId != mapId)
                    {
                        _cachedMapId = mapId;
                        _allOriginalPois.Clear();
                        foreach (var p in pois)
                        {
                            if (p != null) _allOriginalPois.Add(p);
                        }
                    }

                    pois.Clear();
                    int recycleIdx = 0;
                    var usedLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    foreach (var p in _allOriginalPois)
                    {
                        if (p == null) continue;

                        if (p.kind == PhoneMapUI.Kind.Scrap)
                        {
                            if (recyclingPositions != null && recycleIdx < recyclingPositions.Count)
                            {
                                p.konum = recyclingPositions[recycleIdx++];
                                SetPoiVisible(p, true);
                                pois.Add(p);
                                continue;
                            }
                            SetPoiVisible(p, false);
                            continue;
                        }

                        if (!string.IsNullOrEmpty(p.label) &&
                            poiPositionsByLabel.TryGetValue(p.label, out Vector3 newPos) &&
                            usedLabels.Add(p.label))
                        {
                            p.konum = newPos;
                            SetPoiVisible(p, true);
                            pois.Add(p);
                            continue;
                        }

                        // Hide unplaced vanilla-only POIs (kept in _allOriginalPois for future visits!)
                        SetPoiVisible(p, false);
                    }
                }

                // 3. Render top-down map snapshot
                Texture2D tex = CaptureTopDownSnapshot(0f, 0f, half, 1024);
                if (tex != null)
                {
                    if (_generatedMapTex != null) UnityEngine.Object.Destroy(_generatedMapTex);
                    if (_generatedMapSprite != null) UnityEngine.Object.Destroy(_generatedMapSprite);
                    _generatedMapTex = tex;
                    _generatedMapSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);

                    RectTransform mapImage = t.GetField("mapImage", bf)?.GetValue(map) as RectTransform;
                    if (mapImage != null)
                    {
                        Image img = mapImage.GetComponent<Image>();
                        if (img != null) img.sprite = _generatedMapSprite;
                        RawImage raw = mapImage.GetComponent<RawImage>();
                        if (raw != null) raw.texture = _generatedMapTex;
                    }
                }

                RandomWorldPlugin.Log?.LogInfo($"[ProceduralMap] Updated PhoneMapUI bounds=[{minX:F0},{maxX:F0}], active POIs={pois?.Count ?? 0}, 256x256 GPS mask injected.");
            }
            catch (Exception ex)
            {
                RandomWorldPlugin.Log?.LogError($"[ProceduralMap] Failed updating PhoneMapUI: {ex}");
            }
        }

        private static void SetPoiVisible(PhoneMapUI.Poi p, bool visible)
        {
            if (p.marker != null) p.marker.gameObject.SetActive(visible);
            if (p.labelGo != null) p.labelGo.SetActive(visible);
        }

        private static void InjectProceduralGpsGrid(ProceduralTownLayout layout, float minX, float minZ, float size, int resolution)
        {
            try
            {
                int n = resolution;
                float cell = size / n;
                byte[] grid = new byte[n * n];
                ProceduralTerrainProfile profile = layout.TerrainProfile;

                float sidewalkExtra = layout.SidewalkWidth + 3.2f;

                for (int gz = 0; gz < n; gz++)
                {
                    float wz = minZ + (gz + 0.5f) * cell;
                    int rowOffset = gz * n;
                    for (int gx = 0; gx < n; gx++)
                    {
                        float wx = minX + (gx + 0.5f) * cell;
                        float rd = profile.DistanceToRoad(wx, wz);
                        if (rd <= 1.1f)
                        {
                            grid[rowOffset + gx] = 1; // Road
                        }
                        else if (rd <= sidewalkExtra)
                        {
                            grid[rowOffset + gx] = 2; // Sidewalk / driveway entry
                        }
                        else
                        {
                            grid[rowOffset + gx] = 0; // Block interior / off-road
                        }
                    }
                }

                Type mr = typeof(MapRoute);
                BindingFlags sbf = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

                mr.GetField("_gn", sbf)?.SetValue(null, n);
                mr.GetField("_gMinX", sbf)?.SetValue(null, minX);
                mr.GetField("_gMinZ", sbf)?.SetValue(null, minZ);
                mr.GetField("_gCell", sbf)?.SetValue(null, cell);
                mr.GetField("_grid", sbf)?.SetValue(null, grid);
                mr.GetField("_gG", sbf)?.SetValue(null, new float[n * n]);
                mr.GetField("_gPrev", sbf)?.SetValue(null, new int[n * n]);
                mr.GetField("_gStamp", sbf)?.SetValue(null, new int[n * n]);
                mr.GetField("_heapI", sbf)?.SetValue(null, new int[n * n * 2]);
                mr.GetField("_heapF", sbf)?.SetValue(null, new float[n * n * 2]);
                mr.GetField("_lastS", sbf)?.SetValue(null, -1);
                mr.GetField("_lastT", sbf)?.SetValue(null, -1);
                mr.GetField("_agHucre", sbf)?.SetValue(null, null);
                mr.GetField("_agKaynak", sbf)?.SetValue(null, null);

                var lastPath = mr.GetField("_lastPath", sbf)?.GetValue(null) as List<Vector3>;
                lastPath?.Clear();
            }
            catch (Exception ex)
            {
                RandomWorldPlugin.Log?.LogError($"[ProceduralMap] Failed injecting GPS road mask: {ex}");
            }
        }

        private static Texture2D CaptureTopDownSnapshot(float centerX, float centerZ, float orthoSize, int resolution)
        {
            GameObject camGo = new GameObject("DDS_RW_MapSnapshotCam");
            RenderTexture rt = new RenderTexture(resolution, resolution, 24, RenderTextureFormat.ARGB32);
            try
            {
                Camera cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = orthoSize;
                cam.aspect = 1f;
                cam.nearClipPlane = 1f;
                cam.farClipPlane = 650f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.14f, 0.31f, 0.38f, 1f);
                cam.useOcclusionCulling = false;
                cam.transform.position = new Vector3(centerX, 280f, centerZ);
                cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                cam.targetTexture = rt;

                bool prevFog = RenderSettings.fog;
                RenderSettings.fog = false;
                cam.Render();
                RenderSettings.fog = prevFog;

                RenderTexture prevActive = RenderTexture.active;
                RenderTexture.active = rt;

                Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
                tex.Apply();

                RenderTexture.active = prevActive;
                cam.targetTexture = null;
                return tex;
            }
            finally
            {
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                UnityEngine.Object.Destroy(camGo);
            }
        }
    }
}
