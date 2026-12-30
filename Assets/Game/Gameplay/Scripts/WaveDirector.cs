using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// Endless waves. The first ones are written by hand, each with a new idea. After that every wave picks a theme and
/// fills it up. Every fifth wave is a boss. First the fighters get better, from lateFrom on the waves also get bigger.
public class WaveDirector : MonoBehaviour
{
    [Serializable]
    public class Kind
    {
        public string name;
        public EnemyAI prefab;
        public SpawnKind spawnKind;
        public int cost = 1;
    }

    [Serializable]
    public class Group
    {
        public string kind;
        public int count = 1;
    }

    [Serializable]
    public class Plan
    {
        public string name;
        public Group[] groups;
        public int elites;
    }

    [Serializable]
    public class BossPlan
    {
        public EnemyAI prefab;
        public SpawnKind spawnKind;
        public Group[] helpers;         // One group joins at each new phase
    }

    public static WaveDirector Instance { get; private set; }

    [Tooltip("The one slider for the whole game: 0.5 relaxed, 1 normal, 1.5 brutal")]
    [Range(0.5f, 1.5f)] public float difficulty = 1f;

    [SerializeField] private Kind[] kinds;
    [Tooltip("Wave 1, 2, 3... Every fifth wave is a boss and is not in this list")]
    [SerializeField] private Plan[] openingWaves;
    [Tooltip("Mixes for all later waves. The counts are proportions")]
    [SerializeField] private Plan[] themes;
    [SerializeField] private BossPlan[] bosses;

    [Header("How many")]
    [SerializeField] private int firstAlive = 3;                // Enemies at the same time in wave 1
    [SerializeField] private float alivePerWave = 0.7f;
    [SerializeField] private int maxAlive = 7;
    [SerializeField] private float themeBudget = 17f;           // Cost of the first theme wave
    [SerializeField] private float budgetPerWave = 1f;
    [SerializeField] private float maxBudget = 26f;
    [SerializeField] private float spawnInterval = 0.8f;

    [Header("How good")]
    [SerializeField] private float firstSkill = 0.15f;          // Combos, feints, dodges and aim: 0 none, 1 all the time
    [SerializeField] private float skillPerWave = 0.09f;
    [SerializeField] private float slowRhythm = 1.15f, fastRhythm = 0.4f;  // Seconds between attacks at skill 0 and 1
    [SerializeField] private int firstAttackers = 2;            // Attacks at the same time
    [SerializeField] private int maxAttackers = 4;
    [SerializeField] private int wavesPerAttacker = 4;

    [Header("How tough, from this wave on")]
    [SerializeField] private int scalingStart = 4;
    [SerializeField] private float healthPerWave = 0.08f;
    [SerializeField] private float speedPerWave = 0.012f;
    [SerializeField] private float maxSpeed = 1.25f;
    [SerializeField] private float cooldownPerWave = 0.03f;
    [SerializeField] private float minCooldown = 0.6f;
    [SerializeField] private float bossHealthPerRound = 0.4f;

    [Header("Late game: keeps growing when everything above has reached its limit")]
    [SerializeField] private int lateFrom = 20;
    [SerializeField] private float lateBudgetPerWave = 0.9f;
    [SerializeField] private float lateMaxBudget = 80f;
    [SerializeField] private int wavesPerExtraAlive = 6, lateMaxAlive = 14;
    [SerializeField] private int wavesPerExtraAttacker = 12, lateMaxAttackers = 7;
    [SerializeField] private int wavesPerExtraShooter = 15, lateMaxShooters = 4;
    [SerializeField] private int wavesPerExtraElite = 4, lateMaxElites = 14;
    [SerializeField] private float lateRhythm = 0.55f, lateSpawnInterval = 0.5f;    // Times the normal value, reached after lateLength waves
    [SerializeField] private int lateLength = 40;
    [Tooltip("From this wave on the blows of elites cost one blossom more, and their outline is thicker")]
    [SerializeField] private int deadlyElitesFrom = 30;
    [SerializeField] private int wavesPerExtraHelper = 15;      // Of a boss
    [SerializeField] private float lateBossHealthPerWave = 0.04f;

    [Header("Elites")]
    [SerializeField] private int firstEliteWave = 9;
    [SerializeField] private int maxElites = 4;
    [SerializeField] private Material eliteMaterial;
    [SerializeField] private Bomb eliteBomb;

