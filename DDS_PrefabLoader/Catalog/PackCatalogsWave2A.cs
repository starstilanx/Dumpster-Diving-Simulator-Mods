using System.Collections.Generic;
using UnityEngine;

namespace DDS_PrefabLoader.Catalog
{
    /// <summary>
    /// Curated per-model definitions (Wave 2A): Antiques, Lamps, Arcade Cabinets, Retro PC/Keyboards,
    /// Air Conditioner, Ammo Boxes, Chinese Restaurant, Perfumes, Office Assets, Utensils & Kitchen Set 03.
    /// </summary>
    internal static class PackCatalogsWave2A
    {
        private static List<ScrapPartDef> Comp(params (ScrapMaterial mat, float pct)[] parts)
        {
            var list = new List<ScrapPartDef>(parts.Length);
            for (int i = 0; i < parts.Length; i++)
                list.Add(new ScrapPartDef(parts[i].mat, parts[i].pct));
            return list;
        }

        public static void AddAll(List<ModelDefinition> list)
        {
            AddKeroseneDeskLamps(list);
            AddRailroadOilLamps(list);
            AddAntiqueGlobe(list);
            AddArcadeCabinets(list);
            AddOldPc(list);
            AddKeyboardSet(list);
            AddAirConditioner(list);
            AddAmmoBoxes(list);
            AddChineseRestaurant(list);
            AddPerfumePack(list);
            AddOfficeAssets(list);
            AddUtensilsClutter(list);
            AddKitchenSet03(list);
            AddIndustrialFreeProps(list);
        }

        // ==================== 1. KEROSENE DESK LAMPS (6 antique lamps) ====================

        private static void AddKeroseneDeskLamps(List<ModelDefinition> list)
        {
            const string pack = "kerosene-desk-lamps";
            const string obj = "kerosene_lamps.obj";
            var brassLamp = Comp((ScrapMaterial.Bakir, 45f), (ScrapMaterial.Metal, 30f), (ScrapMaterial.Cam, 25f));

            var lamps = new (string mesh, string id, string name, int value, ItemRarity rarity, float mass)[]
            {
                ("1800s_Kerosene_Desk_Lamp_Standard",           "kdl_standard",     "1800s Brass Kerosene Lamp",           95,  ItemRarity.Nadir,    2.1f),
                ("1800s_Kerosene_Desk_Lamp_Alternate",          "kdl_alt1",         "Patina Kerosene Desk Lamp",           110, ItemRarity.CokNadir, 2.2f),
                ("1800s_Kerosene_Desk_Lamp_Alternate2",         "kdl_alt2",         "Bronze Victorian Oil Lamp",           120, ItemRarity.CokNadir, 2.2f),
                ("1800s_Kerosene_Desk_Lamp_Refurbished",        "kdl_refurb",       "Restored 1800s Kerosene Lamp",        145, ItemRarity.CokNadir, 2.1f),
                ("1800s_Kerosene_Desk_Lamp_Ornate",             "kdl_ornate",       "Ornate Victorian Kerosene Lamp",      160, ItemRarity.Efsane,   2.4f),
                ("1800s_Kerosene_Desk_Lamp_Ornate_Refurbished", "kdl_ornate_ref",   "Heirloom Gilded Kerosene Lamp",       195, ItemRarity.Efsane,   2.4f),
            };

            foreach (var l in lamps)
            {
                list.Add(new ModelDefinition
                {
                    Id = l.id,
                    PackName = pack,
                    SourceRelativePath = obj,
                    MeshNames = new[] { l.mesh },
                    DisplayName = l.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = l.value,
                    Rarity = l.rarity,
                    MassKg = l.mass,
                    TargetMaxSizeMeters = 0.44f,
                    LootCategory = PileDigLoot.Home,
                    Profiles = new[] { "antika", "mahalle" },
                    SpawnWeight = 0.65f,
                    Cleanable = true,
                    Repairable = false,
                    ScrapComposition = brassLamp
                });
            }
        }

        // ==================== 2. RAILROAD OIL LAMPS (5 early 1900s lanterns) ====================

        private static void AddRailroadOilLamps(List<ModelDefinition> list)
        {
            const string pack = "railroad-oil-lamps";
            const string obj = "railroad_oil_lamps.obj";
            var lanternComp = Comp((ScrapMaterial.Metal, 65f), (ScrapMaterial.Bakir, 15f), (ScrapMaterial.Cam, 20f));

            var lamps = new (string mesh, string id, string name, int value, ItemRarity rarity)[]
            {
                ("Early_1900s_Railroad_Oil_Lamp_No_Glass",               "rol_noglass",   "Railroad Oil Lantern Frame",       68,  ItemRarity.Nadir),
                ("Early_1900s_Railroad_Oil_Lamp_Old_Metallic",           "rol_metallic",  "1900s Steel Railroad Lantern",     110, ItemRarity.CokNadir),
                ("Early_1900s_Railroad_Oil_Lamp_Old_Metallic_ALT",       "rol_alt",       "Weathered Railway Signal Lamp",    125, ItemRarity.CokNadir),
                ("Early_1900s_Railroad_Oil_Lamp_Painted_Orange",         "rol_orange",    "Orange Signalman's Oil Lantern",   135, ItemRarity.CokNadir),
                ("Early_1900s_Railroad_Oil_Lamp_Old_Metallic_True_Glass","rol_trueglass", "Collector's Glass Railroad Lamp",  175, ItemRarity.Efsane),
            };

            foreach (var l in lamps)
            {
                list.Add(new ModelDefinition
                {
                    Id = l.id,
                    PackName = pack,
                    SourceRelativePath = obj,
                    MeshNames = new[] { l.mesh },
                    DisplayName = l.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = l.value,
                    Rarity = l.rarity,
                    MassKg = 1.6f,
                    TargetMaxSizeMeters = 0.36f,
                    LootCategory = PileDigLoot.Tools,
                    Profiles = new[] { "antika", "hirdavat", "mahalle" },
                    SpawnWeight = 0.7f,
                    Cleanable = true,
                    Repairable = false,
                    ScrapComposition = lanternComp
                });
            }
        }

        // ==================== 3. ANTIQUE GLOBE (1 assembled relic) ====================

