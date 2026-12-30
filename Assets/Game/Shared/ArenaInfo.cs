using UnityEngine;

/// Describes the playable arena. There is exactly one in the level.
public class ArenaInfo : MonoBehaviour
{
    public static ArenaInfo Instance { get; private set; }

    public Bounds bounds;           // World-space playable area. Anything outside it is out of the level.
    public Transform playerStart;

    private void Awake() { Instance = this; }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(bounds.center, bounds.size);
    }
}
