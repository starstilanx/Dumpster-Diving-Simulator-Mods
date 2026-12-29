using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using DDS_PrefabLoader.Catalog;
using DDS_PrefabLoader.Loaders;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace DDS_PrefabLoader.Core
{
    /// <summary>
    /// Central registry that extracts pending .zip packs, loads all curated and auto-discovered
    /// .obj / .fbx / .blend assets, builds Unity prefab templates + 3D icons, and injects them into
    /// Dumpster Diver Simulator's loot, catalog, cleaning bench, tote, and save/restore systems.
    /// </summary>
    public static class PrefabRegistry
    {
        private static readonly List<LoadedPrefabEntry> _all = new List<LoadedPrefabEntry>();
        private static readonly Dictionary<string, LoadedPrefabEntry> _byId = new Dictionary<string, LoadedPrefabEntry>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, LoadedPrefabEntry> _byDisplayName = new Dictionary<string, LoadedPrefabEntry>(StringComparer.OrdinalIgnoreCase);

        private static GameObject _templateRoot;
        private static bool _loaded;
        private static bool _injectedIntoGameCatalogs;

        // Cached reflection for clearing DDS internal lookup caches after injection
        private static readonly FieldInfo _yeniByNameField = AccessTools.Field(typeof(YeniGanimetSet), "_byName");
        private static readonly FieldInfo _agirAdField = AccessTools.Field(typeof(AgirEsyaKatalog), "_ad");
        private static readonly FieldInfo _agirPrefabField = AccessTools.Field(typeof(AgirEsyaKatalog), "_prefab");
        private static readonly FieldInfo _pileOrtakField = AccessTools.Field(typeof(PileDigCan), "_ortak");
        private static readonly FieldInfo _pileOrtakBoyutField = AccessTools.Field(typeof(PileDigCan), "_ortakBoyut");
        private static readonly FieldInfo _productMapField = AccessTools.Field(typeof(ProductLibrary), "map");
        private static readonly FieldInfo _toteSetByNameField = AccessTools.Field(typeof(ToteBox), "_setByName");
        private static readonly FieldInfo _temizlikSetAdField = AccessTools.Field(typeof(TemizlikTezgahi), "_setAd");
        private static readonly FieldInfo _storageSetField = AccessTools.Field(typeof(StorageContainers), "_set");

        public static IReadOnlyList<LoadedPrefabEntry> All => _all;
        public static bool IsLoaded => _loaded;

        public static event Action Changed;

        public static LoadedPrefabEntry FindById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _byId.TryGetValue(id, out var e) ? e : null;
        }

        public static LoadedPrefabEntry FindByDisplayName(string displayName)
        {
            if (string.IsNullOrEmpty(displayName)) return null;
            return _byDisplayName.TryGetValue(displayName, out var e) ? e : null;
        }

        public static void LoadAll(bool forceReload = false)
        {
            if (_loaded && !forceReload) return;

            string rootDir = PrefabLoaderPlugin.GetResolvedPrefabsFolder();
            Directory.CreateDirectory(rootDir);

            if (forceReload)
            {
                ClearLoadedTemplates();
            }

            EnsureTemplateRoot();

            // 1. Extract any newly dropped .zip archives in CustomPrefabs/
            ArchiveExtractor.ExtractPendingZips(rootDir);

            string blendCacheDir = Path.Combine(rootDir, ".blend_cache");
            string iconCacheDir = Path.Combine(rootDir, ".icon_cache");
            string blenderPath = PrefabLoaderPlugin.BlenderExecutablePath != null
                ? PrefabLoaderPlugin.BlenderExecutablePath.Value
                : "";

            var sceneCache = new Dictionary<string, ParsedModelScene>(StringComparer.OrdinalIgnoreCase);
            var consumedModelFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ParsedModelScene GetOrLoadScene(string fullPath, string packDir)
            {
                if (sceneCache.TryGetValue(fullPath, out var cached)) return cached;
                if (!File.Exists(fullPath)) return null;

                string ext = Path.GetExtension(fullPath).ToLowerInvariant();
                ParsedModelScene parsed = null;
                try
                {
                    if (ext == ".obj")
                        parsed = ObjModelLoader.Load(fullPath, packDir);
                    else if (ext == ".fbx")
                        parsed = FbxModelLoader.Load(fullPath, packDir);
                    else if (ext == ".blend")
                        parsed = BlendModelLoader.Load(fullPath, packDir, blendCacheDir, blenderPath);
                }
                catch (Exception ex)
                {
                    PrefabLoaderPlugin.Log?.LogError($"[PrefabRegistry] Failed to parse '{fullPath}': {ex.Message}");
                }

                sceneCache[fullPath] = parsed;
                return parsed;
            }

            // 2. Load all curated definitions from PackCatalogs
            var curatedDefs = PackCatalogs.BuildAllCuratedDefinitions();
            foreach (var def in curatedDefs)
            {
                string packDir = Path.Combine(rootDir, def.PackName);
                string modelPath = Path.Combine(packDir, def.SourceRelativePath);
                if (!File.Exists(modelPath)) continue;

                consumedModelFiles.Add(Path.GetFullPath(modelPath));

                var scene = GetOrLoadScene(modelPath, packDir);
                if (scene == null || scene.Nodes.Count == 0) continue;

                var members = SelectMeshNodes(scene, def.MeshNames);
                if (members.Count == 0)
                {
                    PrefabLoaderPlugin.Log?.LogWarning($"[PrefabRegistry] Curated model '{def.Id}' could not find mesh(es) [{string.Join(", ", def.MeshNames)}] in '{def.SourceRelativePath}'.");
                    continue;
                }

                RegisterBuiltPrefab(scene, members, def, iconCacheDir);
            }

            // 3. Auto-discover any extra user-added .obj / .fbx / .blend files (with optional .prefab.json sidecar!)
            if (PrefabLoaderPlugin.AutoDiscoverUnknownModels == null || PrefabLoaderPlugin.AutoDiscoverUnknownModels.Value)
            {
                AutoDiscoverAdditionalModels(rootDir, consumedModelFiles, GetOrLoadScene, iconCacheDir);
            }

            PrefabIconGenerator.ShutdownRig();
            _loaded = true;
            _injectedIntoGameCatalogs = false;

            // Inject immediately if game catalogs are already loaded, otherwise gameplay scene load will trigger it
            TryInjectIntoGameCatalogs();

            PrefabLoaderPlugin.Log?.LogInfo(
                $"[PrefabRegistry] Ready: {_all.Count} custom prefabs loaded " +
                $"({_all.Count(e => e.GarbageComponent != null)} SmallItem, {_all.Count(e => e.HeavyComponent != null)} HeavyItem) from '{rootDir}'.");

            Changed?.Invoke();
        }

        private static void AutoDiscoverAdditionalModels(
            string rootDir,
            HashSet<string> consumedFiles,
            Func<string, string, ParsedModelScene> loadScene,
            string iconCacheDir)
        {
            string[] allFiles;
            try
            {
                allFiles = Directory.GetFiles(rootDir, "*.*", SearchOption.AllDirectories);
            }
            catch
            {
                return;
            }

            foreach (string file in allFiles)
            {
                string full = Path.GetFullPath(file);
                if (full.IndexOf(".blend_cache", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    full.IndexOf(".icon_cache", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                if (consumedFiles.Contains(full)) continue;

                string ext = Path.GetExtension(full).ToLowerInvariant();
                if (ext != ".obj" && ext != ".fbx" && ext != ".blend") continue;

                string relToRoot = full.Substring(rootDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string[] segs = relToRoot.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
                string packName = segs.Length > 1 ? segs[0] : "custom";
                string packDir = segs.Length > 1 ? Path.Combine(rootDir, packName) : rootDir;

                var scene = loadScene(full, packDir);
                if (scene == null || scene.Nodes.Count == 0) continue;

                // Check for optional <file>.prefab.json sidecar
                string sidecarPath = Path.ChangeExtension(full, ".prefab.json");
                if (File.Exists(sidecarPath))
                {
                    try
                    {
                        var manifest = JsonConvert.DeserializeObject<SidecarPrefabManifest>(File.ReadAllText(sidecarPath));
                        if (manifest?.models != null && manifest.models.Count > 0)
                        {
                            foreach (var entry in manifest.models)
                            {
                                var def = ConvertSidecarEntry(entry, packName, relToRoot);
                                var members = SelectMeshNodes(scene, def.MeshNames);
                                if (members.Count > 0)
                                    RegisterBuiltPrefab(scene, members, def, iconCacheDir);
                            }
                            continue;
                        }
                    }
                    catch (Exception ex)
                    {
                        PrefabLoaderPlugin.Log?.LogWarning($"[PrefabRegistry] Sidecar parse error '{sidecarPath}': {ex.Message}");
                    }
                }

                // Zero-config heuristic: if <= 12 distinct meshes with distinct names, register each; otherwise whole model as 1 prefab
                if (scene.Nodes.Count > 1 && scene.Nodes.Count <= 12)
                {
                    foreach (var node in scene.Nodes)
                    {
                        var def = CreateAutoDefinition(packName, relToRoot, node.Name, new[] { node.Name }, node.ComputeBounds());
                        RegisterBuiltPrefab(scene, new List<ParsedMeshNode> { node }, def, iconCacheDir);
                    }
                }
                else
                {
                    Bounds combined = scene.Nodes[0].ComputeBounds();
                    for (int i = 1; i < scene.Nodes.Count; i++)
                        combined.Encapsulate(scene.Nodes[i].ComputeBounds());

                    string stem = Path.GetFileNameWithoutExtension(full);
                    var def = CreateAutoDefinition(packName, relToRoot, stem, new[] { "*" }, combined);
                    RegisterBuiltPrefab(scene, scene.Nodes, def, iconCacheDir);
                }
            }
        }

        private static ModelDefinition CreateAutoDefinition(string packName, string relPath, string rawName, string[] meshNames, Bounds bounds)
        {
            string pretty = HumanizeName(rawName);
            float maxDim = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            bool isHeavy = maxDim >= 0.65f && maxDim <= 8f;

            string baseId = "auto_" + SanitizeId($"{packName}_{rawName}");
            string id = baseId;
            int suffix = 2;
            while (_byId.ContainsKey(id)) id = $"{baseId}_{suffix++}";

            return new ModelDefinition
            {
                Id = id,
                PackName = packName,
                SourceRelativePath = relPath,
                MeshNames = meshNames,
                DisplayName = EnsureUniqueDisplayName(pretty),
                Kind = isHeavy ? PrefabKind.HeavyItem : PrefabKind.SmallItem,
                BaseValue = isHeavy ? 65 : 22,
                Rarity = ItemRarity.AzBulunur,
                MassKg = isHeavy ? Mathf.Clamp(maxDim * 8f, 3f, 25f) : Mathf.Clamp(maxDim * 2.5f, 0.25f, 2.5f),
                TargetMaxSizeMeters = isHeavy ? Mathf.Clamp(maxDim, 0.7f, 1.8f) : Mathf.Clamp(maxDim > 3f ? 0.30f : maxDim, 0.14f, 0.42f),
                LootCategory = PileDigLoot.Home,
                HeavyCategory = PileDigLoot.HOther,
                Profiles = new[] { "mahalle", "antika" },
                SpawnWeight = 0.75f,
                Cleanable = true,
                Repairable = false,
                ScrapComposition = new List<ScrapPartDef> { new ScrapPartDef(ScrapMaterial.Karisik, 100f) }
            };
        }

        private static ModelDefinition ConvertSidecarEntry(SidecarModelEntry e, string packName, string relPath)
        {
            var def = new ModelDefinition
            {
                Id = string.IsNullOrWhiteSpace(e.id) ? "custom_" + SanitizeId(e.displayName ?? relPath) : e.id.Trim(),
                PackName = packName,
                SourceRelativePath = relPath,
                MeshNames = (e.meshNames != null && e.meshNames.Length > 0) ? e.meshNames : new[] { "*" },
                DisplayName = string.IsNullOrWhiteSpace(e.displayName) ? HumanizeName(Path.GetFileNameWithoutExtension(relPath)) : e.displayName.Trim(),
                Kind = string.Equals(e.kind, "HeavyItem", StringComparison.OrdinalIgnoreCase) ? PrefabKind.HeavyItem : PrefabKind.SmallItem,
                BaseValue = Mathf.Max(1, e.baseValue),
                Rarity = ParseRarity(e.rarity),
                MassKg = Mathf.Max(0.1f, e.massKg),
                TargetMaxSizeMeters = Mathf.Max(0f, e.targetMaxSizeMeters),
                ScaleMultiplier = e.scaleMultiplier > 0f ? e.scaleMultiplier : 1f,
                RotationOffsetEuler = (e.rotationOffsetEuler != null && e.rotationOffsetEuler.Length == 3)
                    ? new Vector3(e.rotationOffsetEuler[0], e.rotationOffsetEuler[1], e.rotationOffsetEuler[2])
                    : Vector3.zero,
                LootCategory = string.IsNullOrWhiteSpace(e.lootCategory) ? PileDigLoot.Home : e.lootCategory,
                HeavyCategory = string.IsNullOrWhiteSpace(e.heavyCategory) ? PileDigLoot.HOther : e.heavyCategory,
                Profiles = (e.profiles != null && e.profiles.Length > 0) ? e.profiles : new[] { "mahalle" },
                SpawnWeight = Mathf.Max(0.05f, e.spawnWeight),
                Cleanable = e.cleanable,
                Repairable = e.repairable,
                CollectionStars = Mathf.Clamp(e.collectionStars, 0, 5),
                CollectionHiddenValue = e.collectionHiddenValue,
                CollectionLore = e.collectionLore ?? ""
            };

            if (e.scrap != null && e.scrap.Count > 0)
            {
                foreach (var kv in e.scrap)
                {
                    if (Enum.TryParse<ScrapMaterial>(kv.Key, true, out var sm) && kv.Value > 0f)
                        def.ScrapComposition.Add(new ScrapPartDef(sm, kv.Value));
                }
            }
            if (def.ScrapComposition.Count == 0)
                def.ScrapComposition.Add(new ScrapPartDef(ScrapMaterial.Karisik, 100f));

            return def;
        }

        private static void RegisterBuiltPrefab(
            ParsedModelScene scene,
            List<ParsedMeshNode> members,
            ModelDefinition def,
            string iconCacheDir)
        {
            if (_byId.ContainsKey(def.Id)) return;

            var template = PrefabBuilder.BuildPrefabTemplate(_templateRoot.transform, scene, members, def, out var sortedDims);
            if (template == null) return;

            Sprite icon = PrefabIconGenerator.GetOrRenderIcon(def.Id, def.DisplayName, template, iconCacheDir);

            var entry = new LoadedPrefabEntry
            {
                Definition = def,
                Template = template,
                GarbageComponent = template.GetComponent<GarbageItem>(),
                HeavyComponent = template.GetComponent<HeavyItem>(),
                Icon = icon,
                SortedDimensionsMeters = sortedDims,
                SourceFormat = scene.SourceFormat,
                SourceFullPath = scene.SourcePath
            };

            _all.Add(entry);
            _byId[def.Id] = entry;
            _byDisplayName[def.DisplayName] = entry;
        }

        public static void TryInjectIntoGameCatalogs()
        {
            if (!_loaded || _all.Count == 0) return;

            bool injectLoot = PrefabLoaderPlugin.InjectIntoDumpsters == null || PrefabLoaderPlugin.InjectIntoDumpsters.Value;
            if (!injectLoot) return;

            int smallAdded = 0;
            int heavyAdded = 0;

            // 1. Inject SmallItem prefabs into YeniGanimetSet.Instance
            var yeni = YeniGanimetSet.Instance;
            if (yeni != null && yeni.entries != null)
            {
                var existingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in yeni.entries)
                {
                    if (e?.item != null && !string.IsNullOrEmpty(e.item.displayName))
                        existingNames.Add(e.item.displayName);
                }

                foreach (var loaded in _all)
                {
                    if (loaded.GarbageComponent == null) continue;
                    if (existingNames.Contains(loaded.Definition.DisplayName)) continue;

                    yeni.entries.Add(new YeniGanimetSet.Entry
                    {
                        item = loaded.GarbageComponent,
                        grup = "CUSTOM",
                        kategori = loaded.Definition.LootCategory,
                        agirlik = Mathf.Max(0.1f, loaded.Definition.SpawnWeight),
                        profiller = new List<string>(loaded.Definition.Profiles ?? new[] { "mahalle" }),
                        carpan = 1f,
                        not = loaded.Definition.Repairable ? "test" : ""
                    });
                    existingNames.Add(loaded.Definition.DisplayName);
                    smallAdded++;
                }

                if (smallAdded > 0)
                {
                    _yeniByNameField?.SetValue(null, null);
                    _productMapField?.SetValue(null, null);
                    _toteSetByNameField?.SetValue(null, null);
                    _temizlikSetAdField?.SetValue(null, null);
                    _storageSetField?.SetValue(null, null);
                }
            }

            // 2. Inject HeavyItem prefabs into AgirEsyaKatalog.Instance & DumpsterHeavyLoot
            var agir = AgirEsyaKatalog.Instance;
            if (agir != null && agir.esyalar != null)
            {
                var existingHeavy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var k in agir.esyalar)
                {
                    if (k?.prefab != null) existingHeavy.Add(k.prefab.name);
                }

                foreach (var loaded in _all)
                {
                    if (loaded.HeavyComponent == null || loaded.Template == null) continue;
                    if (existingHeavy.Contains(loaded.Template.name)) continue;

                    int scrapEst = Mathf.Max(5, Mathf.RoundToInt(loaded.Definition.MassKg * 1.5f));
                    agir.esyalar.Add(new AgirEsyaKatalog.Kayit
                    {
                        ad = loaded.Definition.DisplayName,
                        prefab = loaded.Template,
                        piyasa = loaded.Definition.BaseValue,
                        cikis = loaded.Definition.BaseValue,
                        hurda = scrapEst,
                        kutle = loaded.Definition.MassKg
                    });
                    existingHeavy.Add(loaded.Template.name);
                    heavyAdded++;
                }

                if (heavyAdded > 0)
                {
                    _agirAdField?.SetValue(null, null);
                    _agirPrefabField?.SetValue(null, null);
                    _pileOrtakField?.SetValue(null, null);
                    _pileOrtakBoyutField?.SetValue(null, null);
                }
            }

            // Also add compact heavy items (<= 1.3m, <= 30kg, non-collection) to DumpsterHeavyLoot
            var dhl = DumpsterHeavyLoot.Get();
            if (dhl != null)
            {
                var poolList = dhl.pool != null ? new List<HeavyItem>(dhl.pool) : new List<HeavyItem>();
                var inPool = new HashSet<string>(poolList.Where(h => h != null).Select(h => h.name), StringComparer.OrdinalIgnoreCase);
                bool poolChanged = false;

                foreach (var loaded in _all)
                {
                    if (loaded.HeavyComponent == null || loaded.Template == null) continue;
                    if (loaded.Definition.CollectionStars > 0) continue;
                    if (loaded.Definition.MassKg > 30f || loaded.SortedDimensionsMeters.z > 1.35f) continue;
                    if (inPool.Contains(loaded.Template.name)) continue;

                    poolList.Add(loaded.HeavyComponent);
                    inPool.Add(loaded.Template.name);
                    poolChanged = true;
                }

                if (poolChanged)
                {
                    dhl.pool = poolList.ToArray();
                }
            }

            if ((smallAdded > 0 || heavyAdded > 0) && !_injectedIntoGameCatalogs)
            {
                _injectedIntoGameCatalogs = true;
                PrefabLoaderPlugin.Log?.LogInfo(
                    $"[PrefabRegistry] Injected {smallAdded} small items into YeniGanimetSet and {heavyAdded} heavy items into AgirEsyaKatalog.");
            }
        }

        /// <summary>
        /// Spawns a live instance of a loaded custom prefab directly in front of the player camera.
        /// </summary>
        public static GameObject SpawnInFrontOfPlayer(LoadedPrefabEntry entry)
        {
            if (entry == null || entry.Template == null) return null;
            Camera cam = Camera.main;
            if (cam == null) return null;

            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            float dist = entry.HeavyComponent != null ? 1.85f : 1.15f;
            Vector3 spawnPos = cam.transform.position + fwd * dist;
            if (Physics.Raycast(spawnPos + Vector3.up * 1.2f, Vector3.down, out var hit, 6f, -1, QueryTriggerInteraction.Ignore))
            {
                float lift = entry.HeavyComponent != null ? 0.05f : Mathf.Max(0.12f, entry.SortedDimensionsMeters.y * 0.55f);
                spawnPos = hit.point + Vector3.up * lift;
            }

            Quaternion rot = Quaternion.LookRotation(-fwd, Vector3.up);
            var inst = UnityEngine.Object.Instantiate(entry.Template, spawnPos, rot);
            inst.transform.SetParent(null, true);
            inst.SetActive(true);

            if (entry.HeavyComponent != null)
            {
                inst.name = entry.Template.name;
                RuntimeHeavyItem.Mark(inst, entry.Template.name);
                HeavyItem.YeniUrun(inst);
                var rb = inst.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = false;
                    rb.useGravity = true;
                    rb.WakeUp();
                }
            }
            else if (entry.GarbageComponent != null)
            {
                inst.name = entry.Template.name + " (spawn)";
                var gi = inst.GetComponent<GarbageItem>();
                if (gi != null)
                {
                    gi.despawnSeconds = 0f; // Keep player-spawned test items from despawning
                    gi.Activate();
                }
                var rb = inst.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = false;
                    rb.useGravity = true;
                    rb.WakeUp();
                }
            }

            return inst;
        }

        private static List<ParsedMeshNode> SelectMeshNodes(ParsedModelScene scene, string[] meshNames)
        {
            var result = new List<ParsedMeshNode>();
            if (meshNames == null || meshNames.Length == 0 || (meshNames.Length == 1 && meshNames[0] == "*"))
            {
                result.AddRange(scene.Nodes);
                return result;
            }

            var wanted = new HashSet<string>(meshNames, StringComparer.OrdinalIgnoreCase);
            foreach (var node in scene.Nodes)
            {
                if (wanted.Contains(node.Name))
                    result.Add(node);
            }
            return result;
        }

        private static void EnsureTemplateRoot()
        {
            if (_templateRoot == null)
            {
                _templateRoot = new GameObject("DDS_PrefabLoader_Templates");
                UnityEngine.Object.DontDestroyOnLoad(_templateRoot);
                _templateRoot.SetActive(false);
            }
        }

        private static void ClearLoadedTemplates()
        {
            foreach (var e in _all)
            {
                if (e.Template != null)
                    UnityEngine.Object.Destroy(e.Template);
            }
            _all.Clear();
            _byId.Clear();
            _byDisplayName.Clear();
            MaterialResolver.ClearCaches();
            PrefabIconGenerator.ClearMemory();
            _loaded = false;
            _injectedIntoGameCatalogs = false;
        }

        private static string EnsureUniqueDisplayName(string name)
        {
            if (!_byDisplayName.ContainsKey(name)) return name;
            int n = 2;
            while (_byDisplayName.ContainsKey($"{name} #{n}")) n++;
            return $"{name} #{n}";
        }

        private static string HumanizeName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Custom Item";
            string s = raw.Replace('_', ' ').Replace('-', ' ').Replace('.', ' ');
            if (s.StartsWith("SM ", StringComparison.OrdinalIgnoreCase)) s = s.Substring(3);
            string[] parts = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i];
                if (p.Length > 0)
                    parts[i] = char.ToUpper(p[0], CultureInfo.InvariantCulture) + p.Substring(1);
            }
            return string.Join(" ", parts);
        }

        private static string SanitizeId(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "item";
            var chars = new List<char>(s.Length);
            foreach (char c in s.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c)) chars.Add(c);
                else if (chars.Count > 0 && chars[chars.Count - 1] != '_') chars.Add('_');
            }
            return new string(chars.ToArray()).Trim('_');
        }

        private static ItemRarity ParseRarity(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return ItemRarity.AzBulunur;
            switch (raw.Trim().ToLowerInvariant())
            {
                case "common":
                case "yaygin": return ItemRarity.Yaygin;
                case "uncommon":
                case "azbulunur": return ItemRarity.AzBulunur;
                case "rare":
                case "nadir": return ItemRarity.Nadir;
                case "veryrare":
                case "epic":
                case "coknadir": return ItemRarity.CokNadir;
                case "legendary":
                case "efsane": return ItemRarity.Efsane;
                default:
                    return Enum.TryParse<ItemRarity>(raw, true, out var r) ? r : ItemRarity.AzBulunur;
            }
        }
    }
}
