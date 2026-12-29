using System;
using System.Collections.Generic;
using DDS.FirstPerson;
using DDS_ModFramework.Events;
using DDS_ModFramework.Modifiers;
using DDS_ModFramework.UI;
using UnityEngine;

namespace DDS_BlackMarket.Core
{
    [Serializable]
    public sealed class BlackMarketContract
    {
        public string id;
        public string title;
        public string desc;
        public string kind; // "fence", "night_rummage", "escape_police"
        public int target;
        public int progress;
        public int cashReward;
        public int credReward;
        public bool completed;
    }

    [Serializable]
    public sealed class BlackMarketSaveData
    {
        public int streetCred = 0;
        public int itemsFenced = 0;
        public int totalFenceCash = 0;
        public int heatLevel = 0; // 0..100
        public bool ownJammer = false;
        public bool ownNightOps = false;
        public bool ownForgedReceipts = false;
        public bool burner24hOverride = false;
        public int lastContractDay = -1;
        public List<BlackMarketContract> contracts = new List<BlackMarketContract>();
    }

    public sealed class FenceCandidate
    {
        public OwnedItem Owned;
        public HeavyItem Heavy;
        public string Name;
        public int BaseValue;
        public int OfferPrice;
        public bool Secured;
    }

    public static class BlackMarketManager
    {
        private const string ModifierSourceId = "dds_black_market";
        private static BlackMarketSaveData _save = new BlackMarketSaveData();
        private static bool _wasWanted;

        public static int StreetCred => _save.streetCred;
        public static int Rank => Mathf.Clamp(1 + _save.streetCred / 100, 1, 5);
        public static int ItemsFenced => _save.itemsFenced;
        public static int TotalFenceCash => _save.totalFenceCash;
        public static int HeatLevel => _save.heatLevel;
        public static bool OwnJammer => _save.ownJammer;
        public static bool OwnNightOps => _save.ownNightOps;
        public static bool OwnForgedReceipts => _save.ownForgedReceipts;
        public static bool Burner24hOverride
        {
            get => _save.burner24hOverride;
            set { _save.burner24hOverride = value; Changed?.Invoke(); }
        }
        public static IReadOnlyList<BlackMarketContract> Contracts => _save.contracts;

        /// <summary>
        /// Fence payout rate scales from 75% at Rank 1 up to 115% at Rank 5.
        /// </summary>
        public static float FenceRate => 0.75f + (Rank - 1) * 0.10f;

        public static bool IsMarketOpen
        {
            get
            {
                if (_save.burner24hOverride || Rank >= 3) return true;
                if (BlackMarketPlugin.AllowDaytimeAccess != null && BlackMarketPlugin.AllowDaytimeAccess.Value) return true;
                return TimeOfDay.Instance == null || TimeOfDay.Instance.IsNight;
            }
        }

        public static event Action Changed;

        public static void Initialize()
        {
            TheftEvents.Stolen -= OnItemStolen;
            TheftEvents.Stolen += OnItemStolen;
            TheftEvents.Secured -= OnItemSecured;
            TheftEvents.Secured += OnItemSecured;
            WantedSystem.Changed -= OnWantedChanged;
            WantedSystem.Changed += OnWantedChanged;
            DDSEvents.ItemRummaged -= OnItemRummaged;
            DDSEvents.ItemRummaged += OnItemRummaged;
            DDSEvents.DayChanged -= OnDayChanged;
            DDSEvents.DayChanged += OnDayChanged;

            EnsureContracts();
            SyncModifiers();
        }

        private static void OnDayChanged(int day)
        {
            // Cool down heat overnight
            _save.heatLevel = Mathf.Max(0, _save.heatLevel - 15);
            if (_save.lastContractDay != day)
            {
                _save.lastContractDay = day;
                RollContracts();
            }
            Changed?.Invoke();
        }

        private static void OnItemStolen(OwnedItem item, bool witnessed)
        {
            AddCred(witnessed ? 15 : 8, "Hot Pickup");
            _save.heatLevel = Mathf.Clamp(_save.heatLevel + (witnessed ? 12 : 5), 0, 100);
            Changed?.Invoke();
        }

        private static void OnItemSecured(OwnedItem item)
        {
            AddCred(10, "Stolen Item Secured");
            Changed?.Invoke();
        }

        private static void OnWantedChanged()
        {
            if (_wasWanted && !WantedSystem.Wanted && !PoliceBust.Active)
            {
                AdvanceContracts("escape_police", 1);
                AddCred(25, "Evaded Police");
            }
            _wasWanted = WantedSystem.Wanted;
            Changed?.Invoke();
        }

