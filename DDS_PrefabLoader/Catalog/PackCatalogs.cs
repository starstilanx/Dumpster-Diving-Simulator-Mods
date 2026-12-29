using System.Collections.Generic;
using UnityEngine;

namespace DDS_PrefabLoader.Catalog
{
    /// <summary>
    /// Hand-crafted per-model gameplay definitions (values, rarities, real-world sizes, weights,
    /// loot profiles, scrap compositions, and multi-mesh assemblies) for every curated model across
    /// all 8 extracted asset packs.
    /// </summary>
    public static class PackCatalogs
    {
        private static List<ScrapPartDef> Comp(params (ScrapMaterial mat, float pct)[] parts)
        {
            var list = new List<ScrapPartDef>(parts.Length);
            for (int i = 0; i < parts.Length; i++)
                list.Add(new ScrapPartDef(parts[i].mat, parts[i].pct));
            return list;
        }

        public static List<ModelDefinition> BuildAllCuratedDefinitions()
        {
            var list = new List<ModelDefinition>(140);
            AddElegantOldBooks(list);
            AddVintageBooks(list);
            AddExplorationObjects(list);
            AddGramophoneDisks(list);
            AddKitchenToolsPack(list);
            AddRestaurantKitchenSet(list);
            AddOldSofas(list);
            AddHalloweenProps(list);
            PackCatalogsWave2A.AddAll(list);
            PackCatalogsWave2B.AddAll(list);
            return list;
        }

        // ==================== 1. ELEGAN-OLD-BOOK-PACK (22 models) ====================

        private static void AddElegantOldBooks(List<ModelDefinition> list)
        {
            const string pack = "elegan-old-book-pack";
            const string fbx = "Book_pack.fbx";
            var bookComp = Comp((ScrapMaterial.Kagit, 75f), (ScrapMaterial.Karton, 25f));
            var leatherBookComp = Comp((ScrapMaterial.Kagit, 65f), (ScrapMaterial.Karton, 20f), (ScrapMaterial.Tekstil, 15f));

            var singleBooks = new (string mesh, string name, int value, ItemRarity rarity, float mass, float size)[]
            {
                ("Book_1",  "Gilded Leather Chronicle",       24, ItemRarity.AzBulunur, 0.7f, 0.24f),
                ("Book_2",  "Pocket Poetry Volume",           14, ItemRarity.Yaygin,    0.4f, 0.21f),
                ("Book_3",  "Antique Illustrated Atlas",      38, ItemRarity.Nadir,     1.1f, 0.27f),
                ("Book_4",  "Clothbound Novella",             12, ItemRarity.Yaygin,    0.4f, 0.25f),
                ("Book_5",  "Old Merchant's Ledger",          18, ItemRarity.AzBulunur, 0.5f, 0.24f),
                ("Book_6",  "Vintage Botany Compendium",      26, ItemRarity.AzBulunur, 0.6f, 0.23f),
                ("Book_7",  "Embossed History Monograph",     22, ItemRarity.AzBulunur, 0.6f, 0.23f),
                ("Book_8",  "Thick Family Almanac",           34, ItemRarity.Nadir,     1.2f, 0.25f),
                ("Book_9",  "Victorian Architecture Folio",   42, ItemRarity.Nadir,     1.0f, 0.29f),
                ("Book_10", "Antique Classical Reader",       16, ItemRarity.AzBulunur, 0.5f, 0.27f),
                ("Book_11", "Rare First-Edition Hardcover",   52, ItemRarity.CokNadir,  1.0f, 0.27f),
                ("Book_12", "Gold-Leaf Prayer Book",          32, ItemRarity.Nadir,     0.7f, 0.24f),
                ("Book_13", "Oversized Maritime Encyclopedia",46, ItemRarity.Nadir,     1.1f, 0.29f),
            };

            foreach (var b in singleBooks)
            {
                list.Add(new ModelDefinition
                {
                    Id = $"eob_{b.mesh.ToLowerInvariant()}",
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = new[] { b.mesh },
                    DisplayName = b.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = b.value,
                    Rarity = b.rarity,
                    MassKg = b.mass,
                    TargetMaxSizeMeters = b.size,
                    LootCategory = PileDigLoot.Paper,
                    Profiles = new[] { "antika", "ofis", "mahalle" },
                    SpawnWeight = 0.85f,
                    Cleanable = false,
                    Repairable = false,
                    ScrapComposition = b.value >= 30 ? leatherBookComp : bookComp
                });
            }

            var bookStacks = new (string mesh, string name, int value, ItemRarity rarity, float mass, float size)[]
            {
                ("Book_pack_1", "Bundled Antique Novels",         44, ItemRarity.Nadir,    2.2f, 0.38f),
                ("Book_pack_2", "Scholar's Study Stack",          48, ItemRarity.Nadir,    2.4f, 0.36f),
                ("Book_pack_3", "Collector's Rare Book Set",      82, ItemRarity.CokNadir, 3.2f, 0.42f),
                ("Book_pack_4", "Leatherbound Classics Bundle",   64, ItemRarity.CokNadir, 2.8f, 0.38f),
                ("Book_pack_5", "Estate Library Book Stack",      58, ItemRarity.Nadir,    2.6f, 0.40f),
                ("Book_pack_6", "Vintage Reference Volume Set",   42, ItemRarity.Nadir,    2.1f, 0.32f),
                ("Book_pack_7", "Gilded Encyclopedia Stack",      72, ItemRarity.CokNadir, 2.7f, 0.36f),
                ("Book_pack_8", "Old Hardcover Book Pile",        38, ItemRarity.Nadir,    2.3f, 0.34f),
                ("Book_pack_9", "Antique Bookstore Bundle",       54, ItemRarity.Nadir,    2.4f, 0.34f),
            };

            foreach (var b in bookStacks)
            {
                list.Add(new ModelDefinition
                {
                    Id = $"eob_{b.mesh.ToLowerInvariant()}",
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = new[] { b.mesh },
                    DisplayName = b.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = b.value,
                    Rarity = b.rarity,
                    MassKg = b.mass,
                    TargetMaxSizeMeters = b.size,
                    LootCategory = PileDigLoot.Paper,
                    Profiles = new[] { "antika", "ofis", "mahalle" },
                    SpawnWeight = 0.65f,
                    Cleanable = false,
                    Repairable = false,
                    ScrapComposition = leatherBookComp
                });
            }
        }

