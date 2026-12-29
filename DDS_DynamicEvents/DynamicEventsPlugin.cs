using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using DDS_DynamicEvents.Core;
using DDS_DynamicEvents.UI;
using DDS_ModFramework;
using DDS_ModFramework.Assets;
using DDS_ModFramework.Input;
using DDS_ModFramework.Phone;
using DDS_ModFramework.Save;
using DDS_ModFramework.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DDS_DynamicEvents
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(FrameworkPlugin.PluginGuid, BepInDependency.DependencyFlags.HardDependency)]
    public sealed class DynamicEventsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.dds.dynamicevents";
        public const string PluginName = "DDS Dynamic Events";
        public const string PluginVersion = "1.1.0";

        public static DynamicEventsPlugin Instance { get; private set; }
        public static ManualLogSource Log => Instance != null ? Instance.Logger : null;

        public static ConfigEntry<Key> QuickOpenKey { get; private set; }
        public static ConfigEntry<float> DailyEventChance { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;

            QuickOpenKey = Config.Bind("Controls", "QuickOpenKey", Key.F2,
                "Optional gameplay hotkey to open the Tablet directly to the Events+ app (set to None to open only via Tablet).");
            DailyEventChance = Config.Bind("Events", "DailyEventChance", 0.65f,
                "Chance (0.0 to 1.0) for a dynamic town event to roll on each new day.");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(DynamicEventsPlugin).Assembly);

            DynamicEventManager.Initialize();

            ModSaveRegistry.Register(
                "dds_dynamic_events",
                DynamicEventManager.CaptureSave,
                DynamicEventManager.RestoreSave,
                DynamicEventManager.ResetState);

            Sprite icon = SpriteAssetLoader.CreateProceduralAppIcon(
                "dds_events_plus",
                new Color(0.95f, 0.56f, 0.14f, 1f),
                new Color(0.68f, 0.20f, 0.16f, 1f),
                new Color(1f, 0.96f, 0.78f, 1f),
                "bolt");

            PhoneAppRegistry.RegisterApp(new PhoneAppDef
            {
                Id = "dds_dynamic_events",
                Label = "Events+",
                AccentColor = new Color(0.94f, 0.56f, 0.16f, 1f),
                IconSprite = icon,
                ShowBadgeDot = () => DynamicEventManager.HasActiveEvent,
                BadgeColor = new Color(0.20f, 0.90f, 0.62f, 1f),
                OnClick = () => PhoneDynamicEventsUI.Get().Open()
            });

            HotkeyManager.Register(
                "dds_dyn_events_toggle",
                () => QuickOpenKey.Value,
                () => PhoneDynamicEventsUI.Get().ToggleInTablet(),
                () => QuickOpenKey.Value != Key.None && ModalFocusManager.IsInGameplayScene);

            var clockGo = new GameObject("DDS_DynamicEvents_Clock");
            DontDestroyOnLoad(clockGo);
            clockGo.AddComponent<DynamicEventsClockBehaviour>();

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded as native Tablet app 'Events+'.");
        }

        private void OnDestroy()
        {
            HotkeyManager.Unregister("dds_dyn_events_toggle");
            _harmony?.UnpatchSelf();
        }
    }

    internal sealed class DynamicEventsClockBehaviour : MonoBehaviour
    {
        private void Update()
        {
            if (ModalFocusManager.IsInGameplayScene)
            {
                DynamicEventManager.Tick();
            }
        }
    }
}
