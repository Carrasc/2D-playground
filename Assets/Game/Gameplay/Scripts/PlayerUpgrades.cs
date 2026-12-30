using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Random = UnityEngine.Random;

public enum UpgradeCategory { Blade, Dash, Elements, Survival, Mobility }

/// The roguelike part: the list of upgrades, which three are offered, and what taking one changes.
/// Everything lives in the current scene, so a restart starts clean.
public class PlayerUpgrades : MonoBehaviour
{
    private class Upgrade
    {
        public string id, title;
        public UpgradeRarity rarity;
        public UpgradeCategory category;
        public int maxLevel, level;
        public Func<int, string> line;      // Text for the level this pick would give
        public Action<int> apply;           // Called with the new level
        public bool Available { get { return level < maxLevel; } }
    }

    [SerializeField] private float dashExplosionRadius = 2.4f;
    [SerializeField] private int dashExplosionDamage = 80;

    [Header("Offers")]
    [SerializeField] private float rareWeight = 0.35f;          // Compared to 1 for a common one, in wave 1
    [SerializeField] private float rareWeightPerWave = 0.06f;
    [SerializeField] private float maxRareWeight = 1.2f;
    [SerializeField] private float legendaryWeight = 0.06f;     // Outside the boss waves, from this wave on:
    [SerializeField] private int legendaryFrom = 6;
    [SerializeField] private int bossEvery = 5;                 // These waves always offer a legendary one
    [SerializeField] private int sureRareFrom = 3;              // From this wave on every offer has a rare one

    private readonly List<Upgrade> upgrades = new List<Upgrade>();
    private readonly List<string> lastOffer = new List<string>();
    private readonly int[] picksPerCategory = new int[5];
    private PlayerCombat combat;
    private PlayerHealth health;
    private PlayerPowers powers;
    private CharacterController2D controller;

    private static readonly int[] killsPerHeart = { 0, 10, 7, 5 };
    private int lifesteal, explosion, killCount;

    private void OnEnable() { Enemy.Killed += OnKilled; }
    private void OnDisable() { Enemy.Killed -= OnKilled; }

