using System;
using System.Collections.Generic;
using DDS_RandomWorld.Core;
using UnityEngine;

namespace DDS_RandomWorld.WorldGen
{
    /// <summary>
    /// Sculpting, slope-aware biome texture-splatting, moisture-clustered forest population,
    /// and terrain-conforming procedural road/crosswalk/curb mesh generation.
    /// </summary>
    public static class ProceduralTerrainBuilder
    {
        private const string ProceduralGeoRootName = "DDS_RandomWorld_RoadGeo";

        public static void BuildTerrainAndRoads(ProceduralTownLayout layout)
        {
            Terrain ter = Terrain.activeTerrain;
            if (ter == null || ter.terrainData == null)
            {
                RandomWorldPlugin.Log?.LogWarning("[ProceduralTerrain] No active Terrain found.");
                return;
            }

            TerrainData td = ter.terrainData;
            Vector3 terPos = ter.transform.position;
            Vector3 terSize = td.size;
            ProceduralTerrainProfile profile = layout.TerrainProfile;

            // 1. Heightmap directly from shared ProceduralTerrainProfile (1:1 with Tablet preview!)
            int hRes = td.heightmapResolution;
            float[,] heights = new float[hRes, hRes];
            float invH = 1f / (hRes - 1);
            float invSizeY = 1f / terSize.y;

            for (int hz = 0; hz < hRes; hz++)
            {
                float worldZ = terPos.z + (hz * invH) * terSize.z;
                for (int hx = 0; hx < hRes; hx++)
                {
                    float worldX = terPos.x + (hx * invH) * terSize.x;
                    float worldY = profile.SampleHeight(worldX, worldZ);
                    heights[hz, hx] = Mathf.Clamp01((worldY - terPos.y) * invSizeY);
                }
            }

            td.SetHeights(0, 0, heights);

            // 2. Slope-aware & district-aware multi-layer alphamap splatting
            PaintAlphamap(td, heights, hRes, terPos, terSize, layout);

            // 3. Clear grass/fern details inside town roads & active building pads
            ClearTownDetails(td, terPos, terSize, layout);

            // 4. Moisture-clustered realistic forest groves outside town
            var rng = new System.Random(layout.Seed ^ 0x71E3A5);
            PopulateTrees(td, terPos, terSize, layout, rng);

            // 5. Terrain-conforming custom road, lane marking, crosswalk, and sidewalk curb meshes
            BuildRoadAndSidewalkGeometry(layout, ter, td);

            ter.Flush();
            RandomWorldPlugin.Log?.LogInfo($"[ProceduralTerrain] Built realistic terrain ({hRes}x{hRes}, biome={layout.ResolvedBiome}) and terrain-conforming road meshes for seed {layout.Seed}.");
        }