    [Header("Between waves")]
    [SerializeField] private float startDelay = 1.5f;
    [SerializeField] private float rewardDelay = 1.2f;
    [SerializeField] private float breather = 2.5f;
    [SerializeField] private HeartPickup heartPrefab;
    [SerializeField, Range(0f, 1f)] private float heartDropChance = 0.05f;
    [Tooltip("Every ten waves the chance for a blossom is multiplied by this")]
    [SerializeField, Range(0f, 1f)] private float heartsPerTenWaves = 0.5f;
    [SerializeField, Range(0f, 1f)] private float minHeartDropChance = 0.01f;

    [Header("Spawn positions")]
    [SerializeField] private float minSpawnDistance = 8f;
    [SerializeField] private float maxSpawnDistance = 22f;

    private const int SolidMask = 1 << 8;
    private const int FloorMask = 1 << 8 | 1 << 11;

    private int Late { get { return Mathf.Max(0, wave - lateFrom); } }
    private float LateShare { get { return Mathf.Clamp01((float)Late / lateLength); } }
    /// How often ten waves have passed: 0 in waves 1 to 10, 1 in 11 to 20...
    public static int Tens { get { return Mathf.Max(0, GameState.Wave - 1) / 10; } }

    private Transform player;
    private PlayerHealth health;
    private EnemySquad squad;
    private EnemySpawnPoint[] spawnPoints;
    private readonly Dictionary<EnemySpawnPoint, float> lastUsed = new Dictionary<EnemySpawnPoint, float>();
    private int queued;             // Still to come in this wave, including those in an opening portal
    private int wave;
    private BossPlan boss;
    private readonly List<int> elitePlaces = new List<int>();

    private void Awake()
    {
        Instance = this;
        // The rest of the enemy brain, so the prefab needs nothing more than this component
        if (!TryGetComponent(out squad))
            squad = gameObject.AddComponent<EnemySquad>();
        if (!TryGetComponent(out NavMap _))
            gameObject.AddComponent<NavMap>();
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }
    private void OnEnable() { Enemy.Killed += OnKilled; }
    private void OnDisable() { Enemy.Killed -= OnKilled; }

    private void Start()
    {
        GameObject target = GameObject.FindWithTag("Player");
        if (target == null)
            return;
        player = target.transform;
        health = target.GetComponent<PlayerHealth>();   // Added by GameFlow when it was missing
        spawnPoints = FindObjectsByType<EnemySpawnPoint>();
        StartCoroutine(Run());
    }

    private void Update() { GameState.EnemiesLeft = queued + CountAlive(); }

    private static int CountAlive()
    {
        int count = 0;
        foreach (EnemyAI enemy in EnemyAI.All)
            if (!enemy.Life.IsDead)
                count++;
        return count;
    }

    // ---- Waves ----

    private IEnumerator Run()
    {
        yield return new WaitForSeconds(startDelay);

        for (wave = Mathf.Max(1, StartWave); ; wave++)
        {
            bool bossWave = wave % 5 == 0 && bosses.Length > 0;
            boss = bossWave ? bosses[(wave / 5 - 1) % bosses.Length] : null;
            List<Kind> enemies = bossWave ? new List<Kind>() : BuildWave();
            queued = bossWave ? 1 : enemies.Count;
            Tune();
            GameState.Wave = wave;
            GameState.EnemiesLeft = queued;
            GameState.RaiseWaveStarted(wave);
            yield return new WaitForSeconds(1f);

            if (bossWave)
                yield return SpawnBoss();
            else
                yield return SpawnAll(enemies);
            while (queued > 0 || CountAlive() > 0 || health.IsDead)
                yield return null;

            // Reward and rest
            boss = null;
            GameState.EnemiesLeft = 0;
            GameState.RaiseWaveCleared(wave);
            // A boss always leaves one. The other gift gets rarer
            if (bossWave)
                DropHeart(player.position + Vector3.up);
            if (Random.value < HeartScale)
                DropHeart(player.position + new Vector3(0.8f, 1f));
            yield return new WaitForSeconds(rewardDelay);

            // The offer waits if the game happens to be paused right now
            while (GameState.Phase != GamePhase.Playing)
                yield return null;
            if (GameFlow.Instance != null && GameFlow.Instance.OfferUpgrades())
                while (GameState.Phase != GamePhase.Playing)
                    yield return null;
            yield return new WaitForSeconds(breather);
        }
    }

