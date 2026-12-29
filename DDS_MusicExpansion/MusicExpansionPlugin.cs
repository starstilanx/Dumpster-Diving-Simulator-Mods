using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using DDS_ModFramework;
using DDS_ModFramework.Input;
using DDS_MusicExpansion.Core;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DDS_MusicExpansion
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(FrameworkPlugin.PluginGuid, BepInDependency.DependencyFlags.HardDependency)]
    public sealed class MusicExpansionPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.dds.musicexpansion";
        public const string PluginName = "DDS Music Expansion";
        public const string PluginVersion = "1.0.0";

        public static MusicExpansionPlugin Instance { get; private set; }
        public static ManualLogSource Log => Instance != null ? Instance.Logger : null;

        public static ConfigEntry<string> CustomMusicFolder { get; private set; }
        public static ConfigEntry<string> DefaultAlbumName { get; private set; }
        public static ConfigEntry<bool> IncludeInShuffleAll { get; private set; }
        public static ConfigEntry<bool> AutoScanOnStartup { get; private set; }
        public static ConfigEntry<bool> EnableDiskCache { get; private set; }
        public static ConfigEntry<int> MaxCachedClipsInMemory { get; private set; }
        public static ConfigEntry<Key> PlayPauseKey { get; private set; }
        public static ConfigEntry<Key> NextTrackKey { get; private set; }
        public static ConfigEntry<Key> PrevTrackKey { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;

            CustomMusicFolder = Config.Bind(
                "General",
                "CustomMusicFolder",
                "CustomMusic",
                "Folder for custom audio files (.mp3, .ogg, .wav, .aif, .aiff). Relative paths are resolved inside the DDS_MusicExpansion plugin folder; absolute paths are also supported.");

            DefaultAlbumName = Config.Bind(
                "General",
                "DefaultAlbumName",
                "Custom Mix",
                "Album name used for audio files placed directly in the root CustomMusic folder (outside subfolders).");

            IncludeInShuffleAll = Config.Bind(
                "Playback",
                "IncludeInShuffleAll",
                true,
                "When true, custom tracks are included when pressing 'Shuffle All' in the tablet Music app. When false, custom tracks only play from the Custom Music section.");

            AutoScanOnStartup = Config.Bind(
                "General",
                "AutoScanOnStartup",
                true,
                "Automatically scan and load custom music when the game starts.");

            EnableDiskCache = Config.Bind(
                "Cache",
                "EnableDiskCache",
                true,
                "Cache track metadata, durations, and rounded cover thumbnails on disk so unchanged custom music loads instantly on boot without re-decoding every file.");

            MaxCachedClipsInMemory = Config.Bind(
                "Cache",
                "MaxCachedClipsInMemory",
                12,
                "Maximum number of decoded custom AudioClips kept in RAM at once (LRU eviction). Set to 0 for unlimited.");

            PlayPauseKey = Config.Bind(
                "Hotkeys",
                "PlayPauseKey",
                Key.None,
                "Optional global hotkey to play/pause music.");

            NextTrackKey = Config.Bind(
                "Hotkeys",
                "NextTrackKey",
                Key.None,
                "Optional global hotkey to skip to the next track.");

            PrevTrackKey = Config.Bind(
                "Hotkeys",
                "PrevTrackKey",
                Key.None,
                "Optional global hotkey to go to the previous track.");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(MusicExpansionPlugin).Assembly);

            CustomMusicManager.EnsureInitialized();

            HotkeyManager.Register(
                "dds_music_playpause",
                () => PlayPauseKey.Value,
                () => MuzikCalar.DurDevam(),
                () => PlayPauseKey.Value != Key.None);

            HotkeyManager.Register(
                "dds_music_next",
                () => NextTrackKey.Value,
                () => MuzikCalar.Sonraki(),
                () => NextTrackKey.Value != Key.None);

            HotkeyManager.Register(
                "dds_music_prev",
                () => PrevTrackKey.Value,
                () => MuzikCalar.Onceki(),
                () => PrevTrackKey.Value != Key.None);

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded. Music folder: {GetResolvedMusicFolder()}");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }

        public static string GetResolvedMusicFolder()
        {
            string configured = CustomMusicFolder != null ? CustomMusicFolder.Value : "CustomMusic";
            if (string.IsNullOrWhiteSpace(configured))
            {
                configured = "CustomMusic";
            }

            if (Path.IsPathRooted(configured))
            {
                return configured;
            }

            string pluginDir = Instance != null && Instance.Info != null && !string.IsNullOrEmpty(Instance.Info.Location)
                ? Path.GetDirectoryName(Instance.Info.Location)
                : Paths.PluginPath;

            return Path.Combine(pluginDir ?? Paths.PluginPath, configured);
        }
    }
}
