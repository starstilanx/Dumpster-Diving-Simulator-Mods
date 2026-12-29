using System;
using System.Collections.Generic;
using UnityEngine;

namespace DDS_ModFramework.Phone
{
    /// <summary>
    /// Definition for a custom Phone/Tablet home screen app registered by any DDS mod.
    /// </summary>
    public sealed class PhoneAppDef
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public Color AccentColor { get; set; } = new Color(0.94f, 0.75f, 0.23f, 1f);
        public Sprite IconSprite { get; set; }
        public Action OnClick { get; set; }
        public Func<bool> ShowBadgeDot { get; set; }
        public Color BadgeColor { get; set; } = new Color(0.2f, 0.85f, 0.55f, 1f);
    }

    /// <summary>
    /// Central registry for custom apps added to DDS's PhoneHomeUI / Tablet home screen.
    /// Prevents multiple mods from conflicting over grid indices.
    /// </summary>
    public static class PhoneAppRegistry
    {
        private static readonly List<PhoneAppDef> _apps = new List<PhoneAppDef>();
        private static readonly Dictionary<string, PhoneAppDef> _byId = new Dictionary<string, PhoneAppDef>(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyList<PhoneAppDef> Apps => _apps;

        public static event Action Changed;

        public static void RegisterApp(PhoneAppDef def)
        {
            if (def == null || string.IsNullOrWhiteSpace(def.Id))
                throw new ArgumentException("PhoneAppDef requires a non-empty Id.", nameof(def));

            if (_byId.TryGetValue(def.Id, out var existing))
            {
                int idx = _apps.IndexOf(existing);
                if (idx >= 0) _apps[idx] = def;
            }
            else
            {
                _apps.Add(def);
            }

            _byId[def.Id] = def;
            Changed?.Invoke();
        }
    }
}
