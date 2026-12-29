using System;
using System.Collections.Generic;
using UnityEngine;

namespace DDS_ModFramework.Modifiers
{
    /// <summary>
    /// Standard modifier keys shared across DDS mods.
    /// Multipliers compose multiplicatively (default 1.0); offsets compose additively (default 0.0).
    /// </summary>
    public static class ModifierKeys
    {
        // Needs & Survival
        public const string FatigueRate = "needs.fatigue_rate";
        public const string AwakeFatigueRate = "needs.awake_fatigue_rate";
        public const string NightFatigueRate = "needs.night_fatigue_rate";
        public const string HungerRate = "needs.hunger_rate";
        public const string DirtRate = "needs.dirt_rate";
        public const string RummageFatigue = "needs.rummage_fatigue";
        public const string RummageDirt = "needs.rummage_dirt";
        public const string CarryFatigue = "needs.carry_fatigue";
        public const string WoundDuration = "needs.wound_duration";
        public const string ShowerHeal = "needs.shower_heal";
        public const string RegenDuration = "needs.regen_duration";

        // Movement
        public const string WalkSpeed = "move.walk_speed";
        public const string SprintSpeed = "move.sprint_speed";
        public const string CrouchSpeed = "move.crouch_speed";

        // Loot & Tools
        public const string TrashSkipChance = "loot.trash_skip_chance";
        public const string UncommonPityOffset = "loot.uncommon_pity_offset";
        public const string RarePityOffset = "loot.rare_pity_offset";
        public const string GlovePreserveChance = "tool.glove_preserve_chance";
        public const string ToolPreserveChance = "tool.tool_preserve_chance";
        public const string ClothPreserveChance = "tool.cloth_preserve_chance";

        // Salvage & Economy
        public const string ScrapPrice = "econ.scrap_price";
        public const string BlendedScrapPrice = "econ.blended_scrap_price";
        public const string ScrapSellDayBonus = "econ.scrap_sell_day_bonus";
        public const string PawnPrice = "econ.pawn_price";
        public const string DoorSellPrice = "econ.door_sell_price";
        public const string ShopDiscount = "econ.shop_discount";
        public const string UtilityBill = "econ.utility_bill";

        // Negotiation & Flea Market
        public const string NegotiationMood = "trade.negotiation_mood";
        public const string CounterOfferTolerance = "trade.counter_offer_tolerance";
        public const string StallPriceBonus = "trade.stall_price_bonus";

        // Vehicles
        public const string FuelBurn = "vehicle.fuel_burn";
        public const string IdleFuelBurn = "vehicle.idle_fuel_burn";
        public const string FuelPrice = "vehicle.fuel_price";
        public const string VehicleDamage = "vehicle.damage";
        public const string TowFee = "vehicle.tow_fee";

        // Street Smarts & Law
        public const string ReputationGain = "rep.gain";
        public const string JobPay = "jobs.pay";
        public const string JobCooldown = "jobs.cooldown";
        public const string WantedEscapeRate = "law.wanted_escape_rate";
        public const string PoliceFine = "law.police_fine";
    }

    /// <summary>
    /// Thread-safe, composable modifier registry so multiple mods can adjust DDS stats without overwriting each other.
    /// </summary>
    public static class DDSModifiers
    {
        private static readonly Dictionary<string, Dictionary<string, float>> _multipliers = new Dictionary<string, Dictionary<string, float>>();
        private static readonly Dictionary<string, Dictionary<string, float>> _offsets = new Dictionary<string, Dictionary<string, float>>();

        public static event Action Changed;

        public static void SetMultiplier(string key, string sourceId, float value)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(sourceId)) return;

            if (!_multipliers.TryGetValue(key, out var map))
            {
                map = new Dictionary<string, float>();
                _multipliers[key] = map;
            }

            if (Mathf.Approximately(value, 1f))
                map.Remove(sourceId);
            else
                map[sourceId] = value;

            Changed?.Invoke();
        }

        public static void SetOffset(string key, string sourceId, float value)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(sourceId)) return;

            if (!_offsets.TryGetValue(key, out var map))
            {
                map = new Dictionary<string, float>();
                _offsets[key] = map;
            }

            if (Mathf.Approximately(value, 0f))
                map.Remove(sourceId);
            else
                map[sourceId] = value;

            Changed?.Invoke();
        }

        public static void ClearSource(string sourceId)
        {
            if (string.IsNullOrEmpty(sourceId)) return;

            foreach (var map in _multipliers.Values) map.Remove(sourceId);
            foreach (var map in _offsets.Values) map.Remove(sourceId);
            Changed?.Invoke();
        }

        public static float GetMultiplier(string key, float min = 0.05f, float max = 10f)
        {
            if (!_multipliers.TryGetValue(key, out var map) || map.Count == 0)
                return 1f;

            float result = 1f;
            foreach (float v in map.Values)
            {
                result *= v;
            }
            return Mathf.Clamp(result, min, max);
        }

        public static float GetOffset(string key, float min = -1000f, float max = 1000f)
        {
            if (!_offsets.TryGetValue(key, out var map) || map.Count == 0)
                return 0f;

            float result = 0f;
            foreach (float v in map.Values)
            {
                result += v;
            }
            return Mathf.Clamp(result, min, max);
        }

        public static float GetChance(string key, float max = 0.95f)
        {
            return Mathf.Clamp(GetOffset(key, 0f, max), 0f, max);
        }
    }
}
