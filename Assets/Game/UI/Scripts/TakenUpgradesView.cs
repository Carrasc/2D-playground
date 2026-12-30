using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// The upgrades taken in this run, as a small row in the pause menu.
public class TakenUpgradesView : MonoBehaviour
{
    [System.Serializable] public class Slot { public Image icon; public PixelText level; }
    private struct Taken { public string id; public Sprite sprite; public int count; }

    [SerializeField] private Slot[] slots;
    [SerializeField] private int columns = 15, pitch = 36, rowHeight = 36;

    private readonly List<Taken> taken = new List<Taken>();
    private int lastWave;

    public void Add(UpgradeInfo info, Sprite sprite)
    {
        if (GameState.Wave < lastWave) taken.Clear();       // a new run started without reloading the scene
        lastWave = GameState.Wave;
        for (int i = 0; i < taken.Count; i++)
            if (taken[i].id == info.id) { Taken t = taken[i]; t.count++; taken[i] = t; return; }
        taken.Add(new Taken { id = info.id, sprite = sprite, count = 1 });
    }

    public void Refresh()
    {
        if (GameState.Wave < lastWave) { taken.Clear(); lastWave = 0; }
        int count = Mathf.Min(taken.Count, slots.Length);
        for (int i = 0; i < slots.Length; i++)
        {
            bool used = i < count;
            slots[i].icon.gameObject.SetActive(used);
            if (!used) continue;
            int row = i / columns, inRow = Mathf.Min(columns, count - row * columns);
            slots[i].icon.sprite = taken[i].sprite;
            slots[i].icon.rectTransform.anchoredPosition = new Vector2((i % columns) * pitch - (inRow - 1) * pitch / 2, -row * rowHeight);
            slots[i].level.Text = taken[i].count > 1 ? taken[i].count.ToString() : "";
        }
    }
}
