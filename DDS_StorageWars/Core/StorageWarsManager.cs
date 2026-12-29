using System;
using System.Collections.Generic;
using System.Reflection;
using DDS.Phone;
using DDS_ModFramework.UI;
using HarmonyLib;
using UnityEngine;

namespace DDS_StorageWars.Core
{
    public sealed class StorageThemeDef
    {
        public string Id;
        public string Title;
        public string ScoutHint;
        public Color Accent;
        public int ExtraBoxes;
        public int ExtraChests;
        public int ExtraCollectibles;
        public int ExtraBags;
        public float RivalBudgetScale;
        public float ValueMultiplier;
        public float Weight;
    }

    public sealed class RivalProfile
    {
        public string Name;
        public string Archetype;
        public float BudgetMult;
        public string[] Lines;
    }

    [Serializable]
    public sealed class StorageWarsSaveData
    {
        public string currentThemeId = "";
        public string forcedNextThemeId = "";
        public int unitsWonExpanded = 0;
        public int jackpotsWon = 0;
        public bool skipRevealCinematic = false;
        public bool allow24hQrScan = true;
        public List<string> activeRivalLabels = new List<string>();
    }

    public static class StorageWarsManager
    {
        public static readonly List<StorageThemeDef> Themes = new List<StorageThemeDef>
        {
            new StorageThemeDef
            {
                Id = "theme_collector",
                Title = "Collector's Estate Vault",
                ScoutHint = "Bubble-wrapped frames and velvet display cases spotted inside.",
                Accent = new Color(0.95f, 0.76f, 0.22f, 1f),
                ExtraBoxes = 2,
                ExtraChests = 1,
                ExtraCollectibles = 1,
                ExtraBags = 0,
                RivalBudgetScale = 1.15f,
                ValueMultiplier = 1.30f,
                Weight = 1.2f
            },
            new StorageThemeDef
            {
                Id = "theme_tech",
                Title = "Retro Tech & Arcade Hoard",
                ScoutHint = "Stacks of electronics cartons and heavy CRT silhouettes.",
                Accent = new Color(0.32f, 0.78f, 0.96f, 1f),
                ExtraBoxes = 5,
                ExtraChests = 1,
                ExtraCollectibles = 0,
                ExtraBags = 1,
                RivalBudgetScale = 1.05f,
                ValueMultiplier = 1.20f,
                Weight = 1.5f
            },
            new StorageThemeDef
            {
                Id = "theme_mechanic",
                Title = "Mechanic's Garage Lockup",
                ScoutHint = "Smells like motor oil — steel toolchests and heavy scrap.",
                Accent = new Color(0.92f, 0.50f, 0.22f, 1f),
                ExtraBoxes = 3,
                ExtraChests = 1,
                ExtraCollectibles = 0,
                ExtraBags = 2,
                RivalBudgetScale = 0.95f,
                ValueMultiplier = 1.15f,
                Weight = 1.5f
            },
            new StorageThemeDef
            {
                Id = "theme_pawn",
                Title = "Pawn Broker Foreclosure",
                ScoutHint = "Double padlocked strongboxes! Rivals will fight hard for this one.",
                Accent = new Color(0.86f, 0.34f, 0.44f, 1f),
                ExtraBoxes = 2,
                ExtraChests = 2,
                ExtraCollectibles = 1,
                ExtraBags = 0,
                RivalBudgetScale = 1.25f,
                ValueMultiplier = 1.40f,
                Weight = 1.0f
            },
            new StorageThemeDef
            {
                Id = "theme_hoarder",
                Title = "Hoarder's Overflow",
                ScoutHint = "Wall-to-wall mystery bags and cartons. Rivals look skeptical — cheap win potential!",
                Accent = new Color(0.32f, 0.84f, 0.56f, 1f),
                ExtraBoxes = 6,
                ExtraChests = 0,
                ExtraCollectibles = 0,
                ExtraBags = 4,
                RivalBudgetScale = 0.78f,
                ValueMultiplier = 1.10f,
                Weight = 1.6f
            },
            new StorageThemeDef
            {
                Id = "theme_jackpot",
                Title = "VIP Golden Jackpot Unit",
                ScoutHint = "JACKPOT ALERT! Sealed safe, antique collectibles & high-roller bidders!",
                Accent = new Color(1f, 0.84f, 0.16f, 1f),
                ExtraBoxes = 4,
                ExtraChests = 2,
                ExtraCollectibles = 2,
                ExtraBags = 2,
                RivalBudgetScale = 1.32f,
                ValueMultiplier = 1.65f,
                Weight = 0.55f
            }
        };

