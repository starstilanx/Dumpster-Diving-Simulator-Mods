using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using DDS.FirstPerson;
using DDS.SaveSystem;
using DDS_ModFramework;
using DDS_ModFramework.Assets;
using DDS_ModFramework.Input;
using DDS_ModFramework.Phone;
using DDS_ModFramework.Save;
using DDS_ModFramework.UI;
using DDS_ModFramework.World;
using DDS_RandomWorld.Core;
using DDS_RandomWorld.Diagnostics;
using DDS_RandomWorld.UI;
using DDS_RandomWorld.WorldGen;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DDS_RandomWorld
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(FrameworkPlugin.PluginGuid, BepInDependency.DependencyFlags.HardDependency)]
    public sealed class RandomWorldPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.dds.randomworld";
        public const string PluginName = "DDS Random World";
        public const string PluginVersion = "0.2.0";

        public static RandomWorldPlugin Instance { get; private set; }
        public static ManualLogSource Log => Instance != null ? Instance.Logger : null;
        public static string PluginDir { get; private set; }

        public static RandomWorldSaveData CurrentWorld { get; private set; } = new RandomWorldSaveData();

        // Configuration
        public ConfigEntry<bool> AutoAuditOnSceneLoad { get; private set; }
        public ConfigEntry<bool> AutoGenerateOnLoad { get; private set; }
        public ConfigEntry<int> DefaultSeed { get; private set; }
        public ConfigEntry<Key> AtlasQuickKey { get; private set; }

        private Harmony _harmony;
        private RandomWorldRuntime _runtime;
        private RandomWorldTravelProvider _travelProvider;

        private void Awake()
        {
            Instance = this;
            PluginDir = Path.GetDirectoryName(Info.Location) ?? Application.persistentDataPath;

            AutoAuditOnSceneLoad = Config.Bind("Diagnostics", "AutoAuditOnSceneLoad", false,
                "Automatically dump AnaSahne scene_audit.txt on first load.");
            AutoGenerateOnLoad = Config.Bind("WorldGen", "AutoGenerateOnLoad", false,
                "Automatically transform AnaSahne into a procedural town on load (or select worlds anytime via Tablet > World Atlas).");
            DefaultSeed = Config.Bind("WorldGen", "DefaultSeed", 0,
                "0 = random seed per new game; non-zero = fixed seed.");
            AtlasQuickKey = Config.Bind("Controls", "AtlasQuickKey", Key.F8,
                "Quick key to open/close the World Atlas directly in the Tablet (set to None to open only via Tablet icon).");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(RandomWorldPlugin).Assembly);

            var go = new GameObject("DDS_RandomWorld_Runtime");
            DontDestroyOnLoad(go);
            _runtime = go.AddComponent<RandomWorldRuntime>();
            go.AddComponent<RandomWorldDebugUI>();

            WorldLibraryManager.EnsureLoaded();

            // 1. Hook into DDS_ModFramework Save System
            ModSaveRegistry.Register(
                "dds_random_world",
                capture: () => CurrentWorld,
                restore: data =>
                {
                    CurrentWorld = data ?? new RandomWorldSaveData();
                    Log?.LogInfo($"[RandomWorld] Restored save data: world='{CurrentWorld.activeWorldName}', seed={CurrentWorld.seed}, procedural={CurrentWorld.isProceduralWorld}");
                },
                reset: () =>
                {
                    int newSeed = DefaultSeed.Value != 0 ? DefaultSeed.Value : (Environment.TickCount & 0x7FFFFFFF);
                    CurrentWorld = new RandomWorldSaveData
                    {
                        generatorVersion = 2,
                        seed = newSeed,
                        isProceduralWorld = false,
                        activeWorldId = "vanilla",
                        activeWorldName = "Vanilla Island"
                    };
                    Log?.LogInfo($"[RandomWorld] Reset world state for new game: defaultSeed={CurrentWorld.seed}");
                });

            // 2. Hook into DDS_ModFramework Tablet App Registry ("World Atlas")
            Sprite atlasIcon = SpriteAssetLoader.CreateProceduralAppIcon(
                "dds_world_atlas",
                new Color(0.16f, 0.72f, 0.66f, 1f),
                new Color(0.06f, 0.24f, 0.36f, 1f),
                new Color(0.92f, 0.99f, 0.98f, 1f),
                "globe");

            PhoneAppRegistry.RegisterApp(new PhoneAppDef
            {
                Id = "dds_world_atlas",
                Label = "World Atlas",
                AccentColor = new Color(0.16f, 0.68f, 0.64f, 1f),
                IconSprite = atlasIcon,
                ShowBadgeDot = () => CurrentWorld.isProceduralWorld,
                BadgeColor = new Color(0.22f, 0.88f, 0.68f, 1f),
                OnClick = () => PhoneWorldAtlasUI.Get().Open()
            });

            // 3. Hook into DDS_ModFramework World Travel Registry
            _travelProvider = new RandomWorldTravelProvider();
            WorldTravelRegistry.RegisterProvider(_travelProvider);

            // 4. Hotkeys
            HotkeyManager.Register("dds_rw_atlas_tablet", () => AtlasQuickKey.Value, () =>
            {
                PhoneWorldAtlasUI.Get().ToggleInTablet();
            }, () => AtlasQuickKey.Value != Key.None && ModalFocusManager.IsInGameplayScene);

            HotkeyManager.Register("dds_rw_generate_now", () => Key.F7, () =>
            {
                if (SceneManager.GetActiveScene().name != GameSession.GameSceneName)
                {
                    RandomWorldDebugUI.SetStatus("Load into AnaSahne first!");
                    return;
                }
                if (CurrentWorld.seed == 0) RandomizeSeed();
                string msg = ProceduralWorldBuilder.GenerateTown(CurrentWorld.seed);
                RandomWorldDebugUI.SetStatus(msg);
            });

            HotkeyManager.Register("dds_rw_dump_audit", () => Key.F9, () =>
            {
                string path = SceneAuditDumper.DumpActiveScene();
                RandomWorldDebugUI.SetStatus($"Audit saved: {Path.GetFileName(path)}");
            });

            HotkeyManager.Register("dds_rw_inspect_target", () => Key.F10, () =>
            {
                string summary = SceneAuditDumper.InspectCrosshairTarget();
                RandomWorldDebugUI.SetStatus(summary);
            });

            SceneManager.sceneLoaded += OnSceneLoaded;

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded as native Tablet app 'World Atlas'. Hotkeys: F8=World Atlas, F7=Quick Generate, F9=Audit, F10=Inspect.");
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            WorldTravelRegistry.UnregisterProvider(_travelProvider);
            HotkeyManager.Unregister("dds_rw_atlas_tablet");
            HotkeyManager.Unregister("dds_rw_generate_now");
            HotkeyManager.Unregister("dds_rw_dump_audit");
            HotkeyManager.Unregister("dds_rw_inspect_target");
            _harmony?.UnpatchSelf();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;

            ProceduralWorldBuilder.ClearSceneCache();
            ProceduralPhoneMapUpdater.ClearCache();

            if (scene.name == GameSession.GameSceneName)
            {
                if (AutoAuditOnSceneLoad.Value)
                    _runtime.ScheduleAutoAudit();

                if (ProceduralWorldBuilder.PendingVanillaSpawnReset)
                {
                    ProceduralWorldBuilder.PendingVanillaSpawnReset = false;
                    _runtime.ScheduleVanillaSafeSpawn();
                }
                else if (AutoGenerateOnLoad.Value || CurrentWorld.isProceduralWorld)
                {
                    _runtime.ScheduleAutoGenerate();
                }
            }
        }

        public static void RandomizeSeed()
        {
            CurrentWorld.seed = new System.Random(Environment.TickCount ^ Guid.NewGuid().GetHashCode()).Next(100000, 99999999);
            CurrentWorld.activeWorldName = WorldNameGenerator.Generate(CurrentWorld.seed, (WorldBiome)CurrentWorld.biome);
            Log?.LogInfo($"[RandomWorld] New seed: {CurrentWorld.seed} ({CurrentWorld.activeWorldName})");
        }
    }

    internal sealed class RandomWorldTravelProvider : IWorldTravelProvider
    {
        public WorldSummary ActiveWorld
        {
            get
            {
                var bp = RandomWorldPlugin.CurrentWorld.ToActiveBlueprint();
                return ToSummary(bp);
            }
        }

        public IReadOnlyList<WorldSummary> GetSavedWorlds()
        {
            var list = new List<WorldSummary> { ToSummary(WorldBlueprintDefaults.CreateVanilla()) };
            list.AddRange(WorldLibraryManager.SavedWorlds.Select(ToSummary));
            return list;
        }

        public bool VisitWorldById(string worldId, out string message)
        {
            var bp = WorldLibraryManager.FindById(worldId);
            if (bp == null)
            {
                message = $"World '{worldId}' not found.";
                return false;
            }

            message = ProceduralWorldBuilder.VisitWorld(bp);
            return true;
        }

        public void OpenWorldSelectorInTablet()
        {
            PhoneWorldAtlasUI.Get().ToggleInTablet();
        }

        private static WorldSummary ToSummary(WorldBlueprint bp)
        {
            return new WorldSummary
            {
                Id = bp.id,
                Name = bp.name,
                Subtitle = bp.GetSubtitle(),
                Seed = bp.seed,
                IsVanilla = bp.isVanilla
            };
        }
    }

    internal sealed class RandomWorldRuntime : MonoBehaviour
    {
        private bool _autoAuditedThisSession;

        public void ScheduleAutoAudit()
        {
            if (_autoAuditedThisSession) return;
            _autoAuditedThisSession = true;
            StartCoroutine(AutoAuditRoutine());
        }

        private IEnumerator AutoAuditRoutine()
        {
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(2.0f);

            string path = SceneAuditDumper.DumpActiveScene();
            RandomWorldDebugUI.SetStatus($"Auto-audit saved: {Path.GetFileName(path)}");
        }

        public void ScheduleAutoGenerate()
        {
            StartCoroutine(AutoGenerateRoutine());
        }

        private IEnumerator AutoGenerateRoutine()
        {
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(1.5f);

            if (RandomWorldPlugin.CurrentWorld.seed == 0)
                RandomWorldPlugin.RandomizeSeed();

            var bp = RandomWorldPlugin.CurrentWorld.ToActiveBlueprint();
            if (bp.isVanilla)
            {
                bp = WorldLibraryManager.CreateRandomDraft();
                bp.seed = RandomWorldPlugin.CurrentWorld.seed;
            }

            string msg = ProceduralWorldBuilder.VisitWorld(bp);
            RandomWorldDebugUI.SetStatus(msg);
        }

        public void ScheduleVanillaSafeSpawn()
        {
            StartCoroutine(VanillaSafeSpawnRoutine());
        }

        private IEnumerator VanillaSafeSpawnRoutine()
        {
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(0.8f);

            // Place player safely on Vanilla Island downtown sidewalk so they never spawn inside a hill/water
            FirstPersonController fpc = FindFirstObjectByType<FirstPersonController>(FindObjectsInactive.Include);
            if (fpc != null)
            {
                Terrain ter = Terrain.activeTerrain;
                Vector3 basePos = new Vector3(21.1f, 0.5f, 207.7f);
                if (ter != null)
                    basePos.y = ter.SampleHeight(basePos) + ter.transform.position.y + 1.1f;

                CharacterController cc = fpc.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                fpc.transform.position = basePos;
                if (cc != null) cc.enabled = true;
            }

            try { ScreenToast.Show("Arrived back at Vanilla Island!", ScreenToast.Tone.Done); } catch { }
        }
    }
}
