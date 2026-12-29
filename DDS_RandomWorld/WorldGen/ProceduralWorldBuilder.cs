using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DDS.FirstPerson;
using DDS.SaveSystem;
using DDS.Vehicles;
using DDS_ModFramework.World;
using DDS_RandomWorld.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DDS_RandomWorld.WorldGen
{
    /// <summary>
    /// Master orchestrator that transforms AnaSahne into any seeded procedural world blueprint
    /// and cleanly supports visiting multiple procedural worlds in the same session or returning to Vanilla Island.
    /// </summary>
    public static class ProceduralWorldBuilder
    {
        private sealed class CachedBuildingRef
        {
            public GameObject Go;
            public Vector3 OrigPos;
            public Quaternion OrigRot;
            public Vector3 OrigBoundsCenter;
            public float OrigGroundY;
            public List<(GameObject go, Vector3 origPos, Quaternion origRot)> Companions = new List<(GameObject, Vector3, Quaternion)>();
            public bool Unbatched;
        }

        private static readonly HashSet<string> SceneryRootsToDisable = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "AdaYollari",
            "CaddeSeridi",
            "Gece Isiklari",
            "GeriDonusumNoktalari",
            "ItfaiyeAraci",
            "OtoparkDekorAraclari",
            "Outdoor_Environment",
            "Road markings",
            "SeaBarrier",
            "Street",
            "Tatil beldesi",
            "Tepe villalari",
            "TrafikIsikEk",
            "Vegetation",
            "YolDonatisi"
        };

        // Per-scene cached vanilla references so subsequent world visits work cleanly without losing buildings!
        private static int _cachedSceneHandle = -1;
        private static readonly Dictionary<string, CachedBuildingRef> _cachedLandmarks = new Dictionary<string, CachedBuildingRef>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<CachedBuildingRef> _cachedBuyableHouses = new List<CachedBuildingRef>();
        private static readonly List<CachedBuildingRef> _cachedDecorHouses = new List<CachedBuildingRef>();
        private static readonly List<GameObject> _cachedRecyclingBins = new List<GameObject>();
        private static CachedBuildingRef _cachedCentralPark;
        private static CachedBuildingRef _cachedLighthouse;

        public static ProceduralTownLayout ActiveLayout { get; private set; }
        public static bool PendingVanillaSpawnReset { get; set; }

        public static void ClearSceneCache()
        {
            _cachedSceneHandle = -1;
            _cachedLandmarks.Clear();
            _cachedBuyableHouses.Clear();
            _cachedDecorHouses.Clear();
            _cachedRecyclingBins.Clear();
            _cachedCentralPark = null;
            _cachedLighthouse = null;
            ActiveLayout = null;
        }

        public static string GenerateTown(int seed)
        {
            var bp = RandomWorldPlugin.CurrentWorld.ToActiveBlueprint();
            if (bp.isVanilla || bp.seed != seed)
            {
                bp = new WorldBlueprint
                {
                    seed = seed,
                    biome = RandomWorldPlugin.CurrentWorld.biome,
                    sizePreset = RandomWorldPlugin.CurrentWorld.sizePreset,
                    relief = RandomWorldPlugin.CurrentWorld.relief,
                    name = WorldNameGenerator.Generate(seed, (WorldBiome)RandomWorldPlugin.CurrentWorld.biome),
                    isVanilla = false
                };
                bp.id = WorldLibraryManager.MakeBlueprintId(bp);
            }
            return VisitWorld(bp);
        }

        /// <summary>
        /// Visits either a procedural WorldBlueprint or returns cleanly to Vanilla Island.
        /// </summary>
        public static string VisitWorld(WorldBlueprint blueprint)
        {
            if (blueprint == null) return "No world selected.";

            if (SceneManager.GetActiveScene().name != GameSession.GameSceneName)
            {
                return "Load into the game world first!";
            }

            if (blueprint.isVanilla)
            {
                return ReturnToVanillaIsland();
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var report = new StringBuilder(16384);
            report.AppendLine($"=== DDS RANDOM WORLD v2 - GENERATION REPORT ===");
            report.AppendLine($"World: {blueprint.name} | Seed: {blueprint.seed} | Biome: {blueprint.ResolvedBiome} | Size: {blueprint.SizeEnum} | Relief: {blueprint.ReliefEnum}");

            // 0. Disable baked occlusion culling on all cameras so relocated buildings never vanish
            foreach (Camera cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                cam.useOcclusionCulling = false;
            }

            // 1. Capture vanilla scene references ONCE before mutating the scene
            EnsureSceneBaselineCached();

            // 2. Clean up previous procedural clones container if switching worlds
            GameObject oldClones = GameObject.Find("DDS_RandomWorld_Clones");
            if (oldClones != null) UnityEngine.Object.DestroyImmediate(oldClones);

            var townRoot = GameObject.Find("DDS_RandomWorld_Town") ?? new GameObject("DDS_RandomWorld_Town");
            var clonesRoot = new GameObject("DDS_RandomWorld_Clones");

            // 3. Build deterministic layout & terrain profile (matches Tablet Preview 1:1!)
            var layout = new ProceduralTownLayout(blueprint);
            ActiveLayout = layout;
            var rng = new System.Random(layout.Seed ^ 0x51F2A3);

            // 4. Disable old vanilla scenery containers
            int disabledRoots = DisableOldScenery();
            report.AppendLine($"Disabled old scenery root containers: {disabledRoots}");

            // 5. Sculpt realistic terrain, slope/biome splats, moisture forest, and terrain-conforming roads & sidewalks
            ProceduralTerrainBuilder.BuildTerrainAndRoads(layout);

            // 6. Place ALL planned landmarks, Central Park, and Coastal Lighthouse according to layout.PlannedStructures
            var poiMap = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);
            var shopBackAlleysByTag = new Dictionary<string, List<Vector3>>(StringComparer.OrdinalIgnoreCase);
            int totalNative = 0, totalFromColl = 0, totalFromReadable = 0, totalFromGpu = 0, totalFallback = 0;

            var lotById = layout.Lots.ToDictionary(l => l.Id);
            var defByPath = ProceduralTownLayout.LandmarkDefs.ToDictionary(d => d.ScenePath, StringComparer.OrdinalIgnoreCase);

            foreach (var planned in layout.PlannedStructures)
            {
                if (planned.ScenePath == "CaddeParki")
                {
                    if (_cachedCentralPark?.Go != null && lotById.TryGetValue(planned.LotId, out var parkLot))
                    {
                        PlaceCachedBuilding(_cachedCentralPark, townRoot.transform, parkLot.Center, parkLot.FacingYaw,
                            ref totalNative, ref totalFromColl, ref totalFromReadable, ref totalFromGpu, ref totalFallback, out _);
                    }
                    continue;
                }

                if (planned.ScenePath == "Fener burnu")
                {
                    if (_cachedLighthouse?.Go != null)
                    {
                        PlaceCachedBuilding(_cachedLighthouse, townRoot.transform, planned.Center, planned.FacingYaw,
                            ref totalNative, ref totalFromColl, ref totalFromReadable, ref totalFromGpu, ref totalFallback, out Vector3 lhPos);
                        poiMap["Deniz Feneri"] = lhPos;
                        report.AppendLine($"  [OK] Fener burnu (Lighthouse) -> Headland pos=({lhPos.x:F1}, {lhPos.y:F1}, {lhPos.z:F1})");
                    }
                    continue;
                }

                if (!defByPath.TryGetValue(planned.ScenePath, out var def)) continue;
                if (!lotById.TryGetValue(planned.LotId, out var lot)) continue;
                if (!_cachedLandmarks.TryGetValue(def.ScenePath, out var cached) || cached.Go == null)
                {
                    report.AppendLine($"  [MISS] Landmark not found in scene: {def.ScenePath}");
                    continue;
                }

                PlaceCachedBuilding(cached, townRoot.transform, lot.Center, lot.FacingYaw,
                    ref totalNative, ref totalFromColl, ref totalFromReadable, ref totalFromGpu, ref totalFallback, out Vector3 finalCenter);

                if (def.PoiLabels != null)
                {
                    foreach (string lbl in def.PoiLabels)
                        poiMap[lbl] = finalCenter;
                }

                if (!string.IsNullOrEmpty(def.DumpsterTag))
                {
                    if (!shopBackAlleysByTag.TryGetValue(def.DumpsterTag, out var list))
                    {
                        list = new List<Vector3>();
                        shopBackAlleysByTag[def.DumpsterTag] = list;
                    }
                    list.Add(lot.BackAlley);
                }

                report.AppendLine($"  [OK] {def.ScenePath,-34} -> Lot#{lot.Id,2} ({lot.District,-10}) pos=({finalCenter.x:F1},{finalCenter.y:F1},{finalCenter.z:F1}) yaw={lot.FacingYaw:F0}");
            }

            // Disable leftover Unique_Buildings / Emlak evleri / House containers
            DisableContainerIfPresent("Unique_Buildings");
            DisableContainerIfPresent("Emlak evleri");
            DisableContainerIfPresent("House");

            // 7. Place residential buyable houses + decorative houses + clones into planned residential lots
            int housesPlaced = PlaceResidentialHouses(layout, townRoot.transform, clonesRoot.transform, lotById, rng,
                ref totalNative, ref totalFromColl, ref totalFromReadable, ref totalFromGpu, ref totalFallback, out int clonedHouses);

            // 8. Plant lush trees in Central Park & pocket parks
            var parkLots = layout.Lots.Where(l => !l.Occupied || l.District == DistrictKind.Park || l.AssignedName == "PocketPark").ToList();
            int parkTrees = ProceduralTerrainBuilder.AddPocketParkTrees(layout, parkLots, rng);
            report.AppendLine($"Residential houses placed: {housesPlaced} (cloned: {clonedHouses}) | Park lots: {parkLots.Count} ({parkTrees} trees)");

            StaticBatchUnbatcher.ClearCache();

            // 9. Relocate GarbageCans, Recycling Bins, and StreetLamps onto exact terrain heights
            int cansMoved = RelocateGarbageCans(layout, shopBackAlleysByTag, rng);
            var recyclePositions = RelocateRecyclingBins(layout, rng);
            int lampsMoved = RelocateStreetLamps(layout);
            report.AppendLine($"Props relocated: GarbageCans={cansMoved}, RecyclingBins={recyclePositions.Count}, StreetLamps={lampsMoved}");

            // 10. Rebuild Traffic & Pedestrians along terraced organic roads
            ProceduralTrafficPedBuilder.RebuildTrafficAndPedestrians(layout);

            // 11. Update Phone Map (restorable POIs, bounds, 256x256 organic GPS mask, and fresh top-down snapshot!)
            ProceduralPhoneMapUpdater.UpdatePhoneMap(layout, poiMap, recyclePositions);

            // 12. Teleport Player & any owned vehicle safely to the new downtown spawn!
            TeleportPlayerAndVehicle(layout);

            // 13. Update active save state and notify DDS_ModFramework
            RandomWorldPlugin.CurrentWorld.ApplyBlueprint(blueprint);
            WorldTravelRegistry.NotifyWorldChanged(blueprint.seed, RandomWorldPlugin.CurrentWorld.activeWorldName, isProcedural: true);

            sw.Stop();
            report.AppendLine($"--- SUMMARY ---");
            report.AppendLine($"Renderers: Native={totalNative}, Collider={totalFromColl}, Readable={totalFromReadable}, GPU={totalFromGpu}, Fallback={totalFallback}");
            report.AppendLine($"Generation finished in {sw.ElapsedMilliseconds} ms.");

            try
            {
                string reportPath = Path.Combine(RandomWorldPlugin.PluginDir, "generation_report.txt");
                File.WriteAllText(reportPath, report.ToString(), Encoding.UTF8);
            }
            catch { }

            RandomWorldPlugin.Log?.LogInfo($"[ProceduralWorld] Visited '{blueprint.name}' (seed={blueprint.seed}, {blueprint.ResolvedBiome}) in {sw.ElapsedMilliseconds}ms!");

            string toast = $"Arrived at {blueprint.name} ({WorldBlueprint.BiomeDisplayName(blueprint.ResolvedBiome)}) • {sw.ElapsedMilliseconds}ms";
            try { ScreenToast.Show(toast, ScreenToast.Tone.Done); } catch { }
            return toast;
        }

        public static string ReturnToVanillaIsland()
        {
            if (!RandomWorldPlugin.CurrentWorld.isProceduralWorld && ActiveLayout == null)
            {
                string already = "Already on Vanilla Island!";
                try { ScreenToast.Show(already, ScreenToast.Tone.Info); } catch { }
                return already;
            }

            // Update state to Vanilla Island
            RandomWorldPlugin.CurrentWorld.ApplyBlueprint(WorldBlueprintDefaults.CreateVanilla());
            PendingVanillaSpawnReset = true;
            WorldTravelRegistry.NotifyWorldChanged(0, "Vanilla Island", isProcedural: false);

            try
            {
                if (SaveManager.ActiveSlot >= 0)
                {
                    SaveOrchestrator.AutoSave("World Travel");
                    GameSession.LoadFromSlot(SaveManager.ActiveSlot);
                }
                else
                {
                    SceneManager.LoadScene(GameSession.GameSceneName, LoadSceneMode.Single);
                }
                return "Returning to Vanilla Island...";
            }
            catch (Exception ex)
            {
                RandomWorldPlugin.Log?.LogError($"[ProceduralWorld] Failed returning to Vanilla Island: {ex}");
                return "Failed reloading Vanilla Island: " + ex.Message;
            }
        }

        private static void EnsureSceneBaselineCached()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (_cachedSceneHandle == scene.handle && _cachedLandmarks.Count > 0) return;

            ClearSceneCache();
            _cachedSceneHandle = scene.handle;

            Terrain ter = Terrain.activeTerrain;
            float terY = ter != null ? ter.transform.position.y : 0f;

            float SampleOrigGround(Vector3 center, float fallbackMinY)
            {
                return ter != null ? ter.SampleHeight(center) + terY : fallbackMinY;
            }

            CachedBuildingRef MakeRef(GameObject go, string[] companions)
            {
                Bounds b = ComputeWorldBounds(go);
                var r = new CachedBuildingRef
                {
                    Go = go,
                    OrigPos = go.transform.position,
                    OrigRot = go.transform.rotation,
                    OrigBoundsCenter = b.center,
                    OrigGroundY = SampleOrigGround(b.center, b.min.y)
                };
                if (companions != null)
                {
                    foreach (string cname in companions)
                    {
                        GameObject cgo = GameObject.Find(cname);
                        if (cgo != null)
                            r.Companions.Add((cgo, cgo.transform.position, cgo.transform.rotation));
                    }
                }
                return r;
            }

            // 1. Landmarks
            foreach (var def in ProceduralTownLayout.LandmarkDefs)
            {
                GameObject go = FindByHierarchyPath(def.ScenePath);
                if (go != null)
                    _cachedLandmarks[def.ScenePath] = MakeRef(go, def.CompanionRootNames);
            }

            // 2. Central Park & Lighthouse
            GameObject parkGo = FindByHierarchyPath("CaddeParki");
            if (parkGo != null) _cachedCentralPark = MakeRef(parkGo, null);

            GameObject lhGo = FindByHierarchyPath("Fener burnu");
            if (lhGo != null) _cachedLighthouse = MakeRef(lhGo, null);

            // 3. Buyable Houses (Emlak evleri excluding EmlakOfisi + Hillcrest Villa from Tepe villalari!)
            GameObject emlak = FindByHierarchyPath("Emlak evleri");
            if (emlak != null)
            {
                for (int i = 0; i < emlak.transform.childCount; i++)
                {
                    Transform c = emlak.transform.GetChild(i);
                    if (c.name.Equals("EmlakOfisi", StringComparison.OrdinalIgnoreCase)) continue;
                    if (c.GetComponentsInChildren<Renderer>(true).Length >= 4)
                        _cachedBuyableHouses.Add(MakeRef(c.gameObject, null));
                }
            }

            GameObject hillcrest = FindByHierarchyPath("Tepe villalari/P1/Ev_HillcrestVilla");
            if (hillcrest != null && hillcrest.GetComponentsInChildren<Renderer>(true).Length >= 4)
            {
                _cachedBuyableHouses.Add(MakeRef(hillcrest, null));
            }

            // 4. Decorative Neighborhood Houses
            GameObject houseRoot = FindByHierarchyPath("House");
            if (houseRoot != null)
            {
                for (int i = 0; i < houseRoot.transform.childCount; i++)
                {
                    Transform c = houseRoot.transform.GetChild(i);
                    if (c.GetComponentsInChildren<Renderer>(true).Length >= 3)
                        _cachedDecorHouses.Add(MakeRef(c.gameObject, null));
                }
            }

            // 5. Recycling bins
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("GeriDonusumKonteyneri", StringComparison.OrdinalIgnoreCase))
                    _cachedRecyclingBins.Add(root);
            }

            RandomWorldPlugin.Log?.LogInfo($"[ProceduralWorld] Cached scene baseline: {_cachedLandmarks.Count} landmarks, {_cachedBuyableHouses.Count} buyable houses, {_cachedDecorHouses.Count} decor houses, {_cachedRecyclingBins.Count} recycle bins.");
        }

        private static void PlaceCachedBuilding(
            CachedBuildingRef cached, Transform townRoot, Vector3 targetGroundPos, float targetYaw,
            ref int totalNative, ref int totalFromColl, ref int totalFromReadable, ref int totalFromGpu, ref int totalFallback,
            out Vector3 finalCenter)
        {
            GameObject go = cached.Go;
            go.SetActive(true);
            if (go.transform.parent != townRoot)
                go.transform.SetParent(townRoot, true);

            // Reset to original vanilla transform BEFORE unbatching/relocating so repeated visits never accumulate drift!
            go.transform.position = cached.OrigPos;
            go.transform.rotation = cached.OrigRot;
            foreach (var comp in cached.Companions)
            {
                if (comp.go == null) continue;
                comp.go.SetActive(true);
                comp.go.transform.position = comp.origPos;
                comp.go.transform.rotation = comp.origRot;
            }

            if (!cached.Unbatched)
            {
                var stats = StaticBatchUnbatcher.PrepareForRelocation(go);
                totalNative += stats.NativeMovable;
                totalFromColl += stats.UnbatchedFromCollider;
                totalFromReadable += stats.UnbatchedFromReadable;
                totalFromGpu += stats.UnbatchedFromGpu;
                totalFallback += stats.FallbackWorldOffset;
                cached.Unbatched = true;
            }

            Vector3 oldPivot = new Vector3(cached.OrigBoundsCenter.x, cached.OrigGroundY, cached.OrigBoundsCenter.z);
            Vector3 targetPivot = new Vector3(targetGroundPos.x, targetGroundPos.y + 0.02f, targetGroundPos.z);
            Vector3 delta = targetPivot - oldPivot;

            go.transform.position += delta;
            go.transform.RotateAround(targetPivot, Vector3.up, targetYaw);

            foreach (var comp in cached.Companions)
            {
                if (comp.go == null) continue;
                comp.go.transform.position += delta;
                comp.go.transform.RotateAround(targetPivot, Vector3.up, targetYaw);
            }

            finalCenter = targetPivot;
        }

        private static int PlaceResidentialHouses(
            ProceduralTownLayout layout, Transform townRoot, Transform clonesRoot, Dictionary<int, TownLot> lotById, System.Random rng,
            ref int totalNative, ref int totalFromColl, ref int totalFromReadable, ref int totalFromGpu, ref int totalFallback,
            out int clonedCount)
        {
            clonedCount = 0;

            var plannedRes = layout.PlannedStructures
                .Where(s => s.Category == DistrictKind.Residential && !s.IsPark)
                .ToList();

            int placed = 0;
            var cloneableTemplates = new List<(GameObject go, Vector3 pivotAtOrigin, float placedYaw)>();

            // 1. Place buyable houses first (MapleHouse, WillowCottage, HillcrestVilla)
            int buyIdx = 0;
            int decorIdx = 0;

            foreach (var planned in plannedRes)
            {
                if (!lotById.TryGetValue(planned.LotId, out var lot)) continue;

                if (buyIdx < _cachedBuyableHouses.Count)
                {
                    var h = _cachedBuyableHouses[buyIdx++];
                    if (h.Go != null)
                    {
                        PlaceCachedBuilding(h, townRoot, lot.Center, lot.FacingYaw,
                            ref totalNative, ref totalFromColl, ref totalFromReadable, ref totalFromGpu, ref totalFallback, out _);
                        placed++;
                    }
                    continue;
                }

                if (decorIdx < _cachedDecorHouses.Count)
                {
                    var h = _cachedDecorHouses[decorIdx++];
                    if (h.Go != null)
                    {
                        PlaceCachedBuilding(h, townRoot, lot.Center, lot.FacingYaw,
                            ref totalNative, ref totalFromColl, ref totalFromReadable, ref totalFromGpu, ref totalFallback, out Vector3 finalPivot);
                        placed++;
                        if (h.Go.GetComponentInChildren<SatilikEv>(true) == null)
                        {
                            cloneableTemplates.Add((h.Go, finalPivot, lot.FacingYaw));
                        }
                    }
                    continue;
                }

                // Clone from unbatched decorative house templates
                if (cloneableTemplates.Count > 0)
                {
                    var tpl = cloneableTemplates[rng.Next(cloneableTemplates.Count)];
                    GameObject clone = UnityEngine.Object.Instantiate(tpl.go, clonesRoot, true);
                    clone.name = $"{tpl.go.name}_Clone_{clonedCount}";

                    Vector3 targetPivot = new Vector3(lot.Center.x, lot.Center.y + 0.02f, lot.Center.z);
                    Vector3 delta = targetPivot - tpl.pivotAtOrigin;
                    clone.transform.position += delta;
                    // Align rotation delta cleanly relative to the template's placed lot yaw
                    float yawDelta = lot.FacingYaw - tpl.placedYaw;
                    clone.transform.RotateAround(targetPivot, Vector3.up, yawDelta);

                    placed++;
                    clonedCount++;
                }
            }

            // Hide any unused original decorative houses so they don't linger out in the ocean
            for (int i = decorIdx; i < _cachedDecorHouses.Count; i++)
            {
                if (_cachedDecorHouses[i].Go != null)
                    _cachedDecorHouses[i].Go.SetActive(false);
            }

            return placed;
        }

        private static int RelocateGarbageCans(ProceduralTownLayout layout, Dictionary<string, List<Vector3>> shopAlleys, System.Random rng)
        {
            GarbageCan[] cans = UnityEngine.Object.FindObjectsByType<GarbageCan>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var curbs = layout.CurbsideSpots.OrderBy(_ => rng.Next()).ToList();
            int curbIdx = 0;
            int moved = 0;
            Terrain ter = Terrain.activeTerrain;
            float terY = ter != null ? ter.transform.position.y : 0f;

            foreach (var can in cans)
            {
                if (can == null) continue;
                Transform t = can.transform;
                if (t.parent != null && t.parent.name != "DDS_RandomWorld_Town") continue;

                Vector3 targetPos;
                float yaw = rng.Next(4) * 90f;

                string tag = ExtractCanTag(can.name);
                if (!string.IsNullOrEmpty(tag) && shopAlleys.TryGetValue(tag, out var alleys) && alleys.Count > 0)
                {
                    Vector3 baseAlley = alleys[rng.Next(alleys.Count)];
                    float wx = baseAlley.x + (float)(rng.NextDouble() * 7.0 - 3.5);
                    float wz = baseAlley.z + (float)(rng.NextDouble() * 7.0 - 3.5);
                    float wy = ter != null ? ter.SampleHeight(new Vector3(wx, 0f, wz)) + terY : baseAlley.y;
                    targetPos = new Vector3(wx, wy + 0.08f, wz);
                }
                else if (curbs.Count > 0)
                {
                    Vector3 spot = curbs[curbIdx % curbs.Count];
                    curbIdx++;
                    float wy = ter != null ? ter.SampleHeight(spot) + terY : spot.y;
                    targetPos = new Vector3(spot.x, wy + 0.08f, spot.z);
                }
                else
                {
                    continue;
                }

                t.position = targetPos;
                t.rotation = Quaternion.Euler(0f, yaw, 0f);
                moved++;
            }

            return moved;
        }

        private static List<Vector3> RelocateRecyclingBins(ProceduralTownLayout layout, System.Random rng)
        {
            var positions = new List<Vector3>();
            var activeCorners = layout.Intersections.Where(i => i.Active).OrderBy(_ => rng.Next()).ToList();
            Terrain ter = Terrain.activeTerrain;
            float terY = ter != null ? ter.transform.position.y : 0f;

            for (int i = 0; i < _cachedRecyclingBins.Count && i < activeCorners.Count; i++)
            {
                GameObject bin = _cachedRecyclingBins[i];
                if (bin == null) continue;
                Vector2 c = activeCorners[i].Pos;
                float offset = 9.5f;
                float wx = c.x + offset;
                float wz = c.y + offset;
                float wy = ter != null ? ter.SampleHeight(new Vector3(wx, 0f, wz)) + terY : activeCorners[i].Elevation;
                Vector3 pos = new Vector3(wx, wy + 0.08f, wz);
                bin.transform.position = pos;
                bin.transform.rotation = Quaternion.Euler(0f, rng.Next(4) * 90f, 0f);
                positions.Add(pos);
            }

            return positions;
        }

        private static int RelocateStreetLamps(ProceduralTownLayout layout)
        {
            StreetLamp[] lamps = UnityEngine.Object.FindObjectsByType<StreetLamp>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Terrain ter = Terrain.activeTerrain;
            float terY = ter != null ? ter.transform.position.y : 0f;

            int count = Mathf.Min(lamps.Length, layout.LampPositions.Count);
            for (int i = 0; i < lamps.Length; i++)
            {
                if (i < count)
                {
                    lamps[i].gameObject.SetActive(true);
                    Vector3 p = layout.LampPositions[i];
                    float wy = ter != null ? ter.SampleHeight(p) + terY : p.y;
                    lamps[i].transform.position = new Vector3(p.x, wy + 0.05f, p.z);
                }
                else
                {
                    lamps[i].gameObject.SetActive(false);
                }
            }
            return count;
        }

        private static void TeleportPlayerAndVehicle(ProceduralTownLayout layout)
        {
            Terrain ter = Terrain.activeTerrain;
            float terY = ter != null ? ter.transform.position.y : 0f;

            // Safely relocate any player vehicles onto the boulevard curbside near spawn
            VehicleEnterExit[] vehicles = UnityEngine.Object.FindObjectsByType<VehicleEnterExit>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int vehIdx = 0;
            VehicleEnterExit occupiedVeh = null;
            foreach (var v in vehicles)
            {
                if (v == null) continue;
                if (v.IsOccupied) occupiedVeh = v;

                // Only move player-owned / active vehicles (skip rental fleet which moves with RentACar)
                if (v.transform.root.name.IndexOf("RentACar", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                float vx = layout.VehicleSpawnPos.x;
                float vz = layout.VehicleSpawnPos.z + vehIdx * 9.5f;
                float vy = (ter != null ? ter.SampleHeight(new Vector3(vx, 0f, vz)) + terY : layout.VehicleSpawnPos.y) + 0.55f;

                var rb = v.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                v.transform.position = new Vector3(vx, vy, vz);
                v.transform.rotation = Quaternion.Euler(0f, layout.VehicleSpawnYaw, 0f);
                vehIdx++;
            }

            if (occupiedVeh != null) return; // Player rides along inside occupied vehicle

            FirstPersonController fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>(FindObjectsInactive.Include);
            if (fpc == null) return;

            float py = (ter != null ? ter.SampleHeight(layout.PlayerSpawnPos) + terY : layout.PlayerSpawnPos.y) + 1.15f;
            Vector3 safeSpawn = new Vector3(layout.PlayerSpawnPos.x, py, layout.PlayerSpawnPos.z);

            CharacterController cc = fpc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            fpc.transform.position = safeSpawn;
            fpc.transform.rotation = Quaternion.Euler(0f, layout.PlayerSpawnYaw, 0f);
            if (cc != null) cc.enabled = true;
        }

        private static int DisableOldScenery()
        {
            int count = 0;
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (SceneryRootsToDisable.Contains(root.name))
                {
                    root.SetActive(false);
                    count++;
                }
            }
            return count;
        }

        private static void DisableContainerIfPresent(string name)
        {
            GameObject go = GameObject.Find(name);
            if (go != null) go.SetActive(false);
        }

        private static string ExtractCanTag(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            int idx = name.IndexOf("_P_", StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;
            string rest = name.Substring(idx + 3);
            int sp = rest.IndexOf(' ');
            if (sp > 0) rest = rest.Substring(0, sp);
            return rest.Equals("mahalle", StringComparison.OrdinalIgnoreCase) ? null : rest;
        }

        private static GameObject FindByHierarchyPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string[] parts = path.Split('/');
            Scene scene = SceneManager.GetActiveScene();
            GameObject cur = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == parts[0])
                {
                    cur = root;
                    break;
                }
            }
            if (cur == null) return null;
            for (int i = 1; i < parts.Length; i++)
            {
                Transform child = cur.transform.Find(parts[i]);
                if (child == null) return null;
                cur = child.gameObject;
            }
            return cur;
        }

        private static Bounds ComputeWorldBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }
    }
}