        public static readonly RivalProfile[] Rivals =
        {
            new RivalProfile
            {
                Name = "Big Tony",
                Archetype = "High-Roller Whale",
                BudgetMult = 1.28f,
                Lines = new[] { "Step aside rookies, this unit is mine!", "I've got cash burning a hole in my pocket.", "Double the bid — let's clear the room!" }
            },
            new RivalProfile
            {
                Name = "Viper Vera",
                Archetype = "Last-Second Sniper",
                BudgetMult = 1.15f,
                Lines = new[] { "Wait for it... wait for it...", "That locked chest alone pays for the locker.", "Nice try, rookie. My turn." }
            },
            new RivalProfile
            {
                Name = "Bargain Bob",
                Archetype = "Lowball Flipper",
                BudgetMult = 0.78f,
                Lines = new[] { "Too rich for my blood soon...", "Looks like soggy cardboard to me!", "I'll toss ten bucks at it, max." }
            },
            new RivalProfile
            {
                Name = "Antique Alice",
                Archetype = "Collector Hunter",
                BudgetMult = 1.18f,
                Lines = new[] { "I spotted vintage brass behind those boxes!", "Never underestimate an estate locker.", "Those collectibles belong in my shop!" }
            },
            new RivalProfile
            {
                Name = "Junkyard Jax",
                Archetype = "Scrap Hauler",
                BudgetMult = 0.96f,
                Lines = new[] { "Copper weight alone makes this profitable!", "Bring the tow truck, boys!", "Heavy iron in the back corner!" }
            },
            new RivalProfile
            {
                Name = "Crypto Carl",
                Archetype = "Wild Bluffer",
                BudgetMult = 1.08f,
                Lines = new[] { "Just cashed out ScrapCoin, I'm bidding EVERYTHING!", "YOLO bid! Who's coming with me?!", "Diamond hands on Unit storage!" }
            }
        };

        // Reflection accessors into StorageAuction
        internal static readonly FieldInfo LootIdxField = AccessTools.Field(typeof(StorageAuction), "lootIdx");
        internal static readonly FieldInfo CollectionPoolField = AccessTools.Field(typeof(StorageAuction), "collectionPool");
        internal static readonly FieldInfo TotalScrapValueField = AccessTools.Field(typeof(StorageAuction), "totalScrapValue");
        internal static readonly FieldInfo PlannedBagsField = AccessTools.Field(typeof(StorageAuction), "plannedBags");
        internal static readonly FieldInfo BotsField = AccessTools.Field(typeof(StorageAuction), "bots");
        internal static readonly FieldInfo FeedField = AccessTools.Field(typeof(StorageAuction), "feed");
        internal static readonly FieldInfo PlayerJoinedField = AccessTools.Field(typeof(StorageAuction), "playerJoined");
        internal static readonly FieldInfo CurrentValueScaleField = AccessTools.Field(typeof(StorageAuction), "currentValueScale");

        private static StorageWarsSaveData _save = new StorageWarsSaveData();

        public static StorageThemeDef CurrentTheme => FindTheme(_save.currentThemeId);
        public static string ForcedNextThemeId
        {
            get => _save.forcedNextThemeId;
            set { _save.forcedNextThemeId = value ?? ""; Changed?.Invoke(); }
        }
        public static bool SkipRevealCinematic
        {
            get => _save.skipRevealCinematic;
            set { _save.skipRevealCinematic = value; Changed?.Invoke(); }
        }
        public static bool Allow24hQrScan
        {
            get => _save.allow24hQrScan;
            set { _save.allow24hQrScan = value; Changed?.Invoke(); }
        }
        public static int UnitsWonExpanded => _save.unitsWonExpanded;
        public static int JackpotsWon => _save.jackpotsWon;
        public static IReadOnlyList<string> ActiveRivalLabels => _save.activeRivalLabels;

