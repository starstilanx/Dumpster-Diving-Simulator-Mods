using System;
using System.Collections.Generic;

namespace DDS_RandomWorld.Core
{
    public enum WorldBiome
    {
        Auto = 0,
        CoastalHarbor = 1,
        HighlandValley = 2,
        TwinCoves = 3,
        IndustrialBasin = 4,
        CanyonMesa = 5
    }

    public enum WorldSizePreset
    {
        Compact = 0,   // 5x5 organic blocks
        Standard = 1,  // 6x6 organic blocks
        Sprawling = 2  // 7x6 organic blocks
    }

    public enum TerrainRelief
    {
        Gentle = 0,
        Rolling = 1,
        Dramatic = 2
    }

    /// <summary>
    /// Persistent recipe for a specific procedural world (or Vanilla Island) that can be
    /// previewed in the Tablet World Atlas, saved for later, and visited anytime.
    /// </summary>
    [Serializable]
    public sealed class WorldBlueprint
    {
        public string id = "";
        public string name = "Pinecrest Cove";
        public int seed = 0;
        public int biome = (int)WorldBiome.Auto;
        public int sizePreset = (int)WorldSizePreset.Standard;
        public int relief = (int)TerrainRelief.Rolling;
        public string createdAt = "";
        public bool isVanilla = false;

        public WorldBiome BiomeEnum
        {
            get => (WorldBiome)UnityEngine.Mathf.Clamp(biome, 0, 5);
            set => biome = (int)value;
        }

        public WorldSizePreset SizeEnum
        {
            get => (WorldSizePreset)UnityEngine.Mathf.Clamp(sizePreset, 0, 2);
            set => sizePreset = (int)value;
        }

        public TerrainRelief ReliefEnum
        {
            get => (TerrainRelief)UnityEngine.Mathf.Clamp(relief, 0, 2);
            set => relief = (int)value;
        }

        public WorldBiome ResolvedBiome
        {
            get
            {
                if (BiomeEnum != WorldBiome.Auto) return BiomeEnum;
                int hash = Math.Abs(seed * 73856093 ^ 19349663);
                return (WorldBiome)(1 + (hash % 5));
            }
        }

        public WorldBlueprint Clone()
        {
            return new WorldBlueprint
            {
                id = id,
                name = name,
                seed = seed,
                biome = biome,
                sizePreset = sizePreset,
                relief = relief,
                createdAt = createdAt,
                isVanilla = isVanilla
            };
        }

        public string GetSubtitle()
        {
            if (isVanilla) return "Original Island • Default Map";
            return $"{BiomeDisplayName(ResolvedBiome)} • {SizeDisplayName(SizeEnum)} • {ReliefDisplayName(ReliefEnum)}";
        }

        public static string BiomeDisplayName(WorldBiome b)
        {
            switch (b)
            {
                case WorldBiome.CoastalHarbor: return "Coastal Harbor";
                case WorldBiome.HighlandValley: return "Highland Valley";
                case WorldBiome.TwinCoves: return "Twin Coves";
                case WorldBiome.IndustrialBasin: return "Industrial Basin";
                case WorldBiome.CanyonMesa: return "Canyon Mesa";
                default: return "Auto Biome";
            }
        }

        public static string SizeDisplayName(WorldSizePreset s)
        {
            switch (s)
            {
                case WorldSizePreset.Compact: return "Compact";
                case WorldSizePreset.Sprawling: return "Sprawling";
                default: return "Standard";
            }
        }

        public static string ReliefDisplayName(TerrainRelief r)
        {
            switch (r)
            {
                case TerrainRelief.Gentle: return "Gentle";
                case TerrainRelief.Dramatic: return "Dramatic";
                default: return "Rolling";
            }
        }
    }

    /// <summary>
    /// Per-save-slot state persisted via DDS_ModFramework.Save.ModSaveRegistry.
    /// </summary>
    [Serializable]
    public sealed class RandomWorldSaveData
    {
        public int generatorVersion = 2;
        public int seed = 0;
        public float townSize = 600f;
        public float blockSize = 84f;
        public bool isProceduralWorld = false;
        public string activeWorldId = "vanilla";
        public string activeWorldName = "Vanilla Island";
        public int biome = (int)WorldBiome.Auto;
        public int sizePreset = (int)WorldSizePreset.Standard;
        public int relief = (int)TerrainRelief.Rolling;

        public WorldBlueprint ToActiveBlueprint()
        {
            if (!isProceduralWorld || seed == 0)
            {
                return WorldBlueprintDefaults.CreateVanilla();
            }

            return new WorldBlueprint
            {
                id = string.IsNullOrWhiteSpace(activeWorldId) ? $"seed_{seed}" : activeWorldId,
                name = string.IsNullOrWhiteSpace(activeWorldName)
                    ? WorldNameGenerator.Generate(seed, (WorldBiome)biome)
                    : activeWorldName,
                seed = seed,
                biome = biome,
                sizePreset = sizePreset,
                relief = relief,
                isVanilla = false
            };
        }