        private static void AddAntiqueGlobe(List<ModelDefinition> list)
        {
            list.Add(new ModelDefinition
            {
                Id = "ag_antique_world_globe",
                PackName = "antique-globe",
                SourceRelativePath = "Antique Globe_low.fbx",
                MeshNames = new[] { "Globe Base_low.001", "Globe_low.001" },
                DisplayName = "Antique Brass World Globe",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 165,
                Rarity = ItemRarity.Efsane,
                MassKg = 4.2f,
                TargetMaxSizeMeters = 0.48f,
                LootCategory = PileDigLoot.Home,
                HeavyCategory = PileDigLoot.HFurniture,
                Profiles = new[] { "antika", "ofis" },
                Cleanable = true,
                Repairable = false,
                CollectionStars = 3,
                CollectionHiddenValue = 260,
                CollectionLore = "A hand-painted cartographer's globe mounted on an engraved brass meridian stand.",
                ScrapComposition = Comp((ScrapMaterial.Bakir, 45f), (ScrapMaterial.Ahsap, 35f), (ScrapMaterial.Kagit, 20f))
            });
        }

        // ==================== 4. OLD ARCADE CABINETS (9 HeavyItem showpieces) ====================

        private static void AddArcadeCabinets(List<ModelDefinition> list)
        {
            const string pack = "arcade-cabinets";
            const string obj = "Arcade cabins.obj";
            var arcadeComp = Comp((ScrapMaterial.Ahsap, 42f), (ScrapMaterial.Elektronik, 35f), (ScrapMaterial.Metal, 15f), (ScrapMaterial.Cam, 8f));

            var cabs = new (string mesh, string id, string name, int value, int stars, int hidden, string lore)[]
            {
                ("ArcadeMachineBake_Cube.002",                       "arc_weathered", "Weathered Vintage Arcade Cabinet",  220, 0, 0, ""),
                ("BlenderCabin_9de510c9017eb4dcde936860cd61599b.002","arc_custom",    "Custom Retro Arcade Cabinet",       260, 0, 0, ""),
                ("MultiCabin_9de510c9017eb4dcde936860cd61599b.005",  "arc_multi",     "Multi-Game Arcade Machine",         290, 0, 0, ""),
                ("MissleCabin_9de510c9017eb4dcde936860cd61599b.004", "arc_missile",   "Missile Command Arcade Cabinet",    320, 0, 0, ""),
                ("GalaxianCabin_9de510c9017eb4dcde936860cd61599b.003","arc_galaxian", "Galaxian Classic Arcade Cabinet",   340, 0, 0, ""),
                ("DefenderCabin_9de510c9017eb4dcde936860cd61599b.001","arc_defender", "Defender Vintage Arcade Cabinet",   355, 0, 0, ""),
                ("PacManCabin_9de510c9017eb4dcde936860cd61599b.006", "arc_pacman",    "Pac-Man Classic Arcade Cabinet",    395, 4, 520, "Original 1980s coin-op upright cabinet with working CRT marquee."),
                ("StreetCabin_9de510c9017eb4dcde936860cd61599b.007", "arc_street",    "Street Fighter Arcade Cabinet",     420, 4, 560, "Six-button arcade fighter cabinet rescued from a shuttered bowling alley."),
                ("TronCabin_9de510c9017eb4dcde936860cd61599b.008",   "arc_tron",      "Tron Collector Arcade Cabinet",     460, 5, 680, "Rare illuminated neon arcade cabinet prized by retro gaming collectors."),
            };

            foreach (var c in cabs)
            {
                list.Add(new ModelDefinition
                {
                    Id = c.id,
                    PackName = pack,
                    SourceRelativePath = obj,
                    MeshNames = new[] { c.mesh },
                    DisplayName = c.name,
                    Kind = PrefabKind.HeavyItem,
                    BaseValue = c.value,
                    Rarity = c.value >= 380 ? ItemRarity.Efsane : ItemRarity.CokNadir,
                    MassKg = 29.0f,
                    TargetMaxSizeMeters = 1.72f,
                    LootCategory = PileDigLoot.Electronics,
                    HeavyCategory = PileDigLoot.HAppliance,
                    Profiles = new[] { "elektronik", "antika" },
                    Cleanable = true,
                    Repairable = true,
                    CollectionStars = c.stars,
                    CollectionHiddenValue = c.hidden,
                    CollectionLore = c.lore,
                    ScrapComposition = arcadeComp
                });
            }
        }

        // ==================== 5. OLD IBM PC (1 HeavyItem retro computer) ====================

        private static void AddOldPc(List<ModelDefinition> list)
        {
            list.Add(new ModelDefinition
            {
                Id = "oldpc_ibm_desktop",
                PackName = "old-pc",
                SourceRelativePath = "ibmpc_mesh.fbx",
                MeshNames = new[] { "*" },
                DisplayName = "Vintage IBM Desktop Computer",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 215,
                Rarity = ItemRarity.CokNadir,
                MassKg = 14.5f,
                TargetMaxSizeMeters = 0.62f,
                LootCategory = PileDigLoot.Electronics,
                HeavyCategory = PileDigLoot.HAppliance,
                Profiles = new[] { "elektronik", "ofis", "antika" },
                Cleanable = true,
                Repairable = true,
                ScrapComposition = Comp((ScrapMaterial.Elektronik, 55f), (ScrapMaterial.Metal, 25f), (ScrapMaterial.Plastik, 15f), (ScrapMaterial.Cam, 5f))
            });
        }

        // ==================== 6. KEYBOARD SET (4 keyboards) ====================

        private static void AddKeyboardSet(List<ModelDefinition> list)
        {
            const string pack = "keyboard-set";
            const string obj = "keyboards.obj";
            var kbComp = Comp((ScrapMaterial.Elektronik, 45f), (ScrapMaterial.Plastik, 45f), (ScrapMaterial.Metal, 10f));

            var kbs = new (string mesh, string id, string name, int value, ItemRarity rarity)[]
            {
                ("Plane",     "kb_office_classic", "Classic Membrane Keyboard",     22, ItemRarity.AzBulunur),
                ("Plane.001", "kb_ergo_gaming",    "RGB Mechanical Gaming Keyboard",54, ItemRarity.Nadir),
                ("Plane.002", "kb_compact_tkl",    "Compact TKL Office Keyboard",   34, ItemRarity.AzBulunur),
                ("Plane.003", "kb_pro_wireless",   "Low-Profile Wireless Keyboard", 46, ItemRarity.Nadir),
            };

            foreach (var k in kbs)
            {
                list.Add(new ModelDefinition
                {
                    Id = k.id,
                    PackName = pack,
                    SourceRelativePath = obj,
                    MeshNames = new[] { k.mesh },
                    DisplayName = k.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = k.value,
                    Rarity = k.rarity,
                    MassKg = 0.85f,
                    TargetMaxSizeMeters = 0.44f,
                    LootCategory = PileDigLoot.Electronics,
                    Profiles = new[] { "elektronik", "ofis", "mahalle" },
                    SpawnWeight = 0.9f,
                    Cleanable = true,
                    Repairable = true,
                    ScrapComposition = kbComp
                });
            }
        }