        private static void PaintAlphamap(TerrainData td, float[,] heights, int hRes, Vector3 terPos, Vector3 terSize, ProceduralTownLayout layout)
        {
            int layers = td.alphamapLayers;
            if (layers <= 0) return;

            int brokenIdx = FindLayerIndex(td, "AS_Broken_Asphalt", "Broken", 0, layers);
            int rock2Idx = FindLayerIndex(td, "AS_Rocks_Ground_02", "Rock", Mathf.Min(1, layers - 1), layers);
            int grass1Idx = FindLayerIndex(td, "AS_Grass_01", "Grass", Mathf.Min(2, layers - 1), layers);
            int grass2Idx = FindLayerIndex(td, "AS_Grass_02", "Grass", Mathf.Min(3, layers - 1), layers);
            int grass3Idx = FindLayerIndex(td, "AS_Grass_03", "Grass", Mathf.Min(4, layers - 1), layers);
            int groundIdx = FindLayerIndex(td, "AS_Ground", "Ground", Mathf.Min(5, layers - 1), layers);
            int roadIdx = FindLayerIndex(td, "AS_Road", "Road", Mathf.Min(6, layers - 1), layers);
            int rock1Idx = FindLayerIndex(td, "AS_Rocks_Ground_01", "Rock", Mathf.Min(7, layers - 1), layers);
            int sandIdx = FindLayerIndex(td, "AnaSahne_Kum", "Kum", Mathf.Min(8, layers - 1), layers);
            int wetSandIdx = FindLayerIndex(td, "AnaSahne_IslakKum", "Islak", Mathf.Min(9, layers - 1), layers);
            int sandToneIdx = FindLayerIndex(td, "AnaSahne_KumTon", "KumTon", Mathf.Min(10, layers - 1), layers);

            ProceduralTerrainProfile profile = layout.TerrainProfile;
            WorldBiome biome = layout.ResolvedBiome;

            int aRes = td.alphamapResolution;
            float invARes = 1f / (aRes - 1);
            int hMax = hRes - 1;
            float hStepMeters = terSize.x / hMax;

            const int stripHeight = 256;
            float[,,] strip = new float[stripHeight, aRes, layers];

            for (int yStart = 0; yStart < aRes; yStart += stripHeight)
            {
                int rows = Mathf.Min(stripHeight, aRes - yStart);
                if (rows != strip.GetLength(0))
                    strip = new float[rows, aRes, layers];
                else
                    Array.Clear(strip, 0, strip.Length);

                for (int r = 0; r < rows; r++)
                {
                    int az = yStart + r;
                    float nz = az * invARes;
                    float worldZ = terPos.z + nz * terSize.z;
                    int hz = Mathf.Clamp((int)(nz * hMax), 1, hMax - 1);

                    for (int ax = 0; ax < aRes; ax++)
                    {
                        float nx = ax * invARes;
                        float worldX = terPos.x + nx * terSize.x;
                        int hx = Mathf.Clamp((int)(nx * hMax), 1, hMax - 1);

                        float worldY = heights[hz, hx] * terSize.y + terPos.y;

                        // Slope from heightmap neighbors
                        float dhx = (heights[hz, hx + 1] - heights[hz, hx - 1]) * terSize.y / (2f * hStepMeters);
                        float dhz = (heights[hz + 1, hx] - heights[hz - 1, hx]) * terSize.y / (2f * hStepMeters);
                        float slope = Mathf.Sqrt(dhx * dhx + dhz * dhz);

                        float roadDist = profile.DistanceToRoad(worldX, worldZ);
                        byte zone = profile.SampleZoneMask(worldX, worldZ);

                        if (roadDist <= 0.65f)
                        {
                            strip[r, ax, roadIdx] = 1f;
                            continue;
                        }
                        if (roadDist <= 3.8f)
                        {
                            strip[r, ax, groundIdx] = 0.65f;
                            strip[r, ax, roadIdx] = 0.35f;
                            continue;
                        }

                        // Town district ground pads (commercial aprons, industrial gravel/broken asphalt, lush parks)
                        if (zone == 3) // Industrial
                        {
                            float grit = Mathf.PerlinNoise(worldX * 0.045f, worldZ * 0.045f);
                            strip[r, ax, brokenIdx] = 0.55f * grit + 0.25f;
                            strip[r, ax, groundIdx] = 1f - strip[r, ax, brokenIdx];
                            continue;
                        }
                        if (zone == 1) // Commercial
                        {
                            float pave = Mathf.PerlinNoise(worldX * 0.04f, worldZ * 0.04f);
                            strip[r, ax, groundIdx] = 0.55f;
                            strip[r, ax, brokenIdx] = 0.25f * pave;
                            strip[r, ax, grass1Idx] = 1f - strip[r, ax, groundIdx] - strip[r, ax, brokenIdx];
                            continue;
                        }
                        if (zone == 2) // Civic
                        {
                            strip[r, ax, groundIdx] = 0.38f;
                            strip[r, ax, grass1Idx] = 0.42f;
                            strip[r, ax, grass2Idx] = 0.20f;
                            continue;
                        }
                        if (zone == 5) // Park
                        {
                            float pVar = Mathf.PerlinNoise(worldX * 0.05f, worldZ * 0.05f);
                            strip[r, ax, grass1Idx] = 0.45f + 0.25f * pVar;
                            strip[r, ax, grass3Idx] = 1f - strip[r, ax, grass1Idx];
                            continue;
                        }
                        if (zone == 4) // Residential yards
                        {
                            float yVar = Mathf.PerlinNoise(worldX * 0.04f, worldZ * 0.04f);
                            strip[r, ax, grass1Idx] = 0.52f * yVar + 0.22f;
                            strip[r, ax, grass2Idx] = 0.22f;
                            strip[r, ax, groundIdx] = Mathf.Max(0f, 1f - strip[r, ax, grass1Idx] - 0.22f);
                            continue;
                        }

                        // Natural wilderness: shoreline -> wet sand -> dry beach -> biome grass/mesa -> rocky cliffs
                        if (worldY < 0.7f)
                        {
                            strip[r, ax, wetSandIdx] = 0.8f;
                            strip[r, ax, sandIdx] = 0.2f;
                        }
                        else if (worldY < 2.4f && slope < 0.38f)
                        {
                            float t = Mathf.Clamp01((worldY - 0.7f) / 1.7f);
                            strip[r, ax, sandIdx] = 1f - t * 0.6f;
                            strip[r, ax, sandToneIdx] = t * 0.35f;
                            strip[r, ax, grass2Idx] = t * 0.25f;
                        }
                        else if (slope > 0.42f || worldY > 34f)
                        {
                            // Exposed cliff faces & alpine ridges
                            float rockW = Mathf.Clamp01((slope - 0.30f) * 2.2f + Mathf.Max(0f, (worldY - 30f) / 22f));
                            strip[r, ax, rock1Idx] = rockW * 0.6f;
                            strip[r, ax, rock2Idx] = rockW * 0.4f;
                            float rem = 1f - rockW;
                            if (rem > 0f)
                            {
                                strip[r, ax, biome == WorldBiome.CanyonMesa ? sandToneIdx : grass2Idx] += rem;
                            }
                        }
                        else if (biome == WorldBiome.CanyonMesa)
                        {
                            float m = profile.SampleMoisture(worldX, worldZ);
                            strip[r, ax, sandToneIdx] = 0.48f;
                            strip[r, ax, rock2Idx] = 0.28f;
                            strip[r, ax, grass2Idx] = 0.24f * m;
                            strip[r, ax, sandIdx] = Mathf.Max(0f, 1f - 0.48f - 0.28f - 0.24f * m);
                        }
                        else
                        {
                            float m = profile.SampleMoisture(worldX, worldZ);
                            float altTint = Mathf.Clamp01((worldY - 12f) / 24f);
                            strip[r, ax, grass1Idx] = (1f - altTint * 0.45f) * (0.45f + 0.35f * m);
                            strip[r, ax, grass3Idx] = 0.25f * m;
                            strip[r, ax, grass2Idx] = 0.20f + 0.25f * altTint;
                            float sum = strip[r, ax, grass1Idx] + strip[r, ax, grass2Idx] + strip[r, ax, grass3Idx];
                            if (sum > 0.001f)
                            {
                                strip[r, ax, grass1Idx] /= sum;
                                strip[r, ax, grass2Idx] /= sum;
                                strip[r, ax, grass3Idx] /= sum;
                            }
                        }
                    }
                }

                td.SetAlphamaps(0, yStart, strip);
            }
        }

