using System;
using UnityEngine;
using UnityEngine.UI;

/// A short reward for a skilful kill: "4x COMBO +200" on a brush stroke.
/// One at a time; the same feat again within a second only raises the count.
public class FeatView : MonoBehaviour
{
    [Serializable]
    public struct Tier { public Color title, count, line; public float ink; public int lift, petals; }

    [SerializeField] private CanvasGroup group;
    [SerializeField] private RectTransform row;
    [SerializeField] private Image ink, line;
    [SerializeField] private PixelText count, title, points;
    [SerializeField] private PetalBurst petals;
    [SerializeField] private Tier[] tiers;
    [SerializeField] private int gap = 8, countScale = 2, overshoot = 5;
    [SerializeField] private float land = 0.09f, settle = 0.07f, hold = 1f, leave = 0.14f, mergeTime = 1f;

    private string id;
    private float time = 100f, bump;
    private int lift;

    private float Leaving => land + settle + hold;

    private void Awake() { group.alpha = 0f; }
    private void OnEnable() { GameState.FeatDone += OnFeat; }
    private void OnDisable() { GameState.FeatDone -= OnFeat; time = 100f; group.alpha = 0f; }

    private void OnFeat(Feat feat)
    {
        if (GameState.Phase != GamePhase.Playing) return;
        bool same = feat.count > 0 && feat.id == id && time < Mathf.Min(mergeTime, Leaving);
        id = feat.id;
        time = same ? land + settle : 0f;       // a climbing count stays where it is and holds again
        bump = same ? 1f : 0f;

        Tier tier = tiers[Mathf.Clamp(feat.tier, 1, tiers.Length) - 1];
        title.Text = (feat.title ?? "").ToUpperInvariant(); title.color = tier.title;
        count.Text = feat.count > 0 ? feat.count + "x" : ""; count.color = tier.count;
        points.Text = feat.points > 0 ? "+" + feat.points : "";
        line.color = tier.line; ink.color = new Color(1f, 1f, 1f, tier.ink); lift = tier.lift;

        // Count and title together, centred
        int countWidth = feat.count > 0 ? count.Width * countScale : 0, titleWidth = title.Width;
        int space = countWidth > 0 && titleWidth > 0 ? gap : 0, left = -(countWidth + space + titleWidth) / 2;
        count.rectTransform.anchoredPosition = new Vector2(left, 0f);
        title.rectTransform.anchoredPosition = new Vector2(left + countWidth + space, 0f);

        if (tier.petals > 0) Scatter(tier.petals, left);
        Pose();
    }

    // From both ends of the words, so the petals never cover them
    private void Scatter(int amount, int left)
    {
        petals.Spawn(new Vector2(left - 12, 0f), amount / 2, 100f);
        petals.Spawn(new Vector2(-left + 12, 0f), amount - amount / 2, 100f);
    }

    private void Update()
    {
        if (time > Leaving + leave) { if (group.alpha != 0f) group.alpha = 0f; return; }
        if (GameState.Phase == GamePhase.Paused) { group.alpha = 0f; return; }      // waits behind the menu
        if (GameState.Phase != GamePhase.Playing) { time = 100f; group.alpha = 0f; return; }
        time += PixelCanvas.DeltaTime;
        bump = Mathf.MoveTowards(bump, 0f, PixelCanvas.DeltaTime * 8f);
        Pose();
    }

    private void Pose()
    {
        float into = Mathf.Clamp01(time / land), back = Mathf.Clamp01((time - land) / settle);
        float gone = Mathf.Clamp01((time - Leaving) / leave);
        float x = into < 1f ? Mathf.Lerp(-26f, overshoot, into) : overshoot * (1f - PixelCanvas.EaseOut(back));
        row.anchoredPosition = PixelCanvas.Snap(new Vector2(x + gone * gone * 14f, 0f));
        count.rectTransform.anchoredPosition = new Vector2(count.rectTransform.anchoredPosition.x, Mathf.Round(bump * (4 + lift)));
        int origin = gone > 0f ? (int)Image.OriginHorizontal.Right : (int)Image.OriginHorizontal.Left;
        line.fillOrigin = ink.fillOrigin = origin;
        line.fillAmount = ink.fillAmount = gone > 0f ? 1f - gone : PixelCanvas.EaseOut(time / (land + settle));
        group.alpha = Mathf.Min(Mathf.Clamp01(0.4f + into), 1f - gone);
    }
}