        // ==================== 7. AIR CONDITIONER (1 HeavyItem unit) ====================

        private static void AddAirConditioner(List<ModelDefinition> list)
        {
            list.Add(new ModelDefinition
            {
                Id = "ac_wall_split_unit",
                PackName = "air-conditioner",
                SourceRelativePath = "Air conditioner.fbx",
                MeshNames = new[] { "*" },
                DisplayName = "Wall-Mount Split AC Unit",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 148,
                Rarity = ItemRarity.Nadir,
                MassKg = 16.0f,
                TargetMaxSizeMeters = 0.95f,
                LootCategory = PileDigLoot.Electronics,
                HeavyCategory = PileDigLoot.HAppliance,
                Profiles = new[] { "elektronik", "hirdavat", "motel" },
                Cleanable = true,
                Repairable = true,
                ScrapComposition = Comp((ScrapMaterial.Metal, 45f), (ScrapMaterial.Bakir, 25f), (ScrapMaterial.Plastik, 20f), (ScrapMaterial.Elektronik, 10f))
            });
        }

        // ==================== 8. AMMO BOXES PACK (6 sporting ammo boxes) ====================

        private static void AddAmmoBoxes(List<ModelDefinition> list)
        {
            const string pack = "ammo-boxes";
            const string fbx = "AmmoBoxes.fbx";
            var comp = Comp((ScrapMaterial.Karton, 55f), (ScrapMaterial.Bakir, 25f), (ScrapMaterial.Metal, 20f));

            var boxes = new (string mesh, string id, string name, int value, ItemRarity rarity)[]
            {
                ("Blazer",       "ammo_blazer",        "Blazer Vintage Ammo Box",        24, ItemRarity.AzBulunur),
                ("BlazerBrass",  "ammo_blazer_brass",  "Blazer Brass Collector Box",     32, ItemRarity.Nadir),
                ("Browning",     "ammo_browning",      "Browning Sporting Cartridge Box",38, ItemRarity.Nadir),
                ("FederalRed",   "ammo_federal_red",   "Federal Red Target Box",         28, ItemRarity.AzBulunur),
                ("FederalUltra", "ammo_federal_ultra", "Federal Ultra Match Box",        36, ItemRarity.Nadir),
                ("FederalWhite", "ammo_federal_white", "Federal Classic White Box",      26, ItemRarity.AzBulunur),
            };

            foreach (var b in boxes)
            {
                list.Add(new ModelDefinition
                {
                    Id = b.id,
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = new[] { b.mesh },
                    DisplayName = b.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = b.value,
                    Rarity = b.rarity,
                    MassKg = 0.65f,
                    TargetMaxSizeMeters = 0.22f,
                    LootCategory = PileDigLoot.Tools,
                    Profiles = new[] { "hirdavat", "antika", "mahalle" },
                    SpawnWeight = 0.75f,
                    Cleanable = false,
                    Repairable = false,
                    ScrapComposition = comp
                });
            }
        }

        // ==================== 9. CHINESE RESTAURANT ASSETS (16 curated items) ====================

