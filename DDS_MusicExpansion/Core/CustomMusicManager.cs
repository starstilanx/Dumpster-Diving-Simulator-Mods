using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using DDS_ModFramework.Assets;
using DDS_ModFramework.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;

namespace DDS_MusicExpansion.Core
{
    public sealed class CustomMusicManager : MonoBehaviour
    {
        public const string CustomGenreKey = "__DDS_Custom__";
        public static readonly Color CustomAccent = new Color(0.95f, 0.58f, 0.20f, 1f);
        private const int MaxCoverSize = 256;

        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp3", ".ogg", ".wav", ".aif", ".aiff"
        };

        private static readonly string[] CoverFileNames =
        {
            "cover.png", "cover.jpg", "cover.jpeg",
            "folder.png", "folder.jpg", "folder.jpeg",
            "artwork.png", "artwork.jpg", "artwork.jpeg"
        };

        private static readonly Regex LeadingTrackNumberRegex = new Regex(@"^\s*\d{1,3}\s*[-._)]\s*", RegexOptions.Compiled);

        private static readonly FieldInfo InstField = AccessTools.Field(typeof(MuzikCalar), "_inst");
        private static readonly FieldInfo SrcField = AccessTools.Field(typeof(MuzikCalar), "src");
        private static readonly FieldInfo KuyrukField = AccessTools.Field(typeof(MuzikCalar), "kuyruk");
        private static readonly FieldInfo SiraField = AccessTools.Field(typeof(MuzikCalar), "sira");
        private static readonly FieldInfo BasladiField = AccessTools.Field(typeof(MuzikCalar), "basladi");
        private static readonly FieldInfo DurduField = AccessTools.Field(typeof(MuzikCalar), "durdu");
        private static readonly MethodInfo BildirMethod = AccessTools.Method(typeof(MuzikCalar), "Bildir");

        private static CustomMusicManager _instance;
        private static AudioClip _lazySentinelClip;

        private sealed class TrackRecord
        {
            public MuzikKatalog.Album Album;
            public int TrackIndex;
            public string FullPath;
            public string RelativePath;
            public long FileSize;
            public long LastWriteUtcTicks;
            public string Title;
            public float DurationSeconds;
            public AudioClip LoadedClip;
            public bool IsLoading;
        }

        private readonly List<MuzikKatalog.Album> _loadedAlbums = new List<MuzikKatalog.Album>();
        private readonly Dictionary<MuzikKatalog.Album, List<TrackRecord>> _albumTracks = new Dictionary<MuzikKatalog.Album, List<TrackRecord>>();
        private readonly Dictionary<MuzikKatalog.Album, Sprite> _albumCovers = new Dictionary<MuzikKatalog.Album, Sprite>();
        private readonly List<UnityEngine.Object> _ownedCoverAssets = new List<UnityEngine.Object>();
        private readonly LinkedList<TrackRecord> _lruLoadedClips = new LinkedList<TrackRecord>();

        private Coroutine _scanCoroutine;
        private Coroutine _playLoadCoroutine;
        private Coroutine _preloadCoroutine;
        private int _playRequestVersion;
        private bool _hasScannedOnce;

        public static CustomMusicManager Instance => _instance;
        public static bool HasScannedOnce => _instance != null && _instance._hasScannedOnce;
        public static bool IsScanning { get; private set; }
        public static bool IsLoadingTrack { get; private set; }
        public static int ScanCompletedFiles { get; private set; }
        public static int ScanTotalFiles { get; private set; }
        public static int ScanFailedFiles { get; private set; }
        public static int CacheHitCount { get; private set; }

        public static int CustomAlbumCount => _instance != null ? _instance._loadedAlbums.Count : 0;

        public static int CustomTrackCount
        {
            get
            {
                if (_instance == null) return 0;
                int total = 0;
                for (int i = 0; i < _instance._loadedAlbums.Count; i++)
                {
                    total += _instance._loadedAlbums[i].parcalar?.Length ?? 0;
                }
                return total;
            }
        }

        public static event Action StateChanged;

        public static string LocalizedSectionName => Loc.Language == "tr" ? "Özel Müzik" : "Custom Music";

        public static AudioClip LazySentinelClip
        {
            get
            {
                if (_lazySentinelClip == null)
                {
                    _lazySentinelClip = AudioClip.Create("DDS_LazySentinel", 1, 1, 44100, stream: false);
                    _lazySentinelClip.hideFlags = HideFlags.HideAndDontSave;
                }
                return _lazySentinelClip;
            }
        }

        public static bool IsLazySentinel(AudioClip clip)
        {
            return clip != null && _lazySentinelClip != null && ReferenceEquals(clip, _lazySentinelClip);
        }

        public static void EnsureInitialized()
        {
            if (_instance != null) return;

            var go = new GameObject("DDS_MusicExpansion_Manager");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<CustomMusicManager>();
            _instance.EnsureMusicFolderExists();

            if (MusicExpansionPlugin.AutoScanOnStartup == null || MusicExpansionPlugin.AutoScanOnStartup.Value)
            {
                _instance.TriggerScan(showToast: false, forceFullRebuild: false);
            }
        }

