using System;
using System.Collections.Generic;
using DDS.Jobs;
using DDS_ModFramework.Events;
using DDS_ModFramework.UI;
using UnityEngine;

namespace DDS_CustomJobs.Core
{
    [Serializable]
    public sealed class CustomJobsSaveData
    {
        public int completedCount;
        public int currentStreak;
        public int bestStreak;
        public int totalBonusCashEarned;
    }

    public sealed class CustomJobSpec
    {
        public string Id;
        public string Title;
        public string Description;
        public string Category;
        public int BasePay;
        public int RepReward;
        public float CooldownHours;
        public int TargetAmount;
        public string UnitLabel;
        public CustomJobGoalKind GoalKind;
    }

    public enum CustomJobGoalKind
    {
        RummageItems,
        ScrapPayout,
        DistinctDumpsters,
        TravelMeters,
        EarnIncome,
        PcBenchParts
    }

    /// <summary>
    /// Reusable IJobModule implementation that plugs natively into DDS's JobBoardManager,
    /// active job HUD, and JobBoardSave persistence.
    /// </summary>
    public sealed class CustomSideJobModule : MonoBehaviour, IJobModule
    {
        private CustomJobSpec _spec;
        private bool _active;
        private int _current;
        private readonly HashSet<string> _seenCans = new HashSet<string>();

        public CustomJobSpec Spec => _spec;
        public string JobId => _spec != null ? _spec.Id : "";
        public float Progress => (_spec == null || _spec.TargetAmount <= 0) ? 0f : Mathf.Clamp01(_current / (float)_spec.TargetAmount);
        public int CurrentAmount => _current;
        public int TargetAmount => _spec != null ? _spec.TargetAmount : 1;

        public string Objective
        {
            get
            {
                if (_spec == null) return "";
                return $"{_spec.Title}: {_current}/{_spec.TargetAmount} {_spec.UnitLabel}";
            }
        }

        public event Action StateChanged;
        public event Action Completed;

        public void Configure(CustomJobSpec spec)
        {
            _spec = spec;
        }

        public void StartJob()
        {
            _active = true;
            _current = 0;
            _seenCans.Clear();
            Subscribe();

            if (_spec != null && _spec.GoalKind == CustomJobGoalKind.PcBenchParts)
            {
                CheckPcBench();
            }

            StateChanged?.Invoke();
        }

        public void CancelJob()
        {
            _active = false;
            Unsubscribe();
            _current = 0;
            _seenCans.Clear();
            StateChanged?.Invoke();
        }

        public void DebugAdvance(int delta)
        {
            if (!_active || _spec == null) return;
            AddProgress(Mathf.Max(1, delta));
        }

        public void DebugCompleteNow()
        {
            if (!_active || _spec == null) return;
            AddProgress(_spec.TargetAmount - _current);
        }

        public JobModuleSave CaptureState()
        {
            var save = new JobModuleSave
            {
                id = JobId,
                progress = _current,
                tags = new List<string>(_seenCans)
            };
            return save;
        }

        public void ApplyState(JobModuleSave s)
        {
            _active = true;
            _current = s != null ? Mathf.Max(0, s.progress) : 0;
            _seenCans.Clear();
            if (s != null && s.tags != null)
            {
                foreach (var t in s.tags)
                {
                    if (!string.IsNullOrEmpty(t)) _seenCans.Add(t);
                }
            }
            Subscribe();
            StateChanged?.Invoke();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            Unsubscribe();
            if (_spec == null) return;

            switch (_spec.GoalKind)
            {
                case CustomJobGoalKind.RummageItems:
                    DDSEvents.ItemRummaged += OnItemRummaged;
                    break;
                case CustomJobGoalKind.ScrapPayout:
                    WeighStation.Paid += OnWeighPaid;
                    break;
                case CustomJobGoalKind.DistinctDumpsters:
                    GarbageCan.Rummaged += OnDumpsterRummaged;
                    break;
                case CustomJobGoalKind.TravelMeters:
                    DDSEvents.DistanceDriven += OnDistance;
                    DDSEvents.DistanceWalked += OnDistanceWalked;
                    break;
                case CustomJobGoalKind.EarnIncome:
                    DDSEvents.IncomeEarned += OnIncomeEarned;
                    break;
                case CustomJobGoalKind.PcBenchParts:
                    PcDurum.Degisti += CheckPcBench;
                    break;
            }
        }

