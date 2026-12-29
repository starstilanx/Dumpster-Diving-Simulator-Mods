using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using DDS.Phone;
using DDS_ModFramework;
using DDS_ModFramework.Assets;
using DDS_ModFramework.Input;
using DDS_ModFramework.Phone;
using DDS_ModFramework.Save;
using DDS_ModFramework.UI;
using DDS_StorageWars.Core;
using DDS_StorageWars.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DDS_StorageWars
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(FrameworkPlugin.PluginGuid, BepInDependency.DependencyFlags.HardDependency)]
    public sealed class StorageWarsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.dds.storagewars";
        public const string PluginName = "DDS StorageWars Expanded";
        public const string PluginVersion = "1.1.0";

        public static StorageWarsPlugin Instance { get; private set; }
        public static ManualLogSource Log => Instance != null ? Instance.Logger : null;

        public static ConfigEntry<Key> QuickOpenKey { get; private set; }
        public static ConfigEntry<int> ExtraDailyAuctions { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;

            QuickOpenKey = Config.Bind("Controls", "QuickOpenKey", Key.F5,
                "Optional gameplay hotkey to open the Tablet directly to the Auction+ app (set to None to open only via Tablet).");
            ExtraDailyAuctions = Config.Bind("Auctions", "ExtraDailyAuctions", 2,
                "Extra daily storage auctions added to the town schedule.");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(StorageWarsPlugin).Assembly);

            ModSaveRegistry.Register(
                "dds_storage_wars",
                StorageWarsManager.CaptureSave,
                StorageWarsManager.RestoreSave,
                StorageWarsManager.ResetState);

            Sprite icon = SpriteAssetLoader.CreateProceduralAppIcon(
                "dds_auction_plus",
                new Color(0.88f, 0.66f, 0.16f, 1f),
                new Color(0.42f, 0.24f, 0.08f, 1f),
                new Color(1f, 0.98f, 0.86f, 1f),
                "gavel");

            PhoneAppRegistry.RegisterApp(new PhoneAppDef
            {
                Id = "dds_storage_wars",
                Label = "Auction+",
                AccentColor = new Color(0.88f, 0.66f, 0.18f, 1f),
                IconSprite = icon,
                ShowBadgeDot = () => StorageAuction.Instance != null && StorageAuction.Instance.IsLive,
                BadgeColor = new Color(0.95f, 0.30f, 0.30f, 1f),
                OnClick = () => PhoneStorageWarsUI.Get().Open()
            });

            HotkeyManager.Register(
                "dds_storagewars_toggle",
                () => QuickOpenKey.Value,
                () => PhoneStorageWarsUI.Get().ToggleInTablet(),
                () => QuickOpenKey.Value != Key.None && ModalFocusManager.IsInGameplayScene);

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded as native Tablet app 'Auction+'.");
        }

        private void OnDestroy()
        {
            HotkeyManager.Unregister("dds_storagewars_toggle");
            _harmony?.UnpatchSelf();
        }
    }
}
