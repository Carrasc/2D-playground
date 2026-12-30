/// Tells the UI which enemy is the boss. The name comes first, because the UI reads it when the bar appears.
public static class BossTitle
{
    public static void Show(Enemy boss, string name)
    {
        GameState.BossName = name;
        GameState.Boss = boss;
    }

    public static void Hide(Enemy boss)
    {
        if (!ReferenceEquals(GameState.Boss, boss))
            return;
        GameState.Boss = null;
        GameState.BossName = null;
    }
}
