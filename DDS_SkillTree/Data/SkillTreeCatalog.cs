using System;
using System.Collections.Generic;
using UnityEngine;

namespace DDS_SkillTree.Data
{
    /// <summary>
    /// Complete catalog of 6 skill categories and 48 multi-branching nodes (36 minor + 12 Keystones).
    /// </summary>
    public static class SkillTreeCatalog
    {
        public static readonly CategoryMeta[] Categories = new CategoryMeta[]
        {
            new CategoryMeta
            {
                Category = SkillCategory.Scavenging,
                DisplayName = "Scavenging",
                Subtitle = "Dumpsters, Loot Luck & Tools",
                IconFile = "cat_scavenging.png",
                AccentColor = new Color(0.94f, 0.75f, 0.23f, 1f)
            },
            new CategoryMeta
            {
                Category = SkillCategory.Endurance,
                DisplayName = "Endurance",
                Subtitle = "Needs, Movement & Carrying",
                IconFile = "cat_endurance.png",
                AccentColor = new Color(0.20f, 0.76f, 0.47f, 1f)
            },
            new CategoryMeta
            {
                Category = SkillCategory.Salvage,
                DisplayName = "Salvage & Scrap",
                Subtitle = "Scrapyard, Weighing & Upcycling",
                IconFile = "cat_salvage.png",
                AccentColor = new Color(0.96f, 0.62f, 0.08f, 1f)
            },
            new CategoryMeta
            {
                Category = SkillCategory.Trade,
                DisplayName = "Hustle & Trade",
                Subtitle = "Flea Market, Pawn & Door Sales",
                IconFile = "cat_trade.png",
                AccentColor = new Color(0.22f, 0.85f, 0.66f, 1f)
            },
            new CategoryMeta
            {
                Category = SkillCategory.Vehicles,
                DisplayName = "Hauling & Vehicles",
                Subtitle = "Driving, Fuel & Chassis",
                IconFile = "cat_vehicles.png",
                AccentColor = new Color(0.20f, 0.60f, 0.94f, 1f)
            },
            new CategoryMeta
            {
                Category = SkillCategory.StreetSmarts,
                DisplayName = "Street Smarts",
                Subtitle = "Reputation, Odd Jobs & Law",
                IconFile = "cat_streetsmarts.png",
                AccentColor = new Color(0.46f, 0.56f, 0.99f, 1f)
            }
        };

        private static readonly List<SkillNodeDef> _allNodes = new List<SkillNodeDef>();
        private static readonly Dictionary<string, SkillNodeDef> _byId = new Dictionary<string, SkillNodeDef>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<SkillCategory, List<SkillNodeDef>> _byCategory = new Dictionary<SkillCategory, List<SkillNodeDef>>();

        public static IReadOnlyList<SkillNodeDef> AllNodes => _allNodes;

        static SkillTreeCatalog()
        {
            foreach (SkillCategory cat in Enum.GetValues(typeof(SkillCategory)))
                _byCategory[cat] = new List<SkillNodeDef>();

            BuildScavenging();
            BuildEndurance();
            BuildSalvage();
            BuildTrade();
            BuildVehicles();
            BuildStreetSmarts();
        }

        public static SkillNodeDef Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _byId.TryGetValue(id, out var node) ? node : null;
        }

        public static IReadOnlyList<SkillNodeDef> GetCategory(SkillCategory cat)
        {
            return _byCategory[cat];
        }

        public static CategoryMeta GetMeta(SkillCategory cat)
        {
            return Categories[(int)cat];
        }

        private static void Add(SkillNodeDef node)
        {
            _allNodes.Add(node);
            _byId[node.Id] = node;
            _byCategory[node.Category].Add(node);
        }

        // Standard 8-node multi-branching layout per category:
        // T1 Root:        ( 0.00, 0.08)
        // T2A / T2B:      (-0.48, 0.34), ( 0.48, 0.34)
        // T3A / T3M / T3B:(-0.68, 0.62), ( 0.00, 0.62), ( 0.68, 0.62)
        // T4A / T4B (KS): (-0.42, 0.90), ( 0.42, 0.90)