        private void Unsubscribe()
        {
            DDSEvents.ItemRummaged -= OnItemRummaged;
            WeighStation.Paid -= OnWeighPaid;
            GarbageCan.Rummaged -= OnDumpsterRummaged;
            DDSEvents.DistanceDriven -= OnDistance;
            DDSEvents.DistanceWalked -= OnDistanceWalked;
            DDSEvents.IncomeEarned -= OnIncomeEarned;
            PcDurum.Degisti -= CheckPcBench;
        }

        private void OnItemRummaged(float dirtMult, float fatigueMult)
        {
            if (!_active) return;
            AddProgress(1);
        }

        private void OnWeighPaid(int amount)
        {
            if (!_active || amount <= 0) return;
            AddProgress(amount);
        }

        private void OnDumpsterRummaged(GarbageCan can)
        {
            if (!_active || can == null) return;
            string key = can.name + "_" + can.GetInstanceID();
            if (_seenCans.Add(key))
            {
                AddProgress(1);
            }
        }

        private void OnDistance(float meters)
        {
            if (!_active || meters <= 0f) return;
            AddProgress(Mathf.RoundToInt(meters));
        }

        private void OnDistanceWalked(float meters)
        {
            if (!_active || meters <= 0f) return;
            // Walking counts double toward courier hustle
            AddProgress(Mathf.Max(1, Mathf.RoundToInt(meters * 2f)));
        }

        private void OnIncomeEarned(string ledgerTitle, int amount)
        {
            if (!_active || amount <= 0) return;
            AddProgress(amount);
        }

        private void CheckPcBench()
        {
            if (!_active || _spec == null) return;
            int installed = PcDurum.TakiliSayisi;
            if (installed > _current)
            {
                AddProgress(installed - _current);
            }
        }

        private void AddProgress(int delta)
        {
            if (!_active || _spec == null || delta <= 0) return;
            _current = Mathf.Min(_spec.TargetAmount, _current + delta);
            StateChanged?.Invoke();

            if (_current >= _spec.TargetAmount)
            {
                _active = false;
                Unsubscribe();
                Completed?.Invoke();
            }
        }
    }

    public static class CustomJobsManager
    {
        public static readonly List<CustomJobSpec> Specs = new List<CustomJobSpec>
        {
            new CustomJobSpec
            {
                Id = "custom_alley_sweep",
                Title = "Alleyway Rummage Blitz",
                Description = "Sweep through neighborhood bins and pull out 8 rummaged finds for a local recycling survey.",
                Category = "Scavenging",
                BasePay = 140,
                RepReward = 12,
                CooldownHours = 3f,
                TargetAmount = 8,
                UnitLabel = "items rummaged",
                GoalKind = CustomJobGoalKind.RummageItems
            },
            new CustomJobSpec
            {
                Id = "custom_scrap_quota",
                Title = "Weigh Station Scrap Quota",
                Description = "Deliver scrap metal and e-waste to the Scrap Yard weigh station until you cash out $150.",
                Category = "Hauling",
                BasePay = 185,
                RepReward = 16,
                CooldownHours = 4f,
                TargetAmount = 150,
                UnitLabel = "$ weighed",
                GoalKind = CustomJobGoalKind.ScrapPayout
            },
            new CustomJobSpec
            {
                Id = "custom_bin_tour",
                Title = "District Dumpster Route",
                Description = "Inspect and rummage through 4 different dumpsters across town to map high-yield spots.",
                Category = "Scavenging",
                BasePay = 195,
                RepReward = 18,
                CooldownHours = 4f,
                TargetAmount = 4,
                UnitLabel = "unique bins",
                GoalKind = CustomJobGoalKind.DistinctDumpsters
            },
            new CustomJobSpec
            {
                Id = "custom_road_runner",
                Title = "Town Courier Patrol",
                Description = "Log 600 meters of town delivery mileage by driving (or 300m on foot) for a neighborhood courier.",
                Category = "Logistics",
                BasePay = 135,
                RepReward = 10,
                CooldownHours = 2.5f,
                TargetAmount = 600,
                UnitLabel = "m covered",
                GoalKind = CustomJobGoalKind.TravelMeters
            },
            new CustomJobSpec
            {
                Id = "custom_hustler_sales",
                Title = "Street Hustle Revenue Target",
                Description = "Prove your trading chops: earn $250 in total income from pawn, market stalls, shops, or scrap.",
                Category = "Commerce",
                BasePay = 220,
                RepReward = 20,
                CooldownHours = 5f,
                TargetAmount = 250,
                UnitLabel = "$ earned",
                GoalKind = CustomJobGoalKind.EarnIncome
            },
            new CustomJobSpec
            {
                Id = "custom_pc_tech",
                Title = "PC Workbench Assembly Check",
                Description = "A client wants proof of a working rig bench: have at least 4 components installed on your PC workbench.",
                Category = "Tech",
                BasePay = 260,
                RepReward = 24,
                CooldownHours = 6f,
                TargetAmount = 4,
                UnitLabel = "PC parts installed",
                GoalKind = CustomJobGoalKind.PcBenchParts
            }
        };

