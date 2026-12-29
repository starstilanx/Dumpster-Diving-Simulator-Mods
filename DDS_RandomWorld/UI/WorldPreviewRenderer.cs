using System;
using DDS_RandomWorld.Core;
using DDS_RandomWorld.WorldGen;
using UnityEngine;

namespace DDS_RandomWorld.UI
{
    public enum PreviewViewMode
    {
        Satellite = 0,
        Districts = 1,
        Topographic = 2
    }

    public enum PreviewGenStage
    {
        LandscapeOnly = 1,
        LandscapeAndRoads = 2,
        CompleteWithStructures = 3
    }

    /// <summary>
    /// Fast, crisp 2D cartographic & architectural preview renderer for ProceduralTownLayout.
    /// Renders shaded-relief terrain, bathymetric coastline, forests, organic roads,
    /// district zones, and rotated building footprints directly onto a Texture2D for the Tablet UI.
    /// </summary>
    public static class WorldPreviewRenderer
    {
        public const int Resolution = 384;

        private static readonly Vector3 SunDir = new Vector3(-0.62f, 0.72f, 0.31f).normalized;

        /// <summary>
        /// Maps a world (wx, wz) coordinate to normalized [0..1, 0..1] preview UV coordinates.
        /// </summary>
        public static Vector2 WorldToPreviewUv(ProceduralTownLayout layout, float wx, float wz)
        {
            float half = GetPreviewHalfExtent(layout);
            float u = Mathf.Clamp01((wx + half) / (half * 2f));
            float v = Mathf.Clamp01((wz + half) / (half * 2f));
            return new Vector2(u, v);
        }

        public static float GetPreviewHalfExtent(ProceduralTownLayout layout)
        {
            if (layout?.TerrainProfile == null) return 720f;
            return Mathf.Clamp(layout.TerrainProfile.WorldExtent * 0.94f, 640f, 760f);
        }