        private static void BuildScavenging()
        {
            const SkillCategory C = SkillCategory.Scavenging;
            const string CatIcon = "cat_scavenging.png";

            Add(new SkillNodeDef { Id = "scav_root", Category = C, Tier = 1, PointCost = 1, Title = "Diver's Instinct", Description = "Slightly sharper rummaging rhythm: -4% rummaging fatigue and +4% XP from rummaging.", IconFile = CatIcon, GraphPos = new Vector2(0f, 0.08f) });
            Add(new SkillNodeDef { Id = "scav_2a", Category = C, Tier = 2, PointCost = 1, Title = "Sharp Eye", Description = "Reduces Uncommon loot pity threshold by 1 (3 → 2 dry containers).", IconFile = CatIcon, GraphPos = new Vector2(-0.48f, 0.34f), AnyParentIds = new[] { "scav_root" } });
            Add(new SkillNodeDef { Id = "scav_2b", Category = C, Tier = 2, PointCost = 1, Title = "Careful Grip", Description = "+8% chance for Work Gloves not to consume a use when rummaging.", IconFile = CatIcon, GraphPos = new Vector2(0.48f, 0.34f), AnyParentIds = new[] { "scav_root" } });
            Add(new SkillNodeDef { Id = "scav_3a", Category = C, Tier = 3, PointCost = 1, Title = "Treasure Hunter", Description = "Reduces Rare loot pity threshold by 1 (8 → 7 dry containers).", IconFile = CatIcon, GraphPos = new Vector2(-0.68f, 0.62f), AnyParentIds = new[] { "scav_2a" } });
            Add(new SkillNodeDef { Id = "scav_3m", Category = C, Tier = 3, PointCost = 1, Title = "Clean Sweep", Description = "-6% dirt buildup per rummaged item.", IconFile = CatIcon, GraphPos = new Vector2(0f, 0.62f), AnyParentIds = new[] { "scav_2a", "scav_2b" } });
            Add(new SkillNodeDef { Id = "scav_3b", Category = C, Tier = 3, PointCost = 1, Title = "Tool Maintenance", Description = "+8% extra chance to preserve tool durability on use.", IconFile = CatIcon, GraphPos = new Vector2(0.68f, 0.62f), AnyParentIds = new[] { "scav_2b" } });
            Add(new SkillNodeDef { Id = "scav_ks_a", Category = C, Tier = 4, IsKeystone = true, PointCost = 2, Title = "Golden Dumpster", Description = "KEYSTONE: Every 12th rummaged item grants a lucky cash find bonus (+$15) and +15 bonus XP.", IconFile = "ks_golden_dumpster.png", GraphPos = new Vector2(-0.42f, 0.90f), AnyParentIds = new[] { "scav_3a", "scav_3m" } });
            Add(new SkillNodeDef { Id = "scav_ks_b", Category = C, Tier = 4, IsKeystone = true, PointCost = 2, Title = "Master Scavenger", Description = "KEYSTONE: Rummaging causes -12% fatigue, -8% dirt, and +6% additional glove preservation.", IconFile = "ks_master_scavenger.png", GraphPos = new Vector2(0.42f, 0.90f), AnyParentIds = new[] { "scav_3m", "scav_3b" } });
        }

        private static void BuildEndurance()
        {
            const SkillCategory C = SkillCategory.Endurance;
            const string CatIcon = "cat_endurance.png";

            Add(new SkillNodeDef { Id = "end_root", Category = C, Tier = 1, PointCost = 1, Title = "Second Wind", Description = "-4% passive awake fatigue accumulation.", IconFile = CatIcon, GraphPos = new Vector2(0f, 0.08f) });
            Add(new SkillNodeDef { Id = "end_2a", Category = C, Tier = 2, PointCost = 1, Title = "Iron Stomach", Description = "-6% hunger accumulation rate.", IconFile = CatIcon, GraphPos = new Vector2(-0.48f, 0.34f), AnyParentIds = new[] { "end_root" } });
            Add(new SkillNodeDef { Id = "end_2b", Category = C, Tier = 2, PointCost = 1, Title = "Light Step", Description = "+4% walking and crouching movement speed.", IconFile = CatIcon, GraphPos = new Vector2(0.48f, 0.34f), AnyParentIds = new[] { "end_root" } });
            Add(new SkillNodeDef { Id = "end_3a", Category = C, Tier = 3, PointCost = 1, Title = "Thick Skin", Description = "-10% wound duration and +8% shower healing effectiveness.", IconFile = CatIcon, GraphPos = new Vector2(-0.68f, 0.62f), AnyParentIds = new[] { "end_2a" } });
            Add(new SkillNodeDef { Id = "end_3m", Category = C, Tier = 3, PointCost = 1, Title = "Strong Back", Description = "-8% carry fatigue penalty when hauling bags or heavy items.", IconFile = CatIcon, GraphPos = new Vector2(0f, 0.62f), AnyParentIds = new[] { "end_2a", "end_2b" } });
            Add(new SkillNodeDef { Id = "end_3b", Category = C, Tier = 3, PointCost = 1, Title = "Hustle Stride", Description = "+5% sprint speed and -5% overall fatigue gain.", IconFile = CatIcon, GraphPos = new Vector2(0.68f, 0.62f), AnyParentIds = new[] { "end_2b" } });
            Add(new SkillNodeDef { Id = "end_ks_a", Category = C, Tier = 4, IsKeystone = true, PointCost = 2, Title = "Unbreakable Grit", Description = "KEYSTONE: Regen effects last +15% longer, dirt buildup is reduced by -8%, and overall fatigue gain drops by -6%.", IconFile = "ks_unbreakable_grit.png", GraphPos = new Vector2(-0.42f, 0.90f), AnyParentIds = new[] { "end_3a", "end_3m" } });
            Add(new SkillNodeDef { Id = "end_ks_b", Category = C, Tier = 4, IsKeystone = true, PointCost = 2, Title = "Pack Mule", Description = "KEYSTONE: Cuts heavy & bag carry fatigue by an additional -15% and adds +3% walk & sprint speed.", IconFile = "ks_pack_mule.png", GraphPos = new Vector2(0.42f, 0.90f), AnyParentIds = new[] { "end_3m", "end_3b" } });
        }

