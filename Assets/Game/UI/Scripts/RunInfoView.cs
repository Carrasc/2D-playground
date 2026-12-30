using UnityEngine;

/// Top right corner: wave and enemies left, very quiet. Score and combo show only when they change.
public class RunInfoView : MonoBehaviour
{
    [SerializeField] private CanvasGroup waveGroup, enemiesGroup, scoreGroup, comboGroup;
    [SerializeField] private RectTransform waveRoot;
    [SerializeField] private PixelText waveText, enemiesText, scoreText, comboText;
    [SerializeField] private float quietAlpha = 0.9f, holdTime = 1.6f;
    [SerializeField] private int minCombo = 2;

    private int score, combo;
    private float scoreTimer, comboTimer, featTimer, pop;
    private Vector2 comboHome;

    private void Awake()
    {
        waveGroup.alpha = enemiesGroup.alpha = scoreGroup.alpha = comboGroup.alpha = 0f;
        comboHome = ((RectTransform)comboGroup.transform).anchoredPosition;
        score = GameState.Score; combo = GameState.Combo;
    }

    private void OnEnable() { GameState.FeatDone += OnFeat; }
    private void OnDisable() { GameState.FeatDone -= OnFeat; }

    // While a feat counts in the middle of the screen, this corner does not repeat it
    private void OnFeat(Feat feat) { if (feat.count > 0) featTimer = holdTime; }

    private void Update()
    {
        float dt = PixelCanvas.DeltaTime;
        if (GameState.Wave > 0) waveText.SetNumber(GameState.Wave);
        if (GameState.EnemiesLeft > 0) enemiesText.SetNumber(GameState.EnemiesLeft);
        waveRoot.anchoredPosition = new Vector2(GameState.EnemiesLeft > 0 ? -(enemiesText.Width + 30) : 0f, 0f);
        Fade(waveGroup, GameState.Wave > 0 ? quietAlpha : 0f, dt);
        Fade(enemiesGroup, GameState.EnemiesLeft > 0 ? quietAlpha : 0f, dt);

        if (GameState.Score != score) { score = GameState.Score; scoreTimer = holdTime; scoreText.SetNumber(score); }
        if (GameState.Combo != combo)
        {
            if (GameState.Combo >= minCombo && GameState.Combo > combo) { comboTimer = holdTime; pop = 1f; comboText.SetNumber(GameState.Combo, "×"); }
            else comboTimer = 0f;
            combo = GameState.Combo;
        }
        bool playing = GameState.Phase == GamePhase.Playing;
        if (playing) { scoreTimer -= dt; comboTimer -= dt; featTimer -= dt; }
        Fade(scoreGroup, scoreTimer > 0f && playing ? 1f : 0f, dt);
        Fade(comboGroup, comboTimer > 0f && featTimer <= 0f && playing ? 1f : 0f, dt);
        pop = Mathf.MoveTowards(pop, 0f, dt * 8f);
        ((RectTransform)comboGroup.transform).anchoredPosition = comboHome + new Vector2(0f, Mathf.Round(pop * 3f));
    }

    private static void Fade(CanvasGroup g, float target, float dt)
    {
        if (g.alpha != target) g.alpha = Mathf.MoveTowards(g.alpha, target, dt * (target > g.alpha ? 10f : 4f));
    }
}
