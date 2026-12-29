using System;
using DDS_RandomWorld.Core;
using UnityEngine;

namespace DDS_RandomWorld.WorldGen
{
    /// <summary>
    /// Shared deterministic terrain, coastline, elevation, moisture, and town-grading math engine.
    /// Used identically by both ProceduralTerrainBuilder (live 3D Unity Terrain) and
    /// WorldPreviewRenderer (Tablet World Atlas preview), guaranteeing 1:1 fidelity.
    /// </summary>
    public sealed class ProceduralTerrainProfile
    {
        private readonly ProceduralTownLayout _layout;
        private readonly WorldBiome _biome;
        private readonly TerrainRelief _relief;

        private readonly float _offX;
        private readonly float _offZ;
        private readonly float _warpOffX;
        private readonly float _warpOffZ;
        private readonly float _moistOffX;
        private readonly float _moistOffZ;

        // Multi-harmonic coastline coefficients for organic island shape (no boring circle!)
        private readonly float[] _coastAmp = new float[5];
        private readonly float[] _coastPhase = new float[5];
        private readonly float _baseIslandRadius;
        private readonly float _reliefScale;

        // Pre-baked O(1) town grading grid covering [-GridHalf, +GridHalf]
        private const int GridRes = 224;
        private float _gridHalf;
        private float _gridCell;
        private float[] _townTargetH;   // Smooth target elevation for town footprint
        private float[] _townWeight;    // 0 = pure wilderness, 1 = full town graded
        private float[] _roadDist;      // Distance in meters to nearest road edge (0 = on asphalt)
        private byte[] _zoneMask;       // 0=none, 1=Commercial, 2=Civic, 3=Industrial, 4=Residential, 5=Park

        public float EstimatedPeakElevation { get; private set; }
        public float WorldExtent { get; private set; }

        public ProceduralTerrainProfile(ProceduralTownLayout layout)
        {
            _layout = layout;
            _biome = layout.ResolvedBiome;
            _relief = layout.Relief;

            var rng = new System.Random(layout.Seed ^ 0x3A7F19);
            _offX = (float)(rng.NextDouble() * 900.0 + 100.0);
            _offZ = (float)(rng.NextDouble() * 900.0 + 100.0);
            _warpOffX = (float)(rng.NextDouble() * 900.0 + 1100.0);
            _warpOffZ = (float)(rng.NextDouble() * 900.0 + 1100.0);
            _moistOffX = (float)(rng.NextDouble() * 900.0 + 2100.0);
            _moistOffZ = (float)(rng.NextDouble() * 900.0 + 2100.0);

            _reliefScale = _relief switch
            {
                TerrainRelief.Gentle => 0.58f,
                TerrainRelief.Dramatic => 1.42f,
                _ => 1.0f
            };

            float townRad = Mathf.Max(layout.TownHalfExtentX, layout.TownHalfExtentZ);
            _baseIslandRadius = Mathf.Max(540f, townRad + 215f);
            WorldExtent = Mathf.Max(720f, _baseIslandRadius + 165f);

            // Harmonic coastline variation
            float ampMult = _biome == WorldBiome.TwinCoves ? 1.35f
                : _biome == WorldBiome.CoastalHarbor ? 1.10f
                : _biome == WorldBiome.CanyonMesa ? 0.90f
                : 1.0f;

            _coastAmp[0] = (42f + (float)rng.NextDouble() * 24f) * ampMult; // 2-lobe elongation
            _coastAmp[1] = (34f + (float)rng.NextDouble() * 22f) * ampMult; // 3-lobe peninsula
            _coastAmp[2] = (24f + (float)rng.NextDouble() * 18f) * ampMult; // 4-lobe bays
            _coastAmp[3] = (16f + (float)rng.NextDouble() * 12f) * ampMult; // 5-lobe coves
            _coastAmp[4] = (10f + (float)rng.NextDouble() * 9f) * ampMult;  // 7-lobe headlands

            for (int i = 0; i < 5; i++)
                _coastPhase[i] = (float)(rng.NextDouble() * Math.PI * 2.0);
        }

