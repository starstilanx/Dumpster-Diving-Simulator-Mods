using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DDS_ModFramework
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class FrameworkPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.dds.modframework";
        public const string PluginName = "DDS Mod Framework";
        public const string PluginVersion = "1.0.0";

        public static FrameworkPlugin Instance { get; private set; }
        public static ManualLogSource Log => Instance != null ? Instance.Logger : null;

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(FrameworkPlugin).Assembly);

            var runtimeGo = new GameObject("DDS_ModFramework_Runtime");
            DontDestroyOnLoad(runtimeGo);
            runtimeGo.AddComponent<FrameworkRuntimeBehaviour>();

            SceneManager.sceneLoaded += OnSceneLoaded;
            Save.ModSaveRegistry.Initialize();

            Logger.LogInfo($"{PluginName} v{PluginVersion} initialized.");
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            UI.ModalFocusManager.ResetAll();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _harmony?.UnpatchSelf();
        }
    }

    internal sealed class FrameworkRuntimeBehaviour : MonoBehaviour
    {
        private int _lastDay = -1;

        private void Update()
        {
            Input.HotkeyManager.Tick();
            UI.ModalFocusManager.Tick();

            if (TimeOfDay.Instance != null)
            {
                int day = TimeOfDay.Instance.Day;
                if (_lastDay > 0 && day != _lastDay)
                {
                    Events.DDSEvents.RaiseDayChanged(day);
                }
                _lastDay = day;
            }
        }
    }
}
