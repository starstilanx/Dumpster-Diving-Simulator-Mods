using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using DDS_BlackMarket.Core;
using DDS_BlackMarket.UI;
using DDS_ModFramework;
using DDS_ModFramework.Assets;
using DDS_ModFramework.Input;
using DDS_ModFramework.Phone;
using DDS_ModFramework.Save;
using DDS_ModFramework.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DDS_BlackMarket
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(FrameworkPlugin.PluginGuid, BepInDependency.DependencyFlags.HardDependency)]
    public sealed class BlackMarketPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.dds.blackmarket";
        public const string PluginName = "DDS Black Market (ShadowNet)";
        public const string PluginVersion = "1.1.0";

        public static BlackMarketPlugin Instance { get; private set; }
        public static ManualLogSource Log => Instance != null ? Instance.Logger : null;

        public static ConfigEntry<Key> QuickOpenKey { get; private set; }
        public static ConfigEntry<bool> AllowDaytimeAccess { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;

            QuickOpenKey = Config.Bind("Controls", "QuickOpenKey", Key.F6,
                "Optional gameplay hotkey to open the Tablet directly to the ShadowNet app (set to None to open only via Tablet).");
            AllowDaytimeAccess = Config.Bind("Access", "AllowDaytimeAccess", false,
                "When true, ShadowNet is accessible 24/7 even below Rank 3.");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(BlackMarketPlugin).Assembly);

            BlackMarketManager.Initialize();

            ModSaveRegistry.Register(
                "dds_black_market",
                BlackMarketManager.CaptureSave,
                BlackMarketManager.RestoreSave,
                BlackMarketManager.ResetState);

            Sprite icon = SpriteAssetLoader.CreateProceduralAppIcon(
                "dds_shadownet",
                new Color(0.56f, 0.22f, 0.88f, 1f),
                new Color(0.14f, 0.06f, 0.24f, 1f),
                new Color(0.96f, 0.82f, 1f, 1f),
                "mask");

            PhoneAppRegistry.RegisterApp(new PhoneAppDef
            {
                Id = "dds_black_market",
                Label = "ShadowNet",
                AccentColor = new Color(0.58f, 0.24f, 0.88f, 1f),
                IconSprite = icon,
                ShowBadgeDot = () => BlackMarketManager.IsMarketOpen,
                BadgeColor = new Color(0.84f, 0.32f, 1f, 1f),
                OnClick = () => PhoneBlackMarketUI.Get().Open()
            });

            HotkeyManager.Register(
                "dds_blackmarket_toggle",
                () => QuickOpenKey.Value,
                () => PhoneBlackMarketUI.Get().ToggleInTablet(),
                () => QuickOpenKey.Value != Key.None && ModalFocusManager.IsInGameplayScene);

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded as native Tablet app 'ShadowNet'.");
        }

        private void OnDestroy()
        {
            HotkeyManager.Unregister("dds_blackmarket_toggle");
            _harmony?.UnpatchSelf();
        }
    }
}
