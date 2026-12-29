using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DDS_RandomWorld.WorldGen
{
    /// <summary>
    /// Builds runtime TrafikAgi and YayaAgi ScriptableObjects from our organic terraced ProceduralTownLayout
    /// and restarts TrafikSistemi + YayaSistemi so cars and pedestrians follow the hills & streets cleanly.
    /// </summary>
    public static class ProceduralTrafficPedBuilder
    {
        public static void RebuildTrafficAndPedestrians(ProceduralTownLayout layout)
        {
            RebuildTraffic(layout);
            RebuildPedestrians(layout);
        }

        private static void RebuildTraffic(ProceduralTownLayout layout)
        {
            try
            {
                TrafikAgi template = Resources.Load<TrafikAgi>("Trafik/TrafikAgi");
                if (template == null || template.filo == null || template.filo.Count == 0)
                {
                    RandomWorldPlugin.Log?.LogWarning("[ProceduralTraffic] Template TrafikAgi not found or empty fleet.");
                    return;
                }

                foreach (var old in UnityEngine.Object.FindObjectsByType<TrafikSistemi>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                }

                TrafikAgi runtimeGraph = ScriptableObject.CreateInstance<TrafikAgi>();
                runtimeGraph.filo = new List<GameObject>(template.filo);

                // Remap only ACTIVE intersections so carved-out corners have zero dead nodes
                var indexMap = new Dictionary<int, int>();
                foreach (var inter in layout.Intersections)
                {
                    if (!inter.Active) continue;
                    indexMap[inter.Index] = runtimeGraph.dugumler.Count;
                    runtimeGraph.dugumler.Add(new TrafikAgi.Dugum
                    {
                        p = inter.Pos,
                        yayilim = inter.IsMajor ? 2.4f : 2.0f,
                        cep = false,
                        isikli = false,
                        ada = false
                    });
                }

                foreach (var seg in layout.Roads)
                {
                    if (!indexMap.TryGetValue(seg.A, out int na) || !indexMap.TryGetValue(seg.B, out int nb))
                        continue;

                    // Multi-point spline so TrafikSistemi smoothly samples terrain height along grades
                    Vector2 p0 = seg.Start;
                    Vector2 p1 = Vector2.Lerp(seg.Start, seg.End, 0.25f);
                    Vector2 p2 = Vector2.Lerp(seg.Start, seg.End, 0.50f);
                    Vector2 p3 = Vector2.Lerp(seg.Start, seg.End, 0.75f);
                    Vector2 p4 = seg.End;

                    runtimeGraph.kenarlar.Add(new TrafikAgi.Kenar
                    {
                        a = na,
                        b = nb,
                        p = new[] { p0, p1, p2, p3, p4 },
                        yari = seg.HalfWidth * 0.55f,
                        yon = 0 // two-way
                    });
                }

                GameObject go = new GameObject("TrafikSistemi");
                TrafikSistemi sys = go.AddComponent<TrafikSistemi>();

                BindingFlags bf = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                typeof(TrafikSistemi).GetField("_inst", bf)?.SetValue(null, sys);
                typeof(TrafikSistemi).GetField("ag", bf)?.SetValue(sys, runtimeGraph);

                RandomWorldPlugin.Log?.LogInfo($"[ProceduralTraffic] Rebuilt TrafikSistemi: {runtimeGraph.dugumler.Count} nodes, {runtimeGraph.kenarlar.Count} edges.");
            }
            catch (Exception ex)
            {
                RandomWorldPlugin.Log?.LogError($"[ProceduralTraffic] Failed: {ex}");
            }
        }

        private static void RebuildPedestrians(ProceduralTownLayout layout)
        {
            try
            {
                YayaAgi template = Resources.Load<YayaAgi>("Yaya/YayaAgi");
                if (template == null || template.karakterler == null || template.karakterler.Count == 0)
                {
                    RandomWorldPlugin.Log?.LogWarning("[ProceduralPed] Template YayaAgi not found or empty characters.");
                    return;
                }

                foreach (var old in UnityEngine.Object.FindObjectsByType<YayaSistemi>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                }

                YayaAgi runtimeGraph = ScriptableObject.CreateInstance<YayaAgi>();
                runtimeGraph.karakterler = new List<YayaAgi.Karakter>(template.karakterler);
                runtimeGraph.klipler = new List<YayaAgi.Klip>(template.klipler);
                runtimeGraph.denetleyici = template.denetleyici;

                Terrain ter = Terrain.activeTerrain;
                float terY = ter != null ? ter.transform.position.y : 0f;
                float SampleY(Vector2 pt) => ter != null
                    ? ter.SampleHeight(new Vector3(pt.x, 0f, pt.y)) + terY + 0.14f
                    : layout.TerrainProfile.SampleHeight(pt.x, pt.y) + 0.14f;

                // Build sidewalk perimeter loops around every active (non-carved) city block using actual corner positions!
                foreach (var blk in layout.Blocks)
                {
                    if (blk.CarvedOut) continue;

                    Vector2 c = blk.Center;
                    Vector2 pSw = InsetToward(layout.Intersections[blk.SwIdx].Pos, c, 9.5f);
                    Vector2 pSe = InsetToward(layout.Intersections[blk.SeIdx].Pos, c, 9.5f);
                    Vector2 pNe = InsetToward(layout.Intersections[blk.NeIdx].Pos, c, 9.5f);
                    Vector2 pNw = InsetToward(layout.Intersections[blk.NwIdx].Pos, c, 9.5f);

                    int n0 = runtimeGraph.dugumler.Count;
                    runtimeGraph.dugumler.Add(pSw);
                    runtimeGraph.dugumler.Add(pSe);
                    runtimeGraph.dugumler.Add(pNe);
                    runtimeGraph.dugumler.Add(pNw);

                    AddSidewalkEdge(runtimeGraph, n0, n0 + 1, pSw, pSe, SampleY);
                    AddSidewalkEdge(runtimeGraph, n0 + 1, n0 + 2, pSe, pNe, SampleY);
                    AddSidewalkEdge(runtimeGraph, n0 + 2, n0 + 3, pNe, pNw, SampleY);
                    AddSidewalkEdge(runtimeGraph, n0 + 3, n0, pNw, pSw, SampleY);
                }

                GameObject go = new GameObject("YayaSistemi");
                YayaSistemi sys = go.AddComponent<YayaSistemi>();

                BindingFlags bf = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                typeof(YayaSistemi).GetField("_inst", bf)?.SetValue(null, sys);
                typeof(YayaSistemi).GetField("ag", bf)?.SetValue(sys, runtimeGraph);

                RandomWorldPlugin.Log?.LogInfo($"[ProceduralPed] Rebuilt YayaSistemi: {runtimeGraph.dugumler.Count} nodes, {runtimeGraph.kenarlar.Count} edges.");
            }
            catch (Exception ex)
            {
                RandomWorldPlugin.Log?.LogError($"[ProceduralPed] Failed: {ex}");
            }
        }

        private static Vector2 InsetToward(Vector2 corner, Vector2 center, float amount)
        {
            Vector2 dir = (center - corner);
            float len = dir.magnitude;
            if (len < 0.01f) return corner;
            return corner + (dir / len) * Mathf.Min(amount, len * 0.4f);
        }

        private static void AddSidewalkEdge(YayaAgi graph, int a, int b, Vector2 pA, Vector2 pB, Func<Vector2, float> sampleY)
        {
            Vector2 p1 = Vector2.Lerp(pA, pB, 0.25f);
            Vector2 p2 = Vector2.Lerp(pA, pB, 0.50f);
            Vector2 p3 = Vector2.Lerp(pA, pB, 0.75f);
            float len = Vector2.Distance(pA, pB);

            graph.kenarlar.Add(new YayaAgi.Kenar
            {
                a = a,
                b = b,
                p = new[] { pA, p1, p2, p3, pB },
                y = new[] { sampleY(pA), sampleY(p1), sampleY(p2), sampleY(p3), sampleY(pB) },
                kaldirim = new[] { true, true, true, true, true },
                dar = new[] { false, false, false, false, false },
                durak = new[] { false, false, false, false, false },
                gecit = false,
                boy = len,
                agirlik = 1f
            });
        }
    }
}
