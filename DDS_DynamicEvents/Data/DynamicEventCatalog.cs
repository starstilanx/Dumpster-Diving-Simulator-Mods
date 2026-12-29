using System;
using System.Collections.Generic;
using DDS_ModFramework.Modifiers;
using UnityEngine;

namespace DDS_DynamicEvents.Data
{
    public sealed class DynamicEventDef
    {
        public string Id;
        public string Title;
        public string ShortSummary;
        public string Description;
        public float DefaultDurationHours = 12f;
        public Color Accent = new Color(0.94f, 0.75f, 0.23f, 1f);
        public ScreenToast.Tone ToastTone = ScreenToast.Tone.Info;

        // World overrides
        public bool OverrideWeather;
        public HavaTuru Weather = HavaTuru.Acik;
        public bool CausesPowerOutage;
        public bool TriggersTrashRefill;
        public bool CountsAsTrashDay;
        public float CustomerSurgeMult = 1f;

        // Composable DDSModifiers
        public readonly Dictionary<string, float> Multipliers = new Dictionary<string, float>();
        public readonly Dictionary<string, float> Offsets = new Dictionary<string, float>();
        public readonly List<string> EffectLines = new List<string>();
    }

    [Serializable]
    public sealed class DynamicEventsSaveData
    {
        public string activeEventId = "";
        public float eventEndTotalHours = 0f;
        public int lastRolledDay = -1;
        public int forecastSeed = 0;
        public bool autoScheduleEnabled = true;
        public int totalEventsExperienced = 0;
        public List<string> recentHistory = new List<string>();
    }

    public static class DynamicEventCatalog
    {
        public static readonly List<DynamicEventDef> All = new List<DynamicEventDef>();
        private static readonly Dictionary<string, DynamicEventDef> _byId = new Dictionary<string, DynamicEventDef>(StringComparer.OrdinalIgnoreCase);

