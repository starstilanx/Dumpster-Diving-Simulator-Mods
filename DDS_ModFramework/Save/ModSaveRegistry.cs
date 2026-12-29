using System;
using System.Collections.Generic;
using System.IO;
using DDS.SaveSystem;
using UnityEngine;

namespace DDS_ModFramework.Save
{
    /// <summary>
    /// Per-slot sidecar JSON persistence for any DDS mod.
    /// Files are stored alongside DDS saves as slot{N}_{modId}.json with .bak backup safety.
    /// </summary>
    public static class ModSaveRegistry
    {
        private interface ISaveHandler
        {
            string ModId { get; }
            string CaptureJson();
            void RestoreJson(string json);
            void ResetState();
        }

        private sealed class SaveHandler<T> : ISaveHandler where T : class, new()
        {
            public string ModId { get; }
            private readonly Func<T> _capture;
            private readonly Action<T> _restore;
            private readonly Action _reset;

            public SaveHandler(string modId, Func<T> capture, Action<T> restore, Action reset)
            {
                ModId = modId;
                _capture = capture;
                _restore = restore;
                _reset = reset;
            }

            public string CaptureJson()
            {
                T data = _capture != null ? _capture() : new T();
                return JsonUtility.ToJson(data ?? new T(), prettyPrint: true);
            }

            public void RestoreJson(string json)
            {
                T data = string.IsNullOrWhiteSpace(json) ? new T() : JsonUtility.FromJson<T>(json);
                _restore?.Invoke(data ?? new T());
            }

            public void ResetState()
            {
                _reset?.Invoke();
            }
        }

        private static readonly Dictionary<string, ISaveHandler> _handlers = new Dictionary<string, ISaveHandler>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        internal static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            SaveManager.Saved -= OnGameSaved;
            SaveManager.Saved += OnGameSaved;
        }

        public static void Register<T>(string modId, Func<T> capture, Action<T> restore, Action reset) where T : class, new()
        {
            if (string.IsNullOrWhiteSpace(modId))
                throw new ArgumentException("modId cannot be empty.", nameof(modId));

            string safeId = SanitizeId(modId);
            _handlers[safeId] = new SaveHandler<T>(safeId, capture, restore, reset);
        }

        public static void SaveAllForSlot(int slot)
        {
            if (slot < 0) return;

            foreach (var handler in _handlers.Values)
            {
                try
                {
                    string path = GetSidecarPath(slot, handler.ModId);
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                    string json = handler.CaptureJson();
                    if (File.Exists(path))
                    {
                        File.Copy(path, path + ".bak", overwrite: true);
                    }
                    File.WriteAllText(path, json);
                }
                catch (Exception ex)
                {
                    FrameworkPlugin.Log?.LogError($"[ModSaveRegistry] Failed to save '{handler.ModId}' for slot {slot + 1}: {ex}");
                }
            }
        }

        public static void LoadAllForSlot(int slot)
        {
            if (slot < 0)
            {
                ResetAll();
                return;
            }

            foreach (var handler in _handlers.Values)
            {
                try
                {
                    string path = GetSidecarPath(slot, handler.ModId);
                    string bakPath = path + ".bak";
                    string json = null;

                    if (File.Exists(path))
                        json = File.ReadAllText(path);
                    else if (File.Exists(bakPath))
                        json = File.ReadAllText(bakPath);

                    if (!string.IsNullOrWhiteSpace(json))
                        handler.RestoreJson(json);
                    else
                        handler.ResetState();
                }
                catch (Exception ex)
                {
                    FrameworkPlugin.Log?.LogError($"[ModSaveRegistry] Failed to load '{handler.ModId}' for slot {slot + 1}: {ex}");
                    handler.ResetState();
                }
            }
        }

        public static void ResetAll()
        {
            foreach (var handler in _handlers.Values)
            {
                try
                {
                    handler.ResetState();
                }
                catch (Exception ex)
                {
                    FrameworkPlugin.Log?.LogError($"[ModSaveRegistry] Failed to reset '{handler.ModId}': {ex}");
                }
            }
        }

        private static void OnGameSaved()
        {
            if (SaveManager.ActiveSlot >= 0)
            {
                SaveAllForSlot(SaveManager.ActiveSlot);
            }
        }

        private static string GetSidecarPath(int slot, string modId)
        {
            string baseSlotPath = SaveManager.SlotPath(slot);
            string dir = Path.GetDirectoryName(baseSlotPath) ?? Application.persistentDataPath;
            return Path.Combine(dir, $"slot{slot + 1}_{modId}.json");
        }

        private static string SanitizeId(string id)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                id = id.Replace(c, '_');
            return id.Replace('.', '_').Replace(' ', '_');
        }
    }
}