        // ==================== 2. VINTAGE-BOOKS (9 models) ====================

        private static void AddVintageBooks(List<ModelDefinition> list)
        {
            const string pack = "vintage-books";
            const string fbx = "buchset_artstation.fbx";
            var comp = Comp((ScrapMaterial.Kagit, 72f), (ScrapMaterial.Karton, 20f), (ScrapMaterial.Tekstil, 8f));

            var smallBooks = new (string mesh, string id, string name, int value, ItemRarity rarity, float mass, float size)[]
            {
                ("prop_book_02_inst_001", "vb_tome_01",   "Weathered Vintage Tome",      22, ItemRarity.AzBulunur, 0.8f, 0.28f),
                ("prop_book_03_inst_001", "vb_journal",   "Aged Field Notebook",         15, ItemRarity.Yaygin,    0.4f, 0.22f),
                ("prop_book_03_inst_002", "vb_lexicon",   "Thick Vintage Lexicon",       30, ItemRarity.Nadir,     1.1f, 0.30f),
                ("prop_book_04_inst_001", "vb_open_book", "Antique Open Folio",          36, ItemRarity.Nadir,     0.9f, 0.36f),
                ("prop_books_04_inst_001","vb_duo_stack", "Twin Vintage Hardcovers",     40, ItemRarity.Nadir,     1.6f, 0.38f),
                ("prop_books_05_inst_001","vb_tall_pile", "Stacked Antiquarian Tomes",   56, ItemRarity.CokNadir,  2.4f, 0.36f),
            };

            foreach (var b in smallBooks)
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
                    MassKg = b.mass,
                    TargetMaxSizeMeters = b.size,
                    LootCategory = PileDigLoot.Paper,
                    Profiles = new[] { "antika", "ofis", "mahalle" },
                    SpawnWeight = 0.8f,
                    Cleanable = false,
                    Repairable = false,
                    ScrapComposition = comp
                });
            }

            // Wide shelf book rows -> HeavyItem crates/rows of antique books!
            var heavyRows = new (string mesh, string id, string name, int value, float mass, float size)[]
            {
                ("prop_books_01_inst_001", "vb_shelf_row_01", "Vintage Bookshop Row",         78,  6.5f, 0.65f),
                ("prop_books_02_inst_001", "vb_shelf_row_02", "Archival Library Collection",  96,  8.0f, 0.78f),
                ("prop_books_03_inst_001", "vb_shelf_row_03", "Complete Antique Book Series", 135, 11.0f, 0.95f),
            };

            foreach (var r in heavyRows)
            {
                list.Add(new ModelDefinition
                {
                    Id = r.id,
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = new[] { r.mesh },
                    DisplayName = r.name,
                    Kind = PrefabKind.HeavyItem,
                    BaseValue = r.value,
                    Rarity = ItemRarity.CokNadir,
                    MassKg = r.mass,
                    TargetMaxSizeMeters = r.size,
                    LootCategory = PileDigLoot.Paper,
                    HeavyCategory = PileDigLoot.HFurniture,
                    Profiles = new[] { "antika", "ofis", "mahalle" },
                    Cleanable = false,
                    Repairable = false,
                    ScrapComposition = comp
                });
            }
        }

        // ==================== 3. EXPLORATION-OBJECTS (8 models) ====================

        private static void AddExplorationObjects(List<ModelDefinition> list)
        {
            const string pack = "exploration-objects";
            const string fbx = "Exploration_objects.fbx";
            var elecComp = Comp((ScrapMaterial.Elektronik, 50f), (ScrapMaterial.Plastik, 32f), (ScrapMaterial.Metal, 14f), (ScrapMaterial.Cam, 4f));
            var torchComp = Comp((ScrapMaterial.Metal, 55f), (ScrapMaterial.Plastik, 25f), (ScrapMaterial.Elektronik, 12f), (ScrapMaterial.Cam, 8f));

            list.Add(new ModelDefinition
            {
                Id = "exp_emf_detector",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "EMF_Detector" },
                DisplayName = "EMF Field Detector",
                Kind = PrefabKind.SmallItem,
                BaseValue = 68,
                Rarity = ItemRarity.Nadir,
                MassKg = 0.45f,
                TargetMaxSizeMeters = 0.24f,
                LootCategory = PileDigLoot.Electronics,
                Profiles = new[] { "elektronik", "hirdavat", "antika" },
                SpawnWeight = 0.9f,
                Cleanable = true,
                Repairable = true,
                ScrapComposition = elecComp
            });

            list.Add(new ModelDefinition
            {
                Id = "exp_spirit_box",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Cone.001" }, // Spirit_Box material mesh in Exploration_objects.fbx
                DisplayName = "Paranormal Spirit Box",
                Kind = PrefabKind.SmallItem,
                BaseValue = 95,
                Rarity = ItemRarity.CokNadir,
                MassKg = 0.55f,
                TargetMaxSizeMeters = 0.26f,
                LootCategory = PileDigLoot.Electronics,
                Profiles = new[] { "elektronik", "antika" },
                SpawnWeight = 0.7f,
                Cleanable = true,
                Repairable = true,
                ScrapComposition = elecComp
            });

            list.Add(new ModelDefinition
            {
                Id = "exp_thermal_camera",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Thermal_Camera" },
                DisplayName = "Thermal Imaging Camera",
                Kind = PrefabKind.SmallItem,
                BaseValue = 185,
                Rarity = ItemRarity.Efsane,
                MassKg = 0.95f,
                TargetMaxSizeMeters = 0.30f,
                LootCategory = PileDigLoot.Electronics,
                Profiles = new[] { "elektronik", "hirdavat" },
                SpawnWeight = 0.55f,
                Cleanable = true,
                Repairable = true,
                ScrapComposition = Comp((ScrapMaterial.Elektronik, 60f), (ScrapMaterial.Plastik, 22f), (ScrapMaterial.Metal, 10f), (ScrapMaterial.Cam, 8f))
            });

            list.Add(new ModelDefinition
            {
                Id = "exp_photo_camera",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Photo_Camera" },
                DisplayName = "Field DSLR Camera",
                Kind = PrefabKind.SmallItem,
                BaseValue = 115,
                Rarity = ItemRarity.CokNadir,
                MassKg = 0.75f,
                TargetMaxSizeMeters = 0.20f,
                LootCategory = PileDigLoot.Electronics,
                Profiles = new[] { "elektronik", "ofis", "mahalle" },
                SpawnWeight = 0.75f,
                Cleanable = true,
                Repairable = true,
                ScrapComposition = Comp((ScrapMaterial.Elektronik, 52f), (ScrapMaterial.Plastik, 24f), (ScrapMaterial.Cam, 14f), (ScrapMaterial.Metal, 10f))
            });

            list.Add(new ModelDefinition
            {
                Id = "exp_ir_thermometer",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Thermometer" },
                DisplayName = "Infrared Thermometer",
                Kind = PrefabKind.SmallItem,
                BaseValue = 42,
                Rarity = ItemRarity.Nadir,
                MassKg = 0.35f,
                TargetMaxSizeMeters = 0.21f,
                LootCategory = PileDigLoot.Electronics,
                Profiles = new[] { "elektronik", "hirdavat", "eczane" },
                SpawnWeight = 0.95f,
                Cleanable = true,
                Repairable = true,
                ScrapComposition = elecComp
            });

            list.Add(new ModelDefinition
            {
                Id = "exp_voice_recorder",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Voice_Recorder" },
                DisplayName = "Digital Voice Recorder",
                Kind = PrefabKind.SmallItem,
                BaseValue = 36,
                Rarity = ItemRarity.AzBulunur,
                MassKg = 0.25f,
                TargetMaxSizeMeters = 0.18f,
                LootCategory = PileDigLoot.Electronics,
                Profiles = new[] { "elektronik", "ofis" },
                SpawnWeight = 1.0f,
                Cleanable = true,
                Repairable = true,
                ScrapComposition = elecComp
            });

            list.Add(new ModelDefinition
            {
                Id = "exp_flashlight",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Flashlight" },
                DisplayName = "Heavy-Duty Flashlight",
                Kind = PrefabKind.SmallItem,
                BaseValue = 18,
                Rarity = ItemRarity.AzBulunur,
                MassKg = 0.40f,
                TargetMaxSizeMeters = 0.25f,
                LootCategory = PileDigLoot.Tools,
                Profiles = new[] { "hirdavat", "mahalle", "elektronik" },
                SpawnWeight = 1.1f,
                Cleanable = true,
                Repairable = true,
                ScrapComposition = torchComp
            });

            list.Add(new ModelDefinition
            {
                Id = "exp_pocket_flashlight",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Flashlight_Poquet" },
                DisplayName = "Tactical Pocket Light",
                Kind = PrefabKind.SmallItem,
                BaseValue = 26,
                Rarity = ItemRarity.Nadir,
                MassKg = 0.28f,
                TargetMaxSizeMeters = 0.17f,
                LootCategory = PileDigLoot.Tools,
                Profiles = new[] { "hirdavat", "elektronik", "ofis" },
                SpawnWeight = 0.95f,
                Cleanable = true,
                Repairable = true,
                ScrapComposition = torchComp
            });
        }

        // ==================== 4. GRAMOPHONE-DISK (3 models) ====================

        private static void AddGramophoneDisks(List<ModelDefinition> list)
        {
            const string pack = "gramophone-disk";
            const string fbx = "disk.fbx";
            var vinylComp = Comp((ScrapMaterial.Plastik, 85f), (ScrapMaterial.Kagit, 15f));

            list.Add(new ModelDefinition
            {
                Id = "gd_disk_uk",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "disk_uk" },
                DisplayName = "Vintage UK Gramophone Record",
                Kind = PrefabKind.SmallItem,
                BaseValue = 55,
                Rarity = ItemRarity.Nadir,
                MassKg = 0.30f,
                TargetMaxSizeMeters = 0.32f,
                LootCategory = PileDigLoot.Home,
                Profiles = new[] { "antika", "mahalle" },
                SpawnWeight = 0.85f,
                Cleanable = true,
                Repairable = false,
                ScrapComposition = vinylComp
            });

            list.Add(new ModelDefinition
            {
                Id = "gd_disk_old",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "disk_uk001" },
                DisplayName = "Antique Shellac 78 RPM Record",
                Kind = PrefabKind.SmallItem,
                BaseValue = 85,
                Rarity = ItemRarity.CokNadir,
                MassKg = 0.32f,
                TargetMaxSizeMeters = 0.30f,
                LootCategory = PileDigLoot.Home,
                Profiles = new[] { "antika" },
                SpawnWeight = 0.65f,
                Cleanable = true,
                Repairable = false,
                ScrapComposition = vinylComp
            });

            list.Add(new ModelDefinition
            {
                Id = "gd_disk_ussr",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "disk_uk002" },
                DisplayName = "Rare Melodiya USSR Vinyl Record",
                Kind = PrefabKind.SmallItem,
                BaseValue = 160,
                Rarity = ItemRarity.Efsane,
                MassKg = 0.28f,
                TargetMaxSizeMeters = 0.29f,
                LootCategory = PileDigLoot.Home,
                Profiles = new[] { "antika", "mahalle" },
                SpawnWeight = 0.45f,
                Cleanable = true,
                Repairable = false,
                ScrapComposition = vinylComp
            });
        }

        // ==================== 5. KITCHEN-TOOLS-PACK (11 grouped assemblies from 27 meshes) ====================

        private static void AddKitchenToolsPack(List<ModelDefinition> list)
        {
            const string pack = "kitchen-tools-pack";
            const string fbx = "knife.fbx";
            var steelComp = Comp((ScrapMaterial.Metal, 85f), (ScrapMaterial.Plastik, 15f));
            var ceramicComp = Comp((ScrapMaterial.Cam, 70f), (ScrapMaterial.Karisik, 30f));
            var woodComp = Comp((ScrapMaterial.Ahsap, 100f));

            var items = new (string id, string[] meshes, string name, int value, ItemRarity rarity, float mass, float size, List<ScrapPartDef> comp)[]
            {
                ("kt_frying_pan",    new[] { "Cylinder", "Cylinder.001", "Plane" },
                    "Non-Stick Frying Pan", 26, ItemRarity.AzBulunur, 1.4f, 0.46f, steelComp),
                ("kt_stockpot",      new[] { "Cylinder.002", "Cylinder.003", "Cylinder.004", "Cylinder.005", "Cylinder.006", "Cube.002", "Vert" },
                    "Large Enamel Stockpot", 42, ItemRarity.Nadir, 2.6f, 0.36f, Comp((ScrapMaterial.Metal, 92f), (ScrapMaterial.Plastik, 8f))),
                ("kt_kettle",        new[] { "Cylinder.007", "Cylinder.008", "Vert.002" },
                    "Vintage Stovetop Kettle", 34, ItemRarity.Nadir, 1.2f, 0.26f, Comp((ScrapMaterial.Metal, 90f), (ScrapMaterial.Plastik, 10f))),
                ("kt_chefs_knife",   new[] { "Cube", "Cube.001", "Cube.003", "Cube.004", "Cube.005" },
                    "Forged Chef's Knife", 28, ItemRarity.Nadir, 0.35f, 0.33f, Comp((ScrapMaterial.Metal, 78f), (ScrapMaterial.Ahsap, 22f))),
                ("kt_cutting_board", new[] { "Cube.006" },
                    "Hardwood Cutting Board", 16, ItemRarity.AzBulunur, 1.1f, 0.38f, woodComp),
                ("kt_ceramic_bowl",  new[] { "Cylinder.009" },
                    "Glazed Mixing Bowl", 14, ItemRarity.Yaygin, 0.7f, 0.22f, ceramicComp),
                ("kt_dinner_plate",  new[] { "Cylinder.010" },
                    "Ceramic Dinner Plate", 10, ItemRarity.Yaygin, 0.55f, 0.26f, ceramicComp),
                ("kt_enamel_mug",    new[] { "Cylinder.011", "Cylinder.012", "Vert.001" },
                    "Enamel Coffee Mug", 11, ItemRarity.Yaygin, 0.30f, 0.13f, Comp((ScrapMaterial.Metal, 85f), (ScrapMaterial.Cam, 15f))),
                ("kt_fork",          new[] { "Plane.001" },
                    "Stainless Dinner Fork", 6, ItemRarity.Yaygin, 0.10f, 0.20f, Comp((ScrapMaterial.Metal, 100f))),
                ("kt_spoon",         new[] { "Plane.002" },
                    "Stainless Soup Spoon", 6, ItemRarity.Yaygin, 0.10f, 0.20f, Comp((ScrapMaterial.Metal, 100f))),
                ("kt_table_knife",   new[] { "Plane.003" },
                    "Stainless Table Knife", 7, ItemRarity.Yaygin, 0.12f, 0.22f, Comp((ScrapMaterial.Metal, 100f))),
            };

            foreach (var it in items)
            {
                list.Add(new ModelDefinition
                {
                    Id = it.id,
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = it.meshes,
                    DisplayName = it.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = it.value,
                    Rarity = it.rarity,
                    MassKg = it.mass,
                    TargetMaxSizeMeters = it.size,
                    LootCategory = PileDigLoot.Home,
                    Profiles = new[] { "motel", "mahalle", "market" },
                    SpawnWeight = 0.9f,
                    Cleanable = true,
                    Repairable = false,
                    ScrapComposition = it.comp
                });
            }
        }

        // ==================== 6. RESTAURANT-KITCHEN-SET (35 commercial items from Dishpile.fbx) ====================

        private static void AddRestaurantKitchenSet(List<ModelDefinition> list)
        {
            const string pack = "restaurant-kitchen-set";
            const string fbx = "Dishpile.fbx";
            var steelComp = Comp((ScrapMaterial.Metal, 90f), (ScrapMaterial.Aluminyum, 10f));
            var utensilComp = Comp((ScrapMaterial.Metal, 82f), (ScrapMaterial.Plastik, 18f));
            var glassComp = Comp((ScrapMaterial.Cam, 100f));
            var porcelainComp = Comp((ScrapMaterial.Cam, 65f), (ScrapMaterial.Karisik, 35f));
            var woodComp = Comp((ScrapMaterial.Ahsap, 100f));

            var items = new (string id, string[] meshes, string name, int value, ItemRarity rarity, float mass, float size, List<ScrapPartDef> comp)[]
            {
                // Commercial Cookware (paired with lids where present!)
                ("rk_pot_01", new[] { "SM_Pot_01", "SM_Pot_01_Top" }, "Commercial Stainless Pot",     36, ItemRarity.Nadir,    2.1f, 0.34f, steelComp),
                ("rk_pot_02", new[] { "SM_Pot_02" },                  "Deep Restaurant Stockpot",     44, ItemRarity.Nadir,    3.0f, 0.42f, steelComp),
                ("rk_pot_03", new[] { "SM_Pot_03", "SM_Pot_03_Top" }, "Catering Soup Cauldron",       54, ItemRarity.CokNadir, 3.8f, 0.48f, steelComp),
                ("rk_pot_04", new[] { "SM_Pot_04" },                  "Copper-Base Saucepan",         28, ItemRarity.AzBulunur,1.2f, 0.24f, Comp((ScrapMaterial.Bakir, 35f), (ScrapMaterial.Metal, 65f))),
                ("rk_pot_05", new[] { "SM_Pot_05" },                  "Chef's Boiling Pot",           30, ItemRarity.AzBulunur,1.6f, 0.28f, steelComp),
                ("rk_pot_06", new[] { "SM_Pot_06", "SM_Pot_06_Top" }, "Braising Pot with Lid",        40, ItemRarity.Nadir,    2.2f, 0.38f, steelComp),
                ("rk_pan_01", new[] { "SM_Pan_01" },                  "Heavy Commercial Skillet",     32, ItemRarity.Nadir,    1.9f, 0.44f, steelComp),
                ("rk_pan_02", new[] { "SM_Pan_02" },                  "Shallow Saute Pan",            26, ItemRarity.AzBulunur,1.5f, 0.42f, steelComp),

                // Restaurant Knife Roll (10 specialized chef knives)
                ("rk_knife_01", new[] { "SM_Knife_01" }, "Paring Knife",              12, ItemRarity.Yaygin,    0.14f, 0.20f, utensilComp),
                ("rk_knife_02", new[] { "SM_Knife_02" }, "Utility Kitchen Knife",     14, ItemRarity.Yaygin,    0.18f, 0.23f, utensilComp),
                ("rk_knife_03", new[] { "SM_Knife_03" }, "Serrated Bread Knife",      18, ItemRarity.AzBulunur, 0.24f, 0.30f, utensilComp),
                ("rk_knife_04", new[] { "SM_Knife_04" }, "Santoku Chef Knife",        26, ItemRarity.Nadir,     0.28f, 0.34f, utensilComp),
                ("rk_knife_05", new[] { "SM_Knife_05" }, "Pro French Chef Knife",     32, ItemRarity.Nadir,     0.32f, 0.36f, utensilComp),
                ("rk_knife_06", new[] { "SM_Knife_06" }, "Long Carving Knife",        24, ItemRarity.AzBulunur, 0.26f, 0.38f, utensilComp),
                ("rk_knife_07", new[] { "SM_Knife_07" }, "Butcher's Breaking Knife",  30, ItemRarity.Nadir,     0.35f, 0.39f, utensilComp),
                ("rk_knife_08", new[] { "SM_Knife_08" }, "Heavy Meat Cleaver",        38, ItemRarity.Nadir,     0.55f, 0.36f, steelComp),
                ("rk_knife_09", new[] { "SM_Knife_09" }, "Boning Fillet Knife",       16, ItemRarity.AzBulunur, 0.16f, 0.22f, utensilComp),
                ("rk_knife_10", new[] { "SM_Knife_10" }, "Serrated Steak Knife",      10, ItemRarity.Yaygin,    0.12f, 0.21f, utensilComp),

                // Utensils & Prep Tools
                ("rk_grater",    new[] { "SM_CheeseGrater" },  "Stainless Box Grater",     16, ItemRarity.AzBulunur, 0.45f, 0.26f, steelComp),
                ("rk_eggbeater", new[] { "SM_EggBeater" },     "Rotary Hand Egg Beater",   20, ItemRarity.AzBulunur, 0.35f, 0.25f, utensilComp),
                ("rk_ladle",     new[] { "SM_Ladle" },         "Commercial Soup Ladle",    14, ItemRarity.Yaygin,    0.25f, 0.34f, steelComp),
                ("rk_bigspoon",  new[] { "SM_BigSpoon" },      "Catering Basting Spoon",   12, ItemRarity.Yaygin,    0.22f, 0.30f, steelComp),
                ("rk_mallet",    new[] { "SM_Mallet" },        "Meat Tenderizer Mallet",   18, ItemRarity.AzBulunur, 0.55f, 0.27f, Comp((ScrapMaterial.Aluminyum, 75f), (ScrapMaterial.Ahsap, 25f))),
                ("rk_spatula",   new[] { "SM_Spatula_low" },   "Stainless Grill Spatula",  13, ItemRarity.Yaygin,    0.20f, 0.29f, utensilComp),
                ("rk_fork",      new[] { "SM_Fork" },          "Silverware Dining Fork",    8, ItemRarity.Yaygin,    0.10f, 0.20f, steelComp),
                ("rk_spoon",     new[] { "SM_Spoon" },         "Silverware Dining Spoon",   8, ItemRarity.Yaygin,    0.10f, 0.19f, steelComp),

                // Trays & Butcher Boards
                ("rk_board_lg",  new[] { "SM_CuttingBoard" },       "Butcher Block Board",      24, ItemRarity.AzBulunur, 1.8f, 0.46f, woodComp),
                ("rk_board_sm",  new[] { "SM_CuttingBoard_Small" }, "Prep Cutting Board",       14, ItemRarity.Yaygin,    0.9f, 0.32f, woodComp),
                ("rk_tray_01",   new[] { "SM_DishTray_01" },        "Deep Catering Steam Tray", 26, ItemRarity.AzBulunur, 1.4f, 0.44f, steelComp),
                ("rk_tray_02",   new[] { "SM_DishTray_02" },        "Commercial Dish Rack Tray",30, ItemRarity.Nadir,     1.8f, 0.48f, Comp((ScrapMaterial.Plastik, 70f), (ScrapMaterial.Metal, 30f))),
                ("rk_tray_03",   new[] { "SM_DishTray_03" },        "Stainless Baking Sheet",   18, ItemRarity.AzBulunur, 1.0f, 0.42f, steelComp),

                // Dishes & Transparent Glassware
                ("rk_wineglass", new[] { "SM_WineGlass" },  "Crystal Wine Glass",       18, ItemRarity.AzBulunur, 0.22f, 0.19f, glassComp),
                ("rk_tallglass", new[] { "SM_TallGlass" },  "Tall Highball Glass",      11, ItemRarity.Yaygin,    0.26f, 0.15f, glassComp),
                ("rk_teacup",    new[] { "SM_Teacup" },     "Fine Porcelain Teacup",    15, ItemRarity.AzBulunur, 0.24f, 0.13f, porcelainComp),
                ("rk_cup",       new[] { "SM_Cup" },        "Diner Ceramic Mug",         9, ItemRarity.Yaygin,    0.28f, 0.11f, porcelainComp),
                ("rk_plate_01",  new[] { "SM_Plate_01" },   "Restaurant Charger Plate", 14, ItemRarity.AzBulunur, 0.65f, 0.30f, porcelainComp),
                ("rk_plate_03",  new[] { "SM_Plate_03" },   "Deep Pasta Bowl",          13, ItemRarity.Yaygin,    0.55f, 0.24f, porcelainComp),
                ("rk_plate_04",  new[] { "SM_Plate_04" },   "Porcelain Serving Platter",16, ItemRarity.AzBulunur, 0.75f, 0.32f, porcelainComp),
            };

            foreach (var it in items)
            {
                list.Add(new ModelDefinition
                {
                    Id = it.id,
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = it.meshes,
                    DisplayName = it.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = it.value,
                    Rarity = it.rarity,
                    MassKg = it.mass,
                    TargetMaxSizeMeters = it.size,
                    LootCategory = PileDigLoot.Home,
                    Profiles = new[] { "motel", "market", "mahalle" },
                    SpawnWeight = 0.8f,
                    Cleanable = true,
                    Repairable = false,
                    ScrapComposition = it.comp
                });
            }
        }

        // ==================== 7. OLD-SOFAS (3 individual furniture HeavyItems) ====================

        private static void AddOldSofas(List<ModelDefinition> list)
        {
            const string pack = "old-sofas";
            var sofaComp = Comp((ScrapMaterial.Ahsap, 52f), (ScrapMaterial.Tekstil, 38f), (ScrapMaterial.Metal, 10f));

            list.Add(new ModelDefinition
            {
                Id = "sofa_vintage_armchair",
                PackName = pack,
                SourceRelativePath = "vintage_armchair.obj",
                MeshNames = new[] { "*" },
                DisplayName = "Vintage Upholstered Armchair",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 78,
                Rarity = ItemRarity.Nadir,
                MassKg = 12.5f,
                TargetMaxSizeMeters = 0.92f, // Fits inside dumpsters (<= 1.3m) and trucks!
                LootCategory = PileDigLoot.Home,
                HeavyCategory = PileDigLoot.HFurniture,
                Profiles = new[] { "mahalle", "motel", "antika" },
                Cleanable = true,
                Repairable = false,
                ScrapComposition = sofaComp
            });

            list.Add(new ModelDefinition
            {
                Id = "sofa_vintage_loveseat",
                PackName = pack,
                SourceRelativePath = "vintage_loveseat_2seat.obj",
                MeshNames = new[] { "*" },
                DisplayName = "Vintage Two-Seater Loveseat",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 120,
                Rarity = ItemRarity.Nadir,
                MassKg = 20.0f,
                TargetMaxSizeMeters = 1.48f,
                LootCategory = PileDigLoot.Home,
                HeavyCategory = PileDigLoot.HFurniture,
                Profiles = new[] { "mahalle", "motel", "antika" },
                Cleanable = true,
                Repairable = false,
                ScrapComposition = sofaComp
            });

            list.Add(new ModelDefinition
            {
                Id = "sofa_vintage_3seat",
                PackName = pack,
                SourceRelativePath = "vintage_sofa_3seat.obj",
                MeshNames = new[] { "*" },
                DisplayName = "Vintage Three-Seater Sofa",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 175,
                Rarity = ItemRarity.CokNadir,
                MassKg = 28.0f,
                TargetMaxSizeMeters = 2.05f,
                LootCategory = PileDigLoot.Home,
                HeavyCategory = PileDigLoot.HFurniture,
                Profiles = new[] { "mahalle", "motel", "antika" },
                Cleanable = true,
                Repairable = false,
                ScrapComposition = sofaComp
            });
        }

        // ==================== 8. HALLOWEEN (25 curated seasonal & curiosity props) ====================

        private static void AddHalloweenProps(List<ModelDefinition> list)
        {
            const string pack = "halloween";
            const string fbx = "halloween.fbx";

            var waxComp = Comp((ScrapMaterial.Karisik, 85f), (ScrapMaterial.Tekstil, 15f));
            var plasticNovelty = Comp((ScrapMaterial.Plastik, 85f), (ScrapMaterial.Karisik, 15f));
            var candyComp = Comp((ScrapMaterial.Kagit, 40f), (ScrapMaterial.Plastik, 35f), (ScrapMaterial.Karisik, 25f));
            var woodComp = Comp((ScrapMaterial.Ahsap, 80f), (ScrapMaterial.Metal, 20f));
            var strawComp = Comp((ScrapMaterial.Tekstil, 60f), (ScrapMaterial.Ahsap, 40f));

            // Small lootable Halloween collectibles & decorations
            var smallProps = new (string id, string[] meshes, string name, int value, ItemRarity rarity, float mass, float size, string[] profs, List<ScrapPartDef> comp)[]
            {
                ("hw_jackolantern_01", new[] { "Pumpkin.001" },    "Carved Jack-o'-Lantern",       22, ItemRarity.AzBulunur, 1.4f, 0.34f, new[] { "mahalle", "antika" }, plasticNovelty),
                ("hw_jackolantern_02", new[] { "Pumpkin_01.001" }, "Grinning Pumpkin Lantern",     26, ItemRarity.Nadir,     1.6f, 0.38f, new[] { "mahalle", "antika" }, plasticNovelty),
                ("hw_jackolantern_03", new[] { "Pumpkin_02.001" }, "Tall Spooky Jack-o'-Lantern",  24, ItemRarity.AzBulunur, 1.3f, 0.34f, new[] { "mahalle", "antika" }, plasticNovelty),
                ("hw_jackolantern_04", new[] { "Pumpkin_03.001" }, "Wicked Pumpkin Decor",         28, ItemRarity.Nadir,     1.2f, 0.32f, new[] { "mahalle", "antika" }, plasticNovelty),
                ("hw_pumpkin_01",      new[] { "Pumpkin" },        "Autumn Harvest Pumpkin",       11, ItemRarity.Yaygin,    1.5f, 0.32f, new[] { "market", "mahalle" }, plasticNovelty),
                ("hw_pumpkin_02",      new[] { "Pumpkin_01" },     "Giant Fair Pumpkin",           15, ItemRarity.AzBulunur, 2.0f, 0.38f, new[] { "market", "mahalle" }, plasticNovelty),

                ("hw_candle_01",       new[] { "Candle" },         "Melted Pillar Candle",         10, ItemRarity.Yaygin,    0.35f, 0.20f, new[] { "mahalle", "motel", "antika" }, waxComp),
                ("hw_candle_02",       new[] { "Candle_01" },      "Large Ritual Candle",          18, ItemRarity.AzBulunur, 0.70f, 0.28f, new[] { "antika", "mahalle" }, waxComp),
                ("hw_candle_03",       new[] { "Candle_02" },      "Antique Dripping Candle",      14, ItemRarity.AzBulunur, 0.45f, 0.24f, new[] { "antika", "motel" }, waxComp),
                ("hw_candle_cluster",  new[] { "Candle_03" },      "Gothic Candle Cluster",        34, ItemRarity.Nadir,     1.10f, 0.34f, new[] { "antika", "mahalle" }, waxComp),

                ("hw_candy_bowl",      new[] { "Candy_Bowl" },     "Festive Candy Bowl",           14, ItemRarity.Yaygin,    0.50f, 0.28f, new[] { "mahalle", "market" }, plasticNovelty),
                ("hw_candy_bowl_full", new[] { "Candy_Bowl_S" },   "Full Trick-or-Treat Bowl",     24, ItemRarity.AzBulunur, 0.90f, 0.30f, new[] { "mahalle", "market" }, candyComp),
                ("hw_candy_bucket_01", new[] { "Candy_Container" },   "Jack-o'-Lantern Candy Pail", 16, ItemRarity.AzBulunur, 0.40f, 0.28f, new[] { "mahalle", "market" }, plasticNovelty),
                ("hw_candy_bucket_02", new[] { "Candy_Container_01" },"Ghostly Trick-or-Treat Pail",18, ItemRarity.AzBulunur, 0.42f, 0.28f, new[] { "mahalle", "market" }, plasticNovelty),
                ("hw_candy_bucket_03", new[] { "Candy_Container_02" },"Cauldron Candy Bucket",      22, ItemRarity.Nadir,     0.45f, 0.28f, new[] { "mahalle", "antika" }, plasticNovelty),

                ("hw_sweets_01",       new[] { "Sweets_02" },      "Wrapped Caramel Candy",         6, ItemRarity.Yaygin,    0.12f, 0.16f, new[] { "market", "mahalle" }, candyComp),
                ("hw_sweets_02",       new[] { "Sweets_04" },      "Halloween Chocolate Bar",       8, ItemRarity.Yaygin,    0.15f, 0.18f, new[] { "market", "mahalle" }, candyComp),
                ("hw_sweets_03",       new[] { "Sweets_17" },      "Giant Swirl Lollipop",          9, ItemRarity.Yaygin,    0.18f, 0.24f, new[] { "market", "mahalle" }, candyComp),
                ("hw_sweets_04",       new[] { "Sweets_22" },      "Festive Candy Gift Bag",       14, ItemRarity.AzBulunur, 0.35f, 0.26f, new[] { "market", "mahalle" }, candyComp),
            };

            foreach (var p in smallProps)
            {
                list.Add(new ModelDefinition
                {
                    Id = p.id,
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = p.meshes,
                    DisplayName = p.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = p.value,
                    Rarity = p.rarity,
                    MassKg = p.mass,
                    TargetMaxSizeMeters = p.size,
                    LootCategory = PileDigLoot.Home,
                    Profiles = p.profs,
                    SpawnWeight = 0.7f,
                    Cleanable = true,
                    Repairable = false,
                    ScrapComposition = p.comp
                });
            }

            // Heavy Halloween props & antique curiosities
            list.Add(new ModelDefinition
            {
                Id = "hw_shovel",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Shovel" },
                DisplayName = "Heavy Steel Digging Shovel",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 36,
                Rarity = ItemRarity.AzBulunur,
                MassKg = 4.2f,
                TargetMaxSizeMeters = 1.25f, // Fits dumpsters (<= 1.3m)
                LootCategory = PileDigLoot.Tools,
                HeavyCategory = PileDigLoot.HYard,
                Profiles = new[] { "hirdavat", "mahalle" },
                Cleanable = true,
                Repairable = false,
                ScrapComposition = Comp((ScrapMaterial.Metal, 62f), (ScrapMaterial.Ahsap, 38f))
            });

            list.Add(new ModelDefinition
            {
                Id = "hw_scarecrow_01",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Scarecrow" },
                DisplayName = "Vintage Straw Scarecrow",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 68,
                Rarity = ItemRarity.Nadir,
                MassKg = 11.5f,
                TargetMaxSizeMeters = 1.28f,
                LootCategory = PileDigLoot.Home,
                HeavyCategory = PileDigLoot.HYard,
                Profiles = new[] { "mahalle", "antika" },
                Cleanable = true,
                Repairable = false,
                ScrapComposition = strawComp
            });

            list.Add(new ModelDefinition
            {
                Id = "hw_scarecrow_02",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Scarecrow_01" },
                DisplayName = "Hatless Harvest Scarecrow",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 58,
                Rarity = ItemRarity.Nadir,
                MassKg = 10.0f,
                TargetMaxSizeMeters = 1.22f,
                LootCategory = PileDigLoot.Home,
                HeavyCategory = PileDigLoot.HYard,
                Profiles = new[] { "mahalle", "antika" },
                Cleanable = true,
                Repairable = false,
                ScrapComposition = strawComp
            });

            list.Add(new ModelDefinition
            {
                Id = "hw_tombstone_01",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Stone_02" },
                DisplayName = "Ornamental Carved Headstone",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 82,
                Rarity = ItemRarity.Nadir,
                MassKg = 18.0f,
                TargetMaxSizeMeters = 0.95f,
                LootCategory = PileDigLoot.Home,
                HeavyCategory = PileDigLoot.HOther,
                Profiles = new[] { "antika" },
                Cleanable = true,
                Repairable = false,
                ScrapComposition = Comp((ScrapMaterial.Karisik, 100f))
            });

            list.Add(new ModelDefinition
            {
                Id = "hw_tombstone_02",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Stone_06" },
                DisplayName = "Gothic Stone Monument Prop",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 115,
                Rarity = ItemRarity.CokNadir,
                MassKg = 24.0f,
                TargetMaxSizeMeters = 1.15f,
                LootCategory = PileDigLoot.Home,
                HeavyCategory = PileDigLoot.HOther,
                Profiles = new[] { "antika" },
                Cleanable = true,
                Repairable = false,
                ScrapComposition = Comp((ScrapMaterial.Karisik, 100f))
            });

            list.Add(new ModelDefinition
            {
                Id = "hw_antique_coffin",
                PackName = pack,
                SourceRelativePath = fbx,
                MeshNames = new[] { "Coffin", "Coffin_Top" },
                DisplayName = "Antique Theatrical Coffin",
                Kind = PrefabKind.HeavyItem,
                BaseValue = 210,
                Rarity = ItemRarity.Efsane,
                MassKg = 27.5f,
                TargetMaxSizeMeters = 1.85f,
                LootCategory = PileDigLoot.Home,
                HeavyCategory = PileDigLoot.HFurniture,
                Profiles = new[] { "antika" },
                Cleanable = true,
                Repairable = false,
                CollectionStars = 3,
                CollectionHiddenValue = 320,
                CollectionLore = "A hand-carved wooden stage prop from an old traveling theater troupe.",
                ScrapComposition = woodComp
            });
        }
    }
}
