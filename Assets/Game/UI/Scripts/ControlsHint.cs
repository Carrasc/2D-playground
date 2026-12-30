using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// One quiet line with the controls, read from the project's real bindings.
public class ControlsHint : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public string action = "Player/Jump";
        public string keyboardFallback = "Space", gamepadFallback = "Y";
        public bool fixedText;          // show the fallback instead of the binding (for Move)
        public RectTransform root;
        public PixelText key, label;
    }

    [SerializeField] private Entry[] entries;
    [SerializeField] private int gap = 22;

    public void Refresh(bool gamepad)
    {
        int total = -gap;
        foreach (Entry e in entries)
        {
            e.key.Text = KeyName(e, gamepad);
            int key = e.key.Width + 7;
            ((RectTransform)e.label.transform).anchoredPosition = new Vector2(key, 0f);
            e.root.sizeDelta = new Vector2(key + e.label.Width, e.root.sizeDelta.y);
            total += (int)e.root.sizeDelta.x + gap;
        }
        int x = -total / 2;
        foreach (Entry e in entries) { e.root.anchoredPosition = new Vector2(x, 0f); x += (int)e.root.sizeDelta.x + gap; }
    }

    private static string KeyName(Entry e, bool gamepad)
    {
        string fallback = gamepad ? e.gamepadFallback : e.keyboardFallback;
        InputAction action = e.fixedText || InputSystem.actions == null ? null : InputSystem.actions.FindAction(e.action);
        if (action == null) return fallback;
        string group = gamepad ? "Gamepad" : "Keyboard";
        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding b = action.bindings[i];
            if (b.isComposite || b.isPartOfComposite || b.groups == null || !b.groups.Contains(group)) continue;
            string name = action.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions);
            if (string.IsNullOrEmpty(name)) return fallback;
            return name == "LMB" ? "Left click" : name == "RMB" ? "Right click" : name;
        }
        return fallback;
    }
}