        private static void ClearTownDetails(TerrainData td, Vector3 terPos, Vector3 terSize, ProceduralTownLayout layout)
        {
            int protoCount = td.detailPrototypes != null ? td.detailPrototypes.Length : 0;
            if (protoCount == 0) return;

            int dW = td.detailWidth;
            int dH = td.detailHeight;
            if (dW <= 0 || dH <= 0) return;

            float pad = 20f;
            int minX = Mathf.Clamp(Mathf.FloorToInt(((layout.TownMinX - pad) - terPos.x) / terSize.x * dW), 0, dW - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(((layout.TownMaxX + pad) - terPos.x) / terSize.x * dW), 0, dW - 1);
            int minZ = Mathf.Clamp(Mathf.FloorToInt(((layout.TownMinZ - pad) - terPos.z) / terSize.z * dH), 0, dH - 1);
            int maxZ = Mathf.Clamp(Mathf.CeilToInt(((layout.TownMaxZ + pad) - terPos.z) / terSize.z * dH), 0, dH - 1);

            int w = maxX - minX + 1;
            int h = maxZ - minZ + 1;
            if (w <= 0 || h <= 0) return;

            int[,] zeros = new int[h, w];
            for (int layer = 0; layer < protoCount; layer++)
            {
                td.SetDetailLayer(minX, minZ, layer, zeros);
            }
        }

