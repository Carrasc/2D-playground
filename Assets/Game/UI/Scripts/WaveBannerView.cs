using UnityEngine;
using UnityEngine.UI;

/// A brush stroke is swept across the upper part of the screen, says one thing, and leaves.
public class WaveBannerView : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;
    [SerializeField] private Image stroke, line;
    [SerializeField] private PixelText title;
    [SerializeField] private RectTransform titleRoot;
    [SerializeField] private CanvasGroup titleGroup;
    [SerializeField] private string waveFormat = "WAVE {0}", clearedText = "WAVE CLEARED";
    [SerializeField] private float sweep = 0.22f, hold = 1.1f, leave = 0.25f;

    private float time = 100f;
    private bool big;

    private void Awake() { group.alpha = 0f; }
    private void OnEnable() { GameState.WaveStarted += OnStarted; GameState.WaveCleared += OnCleared; }
    private void OnDisable() { GameState.WaveStarted -= OnStarted; GameState.WaveCleared -= OnCleared; }

    private void OnStarted(int wave) { Show(string.Format(waveFormat, wave), true); }
    private void OnCleared(int wave) { Show(clearedText, false); }

    private void Show(string text, bool withStroke)
    {
        title.Text = text; big = withStroke; time = 0f;
        stroke.enabled = withStroke;
        Update();
    }

    private void Update()
    {
        float total = sweep + hold + leave;
        if (time > total) { if (group.alpha != 0f) group.alpha = 0f; return; }
        time += PixelCanvas.DeltaTime;
        if (GameState.Phase != GamePhase.Playing) time = Mathf.Max(time, sweep + hold);

        bool leaving = time > sweep + hold;
        float t = leaving ? 1f - PixelCanvas.EaseOut((time - sweep - hold) / leave) : PixelCanvas.EaseOut(time / sweep);
        int origin = leaving ? (int)Image.OriginHorizontal.Right : (int)Image.OriginHorizontal.Left;   // comes in and goes out the same way
        if (big) { stroke.fillOrigin = origin; stroke.fillAmount = t; }
        line.fillOrigin = origin; line.fillAmount = t;
        float letters = leaving ? t : PixelCanvas.EaseOut((time - 0.07f) / 0.18f);
        titleGroup.alpha = letters;
        titleRoot.anchoredPosition = PixelCanvas.Snap(new Vector2((1f - letters) * (leaving ? 10f : -10f), 0f));
        group.alpha = 1f;
    }
}
