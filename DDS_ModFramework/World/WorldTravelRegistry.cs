using System;
using System.Collections.Generic;
using DDS_ModFramework.Events;

namespace DDS_ModFramework.World
{
    /// <summary>
    /// Lightweight summary of a visitable world exposed through DDS_ModFramework.
    /// </summary>
    public sealed class WorldSummary
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Subtitle { get; set; }
        public int Seed { get; set; }
        public bool IsVanilla { get; set; }
    }

    /// <summary>
    /// Contract implemented by world-provider mods (such as DDS_RandomWorld) so the tablet
    /// and other mods can query the current world, list saved worlds, or open the selector UI.
    /// </summary>
    public interface IWorldTravelProvider
    {
        WorldSummary ActiveWorld { get; }
        IReadOnlyList<WorldSummary> GetSavedWorlds();
        bool VisitWorldById(string worldId, out string message);
        void OpenWorldSelectorInTablet();
    }

    /// <summary>
    /// Central DDS_ModFramework hook for world selection and inter-world travel.
    /// </summary>
    public static class WorldTravelRegistry
    {
        public static IWorldTravelProvider Provider { get; private set; }

        public static event Action ProviderChanged;
        public static event Action SavedWorldsChanged;

        public static string ActiveWorldName =>
            Provider?.ActiveWorld?.Name ?? "Vanilla Island";

        public static bool IsProceduralWorld =>
            Provider?.ActiveWorld != null && !Provider.ActiveWorld.IsVanilla;

        public static int ActiveWorldSeed =>
            Provider?.ActiveWorld?.Seed ?? 0;

        public static void RegisterProvider(IWorldTravelProvider provider)
        {
            Provider = provider;
            ProviderChanged?.Invoke();
        }

        public static void UnregisterProvider(IWorldTravelProvider provider)
        {
            if (ReferenceEquals(Provider, provider))
            {
                Provider = null;
                ProviderChanged?.Invoke();
            }
        }

        public static void NotifySavedWorldsChanged()
        {
            SavedWorldsChanged?.Invoke();
        }

        public static void NotifyWorldChanged(int seed, string worldName, bool isProcedural)
        {
            DDSEvents.RaiseWorldChanged(seed, worldName, isProcedural);
        }

        public static void OpenSelector()
        {
            Provider?.OpenWorldSelectorInTablet();
        }
    }
}