        private static void PopulateTrees(TerrainData td, Vector3 terPos, Vector3 terSize, ProceduralTownLayout layout, System.Random rng)
        {
            int protoCount = td.treePrototypes != null ? td.treePrototypes.Length : 0;
            if (protoCount == 0)
            {
                td.treeInstances = Array.Empty<TreeInstance>();
                return;
            }

            ProceduralTerrainProfile profile = layout.TerrainProfile;
            var trees = new List<TreeInstance>(5200);
            int attempts = layout.ResolvedBiome == WorldBiome.CanyonMesa ? 4200 : 8200;

            for (int i = 0; i < attempts; i++)
            {
                float nx = (float)rng.NextDouble();
                float nz = (float)rng.NextDouble();
                float worldX = terPos.x + nx * terSize.x;
                float worldZ = terPos.z + nz * terSize.z;

                // Keep all town roads, active blocks, and coastal lighthouse clear
                if (profile.IsInTownFootprint(worldX, worldZ, 10f)) continue;
                if (layout.HasLighthouse && Vector2.Distance(new Vector2(worldX, worldZ), new Vector2(layout.LighthousePos.x, layout.LighthousePos.z)) < 36f)
                    continue;

                float localH = td.GetInterpolatedHeight(nx, nz);
                float worldY = localH + terPos.y;
                if (worldY < 2.2f || worldY > 38f) continue;

                // Keep trees off sheer cliff faces
                float slope = profile.SampleSlope(worldX, worldZ, 3f);
                if (slope > 0.48f) continue;

                // Moisture-based grove clustering (natural forest patches & scenic meadows!)
                float moist = profile.SampleMoisture(worldX, worldZ);
                float threshold = layout.ResolvedBiome == WorldBiome.HighlandValley ? 0.34f
                    : layout.ResolvedBiome == WorldBiome.CanyonMesa ? 0.56f
                    : 0.42f;
                if (moist < threshold && rng.NextDouble() > 0.14) continue;

                float scale = 0.78f + (float)rng.NextDouble() * 0.62f;
                trees.Add(new TreeInstance
                {
                    position = new Vector3(nx, localH / terSize.y, nz),
                    prototypeIndex = rng.Next(protoCount),
                    widthScale = scale,
                    heightScale = scale,
                    rotation = (float)(rng.NextDouble() * Math.PI * 2.0),
                    color = Color.white,
                    lightmapColor = Color.white
                });
            }

            td.treeInstances = trees.ToArray();
        }

        /// <summary>
        /// Plants natural clusters of real terrain trees inside pocket parks & Central Park.
        /// </summary>
        public static int AddPocketParkTrees(ProceduralTownLayout layout, List<TownLot> parkLots, System.Random rng)
        {
            Terrain ter = Terrain.activeTerrain;
            if (ter == null || ter.terrainData == null || parkLots == null || parkLots.Count == 0) return 0;

            TerrainData td = ter.terrainData;
            int protoCount = td.treePrototypes != null ? td.treePrototypes.Length : 0;
            if (protoCount == 0) return 0;

            Vector3 terPos = ter.transform.position;
            Vector3 terSize = td.size;
            var trees = new List<TreeInstance>(td.treeInstances);
            int added = 0;

            foreach (var lot in parkLots)
            {
                bool isCentral = lot.District == DistrictKind.Park;
                int count = isCentral ? rng.Next(12, 20) : rng.Next(6, 12);
                float halfW = lot.Size.x * 0.38f;
                float halfD = lot.Size.y * 0.38f;

                for (int i = 0; i < count; i++)
                {
                    float wx = lot.Center.x + (float)(rng.NextDouble() * 2.0 - 1.0) * halfW;
                    float wz = lot.Center.z + (float)(rng.NextDouble() * 2.0 - 1.0) * halfD;

                    // Leave center clearing for Central Park gazebo/plaza
                    if (isCentral && Vector2.Distance(new Vector2(wx, wz), new Vector2(lot.Center.x, lot.Center.z)) < 16f)
                        continue;

                    if (layout.IsPointOnRoadFast(wx, wz, layout.SidewalkWidth + 2.5f)) continue;

                    float nx = Mathf.Clamp01((wx - terPos.x) / terSize.x);
                    float nz = Mathf.Clamp01((wz - terPos.z) / terSize.z);
                    float localH = td.GetInterpolatedHeight(nx, nz);
                    float scale = 0.72f + (float)rng.NextDouble() * 0.45f;

                    trees.Add(new TreeInstance
                    {
                        position = new Vector3(nx, localH / terSize.y, nz),
                        prototypeIndex = rng.Next(protoCount),
                        widthScale = scale,
                        heightScale = scale,
                        rotation = (float)(rng.NextDouble() * Math.PI * 2.0),
                        color = Color.white,
                        lightmapColor = Color.white
                    });
                    added++;
                }
            }

            td.treeInstances = trees.ToArray();
            ter.Flush();
            return added;
        }

