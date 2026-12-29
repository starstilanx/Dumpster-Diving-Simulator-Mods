using System;

namespace DDS_ModFramework.Events
{
    /// <summary>
    /// Centralized gameplay events raised by DDS_ModFramework's shared Harmony patches.
    /// </summary>
    public static class DDSEvents
    {
        public static event Action<float, float> ItemRummaged;
        public static event Action<string, int> IncomeEarned;
        public static event Action<int, string> ReputationGained;
        public static event Action<string, int, int> JobCompleted;
        public static event Action VehicleCleaned;
        public static event Action<float> DistanceDriven;
        public static event Action<float> DistanceWalked;
        public static event Action<int> DayChanged;
        public static event Action<int> GameLoaded;
        public static event Action NewGameStarted;
        /// <summary>
        /// Fired when the active world changes (e.g. traveling to a procedural world or returning to Vanilla Island).
        /// Arguments: (seed, worldName, isProcedural).
        /// </summary>
        public static event Action<int, string, bool> WorldChanged;

        internal static void RaiseItemRummaged(float dirtMult, float fatigueMult) => ItemRummaged?.Invoke(dirtMult, fatigueMult);
        internal static void RaiseIncomeEarned(string ledgerTitle, int amount) => IncomeEarned?.Invoke(ledgerTitle, amount);
        internal static void RaiseReputationGained(int amount, string reason) => ReputationGained?.Invoke(amount, reason);
        internal static void RaiseJobCompleted(string jobId, int cashReward, int repReward) => JobCompleted?.Invoke(jobId, cashReward, repReward);
        internal static void RaiseVehicleCleaned() => VehicleCleaned?.Invoke();
        internal static void RaiseDistanceDriven(float meters) => DistanceDriven?.Invoke(meters);
        internal static void RaiseDistanceWalked(float meters) => DistanceWalked?.Invoke(meters);
        internal static void RaiseDayChanged(int day) => DayChanged?.Invoke(day);
        internal static void RaiseGameLoaded(int slot) => GameLoaded?.Invoke(slot);
        internal static void RaiseNewGameStarted() => NewGameStarted?.Invoke();
        public static void RaiseWorldChanged(int seed, string worldName, bool isProcedural) => WorldChanged?.Invoke(seed, worldName, isProcedural);
    }
}