        private static readonly HashSet<string> _customIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, CustomSideJobModule> _liveModules = new Dictionary<string, CustomSideJobModule>(StringComparer.OrdinalIgnoreCase);
        private static CustomJobsSaveData _save = new CustomJobsSaveData();

        public static int CompletedCount => _save.completedCount;
        public static int CurrentStreak => _save.currentStreak;
        public static int BestStreak => _save.bestStreak;
        public static int TotalBonusCash => _save.totalBonusCashEarned;
        public static float StreakBonusPercent => Mathf.Min(0.50f, _save.currentStreak * 0.10f);

        public static event Action Changed;

        static CustomJobsManager()
        {
            foreach (var s in Specs) _customIds.Add(s.Id);
        }

        public static bool IsCustomJob(string id) => !string.IsNullOrEmpty(id) && _customIds.Contains(id);

        public static void EnsureRegisteredOnBoard(JobBoardManager mgr)
        {
            if (mgr == null) return;

            foreach (var spec in Specs)
            {
                if (JobBoardManager.Defs.Find(d => d.id == spec.Id) == null)
                {
                    JobBoardManager.Defs.Add(new JobDef
                    {
                        id = spec.Id,
                        title = spec.Title,
                        desc = spec.Description,
                        seriesLabel = $"SideGigs • {spec.Category}",
                        basePay = spec.BasePay,
                        repReward = spec.RepReward,
                        minLevel = 1,
                        cooldownHours = spec.CooldownHours
                    });
                }

                // Attach module component onto JobBoardManager so Start()'s FindObjectsByType auto-discovers it
                if (!_liveModules.TryGetValue(spec.Id, out var mod) || mod == null)
                {
                    var holder = new GameObject($"CustomJobModule_{spec.Id}");
                    holder.transform.SetParent(mgr.transform, false);
                    mod = holder.AddComponent<CustomSideJobModule>();
                    mod.Configure(spec);
                    _liveModules[spec.Id] = mod;
                }
            }
        }

        public static CustomSideJobModule GetActiveCustomModule()
        {
            var mgr = JobBoardManager.Instance;
            if (mgr == null || mgr.ActiveModule == null) return null;
            return mgr.ActiveModule as CustomSideJobModule;
        }

        public static void OnJobCompleted(JobDef def)
        {
            if (def == null || !IsCustomJob(def.id)) return;

            _save.completedCount++;
            _save.currentStreak++;
            if (_save.currentStreak > _save.bestStreak)
                _save.bestStreak = _save.currentStreak;

            int streakBonus = Mathf.RoundToInt(def.basePay * StreakBonusPercent);
            if (streakBonus > 0)
            {
                _save.totalBonusCashEarned += streakBonus;
                if (CreditCard.Instance != null)
                    CreditCard.Instance.Deposit(streakBonus);
                else if (PlayerEconomy.Instance != null)
                    PlayerEconomy.Instance.AddMoney(streakBonus);

                BankLedger.Log($"SideGigs Streak x{_save.currentStreak}", streakBonus, card: CreditCard.Instance != null);
                DDSUIKit.Toast($"SideGigs Streak x{_save.currentStreak}! +${streakBonus} Bonus!", ScreenToast.Tone.Money);
            }

            Changed?.Invoke();
        }

        public static void OnCustomJobCancelled()
        {
            if (_save.currentStreak > 0)
            {
                _save.currentStreak = 0;
                DDSUIKit.Toast("SideGigs Streak Reset", ScreenToast.Tone.Warn);
                Changed?.Invoke();
            }
        }

        public static CustomJobsSaveData CaptureSave() => _save;

        public static void RestoreSave(CustomJobsSaveData data)
        {
            _save = data ?? new CustomJobsSaveData();
            Changed?.Invoke();
        }

        public static void ResetState()
        {
            _save = new CustomJobsSaveData();
            Changed?.Invoke();
        }
    }
}
