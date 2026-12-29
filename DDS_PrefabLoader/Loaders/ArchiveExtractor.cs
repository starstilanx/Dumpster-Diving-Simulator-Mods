using System;
using System.IO;
using System.IO.Compression;

namespace DDS_PrefabLoader.Loaders
{
    /// <summary>
    /// Automatically extracts any .zip archives dropped into CustomPrefabs/ (including nested .zip files)
    /// into clean pack subfolders so users can drop new asset packs directly in without manual unzipping.
    /// </summary>
    public static class ArchiveExtractor
    {
        public static void ExtractPendingZips(string customPrefabsRoot)
        {
            if (string.IsNullOrWhiteSpace(customPrefabsRoot) || !Directory.Exists(customPrefabsRoot))
                return;

            string[] zips = Directory.GetFiles(customPrefabsRoot, "*.zip", SearchOption.TopDirectoryOnly);
            foreach (string zipPath in zips)
            {
                try
                {
                    string packName = Path.GetFileNameWithoutExtension(zipPath);
                    string targetDir = Path.Combine(customPrefabsRoot, packName);
                    string stampFile = Path.Combine(targetDir, ".extracted_stamp");
                    var fi = new FileInfo(zipPath);
                    string expectedStamp = $"{fi.Length}|{fi.LastWriteTimeUtc.Ticks}";

                    if (File.Exists(stampFile) && File.ReadAllText(stampFile).Trim() == expectedStamp)
                        continue;

                    Directory.CreateDirectory(targetDir);
                    ExtractZipRecursive(zipPath, targetDir, 0);
                    File.WriteAllText(stampFile, expectedStamp);
                    PrefabLoaderPlugin.Log?.LogInfo($"[ArchiveExtractor] Extracted '{Path.GetFileName(zipPath)}' -> '{packName}/'");
                }
                catch (Exception ex)
                {
                    PrefabLoaderPlugin.Log?.LogWarning($"[ArchiveExtractor] Failed to extract '{zipPath}': {ex.Message}");
                }
            }
        }

        private static void ExtractZipRecursive(string zipPath, string destDir, int depth)
        {
            if (depth > 2) return;
            using var archive = ZipFile.OpenRead(zipPath);
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue;

                string safeRel = entry.FullName.Replace('\\', '/').TrimStart('/');
                if (safeRel.Contains("..")) continue;

                string outPath = Path.Combine(destDir, safeRel.Replace('/', Path.DirectorySeparatorChar));
                string parent = Path.GetDirectoryName(outPath);
                if (!string.IsNullOrEmpty(parent))
                    Directory.CreateDirectory(parent);

                entry.ExtractToFile(outPath, overwrite: true);

                if (outPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && depth < 2)
                {
                    string nestedDir = Path.Combine(parent ?? destDir, Path.GetFileNameWithoutExtension(outPath));
                    Directory.CreateDirectory(nestedDir);
                    ExtractZipRecursive(outPath, nestedDir, depth + 1);
                }
            }
        }
    }
}