        /// <summary>
        /// Renders the specified generation stage and view mode into a reusable Texture2D.
        /// </summary>
        public static Texture2D RenderPreview(
            ProceduralTownLayout layout,
            PreviewViewMode mode,
            PreviewGenStage stage,
            Texture2D targetTex = null)
        {
            if (targetTex == null || targetTex.width != Resolution || targetTex.height != Resolution)
            {
                if (targetTex != null) UnityEngine.Object.Destroy(targetTex);
                targetTex = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, mipChain: false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
            }

            if (layout == null || layout.TerrainProfile == null)
            {
                RenderVanillaPreview(targetTex);
                return targetTex;
            }

            Color32[] pixels = new Color32[Resolution * Resolution];
            ProceduralTerrainProfile profile = layout.TerrainProfile;
            WorldBiome biome = layout.ResolvedBiome;
            float half = GetPreviewHalfExtent(layout);
            float span = half * 2f;
            float invRes = 1f / (Resolution - 1);
            float pixelMeters = span * invRes;

            bool showRoads = stage >= PreviewGenStage.LandscapeAndRoads;
            bool showStructures = stage >= PreviewGenStage.CompleteWithStructures;

            // 1. Render Terrain, Coastline, Hillshading, Forest Canopy, Zones & Road Asphalt
            for (int py = 0; py < Resolution; py++)
            {
                float wz = -half + (py * invRes) * span;
                int row = py * Resolution;

                for (int px = 0; px < Resolution; px++)
                {
                    float wx = -half + (px * invRes) * span;
                    float h = profile.SampleHeight(wx, wz);
                    Color c;

                    if (h <= 0.0f)
                    {
                        c = EvaluateOceanColor(h, mode);
                    }
                    else
                    {
                        Vector3 n = profile.SampleNormal(wx, wz, 5.5f);
                        float shade = Mathf.Clamp(Vector3.Dot(n, SunDir) * 0.65f + 0.50f, 0.42f, 1.22f);
                        float slope = Mathf.Sqrt(n.x * n.x + n.z * n.z);

                        byte zone = profile.SampleZoneMask(wx, wz);
                        float roadDist = profile.DistanceToRoad(wx, wz);

                        if (mode == PreviewViewMode.Topographic)
                        {
                            c = EvaluateTopoColor(h, shade);
                            // Crisp contour lines every 4m
                            float mod = Mathf.Abs((h % 4f));
                            if (mod < 0.28f || mod > 3.72f)
                                c = Color.Lerp(c, new Color(0.10f, 0.14f, 0.18f), 0.42f);
                            if (showRoads && roadDist <= 1.2f)
                                c = Color.Lerp(c, new Color(0.95f, 0.85f, 0.45f), 0.65f);
                        }
                        else if (mode == PreviewViewMode.Districts)
                        {
                            c = EvaluateDistrictBaseColor(h, shade, zone, showStructures);
                            if (showRoads && roadDist <= 1.2f)
                                c = new Color(0.16f, 0.19f, 0.24f);
                            else if (showRoads && roadDist <= 4.0f)
                                c = new Color(0.32f, 0.36f, 0.42f);
                        }
                        else // Satellite
                        {
                            c = EvaluateSatelliteLandColor(wx, wz, h, slope, shade, biome, zone, profile, showStructures);
                            if (showRoads)
                            {
                                if (roadDist <= 0.9f)
                                {
                                    c = new Color(0.20f, 0.22f, 0.25f) * Mathf.Clamp(shade, 0.82f, 1.08f);
                                }
                                else if (roadDist <= 3.8f)
                                {
                                    c = new Color(0.58f, 0.57f, 0.54f) * Mathf.Clamp(shade, 0.82f, 1.08f);
                                }
                            }
                        }
                    }

                    // Subtle vignette border
                    pixels[row + px] = (Color32)c;
                }
            }

            // 2. Crisp Vector Overlay: Boulevards & Centerlines (Stage 2+)
            if (showRoads)
            {
                Color32 blvdCol = mode == PreviewViewMode.Topographic
                    ? new Color32(248, 214, 92, 255)
                    : new Color32(236, 198, 72, 255);
                Color32 streetCol = mode == PreviewViewMode.Districts
                    ? new Color32(52, 60, 74, 255)
                    : new Color32(62, 66, 74, 255);

                foreach (var seg in layout.Roads)
                {
                    Vector2 p0 = WorldToPixel(seg.Start.x, seg.Start.y, half, span);
                    Vector2 p1 = WorldToPixel(seg.End.x, seg.End.y, half, span);
                    int rPx = seg.Class == RoadClass.Boulevard ? 2 : 1;
                    DrawLine(pixels, p0, p1, rPx, streetCol);
                    if (seg.Class == RoadClass.Boulevard)
                        DrawLine(pixels, p0, p1, 0, blvdCol);
                }
            }

            // 3. Crisp Vector Overlay: Planned Structures, Parks, Landmarks & Spawn (Stage 3)
            if (showStructures)
            {
                var rng = new System.Random(layout.Seed ^ 0x2291F);
                foreach (var s in layout.PlannedStructures)
                {
                    if (s.IsPark)
                    {
                        DrawParkCluster(pixels, s, half, span, pixelMeters, rng);
                        continue;
                    }

                    Color roofCol = GetStructureRoofColor(s, mode);
                    DrawRotatedFootprint(pixels, s.Center.x, s.Center.z, s.Footprint.x, s.Footprint.y, s.FacingYaw, half, span, pixelMeters, roofCol, s.IsLandmark);
                }

                // Draw glowing player spawn diamond
                Vector2 sp = WorldToPixel(layout.PlayerSpawnPos.x, layout.PlayerSpawnPos.z, half, span);
                DrawFilledCircle(pixels, sp, 5, new Color32(12, 20, 32, 255));
                DrawFilledCircle(pixels, sp, 3, new Color32(56, 224, 196, 255));
            }

            targetTex.SetPixels32(pixels);
            targetTex.Apply();
            return targetTex;
        }

