using UnityEngine;

/// <summary>
/// Spawns a lava splash effect when the player dies in this lava zone.
/// Attach next to HJumpMapHazard on a lava death-zone object. It only observes the player
/// (IsDying + LastDeathCause), so the shared HJumpMapHazard / HPlatformerPlayer scripts stay untouched.
/// </summary>
// No [RequireComponent]: other systems (e.g. the tutorial backdrop clone) strip colliders from copies of the lava.
public class TraitFallLavaDeathFX : MonoBehaviour
{
    [Tooltip("Splash effect prefab spawned on the lava surface")]
    [SerializeField] GameObject splashPrefab;
    [Tooltip("Extra margin around the lava bounds (XZ) where a death still counts as this lava")]
    [SerializeField] float boundsMargin = 1.0f;
    [Tooltip("Height offset above the lava surface")]
    [SerializeField] float surfaceOffset = 0.02f;

    Collider _col;
    HPlatformerPlayer _player;
    bool _wasDying;

    void Awake() => _col = GetComponent<Collider>();

    void Update()
    {
        if (splashPrefab == null || _col == null) return;
        if (_player == null)
        {
            _player = FindFirstObjectByType<HPlatformerPlayer>();
            if (_player == null) return;
        }

        bool dying = _player.IsDying;
        if (dying && !_wasDying && HPlatformerPlayer.LastDeathCause == HPlatformerPlayer.EDeathCause.Lava)
            TrySpawn(_player.GetFootPosition());
        _wasDying = dying;
    }

    void TrySpawn(Vector3 foot)
    {
        Bounds b = _col.bounds;
        if (foot.x < b.min.x - boundsMargin || foot.x > b.max.x + boundsMargin ||
            foot.z < b.min.z - boundsMargin || foot.z > b.max.z + boundsMargin)
            return; // died somewhere else

        Vector3 pos = new Vector3(foot.x, b.max.y + surfaceOffset, foot.z);
        Instantiate(splashPrefab, pos, Quaternion.identity);
    }
}
