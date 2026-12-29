using System;
using System.Collections.Generic;
using DDS_ModFramework.Events;
using DDS_ModFramework.UI;
using DDS_SkillTree.Data;
using UnityEngine;

namespace DDS_SkillTree.Core
{
    public static class ExperienceManager
    {
        public static int Level { get; private set; } = 1;
        public static int CurrentXp { get; private set; } = 0;
        public static int TotalXp { get; private set; } = 0;
        public static int UnspentPoints { get; private set; } = 1;
        public static int TotalPointsEarned { get; private set; } = 1;

        private static int _rummageCounter;
        private static int _dailySalesDay;
        private static int _dailySalesCount;

        private static readonly HashSet<string> _unlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static event Action Changed;
        public static event Action<int, string> XpGained;
        public static event Action<int, int> LeveledUp;

        public static int XpForNextLevel => XpNeededForLevel(Level);
        public static float LevelProgress01 => XpForNextLevel > 0 ? Mathf.Clamp01((float)CurrentXp / XpForNextLevel) : 1f;
        public static int UnlockedCount => _unlocked.Count;

        public static int XpNeededForLevel(int level)
        {
            int l = Mathf.Max(1, level) - 1;
            return Mathf.RoundToInt(100f + 45f * l + 6f * l * l);
        }

        public static void Initialize()
        {
            DDSEvents.ItemRummaged -= OnItemRummaged;
            DDSEvents.ItemRummaged += OnItemRummaged;

            DDSEvents.IncomeEarned -= OnIncomeEarned;
            DDSEvents.IncomeEarned += OnIncomeEarned;

            DDSEvents.ReputationGained -= OnReputationGained;
            DDSEvents.ReputationGained += OnReputationGained;

            DDSEvents.VehicleCleaned -= OnVehicleCleaned;
            DDSEvents.VehicleCleaned += OnVehicleCleaned;

            DDSEvents.DistanceDriven -= OnDistanceDriven;
            DDSEvents.DistanceDriven += OnDistanceDriven;

            SkillModifierSync.SyncAll();
        }

        public static bool IsUnlocked(string nodeId)
        {
            return !string.IsNullOrEmpty(nodeId) && _unlocked.Contains(nodeId);
        }

        public static bool CanUnlock(SkillNodeDef node, out string reason)
        {
            if (node == null) { reason = "Invalid node."; return false; }
            if (IsUnlocked(node.Id)) { reason = "Already unlocked."; return false; }

            if (node.AnyParentIds != null && node.AnyParentIds.Length > 0)
            {
                bool hasParent = false;
                for (int i = 0; i < node.AnyParentIds.Length; i++)
                {
                    if (IsUnlocked(node.AnyParentIds[i]))
                    {
                        hasParent = true;
                        break;
                    }
                }
                if (!hasParent)
                {
                    reason = "Unlock a connected parent node first.";
                    return false;
                }
            }

            if (UnspentPoints < node.PointCost)
            {
                reason = $"Requires {node.PointCost} SP (you have {UnspentPoints}).";
                return false;
            }

            reason = null;
            return true;
        }

        public static bool TryUnlock(string nodeId)
        {
            var node = SkillTreeCatalog.Get(nodeId);
            if (!CanUnlock(node, out _)) return false;

            UnspentPoints -= node.PointCost;
            _unlocked.Add(node.Id);
            SkillModifierSync.SyncAll();
            Changed?.Invoke();

            string prefix = node.IsKeystone ? "Keystone Unlocked" : "Skill Unlocked";
            DDSUIKit.Toast($"<color=#F0C03A>{prefix}:</color> {node.Title}", ScreenToast.Tone.Done);
            return true;
        }