    /// For trying out later waves: the wave the next run starts with (0 or 1 = from the beginning)
    public static int StartWave { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Clear() { StartWave = 0; }

    // How well and how eagerly the enemies of this wave fight
    private void Tune()
    {
        squad.skill = Mathf.Clamp01((firstSkill + skillPerWave * (wave - 1)) * difficulty);
        squad.rhythm = Mathf.Lerp(slowRhythm, fastRhythm, squad.skill) / difficulty;
        squad.maxAttackers = Mathf.Min(maxAttackers, firstAttackers + (wave - 1) / wavesPerAttacker);
        squad.maxShooters = wave < 4 ? 1 : wave < 15 ? 2 : 3;       // Huntresses and witches
        squad.rhythm *= Mathf.Lerp(1f, lateRhythm, LateShare);
        squad.maxAttackers = Mathf.Min(lateMaxAttackers, squad.maxAttackers + Late / wavesPerExtraAttacker);
        squad.maxShooters = Mathf.Min(lateMaxShooters, squad.maxShooters + Late / wavesPerExtraShooter);
        if (boss != null)
            squad.maxAttackers = Mathf.Min(3, 1 + Late / wavesPerExtraHelper);     // Helpers never pile onto the boss's own patterns
    }

    private Kind Find(string kindName) { return Array.Find(kinds, kind => kind.name == kindName); }

    private List<Kind> BuildWave()
    {
        List<Kind> result = new List<Kind>();
        int opening = wave - 1 - wave / 5;          // Position in the list without the boss waves
        Plan plan;
        if (opening < openingWaves.Length)
        {
            plan = openingWaves[opening];
            foreach (Group group in plan.groups)
                for (int i = 0; i < group.count; i++)
                    result.Add(Find(group.kind));
        }
        else
        {
            // Goes round the theme until the budget is spent
            plan = themes[Random.Range(0, themes.Length)];
            float budget = Mathf.Min(maxBudget, themeBudget + budgetPerWave * (wave - openingWaves.Length - 2));
            budget = Mathf.Min(lateMaxBudget, budget + lateBudgetPerWave * Late) * Mathf.Lerp(0.8f, 1.2f, difficulty - 0.5f);
            while (budget > 0f)
                foreach (Group group in plan.groups)
                    for (int i = 0; i < group.count && budget > 0f; i++)
                    {
                        Kind kind = Find(group.kind);
                        result.Add(kind);
                        budget -= kind.cost;
                    }
        }

        // The first two stay in place, so the idea of the wave is there from the start
        for (int i = result.Count - 1; i > 2; i--)
        {
            int j = Random.Range(2, i + 1);
            (result[i], result[j]) = (result[j], result[i]);
        }

        int elites = plan.elites + (wave >= firstEliteWave ? 1 + (wave - firstEliteWave) / 3 : 0);
        elitePlaces.Clear();
        for (int i = 0; i < Mathf.Min(Mathf.Min(elites, maxElites) + Mathf.Min(Late / wavesPerExtraElite, lateMaxElites - maxElites), result.Count); i++)
            elitePlaces.Add(Random.Range(0, result.Count));
        return result;
    }

    private IEnumerator SpawnAll(List<Kind> enemies)
    {
        int limit = Mathf.Min(maxAlive, firstAlive + Mathf.FloorToInt(alivePerWave * (wave - 1)));
        limit = Mathf.Min(lateMaxAlive, limit + Late / wavesPerExtraAlive);
        int opening = 0;    // Portals that are still opening
        for (int i = 0; i < enemies.Count; i++)
        {
            while (CountAlive() + opening >= limit || health.IsDead)
                yield return null;
            opening++;
            StartCoroutine(Spawn(enemies[i], elitePlaces.Contains(i), () => { opening--; queued--; }));
            yield return new WaitForSeconds(spawnInterval * Mathf.Lerp(1f, lateSpawnInterval, LateShare) * Random.Range(0.6f, 1.2f));
        }
    }

    private IEnumerator Spawn(Kind kind, bool elite, Action done)
    {
        Vector2 position = FindSpawnPosition(kind.spawnKind, minSpawnDistance, maxSpawnDistance);
        GameFx.Portal(PortalCenter(position, kind.spawnKind));
        yield return new WaitForSeconds(GameFx.PortalOpenTime);

        EnemyAI enemy = Instantiate(kind.prefab, position, Quaternion.identity);
        Toughen(enemy, 1f);
        if (elite)
            Elite.Make(enemy, (EliteKind)Random.Range(0, 5), eliteMaterial, eliteBomb, kind.prefab, wave >= deadlyElitesFrom);
        enemy.PlaceAt(position);
        done?.Invoke();
    }

    private void Toughen(EnemyAI enemy, float extraHealth)
    {
        int steps = Mathf.Max(0, wave - scalingStart + 1);
        enemy.Configure(
            (1f + healthPerWave * steps) * extraHealth * Mathf.Lerp(0.8f, 1.2f, difficulty - 0.5f),
            Mathf.Min(maxSpeed, 1f + speedPerWave * steps),
            Mathf.Max(minCooldown, 1f - cooldownPerWave * steps) / difficulty,
            Mathf.Lerp(1.12f, 0.82f, squad.skill));
    }

    // ---- Bosses ----

    private IEnumerator SpawnBoss()
    {
        Vector2 position = FindBossPosition();
        for (int i = 0; i < 3; i++)
        {
            GameFx.Portal(position + new Vector2((i - 1) * 1.2f, 1.6f));
            CameraShake.Shake(2f + i, 0.3f);
            yield return new WaitForSeconds(0.35f);
        }
        EnemyAI enemy = Instantiate(boss.prefab, position, Quaternion.identity);
        enemy.Configure(
            (1f + bossHealthPerRound * (wave / 5 - 1)) * (1f + lateBossHealthPerWave * Late) * Mathf.Lerp(0.75f, 1.25f, difficulty - 0.5f),
            1f, 1f / difficulty, Mathf.Lerp(1.12f, 0.85f, squad.skill));
        enemy.PlaceAt(position);
        if (Late > 0)
            CallHelpers(2);     // Later bosses do not come alone
        queued--;
    }

    /// The boss calls for help when it enters its next phase (2, 3).
    public void CallHelpers(int phase)
    {
        if (boss == null || phase - 2 < 0 || phase - 2 >= boss.helpers.Length)
            return;
        Group group = boss.helpers[phase - 2];
        int count = group.count + Late / wavesPerExtraHelper;
        for (int i = 0; i < count; i++)
        {
            queued++;
            StartCoroutine(Spawn(Find(group.kind), i == 0 && wave >= deadlyElitesFrom, () => queued--));
        }
    }

    // On the player's floor if it is wide enough, not right next to them
    private Vector2 FindBossPosition()
    {
        NavMap map = NavMap.Instance;
        NavBody body = NavMap.Giant;
        Vector2 best = default;
        float bestScore = float.MaxValue;
        if (body.ready)
            foreach (NavNode node in body.nodes)
            {
                Vector2 offset = node.position - (Vector2)player.position;
                float distance = Mathf.Abs(offset.x);
                if (node.wall != 0 || distance < 6f || distance > 16f || Mathf.Abs(offset.y) > 14f)
                    continue;
                float score = 2f * Mathf.Abs(offset.y) + Mathf.Abs(distance - 9f);
                if (score >= bestScore)
                    continue;
                int index = map.NodeAt(body, node.position + Vector2.up * 0.1f, 1f);
                score += 14f - map.RoomToWalk(body, index, 1, 7f) - map.RoomToWalk(body, index, -1, 7f);
                if (score >= bestScore)
                    continue;
                bestScore = score;
                best = node.position;
            }
        return bestScore < float.MaxValue ? best : FindSpawnPosition(SpawnKind.Ground, minSpawnDistance, maxSpawnDistance);
    }

    // ---- Spawning ----

    /// Moves an enemy that cannot get to the player through a portal to a place near them.
    public void Relocate(EnemyAI enemy)
    {
        GroundEnemyAI walker = enemy as GroundEnemyAI;
        Vector2 spot = default;
        if (walker != null && !FindWayBack(walker, out spot))
        {
            // The player stands where this one cannot go: it waits close by, or comes close first
            if (((Vector2)(enemy.transform.position - player.position)).sqrMagnitude < 144f)
                return;
            spot = FindSpawnPosition(SpawnKind.Ground, minSpawnDistance * 0.75f, maxSpawnDistance * 0.7f);
        }
        else if (walker == null)
            spot = FindSpawnPosition(SpawnKind.Air, minSpawnDistance * 0.75f, maxSpawnDistance * 0.7f);
        StartCoroutine(MoveThroughPortal(enemy, spot));
    }

    // A place near the player that really has a way to them
    private bool FindWayBack(GroundEnemyAI enemy, out Vector2 spot)
    {
        NavMap map = NavMap.Instance;
        spot = default;
        int searches = 0;
        for (int i = 0; i < 80 && searches < 8; i++)
        {
            if (!map.RandomNode(enemy.Nav, squad.LandingSpot, 5f, 11f, 2f + i * 0.1f, out spot))
                continue;
            searches++;
            if (map.HasWay(enemy.Nav, spot, squad.LandingSpot))
                return true;
        }
        return false;
    }

    /// How often that happened (tests read this)
    public int Relocations { get; private set; }

    private IEnumerator MoveThroughPortal(EnemyAI enemy, Vector2 position)
    {
        Relocations++;
        SpawnKind kind = enemy is GroundEnemyAI ? SpawnKind.Ground : SpawnKind.Air;
        GameFx.Portal(PortalCenter(enemy.transform.position, kind));
        enemy.SetHidden(true);
        yield return new WaitForSeconds(0.5f);

        GameFx.Portal(PortalCenter(position, kind));
        yield return new WaitForSeconds(GameFx.PortalOpenTime);
        if (enemy == null)
            yield break;
        enemy.PlaceAt(position);
        enemy.SetHidden(false);
    }

    private static Vector2 PortalCenter(Vector2 position, SpawnKind kind)
    {
        return kind == SpawnKind.Ground ? position + Vector2.up * 0.9f : position;
    }

    private Vector2 FindSpawnPosition(SpawnKind kind, float minDistance, float maxDistance)
    {
        // Spawn points in range, preferring the player's floor and points that were not used a moment ago
        EnemySpawnPoint best = null;
        float bestScore = float.MaxValue;
        EnemySpawnPoint nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (EnemySpawnPoint point in spawnPoints)
        {
            if (point == null || point.kind != kind)
                continue;
            Vector2 offset = point.transform.position - player.position;
            float distance = offset.magnitude;
            if (distance < minDistance)
                continue;
            if (distance < nearestDistance)
            {
                nearest = point;
                nearestDistance = distance;
            }
            float score = 2f * Mathf.Abs(offset.y) + Random.Range(0f, 8f);
            if (lastUsed.TryGetValue(point, out float time) && Time.time - time < 3f)
                score += 20f;
            if (distance <= maxDistance && score < bestScore)
            {
                best = point;
                bestScore = score;
            }
        }

        if (best == null && TryRandomPosition(kind, minDistance, maxDistance, out Vector2 random))
            return random;
        if (best == null)
            best = nearest;
        if (best != null)
        {
            lastUsed[best] = Time.time;
            return kind == SpawnKind.Ground ? SnapToFloor(best.transform.position) : (Vector2)best.transform.position;
        }
        return SnapToFloor(health.SafePosition);
    }

    // For places without spawn points: any free spot around the player
    private bool TryRandomPosition(SpawnKind kind, float minDistance, float maxDistance, out Vector2 position)
    {
        ArenaInfo arena = ArenaInfo.Instance;
        for (int i = 0; i < 40; i++)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            position = (Vector2)player.position + new Vector2(side * Random.Range(minDistance, Mathf.Min(maxDistance, 18f)), Random.Range(1f, 6f));
            if (kind == SpawnKind.Ground)
            {
                RaycastHit2D floor = Physics2D.Raycast(position, Vector2.down, 14f, FloorMask);
                if (!floor || floor.distance <= 0f)
                    continue;
                position = floor.point;
            }
            bool free = !Physics2D.OverlapBox(position + Vector2.up * 1.4f, new Vector2(1.5f, 2.3f), 0f, SolidMask);
            bool inside = arena == null || arena.bounds.Contains(new Vector3(position.x, position.y, arena.bounds.center.z));
            if (free && inside)
                return true;
        }
        position = default;
        return false;
    }

    private static Vector2 SnapToFloor(Vector2 point)
    {
        RaycastHit2D floor = Physics2D.Raycast(point + Vector2.up * 0.3f, Vector2.down, 8f, FloorMask);
        return floor && floor.distance > 0f ? floor.point : point;
    }

    // ---- Hearts ----

    private float HeartScale { get { return Mathf.Pow(heartsPerTenWaves, Tens); } }

    private void OnKilled(Enemy enemy, DamageSource source)
    {
        if (enemy.scoreValue <= 30)
            return;
        float extra = health != null && health.TryGetComponent(out PlayerPowers powers) ? powers.ExtraHeartDrops : 0f;
        if (Random.value < Mathf.Max(minHeartDropChance, (heartDropChance + extra) * HeartScale))
            DropHeart(enemy.transform.position + Vector3.up * 0.5f);
    }

    private void DropHeart(Vector2 position)
    {
        if (heartPrefab != null)
            Instantiate(heartPrefab, position, Quaternion.identity);
    }
}
