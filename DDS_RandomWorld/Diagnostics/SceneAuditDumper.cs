using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DDS.Phone;
using DDS.SaveSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DDS_RandomWorld.Diagnostics
{
    public static class SceneAuditDumper
    {
        private static readonly string[] LandmarkTypeNames =
        {
            "ShopManager",
            "RentableBusiness",
            "MotelReception",
            "MotelRoom",
            "ScrapYard",
            "WeighStation",
            "CityHallClerk",
            "HardwareShopClerk",
            "PharmacyClerk",
            "ComputerShopClerk",
            "FuelPump",
            "AtmTerminal",
            "VehicleSaleKiosk",
            "CollectorClerk",
            "EskiciTrader",
            "PawnAlimNoktasi",
            "ElektronikAlimNoktasi",
            "EmlakciClerk",
            "HastaneClerk",
            "PostOfficeClerk",
            "RentACarClerk",
            "MobilyaciClerk",
            "OkulGorevli",
            "Cilingir",
            "BoatArrival",
            "BoatDeparture",
            "HomeOwnership",
            "OyuncuDeposu",
            "SatilikEv",
            "GasStationSnackClerk",
            "TamirAtolyesi",
            "PaintShopBay",
            "OtoServis",
            "TownDirector",
            "RoadGraph",
            "PathGraph"
        };

        public static string DumpActiveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            string outPath = Path.Combine(RandomWorldPlugin.PluginDir, "scene_audit.txt");
            var sb = new StringBuilder(65536);

            sb.AppendLine("============================================================");
            sb.AppendLine($"DDS RANDOM WORLD - SCENE AUDIT REPORT");
            sb.AppendLine($"Scene: {scene.name} | Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Unity: {Application.unityVersion} | ActiveSeed: {RandomWorldPlugin.CurrentWorld.seed}");
            sb.AppendLine("============================================================");
            sb.AppendLine();

            WriteTerrainSection(sb);
            WriteRootObjectsSection(sb, scene);
            WriteLandmarksSection(sb);
            WritePhoneMapSection(sb);
            WriteGarbageCanSection(sb);
            WriteTownAndGraphsSection(sb);
            WriteHouseAndLotCandidates(sb);

            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
            RandomWorldPlugin.Log?.LogInfo($"[SceneAudit] Wrote full audit ({sb.Length:N0} chars) to: {outPath}");
            try { ScreenToast.Show("RandomWorld: Scene audit dumped (F9)"); } catch { }
            return outPath;
        }

        public static string InspectCrosshairTarget()
        {
            Camera cam = Camera.main;
            if (cam == null) return "No Camera.main found.";

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!Physics.Raycast(ray, out RaycastHit hit, 250f, ~0, QueryTriggerInteraction.Collide))
            {
                return "Crosshair: nothing hit within 250m.";
            }

            Transform t = hit.collider.transform;
            Transform root = t.root;
            string path = GetHierarchyPath(t);

            int staticCount = 0;
            int totalRenderers = 0;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            totalRenderers = renderers.Length;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].isPartOfStaticBatch) staticCount++;
            }

            Bounds rootBounds = ComputeBounds(root.gameObject);
            var compNames = t.GetComponents<Component>()
                .Where(c => c != null)
                .Select(c => c.GetType().Name)
                .Distinct();

            string note =
                $"[{DateTime.Now:HH:mm:ss}] HIT: {t.name} (dist {hit.distance:F1}m) | Point={Vec(hit.point)}\n" +
                $"  Path: {path}\n" +
                $"  Root: {root.name} | RootPos={Vec(root.position)} | RootSize={Vec(rootBounds.size)} | StaticRenderers={staticCount}/{totalRenderers}\n" +
                $"  Components: {string.Join(", ", compNames)}\n";

            string notesPath = Path.Combine(RandomWorldPlugin.PluginDir, "crosshair_notes.txt");
            File.AppendAllText(notesPath, note + "\n", Encoding.UTF8);
            RandomWorldPlugin.Log?.LogInfo("[CrosshairInspect]\n" + note);

            string shortMsg = $"{root.name} / {t.name} (static {staticCount}/{totalRenderers})";
            try { ScreenToast.Show($"Inspected: {shortMsg}"); } catch { }
            return shortMsg;
        }

        private static void WriteTerrainSection(StringBuilder sb)
        {
            sb.AppendLine("--- 1. TERRAIN ---");
            Terrain[] terrains = UnityEngine.Object.FindObjectsOfType<Terrain>(true);
            sb.AppendLine($"Terrain count: {terrains.Length}");
            foreach (Terrain ter in terrains)
            {
                TerrainData td = ter.terrainData;
                if (td == null)
                {
                    sb.AppendLine($"  {ter.name}: TerrainData is null");
                    continue;
                }

                float minH = float.MaxValue, maxH = float.MinValue;
                int res = td.heightmapResolution;
                int step = Mathf.Max(1, res / 64);
                for (int y = 0; y < res; y += step)
                {
                    for (int x = 0; x < res; x += step)
                    {
                        float h = td.GetHeight(x, y);
                        if (h < minH) minH = h;
                        if (h > maxH) maxH = h;
                    }
                }

                sb.AppendLine($"  Terrain: {ter.name} (active={ter.gameObject.activeInHierarchy})");
                sb.AppendLine($"    Pos={Vec(ter.transform.position)} | Size={Vec(td.size)} | HeightmapRes={res} | AlphamapRes={td.alphamapResolution}");
                sb.AppendLine($"    Sampled Height Range: min={minH:F2}m, max={maxH:F2}m | Trees={td.treeInstanceCount} ({td.treePrototypes.Length} prototypes) | Details={td.detailPrototypes.Length}");
                if (td.terrainLayers != null && td.terrainLayers.Length > 0)
                {
                    sb.AppendLine($"    Layers ({td.terrainLayers.Length}): " +
                        string.Join(", ", td.terrainLayers.Select((l, idx) => l != null ? $"[{idx}]{l.name}" : $"[{idx}]null")));
                }
            }
            sb.AppendLine();
        }

        private static void WriteRootObjectsSection(StringBuilder sb, Scene scene)
        {
            sb.AppendLine("--- 2. ROOT GAMEOBJECTS ---");
            GameObject[] roots = scene.GetRootGameObjects();
            sb.AppendLine($"Root count: {roots.Length}");

            int totalRenderersAll = 0;
            int totalStaticAll = 0;

            foreach (GameObject go in roots.OrderBy(r => r.name, StringComparer.OrdinalIgnoreCase))
            {
                var renderers = go.GetComponentsInChildren<Renderer>(true);
                var colliders = go.GetComponentsInChildren<Collider>(true);
                int staticCount = 0;
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i].isPartOfStaticBatch) staticCount++;
                }

                totalRenderersAll += renderers.Length;
                totalStaticAll += staticCount;

                Bounds b = ComputeBounds(go);
                int children = go.GetComponentsInChildren<Transform>(true).Length - 1;

                sb.AppendLine(
                    $"  [{(go.activeSelf ? "ON " : "OFF")}] {go.name,-34} | children={children,5} | rend={renderers.Length,4} (static={staticCount,4}) | coll={colliders.Length,4} | pos={Vec(go.transform.position)} | size={Vec(b.size)}");
            }

            sb.AppendLine($"TOTAL Renderers: {totalRenderersAll} | Static-Batched: {totalStaticAll}");
            sb.AppendLine();
        }

        private static void WriteLandmarksSection(StringBuilder sb)
        {
            sb.AppendLine("--- 3. LANDMARKS, SHOPS & INTERACTIVE FACILITIES ---");
            Assembly gameAsm = typeof(GarbageCan).Assembly;

            foreach (string typeName in LandmarkTypeNames)
            {
                Type t = gameAsm.GetType(typeName) ??
                         gameAsm.GetTypes().FirstOrDefault(x => x.Name == typeName);
                if (t == null || !typeof(UnityEngine.Object).IsAssignableFrom(t))
                {
                    continue;
                }

                UnityEngine.Object[] found = UnityEngine.Object.FindObjectsOfType(t, true);
                if (found == null || found.Length == 0) continue;

                sb.AppendLine($"  [{typeName}] count={found.Length}");
                int limit = Mathf.Min(found.Length, 25);
                for (int i = 0; i < limit; i++)
                {
                    if (found[i] is Component comp)
                    {
                        Transform root = comp.transform.root;
                        int staticCount = root.GetComponentsInChildren<Renderer>(true).Count(r => r.isPartOfStaticBatch);
                        int rendCount = root.GetComponentsInChildren<Renderer>(true).Length;
                        sb.AppendLine($"    - {GetHierarchyPath(comp.transform)} | pos={Vec(comp.transform.position)} | root={root.name} (static {staticCount}/{rendCount})");
                    }
                }
                if (found.Length > limit)
                {
                    sb.AppendLine($"    ... and {found.Length - limit} more");
                }
            }
            sb.AppendLine();
        }

        private static void WritePhoneMapSection(StringBuilder sb)
        {
            sb.AppendLine("--- 4. PHONE MAP UI ---");
            PhoneMapUI map = UnityEngine.Object.FindObjectOfType<PhoneMapUI>(true);
            if (map == null)
            {
                sb.AppendLine("  PhoneMapUI not found.");
                sb.AppendLine();
                return;
            }

            BindingFlags bf = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            float minX = GetField<float>(map, "minX", bf);
            float maxX = GetField<float>(map, "maxX", bf);
            float minZ = GetField<float>(map, "minZ", bf);
            float maxZ = GetField<float>(map, "maxZ", bf);
            var pois = GetField<List<PhoneMapUI.Poi>>(map, "pois", bf);

            sb.AppendLine($"  Bounds: X=[{minX}, {maxX}] (w={maxX - minX}), Z=[{minZ}, {maxZ}] (h={maxZ - minZ})");
            if (pois != null)
            {
                sb.AppendLine($"  POIs ({pois.Count}):");
                foreach (var p in pois)
                {
                    if (p == null) continue;
                    string resolved = p.tr != null ? GetHierarchyPath(p.tr) : "(null)";
                    sb.AppendLine($"    - [{p.kind}] label='{p.label}' obj='{p.objectName}' sabit={p.sabit} konum={Vec(p.konum)} tr={resolved}");
                }
            }
            sb.AppendLine();
        }

        private static void WriteGarbageCanSection(StringBuilder sb)
        {
            sb.AppendLine("--- 5. GARBAGE CANS / DUMPSTERS ---");
            GarbageCan[] cans = UnityEngine.Object.FindObjectsOfType<GarbageCan>(true);
            sb.AppendLine($"  Total GarbageCan count: {cans.Length}");

            int withSaveId = 0;
            int staticBatched = 0;
            var byRoot = new Dictionary<string, int>();
            var byNamePrefix = new Dictionary<string, int>();

            foreach (var c in cans)
            {
                if (c.GetComponentInParent<SaveableIdentity>() != null) withSaveId++;
                if (c.GetComponentsInChildren<Renderer>(true).Any(r => r.isPartOfStaticBatch)) staticBatched++;

                string rootName = c.transform.root.name;
                byRoot[rootName] = byRoot.TryGetValue(rootName, out int rc) ? rc + 1 : 1;

                string baseName = c.name.Split(' ')[0].Split('(')[0];
                byNamePrefix[baseName] = byNamePrefix.TryGetValue(baseName, out int nc) ? nc + 1 : 1;
            }

            sb.AppendLine($"  With SaveableIdentity: {withSaveId}/{cans.Length} | Static-batched renderers: {staticBatched}/{cans.Length}");
            sb.AppendLine("  Grouped by root: " + string.Join(", ", byRoot.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}={kv.Value}")));
            sb.AppendLine("  Grouped by name prefix: " + string.Join(", ", byNamePrefix.OrderByDescending(kv => kv.Value).Take(15).Select(kv => $"{kv.Key}={kv.Value}")));
            sb.AppendLine();
        }

        private static void WriteTownAndGraphsSection(StringBuilder sb)
        {
            sb.AppendLine("--- 6. TRAFFIC, PEDESTRIANS & TOWN GRAPHS ---");

            TrafikAgi trafikAgi = Resources.Load<TrafikAgi>("Trafik/TrafikAgi");
            if (trafikAgi != null)
            {
                sb.AppendLine($"  TrafikAgi: nodes={trafikAgi.dugumler?.Count ?? 0}, edges={trafikAgi.kenarlar?.Count ?? 0}, lights={trafikAgi.isiklar?.Count ?? 0}, fleetPrefabs={trafikAgi.filo?.Count ?? 0}");
            }
            else
            {
                sb.AppendLine("  TrafikAgi: not found in Resources/Trafik/TrafikAgi");
            }

            YayaAgi yayaAgi = Resources.Load<YayaAgi>("Yaya/YayaAgi");
            if (yayaAgi != null)
            {
                sb.AppendLine($"  YayaAgi: nodes={yayaAgi.dugumler?.Count ?? 0}, edges={yayaAgi.kenarlar?.Count ?? 0}, characters={yayaAgi.karakterler?.Count ?? 0}, clips={yayaAgi.klipler?.Count ?? 0}");
            }
            else
            {
                sb.AppendLine("  YayaAgi: not found in Resources/Yaya/YayaAgi");
            }

            if (TownDirector.Instance != null)
            {
                sb.AppendLine($"  TownDirector: roster={TownDirector.Instance.Roster?.Count ?? 0}, live={TownDirector.Instance.Live?.Count ?? 0}, pois={TownDirector.Instance.Pois?.Count ?? 0}");
            }

            if (RoadGraph.Instance != null)
            {
                sb.AppendLine($"  RoadGraph: nodes={RoadGraph.Instance.Nodes?.Count ?? 0}");
            }

            StreetLamp[] lamps = UnityEngine.Object.FindObjectsOfType<StreetLamp>(true);
            sb.AppendLine($"  StreetLamps: {lamps.Length}");
            sb.AppendLine();
        }

        private static void WriteHouseAndLotCandidates(StringBuilder sb)
        {
            sb.AppendLine("--- 7. BUILDING / HOUSE CANDIDATES (Top 40 by child renderers, non-terrain) ---");
            Scene scene = SceneManager.GetActiveScene();
            var candidates = new List<(string path, Vector3 pos, Vector3 size, int rend, int staticRend)>();

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                // Inspect root and depth-1 children (many Unity scenes group buildings under "Buildings", "City", "Environment", etc.)
                CollectCandidate(root, candidates);
                for (int i = 0; i < root.transform.childCount; i++)
                {
                    CollectCandidate(root.transform.GetChild(i).gameObject, candidates);
                }
            }

            foreach (var c in candidates.OrderByDescending(x => x.rend).Take(40))
            {
                sb.AppendLine($"  {c.path,-55} | rend={c.rend,4} (static={c.staticRend,4}) | size={Vec(c.size)} | pos={Vec(c.pos)}");
            }
            sb.AppendLine();
        }

        private static void CollectCandidate(GameObject go, List<(string path, Vector3 pos, Vector3 size, int rend, int staticRend)> list)
        {
            if (go.GetComponent<Terrain>() != null) return;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length < 4) return;
            int staticRend = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].isPartOfStaticBatch) staticRend++;
            }
            Bounds b = ComputeBounds(go);
            if (b.size.x > 400f && b.size.z > 400f) return; // skip whole-map containers
            list.Add((GetHierarchyPath(go.transform), go.transform.position, b.size, renderers.Length, staticRend));
        }

        private static Bounds ComputeBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }
            return b;
        }

        private static string GetHierarchyPath(Transform t)
        {
            var stack = new Stack<string>();
            while (t != null)
            {
                stack.Push(t.name);
                t = t.parent;
            }
            return string.Join("/", stack);
        }

        private static T GetField<T>(object obj, string name, BindingFlags bf)
        {
            FieldInfo f = obj.GetType().GetField(name, bf);
            if (f == null) return default;
            object val = f.GetValue(obj);
            return val is T typed ? typed : default;
        }

        private static string Vec(Vector3 v) => $"({v.x:F1}, {v.y:F1}, {v.z:F1})";
    }
}
