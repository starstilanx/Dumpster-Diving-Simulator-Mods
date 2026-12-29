using System;
using System.Collections.Generic;
using System.Reflection;
using DDS.FleaMarket;
using DDS_DynamicEvents.Data;
using DDS_ModFramework.Events;
using DDS_ModFramework.Modifiers;
using DDS_ModFramework.UI;
using HarmonyLib;
using UnityEngine;

namespace DDS_DynamicEvents.Core
{
    public static class DynamicEventManager
    {
        private const string ModifierSourceId = "dds_dynamic_events";

        private static DynamicEventsSaveData _save = new DynamicEventsSaveData();
        private static DynamicEventDef _active;
        private static bool _nativeDefsInjected;

        // Cached reflection fields for customer surge tuning
        private static readonly FieldInfo _mcmMaxField = AccessTools.Field(typeof(MarketCustomerManager), "maxCustomers");
        private static readonly FieldInfo _mcmMaxActiveField = AccessTools.Field(typeof(MarketCustomerManager), "maxCustomersActive");
        private static readonly FieldInfo _mcmSpawnActiveField = AccessTools.Field(typeof(MarketCustomerManager), "spawnActive");
        private static readonly FieldInfo _shopMaxField = AccessTools.Field(typeof(ShopManager), "maxConcurrent");
        private static readonly FieldInfo _shopIntervalField = AccessTools.Field(typeof(ShopManager), "spawnInterval");

        public static DynamicEventDef ActiveEvent => _active;
        public static bool HasActiveEvent => _active != null;
        public static bool AutoScheduleEnabled
        {
            get => _save.autoScheduleEnabled;
            set { _save.autoScheduleEnabled = value; Changed?.Invoke(); }
        }
        public static int TotalEventsExperienced => _save.totalEventsExperienced;
        public static IReadOnlyList<string> RecentHistory => _save.recentHistory;

        public static float HoursRemaining
        {
            get
            {
                if (_active == null || TimeOfDay.Instance == null) return 0f;
                return Mathf.Max(0f, _save.eventEndTotalHours - TimeOfDay.Instance.TotalHours);
            }
        }

        public static event Action Changed;

        public static void Initialize()
        {
            EnsureNativeEventDefs();
            DDSEvents.DayChanged -= OnDayChanged;
            DDSEvents.DayChanged += OnDayChanged;
        }

        public static void EnsureNativeEventDefs()
        {
            if (_nativeDefsInjected) return;
            _nativeDefsInjected = true;

            foreach (var dyn in DynamicEventCatalog.All)
            {
                if (GameEvents.Find(dyn.Id) == null)
                {
                    GameEvents.Defs.Add(new GameEventDef
                    {
                        id = dyn.Id,
                        title = dyn.Title,
                        desc = dyn.Description,
                        effectNote = string.Join(" | ", dyn.EffectLines),
                        shortNote = dyn.ShortSummary,
                        weekdays = Array.Empty<int>(),
                        startHour = 0,
                        endHour = 24,
                        accent = dyn.Accent
                    });
                }
            }
        }

        public static bool IsDynamicEventId(string id)
        {
            return DynamicEventCatalog.Find(id) != null;
        }

        public static void Tick()
        {
            var tod = TimeOfDay.Instance;
            if (tod == null) return;

            if (_save.forecastSeed == 0)
            {
                _save.forecastSeed = UnityEngine.Random.Range(1000, int.MaxValue);
            }

            if (_active != null && tod.TotalHours >= _save.eventEndTotalHours)
            {
                string finishedTitle = _active.Title;
                EndActiveEvent(silent: true);
                DDSUIKit.Toast($"Event Ended: {finishedTitle}", ScreenToast.Tone.Info);
            }
        }