        private static void OnItemRummaged(float dirtMult, float fatigueMult)
        {
            if (TimeOfDay.Instance == null || TimeOfDay.Instance.IsNight || _save.burner24hOverride)
            {
                AdvanceContracts("night_rummage", 1);
            }
        }

        public static void AddCred(int amount, string reason = null)
        {
            if (amount <= 0) return;
            int prevRank = Rank;
            _save.streetCred += amount;
            if (Rank > prevRank)
            {
                DDSUIKit.Toast($"ShadowNet Rank Up! Now Rank {Rank} (Fence Rate {Mathf.RoundToInt(FenceRate * 100f)}%)", ScreenToast.Tone.Done);
            }
            Changed?.Invoke();
        }

        public static void EnsureContracts()
        {
            if (_save.contracts == null || _save.contracts.Count == 0)
            {
                RollContracts();
            }
        }

        public static void RollContracts()
        {
            _save.contracts = new List<BlackMarketContract>
            {
                new BlackMarketContract
                {
                    id = "bm_fence_run",
                    title = "Midnight Fence Drop",
                    desc = "Fence 2 stolen items through ShadowNet off the books.",
                    kind = "fence",
                    target = 2,
                    progress = 0,
                    cashReward = 180 + Rank * 40,
                    credReward = 35,
                    completed = false
                },
                new BlackMarketContract
                {
                    id = "bm_night_scavenge",
                    title = "Shadow Alley Sweep",
                    desc = "Rummage 6 finds after dark (or anytime with Burner Override).",
                    kind = "night_rummage",
                    target = 6,
                    progress = 0,
                    cashReward = 140 + Rank * 30,
                    credReward = 25,
                    completed = false
                },
                new BlackMarketContract
                {
                    id = "bm_evade_heat",
                    title = "Ghost the Precinct",
                    desc = "Escape a Police Wanted pursuit without getting busted.",
                    kind = "escape_police",
                    target = 1,
                    progress = 0,
                    cashReward = 240 + Rank * 50,
                    credReward = 45,
                    completed = false
                }
            };
            Changed?.Invoke();
        }

        private static void AdvanceContracts(string kind, int delta)
        {
            EnsureContracts();
            bool any = false;
            foreach (var c in _save.contracts)
            {
                if (c.completed || c.kind != kind) continue;
                c.progress = Mathf.Min(c.target, c.progress + delta);
                any = true;
                if (c.progress >= c.target)
                {
                    c.completed = true;
                    PlayerEconomy.Instance?.AddMoney(c.cashReward);
                    AddCred(c.credReward, c.title);
                    DDSUIKit.Toast($"ShadowNet Contract Done: {c.title}! +${c.cashReward} Cash, +{c.credReward} Cred", ScreenToast.Tone.Money);
                }
            }
            if (any) Changed?.Invoke();
        }

        public static List<FenceCandidate> ScanNearbyStolenItems(float radius = 14f)
        {
            var results = new List<FenceCandidate>();
            var seen = new HashSet<int>();

            Vector3 origin = Vector3.zero;
            bool hasOrigin = false;
            var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
            if (fpc != null)
            {
                origin = fpc.transform.position;
                hasOrigin = true;
            }

            void TryAdd(OwnedItem owned)
            {
                if (owned == null || !owned.IsStolen) return;
                var heavy = owned.Item;
                if (heavy == null || !seen.Add(heavy.GetInstanceID())) return;

                if (hasOrigin && HeavyCarrySystem.Instance?.Carried != heavy)
                {
                    if (Vector3.Distance(origin, heavy.transform.position) > radius)
                        return;
                }

                int baseVal = Mathf.Max(20, heavy.Value);
                if (heavy.Collection != null && heavy.Collection.hiddenValue > baseVal)
                    baseVal = heavy.Collection.hiddenValue;

                float mult = FenceRate * (WantedSystem.Wanted ? 0.85f : 1f);
                int offer = Mathf.Max(15, Mathf.RoundToInt(baseVal * mult));

                results.Add(new FenceCandidate
                {
                    Owned = owned,
                    Heavy = heavy,
                    Name = string.IsNullOrEmpty(heavy.DisplayName) ? heavy.name : heavy.DisplayName,
                    BaseValue = baseVal,
                    OfferPrice = offer,
                    Secured = owned.Secured
                });
            }

            if (HeavyCarrySystem.Instance != null && HeavyCarrySystem.Instance.Carried != null)
            {
                TryAdd(HeavyCarrySystem.Instance.Carried.Owned);
            }

            if (TheftRuntime.Watched != null)
            {
                for (int i = 0; i < TheftRuntime.Watched.Count; i++)
                    TryAdd(TheftRuntime.Watched[i]);
            }

            var allOwned = UnityEngine.Object.FindObjectsByType<OwnedItem>(FindObjectsSortMode.None);
            for (int i = 0; i < allOwned.Length; i++)
                TryAdd(allOwned[i]);

            return results;
        }