        public static bool IsCustomAlbum(MuzikKatalog.Album album)
        {
            return album != null && string.Equals(album.tur, CustomGenreKey, StringComparison.Ordinal);
        }

        public static bool TryGetCover(MuzikKatalog.Album album, out Sprite sprite)
        {
            sprite = null;
            if (_instance == null || album == null) return false;
            return _instance._albumCovers.TryGetValue(album, out sprite) && sprite != null;
        }

        public static float GetTrackDuration(MuzikKatalog.Album album, int trackIndex)
        {
            if (album == null || trackIndex < 0) return 0f;
            if (_instance != null && _instance._albumTracks.TryGetValue(album, out var list) && trackIndex < list.Count)
            {
                var rec = list[trackIndex];
                if (rec.LoadedClip != null) return rec.LoadedClip.length;
                if (rec.DurationSeconds > 0f) return rec.DurationSeconds;
            }

            if (album.parcalar != null && trackIndex < album.parcalar.Length)
            {
                var clip = album.parcalar[trackIndex];
                if (clip != null && !IsLazySentinel(clip)) return clip.length;
            }
            return 0f;
        }

        public static float GetAlbumDuration(MuzikKatalog.Album album)
        {
            if (album == null || album.parcalar == null) return 0f;
            float sum = 0f;
            for (int i = 0; i < album.parcalar.Length; i++)
            {
                sum += GetTrackDuration(album, i);
            }
            return sum;
        }

        public static void RequestRescan(bool showToast = true, bool forceFullRebuild = false)
        {
            EnsureInitialized();
            _instance.TriggerScan(showToast, forceFullRebuild);
        }

        public static void ClearCacheAndRescan()
        {
            EnsureInitialized();
            MusicDiskCache.ClearCache();
            _instance.TriggerScan(showToast: true, forceFullRebuild: true);
        }