        private static void BuildRoadAndSidewalkGeometry(ProceduralTownLayout layout, Terrain ter, TerrainData td)
        {
            GameObject existing = GameObject.Find(ProceduralGeoRootName);
            if (existing != null) UnityEngine.Object.Destroy(existing);

            GameObject root = new GameObject(ProceduralGeoRootName);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Texture2D roadTex = FindLayerTexture(td, "AS_Road", "Road");
            Texture2D sidewalkTex = FindLayerTexture(td, "AS_Broken_Asphalt", "AS_Ground");

            Material asphaltMat = new Material(lit) { color = new Color(0.56f, 0.57f, 0.60f) };
            if (roadTex != null) asphaltMat.mainTexture = roadTex;
            else asphaltMat.color = new Color(0.20f, 0.21f, 0.23f);

            Material yellowLineMat = new Material(lit) { color = new Color(0.94f, 0.80f, 0.22f) };
            Material whiteLineMat = new Material(lit) { color = new Color(0.92f, 0.93f, 0.95f) };

            Material sidewalkMat = new Material(lit) { color = new Color(0.76f, 0.75f, 0.72f) };
            if (sidewalkTex != null) sidewalkMat.mainTexture = sidewalkTex;

            // Combine all road ribbons, markings, crosswalks, and sidewalks into clean batched meshes!
            var asphaltBuilder = new RibbonMeshBuilder();
            var yellowBuilder = new RibbonMeshBuilder();
            var whiteBuilder = new RibbonMeshBuilder();
            var sidewalkBuilder = new RibbonMeshBuilder();

            float SampleY(float wx, float wz) => ter.SampleHeight(new Vector3(wx, 0f, wz)) + ter.transform.position.y;

            // 1. Intersection asphalt aprons (smoothly conforming to intersection elevation)
            foreach (var inter in layout.Intersections)
            {
                if (!inter.Active) continue;
                float r = inter.IsMajor ? 8.2f : 6.9f;
                AddTerrainPatchQuad(asphaltBuilder, inter.Pos, r, r, 0.045f, SampleY);
            }

            // 2. Terrain-conforming subdivided road ribbons, dashed/double stripes, shoulder lines, crosswalks & curbs
            foreach (var seg in layout.Roads)
            {
                Vector2 diff = seg.End - seg.Start;
                float len = diff.magnitude;
                if (len < 4f) continue;
                Vector2 dir = diff / len;
                Vector2 right = new Vector2(dir.y, -dir.x);

                int steps = Mathf.Clamp(Mathf.CeilToInt(len / 6f), 4, 24);
                float trimEnd = 6.2f; // Meet cleanly with intersection aprons
                Vector2 pStart = seg.Start + dir * Mathf.Min(trimEnd, len * 0.25f);
                Vector2 pEnd = seg.End - dir * Mathf.Min(trimEnd, len * 0.25f);
                float segLen = Vector2.Distance(pStart, pEnd);
                if (segLen < 2f) continue;

                // Main asphalt surface ribbon
                AddTerrainRibbon(asphaltBuilder, pStart, pEnd, right, seg.HalfWidth, 0.055f, steps, uvTileV: segLen / 8f, SampleY);

                // Sidewalks on both sides (raised slightly above asphalt)
                float swInner = seg.HalfWidth + 0.05f;
                float swOuter = seg.HalfWidth + seg.SidewalkWidth;
                AddOffsetTerrainRibbon(sidewalkBuilder, pStart, pEnd, right, swInner, swOuter, 0.14f, steps, uvTileV: segLen / 4f, SampleY);
                AddOffsetTerrainRibbon(sidewalkBuilder, pStart, pEnd, right, -swOuter, -swInner, 0.14f, steps, uvTileV: segLen / 4f, SampleY);

                // White shoulder lines
                float edgeOff = seg.HalfWidth - 0.55f;
                AddOffsetTerrainRibbon(whiteBuilder, pStart, pEnd, right, edgeOff - 0.10f, edgeOff + 0.10f, 0.072f, steps, 1f, SampleY);
                AddOffsetTerrainRibbon(whiteBuilder, pStart, pEnd, right, -edgeOff - 0.10f, -edgeOff + 0.10f, 0.072f, steps, 1f, SampleY);

                // Centerline markings: Double solid yellow on Boulevards, dashed yellow on Streets
                if (seg.Class == RoadClass.Boulevard)
                {
                    AddOffsetTerrainRibbon(yellowBuilder, pStart, pEnd, right, 0.12f, 0.28f, 0.074f, steps, 1f, SampleY);
                    AddOffsetTerrainRibbon(yellowBuilder, pStart, pEnd, right, -0.28f, -0.12f, 0.074f, steps, 1f, SampleY);
                }
                else
                {
                    float dashLen = 3.4f;
                    float gapLen = 3.8f;
                    for (float d = 3.0f; d + dashLen < segLen - 3.0f; d += dashLen + gapLen)
                    {
                        Vector2 ds = pStart + dir * d;
                        Vector2 de = pStart + dir * (d + dashLen);
                        AddTerrainRibbon(yellowBuilder, ds, de, right, 0.11f, 0.074f, 1, 1f, SampleY);
                    }
                }

                // Zebra crosswalks near major intersections
                if (layout.Intersections[seg.A].IsMajor)
                    AddCrosswalk(whiteBuilder, pStart + dir * 2.2f, dir, right, seg.HalfWidth - 0.8f, 0.076f, SampleY);
                if (layout.Intersections[seg.B].IsMajor)
                    AddCrosswalk(whiteBuilder, pEnd - dir * 2.2f, dir, right, seg.HalfWidth - 0.8f, 0.076f, SampleY);
            }

            CreateMeshObject(root.transform, "ProceduralRoads_Asphalt", asphaltBuilder.Build(), asphaltMat, addCollider: false);
            CreateMeshObject(root.transform, "ProceduralRoads_Sidewalks", sidewalkBuilder.Build(), sidewalkMat, addCollider: true);
            CreateMeshObject(root.transform, "ProceduralRoads_YellowLines", yellowBuilder.Build(), yellowLineMat, addCollider: false);
            CreateMeshObject(root.transform, "ProceduralRoads_WhiteLines", whiteBuilder.Build(), whiteLineMat, addCollider: false);
        }

