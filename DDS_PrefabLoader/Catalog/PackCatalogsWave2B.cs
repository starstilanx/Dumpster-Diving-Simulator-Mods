using System.Collections.Generic;
using UnityEngine;

namespace DDS_PrefabLoader.Catalog
{
    /// <summary>
    /// Curated per-model definitions (Wave 2B): Home Kitchen V3 Appliances & Furniture,
    /// Tiny Living Modern Furniture, Village Interior Props, and Trailer Park Props.
    /// </summary>
    internal static class PackCatalogsWave2B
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
            AddHomeKitchenV3(list);
            AddTinyLiving(list);
            AddVillageInterior(list);
            AddTrailerParkProps(list);
        }

        // ==================== 15. HOME KITCHEN V3 (32 modern appliances & furniture) ====================

        private static void AddHomeKitchenV3(List<ModelDefinition> list)
        {
            const string pack = "home-kitchen-v3";
            const string fbx = "lowpoly-Furniture-3.fbx";
            var appComp = Comp((ScrapMaterial.Metal, 48f), (ScrapMaterial.Plastik, 28f), (ScrapMaterial.Elektronik, 24f));
            var furnComp = Comp((ScrapMaterial.Ahsap, 65f), (ScrapMaterial.Metal, 20f), (ScrapMaterial.Tekstil, 15f));

            // Small countertop appliances & kitchenware
            var smalls = new (string mesh, string id, string name, int value, ItemRarity rarity, float mass, float size, bool rep, List<ScrapPartDef> comp)[]
            {
                ("Espresso_Machine_Pro", "hkv3_espresso",    "Pro Barista Espresso Machine", 115, ItemRarity.CokNadir,  4.8f, 0.42f, true,  appComp),
                ("Coffee_Grinder",       "hkv3_grinder",     "Electric Burr Coffee Grinder", 46,  ItemRarity.Nadir,     1.6f, 0.30f, true,  appComp),
                ("Citrus_Juicer",        "hkv3_juicer",      "Chrome Countertop Juicer",     34,  ItemRarity.AzBulunur, 1.4f, 0.34f, true,  appComp),
                ("Food_Processor",       "hkv3_processor",   "Chef Food Processor",          58,  ItemRarity.Nadir,     2.6f, 0.37f, true,  appComp),
                ("Slow_Cooker",          "hkv3_slowcooker",  "Digital Slow Cooker",          44,  ItemRarity.Nadir,     2.8f, 0.36f, true,  appComp),
                ("Waffle_Maker",         "hkv3_waffle",      "Stainless Belgian Waffle Iron",32,  ItemRarity.AzBulunur, 1.5f, 0.26f, true,  appComp),
                ("Bread_Box",            "hkv3_breadbox",    "Oak & Steel Bread Box",        24,  ItemRarity.AzBulunur, 1.3f, 0.36f, false, Comp((ScrapMaterial.Ahsap, 65f), (ScrapMaterial.Metal, 35f))),
                ("Dish_Drying_Rack",     "hkv3_dishrack",    "Chrome Dish Drying Rack",      22,  ItemRarity.Yaygin,    1.2f, 0.38f, false, Comp((ScrapMaterial.Metal, 75f), (ScrapMaterial.Plastik, 25f))),
                ("Fruit_Bowl_Stand",     "hkv3_fruitstand",  "Brass Fruit Bowl Stand",       28,  ItemRarity.AzBulunur, 0.9f, 0.30f, false, Comp((ScrapMaterial.Bakir, 55f), (ScrapMaterial.Ahsap, 45f))),
                ("Sewing_Machine",       "hkv3_sewing",      "Vintage Tabletop Sewing Machine",86,ItemRarity.CokNadir,  4.2f, 0.40f, true,  appComp),
            };

            foreach (var s in smalls)
            {
                list.Add(new ModelDefinition
                {
                    Id = s.id,
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = new[] { s.mesh },
                    DisplayName = s.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = s.value,
                    Rarity = s.rarity,
                    MassKg = s.mass,
                    TargetMaxSizeMeters = s.size,
                    LootCategory = s.rep ? PileDigLoot.Electronics : PileDigLoot.Home,
                    Profiles = new[] { "mahalle", "motel", "market" },
                    SpawnWeight = 0.75f,
                    Cleanable = true,
                    Repairable = s.rep,
                    ScrapComposition = s.comp
                });
            }

            // Heavy appliances & furniture
            var heavies = new (string mesh, string id, string name, int value, float mass, float size, string hcat, bool rep, int stars, int hidden, string lore, List<ScrapPartDef> comp)[]
            {
                ("Tower_Air_Purifier",   "hkv3_purifier",    "HEPA Tower Air Purifier",      82,  5.5f,  0.58f, PileDigLoot.HAppliance, true,  0, 0, "", appComp),
                ("Oil_Radiator_Heater",  "hkv3_heater",      "Oil-Filled Radiator Heater",   68,  9.5f,  0.64f, PileDigLoot.HAppliance, true,  0, 0, "", Comp((ScrapMaterial.Metal, 80f), (ScrapMaterial.Elektronik, 20f))),
                ("Wine_Cooler_Fridge",   "hkv3_winefridge",  "Glass-Door Wine Cooler",       195, 22.0f, 1.24f, PileDigLoot.HAppliance, true,  0, 0, "", appComp),
                ("Gas_Grill_BBQ",        "hkv3_bbq",         "Stainless Gas BBQ Grill",      165, 21.0f, 1.28f, PileDigLoot.HYard,      false, 0, 0, "", Comp((ScrapMaterial.Metal, 90f), (ScrapMaterial.Plastik, 10f))),
                ("Grandfather_Clock",    "hkv3_gfclock",     "Walnut Grandfather Clock",     245, 26.0f, 1.92f, PileDigLoot.HFurniture, true,  3, 360, "A tall walnut pendulum clock with polished brass chimes.", Comp((ScrapMaterial.Ahsap, 70f), (ScrapMaterial.Bakir, 20f), (ScrapMaterial.Cam, 10f))),
                ("Bean_Bag_Chair",       "hkv3_beanbag",     "Mustard Lounger Bean Bag",     54,  5.0f,  1.00f, PileDigLoot.HFurniture, false, 0, 0, "", Comp((ScrapMaterial.Tekstil, 90f), (ScrapMaterial.Plastik, 10f))),
                ("Cat_Tree_Condo",       "hkv3_cattree",     "Multi-Tier Cat Tree Condo",    68,  10.5f, 1.40f, PileDigLoot.HFurniture, false, 0, 0, "", Comp((ScrapMaterial.Ahsap, 50f), (ScrapMaterial.Tekstil, 50f))),
                ("Mop_Bucket_Wringer",   "hkv3_mopbucket",   "Commercial Mop Wringer Bucket",48,  6.0f,  1.15f, PileDigLoot.HBath,      false, 0, 0, "", Comp((ScrapMaterial.Plastik, 65f), (ScrapMaterial.Metal, 35f))),
                ("Step_Ladder_Folding",  "hkv3_stepladder",  "Folding Steel Step Ladder",    52,  6.5f,  1.05f, PileDigLoot.HYard,      false, 0, 0, "", Comp((ScrapMaterial.Aluminyum, 70f), (ScrapMaterial.Metal, 30f))),
                ("Ottoman_Bench",        "hkv3_ottoman",     "Upholstered Storage Ottoman",  76,  11.0f, 1.10f, PileDigLoot.HFurniture, false, 0, 0, "", furnComp),
                ("Butcher_Prep_Table",   "hkv3_butchertbl",  "Stainless Butcher Prep Table", 155, 22.0f, 1.68f, PileDigLoot.HFurniture, false, 0, 0, "", Comp((ScrapMaterial.Metal, 65f), (ScrapMaterial.Ahsap, 35f))),
                ("Breakfast_Table_Round","hkv3_btable",      "Round Oak Breakfast Table",    88,  14.0f, 0.92f, PileDigLoot.HFurniture, false, 0, 0, "", furnComp),
                ("Cafe_Chair_01",        "hkv3_cafechair",   "Modern Coral Cafe Chair",      42,  5.5f,  0.84f, PileDigLoot.HFurniture, false, 0, 0, "", furnComp),
                ("Kitchen_Baker_Rack",   "hkv3_bakerrack",   "Steel & Oak Baker's Rack",     110, 18.0f, 1.72f, PileDigLoot.HFurniture, false, 0, 0, "", Comp((ScrapMaterial.Metal, 60f), (ScrapMaterial.Ahsap, 40f))),
                ("Patio_Swing_Chair",    "hkv3_swingchair",  "Hanging Patio Swing Chair",    160, 21.0f, 1.85f, PileDigLoot.HYard,      false, 0, 0, "", Comp((ScrapMaterial.Metal, 60f), (ScrapMaterial.Tekstil, 40f))),
                ("Recycling_Bin_Dual",   "hkv3_recyclebin",  "Dual-Compartment Recycle Bin", 46,  5.8f,  0.70f, PileDigLoot.HYard,      false, 0, 0, "", Comp((ScrapMaterial.Metal, 65f), (ScrapMaterial.Plastik, 35f))),
                ("Sewing_Machine_Table", "hkv3_sewingtbl",   "Oak Craft & Sewing Table",     92,  13.5f, 0.96f, PileDigLoot.HFurniture, false, 0, 0, "", furnComp),
                ("Towel_Warmer_Rack",    "hkv3_towelwarmer", "Heated Chrome Towel Rack",     64,  6.2f,  0.96f, PileDigLoot.HBath,      true,  0, 0, "", Comp((ScrapMaterial.Metal, 85f), (ScrapMaterial.Elektronik, 15f))),
                ("Wall_Mirror_Standing", "hkv3_mirror",      "Oak Full-Length Mirror",       78,  11.5f, 1.60f, PileDigLoot.HFurniture, false, 0, 0, "", Comp((ScrapMaterial.Cam, 55f), (ScrapMaterial.Ahsap, 45f))),
                ("Clothes_Drying_Rack",  "hkv3_dryingrack",  "Folding Laundry Drying Rack",  38,  4.8f,  1.50f, PileDigLoot.HBath,      false, 0, 0, "", Comp((ScrapMaterial.Metal, 80f), (ScrapMaterial.Plastik, 20f))),
                ("Bunk_Bed",             "hkv3_bunkbed",     "Solid Oak Bunk Bed Frame",     185, 29.0f, 1.98f, PileDigLoot.HFurniture, false, 0, 0, "", furnComp),
                ("BuiltIn_Oven_Tower",   "hkv3_oventower",   "Built-In Double Oven Tower",   230, 29.5f, 1.95f, PileDigLoot.HAppliance, true,  0, 0, "", appComp),
            };

            foreach (var h in heavies)
            {
                list.Add(new ModelDefinition
                {
                    Id = h.id,
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = new[] { h.mesh },
                    DisplayName = h.name,
                    Kind = PrefabKind.HeavyItem,
                    BaseValue = h.value,
                    Rarity = h.value >= 160 ? ItemRarity.CokNadir : ItemRarity.Nadir,
                    MassKg = h.mass,
                    TargetMaxSizeMeters = h.size,
                    LootCategory = PileDigLoot.Home,
                    HeavyCategory = h.hcat,
                    Profiles = new[] { "mahalle", "motel" },
                    Cleanable = true,
                    Repairable = h.rep,
                    CollectionStars = h.stars,
                    CollectionHiddenValue = h.hidden,
                    CollectionLore = h.lore,
                    ScrapComposition = h.comp
                });
            }
        }

        // ==================== 16. TINY LIVING PACK (27 modern designer pieces) ====================

        private static void AddTinyLiving(List<ModelDefinition> list)
        {
            const string pack = "tiny-living";
            const string obj = "tiny_living.obj";
            var furnComp = Comp((ScrapMaterial.Ahsap, 68f), (ScrapMaterial.Tekstil, 22f), (ScrapMaterial.Metal, 10f));
            var elecFurn = Comp((ScrapMaterial.Ahsap, 55f), (ScrapMaterial.Elektronik, 35f), (ScrapMaterial.Metal, 10f));

            var smalls = new (string id, string[] meshes, string name, int value, ItemRarity rarity, float mass, float size, bool rep)[]
            {
                ("tl_bookends",    new[] { "TinyLiving_BotanicalBookends" },                      "Botanical Ceramic Bookends",   28, ItemRarity.AzBulunur, 1.4f, 0.36f, false),
                ("tl_desklamp",    new[] { "TinyLiving_TheModernDeskLamp" },                      "Mid-Century Desk Lamp",        36, ItemRarity.Nadir,     1.2f, 0.42f, true),
                ("tl_zen_garden",  new[] { "TinyLiving_MyKindaZen", "s4studio_mesh_2.002" },      "Tabletop Zen Rock Garden",     32, ItemRarity.Nadir,     1.5f, 0.38f, false),
                ("tl_minigarden",  new[] { "TinyLiving_VerticalMiniGarden" },                     "Vertical Tabletop Herb Planter",26,ItemRarity.AzBulunur, 1.2f, 0.44f, false),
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
                    Profiles = new[] { "mahalle", "ofis", "antika" },
                    SpawnWeight = 0.75f,
                    Cleanable = true,
                    Repairable = s.rep,
                    ScrapComposition = furnComp
                });
            }

            var heavies = new (string id, string[] meshes, string name, int value, float mass, float size, string hcat, bool rep, List<ScrapPartDef> comp)[]
            {
                ("tl_armchair",     new[] { "TinyLiving_LovelyArmchair" },                                          "Designer Mid-Century Armchair",   105, 13.5f, 1.02f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_diningchair",  new[] { "TinyLiving_LovelyDiningChair" },                                       "Scandinavian Dining Chair",       58,  6.5f,  0.96f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_loveseat",     new[] { "TinyLiving_LovelyLoveseat" },                                          "Designer Compact Loveseat",       145, 19.0f, 1.75f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_pouffe",       new[] { "TinyLiving_ModernPouffe" },                                            "Knitted Modern Pouffe Ottoman",   48,  4.8f,  0.60f, PileDigLoot.HFurniture, false, Comp((ScrapMaterial.Tekstil, 85f), (ScrapMaterial.Ahsap, 15f))),
                ("tl_coffeetable",  new[] { "TinyLiving_SirCumferenceCoffeeTable" },                                "Round Mid-Century Coffee Table",  76,  10.5f, 0.74f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_endtable",     new[] { "TinyLiving_NotATableEnd" },                                            "Modern Round End Table",          56,  7.5f,  0.64f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_barstool",     new[] { "TinyLiving_NotQuiteOrbitalSitting" },                                  "Swivel Bistro Bar Stool",         52,  6.2f,  1.00f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_highdining",   new[] { "TinyLiving_OrbitalHighDining", "s4studio_mesh_2.005" },                "Orbital Pub High Table",          88,  12.0f, 0.96f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_console",      new[] { "TinyLiving_TinyConsole" },                                             "Compact Entryway Console",        72,  10.0f, 0.79f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_desk",         new[] { "TinyLiving_TinyDeskForTinyLiving" },                                   "Compact Home Office Desk",        94,  13.0f, 0.98f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_openshelf",    new[] { "TinyLiving_OpenShelf", "s4studio_mesh_2.004" },                        "Nordic Open Bookshelf",           86,  12.5f, 1.00f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_tieredshelf",  new[] { "TinyLiving_TieredShelf", "s4studio_mesh_1.003" },                      "Tiered Display Shelving Unit",    92,  13.5f, 1.04f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_dresser_sm",   new[] { "TinyLiving_StubbyCubbyDresser" },                                      "Cubby Storage Dresser",           115, 18.0f, 1.32f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_dresser_tall", new[] { "TinyLiving_PowerTowerDresser" },                                       "Tall Slimline Dresser",           128, 19.5f, 1.48f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_bookcase",     new[] { "TinyLiving_PowerTowerBookcase", "s4studio_mesh_1.002" },               "Tall Modular Bookcase",           145, 22.0f, 1.85f, PileDigLoot.HFurniture, false, furnComp),
                ("tl_media_center", new[] { "TinyLiving_MediaMarathoner", "s4studio_mesh_3" },                      "All-in-One Media TV Unit",        225, 26.0f, 1.85f, PileDigLoot.HAppliance, true,  elecFurn),
                ("tl_wall_tv",      new[] { "TinyLiving_MediaMarathoner_AllontheWall", "s4studio_mesh_3.001" },     "Compact Wall-Mount TV Shelf",     165, 15.0f, 1.18f, PileDigLoot.HAppliance, true,  elecFurn),
                ("tl_floorlamp",    new[] { "TinyLiving_LampWithoutStorage" },                                      "Arc Designer Floor Lamp",         74,  7.5f,  1.65f, PileDigLoot.HFurniture, true,  Comp((ScrapMaterial.Metal, 65f), (ScrapMaterial.Tekstil, 25f), (ScrapMaterial.Elektronik, 10f))),
                ("tl_pendant",      new[] { "TinyLiving_DonTrippLightFixture" },                                    "Designer Chandelier Fixture",     84,  6.0f,  0.78f, PileDigLoot.HFurniture, true,  Comp((ScrapMaterial.Metal, 60f), (ScrapMaterial.Cam, 30f), (ScrapMaterial.Elektronik, 10f))),
                ("tl_mirror",       new[] { "TinytLiving_MiracleMirror", "s4studio_mesh_2.003" },                   "Oval Designer Wall Mirror",       64,  5.5f,  0.75f, PileDigLoot.HFurniture, false, Comp((ScrapMaterial.Cam, 65f), (ScrapMaterial.Ahsap, 35f))),
                ("tl_wallart",      new[] { "TinyLiving_SimpleandCleanArt" },                                       "Minimalist Geometric Canvas",     52,  3.2f,  0.84f, PileDigLoot.HFurniture, false, Comp((ScrapMaterial.Ahsap, 60f), (ScrapMaterial.Tekstil, 40f))),
                ("tl_lavatory",     new[] { "TinyLiving_CompactLavatory" },                                         "Compact Porcelain Toilet",        88,  18.0f, 0.88f, PileDigLoot.HBath,      false, Comp((ScrapMaterial.Cam, 80f), (ScrapMaterial.Plastik, 20f))),
                ("tl_vanity",       new[] { "TinyLiving_TheSinkzBathroomVanity" },                                  "Modern Bathroom Sink Vanity",     138, 20.0f, 1.28f, PileDigLoot.HBath,      false, Comp((ScrapMaterial.Ahsap, 55f), (ScrapMaterial.Cam, 35f), (ScrapMaterial.Metal, 10f))),
            };

            foreach (var h in heavies)
            {
                list.Add(new ModelDefinition
                {
                    Id = h.id,
                    PackName = pack,
                    SourceRelativePath = obj,
                    MeshNames = h.meshes,
                    DisplayName = h.name,
                    Kind = PrefabKind.HeavyItem,
                    BaseValue = h.value,
                    Rarity = h.value >= 150 ? ItemRarity.CokNadir : ItemRarity.Nadir,
                    MassKg = h.mass,
                    TargetMaxSizeMeters = h.size,
                    LootCategory = PileDigLoot.Home,
                    HeavyCategory = h.hcat,
                    Profiles = new[] { "mahalle", "motel" },
                    Cleanable = true,
                    Repairable = h.rep,
                    ScrapComposition = h.comp
                });
            }
        }

        // ==================== 17. VILLAGE INTERIOR (32 vintage household & furniture items) ====================

        private static void AddVillageInterior(List<ModelDefinition> list)
        {
            const string pack = "village-interior";
            const string fbx = "Objects_Interior(Village)_Demo.fbx";
            var furnComp = Comp((ScrapMaterial.Ahsap, 70f), (ScrapMaterial.Tekstil, 20f), (ScrapMaterial.Metal, 10f));
            var elecComp = Comp((ScrapMaterial.Elektronik, 45f), (ScrapMaterial.Plastik, 35f), (ScrapMaterial.Metal, 20f));

            var smalls = new (string id, string[] meshes, string name, int value, ItemRarity rarity, float mass, float size, bool rep, string cat, string[] profs, List<ScrapPartDef> comp)[]
            {
                ("vi_alarm_01",     new[] { "Alarm_clock" },      "Retro Bedside Alarm Clock",    18, ItemRarity.AzBulunur, 0.45f, 0.18f, true,  PileDigLoot.Electronics, new[] { "mahalle", "motel" }, elecComp),
                ("vi_alarm_02",     new[] { "Alarm_clock_01" },   "Twin-Bell Vintage Clock",      26, ItemRarity.Nadir,     0.55f, 0.20f, true,  PileDigLoot.Home,        new[] { "antika", "mahalle" }, Comp((ScrapMaterial.Metal, 75f), (ScrapMaterial.Cam, 25f))),
                ("vi_phone_01",     new[] { "Phone" },            "Rotary Dial Landline Phone",   38, ItemRarity.Nadir,     1.10f, 0.25f, true,  PileDigLoot.Electronics, new[] { "antika", "ofis", "mahalle" }, elecComp),
                ("vi_phone_02",     new[] { "Phone_01" },         "Bakelite Desk Telephone",      44, ItemRarity.Nadir,     1.20f, 0.25f, true,  PileDigLoot.Electronics, new[] { "antika", "ofis" }, elecComp),
                ("vi_radio_01",     new[] { "Radio_01" },         "Cabinet Tube Radio",           68, ItemRarity.CokNadir,  2.80f, 0.42f, true,  PileDigLoot.Electronics, new[] { "antika", "elektronik" }, elecComp),
                ("vi_radio_02",     new[] { "Radio_02" },         "Transistor Tabletop Radio",    34, ItemRarity.Nadir,     1.20f, 0.32f, true,  PileDigLoot.Electronics, new[] { "elektronik", "mahalle" }, elecComp),
                ("vi_radio_03",     new[] { "Radio_03" },         "Portable FM Field Radio",      28, ItemRarity.AzBulunur, 0.90f, 0.30f, true,  PileDigLoot.Electronics, new[] { "elektronik", "mahalle" }, elecComp),
                ("vi_desklamp_01",  new[] { "Desk_lamp" },        "Classic Green-Shade Desk Lamp",34, ItemRarity.Nadir,     1.40f, 0.40f, true,  PileDigLoot.Home,        new[] { "ofis", "antika" }, Comp((ScrapMaterial.Metal, 65f), (ScrapMaterial.Cam, 25f), (ScrapMaterial.Elektronik, 10f))),
                ("vi_desklamp_02",  new[] { "Desk_lamp_01" },     "Brass Banker Desk Lamp",       40, ItemRarity.Nadir,     1.50f, 0.42f, true,  PileDigLoot.Home,        new[] { "ofis", "antika" }, Comp((ScrapMaterial.Bakir, 60f), (ScrapMaterial.Cam, 30f), (ScrapMaterial.Elektronik, 10f))),
                ("vi_lamp_01",      new[] { "Lamp" },             "Glowing Parlor Table Lamp",    32, ItemRarity.AzBulunur, 1.30f, 0.42f, true,  PileDigLoot.Home,        new[] { "mahalle", "motel" }, Comp((ScrapMaterial.Cam, 50f), (ScrapMaterial.Tekstil, 35f), (ScrapMaterial.Elektronik, 15f))),
                ("vi_lamp_02",      new[] { "Lamp_02" },          "Vintage Ceramic Table Lamp",   28, ItemRarity.AzBulunur, 1.20f, 0.40f, true,  PileDigLoot.Home,        new[] { "mahalle", "motel" }, Comp((ScrapMaterial.Cam, 55f), (ScrapMaterial.Tekstil, 35f), (ScrapMaterial.Elektronik, 10f))),
                ("vi_focus_01",     new[] { "Focus" },            "Stage Spotlight Fixture",      36, ItemRarity.Nadir,     1.60f, 0.28f, true,  PileDigLoot.Electronics, new[] { "elektronik", "hirdavat" }, elecComp),
                ("vi_palette",      new[] { "Palette" },          "Wooden Artist Paint Palette",  16, ItemRarity.AzBulunur, 0.25f, 0.30f, false, PileDigLoot.Paper,       new[] { "antika", "mahalle" }, Comp((ScrapMaterial.Ahsap, 100f))),
                ("vi_platerack",    new[] { "Plate_rack" },       "Loaded Wooden Dish Rack",      26, ItemRarity.AzBulunur, 2.20f, 0.44f, false, PileDigLoot.Home,        new[] { "motel", "mahalle" }, Comp((ScrapMaterial.Ahsap, 50f), (ScrapMaterial.Cam, 50f))),
                ("vi_flower_01",    new[] { "Flower_Table" },     "Tall Floral Glass Vase",       22, ItemRarity.AzBulunur, 0.90f, 0.42f, false, PileDigLoot.Home,        new[] { "mahalle", "motel" }, Comp((ScrapMaterial.Cam, 80f), (ScrapMaterial.Karisik, 20f))),
                ("vi_painting_01",  new[] { "Painting" },         "Framed Countryside Oil Painting",62,ItemRarity.Nadir,    1.80f, 0.48f, false, PileDigLoot.Home,        new[] { "antika", "mahalle" }, Comp((ScrapMaterial.Ahsap, 70f), (ScrapMaterial.Tekstil, 30f))),
                ("vi_painting_02",  new[] { "Painting_01" },      "Vintage Portrait Oil Canvas",  75, ItemRarity.CokNadir,  1.90f, 0.48f, false, PileDigLoot.Home,        new[] { "antika" }, Comp((ScrapMaterial.Ahsap, 70f), (ScrapMaterial.Tekstil, 30f))),
            };

            foreach (var s in smalls)
            {
                list.Add(new ModelDefinition
                {
                    Id = s.id,
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = s.meshes,
                    DisplayName = s.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = s.value,
                    Rarity = s.rarity,
                    MassKg = s.mass,
                    TargetMaxSizeMeters = s.size,
                    LootCategory = s.cat,
                    Profiles = s.profs,
                    SpawnWeight = 0.7f,
                    Cleanable = true,
                    Repairable = s.rep,
                    ScrapComposition = s.comp
                });
            }

            var heavies = new (string id, string[] meshes, string name, int value, float mass, float size, string hcat, bool rep, List<ScrapPartDef> comp)[]
            {
                ("vi_armchair_01", new[] { "Armchair" },                                                     "Plush Village Armchair",       74,  13.0f, 1.05f, PileDigLoot.HFurniture, false, furnComp),
                ("vi_armchair_02", new[] { "Armchair_02" },                                                  "Tufted Wingback Armchair",     88,  14.0f, 1.12f, PileDigLoot.HFurniture, false, furnComp),
                ("vi_sofa_01",     new[] { "Armchair_04" },                                                  "Country Floral Three-Seater",  150, 26.0f, 2.00f, PileDigLoot.HFurniture, false, furnComp),
                ("vi_sofa_02",     new[] { "Armchair_06" },                                                  "Vintage Parlor Settee",        138, 23.0f, 1.85f, PileDigLoot.HFurniture, false, furnComp),
                ("vi_chair_01",    new[] { "Chair" },                                                        "Carved Farmhouse Dining Chair",42,  6.0f,  0.98f, PileDigLoot.HFurniture, false, furnComp),
                ("vi_chair_02",    new[] { "Chair_03" },                                                     "Cottage Spindle Chair",        38,  5.5f,  0.94f, PileDigLoot.HFurniture, false, furnComp),
                ("vi_bookcase_01", new[] { "Bookcase" },                                                     "Low Country Bookcase",         82,  16.0f, 1.25f, PileDigLoot.HFurniture, false, furnComp),
                ("vi_bookcase_02", new[] { "Bookcase_01" },                                                  "Tall Oak Village Bookcase",    124, 24.0f, 1.75f, PileDigLoot.HFurniture, false, furnComp),
                ("vi_drawers_01",  new[] { "Chest_drawers" },                                                "Rustic Chest of Drawers",      96,  19.0f, 1.08f, PileDigLoot.HFurniture, false, furnComp),
                ("vi_table_01",    new[] { "Table" },                                                        "Heavy Farmhouse Dining Table", 118, 22.0f, 1.65f, PileDigLoot.HFurniture, false, furnComp),
                ("vi_wardrobe_01", new[] { "Wardrobe" },                                                     "Antique Wooden Wardrobe",      162, 28.0f, 1.85f, PileDigLoot.HFurniture, false, furnComp),
                ("vi_fan_01",      new[] { "Ventilator", "blades" },                                         "Standing Pedestal Fan",        52,  6.5f,  1.25f, PileDigLoot.HAppliance, true,  elecComp),
                ("vi_fridge_01",   new[] { "Refrigerator.001", "Refrigerator_Door.001", "Refrigerator_Door_01.001" }, "Retro Enamel Refrigerator", 185, 29.0f, 1.78f, PileDigLoot.HAppliance, true, Comp((ScrapMaterial.Metal, 72f), (ScrapMaterial.Plastik, 18f), (ScrapMaterial.Elektronik, 10f))),
                ("vi_stove_01",    new[] { "Stove" },                                                        "Country Gas Range Stove",      135, 25.0f, 1.05f, PileDigLoot.HAppliance, true,  Comp((ScrapMaterial.Metal, 85f), (ScrapMaterial.Cam, 15f))),
                ("vi_trashcan_01", new[] { "Trash_can" },                                                    "Vintage Step Trash Can",       28,  4.0f,  0.65f, PileDigLoot.HYard,      false, Comp((ScrapMaterial.Metal, 80f), (ScrapMaterial.Plastik, 20f))),
            };

            foreach (var h in heavies)
            {
                list.Add(new ModelDefinition
                {
                    Id = h.id,
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = h.meshes,
                    DisplayName = h.name,
                    Kind = PrefabKind.HeavyItem,
                    BaseValue = h.value,
                    Rarity = h.value >= 135 ? ItemRarity.CokNadir : ItemRarity.Nadir,
                    MassKg = h.mass,
                    TargetMaxSizeMeters = h.size,
                    LootCategory = PileDigLoot.Home,
                    HeavyCategory = h.hcat,
                    Profiles = new[] { "mahalle", "antika", "motel" },
                    Cleanable = true,
                    Repairable = h.rep,
                    ScrapComposition = h.comp
                });
            }
        }

        // ==================== 18. TRAILER PARK PROPS (35 Americana household & garage items) ====================

        private static void AddTrailerParkProps(List<ModelDefinition> list)
        {
            const string pack = "trailer-park-props";
            const string fbx = "Trailer_Park_Props.fbx";
            var appComp = Comp((ScrapMaterial.Plastik, 45f), (ScrapMaterial.Elektronik, 35f), (ScrapMaterial.Metal, 20f));
            var metalComp = Comp((ScrapMaterial.Metal, 88f), (ScrapMaterial.Plastik, 12f));
            var ceramicComp = Comp((ScrapMaterial.Cam, 70f), (ScrapMaterial.Karisik, 30f));

            var smalls = new (string id, string[] meshes, string name, int value, ItemRarity rarity, float mass, float size, bool rep, string cat, string[] profs, List<ScrapPartDef> comp)[]
            {
                ("tp_blender",       new[] { "Blender", "Blender_cup", "Blender_Top" }, "Countertop Glass Blender",  34, ItemRarity.AzBulunur, 1.8f, 0.36f, true,  PileDigLoot.Electronics, new[] { "mahalle", "motel" }, appComp),
                ("tp_coffeemaker",   new[] { "Coffee_maker" },                          "Drip Coffee Maker",         30, ItemRarity.AzBulunur, 1.6f, 0.34f, true,  PileDigLoot.Electronics, new[] { "mahalle", "motel", "ofis" }, appComp),
                ("tp_toaster",       new[] { "Toaster" },                               "Chrome Two-Slice Toaster",  24, ItemRarity.AzBulunur, 1.3f, 0.30f, true,  PileDigLoot.Electronics, new[] { "mahalle", "motel" }, appComp),
                ("tp_microwave",     new[] { "Microwave" },                             "Compact Countertop Microwave",48,ItemRarity.Nadir,    4.5f, 0.46f, true,  PileDigLoot.Electronics, new[] { "mahalle", "motel", "elektronik" }, appComp),
                ("tp_casserole_01",  new[] { "Casserole", "Casserole_T" },              "Glass-Lid Casserole Pot",   26, ItemRarity.AzBulunur, 1.8f, 0.34f, false, PileDigLoot.Home,        new[] { "mahalle", "motel" }, metalComp),
                ("tp_casserole_02",  new[] { "Casserole_01", "Casserole_T_01" },        "Enamel Dutch Oven",         30, ItemRarity.Nadir,     2.1f, 0.36f, false, PileDigLoot.Home,        new[] { "mahalle", "motel" }, metalComp),
                ("tp_stewpot",       new[] { "stewpot", "stewpot_T" },                  "Covered Home Stewpot",      22, ItemRarity.AzBulunur, 1.4f, 0.25f, false, PileDigLoot.Home,        new[] { "mahalle", "motel" }, metalComp),
                ("tp_skillet_01",    new[] { "Skillet" },                               "Heavy Diner Frying Skillet",24, ItemRarity.AzBulunur, 1.5f, 0.42f, false, PileDigLoot.Home,        new[] { "mahalle", "motel" }, metalComp),
                ("tp_skillet_02",    new[] { "Skillet_01" },                            "Small Omelette Pan",        16, ItemRarity.Yaygin,    0.9f, 0.34f, false, PileDigLoot.Home,        new[] { "mahalle", "motel" }, metalComp),
                ("tp_knifeblock",    new[] { "knife _holder" },                         "Wooden Counter Knife Block",28, ItemRarity.Nadir,     1.3f, 0.34f, false, PileDigLoot.Home,        new[] { "mahalle", "motel" }, Comp((ScrapMaterial.Ahsap, 55f), (ScrapMaterial.Metal, 45f))),
                ("tp_cutleryholder", new[] { "cutlery_holder" },                        "Silverware Drying Caddy",   15, ItemRarity.Yaygin,    0.5f, 0.24f, false, PileDigLoot.Home,        new[] { "mahalle", "motel" }, metalComp),
                ("tp_radio_01",      new[] { "Radio" },                                 "Vintage Trailer Boombox",   42, ItemRarity.Nadir,     2.2f, 0.44f, true,  PileDigLoot.Electronics, new[] { "mahalle", "elektronik" }, appComp),
                ("tp_radio_02",      new[] { "Radio_01" },                              "Retro Wood-Grain Radio",    48, ItemRarity.Nadir,     2.4f, 0.44f, true,  PileDigLoot.Electronics, new[] { "mahalle", "antika" }, appComp),
                ("tp_alarm_01",      new[] { "alarm_clock" },                           "Classic Bedside Clock",     18, ItemRarity.AzBulunur, 0.4f, 0.22f, true,  PileDigLoot.Home,        new[] { "mahalle", "motel" }, appComp),
                ("tp_wallclock",     new[] { "Clock" },                                 "Round Kitchen Wall Clock",  20, ItemRarity.AzBulunur, 0.7f, 0.34f, true,  PileDigLoot.Home,        new[] { "mahalle", "ofis" }, appComp),
                ("tp_lamp_01",       new[] { "Lamp" },                                  "Shaded Bedside Lamp",       24, ItemRarity.AzBulunur, 1.2f, 0.44f, true,  PileDigLoot.Home,        new[] { "mahalle", "motel" }, Comp((ScrapMaterial.Tekstil, 40f), (ScrapMaterial.Metal, 45f), (ScrapMaterial.Elektronik, 15f))),
                ("tp_wateringcan",   new[] { "Watering_can" },                          "Galvanized Watering Can",   19, ItemRarity.AzBulunur, 0.8f, 0.38f, false, PileDigLoot.Tools,       new[] { "hirdavat", "mahalle" }, metalComp),
                ("tp_vase_01",       new[] { "Vase" },                                  "Painted Ceramic Vase",      20, ItemRarity.AzBulunur, 0.8f, 0.30f, false, PileDigLoot.Home,        new[] { "mahalle", "antika" }, ceramicComp),
                ("tp_vase_02",       new[] { "Vase_02" },                               "Tall Terracotta Amphora",   26, ItemRarity.Nadir,     1.0f, 0.34f, false, PileDigLoot.Home,        new[] { "antika", "mahalle" }, ceramicComp),
                ("tp_figurine",      new[] { "figurine" },                              "Carved Wooden Figurine",    32, ItemRarity.Nadir,     0.4f, 0.24f, false, PileDigLoot.Home,        new[] { "antika", "mahalle" }, Comp((ScrapMaterial.Ahsap, 100f))),
                ("tp_shampoo",       new[] { "Champoo" },                               "Family Shampoo Bottle",      9, ItemRarity.Yaygin,    0.5f, 0.24f, false, PileDigLoot.Personal,    new[] { "eczane", "market", "motel" }, Comp((ScrapMaterial.Plastik, 100f))),
                ("tp_coffee_tin",    new[] { "Coffe" },                                 "Ground Roast Coffee Tin",   12, ItemRarity.Yaygin,    0.4f, 0.18f, false, PileDigLoot.Food,        new[] { "market", "motel" }, Comp((ScrapMaterial.Metal, 75f), (ScrapMaterial.Plastik, 25f))),
                ("tp_olive_oil",     new[] { "olive_oil" },                             "Extra Virgin Olive Oil",    14, ItemRarity.Yaygin,    0.6f, 0.26f, false, PileDigLoot.Food,        new[] { "market", "motel" }, Comp((ScrapMaterial.Cam, 100f))),
                ("tp_soap",          new[] { "soap" },                                  "Artisan Bar Soap",           7, ItemRarity.Yaygin,    0.15f,0.12f, false, PileDigLoot.Personal,    new[] { "eczane", "motel" }, Comp((ScrapMaterial.Karisik, 100f))),
                ("tp_toiletpaper",   new[] { "toilet_paper" },                          "Toilet Paper Value Pack",    8, ItemRarity.Yaygin,    0.35f,0.22f, false, PileDigLoot.Personal,    new[] { "market", "motel" }, Comp((ScrapMaterial.Kagit, 100f))),
            };

            foreach (var s in smalls)
            {
                list.Add(new ModelDefinition
                {
                    Id = s.id,
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = s.meshes,
                    DisplayName = s.name,
                    Kind = PrefabKind.SmallItem,
                    BaseValue = s.value,
                    Rarity = s.rarity,
                    MassKg = s.mass,
                    TargetMaxSizeMeters = s.size,
                    LootCategory = s.cat,
                    Profiles = s.profs,
                    SpawnWeight = 0.7f,
                    Cleanable = s.cat != PileDigLoot.Food && s.cat != PileDigLoot.Personal,
                    Repairable = s.rep,
                    ScrapComposition = s.comp
                });
            }

            // Heavy Trailer Park items
            var heavies = new (string id, string[] meshes, string name, int value, float mass, float size, string hcat, bool rep, List<ScrapPartDef> comp)[]
            {
                ("tp_crt_tv_01",   new[] { "TV" },                                              "Retro Box CRT Television",     88,  14.0f, 0.65f, PileDigLoot.HAppliance, true,  appComp),
                ("tp_crt_tv_02",   new[] { "TV_01" },                                           "Large Console CRT TV",         118, 19.5f, 0.85f, PileDigLoot.HAppliance, true,  appComp),
                ("tp_window_ac",   new[] { "air-conditioning.006" },                            "Window-Box Air Conditioner",   112, 17.0f, 0.72f, PileDigLoot.HAppliance, true,  Comp((ScrapMaterial.Metal, 50f), (ScrapMaterial.Bakir, 25f), (ScrapMaterial.Elektronik, 25f))),
                ("tp_antenna",     new[] { "Antenna." },                                        "Aluminum Rooftop TV Antenna",  46,  4.2f,  1.25f, PileDigLoot.HYard,      false, Comp((ScrapMaterial.Aluminyum, 85f), (ScrapMaterial.Metal, 15f))),
                ("tp_fusebox",     new[] { "Fuse_box", "Fuse_box_Top", "Fuse_box_M", "Fuse" },  "Metal Electrical Fuse Box",    74,  7.5f,  0.76f, PileDigLoot.HYard,      true,  Comp((ScrapMaterial.Metal, 65f), (ScrapMaterial.Bakir, 25f), (ScrapMaterial.Elektronik, 10f))),
                ("tp_couch",       new[] { "Couch" },                                           "Worn Trailer Park Couch",      98,  23.0f, 1.95f, PileDigLoot.HFurniture, false, Comp((ScrapMaterial.Ahsap, 50f), (ScrapMaterial.Tekstil, 40f), (ScrapMaterial.Metal, 10f))),
                ("tp_armchair",    new[] { "Armchair" },                                        "Vintage Plaid Armchair",       62,  11.5f, 1.02f, PileDigLoot.HFurniture, false, Comp((ScrapMaterial.Ahsap, 50f), (ScrapMaterial.Tekstil, 40f), (ScrapMaterial.Metal, 10f))),
                ("tp_stove",       new[] { "Stove" },                                           "Compact Trailer Gas Stove",    115, 22.0f, 1.08f, PileDigLoot.HAppliance, true,  metalComp),
                ("tp_trashcan",    new[] { "trash_can_metal", "trash_can_metal_top" },          "Galvanized Alley Trash Can",   36,  5.5f,  0.88f, PileDigLoot.HYard,      false, metalComp),
                ("tp_washbasin",   new[] { "washbasin_01", "washbasin_M_01", "washbasin_M2_01"},"Porcelain Pedestal Sink",      68,  14.0f, 0.64f, PileDigLoot.HBath,      false, Comp((ScrapMaterial.Cam, 80f), (ScrapMaterial.Metal, 20f))),
            };

            foreach (var h in heavies)
            {
                list.Add(new ModelDefinition
                {
                    Id = h.id,
                    PackName = pack,
                    SourceRelativePath = fbx,
                    MeshNames = h.meshes,
                    DisplayName = h.name,
                    Kind = PrefabKind.HeavyItem,
                    BaseValue = h.value,
                    Rarity = h.value >= 110 ? ItemRarity.Nadir : ItemRarity.AzBulunur,
                    MassKg = h.mass,
                    TargetMaxSizeMeters = h.size,
                    LootCategory = PileDigLoot.Home,
                    HeavyCategory = h.hcat,
                    Profiles = new[] { "mahalle", "hirdavat", "motel" },
                    Cleanable = true,
                    Repairable = h.rep,
                    ScrapComposition = h.comp
                });
            }
        }
    }
}
