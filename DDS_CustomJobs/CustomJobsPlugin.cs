using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using DDS.Jobs;
using DDS_CustomJobs.Core;
using DDS_CustomJobs.UI;
using DDS_ModFramework;
using DDS_ModFramework.Assets;
using DDS_ModFramework.Input;
using DDS_ModFramework.Phone;
using DDS_ModFramework.Save;
using DDS_ModFramework.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DDS_CustomJobs
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(FrameworkPlugin.PluginGuid, BepInDependency.DependencyFlags.HardDependency)]
    public sealed class CustomJobsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.dds.customjobs";
        public const string PluginName = "DDS Custom Jobs";
        public const string PluginVersion = "1.1.0";

        public static CustomJobsPlugin Instance { get; private set; }
        public static ManualLogSource Log => Instance != null ? Instance.Logger : null;
        public static ConfigEntry<Key> QuickOpenKey { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            QuickOpenKey = Config.Bind("Controls", "QuickOpenKey", Key.F3,
                "Optional gameplay hotkey to open the Tablet directly to the SideGigs app (set to None to open only via Tablet).");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(CustomJobsPlugin).Assembly);

            ModSaveRegistry.Register(
                "dds_custom_jobs",
                CustomJobsManager.CaptureSave,
                CustomJobsManager.RestoreSave,
                CustomJobsManager.ResetState);

            Sprite icon = SpriteAssetLoader.CreateProceduralAppIcon(
                "dds_sidegigs",
                new Color(0.14f, 0.72f, 0.62f, 1f),
                new Color(0.08f, 0.34f, 0.42f, 1f),
                new Color(0.95f, 1f, 0.96f, 1f),
                "briefcase");

            PhoneAppRegistry.RegisterApp(new PhoneAppDef
            {
                Id = "dds_custom_jobs",
                Label = "SideGigs",
                AccentColor = new Color(0.16f, 0.74f, 0.62f, 1f),
                IconSprite = icon,
                ShowBadgeDot = () => JobBoardManager.Instance != null && JobBoardManager.Instance.ActiveJob != null && CustomJobsManager.IsCustomJob(JobBoardManager.Instance.ActiveJob.id),
                BadgeColor = new Color(0.94f, 0.75f, 0.23f, 1f),
                OnClick = () => PhoneCustomJobsUI.Get().Open()
            });

            HotkeyManager.Register(
                "dds_customjobs_toggle",
                () => QuickOpenKey.Value,
                () => PhoneCustomJobsUI.Get().ToggleInTablet(),
                () => QuickOpenKey.Value != Key.None && ModalFocusManager.IsInGameplayScene);

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded as native Tablet app 'SideGigs' ({CustomJobsManager.Specs.Count} modules).");
        }

        private void OnDestroy()
        {
            HotkeyManager.Unregister("dds_customjobs_toggle");
            _harmony?.UnpatchSelf();
        }
    }
}
