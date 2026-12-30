using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// The whole interface, in one prefab. It reads GameState, shows the screen of the current phase,
/// and sends the player's choices back as requests. It never changes the game by itself.
/// Needs an EventSystem with an InputSystemUIInputModule in the scene.
public class GameUI : MonoBehaviour
{
    [SerializeField] private CanvasGroup hud;
    [SerializeField] private UpgradeScreen upgrade;
    [SerializeField] private PauseScreen pause;
    [SerializeField] private GameOverScreen gameOver;

    private InputAction pauseAction, backAction, spaceAction, submitAction;
    private UIScreen current;
    private GamePhase shown = GamePhase.Playing;
    private Action pending;
    private int pendingFrame;

    public bool UsingGamepad { get; private set; }

    private void Awake()
    {
        pauseAction = new InputAction("Pause", InputActionType.Button);
        pauseAction.AddBinding("<Keyboard>/escape");
        pauseAction.AddBinding("<Gamepad>/start");
        backAction = new InputAction("Back", InputActionType.Button, "<Gamepad>/buttonEast");
        spaceAction = new InputAction("Space", InputActionType.Button, "<Keyboard>/space");
        upgrade.Init(this); pause.Init(this); gameOver.Init(this);
    }

    private void Start() { submitAction = InputSystem.actions != null ? InputSystem.actions.FindAction("UI/Submit") : null; }
    private void OnEnable() { pauseAction.Enable(); backAction.Enable(); spaceAction.Enable(); }
    private void OnDisable() { pauseAction.Disable(); backAction.Disable(); spaceAction.Disable(); }
    private void OnDestroy() { pauseAction.Dispose(); backAction.Dispose(); spaceAction.Dispose(); }

    /// Sends a request on the next frame, so the press that chose it cannot also jump or attack.
    public void Send(Action request) { if (pending != null) return; pending = request; pendingFrame = Time.frameCount; }

    private void Update()
    {
        if (pending != null && Time.frameCount > pendingFrame) { Action request = pending; pending = null; request(); }

        if (GameState.Phase != shown)
        {
            shown = GameState.Phase;
            if (current != null) current.Close();
            current = shown == GamePhase.ChoosingUpgrade ? upgrade : shown == GamePhase.Paused ? pause : shown == GamePhase.GameOver ? gameOver : (UIScreen)null;
            if (current != null) current.Open();
        }

        float target = shown == GamePhase.GameOver ? 0f : 1f;
        if (hud.alpha != target) hud.alpha = Mathf.MoveTowards(hud.alpha, target, PixelCanvas.DeltaTime * 5f);

        WatchDevice();
        bool pausePressed = pauseAction.WasPressedThisFrame();
        if (shown == GamePhase.Playing) { if (pausePressed) Send(GameState.RequestPause); }
        else if (shown == GamePhase.Paused) { if (current.AcceptsInput && (pausePressed || backAction.WasPressedThisFrame())) Send(GameState.RequestResume); }

        // Space also confirms, unless the project's own Submit action already has it
        if (current != null && current.AcceptsInput && spaceAction.WasPressedThisFrame() && EventSystem.current != null
            && (submitAction == null || !submitAction.WasPressedThisFrame()))
        {
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected != null) ExecuteEvents.Execute(selected, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
        }
    }

    private void WatchDevice()
    {
        Keyboard k = Keyboard.current;
        if (k != null && k.anyKey.wasPressedThisFrame) UsingGamepad = false;
        Gamepad g = Gamepad.current;
        if (g != null && (g.leftStick.ReadValue().sqrMagnitude > 0.25f || g.buttonSouth.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame
            || g.buttonNorth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame)) UsingGamepad = true;
    }
}
