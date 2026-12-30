using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// The run from start to restart: phases, score, combo, records, pause and time scale.
/// It answers the requests of the UI and writes what the UI shows into GameState.
[DefaultExecutionOrder(-100)]   // Resets GameState before any other object writes to it
public class GameFlow : MonoBehaviour
{
    public static GameFlow Instance { get; private set; }

    [Header("Score")]
    [SerializeField] private float comboTime = 4f;          // Seconds to kill the next enemy
    [SerializeField] private float comboBonus = 0.1f;       // Extra score per combo step
    [SerializeField] private int maxComboBonusSteps = 20;

    [Header("Feel")]
    [SerializeField] private float hitStopScale = 0.05f;
    [SerializeField] private float deathSlowMotion = 0.35f;
    [SerializeField] private float gameOverDelay = 1.1f;    // Real seconds between dying and the game over screen
    public float normalTimeScale = 1f;

    private const string BestScoreKey = "Arena.BestScore";
    private const string BestWaveKey = "Arena.BestWave";

    private InputActionMap playerActions;
    private PlayerHealth player;
    private PlayerUpgrades upgrades;
    private Coroutine givingControl;
    private float comboTimer;
    private float hitStopUntil;     // Unscaled time
    private float slowUntil;        // Unscaled time
    private const float SlowEaseOut = 0.15f;    // The end of a slow-motion moment glides back to full speed
    private float slowScale = 1f;
    private bool dying;
    private bool restarting;
    private GamePhase phaseBeforePause;

    private void Awake()
    {
        Instance = this;
        GameState.ResetRun();
        GameState.BestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
        GameState.BestWave = PlayerPrefs.GetInt(BestWaveKey, 0);

        playerActions = InputSystem.actions.FindActionMap("Player", true);
        playerActions.Disable();
        Time.timeScale = normalTimeScale;
    }

    private void OnEnable()
    {
        Enemy.Killed += OnEnemyKilled;
        GameState.PauseRequested += Pause;
        GameState.ResumeRequested += Resume;
        GameState.RestartRequested += Restart;
        GameState.QuitRequested += Quit;
        GameState.UpgradeChosen += OnUpgradeChosen;
    }

    private void OnDisable()
    {
        Enemy.Killed -= OnEnemyKilled;
        GameState.PauseRequested -= Pause;
        GameState.ResumeRequested -= Resume;
        GameState.RestartRequested -= Restart;
        GameState.QuitRequested -= Quit;
        GameState.UpgradeChosen -= OnUpgradeChosen;
    }

    private void Start()
    {
        givingControl = StartCoroutine(GiveControlBack());

        GameObject target = GameObject.FindWithTag("Player");
        if (target == null)
        {
            Debug.LogWarning("GameSystems needs a player with the tag Player in the scene");
            return;
        }
        if (!target.TryGetComponent(out player))
            player = target.AddComponent<PlayerHealth>();
        player.Died += OnPlayerDied;

        upgrades = GetComponent<PlayerUpgrades>();
        upgrades.Setup(target);
        gameObject.AddComponent<PlayerFeats>().Setup(target);
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;
        Instance = null;
        // Leave everything normal for the next scene
        Time.timeScale = 1f;
        playerActions.Enable();
    }