        private static void BuildSalvage()
        {
            const SkillCategory C = SkillCategory.Salvage;
            const string CatIcon = "cat_salvage.png";

            Add(new SkillNodeDef { Id = "salv_root", Category = C, Tier = 1, PointCost = 1, Title = "Scrap Sorter", Description = "+3% payout on all scrap material prices.", IconFile = CatIcon, GraphPos = new Vector2(0f, 0.08f) });
            Add(new SkillNodeDef { Id = "salv_2a", Category = C, Tier = 2, PointCost = 1, Title = "Metal Appraiser", Description = "+5% payout on mixed/blended scrap compositions.", IconFile = CatIcon, GraphPos = new Vector2(-0.48f, 0.34f), AnyParentIds = new[] { "salv_root" } });
            Add(new SkillNodeDef { Id = "salv_2b", Category = C, Tier = 2, PointCost = 1, Title = "Elbow Grease", Description = "+12% chance not to consume a Cleaning Cloth when cleaning a vehicle.", IconFile = CatIcon, GraphPos = new Vector2(0.48f, 0.34f), AnyParentIds = new[] { "salv_root" } });
            Add(new SkillNodeDef { Id = "salv_3a", Category = C, Tier = 3, PointCost = 1, Title = "Market Watcher", Description = "+6% extra bonus when selling scrap on a 'Sell'-advice market day.", IconFile = CatIcon, GraphPos = new Vector2(-0.68f, 0.62f), AnyParentIds = new[] { "salv_2a" } });
            Add(new SkillNodeDef { Id = "salv_3m", Category = C, Tier = 3, PointCost = 1, Title = "Workshop Regular", Description = "+4% bonus scrap value and +5% tool durability preservation.", IconFile = CatIcon, GraphPos = new Vector2(0f, 0.62f), AnyParentIds = new[] { "salv_2a", "salv_2b" } });
            Add(new SkillNodeDef { Id = "salv_3b", Category = C, Tier = 3, PointCost = 1, Title = "Restorer's Touch", Description = "+10% additional Cleaning Cloth preservation and +20% XP from cleaning vehicles.", IconFile = CatIcon, GraphPos = new Vector2(0.68f, 0.62f), AnyParentIds = new[] { "salv_2b" } });
            Add(new SkillNodeDef { Id = "salv_ks_a", Category = C, Tier = 4, IsKeystone = true, PointCost = 2, Title = "Weighbridge Baron", Description = "KEYSTONE: Adds +7% total scrap & blended scrap value at the scrapyard weigh station.", IconFile = "ks_weighbridge_baron.png", GraphPos = new Vector2(-0.42f, 0.90f), AnyParentIds = new[] { "salv_3a", "salv_3m" } });
            Add(new SkillNodeDef { Id = "salv_ks_b", Category = C, Tier = 4, IsKeystone = true, PointCost = 2, Title = "Zero Waste", Description = "KEYSTONE: Selling or recycling scrap grants +15% bonus XP and +4% extra payout.", IconFile = "ks_zero_waste.png", GraphPos = new Vector2(0.42f, 0.90f), AnyParentIds = new[] { "salv_3m", "salv_3b" } });
        }