        private static void AddChineseRestaurant(List<ModelDefinition> list)
        {
            const string pack = "chinese-restaurant";
            const string obj = "chinese_restaurant.obj";
            var porcComp = Comp((ScrapMaterial.Cam, 65f), (ScrapMaterial.Karisik, 35f));
            var paperComp = Comp((ScrapMaterial.Kagit, 80f), (ScrapMaterial.Ahsap, 20f));

            var smalls = new (string id, string[] meshes, string name, int value, ItemRarity rarity, float mass, float size, bool clean, bool rep, string[] profs, List<ScrapPartDef> comp)[]
            {
                ("cr_lucky_cat",       new[] { "Lucky_Cat" },         "Porcelain Maneki-Neko Cat",  38,  ItemRarity.Nadir,     0.9f,  0.26f, true, false, new[] { "antika", "motel", "mahalle" }, porcComp),
                ("cr_lucky_cat_gold",  new[] { "Lucky_Cat_Gold" },    "Golden Maneki-Neko Statue",  92,  ItemRarity.CokNadir,  1.2f,  0.28f, true, false, new[] { "antika", "motel" }, Comp((ScrapMaterial.Metal, 65f), (ScrapMaterial.Cam, 35f))),
                ("cr_jade_amulet",     new[] { "Jade_Amulet" },       "Carved Jade Pendant Amulet", 135, ItemRarity.Efsane,    0.35f, 0.22f, true, false, new[] { "antika" }, Comp((ScrapMaterial.Cam, 70f), (ScrapMaterial.Tekstil, 30f))),
                ("cr_bowl_blue",       new[] { "Bowl_Blue" },         "Blue-Rim Porcelain Bowl",    16,  ItemRarity.AzBulunur, 0.45f, 0.22f, true, false, new[] { "motel", "mahalle" }, porcComp),
                ("cr_bowl_red",        new[] { "Bowl_Red" },          "Red Lacquer Noodle Bowl",    18,  ItemRarity.AzBulunur, 0.50f, 0.24f, true, false, new[] { "motel", "mahalle" }, porcComp),
                ("cr_beer_bottle",     new[] { "Beer_Bottle", "Beer_Bottle_Cap" }, "Imported Lager Bottle", 9, ItemRarity.Yaygin, 0.45f, 0.28f, true, false, new[] { "motel", "market" }, Comp((ScrapMaterial.Cam, 95f), (ScrapMaterial.Metal, 5f))),
                ("cr_ashtray",         new[] { "Ashtray" },           "Diner Porcelain Ashtray",    12,  ItemRarity.Yaygin,    0.40f, 0.16f, true, false, new[] { "motel", "mahalle" }, porcComp),
                ("cr_napkin_holder",   new[] { "Container_01" },      "Restaurant Napkin Holder",   14,  ItemRarity.Yaygin,    0.55f, 0.24f, true, false, new[] { "motel", "market" }, porcComp),
                ("cr_chopstick_jar",   new[] { "Container_02" },      "Porcelain Chopstick Jar",    20,  ItemRarity.AzBulunur, 0.65f, 0.28f, true, false, new[] { "motel", "mahalle" }, Comp((ScrapMaterial.Cam, 60f), (ScrapMaterial.Ahsap, 40f))),
                ("cr_soy_bottle",      new[] { "Container_03" },      "Ceramic Soy Sauce Dispenser",13,  ItemRarity.Yaygin,    0.35f, 0.15f, true, false, new[] { "motel", "market" }, porcComp),
                ("cr_bamboo_mat",      new[] { "Mat_Flat" },          "Woven Bamboo Placemat",      11,  ItemRarity.Yaygin,    0.25f, 0.40f, true, false, new[] { "motel", "mahalle" }, Comp((ScrapMaterial.Ahsap, 100f))),
                ("cr_bamboo_roll",     new[] { "Mat_Roll" },          "Rolled Sushi Bamboo Mat",    13,  ItemRarity.Yaygin,    0.30f, 0.36f, true, false, new[] { "motel", "mahalle" }, Comp((ScrapMaterial.Ahsap, 100f))),
                ("cr_receipt_spike",   new[] { "Reciept_Needle" },    "Chrome Order Ticket Spike",  15,  ItemRarity.AzBulunur, 0.35f, 0.20f, true, false, new[] { "motel", "ofis" }, Comp((ScrapMaterial.Metal, 90f), (ScrapMaterial.Kagit, 10f))),
                ("cr_lantern_round",   new[] { "PaperLantern_Round" },"Red Silk Round Lantern",     26,  ItemRarity.Nadir,     0.45f, 0.42f, false,false, new[] { "antika", "motel" }, paperComp),
                ("cr_lantern_long",    new[] { "PaperLantern_Long" }, "Festive Hanging Lantern",    30,  ItemRarity.Nadir,     0.55f, 0.46f, false,false, new[] { "antika", "motel" }, paperComp),
            };

            foreach (var s in smalls)
            {
                list.Add(new ModelDefinition
                {
                    Id = s.id,
                    PackName = pack,
                    SourceRelativePath = obj,
                    MeshNames = s.meshes,
                    DisplayName = s.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = s.value,
                    Rarity = s.rarity,
                    MassKg = s.mass,
                    TargetMaxSizeMeters = s.size,
                    LootCategory = PileDigLoot.Home,
                    Profiles = s.profs,
                    SpawnWeight = 0.8f,
                    Cleanable = s.clean,
                    Repairable = s.rep,
                    ScrapComposition = s.comp
                });
            }

            // Cash Register -> HeavyItem!
            list.Add(new ModelDefinition
            {
                Id = "cr_cash_register",
                PackName = pack,
                SourceRelativePath = obj,
                MeshNames = new[] { "Cash_Register" },
                DisplayName = "Restaurant Electronic Cash Register",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 135,
                Rarity = ItemRarity.Nadir,
                MassKg = 9.5f,
                TargetMaxSizeMeters = 0.48f,
                LootCategory = PileDigLoot.Electronics,
                HeavyCategory = PileDigLoot.HAppliance,
                Profiles = new[] { "motel", "market", "ofis" },
                Cleanable = true,
                Repairable = true,
                ScrapComposition = Comp((ScrapMaterial.Elektronik, 45f), (ScrapMaterial.Metal, 35f), (ScrapMaterial.Plastik, 20f))
            });
        }

        // ==================== 10. PERFUME PACK (17 luxury fragrance bottles) ====================

        private static void AddPerfumePack(List<ModelDefinition> list)
        {
            const string pack = "perfume-pack";
            const string obj = "perfumes.obj";
            var glassComp = Comp((ScrapMaterial.Cam, 85f), (ScrapMaterial.Plastik, 15f));

            var bottles = new (string mesh, string id, string name, int value, ItemRarity rarity)[]
            {
                ("Material2",     "pf_boutique_01",  "Amber Eau de Parfum",         32, ItemRarity.AzBulunur),
                ("Material2.001", "pf_kouros",       "Kouros Classic Cologne",      58, ItemRarity.Nadir),
                ("Material2.003", "pf_noir_01",      "Midnight Musk Cologne",       38, ItemRarity.Nadir),
                ("Material2.004", "pf_polo",         "Emerald Polo Fragrance",      54, ItemRarity.Nadir),
                ("Material2.005", "pf_crystal",      "Crystal Rose Perfume",        46, ItemRarity.Nadir),
                ("Material2.006", "pf_fahrenheit",   "Fahrenheit Crimson Cologne",  62, ItemRarity.CokNadir),
                ("Material2.007", "pf_gold_elixir",  "Golden Elixir Flacon",        68, ItemRarity.CokNadir),
                ("Material2.008", "pf_coco",         "Coco Couture Perfume",        78, ItemRarity.CokNadir),
                ("Material3.002", "pf_azure",        "Azure Breeze Eau de Toilette",34, ItemRarity.AzBulunur),
                ("Material3.003", "pf_velvet",       "Velvet Orchid Perfume",       42, ItemRarity.Nadir),
                ("Material3.004", "pf_vintage_rd",   "Vintage Round Atomizer",      48, ItemRarity.Nadir),
                ("Material3.005", "pf_citrus",       "Bergamot Citrus Spray",       28, ItemRarity.AzBulunur),
                ("Material3.006", "pf_floral",       "Jasmine Bloom Perfume",       36, ItemRarity.AzBulunur),
                ("Material3.008", "pf_tall_amber",   "Tall Reserve Cologne",        44, ItemRarity.Nadir),
                ("Material3.009", "pf_silver_mist",  "Silver Mist Fragrance",       35, ItemRarity.AzBulunur),
                ("Material3.010", "pf_imperial",     "Imperial Oud Flacon",         85, ItemRarity.Efsane),
                ("Material3.011", "pf_noir_slim",    "Slim Black Cedar Cologne",    30, ItemRarity.AzBulunur),
            };

            foreach (var b in bottles)
            {
                list.Add(new ModelDefinition
                {
                    Id = b.id,
                    PackName = pack,
                    SourceRelativePath = obj,
                    MeshNames = new[] { b.mesh },
                    DisplayName = b.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = b.value,
                    Rarity = b.rarity,
                    MassKg = 0.30f,
                    TargetMaxSizeMeters = 0.16f,
                    LootCategory = PileDigLoot.Cosmetic,
                    Profiles = new[] { "eczane", "mahalle", "antika" },
                    SpawnWeight = 0.85f,
                    Cleanable = true,
                    Repairable = false,
                    ScrapComposition = glassComp
                });
            }
        }