        private static void AddCrosswalk(RibbonMeshBuilder b, Vector2 center, Vector2 roadDir, Vector2 right, float halfSpan, float yOff, Func<float, float, float> sampleY)
        {
            const float stripeW = 0.55f;
            const float stripeLen = 2.6f;
            const float step = 1.35f;
            Vector2 s = center - roadDir * (stripeLen * 0.5f);
            Vector2 e = center + roadDir * (stripeLen * 0.5f);

            for (float x = -halfSpan + 0.6f; x <= halfSpan - 0.6f; x += step)
            {
                AddOffsetTerrainRibbon(b, s, e, right, x - stripeW * 0.5f, x + stripeW * 0.5f, yOff, 1, 1f, sampleY);
            }
        }

        private static void AddTerrainPatchQuad(RibbonMeshBuilder b, Vector2 center, float halfX, float halfZ, float yOff, Func<float, float, float> sampleY)
        {
            const int n = 3;
            int baseV = b.Verts.Count;
            for (int iz = 0; iz <= n; iz++)
            {
                float tz = iz / (float)n;
                float wz = center.y + Mathf.Lerp(-halfZ, halfZ, tz);
                for (int ix = 0; ix <= n; ix++)
                {
                    float tx = ix / (float)n;
                    float wx = center.x + Mathf.Lerp(-halfX, halfX, tx);
                    b.Verts.Add(new Vector3(wx, sampleY(wx, wz) + yOff, wz));
                    b.Uvs.Add(new Vector2(tx * 2f, tz * 2f));
                }
            }

            int stride = n + 1;
            for (int iz = 0; iz < n; iz++)
            {
                for (int ix = 0; ix < n; ix++)
                {
                    int i00 = baseV + iz * stride + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + stride;
                    int i11 = i01 + 1;
                    b.Tris.Add(i00); b.Tris.Add(i01); b.Tris.Add(i11);
                    b.Tris.Add(i00); b.Tris.Add(i11); b.Tris.Add(i10);
                }
            }
        }

