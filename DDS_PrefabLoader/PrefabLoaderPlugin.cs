using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using DDS_ModFramework;
using DDS_ModFramework.Assets;
using DDS_ModFramework.Input;
using DDS_ModFramework.Phone;
using DDS_ModFramework.UI;
using DDS_PrefabLoader.Core;
using DDS_PrefabLoader.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DDS_PrefabLoader
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(FrameworkPlugin.PluginGuid, BepInDependency.DependencyFlags.HardDependency)]
    public sealed class PrefabLoaderPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.dds.prefabloader";
        public const string PluginName = "DDS Prefab Loader";
        public const string PluginVersion = "1.0.0";

        public static PrefabLoaderPlugin Instance { get; private set; }
        public static ManualLogSource Log => Instance != null ? Instance.Logger : null;

        public static ConfigEntry<string> CustomPrefabsFolder { get; private set; }
        public static ConfigEntry<string> BlenderExecutablePath { get; private set; }
        public static ConfigEntry<int> MaxTextureSize { get; private set; }
        public static ConfigEntry<bool> InjectIntoDumpsters { get; private set; }
        public static ConfigEntry<bool> AutoDiscoverUnknownModels { get; private set; }
        public static ConfigEntry<Key> QuickOpenKey { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;

            CustomPrefabsFolder = Config.Bind(
                "General",
                "CustomPrefabsFolder",
                "CustomPrefabs",
                "Folder containing extracted asset packs or .zip/.fbx/.obj/.blend files. Relative paths resolve inside the DDS_PrefabLoader plugin folder.");

            BlenderExecutablePath = Config.Bind(
                "Loaders",
                "BlenderExecutablePath",
                "",
                "Optional path to blender.exe for loading Blender 3.x-5.x zstd-compressed .blend files. Leave blank to auto-detect.");

            MaxTextureSize = Config.Bind(
                "Rendering",
                "MaxTextureSize",
                1024,
                "Maximum width/height (px) for loaded custom textures to keep VRAM usage low (128..4096).");

            InjectIntoDumpsters = Config.Bind(
                "Gameplay",
                "InjectIntoDumpsters",
                true,
                "Automatically inject loaded custom prefabs into Dumpster Diver Simulator loot tables, heavy item catalogs, and cleaning/repair benches.");

            AutoDiscoverUnknownModels = Config.Bind(
                "Gameplay",
                "AutoDiscoverUnknownModels",
                true,
                "Automatically load any extra .obj, .fbx, or .blend files dropped into CustomPrefabs/ even without a hardcoded catalog entry.");

            QuickOpenKey = Config.Bind(
                "Controls",
                "QuickOpenKey",
                Key.F8,
                "Optional gameplay hotkey to open the Tablet directly to the Prefab Studio app (set to None to open only via Tablet).");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(PrefabLoaderPlugin).Assembly);

            Sprite icon = SpriteAssetLoader.CreateProceduralAppIcon(
                "dds_prefab_studio",
                new Color(0.18f, 0.72f, 0.88f, 1f),
                new Color(0.06f, 0.22f, 0.34f, 1f),
                new Color(0.92f, 0.98f, 1f, 1f),
                "briefcase");

            PhoneAppRegistry.RegisterApp(new PhoneAppDef
            {
                Id = "dds_prefab_loader",
                Label = "Prefabs",
                AccentColor = new Color(0.18f, 0.72f, 0.88f, 1f),
                IconSprite = icon,
                ShowBadgeDot = () => PrefabRegistry.IsLoaded && PrefabRegistry.All.Count > 0,
                BadgeColor = new Color(0.22f, 0.88f, 0.66f, 1f),
                OnClick = () => PhonePrefabLoaderUI.Get().Open()
            });

            HotkeyManager.Register(
                "dds_prefabloader_toggle",
                () => QuickOpenKey.Value,
                () => PhonePrefabLoaderUI.Get().ToggleInTablet(),
                () => QuickOpenKey.Value != Key.None && ModalFocusManager.IsInGameplayScene);

            SceneManager.sceneLoaded += OnSceneLoaded;

            Logger.LogInfo($"{PluginName} v{PluginVersion} initialized. Prefabs folder: {GetResolvedPrefabsFolder()}");
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!PrefabRegistry.IsLoaded)
            {
                PrefabRegistry.LoadAll(forceReload: false);
            }
            else
            {
                PrefabRegistry.TryInjectIntoGameCatalogs();
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            HotkeyManager.Unregister("dds_prefabloader_toggle");
            _harmony?.UnpatchSelf();
        }

        public static string GetResolvedPrefabsFolder()
        {
            string configured = CustomPrefabsFolder != null ? CustomPrefabsFolder.Value : "CustomPrefabs";
            if (string.IsNullOrWhiteSpace(configured)) configured = "CustomPrefabs";
            if (Path.IsPathRooted(configured)) return configured;

            string pluginDir = Path.GetDirectoryName(typeof(PrefabLoaderPlugin).Assembly.Location) ?? AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(pluginDir, configured);
        }
    }
}
