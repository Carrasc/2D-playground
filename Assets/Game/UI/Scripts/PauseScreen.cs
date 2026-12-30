using UnityEngine;

/// Resume, settings, restart, quit, and a quiet reminder of the controls.
public class PauseScreen : UIScreen
{
    private const string VolumeKey = "ui.volume";

    [SerializeField] private MenuRow resume, volume, fullscreen, restart, quit;
    [SerializeField] private VolumeStrip strip;
    [SerializeField] private PixelText fullscreenValue;
    [SerializeField] private string onText = "On", offText = "Off";
    [SerializeField] private ControlsHint hint;
    [SerializeField] private TakenUpgradesView taken;

    private int level;
    private bool isFull;

    protected override void OnInit()
    {
        SetVolume(PlayerPrefs.GetInt(VolumeKey, 10), false);
        resume.Activated += _ => ui.Send(GameState.RequestResume);
        restart.Activated += _ => ui.Send(GameState.RequestRestart);
        quit.Activated += _ => ui.Send(GameState.RequestQuit);
        volume.Adjusted += d => SetVolume(level + d, true);
        strip.Changed += v => SetVolume(v, true);
        fullscreen.Activated += _ => ToggleFullscreen();
        fullscreen.Adjusted += _ => ToggleFullscreen();
    }

    protected override void OnOpen() { isFull = Screen.fullScreen; ShowFullscreen(); hint.Refresh(ui.UsingGamepad); taken.Refresh(); }

    private void SetVolume(int value, bool save)
    {
        level = Mathf.Clamp(value, 0, 10);
        AudioListener.volume = level / 10f;
        strip.Show(level);
        if (save) PlayerPrefs.SetInt(VolumeKey, level);
    }

    private void ToggleFullscreen()
    {
        isFull = !isFull;
        Screen.fullScreen = isFull;     // takes effect at the end of the frame
        ShowFullscreen();
    }

    private void ShowFullscreen() { fullscreenValue.Text = isFull ? onText : offText; }
}