        // ==================== 11. OFFICE ASSETS (20 assembled retro office items) ====================

        private static void AddOfficeAssets(List<ModelDefinition> list)
        {
            const string pack = "office-assets";
            const string obj = "office_assets.obj";
            var elecComp = Comp((ScrapMaterial.Elektronik, 50f), (ScrapMaterial.Plastik, 30f), (ScrapMaterial.Metal, 20f));
            var paperComp = Comp((ScrapMaterial.Kagit, 70f), (ScrapMaterial.Karton, 30f));

            var smalls = new (string id, string[] meshes, string name, int value, ItemRarity rarity, float mass, float size, bool clean, bool rep, string cat, string[] profs, List<ScrapPartDef> comp)[]
            {
                ("off_keyboard",     new[] { "Keyboard" },                               "Beige Retro Office Keyboard",  32, ItemRarity.AzBulunur, 1.1f, 0.45f, true, true,  PileDigLoot.Electronics, new[] { "ofis", "elektronik" }, elecComp),
                ("off_mouse",        new[] { "Computer_Mouse" },                         "Vintage Rollerball Mouse",     16, ItemRarity.Yaygin,    0.20f,0.13f, true, true,  PileDigLoot.Electronics, new[] { "ofis", "elektronik" }, elecComp),
                ("off_taperecorder", new[] { "TapeRecorder" },                           "Reel-to-Reel Tape Recorder",   125,ItemRarity.CokNadir,  3.2f, 0.46f, true, true,  PileDigLoot.Electronics, new[] { "ofis", "elektronik", "antika" }, elecComp),
                ("off_microphone",   new[] { "Microphone" },                             "Broadcast Desk Microphone",    54, ItemRarity.Nadir,     0.75f,0.24f, true, true,  PileDigLoot.Electronics, new[] { "ofis", "elektronik" }, Comp((ScrapMaterial.Metal, 50f), (ScrapMaterial.Elektronik, 40f), (ScrapMaterial.Plastik, 10f))),
                ("off_desklamp",     new[] { "Lamp01", "Lamp02.001", "Lamp02.002", "Lamp02", "Lamp_Holder.001", "Lamp_Shade.001" },
                                                                                         "Articulated Architect Lamp",   42, ItemRarity.Nadir,     1.8f, 0.48f, true, true,  PileDigLoot.Home,        new[] { "ofis", "mahalle" }, Comp((ScrapMaterial.Metal, 75f), (ScrapMaterial.Elektronik, 15f), (ScrapMaterial.Plastik, 10f))),
                ("off_cactus",       new[] { "Cactus_Pot", "Cactus", "Cactus_Soil" },    "Potted Office Cactus",         18, ItemRarity.AzBulunur, 1.2f, 0.34f, true, false, PileDigLoot.Home,        new[] { "ofis", "mahalle" }, Comp((ScrapMaterial.Cam, 55f), (ScrapMaterial.Karisik, 45f))),
                ("off_clipboard",    new[] { "Clipboard", "Clipboard_Paper" },           "Wood Office Clipboard",        11, ItemRarity.Yaygin,    0.35f,0.34f, false,false, PileDigLoot.Paper,       new[] { "ofis" }, Comp((ScrapMaterial.Ahsap, 70f), (ScrapMaterial.Kagit, 20f), (ScrapMaterial.Metal, 10f))),
                ("off_filebox_blk",  new[] { "FileBox_Black", "FileBox_Label_Finished" },"Black Archive Binder Box",     14, ItemRarity.Yaygin,    0.65f,0.33f, false,false, PileDigLoot.Paper,       new[] { "ofis" }, paperComp),
                ("off_filebox_grn",  new[] { "FileBox_Green", "FileBox_Label_Unsorted" },"Green Archive Binder Box",     14, ItemRarity.Yaygin,    0.65f,0.33f, false,false, PileDigLoot.Paper,       new[] { "ofis" }, paperComp),
                ("off_notebook",     new[] { "Notebook" },                               "Spiral Office Notebook",       10, ItemRarity.Yaygin,    0.30f,0.26f, false,false, PileDigLoot.Paper,       new[] { "ofis", "mahalle" }, paperComp),
                ("off_notepad",      new[] { "Notepad" },                                "Desk Memo Pad",                 7, ItemRarity.Yaygin,    0.15f,0.14f, false,false, PileDigLoot.Paper,       new[] { "ofis" }, paperComp),
                ("off_frame_a4",     new[] { "PhotoFrame1" },                            "Framed Office Certificate",    20, ItemRarity.AzBulunur, 0.55f,0.34f, true, false, PileDigLoot.Home,        new[] { "ofis", "mahalle" }, Comp((ScrapMaterial.Ahsap, 55f), (ScrapMaterial.Cam, 45f))),
                ("off_frame_desk",   new[] { "PhotoFrame_10x15" },                       "Desk Portrait Frame",          14, ItemRarity.Yaygin,    0.30f,0.20f, true, false, PileDigLoot.Home,        new[] { "ofis", "mahalle" }, Comp((ScrapMaterial.Ahsap, 55f), (ScrapMaterial.Cam, 45f))),
                ("off_ashtray",      new[] { "Ashtray", "Ashtray_Ash" },                 "Glass Office Ashtray",         12, ItemRarity.Yaygin,    0.35f,0.13f, true, false, PileDigLoot.Home,        new[] { "ofis", "motel" }, Comp((ScrapMaterial.Cam, 100f))),
                ("off_cig_blue",     new[] { "CigarettePack_Blue" },                     "Blue Vintage Cigarette Pack",   9, ItemRarity.Yaygin,    0.10f,0.11f, false,false, PileDigLoot.Personal,    new[] { "ofis", "motel", "market" }, paperComp),
                ("off_poster",       new[] { "Poster_Crumpled" },                        "Vintage Office Wall Poster",   16, ItemRarity.AzBulunur, 0.15f,0.44f, false,false, PileDigLoot.Paper,       new[] { "ofis", "mahalle" }, paperComp),
            };

            foreach (var s in smalls)
            {
                list.Add(new ModelDefinition
                {
                    Id = s.id,
                    PackName = pack,
                    SourceRelativePath = obj,
                    MeshNames = s.meshes,
                    DisplayName = s.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = s.value,
                    Rarity = s.rarity,
                    MassKg = s.mass,
                    TargetMaxSizeMeters = s.size,
                    LootCategory = s.cat,
                    Profiles = s.profs,
                    SpawnWeight = 0.85f,
                    Cleanable = s.clean,
                    Repairable = s.rep,
                    ScrapComposition = s.comp
                });
            }

            // Heavy office items
            list.Add(new ModelDefinition
            {
                Id = "off_retro_pc",
                PackName = pack,
                SourceRelativePath = obj,
                MeshNames = new[] { "Computer" },
                DisplayName = "Retro Beige Desktop Case",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 110,
                Rarity = ItemRarity.Nadir,
                MassKg = 8.5f,
                TargetMaxSizeMeters = 0.52f,
                LootCategory = PileDigLoot.Electronics,
                HeavyCategory = PileDigLoot.HAppliance,
                Profiles = new[] { "ofis", "elektronik" },
                Cleanable = true,
                Repairable = true,
                ScrapComposition = elecComp
            });

            list.Add(new ModelDefinition
            {
                Id = "off_crt_monitor",
                PackName = pack,
                SourceRelativePath = obj,
                MeshNames = new[] { "Monitor" },
                DisplayName = "Vintage CRT Office Monitor",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 92,
                Rarity = ItemRarity.Nadir,
                MassKg = 11.5f,
                TargetMaxSizeMeters = 0.52f,
                LootCategory = PileDigLoot.Electronics,
                HeavyCategory = PileDigLoot.HAppliance,
                Profiles = new[] { "ofis", "elektronik" },
                Cleanable = true,
                Repairable = true,
                ScrapComposition = Comp((ScrapMaterial.Elektronik, 45f), (ScrapMaterial.Cam, 30f), (ScrapMaterial.Plastik, 25f))
            });

            list.Add(new ModelDefinition
            {
                Id = "off_pinboard",
                PackName = pack,
                SourceRelativePath = obj,
                MeshNames = new[] { "PinBoard", "Paper_Fax1", "Paper_Fax2", "Paper_Note", "Photo_Family", "Photo_Child", "Pin_Big1", "Pin_Big2", "Pin_Big2.001", "Pin_Flat1", "Pin_Flat1.001", "Pin_Flat2" },
                DisplayName = "Cork Office Pinboard",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 42,
                Rarity = ItemRarity.AzBulunur,
                MassKg = 3.4f,
                TargetMaxSizeMeters = 0.76f,
                LootCategory = PileDigLoot.Paper,
                HeavyCategory = PileDigLoot.HFurniture,
                Profiles = new[] { "ofis" },
                Cleanable = false,
                Repairable = false,
                ScrapComposition = Comp((ScrapMaterial.Ahsap, 70f), (ScrapMaterial.Kagit, 30f))
            });

            list.Add(new ModelDefinition
            {
                Id = "off_swivel_chair",
                PackName = pack,
                SourceRelativePath = obj,
                MeshNames = new[] { "Chair" },
                DisplayName = "Retro Swivel Office Chair",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 64,
                Rarity = ItemRarity.AzBulunur,
                MassKg = 9.0f,
                TargetMaxSizeMeters = 0.94f,
                LootCategory = PileDigLoot.Home,
                HeavyCategory = PileDigLoot.HFurniture,
                Profiles = new[] { "ofis", "mahalle" },
                Cleanable = true,
                Repairable = false,
                ScrapComposition = Comp((ScrapMaterial.Metal, 45f), (ScrapMaterial.Tekstil, 35f), (ScrapMaterial.Plastik, 20f))
            });

            list.Add(new ModelDefinition
            {
                Id = "off_work_desk",
                PackName = pack,
                SourceRelativePath = obj,
                MeshNames = new[] { "Table_Rough" },
                DisplayName = "Industrial Office Work Desk",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 130,
                Rarity = ItemRarity.Nadir,
                MassKg = 24.0f,
                TargetMaxSizeMeters = 1.65f,
                LootCategory = PileDigLoot.Home,
                HeavyCategory = PileDigLoot.HFurniture,
                Profiles = new[] { "ofis", "hirdavat" },
                Cleanable = true,
                Repairable = false,
                ScrapComposition = Comp((ScrapMaterial.Ahsap, 65f), (ScrapMaterial.Metal, 35f))
            });

            list.Add(new ModelDefinition
            {
                Id = "off_exhaust_vent",
                PackName = pack,
                SourceRelativePath = obj,
                MeshNames = new[] { "Vent", "Nut", "FanSupport", "Vend_AirDuct", "Vent_Cover_Frame", "Vent_Cover", "Vent_Fan", "Vent_Filter", "Vent_Filter_LinesH", "Vent_Filter_LinesV" },
                DisplayName = "Industrial Exhaust Fan Unit",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 76,
                Rarity = ItemRarity.Nadir,
                MassKg = 6.8f,
                TargetMaxSizeMeters = 0.52f,
                LootCategory = PileDigLoot.Tools,
                HeavyCategory = PileDigLoot.HYard,
                Profiles = new[] { "hirdavat", "ofis" },
                Cleanable = true,
                Repairable = true,
                ScrapComposition = Comp((ScrapMaterial.Metal, 72f), (ScrapMaterial.Bakir, 18f), (ScrapMaterial.Elektronik, 10f))
            });
        }

