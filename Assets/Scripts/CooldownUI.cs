using UnityEngine;
using UnityEngine.UI;

// Dash cooldown overlay. It reads the real dash state, so it can never disagree with the player.
public class CooldownUI : MonoBehaviour
{
    public Image imageCooldown;
    public float cooldown = 5;      // Not used any more (the player owns the cooldown), kept so old scenes load cleanly

    private CharacterController2D player;

    void Update()
    {
        if (player == null)
        {
            GameObject playerObject = GameObject.FindWithTag("Player");
            if (playerObject == null || !playerObject.TryGetComponent(out player))
                return;
        }

        imageCooldown.fillAmount = player.DashCooldownFraction;
    }
}
