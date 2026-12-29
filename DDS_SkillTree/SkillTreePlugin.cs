using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using DDS_ModFramework;
using DDS_ModFramework.Assets;
using DDS_ModFramework.Input;
using DDS_ModFramework.Phone;
using DDS_ModFramework.Save;
using DDS_SkillTree.Core;
using DDS_SkillTree.Data;
using DDS_SkillTree.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DDS_SkillTree
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(FrameworkPlugin.PluginGuid, BepInDependency.DependencyFlags.HardDependency)]
    public sealed class SkillTreePlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.dds.skilltree";
        public const string PluginName = "DDS Skill Tree";
        public const string PluginVersion = "1.0.0";

        public static SkillTreePlugin Instance { get; private set; }
        public static ManualLogSource Log => Instance != null ? Instance.Logger : null;

        public static ConfigEntry<Key> ToggleKey { get; private set; }
        public static ConfigEntry<float> XpMultiplier { get; private set; }
        public static ConfigEntry<int> RespecCost { get; private set; }
        public static ConfigEntry<bool> ShowXpHud { get; private set; }

        private void Awake()
        {
            Instance = this;

            ToggleKey = Config.Bind("Controls", "ToggleKey", Key.K, "Hotkey to open/close the Skill Tree window.");
            XpMultiplier = Config.Bind("Progression", "XpMultiplier", 1.0f, "Global multiplier for all Skill Tree XP earned.");
            RespecCost = Config.Bind("Progression", "RespecCost", 250, "In-game cash cost to reset and refund all Skill Points (0 = free).");
            ShowXpHud = Config.Bind("UI", "ShowXpHud", true, "Show a brief XP bar popup when earning Skill XP.");

            // Initialize core XP + Modifier systems
            ExperienceManager.Initialize();

            // Register per-slot save persistence through DDS_ModFramework
            ModSaveRegistry.Register(
                "skilltree",
                ExperienceManager.CaptureSave,
                ExperienceManager.RestoreSave,
                ExperienceManager.ResetState
            );

            // Register Phone/Tablet App icon through DDS_ModFramework
            Sprite appIcon = SpriteAssetLoader.LoadEmbeddedSprite(typeof(SkillTreePlugin).Assembly, "app_skills.png");
            PhoneAppRegistry.RegisterApp(new PhoneAppDef
            {
                Id = "dds_skilltree",
                Label = "Skills",
                AccentColor = new Color(0.94f, 0.75f, 0.23f, 1f),
                IconSprite = appIcon,
                ShowBadgeDot = () => ExperienceManager.UnspentPoints > 0,
                BadgeColor = new Color(0.22f, 0.85f, 0.55f, 1f),
                OnClick = () => SkillTreeUI.Ensure().Toggle()
            });

            // Register Hotkey through DDS_ModFramework
            HotkeyManager.Register(
                "dds_skilltree_toggle",
                () => ToggleKey.Value,
                () => SkillTreeUI.Ensure().Toggle()
            );

            // Escape closes Skill Tree if open
            HotkeyManager.Register(
                "dds_skilltree_escape",
                () => Key.Escape,
                () =>
                {
                    if (SkillTreeUI.Instance != null && SkillTreeUI.Instance.IsOpen)
                        SkillTreeUI.Instance.Close();
                },
                () => SkillTreeUI.Instance != null && SkillTreeUI.Instance.IsOpen
            );

            // Create subtle XP HUD popup widget
            XpHudWidget.Ensure();

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded with {SkillTreeCatalog.AllNodes.Count} skill nodes across 6 categories.");
        }
    }
}