        public static bool FenceItem(FenceCandidate cand, out string msg)
        {
            msg = "";
            if (!IsMarketOpen) { msg = "ShadowNet only operates at night (20:00-06:00) or Rank 3+!"; return false; }
            if (cand == null || cand.Owned == null || cand.Heavy == null) { msg = "Item is no longer available."; return false; }

            // Drop cleanly if player is holding it
            if (HeavyCarrySystem.Instance != null && HeavyCarrySystem.Instance.Carried == cand.Heavy)
            {
                HeavyCarrySystem.Instance.ForceDrop();
            }

            TheftRuntime.Unregister(cand.Owned);
            UnityEngine.Object.Destroy(cand.Heavy.gameObject);

            PlayerEconomy.Instance?.AddMoney(cand.OfferPrice);
            _save.itemsFenced++;
            _save.totalFenceCash += cand.OfferPrice;
            _save.heatLevel = Mathf.Clamp(_save.heatLevel + (cand.Secured ? 6 : 14), 0, 100);

            AddCred(20, "Fenced Item");
            AdvanceContracts("fence", 1);

            // Sting risk if heat is very high (> 70)
            if (_save.heatLevel >= 70 && UnityEngine.Random.value < (_save.ownJammer ? 0.10f : 0.25f))
            {
                TriggerSting("ShadowNet wiretap! Patrols spotted the drop!");
            }

            msg = $"Fenced '{cand.Name}' for ${cand.OfferPrice} cash (off the books).";
            Changed?.Invoke();
            return true;
        }

        public static bool BuyPerk(string perkId, out string msg)
        {
            msg = "";
            if (!IsMarketOpen) { msg = "ShadowNet is closed during daylight hours."; return false; }

            int cost;
            switch (perkId)
            {
                case "jammer":
                    if (_save.ownJammer) { msg = "Already owned."; return false; }
                    cost = 240;
                    if (!SpendCash(cost, out msg)) return false;
                    _save.ownJammer = true;
                    msg = "Installed Police Scanner Jammer (+35% Escape Rate, -20% Fines)!";
                    break;

                case "night_ops":
                    if (_save.ownNightOps) { msg = "Already owned."; return false; }
                    cost = 300;
                    if (!SpendCash(cost, out msg)) return false;
                    _save.ownNightOps = true;
                    msg = "Equipped Night Ops Gear (+12% Speed, -35% Night Fatigue)!";
                    break;

                case "forged":
                    if (_save.ownForgedReceipts) { msg = "Already owned."; return false; }
                    cost = 350;
                    if (!SpendCash(cost, out msg)) return false;
                    _save.ownForgedReceipts = true;
                    msg = "Acquired Forged Receipts (+20% Pawn Prices, +15% Door Sales)!";
                    break;

                default:
                    msg = "Unknown upgrade.";
                    return false;
            }

            AddCred(30, "Underground Gear");
            SyncModifiers();
            Changed?.Invoke();
            return true;
        }

        public static bool BribeDispatchClearWanted(out string msg)
        {
            const int cost = 120;
            if (!WantedSystem.Wanted)
            {
                msg = "You aren't currently Wanted.";
                return false;
            }
            if (!SpendCash(cost, out msg)) return false;

            WantedSystem.Clear();
            _save.heatLevel = Mathf.Max(0, _save.heatLevel - 20);
            msg = $"Paid ${cost} dispatch bribe — Wanted status wiped!";
            Changed?.Invoke();
            return true;
        }

