using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

namespace DDS_ModFramework.Input
{
    /// <summary>
    /// InputSystem-compatible hotkey manager that ignores presses while typing into input fields.
    /// </summary>
    public static class HotkeyManager
    {
        private sealed class Binding
        {
            public string Id;
            public Func<Key> GetKey;
            public Func<bool> CanTrigger;
            public Action OnPressed;
        }

        private static readonly List<Binding> _bindings = new List<Binding>();

        public static void Register(string id, Func<Key> getKey, Action onPressed, Func<bool> canTrigger = null)
        {
            if (string.IsNullOrWhiteSpace(id) || getKey == null || onPressed == null) return;
            Unregister(id);
            _bindings.Add(new Binding
            {
                Id = id,
                GetKey = getKey,
                OnPressed = onPressed,
                CanTrigger = canTrigger
            });
        }

        public static void Unregister(string id)
        {
            _bindings.RemoveAll(b => string.Equals(b.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        internal static void Tick()
        {
            var kb = Keyboard.current;
            if (kb == null || IsTypingInInputField()) return;

            for (int i = 0; i < _bindings.Count; i++)
            {
                var b = _bindings[i];
                Key k = b.GetKey();
                if (k == Key.None) continue;

                var ctrl = kb[k];
                if (ctrl != null && ctrl.wasPressedThisFrame)
                {
                    if (b.CanTrigger == null || b.CanTrigger())
                    {
                        b.OnPressed?.Invoke();
                    }
                }
            }
        }

        public static bool IsTypingInInputField()
        {
            if (EventSystem.current == null) return false;
            var sel = EventSystem.current.currentSelectedGameObject;
            if (sel == null) return false;
            return sel.GetComponent<TMP_InputField>() != null || sel.GetComponent<UnityEngine.UI.InputField>() != null;
        }
    }
}