        private static void OnDayChanged(int day)
        {
            if (!_save.autoScheduleEnabled || _save.lastRolledDay == day) return;
            _save.lastRolledDay = day;

            if (_active != null) return; // Don't clobber an active event

            var forecast = ForecastEventForDay(day);
            if (forecast != null)
            {
                StartEvent(forecast.Id, forecast.DefaultDurationHours, isManual: false);
            }
        }

        public static DynamicEventDef ForecastEventForDay(int day)
        {
            if (day <= 1) return null;
            int seed = _save.forecastSeed != 0 ? _save.forecastSeed : 424242;
            uint h = (uint)(seed ^ (day * 374761393));
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;

            float roll = (h & 0xFFFFu) / 65536f;
            float chance = DynamicEventsPlugin.DailyEventChance != null ? DynamicEventsPlugin.DailyEventChance.Value : 0.65f;
            if (roll > Mathf.Clamp01(chance))
                return null;

            int idx = (int)((h >> 16) % (uint)DynamicEventCatalog.All.Count);
            return DynamicEventCatalog.All[idx];
        }

        public static bool StartEvent(string eventId, float durationHours = -1f, bool isManual = true)
        {
            var def = DynamicEventCatalog.Find(eventId);
            if (def == null) return false;

            float dur = durationHours > 0f ? durationHours : def.DefaultDurationHours;
            float nowHours = TimeOfDay.Instance != null ? TimeOfDay.Instance.TotalHours : 24f;

            // Clean previous state first
            ClearEffectsOnly();

            _active = def;
            _save.activeEventId = def.Id;
            _save.eventEndTotalHours = nowHours + dur;
            _save.totalEventsExperienced++;

            int day = TimeOfDay.Instance != null ? TimeOfDay.Instance.Day : 1;
            string entry = $"Day {day}: {def.Title}" + (isManual ? " (Triggered)" : "");
            _save.recentHistory.Insert(0, entry);
            if (_save.recentHistory.Count > 15)
                _save.recentHistory.RemoveRange(15, _save.recentHistory.Count - 15);

            ApplyEffects(def, triggerOneShots: true);

            DDSUIKit.Toast($"EVENT ACTIVE: {def.Title} — {def.ShortSummary}", def.ToastTone);
            DynamicEventsPlugin.Log?.LogInfo($"[DynamicEvents] Started '{def.Title}' for {dur:F1}h.");
            Changed?.Invoke();
            return true;
        }

        public static void StartRandomEvent()
        {
            if (DynamicEventCatalog.All.Count == 0) return;
            var pool = new List<DynamicEventDef>();
            foreach (var d in DynamicEventCatalog.All)
            {
                if (_active == null || d.Id != _active.Id)
                    pool.Add(d);
            }
            var chosen = pool[UnityEngine.Random.Range(0, pool.Count)];
            StartEvent(chosen.Id, chosen.DefaultDurationHours, isManual: true);
        }

        public static void ExtendActiveEvent(float extraHours = 6f)
        {
            if (_active == null) return;
            _save.eventEndTotalHours += Mathf.Max(1f, extraHours);
            DDSUIKit.Toast($"Extended {_active.Title} by +{extraHours:F0}h", ScreenToast.Tone.Info);
            Changed?.Invoke();
        }

        public static void EndActiveEvent(bool silent = false)
        {
            if (_active == null) return;
            string title = _active.Title;
            _active = null;
            _save.activeEventId = "";
            _save.eventEndTotalHours = 0f;
            ClearEffectsOnly();

            if (!silent)
            {
                DDSUIKit.Toast($"Ended Event: {title}", ScreenToast.Tone.Info);
            }
            DynamicEventsPlugin.Log?.LogInfo($"[DynamicEvents] Ended '{title}'.");
            Changed?.Invoke();
        }

