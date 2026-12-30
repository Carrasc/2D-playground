using System;
using UnityEngine;
using UnityEngine.UI;

/// Three cards between waves. Take one and go on.
public class UpgradeScreen : UIScreen
{
    [SerializeField] private UpgradeCard[] cards;
    [SerializeField] private UpgradeIcons icons;
    [SerializeField] private TakenUpgradesView taken;
    [SerializeField] private int cardPitch = 160;

    private int chosen = -1;
    private float confirm;

    protected override void OnInit() { foreach (UpgradeCard c in cards) c.Activated += OnCard; }

    protected override void OnOpen()
    {
        chosen = -1;
        int count = Mathf.Min(GameState.Offer.Count, cards.Length);
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i].gameObject.SetActive(i < count);
            if (i >= count) continue;
            ((RectTransform)cards[i].transform).anchoredPosition = new Vector2((i - (count - 1) * 0.5f) * cardPitch, 0f);
            cards[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = cards[(i + count - 1) % count], selectOnRight = cards[(i + 1) % count]
            };
            UpgradeInfo info = GameState.Offer[i];
            cards[i].Show(info, icons.Get(info), 0.06f * i);
        }
    }

    private void OnCard(MenuEntry item)
    {
        if (chosen >= 0) return;
        chosen = Array.IndexOf(cards, (UpgradeCard)item);
        confirm = 0.16f;
        Lock();
        for (int i = 0; i < cards.Length; i++) if (i != chosen) cards[i].Dismiss();
    }

    protected override void Update()
    {
        base.Update();
        if (!IsOpen || chosen < 0 || confirm <= 0f) return;
        confirm -= PixelCanvas.DeltaTime;
        if (confirm > 0f) return;
        if (chosen < GameState.Offer.Count) taken.Add(GameState.Offer[chosen], icons.Get(GameState.Offer[chosen]));     // gameplay clears the offer afterwards
        GameState.ChooseUpgrade(chosen);
    }
}
