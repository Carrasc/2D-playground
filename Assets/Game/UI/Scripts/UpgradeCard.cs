using System;
using UnityEngine;
using UnityEngine.UI;

/// One of the upgrades on offer. The focused card rises and lights up.
/// Rarity shows in the frame, its corner ornaments and a word on the upper edge.
public class UpgradeCard : MenuEntry
{
    [Serializable]
    public struct RarityStyle
    {
        public Sprite frame, focusFrame, plate;
        public string word;             // empty = no plate
        public Color color;             // title and word
        public bool sparkle;
    }

    [SerializeField] private RectTransform content;
    [SerializeField] private CanvasGroup group;
    [SerializeField] private Image frame, focusFrame, icon, line;
    [SerializeField] private PixelText title, description;
    [SerializeField] private RarityStyle[] rarities;    // in the order of UpgradeRarity
    [SerializeField] private Image plate;
    [SerializeField] private PixelText plateText;
    [SerializeField] private Image[] levels;
    [SerializeField] private Sprite levelHave, levelNew, levelNone;
    [SerializeField] private int levelPitch = 10;
    [SerializeField] private Image glint;
    [SerializeField] private Sprite[] glintFrames;
    [SerializeField] private Vector2[] glintSpots;
    [SerializeField] private float glintPause = 0.9f;
    [SerializeField] private float rise = 6f;

    private float entrance = 1f, delay, glintTime;
    private int glintSpot;
    private bool dismissed, sparkle;

    public void Show(UpgradeInfo info, Sprite sprite, float startDelay)
    {
        title.Text = info.title; description.Text = info.description; icon.sprite = sprite;

        RarityStyle style = rarities[Mathf.Clamp((int)info.rarity, 0, rarities.Length - 1)];
        frame.sprite = style.frame; focusFrame.sprite = style.focusFrame;
        title.color = style.color;
        plate.gameObject.SetActive(!string.IsNullOrEmpty(style.word));
        if (plate.gameObject.activeSelf)
        {
            plate.sprite = style.plate; plateText.Text = style.word; plateText.color = style.color;
            int w = plateText.Width + 16;
            plate.rectTransform.sizeDelta = new Vector2(w + (w & 1), plate.rectTransform.sizeDelta.y);
        }
        sparkle = style.sparkle; glint.enabled = false; glintTime = -0.5f; glintSpot = 0;

        // One mark per level: those already taken, the one this card gives, those still to come
        int max = info.maxLevel > 1 ? Mathf.Min(info.maxLevel, levels.Length) : 0;
        for (int i = 0; i < levels.Length; i++)
        {
            levels[i].enabled = i < max;
            if (i >= max) continue;
            levels[i].sprite = i < info.level - 1 ? levelHave : i == info.level - 1 ? levelNew : levelNone;
            Vector2 size = levels[i].sprite.rect.size;
            levels[i].rectTransform.sizeDelta = size;       // all three have odd sizes, so they share one centre
            levels[i].rectTransform.anchoredPosition = new Vector2(i * levelPitch - (max - 1) * levelPitch / 2 + 0.5f, levels[i].rectTransform.anchoredPosition.y);
        }

        delay = startDelay; entrance = 0f; dismissed = false;
        Refresh();
    }

    /// After a choice: the others step back.
    public void Dismiss() { dismissed = true; }

    protected override void Update()
    {
        base.Update();
        if (!Application.isPlaying) return;
        float dt = PixelCanvas.DeltaTime;
        if (delay > 0f) { delay -= dt; return; }
        if (entrance < 1f) { entrance = Mathf.Min(1f, entrance + dt / 0.2f); Refresh(); }
        if (dismissed) group.alpha = Mathf.MoveTowards(group.alpha, 0f, dt * 8f);
        if (sparkle) Sparkle(dt);
    }

    // A glint now and then, wandering along the frame
    private void Sparkle(float dt)
    {
        glintTime += dt;
        int f = Mathf.FloorToInt(glintTime / 0.08f);
        glint.enabled = f >= 0 && f < glintFrames.Length;
        if (glint.enabled) { glint.sprite = glintFrames[f]; glint.rectTransform.anchoredPosition = glintSpots[glintSpot]; }
        if (glintTime > glintPause) { glintTime = 0f; glintSpot = (glintSpot + 1) % glintSpots.Length; }
    }

    protected override void Refresh()
    {
        float t = PixelCanvas.EaseOut(focus), e = PixelCanvas.EaseOut(entrance);
        content.anchoredPosition = PixelCanvas.Snap(new Vector2(0f, rise * t - 14f * (1f - e)));
        group.alpha = e;
        focusFrame.color = new Color(1f, 1f, 1f, t);
        line.fillAmount = t;
    }
}