        public static bool TryRespec(int costCash, out string message)
        {
            if (_unlocked.Count == 0)
            {
                message = "No skills unlocked to reset.";
                return false;
            }

            if (costCash > 0)
            {
                if (PlayerEconomy.Instance == null || !PlayerEconomy.Instance.TrySpend(costCash))
                {
                    message = $"Need ${costCash} to respec.";
                    return false;
                }
            }

            int refunded = 0;
            foreach (string id in _unlocked)
            {
                var node = SkillTreeCatalog.Get(id);
                refunded += node != null ? node.PointCost : 1;
            }

            _unlocked.Clear();
            UnspentPoints += refunded;
            SkillModifierSync.SyncAll();
            Changed?.Invoke();
            message = $"Refunded {refunded} Skill Points.";
            DDSUIKit.Toast($"<color=#5FE08A>Skills Reset:</color> +{refunded} SP refunded.", ScreenToast.Tone.Info);
            return true;
        }

        public static void AddXp(int amount, string source)
        {
            if (amount <= 0) return;

            float globalMult = SkillTreePlugin.XpMultiplier != null ? SkillTreePlugin.XpMultiplier.Value : 1f;
            int finalXp = Mathf.Max(1, Mathf.RoundToInt(amount * globalMult));

            CurrentXp += finalXp;
            TotalXp += finalXp;
            XpGained?.Invoke(finalXp, source);

            int levelsGained = 0;
            int pointsGained = 0;
            while (CurrentXp >= XpForNextLevel)
            {
                CurrentXp -= XpForNextLevel;
                Level++;
                levelsGained++;
                int sp = (Level % 5 == 0) ? 2 : 1;
                UnspentPoints += sp;
                TotalPointsEarned += sp;
                pointsGained += sp;
            }

            if (levelsGained > 0)
            {
                LeveledUp?.Invoke(Level, pointsGained);
                DDSUIKit.Toast(
                    $"<color=#F0C03A>Skill Level Up! Lv. {Level}</color>  ·  <color=#5FE08A>+{pointsGained} SP</color>",
                    ScreenToast.Tone.Done
                );
            }

            Changed?.Invoke();
        }

        // --- Gameplay XP & Keystone Triggers ---

        private static bool _suppressIncomeRebate;

        private static void OnItemRummaged(float dirtMult, float fatigueMult)
        {
            _rummageCounter++;
            int xp = IsUnlocked("scav_root") ? 5 : 4;
            AddXp(xp, "Scavenging");

            if (IsUnlocked("scav_ks_a") && _rummageCounter % 12 == 0)
            {
                if (PlayerEconomy.Instance != null)
                {
                    PlayerEconomy.Instance.AddMoney(15);
                }
                AddXp(15, "Golden Dumpster");
                DDSUIKit.Toast("<color=#F0C03A>Golden Dumpster!</color> Found +$15 & +15 XP", ScreenToast.Tone.Money);
            }
        }