        public static void OpenMusicFolder()
        {
            EnsureInitialized();
            string dir = _instance.EnsureMusicFolderExists();
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = dir,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MusicExpansionPlugin.Log?.LogWarning($"Failed to open CustomMusic folder '{dir}': {ex.Message}");
                DDSUIKit.Toast($"Folder: {dir}", ScreenToast.Tone.Info);
            }
        }

        public static void SyncIntoCatalog(MuzikKatalog catalog)
        {
            if (_instance == null || catalog == null) return;
            _instance.InjectIntoCatalog(catalog);
        }

        /// <summary>
        /// Cancels any pending lazy track load (e.g., when switching to a vanilla or already-loaded track).
        /// </summary>
        public static void CancelPendingLazyPlay()
        {
            if (_instance == null) return;
            _instance._playRequestVersion++;
            if (_instance._playLoadCoroutine != null)
            {
                _instance.StopCoroutine(_instance._playLoadCoroutine);
                _instance._playLoadCoroutine = null;
            }
            IsLoadingTrack = false;
        }

        /// <summary>
        /// Called when MuzikCalar starts playing an already-loaded custom track so LRU & next-track preloading stay fresh.
        /// </summary>
        public static void NotifyCustomTrackStarted(MuzikCalar player, MuzikKatalog.Album album, int trackIndex)
        {
            if (_instance == null || album == null) return;
            if (_instance._albumTracks.TryGetValue(album, out var list) && trackIndex >= 0 && trackIndex < list.Count)
            {
                _instance.TouchLru(list[trackIndex]);
            }
            _instance.StartPreloadNextInQueue(player);
        }

        /// <summary>
        /// Asynchronously loads a lazy custom track on demand and begins playing it in MuzikCalar.
        /// </summary>
        public static void RequestPlayLazyTrack(MuzikCalar player, MuzikKatalog.Album album, int trackIndex)
        {
            EnsureInitialized();
            _instance.BeginPlayLazyTrack(player, album, trackIndex);
        }

        private void BeginPlayLazyTrack(MuzikCalar player, MuzikKatalog.Album album, int trackIndex)
        {
            _playRequestVersion++;
            int requestVersion = _playRequestVersion;

            if (_playLoadCoroutine != null)
            {
                StopCoroutine(_playLoadCoroutine);
                _playLoadCoroutine = null;
            }

            if (!_albumTracks.TryGetValue(album, out var list) || trackIndex < 0 || trackIndex >= list.Count)
            {
                IsLoadingTrack = false;
                return;
            }

            _playLoadCoroutine = StartCoroutine(PlayLazyTrackRoutine(player, list[trackIndex], requestVersion));
        }

        private IEnumerator PlayLazyTrackRoutine(MuzikCalar player, TrackRecord record, int requestVersion)
        {
            IsLoadingTrack = true;

            yield return EnsureTrackLoadedRoutine(record);

            if (requestVersion != _playRequestVersion)
            {
                yield break;
            }

            IsLoadingTrack = false;
            _playLoadCoroutine = null;

            if (player == null) yield break;

            var src = SrcField?.GetValue(player) as AudioSource;
            bool durdu = (bool)(DurduField?.GetValue(player) ?? false);

            if (record.LoadedClip != null && src != null)
            {
                TouchLru(record);
                EvictLruIfNeeded(player);

                src.Stop();
                src.clip = record.LoadedClip;
                src.time = 0f;
                BasladiField?.SetValue(player, true);

                if (!durdu)
                {
                    src.Play();
                }

                NotifyUi();
                StartPreloadNextInQueue(player);
            }
            else
            {
                MusicExpansionPlugin.Log?.LogWarning($"Skipping unreadable custom track: {record.FullPath}");
                MuzikCalar.Sonraki();
            }
        }

        private void StartPreloadNextInQueue(MuzikCalar player)
        {
            if (player == null) return;
            try
            {
                var katalog = MuzikCalar.Katalog;
                var kuyruk = KuyrukField?.GetValue(player) as List<MuzikCalar.Parca>;
                int sira = (int)(SiraField?.GetValue(player) ?? 0);
                if (katalog == null || kuyruk == null || kuyruk.Count <= 1) return;

                int nextIdx = (sira + 1) % kuyruk.Count;
                var next = kuyruk[nextIdx];
                if (next.a < 0 || next.a >= katalog.albumler.Count) return;

                var album = katalog.albumler[next.a];
                if (!IsCustomAlbum(album)) return;

                if (_albumTracks.TryGetValue(album, out var list) && next.p >= 0 && next.p < list.Count)
                {
                    var rec = list[next.p];
                    if (rec.LoadedClip == null && !rec.IsLoading)
                    {
                        if (_preloadCoroutine != null)
                        {
                            StopCoroutine(_preloadCoroutine);
                        }
                        _preloadCoroutine = StartCoroutine(PreloadTrackRoutine(player, rec));
                    }
                }
            }
            catch { }
        }

        private IEnumerator PreloadTrackRoutine(MuzikCalar player, TrackRecord record)
        {
            yield return EnsureTrackLoadedRoutine(record);
            if (record.LoadedClip != null)
            {
                TouchLru(record);
                EvictLruIfNeeded(player);
            }
            _preloadCoroutine = null;
        }

        private IEnumerator EnsureTrackLoadedRoutine(TrackRecord record)
        {
            if (record == null) yield break;
            if (record.LoadedClip != null) yield break;

            if (record.IsLoading)
            {
                while (record.IsLoading)
                {
                    yield return null;
                }
                yield break;
            }

            if (!File.Exists(record.FullPath))
            {
                yield break;
            }

            record.IsLoading = true;
            try
            {
                AudioType audioType = GetAudioType(record.FullPath);
                string uri = new Uri(record.FullPath).AbsoluteUri;

                using (UnityWebRequest uwr = UnityWebRequestMultimedia.GetAudioClip(uri, audioType))
                {
                    if (uwr.downloadHandler is DownloadHandlerAudioClip dhac)
                    {
                        dhac.compressed = true;
                    }

                    yield return uwr.SendWebRequest();

                    if (uwr.result == UnityWebRequest.Result.Success)
                    {
                        AudioClip clip = DownloadHandlerAudioClip.GetContent(uwr);
                        if (clip != null && clip.length > 0.01f)
                        {
                            clip.name = record.Title;
                            record.LoadedClip = clip;
                            record.DurationSeconds = clip.length;
                            if (record.Album != null &&
                                record.Album.parcalar != null &&
                                record.TrackIndex >= 0 &&
                                record.TrackIndex < record.Album.parcalar.Length)
                            {
                                record.Album.parcalar[record.TrackIndex] = clip;
                            }
                        }
                        else if (clip != null)
                        {
                            Destroy(clip);
                        }
                    }
                    else
                    {
                        MusicExpansionPlugin.Log?.LogWarning($"Failed to load audio '{record.FullPath}': {uwr.error}");
                    }
                }
            }
            finally
            {
                record.IsLoading = false;
            }
        }

        private void TouchLru(TrackRecord record)
        {
            if (record == null || record.LoadedClip == null) return;
            _lruLoadedClips.Remove(record);
            _lruLoadedClips.AddLast(record);
        }

        private void EvictLruIfNeeded(MuzikCalar player)
        {
            int maxClips = MusicExpansionPlugin.MaxCachedClipsInMemory != null
                ? MusicExpansionPlugin.MaxCachedClipsInMemory.Value
                : 12;
            if (maxClips <= 0) return;

            AudioClip activeClip = null;
            if (player != null)
            {
                var src = SrcField?.GetValue(player) as AudioSource;
                if (src != null) activeClip = src.clip;
            }

            var node = _lruLoadedClips.First;
            while (_lruLoadedClips.Count > maxClips && node != null)
            {
                var nextNode = node.Next;
                TrackRecord candidate = node.Value;

                if (candidate.LoadedClip != null && !ReferenceEquals(candidate.LoadedClip, activeClip))
                {
                    AudioClip toDestroy = candidate.LoadedClip;
                    candidate.LoadedClip = null;
                    if (candidate.Album != null &&
                        candidate.Album.parcalar != null &&
                        candidate.TrackIndex >= 0 &&
                        candidate.TrackIndex < candidate.Album.parcalar.Length)
                    {
                        candidate.Album.parcalar[candidate.TrackIndex] = LazySentinelClip;
                    }
                    Destroy(toDestroy);
                    _lruLoadedClips.Remove(node);
                }
                else if (candidate.LoadedClip == null)
                {
                    _lruLoadedClips.Remove(node);
                }

                node = nextNode;
            }
        }

        private string EnsureMusicFolderExists()
        {
            string dir = MusicExpansionPlugin.GetResolvedMusicFolder();
            try
            {
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string readmePath = Path.Combine(dir, "README.txt");
                if (!File.Exists(readmePath))
                {
                    File.WriteAllText(readmePath,
                        "=== DDS Music Expansion - Custom Music ===\r\n" +
                        "\r\n" +
                        "Supported formats: .mp3, .ogg, .wav, .aif, .aiff\r\n" +
                        "\r\n" +
                        "How to add music:\r\n" +
                        "  1. Drop audio files directly into this folder to add them to the 'Custom Mix' album.\r\n" +
                        "  2. Create subfolders (e.g., CustomMusic\\Synthwave Night\\) to create separate albums.\r\n" +
                        "  3. Optional: place a cover.png or cover.jpg inside an album folder for custom album art.\r\n" +
                        "  4. Open the Tablet -> Music -> Custom Music and click 'Rescan' to load new tracks in-game!\r\n" +
                        "  5. Track metadata and cover thumbnails are cached automatically so subsequent boots are instant.\r\n");
                }
            }
            catch (Exception ex)
            {
                MusicExpansionPlugin.Log?.LogError($"Failed to initialize CustomMusic directory '{dir}': {ex.Message}");
            }

            return dir;
        }

        private void TriggerScan(bool showToast, bool forceFullRebuild)
        {
            CancelPendingLazyPlay();
            if (_preloadCoroutine != null)
            {
                StopCoroutine(_preloadCoroutine);
                _preloadCoroutine = null;
            }
            if (_scanCoroutine != null)
            {
                StopCoroutine(_scanCoroutine);
                _scanCoroutine = null;
            }

            bool useCache = !forceFullRebuild && (MusicExpansionPlugin.EnableDiskCache == null || MusicExpansionPlugin.EnableDiskCache.Value);
            string rootDir = EnsureMusicFolderExists();
            var pendingAlbums = DiscoverPendingAlbums(rootDir);

            if (useCache)
            {
                // Synchronous warm-cache pass: registers all unchanged tracks & cached cover art IMMEDIATELY on boot!
                var manifest = MusicDiskCache.LoadManifest(rootDir);
                bool hasUncachedFiles = BuildLibraryFromCache(rootDir, pendingAlbums, manifest, out var uncachedRecords, out var updatedManifest);

                if (!hasUncachedFiles)
                {
                    MusicDiskCache.SaveManifest(updatedManifest);
                    IsScanning = false;
                    _hasScannedOnce = true;
                    NotifyUi();

                    int trackCount = CustomTrackCount;
                    int newlyProbed = Mathf.Max(0, trackCount - CacheHitCount);
                    MusicExpansionPlugin.Log?.LogInfo(
                        $"Custom music ready instantly: {_loadedAlbums.Count} album(s), {trackCount} track(s) ({CacheHitCount} cached, {newlyProbed} header-indexed).");

                    if (showToast)
                    {
                        string msg = trackCount > 0
                            ? $"Custom Music: {trackCount} track(s) (cached)"
                            : "Custom Music: No audio files found";
                        DDSUIKit.Toast(msg, trackCount > 0 ? ScreenToast.Tone.Done : ScreenToast.Tone.Info);
                    }
                    return;
                }

                // Some new/modified files exist: decode only the delta asynchronously
                _scanCoroutine = StartCoroutine(DecodeDeltaTracksRoutine(uncachedRecords, updatedManifest, showToast));
                return;
            }

            // Full rebuild without cache
            var emptyManifest = new MusicCacheManifest { rootFolder = rootDir };
            BuildLibraryFromCache(rootDir, pendingAlbums, emptyManifest, out var allRecords, out var freshManifest);
            if (allRecords.Count == 0)
            {
                if (MusicExpansionPlugin.EnableDiskCache == null || MusicExpansionPlugin.EnableDiskCache.Value)
                {
                    MusicDiskCache.SaveManifest(freshManifest);
                }
                IsScanning = false;
                _hasScannedOnce = true;
                NotifyUi();

                if (showToast)
                {
                    DDSUIKit.Toast("Custom Music: No audio files found", ScreenToast.Tone.Info);
                }
                return;
            }

            _scanCoroutine = StartCoroutine(DecodeDeltaTracksRoutine(allRecords, freshManifest, showToast));
        }

        private sealed class PendingAlbum
        {
            public string Name;
            public string FolderPath;
            public List<string> AudioFiles = new List<string>();
        }

        private List<PendingAlbum> DiscoverPendingAlbums(string rootDir)
        {
            var pendingAlbums = new List<PendingAlbum>();
            try
            {
                var rootFiles = Directory.GetFiles(rootDir)
                    .Where(IsSupportedAudioFile)
                    .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (rootFiles.Count > 0)
                {
                    string defaultName = MusicExpansionPlugin.DefaultAlbumName != null &&
                                         !string.IsNullOrWhiteSpace(MusicExpansionPlugin.DefaultAlbumName.Value)
                        ? MusicExpansionPlugin.DefaultAlbumName.Value.Trim()
                        : "Custom Mix";

                    pendingAlbums.Add(new PendingAlbum
                    {
                        Name = defaultName,
                        FolderPath = rootDir,
                        AudioFiles = rootFiles
                    });
                }

                var subDirs = Directory.GetDirectories(rootDir)
                    .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase);

                foreach (string subDir in subDirs)
                {
                    string folderName = Path.GetFileName(subDir);
                    if (string.IsNullOrWhiteSpace(folderName) || folderName.StartsWith("."))
                    {
                        continue;
                    }

                    var files = Directory.GetFiles(subDir, "*.*", SearchOption.AllDirectories)
                        .Where(IsSupportedAudioFile)
                        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    if (files.Count > 0)
                    {
                        pendingAlbums.Add(new PendingAlbum
                        {
                            Name = folderName,
                            FolderPath = subDir,
                            AudioFiles = files
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                MusicExpansionPlugin.Log?.LogError($"Error scanning CustomMusic directory: {ex}");
            }

            return pendingAlbums;
        }

        private bool BuildLibraryFromCache(
            string rootDir,
            List<PendingAlbum> pendingAlbums,
            MusicCacheManifest oldManifest,
            out List<TrackRecord> uncachedRecords,
            out MusicCacheManifest newManifest)
        {
            uncachedRecords = new List<TrackRecord>();
            newManifest = new MusicCacheManifest { rootFolder = rootDir };

            var trackCacheByRel = new Dictionary<string, CachedTrackEntry>(StringComparer.OrdinalIgnoreCase);
            if (oldManifest?.tracks != null)
            {
                foreach (var entry in oldManifest.tracks)
                {
                    if (!string.IsNullOrEmpty(entry.relativePath))
                    {
                        trackCacheByRel[entry.relativePath] = entry;
                    }
                }
            }

            var coverCacheByRel = new Dictionary<string, CachedCoverEntry>(StringComparer.OrdinalIgnoreCase);
            if (oldManifest?.covers != null)
            {
                foreach (var entry in oldManifest.covers)
                {
                    if (!string.IsNullOrEmpty(entry.relativePath))
                    {
                        coverCacheByRel[entry.relativePath] = entry;
                    }
                }
            }

            var newAlbums = new List<MuzikKatalog.Album>();
            var newAlbumTracks = new Dictionary<MuzikKatalog.Album, List<TrackRecord>>();
            var newCovers = new Dictionary<MuzikKatalog.Album, Sprite>();
            var newCoverAssets = new List<UnityEngine.Object>();
            var activeCoverFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            int cacheHits = 0;

            foreach (var pending in pendingAlbums)
            {
                var records = new List<TrackRecord>(pending.AudioFiles.Count);
                var clips = new AudioClip[pending.AudioFiles.Count];
                var names = new string[pending.AudioFiles.Count];

                var album = new MuzikKatalog.Album
                {
                    ad = pending.Name,
                    tur = CustomGenreKey,
                    parcalar = clips,
                    adlar = names
                };

                for (int i = 0; i < pending.AudioFiles.Count; i++)
                {
                    string filePath = pending.AudioFiles[i];
                    var fi = new FileInfo(filePath);
                    string relPath = MusicDiskCache.GetRelativePathSafe(rootDir, filePath);
                    long size = fi.Exists ? fi.Length : 0L;
                    long ticks = fi.Exists ? fi.LastWriteTimeUtc.Ticks : 0L;

                    var rec = new TrackRecord
                    {
                        Album = album,
                        TrackIndex = i,
                        FullPath = filePath,
                        RelativePath = relPath,
                        FileSize = size,
                        LastWriteUtcTicks = ticks,
                        Title = FormatTrackTitle(filePath),
                        DurationSeconds = 0f
                    };

                    if (trackCacheByRel.TryGetValue(relPath, out var cached) &&
                        cached.fileSize == size &&
                        cached.lastWriteUtcTicks == ticks &&
                        cached.durationSeconds > 0.01f)
                    {
                        rec.Title = string.IsNullOrEmpty(cached.title) ? rec.Title : cached.title;
                        rec.DurationSeconds = cached.durationSeconds;
                        cacheHits++;

                        newManifest.tracks.Add(new CachedTrackEntry
                        {
                            relativePath = relPath,
                            fileSize = size,
                            lastWriteUtcTicks = ticks,
                            title = rec.Title,
                            durationSeconds = rec.DurationSeconds
                        });
                    }
                    else if (AudioDurationProbe.TryGetDurationSeconds(filePath, out float probedDuration))
                    {
                        rec.DurationSeconds = probedDuration;

                        newManifest.tracks.Add(new CachedTrackEntry
                        {
                            relativePath = relPath,
                            fileSize = size,
                            lastWriteUtcTicks = ticks,
                            title = rec.Title,
                            durationSeconds = rec.DurationSeconds
                        });
                    }
                    else
                    {
                        uncachedRecords.Add(rec);
                    }

                    clips[i] = LazySentinelClip;
                    names[i] = rec.Title;
                    records.Add(rec);
                }

                newAlbums.Add(album);
                newAlbumTracks[album] = records;

                Sprite cover = TryLoadOrCacheCoverSprite(
                    rootDir,
                    pending.FolderPath,
                    coverCacheByRel,
                    newManifest.covers,
                    activeCoverFiles,
                    newCoverAssets);

                if (cover != null)
                {
                    newCovers[album] = cover;
                }
            }

            MusicDiskCache.PruneUnusedCoverFiles(activeCoverFiles);

            // Collect old runtime assets to destroy safely after catalog update
            var oldAssets = new List<UnityEngine.Object>(_ownedCoverAssets);
            foreach (var rec in _lruLoadedClips)
            {
                if (rec.LoadedClip != null) oldAssets.Add(rec.LoadedClip);
            }

            _lruLoadedClips.Clear();
            _loadedAlbums.Clear();
            _loadedAlbums.AddRange(newAlbums);
            _albumTracks.Clear();
            foreach (var kv in newAlbumTracks) _albumTracks[kv.Key] = kv.Value;
            _albumCovers.Clear();
            foreach (var kv in newCovers) _albumCovers[kv.Key] = kv.Value;
            _ownedCoverAssets.Clear();
            _ownedCoverAssets.AddRange(newCoverAssets);

            CacheHitCount = cacheHits;

            MuzikKatalog catalog = MuzikCalar.Katalog;
            if (catalog != null)
            {
                InjectIntoCatalog(catalog);
            }

            for (int i = 0; i < oldAssets.Count; i++)
            {
                if (oldAssets[i] != null)
                {
                    Destroy(oldAssets[i]);
                }
            }

            return uncachedRecords.Count > 0;
        }

        private IEnumerator DecodeDeltaTracksRoutine(
            List<TrackRecord> uncachedRecords,
            MusicCacheManifest manifest,
            bool showToast)
        {
            IsScanning = true;
            ScanCompletedFiles = 0;
            ScanTotalFiles = uncachedRecords.Count;
            ScanFailedFiles = 0;
            NotifyUi();

            int maxInMemory = MusicExpansionPlugin.MaxCachedClipsInMemory != null
                ? MusicExpansionPlugin.MaxCachedClipsInMemory.Value
                : 12;

            foreach (var rec in uncachedRecords)
            {
                yield return EnsureTrackLoadedRoutine(rec);

                if (rec.LoadedClip != null && rec.DurationSeconds > 0.01f)
                {
                    manifest.tracks.Add(new CachedTrackEntry
                    {
                        relativePath = rec.RelativePath,
                        fileSize = rec.FileSize,
                        lastWriteUtcTicks = rec.LastWriteUtcTicks,
                        title = rec.Title,
                        durationSeconds = rec.DurationSeconds
                    });

                    // Keep up to maxInMemory clips warm in RAM; release the rest back to lazy sentinel after probing duration
                    if (maxInMemory == 0 || _lruLoadedClips.Count < maxInMemory)
                    {
                        TouchLru(rec);
                    }
                    else
                    {
                        AudioClip probed = rec.LoadedClip;
                        rec.LoadedClip = null;
                        if (rec.Album != null && rec.Album.parcalar != null && rec.TrackIndex < rec.Album.parcalar.Length)
                        {
                            rec.Album.parcalar[rec.TrackIndex] = LazySentinelClip;
                        }
                        Destroy(probed);
                    }
                }
                else
                {
                    ScanFailedFiles++;
                }

                ScanCompletedFiles++;
                NotifyUi();
            }

            if (MusicExpansionPlugin.EnableDiskCache == null || MusicExpansionPlugin.EnableDiskCache.Value)
            {
                MusicDiskCache.SaveManifest(manifest);
            }

            IsScanning = false;
            _hasScannedOnce = true;
            _scanCoroutine = null;

            int trackCount = CustomTrackCount;
            MusicExpansionPlugin.Log?.LogInfo(
                $"Custom music scan complete: {_loadedAlbums.Count} album(s), {trackCount} track(s) " +
                $"({CacheHitCount} cached, {uncachedRecords.Count - ScanFailedFiles} newly indexed" +
                (ScanFailedFiles > 0 ? $", {ScanFailedFiles} failed)." : ")."));

            NotifyUi();

            if (showToast)
            {
                string msg = trackCount > 0
                    ? $"Custom Music: {trackCount} track(s) ({CacheHitCount} cached, {uncachedRecords.Count - ScanFailedFiles} new)"
                    : "Custom Music: No audio files found";
                DDSUIKit.Toast(msg, trackCount > 0 ? ScreenToast.Tone.Done : ScreenToast.Tone.Info);
            }
        }

        private void InjectIntoCatalog(MuzikKatalog catalog)
        {
            if (catalog == null) return;

            SanitizePlayerQueueBeforeCatalogChange(catalog);

            catalog.albumler.RemoveAll(IsCustomAlbum);
            for (int i = 0; i < _loadedAlbums.Count; i++)
            {
                catalog.albumler.Add(_loadedAlbums[i]);
            }

            try
            {
                BildirMethod?.Invoke(null, null);
            }
            catch (Exception ex)
            {
                MusicExpansionPlugin.Log?.LogWarning($"Failed to invoke MuzikCalar.Bildir: {ex.Message}");
            }
        }

        private static void SanitizePlayerQueueBeforeCatalogChange(MuzikKatalog catalog)
        {
            try
            {
                var inst = InstField?.GetValue(null) as MuzikCalar;
                if (inst == null) return;

                var kuyruk = KuyrukField?.GetValue(inst) as List<MuzikCalar.Parca>;
                if (kuyruk == null || kuyruk.Count == 0) return;

                int sira = (int)(SiraField?.GetValue(inst) ?? 0);
                bool basladi = (bool)(BasladiField?.GetValue(inst) ?? false);
                var src = SrcField?.GetValue(inst) as AudioSource;

                bool currentIsCustom = false;
                if (basladi && sira >= 0 && sira < kuyruk.Count)
                {
                    var currentTrack = kuyruk[sira];
                    if (currentTrack.a < 0 || currentTrack.a >= catalog.albumler.Count ||
                        IsCustomAlbum(catalog.albumler[currentTrack.a]))
                    {
                        currentIsCustom = true;
                    }
                }

                if (currentIsCustom)
                {
                    if (src != null)
                    {
                        src.Stop();
                        src.clip = null;
                    }
                    kuyruk.Clear();
                    SiraField?.SetValue(inst, 0);
                    BasladiField?.SetValue(inst, false);
                    return;
                }

                int removedBeforeCurrent = 0;
                for (int i = kuyruk.Count - 1; i >= 0; i--)
                {
                    int aIdx = kuyruk[i].a;
                    bool isCustomOrInvalid = aIdx < 0 || aIdx >= catalog.albumler.Count || IsCustomAlbum(catalog.albumler[aIdx]);
                    if (isCustomOrInvalid)
                    {
                        kuyruk.RemoveAt(i);
                        if (i < sira) removedBeforeCurrent++;
                    }
                }

                if (removedBeforeCurrent > 0 && kuyruk.Count > 0)
                {
                    SiraField?.SetValue(inst, Mathf.Clamp(sira - removedBeforeCurrent, 0, kuyruk.Count - 1));
                }
            }
            catch (Exception ex)
            {
                MusicExpansionPlugin.Log?.LogWarning($"Queue sanitize warning: {ex.Message}");
            }
        }

        private static Sprite TryLoadOrCacheCoverSprite(
            string rootDir,
            string folderPath,
            Dictionary<string, CachedCoverEntry> oldCoverCache,
            List<CachedCoverEntry> newCoverEntries,
            HashSet<string> activeCoverFiles,
            List<UnityEngine.Object> ownedAssets)
        {
            foreach (string candidate in CoverFileNames)
            {
                string fullPath = Path.Combine(folderPath, candidate);
                if (!File.Exists(fullPath)) continue;

                try
                {
                    var fi = new FileInfo(fullPath);
                    string relPath = MusicDiskCache.GetRelativePathSafe(rootDir, fullPath);
                    long size = fi.Length;
                    long ticks = fi.LastWriteTimeUtc.Ticks;
                    bool diskCacheEnabled = MusicExpansionPlugin.EnableDiskCache == null || MusicExpansionPlugin.EnableDiskCache.Value;

                    string coversDir = MusicDiskCache.GetCoversDirectory();
                    string cacheFileName = MusicDiskCache.ComputeCoverCacheFileName(relPath, size, ticks);
                    string cachedPngPath = Path.Combine(coversDir, cacheFileName);

                    // Fast path: load already-resized & rounded thumbnail from disk cache
                    if (diskCacheEnabled &&
                        oldCoverCache.TryGetValue(relPath, out var cached) &&
                        cached.fileSize == size &&
                        cached.lastWriteUtcTicks == ticks &&
                        !string.IsNullOrEmpty(cached.cachedPngName))
                    {
                        string existingPath = Path.Combine(coversDir, cached.cachedPngName);
                        if (File.Exists(existingPath))
                        {
                            Sprite fastSprite = LoadSpriteFromPngBytes(File.ReadAllBytes(existingPath), ownedAssets);
                            if (fastSprite != null)
                            {
                                activeCoverFiles.Add(cached.cachedPngName);
                                newCoverEntries.Add(new CachedCoverEntry
                                {
                                    relativePath = relPath,
                                    fileSize = size,
                                    lastWriteUtcTicks = ticks,
                                    cachedPngName = cached.cachedPngName
                                });
                                return fastSprite;
                            }
                        }
                    }

                    // Cold path: load original, downscale if huge, round corners, and save PNG to Cache/covers/
                    byte[] bytes = File.ReadAllBytes(fullPath);
                    var rawTex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    {
                        hideFlags = HideFlags.HideAndDontSave,
                        wrapMode = TextureWrapMode.Clamp
                    };

                    if (!rawTex.LoadImage(bytes))
                    {
                        Destroy(rawTex);
                        continue;
                    }

                    Texture2D workingTex = rawTex;
                    if (rawTex.width > MaxCoverSize || rawTex.height > MaxCoverSize)
                    {
                        workingTex = DownscaleSquare(rawTex, MaxCoverSize);
                        Destroy(rawTex);
                    }

                    var workingSprite = Sprite.Create(
                        workingTex,
                        new Rect(0f, 0f, workingTex.width, workingTex.height),
                        new Vector2(0.5f, 0.5f),
                        100f);

                    Sprite rounded = SpriteAssetLoader.RoundCorners(workingSprite, 0.07f);
                    Sprite finalSprite = workingSprite;
                    Texture2D finalTex = workingTex;

                    if (rounded != null && rounded != workingSprite)
                    {
                        Destroy(workingSprite);
                        Destroy(workingTex);
                        finalSprite = rounded;
                        finalTex = rounded.texture;
                    }

                    if (diskCacheEnabled && finalTex != null)
                    {
                        try
                        {
                            Directory.CreateDirectory(coversDir);
                            byte[] png = ImageConversion.EncodeToPNG(finalTex);
                            if (png != null && png.Length > 0)
                            {
                                File.WriteAllBytes(cachedPngPath, png);
                                activeCoverFiles.Add(cacheFileName);
                                newCoverEntries.Add(new CachedCoverEntry
                                {
                                    relativePath = relPath,
                                    fileSize = size,
                                    lastWriteUtcTicks = ticks,
                                    cachedPngName = cacheFileName
                                });
                            }
                        }
                        catch (Exception ex)
                        {
                            MusicExpansionPlugin.Log?.LogWarning($"Failed writing cached cover '{cachedPngPath}': {ex.Message}");
                        }
                    }

                    ownedAssets.Add(finalTex);
                    ownedAssets.Add(finalSprite);
                    return finalSprite;
                }
                catch (Exception ex)
                {
                    MusicExpansionPlugin.Log?.LogWarning($"Failed to load cover art '{fullPath}': {ex.Message}");
                }
            }

            return null;
        }

        private static Sprite LoadSpriteFromPngBytes(byte[] bytes, List<UnityEngine.Object> ownedAssets)
        {
            if (bytes == null || bytes.Length == 0) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!tex.LoadImage(bytes))
            {
                Destroy(tex);
                return null;
            }
            var sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            ownedAssets.Add(tex);
            ownedAssets.Add(sprite);
            return sprite;
        }

        private static Texture2D DownscaleSquare(Texture2D source, int size)
        {
            RenderTexture rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
            RenderTexture prev = RenderTexture.active;
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                var result = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp
                };
                result.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                result.Apply();
                return result;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static bool IsSupportedAudioFile(string path)
        {
            string ext = Path.GetExtension(path);
            return !string.IsNullOrEmpty(ext) && SupportedExtensions.Contains(ext);
        }

        private static AudioType GetAudioType(string path)
        {
            string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
            return ext switch
            {
                ".mp3" => AudioType.MPEG,
                ".ogg" => AudioType.OGGVORBIS,
                ".wav" => AudioType.WAV,
                ".aif" or ".aiff" => AudioType.AIFF,
                _ => AudioType.UNKNOWN
            };
        }

        private static string FormatTrackTitle(string filePath)
        {
            string name = Path.GetFileNameWithoutExtension(filePath) ?? "Track";
            name = LeadingTrackNumberRegex.Replace(name, "");
            name = name.Replace('_', ' ').Trim();
            return string.IsNullOrEmpty(name) ? Path.GetFileNameWithoutExtension(filePath) : name;
        }

        private static void NotifyUi()
        {
            try
            {
                BildirMethod?.Invoke(null, null);
            }
            catch { }

            StateChanged?.Invoke();
        }
    }
}