        // ==================== 12. UTENSILS & CLUTTER PROPS (25 rustic small items) ====================

        private static void AddUtensilsClutter(List<ModelDefinition> list)
        {
            const string pack = "utensils-clutter";
            const string fbx = "Utensils & Small Props.fbx";
            var glassComp = Comp((ScrapMaterial.Cam, 90f), (ScrapMaterial.Ahsap, 10f));
            var bagComp = Comp((ScrapMaterial.Tekstil, 85f), (ScrapMaterial.Metal, 15f));
            var bookComp = Comp((ScrapMaterial.Kagit, 75f), (ScrapMaterial.Karton, 25f));
            var dishComp = Comp((ScrapMaterial.Metal, 55f), (ScrapMaterial.Ahsap, 45f));

            var items = new (string mesh, string id, string name, int value, ItemRarity rarity, float mass, float size, string cat, string[] profs, List<ScrapPartDef> comp)[]
            {
                ("Botle_1",  "uc_bottle_1", "Antique Carboy Jug",          28, ItemRarity.Nadir,     1.1f, 0.34f, PileDigLoot.Home,  new[] { "antika", "mahalle" }, glassComp),
                ("Botle_2",  "uc_bottle_2", "Wide Apothecary Jar",         22, ItemRarity.AzBulunur, 0.7f, 0.22f, PileDigLoot.Home,  new[] { "antika", "eczane" },  glassComp),
                ("Botle_3",  "uc_bottle_3", "Rustic Glass Flask",          24, ItemRarity.AzBulunur, 0.8f, 0.26f, PileDigLoot.Home,  new[] { "antika", "motel" },   glassComp),
                ("Botle_4",  "uc_bottle_4", "Vintage Wine Decanter",       30, ItemRarity.Nadir,     0.7f, 0.22f, PileDigLoot.Home,  new[] { "antika", "motel" },   glassComp),
                ("Botle_5",  "uc_bottle_5", "Corked Glass Bottle",         14, ItemRarity.Yaygin,    0.45f,0.22f, PileDigLoot.Home,  new[] { "motel", "mahalle" },  glassComp),
                ("Botle_6",  "uc_bottle_6", "Tinted Elixir Bottle",        18, ItemRarity.AzBulunur, 0.35f,0.19f, PileDigLoot.Home,  new[] { "antika", "eczane" },  glassComp),
                ("Botle_7",  "uc_bottle_7", "Miniature Spice Vial",        12, ItemRarity.Yaygin,    0.18f,0.13f, PileDigLoot.Home,  new[] { "eczane", "motel" },   glassComp),
                ("Botle_8",  "uc_bottle_8", "Round Ceramic Canteen",       20, ItemRarity.AzBulunur, 0.50f,0.17f, PileDigLoot.Home,  new[] { "antika", "mahalle" }, glassComp),

                ("Dagse_1",  "uc_bag_1",    "Vintage Canvas Satchel",      28, ItemRarity.AzBulunur, 0.80f,0.34f, PileDigLoot.Home,  new[] { "mahalle", "ofis" },   bagComp),
                ("Dagse_2",  "uc_bag_2",    "Weathered Traveler Pouch",    32, ItemRarity.Nadir,     0.95f,0.38f, PileDigLoot.Home,  new[] { "mahalle", "antika" }, bagComp),
                ("Dagse_3",  "uc_bag_3",    "Rustic Burlap Market Sack",   20, ItemRarity.Yaygin,    0.70f,0.36f, PileDigLoot.Home,  new[] { "market", "mahalle" }, bagComp),

                ("Items_1",  "uc_item_1",   "Leather-Bound Diary",         24, ItemRarity.AzBulunur, 0.65f,0.24f, PileDigLoot.Paper, new[] { "antika", "ofis" },    bookComp),
                ("Items_2",  "uc_item_2",   "Old Pocket Almanac",          16, ItemRarity.Yaygin,    0.45f,0.21f, PileDigLoot.Paper, new[] { "antika", "mahalle" }, bookComp),
                ("Items_3",  "uc_item_3",   "Stitched Field Sketchbook",   20, ItemRarity.AzBulunur, 0.45f,0.22f, PileDigLoot.Paper, new[] { "ofis", "mahalle" },   bookComp),
                ("Items_4",  "uc_item_4",   "Aged Reference Manual",       22, ItemRarity.AzBulunur, 0.55f,0.25f, PileDigLoot.Paper, new[] { "ofis", "antika" },    bookComp),
                ("Items_5",  "uc_item_5",   "Tied Antique Book Bundle",    38, ItemRarity.Nadir,     1.40f,0.25f, PileDigLoot.Paper, new[] { "antika", "mahalle" }, bookComp),
                ("Items_6",  "uc_item_6",   "Small Trinket Coffer",        34, ItemRarity.Nadir,     0.40f,0.14f, PileDigLoot.Home,  new[] { "antika", "mahalle" }, Comp((ScrapMaterial.Ahsap, 75f), (ScrapMaterial.Metal, 25f))),
                ("Items_7",  "uc_item_7",   "Rolled Parchment Scroll",     26, ItemRarity.Nadir,     0.15f,0.24f, PileDigLoot.Paper, new[] { "antika" },            bookComp),

                ("Servise_1","uc_serv_1",   "Forged Stirring Rod",         10, ItemRarity.Yaygin,    0.20f,0.30f, PileDigLoot.Home,  new[] { "motel", "mahalle" },  dishComp),
                ("Servise_2","uc_serv_2",   "Rustic Serving Platter",      18, ItemRarity.AzBulunur, 0.70f,0.32f, PileDigLoot.Home,  new[] { "motel", "antika" },   dishComp),
                ("Servise_3","uc_serv_3",   "Hammered Pewter Pitcher",     34, ItemRarity.Nadir,     0.85f,0.26f, PileDigLoot.Home,  new[] { "antika", "motel" },   dishComp),
                ("Servise_4","uc_serv_4",   "Deep Farmhouse Stew Bowl",    22, ItemRarity.AzBulunur, 0.80f,0.26f, PileDigLoot.Home,  new[] { "motel", "mahalle" },  dishComp),
                ("Servise_5","uc_serv_5",   "Tall Copper Serving Jug",     42, ItemRarity.Nadir,     1.10f,0.36f, PileDigLoot.Home,  new[] { "antika", "motel" },   Comp((ScrapMaterial.Bakir, 80f), (ScrapMaterial.Metal, 20f))),
                ("Servise_6","uc_serv_6",   "Wooden Cooking Spoon",        11, ItemRarity.Yaygin,    0.15f,0.28f, PileDigLoot.Home,  new[] { "motel", "mahalle" },  Comp((ScrapMaterial.Ahsap, 100f))),
                ("Servise_7","uc_serv_7",   "Carved Serving Spatula",      12, ItemRarity.Yaygin,    0.15f,0.25f, PileDigLoot.Home,  new[] { "motel", "mahalle" },  Comp((ScrapMaterial.Ahsap, 100f))),
            };

            foreach (var it in items)
            {
                list.Add(new ModelDefinition
                {
                    Id = it.id,
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = new[] { it.mesh },
                    DisplayName = it.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = it.value,
                    Rarity = it.rarity,
                    MassKg = it.mass,
                    TargetMaxSizeMeters = it.size,
                    LootCategory = it.cat,
                    Profiles = it.profs,
                    SpawnWeight = 0.75f,
                    Cleanable = it.cat != PileDigLoot.Paper,
                    Repairable = false,
                    ScrapComposition = it.comp
                });
            }
        }