    public void Setup(GameObject player)
    {
        combat = player.GetComponent<PlayerCombat>();
        health = player.GetComponent<PlayerHealth>();
        controller = player.GetComponent<CharacterController2D>();
        if (!player.TryGetComponent(out powers))
            powers = player.AddComponent<PlayerPowers>();

        const UpgradeRarity common = UpgradeRarity.Common, rare = UpgradeRarity.Rare, legendary = UpgradeRarity.Legendary;
        const UpgradeCategory blade = UpgradeCategory.Blade, dash = UpgradeCategory.Dash, elements = UpgradeCategory.Elements,
            survival = UpgradeCategory.Survival, mobility = UpgradeCategory.Mobility;

        // The player's own numbers without upgrades
        float damage = combat.attackDamage, dashDamage = combat.dashDamage, rate = combat.attackRate, range = combat.attackRange;
        float cooldown = controller.dashCooldown, distance = controller.dashDistance, refund = combat.dashKillRefund;
        float safeTime = health.invulnerableTime;
        int jumps = controller.amountOfJumps;
        float pogoSpeed = combat.pogoSpeed;
        Vector3 blade0 = combat.attackPoint.localPosition;

        // ---- Blade ----
        Add("damage", "Sharp Edge", common, blade, 5, l => "Sword hits deal 30% more damage",
            l => combat.attackDamage = Mathf.RoundToInt(damage * (1f + 0.3f * l)));
        Add("attack_speed", "Quick Hands", common, blade, 4, l => "Attack 20% faster",
            l => combat.attackRate = rate * (1f + 0.2f * l));
        Add("reach", "Long Blade", common, blade, 3, l => "Sword reaches 20% further", l =>
        {
            // A bigger circle further out keeps the area right next to the player covered
            float extra = range * 0.2f * l;
            combat.attackRange = range + extra;
            combat.attackPoint.localPosition = blade0 + Vector3.right * extra;
            powers.reach = l;
        });
        Add("crit", "Keen Eye", rare, blade, 3, l => Percent(PlayerPowers.CritChance[l]) + " chance to deal " + Number(PlayerPowers.CritDamage) + "x damage",
            l => powers.crit = l);
        Add("execute", "Last Rite", rare, blade, 3, l => "Hits finish enemies under " + Percent(PlayerPowers.ExecuteBelow[l]) + " health",
            l => powers.execute = l);
        Add("momentum", "Battle Rhythm", rare, blade, 2, l => "Each kill in a row: +" + Percent(PlayerPowers.MomentumPerKill[l]) + " damage, up to " + Percent(PlayerPowers.MomentumPerKill[l] * PlayerPowers.MomentumSteps),
            l => powers.momentum = l);
        Add("parry", "Mirror Steel", rare, blade, 1, l => "Strike as a hit lands to parry and stagger",
            l => powers.parry = true);
        Add("sword_wave", "Cutting Wind", legendary, blade, 1, l => "Every third swing sends a blade of wind",
            l => powers.swordWave = l);
        Add("berserk", "Red Moon", legendary, blade, 1, l => PlayerPowers.BerserkHearts + " blossoms or less: 2x damage, 50% faster",
            l => powers.berserk = l);

        // ---- Dash ----
        Add("dash_distance", "Far Wind", common, dash, 3, l => "Dash 25% further",
            l => controller.dashDistance = distance * (1f + 0.25f * l));
        Add("dash_cooldown", "Swift Wind", common, dash, 4, l => "Dash recharges in " + Number(cooldown * Mathf.Pow(0.8f, l)) + " s, was " + Number(cooldown * Mathf.Pow(0.8f, l - 1)) + " s",
            l => controller.dashCooldown = cooldown * Mathf.Pow(0.8f, l));
        Add("dash_damage", "Iron Wind", common, dash, 4, l => "Dash deals 50% more damage",
            l => combat.dashDamage = Mathf.RoundToInt(dashDamage * (1f + 0.5f * l)));
        Add("dash_charge", "Twin Wind", rare, dash, 1, l => "Hold one more dash",
            l => controller.AddDashCharge());
        Add("dash_flow", "Flow", rare, dash, 2, l => "Dash kills give back " + Percent(refund + 0.25f * l) + " of a dash",
            l => combat.dashKillRefund = refund + 0.25f * l);
        Add("dash_explosion", "Thunder Step", rare, dash, 3, l => "Dash kills explode for " + dashExplosionDamage * l + " damage",
            l => explosion = l);
        Add("shadow", "Shadow Step", legendary, dash, 1, l => "A shadow repeats your dash cut",
            l => powers.shadow = l);

        // ---- Elements ----
        Add("burn", "Ember Blade", rare, elements, 3, l => "Hits burn for " + Percent(PlayerPowers.BurnShare[l]) + " more damage in " + Number(PlayerPowers.BurnTime) + " s",
            l => powers.burn = l);
        Add("frost", "Winter Edge", rare, elements, 3, l => "Hits slow enemies by " + Percent(PlayerPowers.FrostSlow[l]) + " for " + Number(PlayerPowers.FrostTime) + " s",
            l => powers.frost = l);
        Add("chain", "Storm Thread", rare, elements, 3, l => "Lightning leaps to " + l + (l == 1 ? " enemy, " : " enemies, ") + Percent(PlayerPowers.ChainShare) + " damage",
            l => powers.chain = l);

        // ---- Survival ----
        Add("heart", "Full Bloom", common, survival, 5, l => "One more blossom, and heal 2",
            l => health.AddMaxHeart(2));
        Add("magnet", "Drifting Petals", common, survival, 2, l => "Blossoms fly " + Number(PlayerPowers.MagnetRange[l]) + "x further and drop more",
            l => powers.magnet = l);
        Add("lifesteal", "Blood Oath", rare, survival, 3, l => "Heal a blossom every " + KillsPerHeart(l) + " kills, slower in later waves",
            l => lifesteal = l);
        Add("guard", "Second Breath", rare, survival, 2, l => "Safe for " + Number(safeTime + 0.6f * l) + " s after a hit, was " + Number(safeTime + 0.6f * (l - 1)) + " s",
            l => health.invulnerableTime = safeTime + 0.6f * l);
        Add("thorns", "Rose Thorns", rare, survival, 3, l => "Getting hit blasts enemies for " + PlayerPowers.ThornDamage[l],
            l => powers.thorns = l);
        Add("petal_guard", "Petal Guard", rare, survival, 3, l => "Petals block one hit, back after " + Number(PlayerPowers.GuardTime[l]) + " s",
            l => powers.petalGuard = l);
        Add("second_life", "Rebirth", legendary, survival, 1, l => "Once, rise again with half your blossoms",
            l => powers.secondLife = true);

        // ---- Mobility ----
        Add("move_speed", "Light Feet", common, mobility, 4, l => "Run 15% faster",
            l => controller.speedMultiplier = 1f + 0.15f * l);
        Add("jump_height", "High Spirit", common, mobility, 3, l => "Jump 20% higher",
            l => controller.jumpHeightMultiplier = 1f + 0.2f * l);
        Add("double_jump", "Cloud Step", rare, mobility, 1, l => "A third jump in mid-air",
            l => controller.amountOfJumps = jumps + l);
        Add("pogo", "Falling Star", rare, mobility, 2, l => "Downward strikes blast for " + PlayerPowers.PogoDamage[l] + ", bounce higher", l =>
        {
            powers.pogo = l;
            combat.pogoSpeed = pogoSpeed + 4f * l;
        });
    }