        private static void ApplyEffects(DynamicEventDef def, bool triggerOneShots)
        {
            DDSModifiers.ClearSource(ModifierSourceId);

            foreach (var kv in def.Multipliers)
                DDSModifiers.SetMultiplier(kv.Key, ModifierSourceId, kv.Value);
            foreach (var kv in def.Offsets)
                DDSModifiers.SetOffset(kv.Key, ModifierSourceId, kv.Value);

            if (def.OverrideWeather)
            {
                try
                {
                    HavaDurumuRuntime.AnindaUygula();
                    HavaDurumu.Duyur();
                }
                catch (Exception ex)
                {
                    DynamicEventsPlugin.Log?.LogWarning($"[DynamicEvents] Weather apply warning: {ex.Message}");
                }
            }

            if (triggerOneShots && def.TriggersTrashRefill)
            {
                try
                {
                    TrashDay.RefillAll();
                }
                catch (Exception ex)
                {
                    DynamicEventsPlugin.Log?.LogWarning($"[DynamicEvents] TrashDay.RefillAll warning: {ex.Message}");
                }
            }

            ApplyCustomerSurge(def.CustomerSurgeMult);
        }

        private static void ClearEffectsOnly()
        {
            DDSModifiers.ClearSource(ModifierSourceId);
            ApplyCustomerSurge(1f);
            try
            {
                HavaDurumuRuntime.AnindaUygula();
                HavaDurumu.Duyur();
            }
            catch { /* scene may not be loaded */ }
        }

        private static void ApplyCustomerSurge(float mult)
        {
            try
            {
                var mcm = UnityEngine.Object.FindFirstObjectByType<MarketCustomerManager>();
                if (mcm != null)
                {
                    _mcmMaxField?.SetValue(mcm, Mathf.Clamp(Mathf.RoundToInt(3f * mult), 2, 10));
                    _mcmMaxActiveField?.SetValue(mcm, Mathf.Clamp(Mathf.RoundToInt(7f * mult), 4, 16));
                    float inv = 1f / Mathf.Max(0.5f, mult);
                    _mcmSpawnActiveField?.SetValue(mcm, new Vector2(Mathf.Max(3f, 9f * inv), Mathf.Max(6f, 16f * inv)));
                }

                var shop = ShopManager.Instance;
                if (shop != null)
                {
                    _shopMaxField?.SetValue(shop, Mathf.Clamp(Mathf.RoundToInt(3f * mult), 2, 8));
                    _shopIntervalField?.SetValue(shop, Mathf.Clamp(12f / Mathf.Max(0.5f, mult), 4f, 20f));
                }
            }
            catch (Exception ex)
            {
                DynamicEventsPlugin.Log?.LogWarning($"[DynamicEvents] Customer surge tuning skipped: {ex.Message}");
            }
        }

        public static DynamicEventsSaveData CaptureSave()
        {
            return _save;
        }

        public static void RestoreSave(DynamicEventsSaveData data)
        {
            ClearEffectsOnly();
            _save = data ?? new DynamicEventsSaveData();
            if (_save.recentHistory == null) _save.recentHistory = new List<string>();
            if (_save.forecastSeed == 0) _save.forecastSeed = UnityEngine.Random.Range(1000, int.MaxValue);

            _active = DynamicEventCatalog.Find(_save.activeEventId);
            if (_active == null)
            {
                _save.activeEventId = "";
                _save.eventEndTotalHours = 0f;
            }
            else if (TimeOfDay.Instance != null && TimeOfDay.Instance.TotalHours >= _save.eventEndTotalHours)
            {
                _active = null;
                _save.activeEventId = "";
                _save.eventEndTotalHours = 0f;
            }
            else
            {
                ApplyEffects(_active, triggerOneShots: false);
            }
            Changed?.Invoke();
        }

        public static void ResetState()
        {
            ClearEffectsOnly();
            _active = null;
            _save = new DynamicEventsSaveData
            {
                forecastSeed = UnityEngine.Random.Range(1000, int.MaxValue),
                autoScheduleEnabled = true
            };
            Changed?.Invoke();
        }
    }
}