        /// <summary>
        /// Computes a realistic gentle target elevation for a town block based on biome & district.
        /// </summary>
        public float SampleTownTerraceTarget(float wx, float wz, DistrictKind district, float maxTownY)
        {
            if (district == DistrictKind.Industrial)
            {
                // Industrial docks/yards stay low and flat near waterfront/valley floor
                return Mathf.Clamp(Fbm(wx * 0.002f, wz * 0.002f, 2) * 1.4f, 0f, 1.8f);
            }

            // Directional slope rising away from the harbor side
            float hx = Mathf.Cos(_layout.HarborAngleRad);
            float hz = Mathf.Sin(_layout.HarborAngleRad);
            float awayFromHarbor = Mathf.Clamp01((-wx * hx - wz * hz) / (_layout.TownHalfExtentX * 1.6f) + 0.5f);

            float macroN = Fbm((wx + _offX * 0.3f) * 0.0024f, (wz + _offZ * 0.3f) * 0.0024f, 3);
            float distFactor = district switch
            {
                DistrictKind.Commercial => 0.18f,
                DistrictKind.Park => 0.32f,
                DistrictKind.Civic => 0.45f,
                _ => 0.92f // Residential climbs scenic hillside terraces!
            };

            float raw = (awayFromHarbor * 0.62f + macroN * 0.38f) * maxTownY * distFactor;
            if (_biome == WorldBiome.CanyonMesa)
            {
                // Subtle stepped mesa terraces
                raw = Mathf.Round(raw / 2.5f) * 2.5f;
            }
            return Mathf.Clamp(raw, 0f, maxTownY);
        }

