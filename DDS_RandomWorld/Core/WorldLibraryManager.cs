using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DDS.SaveSystem;
using DDS_ModFramework.World;
using UnityEngine;

namespace DDS_RandomWorld.Core
{
    /// <summary>
    /// Manages the player's persistent Saved Worlds library (stored globally alongside DDS saves
    /// so any saved world can be previewed and visited later across sessions).
    /// </summary>
    public static class WorldLibraryManager
    {
        private static readonly List<WorldBlueprint> _savedWorlds = new List<WorldBlueprint>();
        private static bool _loaded;

        public static event Action Changed;

        public static IReadOnlyList<WorldBlueprint> SavedWorlds
        {
            get
            {
                EnsureLoaded();
                return _savedWorlds;
            }
        }

        private static string LibraryPath
        {
            get
            {
                try
                {
                    string dir = SaveManager.DataFolder("RandomWorld");
                    Directory.CreateDirectory(dir);
                    return Path.Combine(dir, "saved_worlds.json");
                }
                catch
                {
                    string dir = RandomWorldPlugin.PluginDir ?? Application.persistentDataPath;
                    Directory.CreateDirectory(dir);
                    return Path.Combine(dir, "saved_worlds.json");
                }
            }
        }

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _savedWorlds.Clear();

            try
            {
                string path = LibraryPath;
                if (!File.Exists(path) && File.Exists(path + ".bak"))
                    path += ".bak";

                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        var file = JsonUtility.FromJson<SavedWorldsFile>(json);
                        if (file?.worlds != null)
                        {
                            foreach (var w in file.worlds)
                            {
                                if (w == null || w.isVanilla) continue;
                                if (string.IsNullOrWhiteSpace(w.id))
                                    w.id = MakeBlueprintId(w);
                                if (string.IsNullOrWhiteSpace(w.name))
                                    w.name = WorldNameGenerator.Generate(w.seed, w.ResolvedBiome);
                                _savedWorlds.Add(w);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                RandomWorldPlugin.Log?.LogWarning($"[WorldLibrary] Failed reading saved worlds: {ex.Message}");
            }
        }

        public static void Persist()
        {
            try
            {
                string path = LibraryPath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                var file = new SavedWorldsFile
                {
                    version = 1,
                    worlds = _savedWorlds.Select(w => w.Clone()).ToList()
                };

                string json = JsonUtility.ToJson(file, prettyPrint: true);
                if (File.Exists(path))
                {
                    File.Copy(path, path + ".bak", overwrite: true);
                }
                File.WriteAllText(path, json);
            }
            catch (Exception ex)
            {
                RandomWorldPlugin.Log?.LogError($"[WorldLibrary] Failed saving worlds library: {ex}");
            }
        }

        public static bool IsSaved(WorldBlueprint candidate)
        {
            if (candidate == null || candidate.isVanilla) return true;
            EnsureLoaded();
            return FindMatching(candidate) != null;
        }

        public static WorldBlueprint FindById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            if (string.Equals(id, "vanilla", StringComparison.OrdinalIgnoreCase))
                return WorldBlueprintDefaults.CreateVanilla();

            EnsureLoaded();
            return _savedWorlds.FirstOrDefault(w => string.Equals(w.id, id, StringComparison.OrdinalIgnoreCase));
        }

        public static WorldBlueprint FindMatching(WorldBlueprint candidate)
        {
            if (candidate == null) return null;
            EnsureLoaded();
            return _savedWorlds.FirstOrDefault(w =>
                w.seed == candidate.seed &&
                w.biome == candidate.biome &&
                w.sizePreset == candidate.sizePreset &&
                w.relief == candidate.relief);
        }

        public static WorldBlueprint SaveBlueprint(WorldBlueprint candidate, out bool updatedExisting)
        {
            EnsureLoaded();
            updatedExisting = false;
            if (candidate == null || candidate.isVanilla) return null;

            string cleanName = string.IsNullOrWhiteSpace(candidate.name)
                ? WorldNameGenerator.Generate(candidate.seed, candidate.ResolvedBiome)
                : candidate.name.Trim();

            var existing = FindMatching(candidate);
            if (existing != null)
            {
                existing.name = cleanName;
                updatedExisting = true;
                Persist();
                NotifyChanged();
                return existing;
            }

            var copy = candidate.Clone();
            copy.name = cleanName;
            copy.isVanilla = false;
            copy.id = MakeBlueprintId(copy);
            copy.createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

            _savedWorlds.Insert(0, copy);
            Persist();
            NotifyChanged();
            return copy;
        }

        public static bool DeleteWorld(string id)
        {
            EnsureLoaded();
            int removed = _savedWorlds.RemoveAll(w => string.Equals(w.id, id, StringComparison.OrdinalIgnoreCase));
            if (removed > 0)
            {
                Persist();
                NotifyChanged();
                return true;
            }
            return false;
        }

        public static WorldBlueprint CreateRandomDraft(WorldBiome biome = WorldBiome.Auto, WorldSizePreset size = WorldSizePreset.Standard, TerrainRelief relief = TerrainRelief.Rolling)
        {
            int seed = new System.Random(Environment.TickCount ^ Guid.NewGuid().GetHashCode()).Next(100000, 99999999);
            var bp = new WorldBlueprint
            {
                seed = seed,
                biome = (int)biome,
                sizePreset = (int)size,
                relief = (int)relief,
                isVanilla = false
            };
            bp.name = WorldNameGenerator.Generate(seed, bp.ResolvedBiome);
            bp.id = MakeBlueprintId(bp);
            return bp;
        }

        public static string MakeBlueprintId(WorldBlueprint bp)
        {
            if (bp == null || bp.isVanilla) return "vanilla";
            return $"w_{bp.seed}_{bp.biome}_{bp.sizePreset}_{bp.relief}";
        }

        private static void NotifyChanged()
        {
            Changed?.Invoke();
            WorldTravelRegistry.NotifySavedWorldsChanged();
        }
    }
}