        private static void BuildTrade()
        {
            const SkillCategory C = SkillCategory.Trade;
            const string CatIcon = "cat_trade.png";

            Add(new SkillNodeDef { Id = "trd_root", Category = C, Tier = 1, PointCost = 1, Title = "Street Charm", Description = "+3% bonus cash rebate on sales income.", IconFile = CatIcon, GraphPos = new Vector2(0f, 0.08f) });
            Add(new SkillNodeDef { Id = "trd_2a", Category = C, Tier = 2, PointCost = 1, Title = "Smooth Talker", Description = "+4% bonus cash on Pawn and Door-to-Door sales.", IconFile = CatIcon, GraphPos = new Vector2(-0.48f, 0.34f), AnyParentIds = new[] { "trd_root" } });
            Add(new SkillNodeDef { Id = "trd_2b", Category = C, Tier = 2, PointCost = 1, Title = "Stall Display", Description = "+4% bonus cash on Flea Market and Shop sales.", IconFile = CatIcon, GraphPos = new Vector2(0.48f, 0.34f), AnyParentIds = new[] { "trd_root" } });
            Add(new SkillNodeDef { Id = "trd_3a", Category = C, Tier = 3, PointCost = 1, Title = "Counter-Offer Pro", Description = "+5% extra sales XP and +3% bonus payout on negotiated deals.", IconFile = CatIcon, GraphPos = new Vector2(-0.68f, 0.62f), AnyParentIds = new[] { "trd_2a" } });
            Add(new SkillNodeDef { Id = "trd_3m", Category = C, Tier = 3, PointCost = 1, Title = "Appraiser's Eye", Description = "+4% bonus payout across all item sales.", IconFile = CatIcon, GraphPos = new Vector2(0f, 0.62f), AnyParentIds = new[] { "trd_2a", "trd_2b" } });
            Add(new SkillNodeDef { Id = "trd_3b", Category = C, Tier = 3, PointCost = 1, Title = "Bargain Hunter", Description = "-5% daily utility and upkeep bills.", IconFile = CatIcon, GraphPos = new Vector2(0.68f, 0.62f), AnyParentIds = new[] { "trd_2b" } });
            Add(new SkillNodeDef { Id = "trd_ks_a", Category = C, Tier = 4, IsKeystone = true, PointCost = 2, Title = "Silver Tongue", Description = "KEYSTONE: Every sale over $25 awards a +6% charisma tip directly to your wallet.", IconFile = "ks_silver_tongue.png", GraphPos = new Vector2(-0.42f, 0.90f), AnyParentIds = new[] { "trd_3a", "trd_3m" } });
            Add(new SkillNodeDef { Id = "trd_ks_b", Category = C, Tier = 4, IsKeystone = true, PointCost = 2, Title = "Flea Market Mogul", Description = "KEYSTONE: After 3 sales in a single day, gain a 'Hot Stall' +6% bonus on all remaining sales that day.", IconFile = "ks_flea_market_mogul.png", GraphPos = new Vector2(0.42f, 0.90f), AnyParentIds = new[] { "trd_3m", "trd_3b" } });
        }

        private static void BuildVehicles()
        {
            const SkillCategory C = SkillCategory.Vehicles;
            const string CatIcon = "cat_vehicles.png";

            Add(new SkillNodeDef { Id = "veh_root", Category = C, Tier = 1, PointCost = 1, Title = "Steady Throttle", Description = "-5% vehicle fuel consumption.", IconFile = CatIcon, GraphPos = new Vector2(0f, 0.08f) });
            Add(new SkillNodeDef { Id = "veh_2a", Category = C, Tier = 2, PointCost = 1, Title = "Fuel Saver", Description = "-6% additional fuel consumption while cruising.", IconFile = CatIcon, GraphPos = new Vector2(-0.48f, 0.34f), AnyParentIds = new[] { "veh_root" } });
            Add(new SkillNodeDef { Id = "veh_2b", Category = C, Tier = 2, PointCost = 1, Title = "Careful Driver", Description = "-8% vehicle collision damage taken.", IconFile = CatIcon, GraphPos = new Vector2(0.48f, 0.34f), AnyParentIds = new[] { "veh_root" } });
            Add(new SkillNodeDef { Id = "veh_3a", Category = C, Tier = 3, PointCost = 1, Title = "Roadside Club", Description = "-6% fuel burn and +15% driving XP earned.", IconFile = CatIcon, GraphPos = new Vector2(-0.68f, 0.62f), AnyParentIds = new[] { "veh_2a" } });
            Add(new SkillNodeDef { Id = "veh_3m", Category = C, Tier = 3, PointCost = 1, Title = "Efficient Idle", Description = "-18% idle fuel burn when leaving the engine running during stops.", IconFile = CatIcon, GraphPos = new Vector2(0f, 0.62f), AnyParentIds = new[] { "veh_2a", "veh_2b" } });
            Add(new SkillNodeDef { Id = "veh_3b", Category = C, Tier = 3, PointCost = 1, Title = "Smooth Suspension", Description = "-10% additional vehicle collision damage.", IconFile = CatIcon, GraphPos = new Vector2(0.68f, 0.62f), AnyParentIds = new[] { "veh_2b" } });
            Add(new SkillNodeDef { Id = "veh_ks_a", Category = C, Tier = 4, IsKeystone = true, PointCost = 2, Title = "Hypermiler", Description = "KEYSTONE: Cuts overall fuel burn by an additional -12% and grants +25% driving XP.", IconFile = "ks_hypermiler.png", GraphPos = new Vector2(-0.42f, 0.90f), AnyParentIds = new[] { "veh_3a", "veh_3m" } });
            Add(new SkillNodeDef { Id = "veh_ks_b", Category = C, Tier = 4, IsKeystone = true, PointCost = 2, Title = "Iron Chassis", Description = "KEYSTONE: Reduces vehicle collision damage by an additional -18% and idle burn by -10%.", IconFile = "ks_iron_chassis.png", GraphPos = new Vector2(0.42f, 0.90f), AnyParentIds = new[] { "veh_3m", "veh_3b" } });
        }