        public static bool LaunderCash(int amount, out string msg)
        {
            if (!IsMarketOpen) { msg = "ShadowNet is closed during daylight hours."; return false; }
            if (CreditCard.Instance == null || PlayerEconomy.Instance == null) { msg = "Load into town first."; return false; }
            if (PlayerEconomy.Instance.Money < amount) { msg = $"Need ${amount} cash on hand."; return false; }

            int cleanOut = Mathf.RoundToInt(amount * 0.90f);
            PlayerEconomy.Instance.TrySpend(amount);
            CreditCard.Instance.Deposit(cleanOut);
            BankLedger.Log("Freelance Consulting", cleanOut, card: true);
            _save.heatLevel = Mathf.Max(0, _save.heatLevel - 10);
            AddCred(10, "Laundered Funds");
            msg = $"Laundered ${amount} cash -> ${cleanOut} clean card funds (-10% fee, -10 Heat).";
            Changed?.Invoke();
            return true;
        }

        public static bool BuyContrabandCrate(out string msg)
        {
            const int cost = 160;
            if (!IsMarketOpen) { msg = "ShadowNet is closed during daylight hours."; return false; }
            if (!SpendCash(cost, out msg)) return false;

            float roll = UnityEngine.Random.value;
            float stingChance = _save.ownJammer ? 0.08f : 0.18f;
            if (roll < stingChance)
            {
                TriggerSting("STING OPERATION! The contraband drop was a police trap!");
                msg = "Busted drop! Police are onto you — run!";
                Changed?.Invoke();
                return false;
            }

            if (roll > 0.78f)
            {
                int jackpot = UnityEngine.Random.Range(280, 460);
                PlayerEconomy.Instance?.AddMoney(jackpot);
                AddCred(40, "Jackpot Crate");
                msg = $"JACKPOT CRATE! Recovered ${jackpot} cash bundle + 40 Street Cred!";
            }
            else if (roll > 0.42f)
            {
                int payout = UnityEngine.Random.Range(175, 255);
                PlayerEconomy.Instance?.AddMoney(payout);
                AddCred(22, "Contraband Flip");
                msg = $"Solid haul! Flipped crate contents for ${payout} cash + 22 Cred.";
            }
            else
            {
                int salvage = UnityEngine.Random.Range(70, 125);
                PlayerEconomy.Instance?.AddMoney(salvage);
                AddCred(15, "Salvage Crate");
                msg = $"Mostly duds — salvaged ${salvage} cash + 15 Street Cred.";
            }

            _save.heatLevel = Mathf.Clamp(_save.heatLevel + 8, 0, 100);
            Changed?.Invoke();
            return true;
        }

        public static void TriggerSting(string toastMsg)
        {
            Vector3 pos = Vector3.zero;
            var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
            if (fpc != null) pos = fpc.transform.position;

            WantedSystem.SetWanted(pos, "shadownet-sting");
            DDSUIKit.Toast(toastMsg, ScreenToast.Tone.Danger);
            Changed?.Invoke();
        }

        private static bool SpendCash(int cost, out string msg)
        {
            msg = "";
            if (PlayerEconomy.Instance == null) { msg = "Load into town first."; return false; }
            if (!PlayerEconomy.Instance.TrySpend(cost))
            {
                msg = $"Need ${cost} cash (ShadowNet takes cash only!).";
                return false;
            }
            return true;
        }

        public static void SyncModifiers()
        {
            DDSModifiers.ClearSource(ModifierSourceId);

            if (_save.ownJammer)
            {
                DDSModifiers.SetMultiplier(ModifierKeys.WantedEscapeRate, ModifierSourceId, 1.35f);
                DDSModifiers.SetMultiplier(ModifierKeys.PoliceFine, ModifierSourceId, 0.80f);
            }

            if (_save.ownNightOps)
            {
                DDSModifiers.SetMultiplier(ModifierKeys.WalkSpeed, ModifierSourceId, 1.12f);
                DDSModifiers.SetMultiplier(ModifierKeys.SprintSpeed, ModifierSourceId, 1.12f);
                DDSModifiers.SetMultiplier(ModifierKeys.NightFatigueRate, ModifierSourceId, 0.65f);
            }

            if (_save.ownForgedReceipts)
            {
                DDSModifiers.SetMultiplier(ModifierKeys.PawnPrice, ModifierSourceId, 1.20f);
                DDSModifiers.SetMultiplier(ModifierKeys.DoorSellPrice, ModifierSourceId, 1.15f);
            }
        }

        public static BlackMarketSaveData CaptureSave() => _save;

        public static void RestoreSave(BlackMarketSaveData data)
        {
            _save = data ?? new BlackMarketSaveData();
            EnsureContracts();
            SyncModifiers();
            Changed?.Invoke();
        }

        public static void ResetState()
        {
            _save = new BlackMarketSaveData();
            EnsureContracts();
            SyncModifiers();
            Changed?.Invoke();
        }
    }
}