        private static void OnIncomeEarned(string ledgerTitle, int amount)
        {
            if (amount <= 0) return;

            // Award XP from sales (capped at 40 XP per single transaction to prevent exploits)
            int baseXp = Mathf.Clamp(Mathf.RoundToInt(amount / 10f), 1, 40);
            if (IsUnlocked("trd_3a")) baseXp = Mathf.RoundToInt(baseXp * 1.05f);
            if (IsUnlocked("salv_ks_b") && (ledgerTitle.Contains("Hurda") || ledgerTitle.Contains("Scrap") || ledgerTitle.Contains("Kantar")))
                baseXp = Mathf.RoundToInt(baseXp * 1.15f);

            AddXp(baseXp, "Trade");

            // Track daily sales for Flea Market Mogul Keystone
            int today = TimeOfDay.Instance != null ? TimeOfDay.Instance.Day : 1;
            if (_dailySalesDay != today)
            {
                _dailySalesDay = today;
                _dailySalesCount = 0;
            }
            _dailySalesCount++;

            // Apply minor trade rebates safely without recursion
            if (_suppressIncomeRebate || PlayerEconomy.Instance == null) return;

            float bonusPct = 0f;
            if (IsUnlocked("trd_root")) bonusPct += 0.03f;
            if (IsUnlocked("trd_3m")) bonusPct += 0.04f;
            if (IsUnlocked("trd_2a") && (ledgerTitle.Contains("Rehin") || ledgerTitle.Contains("Pawn") || ledgerTitle.Contains("Kapı")))
                bonusPct += 0.04f;
            if (IsUnlocked("trd_2b") && (ledgerTitle.Contains("Pazar") || ledgerTitle.Contains("Stall") || ledgerTitle.Contains("Dükkan")))
                bonusPct += 0.04f;
            if (IsUnlocked("trd_3a")) bonusPct += 0.03f;
            if (IsUnlocked("trd_ks_a") && amount >= 25) bonusPct += 0.06f;
            if (IsUnlocked("trd_ks_b") && _dailySalesCount >= 3) bonusPct += 0.06f;

            if (bonusPct > 0f)
            {
                int bonusCash = Mathf.RoundToInt(amount * bonusPct);
                if (bonusCash > 0)
                {
                    _suppressIncomeRebate = true;
                    try { PlayerEconomy.Instance.AddMoney(bonusCash); }
                    finally { _suppressIncomeRebate = false; }
                }
            }
        }

        private static void OnReputationGained(int amount, string reason)
        {
            int xp = Mathf.Max(2, amount * 2);
            if (IsUnlocked("str_ks_a")) xp = Mathf.RoundToInt(xp * 1.20f);
            AddXp(xp, "Reputation");
        }

        private static void OnVehicleCleaned()
        {
            int xp = IsUnlocked("salv_3b") ? 18 : 15;
            AddXp(xp, "Cleaning");
        }

        private static void OnDistanceDriven(float meters)
        {
            int xp = 2;
            if (IsUnlocked("veh_3a")) xp += 1;
            if (IsUnlocked("veh_ks_a")) xp += 1;
            AddXp(xp, "Driving");
        }

        // --- Save / Load / Reset ---

        public static SkillSaveData CaptureSave()
        {
            return new SkillSaveData
            {
                version = 1,
                level = Level,
                currentXp = CurrentXp,
                totalXp = TotalXp,
                unspentPoints = UnspentPoints,
                totalPointsEarned = TotalPointsEarned,
                rummageCounter = _rummageCounter,
                dailySalesDay = _dailySalesDay,
                dailySalesCount = _dailySalesCount,
                unlockedNodes = new List<string>(_unlocked)
            };
        }

        public static void RestoreSave(SkillSaveData data)
        {
            if (data == null)
            {
                ResetState();
                return;
            }

            Level = Mathf.Max(1, data.level);
            CurrentXp = Mathf.Max(0, data.currentXp);
            TotalXp = Mathf.Max(0, data.totalXp);
            UnspentPoints = Mathf.Max(0, data.unspentPoints);
            TotalPointsEarned = Mathf.Max(1, data.totalPointsEarned);
            _rummageCounter = Mathf.Max(0, data.rummageCounter);
            _dailySalesDay = data.dailySalesDay;
            _dailySalesCount = data.dailySalesCount;

            _unlocked.Clear();
            if (data.unlockedNodes != null)
            {
                foreach (string id in data.unlockedNodes)
                {
                    if (SkillTreeCatalog.Get(id) != null)
                        _unlocked.Add(id);
                }
            }

            SkillModifierSync.SyncAll();
            Changed?.Invoke();
        }

        public static void ResetState()
        {
            Level = 1;
            CurrentXp = 0;
            TotalXp = 0;
            UnspentPoints = 1;
            TotalPointsEarned = 1;
            _rummageCounter = 0;
            _dailySalesDay = 0;
            _dailySalesCount = 0;
            _unlocked.Clear();

            SkillModifierSync.SyncAll();
            Changed?.Invoke();
        }
    }
}