        // ==================== 13. KITCHEN SET 03 (4 items) ====================

        private static void AddKitchenSet03(List<ModelDefinition> list)
        {
            const string pack = "kitchen-set-03";
            const string fbx = "Kitchen_set_03.fbx";

            list.Add(new ModelDefinition
            {
                Id = "ks03_bottle",
                PackName = pack, SourceRelativePath = fbx, MeshNames = new[] { "bottle" },
                DisplayName = "Artisan Olive Oil Bottle", Kind = PrefabKind.SmallItem,
                BaseValue = 16, Rarity = ItemRarity.AzBulunur, MassKg = 0.55f, TargetMaxSizeMeters = 0.28f,
                LootCategory = PileDigLoot.Home, Profiles = new[] { "market", "motel", "mahalle" },
                ScrapComposition = Comp((ScrapMaterial.Cam, 95f), (ScrapMaterial.Metal, 5f))
            });
            list.Add(new ModelDefinition
            {
                Id = "ks03_glass",
                PackName = pack, SourceRelativePath = fbx, MeshNames = new[] { "glass" },
                DisplayName = "Cut-Crystal Tumbler", Kind = PrefabKind.SmallItem,
                BaseValue = 14, Rarity = ItemRarity.AzBulunur, MassKg = 0.30f, TargetMaxSizeMeters = 0.15f,
                LootCategory = PileDigLoot.Home, Profiles = new[] { "motel", "mahalle" },
                ScrapComposition = Comp((ScrapMaterial.Cam, 100f))
            });
            list.Add(new ModelDefinition
            {
                Id = "ks03_plate",
                PackName = pack, SourceRelativePath = fbx, MeshNames = new[] { "plate" },
                DisplayName = "Stoneware Side Plate", Kind = PrefabKind.SmallItem,
                BaseValue = 11, Rarity = ItemRarity.Yaygin, MassKg = 0.45f, TargetMaxSizeMeters = 0.23f,
                LootCategory = PileDigLoot.Home, Profiles = new[] { "motel", "mahalle" },
                ScrapComposition = Comp((ScrapMaterial.Cam, 65f), (ScrapMaterial.Karisik, 35f))
            });
            list.Add(new ModelDefinition
            {
                Id = "ks03_pouch",
                PackName = pack, SourceRelativePath = fbx, MeshNames = new[] { "pouch" },
                DisplayName = "Specialty Coffee Bean Pouch", Kind = PrefabKind.SmallItem,
                BaseValue = 15, Rarity = ItemRarity.AzBulunur, MassKg = 0.40f, TargetMaxSizeMeters = 0.20f,
                LootCategory = PileDigLoot.Food, Profiles = new[] { "market", "motel" }, Cleanable = false,
                ScrapComposition = Comp((ScrapMaterial.Plastik, 60f), (ScrapMaterial.Kagit, 40f))
            });
        }