    private void Update()
    {
        if (comboTimer > 0f)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f)
                GameState.Combo = 0;
        }
        UpdateTimeScale();
    }

    private void UpdateTimeScale()
    {
        if (GameState.Phase == GamePhase.Paused || GameState.Phase == GamePhase.ChoosingUpgrade)
            Time.timeScale = 0f;
        else if (Time.unscaledTime < hitStopUntil)
            Time.timeScale = normalTimeScale * hitStopScale;
        else if (dying)
            Time.timeScale = normalTimeScale * deathSlowMotion;
        else if (Time.unscaledTime < slowUntil)
            Time.timeScale = normalTimeScale * Mathf.Lerp(1f, slowScale, (slowUntil - Time.unscaledTime) / SlowEaseOut);
        else
            Time.timeScale = normalTimeScale;
    }

    /// Freezes the game for a few hundredths of a second so a hit feels heavy.
    public static void HitStop(float seconds)
    {
        if (Instance != null)
            Instance.hitStopUntil = Mathf.Max(Instance.hitStopUntil, Time.unscaledTime + seconds);
    }

    /// A very short slow-motion moment for something outstanding. The player keeps full control.
    public static void SlowMotion(float scale, float seconds)
    {
        if (Instance == null)
            return;
        Instance.slowScale = scale;
        Instance.slowUntil = Time.unscaledTime + seconds;
    }

    // ---- Phases ----

    private void SetPhase(GamePhase phase)
    {
        if (givingControl != null)
            StopCoroutine(givingControl);
        givingControl = null;

        if (phase == GamePhase.Playing)
            givingControl = StartCoroutine(GiveControlBack());
        else
            playerActions.Disable();

        GameState.SetPhase(phase);
        UpdateTimeScale();
    }

    // Waits until the button that closed the menu is released, so it does not attack or jump
    private IEnumerator GiveControlBack()
    {
        yield return null;
        InputAction submit = InputSystem.actions.FindAction("UI/Submit");
        InputAction click = InputSystem.actions.FindAction("UI/Click");
        float limit = Time.unscaledTime + 0.4f;
        while (Time.unscaledTime < limit && (submit.IsPressed() || click.IsPressed()))
            yield return null;
        if (!dying)
            playerActions.Enable();
        givingControl = null;
    }

    private void Pause()
    {
        if (dying || (GameState.Phase != GamePhase.Playing && GameState.Phase != GamePhase.ChoosingUpgrade))
            return;
        phaseBeforePause = GameState.Phase;
        SetPhase(GamePhase.Paused);
    }

    private void Resume()
    {
        if (GameState.Phase == GamePhase.Paused)
            SetPhase(phaseBeforePause);
    }

    private void Restart()
    {
        if (restarting)
            return;
        restarting = true;

        Scene scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        // Also works for a scene that is not in the build list yet
        if (scene.buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadScene(scene.buildIndex);
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---- Upgrades ----

    /// Stops the game and lets the player choose. False when there is nothing to offer.
    public bool OfferUpgrades()
    {
        if (dying || player == null || player.IsDead || GameState.Phase != GamePhase.Playing)
            return false;
        upgrades.FillOffer(GameState.Offer, 3);
        if (GameState.Offer.Count == 0)
            return false;
        SetPhase(GamePhase.ChoosingUpgrade);
        return true;
    }

    private void OnUpgradeChosen(int index)
    {
        if (GameState.Phase != GamePhase.ChoosingUpgrade || index < 0 || index >= GameState.Offer.Count)
            return;
        upgrades.Apply(GameState.Offer[index].id);
        SetPhase(GamePhase.Playing);
        GameState.Offer.Clear();
    }

    // ---- Score and death ----

    private void OnEnemyKilled(Enemy enemy, DamageSource source)
    {
        if (player == null || player.IsDead)
            return;
        GameState.Combo++;
        comboTimer = comboTime;
        float bonus = 1f + comboBonus * Mathf.Min(GameState.Combo - 1, maxComboBonusSteps);
        GameState.Score += Mathf.RoundToInt(enemy.scoreValue * bonus);
    }

    private void OnPlayerDied()
    {
        dying = true;
        playerActions.Disable();
        StartCoroutine(GameOver());
    }

    private IEnumerator GameOver()
    {
        yield return new WaitForSecondsRealtime(gameOverDelay);
        dying = false;

        GameState.IsNewBest = GameState.Score > GameState.BestScore;
        GameState.BestScore = Mathf.Max(GameState.BestScore, GameState.Score);
        GameState.BestWave = Mathf.Max(GameState.BestWave, GameState.Wave);
        PlayerPrefs.SetInt(BestScoreKey, GameState.BestScore);
        PlayerPrefs.SetInt(BestWaveKey, GameState.BestWave);
        PlayerPrefs.Save();
        SetPhase(GamePhase.GameOver);
    }
}
