using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using DDS_ModFramework;
using DDS_ModFramework.Assets;
using DDS_ModFramework.Input;
using DDS_ModFramework.Phone;
using DDS_ModFramework.Save;
using DDS_ModFramework.UI;
using DDS_ScrapMarketTicker.Core;
using DDS_ScrapMarketTicker.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DDS_ScrapMarketTicker
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(FrameworkPlugin.PluginGuid, BepInDependency.DependencyFlags.HardDependency)]
    public sealed class ScrapMarketTickerPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.dds.scrapmarketticker";
        public const string PluginName = "DDS ScrapCrypto & Stock Ticker";
        public const string PluginVersion = "1.1.0";

        public static ScrapMarketTickerPlugin Instance { get; private set; }
        public static ManualLogSource Log => Instance != null ? Instance.Logger : null;

        public static ConfigEntry<Key> QuickOpenKey { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;

            QuickOpenKey = Config.Bind("Controls", "QuickOpenKey", Key.F4,
                "Optional gameplay hotkey to open the Tablet directly to the ScrapEx app (set to None to open only via Tablet).");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(ScrapMarketTickerPlugin).Assembly);

            ScrapMarketEngine.Initialize();

            // Lightweight background clock runner (no overlay canvas, never touches menus)
            var clockGo = new GameObject("DDS_ScrapMarket_Clock");
            DontDestroyOnLoad(clockGo);
            clockGo.AddComponent<ScrapMarketClockBehaviour>();

            ModSaveRegistry.Register(
                "dds_scrap_ticker",
                ScrapMarketEngine.CaptureSave,
                ScrapMarketEngine.RestoreSave,
                ScrapMarketEngine.ResetState);

            Sprite icon = SpriteAssetLoader.CreateProceduralAppIcon(
                "dds_scrapex",
                new Color(0.12f, 0.52f, 0.86f, 1f),
                new Color(0.08f, 0.18f, 0.36f, 1f),
                new Color(0.32f, 0.96f, 0.74f, 1f),
                "chart");

            PhoneAppRegistry.RegisterApp(new PhoneAppDef
            {
                Id = "dds_scrap_ticker",
                Label = "ScrapEx",
                AccentColor = new Color(0.14f, 0.56f, 0.88f, 1f),
                IconSprite = icon,
                ShowBadgeDot = () => ScrapMarketEngine.GetTotalPortfolioValue() > 0f,
                BadgeColor = new Color(0.24f, 0.88f, 0.62f, 1f),
                OnClick = () => PhoneScrapExUI.Get().Open()
            });

            HotkeyManager.Register(
                "dds_scrapex_toggle",
                () => QuickOpenKey.Value,
                () => PhoneScrapExUI.Get().ToggleInTablet(),
                () => QuickOpenKey.Value != Key.None && ModalFocusManager.IsInGameplayScene);

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded as native Tablet app 'ScrapEx'.");
        }

        private void OnDestroy()
        {
            HotkeyManager.Unregister("dds_scrapex_toggle");
            _harmony?.UnpatchSelf();
        }
    }
}