        /// <summary>
        /// Renders a stylized preview card for Vanilla Island (Original AnaSahne) when selected in Saved Worlds.
        /// </summary>
        private static void RenderVanillaPreview(Texture2D targetTex)
        {
            Color32[] pixels = new Color32[Resolution * Resolution];
            float inv = 1f / (Resolution - 1);

            for (int py = 0; py < Resolution; py++)
            {
                float ny = py * inv;
                float wz = (ny - 0.5f) * 1450f;
                int row = py * Resolution;
                for (int px = 0; px < Resolution; px++)
                {
                    float nx = px * inv;
                    float wx = (nx - 0.5f) * 1450f;

                    float r = Mathf.Sqrt(wx * wx + wz * wz);
                    float ang = Mathf.Atan2(wz, wx);
                    float coast = 540f + Mathf.Cos(ang * 2f - 0.6f) * 75f + Mathf.Sin(ang * 3f + 0.4f) * 45f;
                    float m = coast - r;

                    Color c;
                    if (m <= 0f)
                    {
                        c = EvaluateOceanColor(Mathf.Clamp(m * 0.08f, -12f, 0f), PreviewViewMode.Satellite);
                    }
                    else
                    {
                        float n1 = Mathf.PerlinNoise(nx * 5.2f + 1.3f, ny * 5.2f + 2.7f);
                        float h = Mathf.Clamp01(m / 110f) * (6f + n1 * 26f);
                        if (m < 24f) c = new Color(0.82f, 0.76f, 0.58f);
                        else c = Color.Lerp(new Color(0.24f, 0.46f, 0.25f), new Color(0.18f, 0.34f, 0.21f), n1);

                        // Approximate vanilla central grid footprint
                        if (wx > -140f && wx < 310f && wz > -140f && wz < 240f)
                        {
                            c = Color.Lerp(c, new Color(0.42f, 0.45f, 0.42f), 0.55f);
                            bool onGrid = (Mathf.Abs((wx + 20f) % 85f) < 7f) || (Mathf.Abs((wz + 10f) % 85f) < 7f);
                            if (onGrid) c = new Color(0.22f, 0.24f, 0.27f);
                        }
                        if (h > 24f) c = Color.Lerp(c, new Color(0.45f, 0.46f, 0.44f), 0.35f);
                    }

                    pixels[row + px] = (Color32)c;
                }
            }

            // Harbor pier accent on west side
            DrawLine(pixels, new Vector2(Resolution * 0.14f, Resolution * 0.59f), new Vector2(Resolution * 0.24f, Resolution * 0.59f), 2, new Color32(165, 148, 118, 255));
            targetTex.SetPixels32(pixels);
            targetTex.Apply();
        }

        private static Color EvaluateOceanColor(float h, PreviewViewMode mode)
        {
            float depth = Mathf.Clamp01(-h / 11.5f);
            if (mode == PreviewViewMode.Topographic)
            {
                return Color.Lerp(new Color(0.18f, 0.38f, 0.48f), new Color(0.06f, 0.14f, 0.22f), depth);
            }
            if (h > -0.55f)
            {
                // Crisp coastal surf/foam highlight
                return Color.Lerp(new Color(0.76f, 0.89f, 0.90f), new Color(0.20f, 0.58f, 0.64f), Mathf.Clamp01(-h / 0.55f));
            }
            if (depth < 0.35f)
            {
                return Color.Lerp(new Color(0.18f, 0.54f, 0.60f), new Color(0.10f, 0.34f, 0.46f), depth / 0.35f);
            }
            return Color.Lerp(new Color(0.10f, 0.34f, 0.46f), new Color(0.05f, 0.16f, 0.26f), (depth - 0.35f) / 0.65f);
        }

        private static Color EvaluateTopoColor(float h, float shade)
        {
            Color c;
            if (h < 2f) c = new Color(0.74f, 0.78f, 0.56f);
            else if (h < 10f) c = Color.Lerp(new Color(0.36f, 0.64f, 0.36f), new Color(0.56f, 0.72f, 0.38f), (h - 2f) / 8f);
            else if (h < 22f) c = Color.Lerp(new Color(0.56f, 0.72f, 0.38f), new Color(0.78f, 0.66f, 0.38f), (h - 10f) / 12f);
            else if (h < 36f) c = Color.Lerp(new Color(0.78f, 0.66f, 0.38f), new Color(0.62f, 0.46f, 0.36f), (h - 22f) / 14f);
            else c = Color.Lerp(new Color(0.62f, 0.46f, 0.36f), new Color(0.88f, 0.89f, 0.91f), Mathf.Clamp01((h - 36f) / 18f));
            return c * shade;
        }

        private static Color EvaluateDistrictBaseColor(float h, float shade, byte zone, bool showZones)
        {
            Color baseLand = h < 1.8f
                ? new Color(0.76f, 0.72f, 0.58f)
                : new Color(0.24f, 0.32f, 0.28f) * Mathf.Clamp(shade, 0.75f, 1.15f);

            if (!showZones || zone == 0) return baseLand;

            return zone switch
            {
                1 => new Color(0.86f, 0.64f, 0.22f) * 0.78f, // Commercial (amber)
                2 => new Color(0.30f, 0.58f, 0.88f) * 0.80f, // Civic (blue)
                3 => new Color(0.82f, 0.42f, 0.24f) * 0.78f, // Industrial (rust-orange)
                4 => new Color(0.26f, 0.68f, 0.48f) * 0.76f, // Residential (emerald)
                5 => new Color(0.28f, 0.82f, 0.40f) * 0.82f, // Park (vibrant green)
                _ => baseLand
            };
        }

