using System;
using UnityEngine;

/// Which icon belongs to which upgrade id. Unknown ids get the default one.
public class UpgradeIcons : ScriptableObject
{
    [Serializable] public struct Entry { public string id; public Sprite sprite; }

    [SerializeField] private Entry[] icons;
    [SerializeField] private Sprite defaultIcon;

    public Sprite Get(UpgradeInfo info)
    {
        if (info.icon != null) return info.icon;
        foreach (Entry e in icons) if (e.id == info.id) return e.sprite;
        return defaultIcon;
    }
}