        /// <summary>
        /// Bakes a fast O(1) 2D town-grading, road-distance, and zone mask grid after blocks/lots/roads are built.
        /// </summary>
        public void BakeTownGradingGrid()
        {
            _gridHalf = Mathf.Max(_layout.TownHalfExtentX, _layout.TownHalfExtentZ) + 95f;
            _gridCell = (_gridHalf * 2f) / (GridRes - 1);

            int total = GridRes * GridRes;
            _townTargetH = new float[total];
            _townWeight = new float[total];
            _roadDist = new float[total];
            _zoneMask = new byte[total];

            for (int i = 0; i < total; i++) _roadDist[i] = 999f;

            // 1. Stamp active blocks (flat graded pads + zone classification)
            foreach (var blk in _layout.Blocks)
            {
                if (blk.CarvedOut) continue;

                float padHalfX = blk.Size.x * 0.5f + 2.5f;
                float padHalfZ = blk.Size.y * 0.5f + 2.5f;
                float blendPad = 24f;

                int minGx = WorldToGridX(blk.Center.x - padHalfX - blendPad);
                int maxGx = WorldToGridX(blk.Center.x + padHalfX + blendPad);
                int minGz = WorldToGridZ(blk.Center.y - padHalfZ - blendPad);
                int maxGz = WorldToGridZ(blk.Center.y + padHalfZ + blendPad);

                byte zByte = blk.District switch
                {
                    DistrictKind.Commercial => 1,
                    DistrictKind.Civic => 2,
                    DistrictKind.Industrial => 3,
                    DistrictKind.Residential => 4,
                    DistrictKind.Park => 5,
                    _ => 0
                };

                for (int gz = minGz; gz <= maxGz; gz++)
                {
                    float wz = GridToWorldZ(gz);
                    float dz = Mathf.Max(0f, Mathf.Abs(wz - blk.Center.y) - padHalfZ);
                    int row = gz * GridRes;
                    for (int gx = minGx; gx <= maxGx; gx++)
                    {
                        float wx = GridToWorldX(gx);
                        float dx = Mathf.Max(0f, Mathf.Abs(wx - blk.Center.x) - padHalfX);
                        float dist = Mathf.Sqrt(dx * dx + dz * dz);
                        if (dist > blendPad) continue;

                        int idx = row + gx;
                        if (dist <= 0.01f)
                        {
                            _zoneMask[idx] = zByte;
                        }

                        float w = Mathf.SmoothStep(1f, 0f, dist / blendPad);
                        if (w > _townWeight[idx])
                        {
                            float oldW = _townWeight[idx];
                            _townTargetH[idx] = oldW <= 0.001f
                                ? blk.Elevation
                                : Mathf.Lerp(_townTargetH[idx], blk.Elevation, w / (w + oldW));
                            _townWeight[idx] = w;
                        }
                    }
                }
            }

            // 2. Stamp road segments (distance field + smooth road elevation grading)
            foreach (var seg in _layout.Roads)
            {
                float maxExpand = seg.HalfWidth + seg.SidewalkWidth + 20f;
                float minX = Mathf.Min(seg.Start.x, seg.End.x) - maxExpand;
                float maxX = Mathf.Max(seg.Start.x, seg.End.x) + maxExpand;
                float minZ = Mathf.Min(seg.Start.y, seg.End.y) - maxExpand;
                float maxZ = Mathf.Max(seg.Start.y, seg.End.y) + maxExpand;

                int minGx = WorldToGridX(minX);
                int maxGx = WorldToGridX(maxX);
                int minGz = WorldToGridZ(minZ);
                int maxGz = WorldToGridZ(maxZ);

                Vector2 ab = seg.End - seg.Start;
                float abLenSq = Mathf.Max(0.001f, ab.sqrMagnitude);

                for (int gz = minGz; gz <= maxGz; gz++)
                {
                    float wz = GridToWorldZ(gz);
                    int row = gz * GridRes;
                    for (int gx = minGx; gx <= maxGx; gx++)
                    {
                        float wx = GridToWorldX(gx);
                        Vector2 ap = new Vector2(wx - seg.Start.x, wz - seg.Start.y);
                        float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / abLenSq);
                        Vector2 closest = seg.Start + ab * t;
                        float distToCenter = Vector2.Distance(new Vector2(wx, wz), closest);
                        float distFromAsphalt = Mathf.Max(0f, distToCenter - seg.HalfWidth);

                        int idx = row + gx;
                        if (distFromAsphalt < _roadDist[idx])
                            _roadDist[idx] = distFromAsphalt;

                        float roadBand = seg.HalfWidth + seg.SidewalkWidth + 14f;
                        if (distToCenter < roadBand)
                        {
                            float roadH = Mathf.Lerp(seg.StartY, seg.EndY, Mathf.SmoothStep(0f, 1f, t));
                            float rw = Mathf.SmoothStep(1f, 0f, Mathf.Max(0f, distToCenter - (seg.HalfWidth + seg.SidewalkWidth)) / 14f);
                            if (rw > 0.01f)
                            {
                                float curW = _townWeight[idx];
                                float blend = curW < 0.01f ? 1f : Mathf.Clamp01(rw * 0.72f);
                                _townTargetH[idx] = Mathf.Lerp(_townTargetH[idx], roadH, blend);
                                _townWeight[idx] = Mathf.Max(curW, rw);
                            }
                        }
                    }
                }
            }

            // 3. Light 2-pass blur on _townTargetH so embankment transitions between terraced blocks are silky smooth
            float[] tempH = new float[total];
            for (int pass = 0; pass < 2; pass++)
            {
                Array.Copy(_townTargetH, tempH, total);
                for (int gz = 1; gz < GridRes - 1; gz++)
                {
                    int row = gz * GridRes;
                    for (int gx = 1; gx < GridRes - 1; gx++)
                    {
                        int idx = row + gx;
                        if (_townWeight[idx] <= 0.001f) continue;
                        // Keep interior of active building lots extra flat; smooth roads & borders
                        if (_zoneMask[idx] != 0 && _roadDist[idx] > 8f) continue;
                        tempH[idx] = (
                            _townTargetH[idx] * 4f +
                            _townTargetH[idx - 1] + _townTargetH[idx + 1] +
                            _townTargetH[idx - GridRes] + _townTargetH[idx + GridRes]
                        ) * 0.125f;
                    }
                }
                Array.Copy(tempH, _townTargetH, total);
            }

