using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace DDS_MusicExpansion.Core
{
    [Serializable]
    public sealed class MusicCacheManifest
    {
        public int version = 1;
        public string rootFolder = "";
        public List<CachedTrackEntry> tracks = new List<CachedTrackEntry>();
        public List<CachedCoverEntry> covers = new List<CachedCoverEntry>();
    }

    [Serializable]
    public sealed class CachedTrackEntry
    {
        public string relativePath = "";
        public long fileSize;
        public long lastWriteUtcTicks;
        public string title = "";
        public float durationSeconds;
    }

    [Serializable]
    public sealed class CachedCoverEntry
    {
        public string relativePath = "";
        public long fileSize;
        public long lastWriteUtcTicks;
        public string cachedPngName = "";
    }

    internal static class MusicDiskCache
    {
        private const int CurrentVersion = 1;
        private const string ManifestFileName = "music_cache.json";
        private const string CoversSubDir = "covers";

        public static string GetCacheDirectory()
        {
            string pluginDir = MusicExpansionPlugin.Instance != null &&
                               MusicExpansionPlugin.Instance.Info != null &&
                               !string.IsNullOrEmpty(MusicExpansionPlugin.Instance.Info.Location)
                ? Path.GetDirectoryName(MusicExpansionPlugin.Instance.Info.Location)
                : BepInEx.Paths.PluginPath;

            return Path.Combine(pluginDir ?? BepInEx.Paths.PluginPath, "Cache");
        }

        public static string GetCoversDirectory()
        {
            return Path.Combine(GetCacheDirectory(), CoversSubDir);
        }

        public static MusicCacheManifest LoadManifest(string rootFolder)
        {
            try
            {
                string path = Path.Combine(GetCacheDirectory(), ManifestFileName);
                if (!File.Exists(path))
                {
                    return new MusicCacheManifest { version = CurrentVersion, rootFolder = rootFolder ?? "" };
                }

                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new MusicCacheManifest { version = CurrentVersion, rootFolder = rootFolder ?? "" };
                }

                var manifest = JsonUtility.FromJson<MusicCacheManifest>(json);
                if (manifest == null || manifest.version != CurrentVersion)
                {
                    return new MusicCacheManifest { version = CurrentVersion, rootFolder = rootFolder ?? "" };
                }

                if (manifest.tracks == null) manifest.tracks = new List<CachedTrackEntry>();
                if (manifest.covers == null) manifest.covers = new List<CachedCoverEntry>();
                return manifest;
            }
            catch (Exception ex)
            {
                MusicExpansionPlugin.Log?.LogWarning($"Failed to load music cache manifest (will rebuild): {ex.Message}");
                return new MusicCacheManifest { version = CurrentVersion, rootFolder = rootFolder ?? "" };
            }
        }

        public static void SaveManifest(MusicCacheManifest manifest)
        {
            if (manifest == null) return;
            try
            {
                string cacheDir = GetCacheDirectory();
                Directory.CreateDirectory(cacheDir);
                manifest.version = CurrentVersion;

                string path = Path.Combine(cacheDir, ManifestFileName);
                string tempPath = path + ".tmp";
                string json = JsonUtility.ToJson(manifest, prettyPrint: true);
                File.WriteAllText(tempPath, json, Encoding.UTF8);

                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(tempPath, path);
            }
            catch (Exception ex)
            {
                MusicExpansionPlugin.Log?.LogWarning($"Failed to save music cache manifest: {ex.Message}");
            }
        }

        public static void ClearCache()
        {
            try
            {
                string cacheDir = GetCacheDirectory();
                if (Directory.Exists(cacheDir))
                {
                    Directory.Delete(cacheDir, recursive: true);
                }
            }
            catch (Exception ex)
            {
                MusicExpansionPlugin.Log?.LogWarning($"Failed to clear music cache: {ex.Message}");
            }
        }

        public static string ComputeCoverCacheFileName(string relativePath, long fileSize, long lastWriteUtcTicks)
        {
            string input = $"{relativePath}|{fileSize}|{lastWriteUtcTicks}";
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                var sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }
                return sb + ".png";
            }
        }

        public static void PruneUnusedCoverFiles(HashSet<string> activeFileNames)
        {
            try
            {
                string coversDir = GetCoversDirectory();
                if (!Directory.Exists(coversDir)) return;

                foreach (string file in Directory.GetFiles(coversDir, "*.png"))
                {
                    string name = Path.GetFileName(file);
                    if (!activeFileNames.Contains(name))
                    {
                        try { File.Delete(file); } catch { }
                    }
                }
            }
            catch { }
        }

        public static string GetRelativePathSafe(string rootDir, string fullPath)
        {
            try
            {
                string rootNormalized = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                string fullNormalized = Path.GetFullPath(fullPath);
                if (fullNormalized.StartsWith(rootNormalized, StringComparison.OrdinalIgnoreCase))
                {
                    return fullNormalized.Substring(rootNormalized.Length).Replace('\\', '/');
                }
            }
            catch { }
            return fullPath.Replace('\\', '/');
        }
    }
}