        private static Color EvaluateSatelliteLandColor(
            float wx, float wz, float h, float slope, float shade,
            WorldBiome biome, byte zone, ProceduralTerrainProfile profile, bool showTownPads)
        {
            if (showTownPads && zone != 0)
            {
                Color pad = zone switch
                {
                    1 => new Color(0.46f, 0.47f, 0.46f), // Commercial paved lot
                    2 => new Color(0.42f, 0.50f, 0.43f), // Civic lawn + plaza
                    3 => new Color(0.42f, 0.39f, 0.36f), // Industrial gravel yard
                    4 => new Color(0.32f, 0.52f, 0.30f), // Residential green yards
                    5 => new Color(0.24f, 0.58f, 0.26f), // Park lawn
                    _ => new Color(0.34f, 0.50f, 0.30f)
                };
                return pad * Mathf.Clamp(shade, 0.78f, 1.12f);
            }

            // Shoreline sand & beaches
            if (h < 0.75f) return new Color(0.68f, 0.62f, 0.46f) * shade;
            if (h < 2.3f && slope < 0.38f)
            {
                float t = (h - 0.75f) / 1.55f;
                return Color.Lerp(new Color(0.85f, 0.79f, 0.59f), new Color(0.44f, 0.56f, 0.34f), t * 0.55f) * shade;
            }

            // Rocky cliff faces & alpine ridges
            if (slope > 0.40f || h > 34f)
            {
                Color rock = biome == WorldBiome.CanyonMesa
                    ? new Color(0.66f, 0.42f, 0.28f)
                    : new Color(0.48f, 0.49f, 0.47f);
                if (h > 44f && biome == WorldBiome.HighlandValley)
                    rock = Color.Lerp(rock, new Color(0.80f, 0.83f, 0.86f), Mathf.Clamp01((h - 44f) / 12f));
                return rock * shade;
            }

            float moist = profile.SampleMoisture(wx, wz);

            Color ground;
            if (biome == WorldBiome.CanyonMesa)
            {
                ground = Color.Lerp(new Color(0.74f, 0.56f, 0.36f), new Color(0.50f, 0.48f, 0.30f), moist * 0.75f);
            }
            else if (biome == WorldBiome.HighlandValley)
            {
                ground = Color.Lerp(new Color(0.28f, 0.46f, 0.24f), new Color(0.15f, 0.31f, 0.17f), moist);
            }
            else
            {
                ground = Color.Lerp(new Color(0.36f, 0.54f, 0.28f), new Color(0.19f, 0.38f, 0.20f), moist);
            }

            // Forest canopy micro-speckling on wooded hillsides for rich satellite texture
            if (moist > 0.43f && slope < 0.44f && h > 2.4f)
            {
                float canopy = Mathf.PerlinNoise(wx * 0.13f, wz * 0.13f);
                if (canopy > 0.52f)
                {
                    Color pine = biome == WorldBiome.CanyonMesa
                        ? new Color(0.26f, 0.38f, 0.22f)
                        : new Color(0.12f, 0.27f, 0.14f);
                    ground = Color.Lerp(ground, pine, Mathf.Clamp01((canopy - 0.52f) * 2.1f));
                }
            }

            return ground * shade;
        }

        private static Color GetStructureRoofColor(PlannedStructure s, PreviewViewMode mode)
        {
            if (mode == PreviewViewMode.Districts)
            {
                return s.Category switch
                {
                    DistrictKind.Commercial => new Color(0.98f, 0.78f, 0.26f),
                    DistrictKind.Civic => new Color(0.42f, 0.76f, 1.00f),
                    DistrictKind.Industrial => new Color(0.96f, 0.52f, 0.28f),
                    DistrictKind.Residential => new Color(0.38f, 0.88f, 0.62f),
                    _ => new Color(0.36f, 0.90f, 0.48f)
                };
            }

            return s.Category switch
            {
                DistrictKind.Commercial => new Color(0.76f, 0.68f, 0.56f),
                DistrictKind.Civic => new Color(0.72f, 0.78f, 0.84f),
                DistrictKind.Industrial => new Color(0.58f, 0.54f, 0.52f),
                DistrictKind.Residential => new Color(0.74f, 0.46f, 0.36f),
                _ => new Color(0.30f, 0.68f, 0.34f)
            };
        }

        private static void DrawParkCluster(Color32[] pixels, PlannedStructure park, float half, float span, float pixelMeters, System.Random rng)
        {
            Vector2 c = WorldToPixel(park.Center.x, park.Center.z, half, span);
            float radX = (park.Footprint.x * 0.42f) / pixelMeters;
            float radZ = (park.Footprint.y * 0.42f) / pixelMeters;
            int blobs = park.ScenePath == "CaddeParki" ? 12 : 7;

            for (int i = 0; i < blobs; i++)
            {
                float ox = (float)(rng.NextDouble() * 2.0 - 1.0) * radX;
                float oy = (float)(rng.NextDouble() * 2.0 - 1.0) * radZ;
                int r = rng.Next(2, 4);
                Color32 col = i % 2 == 0 ? new Color32(34, 118, 52, 255) : new Color32(48, 146, 66, 255);
                DrawFilledCircle(pixels, new Vector2(c.x + ox, c.y + oy), r, col);
            }
        }