        // ==================== 14. INDUSTRIAL FREE PROPS (4 hero props) ====================

        private static void AddIndustrialFreeProps(List<ModelDefinition> list)
        {
            const string pack = "industrial-free-props";
            const string obj = "industrial_props.obj";

            list.Add(new ModelDefinition
            {
                Id = "ifp_metal_globe",
                PackName = pack, SourceRelativePath = obj, MeshNames = new[] { "globe" },
                DisplayName = "Brushed Steel Studio Globe", Kind = PrefabKind.SmallItem,
                BaseValue = 58, Rarity = ItemRarity.Nadir, MassKg = 1.9f, TargetMaxSizeMeters = 0.34f,
                LootCategory = PileDigLoot.Home, Profiles = new[] { "ofis", "antika" },
                ScrapComposition = Comp((ScrapMaterial.Metal, 85f), (ScrapMaterial.Aluminyum, 15f))
            });
            list.Add(new ModelDefinition
            {
                Id = "ifp_chair",
                PackName = pack, SourceRelativePath = obj, MeshNames = new[] { "stol" },
                DisplayName = "Weathered Workshop Chair", Kind = PrefabKind.HeavyItem,
                BaseValue = 48, Rarity = ItemRarity.AzBulunur, MassKg = 7.5f, TargetMaxSizeMeters = 0.92f,
                LootCategory = PileDigLoot.Home, HeavyCategory = PileDigLoot.HFurniture, Profiles = new[] { "hirdavat", "mahalle" },
                ScrapComposition = Comp((ScrapMaterial.Ahsap, 70f), (ScrapMaterial.Metal, 30f))
            });
            list.Add(new ModelDefinition
            {
                Id = "ifp_stool",
                PackName = pack, SourceRelativePath = obj, MeshNames = new[] { "stol.001" },
                DisplayName = "Low Industrial Footstool", Kind = PrefabKind.HeavyItem,
                BaseValue = 36, Rarity = ItemRarity.AzBulunur, MassKg = 5.0f, TargetMaxSizeMeters = 0.56f,
                LootCategory = PileDigLoot.Home, HeavyCategory = PileDigLoot.HFurniture, Profiles = new[] { "hirdavat", "mahalle" },
                ScrapComposition = Comp((ScrapMaterial.Ahsap, 65f), (ScrapMaterial.Metal, 35f))
            });
            list.Add(new ModelDefinition
            {
                Id = "ifp_metal_case",
                PackName = pack, SourceRelativePath = obj, MeshNames = new[] { "Cube.005" },
                DisplayName = "Riveted Steel Utility Case", Kind = PrefabKind.HeavyItem,
                BaseValue = 54, Rarity = ItemRarity.Nadir, MassKg = 8.2f, TargetMaxSizeMeters = 0.72f,
                LootCategory = PileDigLoot.Tools, HeavyCategory = PileDigLoot.HYard, Profiles = new[] { "hirdavat" },
                ScrapComposition = Comp((ScrapMaterial.Metal, 95f), (ScrapMaterial.Plastik, 5f))
            });
        }
    }
}