    private void Add(string id, string title, UpgradeRarity rarity, UpgradeCategory category, int maxLevel, Func<int, string> line, Action<int> apply)
    {
        upgrades.Add(new Upgrade { id = id, title = title, rarity = rarity, category = category, maxLevel = maxLevel, line = line, apply = apply });
    }

    private static string Percent(float value) { return Mathf.RoundToInt(value * 100f) + "%"; }
    // Whole numbers without decimals, and never a decimal comma
    private static string Number(float value)
    {
        bool whole = Mathf.Abs(value - Mathf.Round(value)) < 0.01f;
        return value.ToString(whole ? "0" : "0.0", CultureInfo.InvariantCulture);
    }

    // ---- Offers ----

    /// Fills the list with different upgrades that can still be taken, after the given wave (GameState.Wave).
    /// They come from different categories, none was in the last offer, one leans towards what the player already has.
    public void FillOffer(List<UpgradeInfo> offer, int count)
    {
        int wave = GameState.Wave;
        List<Upgrade> chosen = new List<Upgrade>();
        int leaning = Random.Range(0, count);

        for (int slot = 0; slot < count; slot++)
        {
            UpgradeRarity rarity = RollRarity(wave);
            if (slot == 0 && wave > 0 && wave % bossEvery == 0)
                rarity = UpgradeRarity.Legendary;
            else if (slot == 1 && wave >= sureRareFrom && !chosen.Exists(u => u.rarity == UpgradeRarity.Rare))
                rarity = UpgradeRarity.Rare;

            Upgrade next = Choose(rarity, slot == leaning, chosen);
            if (next == null)
                break;
            chosen.Add(next);
        }

        // The guaranteed ones should not always be on the same card
        for (int i = chosen.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (chosen[i], chosen[j]) = (chosen[j], chosen[i]);
        }

        offer.Clear();
        lastOffer.Clear();
        foreach (Upgrade upgrade in chosen)
        {
            lastOffer.Add(upgrade.id);
            offer.Add(new UpgradeInfo
            {
                id = upgrade.id, title = upgrade.title, description = upgrade.line(upgrade.level + 1),
                rarity = upgrade.rarity, level = upgrade.level + 1, maxLevel = upgrade.maxLevel
            });
        }
    }