        private static void DrawRotatedFootprint(
            Color32[] pixels, float wx, float wz, float wMeters, float dMeters, float yawDeg,
            float half, float span, float pixelMeters, Color roofColor, bool drawHighlight)
        {
            Vector2 centerPx = WorldToPixel(wx, wz, half, span);
            float hw = Mathf.Max(1.6f, (wMeters * 0.45f) / pixelMeters);
            float hd = Mathf.Max(1.6f, (dMeters * 0.45f) / pixelMeters);
            float maxR = Mathf.Sqrt(hw * hw + hd * hd) + 2f;

            float rad = -yawDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);

            int minX = Mathf.Max(0, Mathf.FloorToInt(centerPx.x - maxR));
            int maxX = Mathf.Min(Resolution - 1, Mathf.CeilToInt(centerPx.x + maxR + 2f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(centerPx.y - maxR - 2f));
            int maxY = Mathf.Min(Resolution - 1, Mathf.CeilToInt(centerPx.y + maxR));

            Color32 shadowCol = new Color32(16, 22, 28, 255);
            Color32 roof32 = (Color32)roofColor;
            Color32 edge32 = (Color32)(roofColor * 0.70f);

            // Soft drop shadow offset (+1.5px, -1.5px)
            for (int py = minY; py <= maxY; py++)
            {
                int row = py * Resolution;
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = (px - 1.5f) - centerPx.x;
                    float dy = (py + 1.5f) - centerPx.y;
                    float lx = dx * cos - dy * sin;
                    float ly = dx * sin + dy * cos;
                    if (Mathf.Abs(lx) <= hw && Mathf.Abs(ly) <= hd)
                    {
                        Color32 bg = pixels[row + px];
                        pixels[row + px] = new Color32(
                            (byte)((bg.r * 55 + shadowCol.r * 45) / 100),
                            (byte)((bg.g * 55 + shadowCol.g * 45) / 100),
                            (byte)((bg.b * 55 + shadowCol.b * 45) / 100), 255);
                    }
                }
            }

            // Building roof with crisp perimeter rim
            for (int py = minY; py <= maxY; py++)
            {
                int row = py * Resolution;
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = px - centerPx.x;
                    float dy = py - centerPx.y;
                    float lx = dx * cos - dy * sin;
                    float ly = dx * sin + dy * cos;
                    if (Mathf.Abs(lx) <= hw && Mathf.Abs(ly) <= hd)
                    {
                        bool rim = Mathf.Abs(lx) > hw - 1.0f || Mathf.Abs(ly) > hd - 1.0f;
                        pixels[row + px] = rim ? edge32 : roof32;
                    }
                }
            }

            if (drawHighlight)
            {
                DrawFilledCircle(pixels, centerPx, 2, new Color32(255, 250, 232, 255));
            }
        }

        private static Vector2 WorldToPixel(float wx, float wz, float half, float span)
        {
            float px = ((wx + half) / span) * (Resolution - 1);
            float py = ((wz + half) / span) * (Resolution - 1);
            return new Vector2(px, py);
        }

        private static void DrawLine(Color32[] pixels, Vector2 a, Vector2 b, int radius, Color32 col)
        {
            float dist = Vector2.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dist * 1.5f));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int cx = Mathf.RoundToInt(Mathf.Lerp(a.x, b.x, t));
                int cy = Mathf.RoundToInt(Mathf.Lerp(a.y, b.y, t));
                for (int dy = -radius; dy <= radius; dy++)
                {
                    int py = cy + dy;
                    if (py < 0 || py >= Resolution) continue;
                    int row = py * Resolution;
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        int px = cx + dx;
                        if (px < 0 || px >= Resolution) continue;
                        pixels[row + px] = col;
                    }
                }
            }
        }

        private static void DrawFilledCircle(Color32[] pixels, Vector2 center, int radius, Color32 col)
        {
            int cx = Mathf.RoundToInt(center.x);
            int cy = Mathf.RoundToInt(center.y);
            int r2 = radius * radius;
            for (int dy = -radius; dy <= radius; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= Resolution) continue;
                int row = py * Resolution;
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    int px = cx + dx;
                    if (px < 0 || px >= Resolution) continue;
                    pixels[row + px] = col;
                }
            }
        }
    }
}
