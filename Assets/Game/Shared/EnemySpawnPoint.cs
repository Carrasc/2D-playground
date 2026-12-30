using UnityEngine;

public enum SpawnKind { Ground, Air }

/// Marks a place where enemies may appear. Placed by the level, read by the wave director.
public class EnemySpawnPoint : MonoBehaviour
{
    public SpawnKind kind = SpawnKind.Ground;

    private void OnDrawGizmos()
    {
        Gizmos.color = kind == SpawnKind.Ground ? Color.red : Color.cyan;
        Gizmos.DrawWireSphere(transform.position, 0.5f);
    }
}