        private static void AddTerrainRibbon(RibbonMeshBuilder b, Vector2 start, Vector2 end, Vector2 right, float halfWidth, float yOff, int steps, float uvTileV, Func<float, float, float> sampleY)
        {
            AddOffsetTerrainRibbon(b, start, end, right, -halfWidth, halfWidth, yOff, steps, uvTileV, sampleY);
        }

        private static void AddOffsetTerrainRibbon(RibbonMeshBuilder b, Vector2 start, Vector2 end, Vector2 right, float offsetL, float offsetR, float yOff, int steps, float uvTileV, Func<float, float, float> sampleY)
        {
            int baseV = b.Verts.Count;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector2 c = Vector2.Lerp(start, end, t);
                Vector2 pL = c + right * offsetL;
                Vector2 pR = c + right * offsetR;
                float yL = sampleY(pL.x, pL.y) + yOff;
                float yR = sampleY(pR.x, pR.y) + yOff;

                b.Verts.Add(new Vector3(pL.x, yL, pL.y));
                b.Verts.Add(new Vector3(pR.x, yR, pR.y));
                b.Uvs.Add(new Vector2(0f, t * uvTileV));
                b.Uvs.Add(new Vector2(1f, t * uvTileV));
            }

            for (int i = 0; i < steps; i++)
            {
                int v0 = baseV + i * 2;
                int v1 = v0 + 1;
                int v2 = v0 + 2;
                int v3 = v0 + 3;
                b.Tris.Add(v0); b.Tris.Add(v2); b.Tris.Add(v3);
                b.Tris.Add(v0); b.Tris.Add(v3); b.Tris.Add(v1);
            }
        }

        private static void CreateMeshObject(Transform parent, string name, Mesh mesh, Material mat, bool addCollider)
        {
            if (mesh == null || mesh.vertexCount == 0) return;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (addCollider)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
        }

        private sealed class RibbonMeshBuilder
        {
            public readonly List<Vector3> Verts = new List<Vector3>(2048);
            public readonly List<Vector2> Uvs = new List<Vector2>(2048);
            public readonly List<int> Tris = new List<int>(4096);

            public Mesh Build()
            {
                if (Verts.Count == 0) return null;
                Mesh m = new Mesh { name = "ProceduralRoadRibbon" };
                if (Verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(Verts);
                m.SetUVs(0, Uvs);
                m.SetTriangles(Tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        private static Texture2D FindLayerTexture(TerrainData td, string primary, string fallback)
        {
            if (td == null || td.terrainLayers == null) return null;
            int idx = FindLayerIndex(td, primary, fallback, -1, td.terrainLayers.Length);
            if (idx >= 0 && idx < td.terrainLayers.Length && td.terrainLayers[idx] != null)
            {
                return td.terrainLayers[idx].diffuseTexture;
            }
            return null;
        }

        private static int FindLayerIndex(TerrainData td, string primary, string fallback, int defaultIdx, int maxLayers)
        {
            var layers = td.terrainLayers;
            if (layers == null) return Mathf.Clamp(defaultIdx, 0, maxLayers - 1);

            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i] != null && layers[i].name.IndexOf(primary, StringComparison.OrdinalIgnoreCase) >= 0)
                    return i;
            }
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i] != null && layers[i].name.IndexOf(fallback, StringComparison.OrdinalIgnoreCase) >= 0)
                    return i;
            }
            return Mathf.Clamp(defaultIdx, 0, maxLayers - 1);
        }
    }
}