        public static event Action Changed;

        public static StorageThemeDef FindTheme(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            return Themes.Find(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        public static StorageThemeDef RollTheme()
        {
            if (!string.IsNullOrEmpty(_save.forcedNextThemeId))
            {
                var forced = FindTheme(_save.forcedNextThemeId);
                _save.forcedNextThemeId = "";
                if (forced != null)
                {
                    _save.currentThemeId = forced.Id;
                    Changed?.Invoke();
                    return forced;
                }
            }

            float totalW = 0f;
            foreach (var t in Themes) totalW += t.Weight;
            float r = UnityEngine.Random.Range(0f, totalW);
            float acc = 0f;
            foreach (var t in Themes)
            {
                acc += t.Weight;
                if (r <= acc)
                {
                    _save.currentThemeId = t.Id;
                    Changed?.Invoke();
                    return t;
                }
            }

            _save.currentThemeId = Themes[0].Id;
            Changed?.Invoke();
            return Themes[0];
        }

        public static void ApplyThemeToPlannedLoot(StorageAuction auction)
        {
            if (auction == null) return;
            var theme = RollTheme();
            if (theme == null) return;

            try
            {
                var lootIdx = LootIdxField?.GetValue(auction) as List<int>;
                if (lootIdx != null)
                {
                    // Add extra cardboard mystery boxes (2000..2005)
                    for (int i = 0; i < theme.ExtraBoxes; i++)
                    {
                        lootIdx.Add(2000 + UnityEngine.Random.Range(0, 6));
                    }

                    // Add extra locked chests (2007)
                    for (int i = 0; i < theme.ExtraChests; i++)
                    {
                        lootIdx.Add(2007);
                    }

                    // Add guaranteed collectibles (1000 + i) if collectionPool has prefabs
                    var colPool = CollectionPoolField?.GetValue(auction) as HeavyItem[];
                    if (colPool != null && colPool.Length > 0)
                    {
                        for (int i = 0; i < theme.ExtraCollectibles; i++)
                        {
                            int ci = UnityEngine.Random.Range(0, colPool.Length);
                            if (colPool[ci] != null)
                                lootIdx.Add(1000 + ci);
                        }
                    }
                }

                if (PlannedBagsField != null && theme.ExtraBags > 0)
                {
                    int bags = (int)PlannedBagsField.GetValue(auction);
                    PlannedBagsField.SetValue(auction, bags + theme.ExtraBags);
                }

                if (TotalScrapValueField != null)
                {
                    int val = (int)TotalScrapValueField.GetValue(auction);
                    int boosted = Mathf.Max(val, Mathf.RoundToInt(val * theme.ValueMultiplier));
                    TotalScrapValueField.SetValue(auction, boosted);
                }

                StorageWarsPlugin.Log?.LogInfo($"[StorageWars] Applied theme '{theme.Title}' to Unit #{auction.UnitNo}.");
            }
            catch (Exception ex)
            {
                StorageWarsPlugin.Log?.LogWarning($"[StorageWars] ApplyThemeToPlannedLoot error: {ex.Message}");
            }

            Changed?.Invoke();
        }

        public static void ApplyRivalsToLiveAuction(StorageAuction auction)
        {
            if (auction == null || BotsField == null) return;
            var theme = CurrentTheme ?? Themes[0];

            try
            {
                var botsObj = BotsField.GetValue(auction) as System.Collections.IList;
                if (botsObj == null || botsObj.Count == 0) return;

                Type botStructType = botsObj.GetType().GetGenericArguments()[0];
                FieldInfo nameField = botStructType.GetField("name");
                FieldInfo budgetField = botStructType.GetField("budget");
                if (nameField == null || budgetField == null) return;

                var pool = new List<RivalProfile>(Rivals);
                _save.activeRivalLabels.Clear();

                for (int i = 0; i < botsObj.Count && pool.Count > 0; i++)
                {
                    int pick = UnityEngine.Random.Range(0, pool.Count);
                    var rival = pool[pick];
                    pool.RemoveAt(pick);

                    object boxed = botsObj[i];
                    int origBudget = (int)budgetField.GetValue(boxed);
                    int newBudget = Mathf.Max(30, Mathf.RoundToInt(origBudget * rival.BudgetMult * theme.RivalBudgetScale));
                    nameField.SetValue(boxed, rival.Name);
                    budgetField.SetValue(boxed, newBudget);
                    botsObj[i] = boxed;

                    _save.activeRivalLabels.Add($"{rival.Name} ({rival.Archetype})");
                }

                PushSystemFeedLine(auction, $"[THEME] {theme.Title.ToUpperInvariant()} — {theme.ScoutHint}");
                DDSUIKit.Toast($"LIVE AUCTION: {theme.Title} (Unit #{auction.UnitNo})!", ScreenToast.Tone.Warn);
            }
            catch (Exception ex)
            {
                StorageWarsPlugin.Log?.LogWarning($"[StorageWars] ApplyRivals error: {ex.Message}");
            }

            Changed?.Invoke();
        }

        public static void TryInjectRivalTrashTalk(StorageAuction auction)
        {
            if (auction == null || !auction.IsLive || UnityEngine.Random.value > 0.35f) return;

            var feed = FeedField?.GetValue(auction) as List<StorageAuction.BidEntry>;
            if (feed == null) return;

            var rival = Rivals[UnityEngine.Random.Range(0, Rivals.Length)];
            string line = rival.Lines[UnityEngine.Random.Range(0, rival.Lines.Length)];

            feed.Add(new StorageAuction.BidEntry
            {
                name = rival.Name,
                amount = 0,
                chat = line,
                system = false
            });
            if (feed.Count > 8) feed.RemoveAt(0);
        }

        public static void PushSystemFeedLine(StorageAuction auction, string message)
        {
            if (auction == null || string.IsNullOrEmpty(message)) return;
            var feed = FeedField?.GetValue(auction) as List<StorageAuction.BidEntry>;
            if (feed == null) return;
            feed.Add(new StorageAuction.BidEntry
            {
                name = "AUCTION+",
                amount = 0,
                chat = message,
                system = true
            });
            if (feed.Count > 8) feed.RemoveAt(0);
        }

        public static void OnAuctionResolved(StorageAuction auction)
        {
            if (auction == null) return;
            if (auction.Current == StorageAuction.Phase.WonByPlayer)
            {
                _save.unitsWonExpanded++;
                var theme = CurrentTheme;
                if (theme != null && theme.Id == "theme_jackpot")
                {
                    _save.jackpotsWon++;
                    DDSUIKit.Toast("JACKPOT UNIT WON! Crack open those chests & collectibles!", ScreenToast.Tone.Money);
                }
            }
            Changed?.Invoke();
        }

        public static void GetScoutEstimate(StorageAuction auction, out int estMin, out int estMax)
        {
            estMin = 0;
            estMax = 0;
            if (auction == null || TotalScrapValueField == null) return;
            int raw = (int)TotalScrapValueField.GetValue(auction);
            if (raw <= 0) raw = Mathf.Max(80, auction.StartPrice * 3);
            estMin = Mathf.RoundToInt(raw * 0.85f);
            estMax = Mathf.RoundToInt(raw * 1.35f);
        }

        public static void ForceTestLiveAuction(string themeId = null)
        {
            var auction = StorageAuction.Instance;
            if (auction == null)
            {
                DDSUIKit.Toast("Load into town first to start a Storage Auction!", ScreenToast.Tone.Warn);
                return;
            }

            if (!string.IsNullOrEmpty(themeId))
                _save.forcedNextThemeId = themeId;

            StorageAuction.TestHepsiAcik = true;
            auction.Unlock();
            auction.DebugListing(0);
            PlayerJoinedField?.SetValue(auction, true);
            auction.DebugForceLive();
            Changed?.Invoke();
        }

        public static StorageWarsSaveData CaptureSave() => _save;

        public static void RestoreSave(StorageWarsSaveData data)
        {
            _save = data ?? new StorageWarsSaveData();
            if (_save.activeRivalLabels == null) _save.activeRivalLabels = new List<string>();
            Changed?.Invoke();
        }

        public static void ResetState()
        {
            _save = new StorageWarsSaveData();
            Changed?.Invoke();
        }
    }
}
