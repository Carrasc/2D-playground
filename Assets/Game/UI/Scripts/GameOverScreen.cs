using UnityEngine;

/// The end of a run: how far, how much, and straight back in.
public class GameOverScreen : UIScreen
{
    [SerializeField] private MenuRow retry, quit;
    [SerializeField] private PixelText waveText, scoreText, bestText;
    [SerializeField] private GameObject newBest, best;
    [SerializeField] private string waveFormat = "Wave {0}", bestFormat = "Best {0:N0}";

    protected override void OnInit()
    {
        retry.Activated += _ => ui.Send(GameState.RequestRestart);
        quit.Activated += _ => ui.Send(GameState.RequestQuit);
    }

    protected override void OnOpen()
    {
        waveText.Text = string.Format(waveFormat, GameState.Wave);
        scoreText.SetNumber(GameState.Score);
        bestText.Text = string.Format(System.Globalization.CultureInfo.InvariantCulture, bestFormat, GameState.BestScore);
        newBest.SetActive(GameState.IsNewBest);
        best.SetActive(!GameState.IsNewBest);
    }
}