        private static void BuildStreetSmarts()
        {
            const SkillCategory C = SkillCategory.StreetSmarts;
            const string CatIcon = "cat_streetsmarts.png";

            Add(new SkillNodeDef { Id = "str_root", Category = C, Tier = 1, PointCost = 1, Title = "Word of Mouth", Description = "+5% Reputation gained from all sources.", IconFile = CatIcon, GraphPos = new Vector2(0f, 0.08f) });
            Add(new SkillNodeDef { Id = "str_2a", Category = C, Tier = 2, PointCost = 1, Title = "Reliable Hand", Description = "+5% odd-job wage payouts.", IconFile = CatIcon, GraphPos = new Vector2(-0.48f, 0.34f), AnyParentIds = new[] { "str_root" } });
            Add(new SkillNodeDef { Id = "str_2b", Category = C, Tier = 2, PointCost = 1, Title = "Night Owl", Description = "-8% night awake fatigue penalty (22:00–06:00).", IconFile = CatIcon, GraphPos = new Vector2(0.48f, 0.34f), AnyParentIds = new[] { "str_root" } });
            Add(new SkillNodeDef { Id = "str_3a", Category = C, Tier = 3, PointCost = 1, Title = "Local Favorite", Description = "+6% additional odd-job wages and +5% Reputation gain.", IconFile = CatIcon, GraphPos = new Vector2(-0.68f, 0.62f), AnyParentIds = new[] { "str_2a" } });
            Add(new SkillNodeDef { Id = "str_3m", Category = C, Tier = 3, PointCost = 1, Title = "Thrifty Living", Description = "-6% utility bills and household upkeep.", IconFile = CatIcon, GraphPos = new Vector2(0f, 0.62f), AnyParentIds = new[] { "str_2a", "str_2b" } });
            Add(new SkillNodeDef { Id = "str_3b", Category = C, Tier = 3, PointCost = 1, Title = "Cool Head", Description = "-8% fatigue & dirt gain when working late hours.", IconFile = CatIcon, GraphPos = new Vector2(0.68f, 0.62f), AnyParentIds = new[] { "str_2b" } });
            Add(new SkillNodeDef { Id = "str_ks_a", Category = C, Tier = 4, IsKeystone = true, PointCost = 2, Title = "Pillar of the Town", Description = "KEYSTONE: +12% Reputation gained, +8% odd-job wages, and +20% XP from Reputation gains.", IconFile = "ks_pillar_of_town.png", GraphPos = new Vector2(-0.42f, 0.90f), AnyParentIds = new[] { "str_3a", "str_3m" } });
            Add(new SkillNodeDef { Id = "str_ks_b", Category = C, Tier = 4, IsKeystone = true, PointCost = 2, Title = "Ghost of the Alley", Description = "KEYSTONE: Night awake fatigue is reduced by an additional -18% and crouch speed increases by +6%.", IconFile = "ks_ghost_of_alley.png", GraphPos = new Vector2(0.42f, 0.90f), AnyParentIds = new[] { "str_3m", "str_3b" } });
        }
    }
}
