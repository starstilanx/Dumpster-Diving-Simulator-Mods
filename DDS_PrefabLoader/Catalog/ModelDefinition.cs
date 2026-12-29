using System;
using System.Collections.Generic;
using UnityEngine;

namespace DDS_PrefabLoader.Catalog
{
    public enum PrefabKind
    {
        SmallItem, // GarbageItem -> dumpsters, bags, totes, flea market, cleaning/repair bench
        HeavyItem  // HeavyItem   -> carryable, vehicle cargo, dumpsters/street, online/flea/door/scrap sales
    }

    public sealed class ScrapPartDef
    {
        public ScrapMaterial Material;
        public float Percent;

        public ScrapPartDef() { }
        public ScrapPartDef(ScrapMaterial material, float percent)
        {
            Material = material;
            Percent = percent;
        }
    }

    /// <summary>
    /// Full gameplay specification for a single custom 3D prefab loaded from an OBJ, FBX, or BLEND file.
    /// </summary>
    public sealed class ModelDefinition
    {
        public string Id;
        public string PackName;
        public string SourceRelativePath; // Relative to CustomPrefabs/<PackName>/
        public string[] MeshNames;        // Exact mesh node name(s) inside the model, or ["*"] for entire file
        public string DisplayName;
        public PrefabKind Kind = PrefabKind.SmallItem;

        public int BaseValue = 15;
        public ItemRarity Rarity = ItemRarity.AzBulunur;
        public float MassKg = 0.8f;

        /// <summary>
        /// If > 0, uniformly scales the model so its largest dimension equals this value in meters.
        /// </summary>
        public float TargetMaxSizeMeters = 0f;
        public float ScaleMultiplier = 1f;
        public Vector3 RotationOffsetEuler = Vector3.zero;

        /// <summary>
        /// PileDigLoot item category (e.g. PileDigLoot.Home, PileDigLoot.Electronics, PileDigLoot.Paper, PileDigLoot.Tools).
        /// </summary>
        public string LootCategory = PileDigLoot.Home;

        /// <summary>
        /// PileDigLoot heavy category (e.g. PileDigLoot.HFurniture, PileDigLoot.HYard, PileDigLoot.HOther).
        /// </summary>
        public string HeavyCategory = PileDigLoot.HOther;

        /// <summary>
        /// YeniGanimetSet profile IDs: "mahalle", "market", "eczane", "elektronik", "hirdavat", "motel", "ofis", "antika".
        /// </summary>
        public string[] Profiles = { "mahalle" };

        public float SpawnWeight = 1.0f;
        public bool Cleanable = true;
        public bool Repairable = false;

        /// <summary>
        /// Optional CollectionItem fields for rare HeavyItem curiosities (0 = not a collection item).
        /// </summary>
        public int CollectionStars = 0;
        public int CollectionHiddenValue = 0;
        public string CollectionLore = "";

        public List<ScrapPartDef> ScrapComposition = new List<ScrapPartDef>();
    }

    /// <summary>
    /// Optional JSON sidecar format (<model>.prefab.json) so players can customize or define
    /// values for any newly dropped .obj, .fbx, or .blend model without recompiling.
    /// </summary>
    [Serializable]
    public sealed class SidecarPrefabManifest
    {
        public List<SidecarModelEntry> models = new List<SidecarModelEntry>();
    }

    [Serializable]
    public sealed class SidecarModelEntry
    {
        public string id;
        public string displayName;
        public string[] meshNames;
        public string kind; // "SmallItem" or "HeavyItem"
        public int baseValue = 20;
        public string rarity = "AzBulunur"; // Yaygin, AzBulunur, Nadir, CokNadir, Efsane
        public float massKg = 1.0f;
        public float targetMaxSizeMeters = 0f;
        public float scaleMultiplier = 1f;
        public float[] rotationOffsetEuler;
        public string lootCategory;
        public string heavyCategory;
        public string[] profiles;
        public float spawnWeight = 1.0f;
        public bool cleanable = true;
        public bool repairable = false;
        public int collectionStars = 0;
        public int collectionHiddenValue = 0;
        public string collectionLore;
        public Dictionary<string, float> scrap;
    }

    /// <summary>
    /// Runtime record of a loaded and built prefab template.
    /// </summary>
    public sealed class LoadedPrefabEntry
    {
        public ModelDefinition Definition;
        public GameObject Template;
        public GarbageItem GarbageComponent;
        public HeavyItem HeavyComponent;
        public Sprite Icon;
        public Vector3 SortedDimensionsMeters;
        public string SourceFormat;
        public string SourceFullPath;
    }
}