            // 4. Estimate peak elevation for UI telemetry
            float peak = 0f;
            for (float wz = -650f; wz <= 650f; wz += 36f)
            {
                for (float wx = -650f; wx <= 650f; wx += 36f)
                {
                    float h = SampleHeight(wx, wz);
                    if (h > peak) peak = h;
                }
            }
            EstimatedPeakElevation = peak;
        }

        /// <summary>
        /// Samples exact world elevation Y (meters, sea level = 0.0) at any (wx, wz).
        /// </summary>
        public float SampleHeight(float wx, float wz)
        {
            float wildH = SampleWildernessHeight(wx, wz);
            if (_townWeight == null) return wildH;

            SampleTownGrid(wx, wz, out float townH, out float townW, out _, out _);
            if (townW <= 0.001f) return wildH;
            if (townW >= 0.999f) return townH;

            float t = townW * townW * (3f - 2f * townW);
            return Mathf.Lerp(wildH, townH, t);
        }

        /// <summary>
        /// Samples terrain slope magnitude (0 = flat, ~1+ = steep cliff) via central finite differences.
        /// </summary>
        public float SampleSlope(float wx, float wz, float step = 3.5f)
        {
            float hL = SampleHeight(wx - step, wz);
            float hR = SampleHeight(wx + step, wz);
            float hD = SampleHeight(wx, wz - step);
            float hU = SampleHeight(wx, wz + step);
            float dx = (hR - hL) / (2f * step);
            float dz = (hU - hD) / (2f * step);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public Vector3 SampleNormal(float wx, float wz, float step = 4.0f)
        {
            float hL = SampleHeight(wx - step, wz);
            float hR = SampleHeight(wx + step, wz);
            float hD = SampleHeight(wx, wz - step);
            float hU = SampleHeight(wx, wz + step);
            return new Vector3(hL - hR, 2f * step, hD - hU).normalized;
        }

        /// <summary>
        /// Moisture / forest grove density in [0, 1].
        /// </summary>
        public float SampleMoisture(float wx, float wz)
        {
            float m1 = Mathf.PerlinNoise((wx + _moistOffX) * 0.0055f, (wz + _moistOffZ) * 0.0055f);
            float m2 = Mathf.PerlinNoise((wx + _moistOffX) * 0.017f, (wz + _moistOffZ) * 0.017f);
            float m = m1 * 0.72f + m2 * 0.28f;
            if (_biome == WorldBiome.CanyonMesa) m *= 0.62f;
            if (_biome == WorldBiome.HighlandValley) m = Mathf.Clamp01(m * 1.15f);
            return m;
        }

        public bool IsOnRoad(float wx, float wz, float extraMargin = 0f)
        {
            if (_roadDist == null) return false;
            SampleTownGrid(wx, wz, out _, out _, out float rd, out _);
            return rd <= extraMargin;
        }

        public float DistanceToRoad(float wx, float wz)
        {
            if (_roadDist == null) return 999f;
            SampleTownGrid(wx, wz, out _, out _, out float rd, out _);
            return rd;
        }

        public bool IsInTownFootprint(float wx, float wz, float margin = 0f)
        {
            if (_townWeight == null) return false;
            SampleTownGrid(wx, wz, out _, out float tw, out _, out _);
            float threshold = margin > 0f ? Mathf.Clamp(0.12f - margin * 0.005f, 0.02f, 0.3f) : 0.35f;
            return tw >= threshold;
        }

        public byte SampleZoneMask(float wx, float wz)
        {
            if (_zoneMask == null) return 0;
            SampleTownGrid(wx, wz, out _, out _, out _, out byte z);
            return z;
        }

        private float SampleWildernessHeight(float wx, float wz)
        {
            // Domain warp for realistic organic mountain ridges & coastlines
            float warpX = (Mathf.PerlinNoise((wx + _warpOffX) * 0.0026f, (wz + _warpOffZ) * 0.0026f) - 0.5f) * 85f;
            float warpZ = (Mathf.PerlinNoise((wx + _warpOffX + 371f) * 0.0026f, (wz + _warpOffZ + 619f) * 0.0026f) - 0.5f) * 85f;
            float u = wx + warpX;
            float v = wz + warpZ;

            // Organic island coastline radius at this angle
            float rad = Mathf.Sqrt(wx * wx + wz * wz);
            float angle = Mathf.Atan2(wz, wx);
            float coastRadius = ComputeCoastRadius(angle, wx, wz);

            // Distance inward from coastline (+ = inland, - = ocean)
            float coastMargin = coastRadius - rad;
            if (coastMargin <= -115f) return -11.5f;

            // Base ocean-to-land transition
            float landMask = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((coastMargin + 55f) / 145f));

            // Multi-octave fBm rolling hills + ridged multifractal peaks
            float fbm = Fbm((u + _offX) * 0.0040f, (v + _offZ) * 0.0040f, 4);
            float ridge = RidgedNoise((u + _offX * 1.4f) * 0.0033f, (v + _offZ * 1.4f) * 0.0033f);
            float detail = (Mathf.PerlinNoise((wx + _offX) * 0.022f, (wz + _offZ) * 0.022f) - 0.5f) * 2.2f;

            // Direction away from harbor side rises higher into scenic backdrop hills/mountains
            float hx = Mathf.Cos(_layout.HarborAngleRad);
            float hz = Mathf.Sin(_layout.HarborAngleRad);
            float backdropFactor = Mathf.Clamp01((-wx * hx - wz * hz) / 520f + 0.58f);

            float landY;
            switch (_biome)
            {
                case WorldBiome.HighlandValley:
                {
                    // Dramatic encircling alpine ridges outside the valley
                    float rimBoost = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rad - 260f) / 220f));
                    landY = (fbm * 18f + ridge * 38f * rimBoost + detail) * _reliefScale + 3.5f;
                    break;
                }
                case WorldBiome.CanyonMesa:
                {
                    // Stepped sandstone plateaus & flat-topped mesas
                    float rawMesa = (fbm * 26f + ridge * 18f) * _reliefScale;
                    float stepH = 7.5f;
                    float stepped = Mathf.Floor(rawMesa / stepH) * stepH +
                                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(((rawMesa % stepH) / stepH - 0.55f) / 0.35f)) * stepH;
                    landY = stepped + detail * 0.45f + 2.0f;
                    break;
                }
                case WorldBiome.TwinCoves:
                {
                    // Coastal headlands with scenic twin cove cliffs & beaches
                    landY = (fbm * 19f + ridge * 17f * backdropFactor + detail) * _reliefScale + 1.8f;
                    break;
                }
                case WorldBiome.IndustrialBasin:
                {
                    // Flatter broad basin on harbor side, terraced hills behind
                    landY = (fbm * 14f + ridge * 24f * backdropFactor * backdropFactor + detail * 0.7f) * _reliefScale + 1.2f;
                    break;
                }
                default: // CoastalHarbor
                {
                    landY = (fbm * 16f + ridge * 26f * backdropFactor + detail) * _reliefScale + 1.8f;
                    break;
                }
            }

            // Gentle beach shelving near sea level (coastMargin in [0, 80])
            float beachT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(coastMargin / 95f));
            float coastalLandY = Mathf.Lerp(0.6f, landY, beachT);

            // Blend seamlessly into deep ocean floor (-11.5m)
            float finalY = Mathf.Lerp(-11.5f, coastalLandY, landMask);
            return Mathf.Clamp(finalY, -12f, 56f);
        }

        private float ComputeCoastRadius(float angle, float wx, float wz)
        {
            float r = _baseIslandRadius
                + Mathf.Cos(angle * 2f + _coastPhase[0]) * _coastAmp[0]
                + Mathf.Cos(angle * 3f + _coastPhase[1]) * _coastAmp[1]
                + Mathf.Cos(angle * 4f + _coastPhase[2]) * _coastAmp[2]
                + Mathf.Cos(angle * 5f + _coastPhase[3]) * _coastAmp[3]
                + Mathf.Cos(angle * 7f + _coastPhase[4]) * _coastAmp[4];

            // Add medium coastline irregularity
            float n = (Mathf.PerlinNoise((wx + _offX) * 0.0038f, (wz + _offZ) * 0.0038f) - 0.5f) * 65f;
            r += n;

            // Biome-specific bay / cove carving
            float dHarbor = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, _layout.HarborAngleRad * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            if (_biome == WorldBiome.CoastalHarbor)
            {
                // Sheltered crescent harbor bay on the harbor side
                float bay = Mathf.Exp(-(dHarbor * dHarbor) / 0.28f);
                r -= bay * 95f;
            }
            else if (_biome == WorldBiome.TwinCoves)
            {
                // Two scenic coves cutting inward on opposite flanks
                float d1 = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, (_layout.HarborAngleRad + 0.55f) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                float d2 = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, (_layout.HarborAngleRad + Mathf.PI - 0.45f) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                r -= Mathf.Exp(-(d1 * d1) / 0.16f) * 125f;
                r -= Mathf.Exp(-(d2 * d2) / 0.16f) * 115f;
            }
            else if (_biome == WorldBiome.HighlandValley)
            {
                // Slightly broader mountainous landmass
                r += 45f;
            }

            return r;
        }

        private void SampleTownGrid(float wx, float wz, out float h, out float w, out float rd, out byte zone)
        {
            float fx = (wx + _gridHalf) / _gridCell;
            float fz = (wz + _gridHalf) / _gridCell;

            if (fx < 0f || fz < 0f || fx >= GridRes - 1 || fz >= GridRes - 1)
            {
                h = 0f;
                w = 0f;
                rd = 999f;
                zone = 0;
                return;
            }

            int x0 = (int)fx;
            int z0 = (int)fz;
            float tx = fx - x0;
            float tz = fz - z0;

            int i00 = z0 * GridRes + x0;
            int i10 = i00 + 1;
            int i01 = i00 + GridRes;
            int i11 = i01 + 1;

            float w00 = (1f - tx) * (1f - tz);
            float w10 = tx * (1f - tz);
            float w01 = (1f - tx) * tz;
            float w11 = tx * tz;

            h = _townTargetH[i00] * w00 + _townTargetH[i10] * w10 + _townTargetH[i01] * w01 + _townTargetH[i11] * w11;
            w = _townWeight[i00] * w00 + _townWeight[i10] * w10 + _townWeight[i01] * w01 + _townWeight[i11] * w11;
            rd = _roadDist[i00] * w00 + _roadDist[i10] * w10 + _roadDist[i01] * w01 + _roadDist[i11] * w11;

            int nearIdx = (tz < 0.5f ? z0 : z0 + 1) * GridRes + (tx < 0.5f ? x0 : x0 + 1);
            zone = _zoneMask[nearIdx];
        }

        private int WorldToGridX(float wx) => Mathf.Clamp(Mathf.RoundToInt((wx + _gridHalf) / _gridCell), 0, GridRes - 1);
        private int WorldToGridZ(float wz) => Mathf.Clamp(Mathf.RoundToInt((wz + _gridHalf) / _gridCell), 0, GridRes - 1);
        private float GridToWorldX(int gx) => -_gridHalf + gx * _gridCell;
        private float GridToWorldZ(int gz) => -_gridHalf + gz * _gridCell;

        private static float Fbm(float x, float y, int octaves)
        {
            float val = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                val += Mathf.PerlinNoise(x * freq, y * freq) * amp;
                norm += amp;
                freq *= 2.04f;
                amp *= 0.5f;
            }
            return val / norm;
        }

        private static float RidgedNoise(float x, float y)
        {
            float n1 = 1f - Mathf.Abs(Mathf.PerlinNoise(x, y) * 2f - 1f);
            float n2 = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 2.13f + 17.3f, y * 2.13f + 31.7f) * 2f - 1f);
            return (n1 * n1 * 0.72f + n2 * n2 * 0.28f);
        }
    }
}