    private UpgradeRarity RollRarity(int wave)
    {
        float rare = Mathf.Min(maxRareWeight, rareWeight + rareWeightPerWave * Mathf.Max(0, wave - 1));
        float legendary = wave >= legendaryFrom ? legendaryWeight : 0f;
        float roll = Random.value * (1f + rare + legendary);
        return roll < 1f ? UpgradeRarity.Common : roll < 1f + rare ? UpgradeRarity.Rare : UpgradeRarity.Legendary;
    }

    // Gives up the wishes one by one when nothing fits: rarity first, then a new category, then not repeating the last offer
    private Upgrade Choose(UpgradeRarity rarity, bool leaning, List<Upgrade> chosen)
    {
        bool NewCategory(Upgrade u) { return !chosen.Exists(c => c.category == u.category); }
        bool Fresh(Upgrade u) { return !lastOffer.Contains(u.id); }

        List<Upgrade> all = upgrades.FindAll(u => u.Available && !chosen.Contains(u));
        List<Upgrade> fits = all.FindAll(u => u.rarity == rarity && NewCategory(u) && Fresh(u));
        // Next to a promised rarity nothing else may stand in for it, except when it has run out
        if (fits.Count == 0 && rarity != UpgradeRarity.Common)
            fits = all.FindAll(u => u.rarity == rarity && Fresh(u));
        if (fits.Count == 0 && rarity == UpgradeRarity.Legendary)
            fits = all.FindAll(u => u.rarity == rarity);
        if (fits.Count == 0 && rarity == UpgradeRarity.Legendary)
            fits = all.FindAll(u => u.rarity == UpgradeRarity.Rare && NewCategory(u) && Fresh(u));
        if (fits.Count == 0)
            fits = all.FindAll(u => u.rarity != UpgradeRarity.Legendary && NewCategory(u) && Fresh(u));
        if (fits.Count == 0)
            fits = all.FindAll(Fresh);
        if (fits.Count == 0)
            fits = all;
        if (fits.Count == 0)
            return null;

        // First the category, so big categories are not offered more often. Then one of its upgrades.
        List<UpgradeCategory> categories = new List<UpgradeCategory>();
        foreach (Upgrade upgrade in fits)
            if (!categories.Contains(upgrade.category))
                categories.Add(upgrade.category);

        float total = 0f;
        foreach (UpgradeCategory c in categories)
            total += CategoryWeight(c, leaning);
        float roll = Random.value * total;
        UpgradeCategory category = categories[categories.Count - 1];
        foreach (UpgradeCategory c in categories)
        {
            roll -= CategoryWeight(c, leaning);
            if (roll > 0f)
                continue;
            category = c;
            break;
        }

        List<Upgrade> last = fits.FindAll(u => u.category == category);
        return last[Random.Range(0, last.Count)];
    }

    // The leaning card strongly prefers the categories the player has already chosen from
    private float CategoryWeight(UpgradeCategory category, bool leaning)
    {
        return leaning ? 0.25f + 2f * picksPerCategory[(int)category] : 1f;
    }

    public void Apply(string id)
    {
        Upgrade upgrade = upgrades.Find(u => u.id == id);
        if (upgrade == null || !upgrade.Available)
            return;
        upgrade.level++;
        picksPerCategory[(int)upgrade.category]++;
        upgrade.apply(upgrade.level);
    }

    public int LevelOf(string id)
    {
        Upgrade upgrade = upgrades.Find(u => u.id == id);
        return upgrade != null ? upgrade.level : 0;
    }

    // ---- Kills ----

    // Bigger waves would heal more and more, so every ten waves it takes more kills
    private static int KillsPerHeart(int level) { return killsPerHeart[level] * (1 + WaveDirector.Tens); }

    private void OnKilled(Enemy enemy, DamageSource source)
    {
        if (health == null)
            return;

        if (lifesteal > 0 && ++killCount >= KillsPerHeart(lifesteal))
        {
            killCount = 0;
            health.Heal(1);
        }

        if (explosion > 0 && source == DamageSource.Dash)
            GameFx.Explode(enemy.transform.position + Vector3.up * 0.5f, dashExplosionRadius + 0.4f * (explosion - 1), dashExplosionDamage * explosion, 0);
    }
}
