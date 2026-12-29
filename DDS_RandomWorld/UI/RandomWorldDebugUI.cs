using System.IO;
using DDS_RandomWorld.Core;
using DDS_RandomWorld.Diagnostics;
using DDS_RandomWorld.WorldGen;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DDS_RandomWorld.UI
{
    public sealed class RandomWorldDebugUI : MonoBehaviour
    {
        private static bool _visible;
        private static string _status = "Ready. Open Tablet > World Atlas (or press F8) to preview, save, and visit worlds.";
        private Rect _windowRect = new Rect(20f, 80f, 420f, 280f);
        private string _seedInput = "";

        public static void Toggle()
        {
            _visible = !_visible;
        }

        public static void SetStatus(string msg)
        {
            _status = msg ?? "";
        }

        private void OnGUI()
        {
            if (!_visible) return;
            _windowRect = GUILayout.Window(948271, _windowRect, DrawWindow, "DDS Random World Debug");
        }

        private void DrawWindow(int id)
        {
            var cur = RandomWorldPlugin.CurrentWorld;
            GUILayout.Label($"Scene: {SceneManager.GetActiveScene().name}");
            GUILayout.Label($"Active World: {cur.activeWorldName} (Seed: {cur.seed}, Procedural: {cur.isProceduralWorld})");

            GUILayout.Space(6f);
            if (GUILayout.Button("Open World Atlas in Tablet (F8)"))
            {
                _visible = false;
                PhoneWorldAtlasUI.Get().ToggleInTablet();
            }

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Quick Generate (F7)"))
            {
                if (cur.seed == 0) RandomWorldPlugin.RandomizeSeed();
                SetStatus(ProceduralWorldBuilder.GenerateTown(cur.seed));
            }
            if (GUILayout.Button("Return to Vanilla"))
            {
                SetStatus(ProceduralWorldBuilder.ReturnToVanillaIsland());
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Dump Scene Audit (F9)"))
            {
                string path = SceneAuditDumper.DumpActiveScene();
                SetStatus($"Saved: {Path.GetFileName(path)}");
            }
            if (GUILayout.Button("Inspect Crosshair (F10)"))
            {
                SetStatus(SceneAuditDumper.InspectCrosshairTarget());
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Seed:", GUILayout.Width(42f));
            _seedInput = GUILayout.TextField(_seedInput, GUILayout.Width(130f));
            if (GUILayout.Button("Set"))
            {
                if (int.TryParse(_seedInput, out int parsed))
                {
                    cur.seed = parsed;
                    cur.activeWorldName = WorldNameGenerator.Generate(parsed, (WorldBiome)cur.biome);
                    SetStatus($"Seed set to {parsed}");
                }
            }
            if (GUILayout.Button("Random"))
            {
                RandomWorldPlugin.RandomizeSeed();
                _seedInput = cur.seed.ToString();
                SetStatus($"Randomized seed: {_seedInput}");
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label(_status);
            GUI.DragWindow(new Rect(0, 0, 10000, 24));
        }
    }
}