        static DynamicEventCatalog()
        {
            Register(new DynamicEventDef
            {
                Id = "dyn_mega_trash",
                Title = "Mega Trash Night",
                ShortSummary = "All bins refilled, rare loot surge, extra grime & load",
                Description = "Town cleanup crews overfilled every dumpster in the district. Rare drops are boosted across the board, though overflowing piles mean heavier hauls and extra grime.",
                DefaultDurationHours = 14f,
                Accent = new Color(0.20f, 0.85f, 0.65f, 1f),
                ToastTone = ScreenToast.Tone.Done,
                TriggersTrashRefill = true,
                CountsAsTrashDay = true,
                Multipliers =
                {
                    { ModifierKeys.RummageDirt, 1.30f },
                    { ModifierKeys.CarryFatigue, 1.25f }
                },
                Offsets =
                {
                    { ModifierKeys.UncommonPityOffset, 2f },
                    { ModifierKeys.RarePityOffset, 3f },
                    { ModifierKeys.ToolPreserveChance, 0.15f }
                },
                EffectLines =
                {
                    "Refills all closed dumpsters immediately",
                    "Activates Trash Day rare loot & extra item bonuses",
                    "+2 Uncommon & +3 Rare loot luck pity",
                    "+15% tool preservation chance",
                    "+30% rummage dirt & +25% heavy carry fatigue"
                }
            });

            Register(new DynamicEventDef
            {
                Id = "dyn_blackout",
                Title = "Citywide Blackout",
                ShortSummary = "Grid power out, scrap +55%, easier night scavenging",
                Description = "A transformer substation blew out! Home and depot power are offline, scrap dealers are paying premium for copper & electronics, and late-night scavenging yields rarer finds.",
                DefaultDurationHours = 10f,
                Accent = new Color(0.95f, 0.42f, 0.28f, 1f),
                ToastTone = ScreenToast.Tone.Warn,
                CausesPowerOutage = true,
                Multipliers =
                {
                    { ModifierKeys.ScrapPrice, 1.55f },
                    { ModifierKeys.BlendedScrapPrice, 1.35f },
                    { ModifierKeys.NightFatigueRate, 0.70f },
                    { ModifierKeys.UtilityBill, 0.70f }
                },
                Offsets =
                {
                    { ModifierKeys.RarePityOffset, 2f }
                },
                EffectLines =
                {
                    "City power grid offline (home & depot lights cut)",
                    "+55% Scrap Market prices (+35% blended)",
                    "-30% night fatigue & +2 Rare loot luck pity",
                    "-30% utility bills while grid recovers"
                }
            });

            Register(new DynamicEventDef
            {
                Id = "dyn_storm_surge",
                Title = "Coastal Storm Surge",
                ShortSummary = "Severe storm, +45% job pay, washed-up dumpster loot",
                Description = "A heavy gale sweeps the town. Rummaging takes extra grit, but emergency contracts pay big bonuses and storm debris refills containers.",
                DefaultDurationHours = 12f,
                Accent = new Color(0.32f, 0.64f, 0.96f, 1f),
                ToastTone = ScreenToast.Tone.Warn,
                OverrideWeather = true,
                Weather = HavaTuru.Firtina,
                TriggersTrashRefill = true,
                Multipliers =
                {
                    { ModifierKeys.JobPay, 1.45f },
                    { ModifierKeys.ReputationGain, 1.35f },
                    { ModifierKeys.RummageFatigue, 1.25f },
                    { ModifierKeys.RummageDirt, 1.25f }
                },
                EffectLines =
                {
                    "Forces severe coastal thunderstorm weather",
                    "Refills dumpsters with storm debris",
                    "+45% Odd Job pay & +35% Reputation gain",
                    "+25% rummage fatigue & dirt buildup"
                }
            });

            Register(new DynamicEventDef
            {
                Id = "dyn_tourist_boom",
                Title = "Harbor Tourist Surge",
                ShortSummary = "Packed flea market & shop, +30% stall & door prices",
                Description = "A weekend ferry dropped crowds of sightseers and collectors into town! Flea market and shop traffic surges, and buyers are eager to spend.",
                DefaultDurationHours = 12f,
                Accent = new Color(0.96f, 0.72f, 0.22f, 1f),
                ToastTone = ScreenToast.Tone.Money,
                OverrideWeather = true,
                Weather = HavaTuru.Acik,
                CustomerSurgeMult = 2.0f,
                Multipliers =
                {
                    { ModifierKeys.DoorSellPrice, 1.30f },
                    { ModifierKeys.PawnPrice, 1.15f }
                },
                Offsets =
                {
                    { ModifierKeys.StallPriceBonus, 0.25f },
                    { ModifierKeys.NegotiationMood, 0.25f },
                    { ModifierKeys.CounterOfferTolerance, 0.20f }
                },
                EffectLines =
                {
                    "2x Flea Market & Shop customer traffic",
                    "+25% Flea Market stall pricing & friendlier haggling",
                    "+30% door-to-door sale offers & +15% pawn rates",
                    "Clear sunny harbor weather"
                }
            });

            Register(new DynamicEventDef
            {
                Id = "dyn_copper_rush",
                Title = "Industrial Copper Rush",
                ShortSummary = "Metal & scrap boom (+45%), extra sell-day bonus",
                Description = "Regional construction demand sent metal yards into overdrive. Haul your heavy scrap and e-waste to the weigh station before the wave cools off.",
                DefaultDurationHours = 14f,
                Accent = new Color(0.92f, 0.52f, 0.24f, 1f),
                ToastTone = ScreenToast.Tone.Money,
                Multipliers =
                {
                    { ModifierKeys.ScrapPrice, 1.45f },
                    { ModifierKeys.BlendedScrapPrice, 1.40f },
                    { ModifierKeys.ScrapSellDayBonus, 1.25f },
                    { ModifierKeys.PawnPrice, 1.15f },
                    { ModifierKeys.FuelBurn, 0.85f }
                },
                EffectLines =
                {
                    "+45% Scrap Yard prices (+40% blended)",
                    "+25% extra Sell-Day scrap bonus",
                    "+15% Pawn Shop appraisal rates",
                    "-15% vehicle fuel burn for hauling runs"
                }
            });

            Register(new DynamicEventDef
            {
                Id = "dyn_heatwave",
                Title = "Scorching Heatwave",
                ShortSummary = "Faster hunger, fatigue & fuel burn, +35% job pay & rep",
                Description = "A blistering heatwave is baking the district. Staying out drains energy, hunger, and fuel faster, but emergency odd jobs and scrap yards pay extra to keep things moving.",
                DefaultDurationHours = 10f,
                Accent = new Color(0.88f, 0.28f, 0.36f, 1f),
                ToastTone = ScreenToast.Tone.Danger,
                OverrideWeather = true,
                Weather = HavaTuru.Acik,
                Multipliers =
                {
                    { ModifierKeys.HungerRate, 1.40f },
                    { ModifierKeys.AwakeFatigueRate, 1.30f },
                    { ModifierKeys.FuelBurn, 1.25f },
                    { ModifierKeys.JobPay, 1.35f },
                    { ModifierKeys.ReputationGain, 1.30f },
                    { ModifierKeys.ScrapPrice, 1.20f },
                    { ModifierKeys.ShowerHeal, 1.50f }
                },
                EffectLines =
                {
                    "Blistering clear skies (+40% hunger & +30% awake fatigue)",
                    "+25% vehicle fuel burn in extreme heat",
                    "+35% Odd Job pay, +30% Reputation & +20% scrap prices",
                    "+50% extra recovery when cooling off in the shower"
                }
            });

            Register(new DynamicEventDef
            {
                Id = "dyn_foggy_dawn",
                Title = "Scavenger's Mist",
                ShortSummary = "Dense fog, slower fatigue, +25% gear preservation",
                Description = "A thick sea mist blankets the alleyways. Cool coastal air makes hauling and sprinting easier while keeping fatigue low and tools lasting longer.",
                DefaultDurationHours = 10f,
                Accent = new Color(0.56f, 0.74f, 0.86f, 1f),
                ToastTone = ScreenToast.Tone.Info,
                OverrideWeather = true,
                Weather = HavaTuru.Sis,
                Multipliers =
                {
                    { ModifierKeys.FatigueRate, 0.75f },
                    { ModifierKeys.RummageDirt, 0.70f },
                    { ModifierKeys.CarryFatigue, 0.75f },
                    { ModifierKeys.WalkSpeed, 1.10f },
                    { ModifierKeys.SprintSpeed, 1.10f }
                },
                Offsets =
                {
                    { ModifierKeys.ToolPreserveChance, 0.25f },
                    { ModifierKeys.GlovePreserveChance, 0.25f },
                    { ModifierKeys.ClothPreserveChance, 0.25f }
                },
                EffectLines =
                {
                    "Blankets the town in thick coastal fog",
                    "-25% heavy carry fatigue & +10% sprint speed",
                    "-25% fatigue rate, -30% rummage dirt, +10% walk speed",
                    "+25% chance to preserve tools, gloves & cloths"
                }
            });

            Register(new DynamicEventDef
            {
                Id = "dyn_civic_festival",
                Title = "Town Civic Festival",
                ShortSummary = "-40% bills, -25% fuel, +50% rep & shop discounts",
                Description = "City Hall declared a town appreciation day! Utility costs, fuel, and local store prices are slashed while civic reputation gains skyrocket.",
                DefaultDurationHours = 16f,
                Accent = new Color(0.68f, 0.48f, 0.96f, 1f),
                ToastTone = ScreenToast.Tone.Done,
                OverrideWeather = true,
                Weather = HavaTuru.Acik,
                CustomerSurgeMult = 1.5f,
                Multipliers =
                {
                    { ModifierKeys.UtilityBill, 0.60f },
                    { ModifierKeys.ShopDiscount, 0.85f },
                    { ModifierKeys.FuelPrice, 0.75f },
                    { ModifierKeys.ReputationGain, 1.50f },
                    { ModifierKeys.HungerRate, 0.80f }
                },
                EffectLines =
                {
                    "-40% utility bills & -25% fuel prices",
                    "-15% shop purchase prices & -20% hunger drain",
                    "+50% Reputation gain & 1.5x customer foot traffic",
                    "Clear sunny festival weather"
                }
            });
        }

        private static void Register(DynamicEventDef def)
        {
            All.Add(def);
            _byId[def.Id] = def;
        }

        public static DynamicEventDef Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            _byId.TryGetValue(id, out var def);
            return def;
        }
    }
}