        public void ApplyBlueprint(WorldBlueprint bp)
        {
            if (bp == null || bp.isVanilla)
            {
                isProceduralWorld = false;
                activeWorldId = "vanilla";
                activeWorldName = "Vanilla Island";
                return;
            }

            generatorVersion = 2;
            seed = bp.seed;
            biome = bp.biome;
            sizePreset = bp.sizePreset;
            relief = bp.relief;
            activeWorldId = string.IsNullOrWhiteSpace(bp.id) ? $"seed_{bp.seed}" : bp.id;
            activeWorldName = string.IsNullOrWhiteSpace(bp.name)
                ? WorldNameGenerator.Generate(bp.seed, bp.ResolvedBiome)
                : bp.name;
            isProceduralWorld = true;
        }
    }

    [Serializable]
    public sealed class SavedWorldsFile
    {
        public int version = 1;
        public List<WorldBlueprint> worlds = new List<WorldBlueprint>();
    }

    public static class WorldBlueprintDefaults
    {
        public static WorldBlueprint CreateVanilla()
        {
            return new WorldBlueprint
            {
                id = "vanilla",
                name = "Vanilla Island",
                seed = 0,
                biome = (int)WorldBiome.CoastalHarbor,
                sizePreset = (int)WorldSizePreset.Standard,
                relief = (int)TerrainRelief.Rolling,
                createdAt = "Original",
                isVanilla = true
            };
        }
    }

    public static class WorldNameGenerator
    {
        private static readonly string[] CoastalPrefixes = { "Harbor", "Cedar", "Pine", "Salt", "Drift", "Bay", "Gull", "Tide", "Beacon", "Coral" };
        private static readonly string[] CoastalSuffixes = { "Cove", "Bay", "Harbor", "Point", "Landing", "Sound", "Port", "Haven" };

        private static readonly string[] HighlandPrefixes = { "Timber", "Alder", "Pinecrest", "Spruce", "Silver", "Mist", "Eagle", "Summit", "Oak", "Frost" };
        private static readonly string[] HighlandSuffixes = { "Valley", "Ridge", "Hollow", "Glen", "Springs", "Falls", "Pass", "Heights" };

        private static readonly string[] CovePrefixes = { "Twin", "Emerald", "Shell", "Anchor", "Breeze", "Pelican", "Marina", "Lagoon", "Kelp", "Wave" };
        private static readonly string[] CoveSuffixes = { "Coves", "Inlet", "Key", "Shores", "Isle", "Atoll", "Reach", "Strait" };

        private static readonly string[] IndustrialPrefixes = { "Iron", "Foundry", "Rust", "Steel", "Dock", "Mill", "Copper", "Quarry", "Freight", "Forge" };
        private static readonly string[] IndustrialSuffixes = { "Basin", "Works", "Flats", "Yard", "Crossing", "Port", "Junction", "Depot" };

        private static readonly string[] MesaPrefixes = { "Redrock", "Amber", "Copper", "Dusty", "Sun", "Ochre", "Canyon", "Sandstone", "Juniper", "Gold" };
        private static readonly string[] MesaSuffixes = { "Mesa", "Bluff", "Rim", "Butte", "Gorge", "Terrace", "Springs", "Gulch" };

        public static string Generate(int seed, WorldBiome biome)
        {
            WorldBiome resolved = biome == WorldBiome.Auto
                ? (WorldBiome)(1 + (Math.Abs(seed * 73856093 ^ 19349663) % 5))
                : biome;

            var rng = new System.Random(seed ^ 0x4E1B29);
            string[] prefixes;
            string[] suffixes;
            switch (resolved)
            {
                case WorldBiome.HighlandValley:
                    prefixes = HighlandPrefixes; suffixes = HighlandSuffixes; break;
                case WorldBiome.TwinCoves:
                    prefixes = CovePrefixes; suffixes = CoveSuffixes; break;
                case WorldBiome.IndustrialBasin:
                    prefixes = IndustrialPrefixes; suffixes = IndustrialSuffixes; break;
                case WorldBiome.CanyonMesa:
                    prefixes = MesaPrefixes; suffixes = MesaSuffixes; break;
                default:
                    prefixes = CoastalPrefixes; suffixes = CoastalSuffixes; break;
            }

            string pre = prefixes[rng.Next(prefixes.Length)];
            string suf = suffixes[rng.Next(suffixes.Length)];
            return $"{pre} {suf}";
        }
    }
}
