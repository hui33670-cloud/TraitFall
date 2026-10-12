using UnityEngine;

/// <summary>
/// 순찰 몹 (프로토타입). 발판 위를 좌우(오브젝트 로컬 X축)로 왕복합니다.
/// - 옆/아래에서 닿으면 플레이어가 즉시 리스폰
/// - 위에서 내려 밟으면(낙하 중 + 발이 몹 위쪽) 몹이 처치되고 플레이어는 위로 튕겨 오름
/// - 처치된 몹은 플레이어가 리스폰하거나 스테이지를 다시 시작하면 되살아남
/// 오브젝트 원점은 몹이 서 있는 바닥면입니다.
/// </summary>
public class HPatrolMob : HStageObject
{
    [Header("[순찰]")]
    [Tooltip("원점에서 좌우로 움직이는 거리(m)")]
    public float patrolRange = 2.0f;
    public float patrolSpeed = 1.8f;
    [Tooltip("여러 마리를 놓을 때 서로 위치가 어긋나도록 주는 시작 위상(초)")]
    public float timeOffset = 0f;

    [Header("[전투]")]
    public float contactRadius = 0.75f;
    [Tooltip("밟아서 처치했을 때 플레이어가 튕겨 오르는 힘")]
    public float stompBounce = 11f;
    public Color bodyColor = new Color(0.85f, 0.25f, 0.3f, 1f);

    private Vector3 _origin;
    private Vector3 _axis;
    private Transform _visualRoot;
    private Collider _contact;
    private bool _isDefeated;
    private float _lastX;

    private void Awake()
    {
        _origin = transform.position;
        _axis = transform.right;

        _visualRoot = new GameObject("Visual").transform;
        _visualRoot.SetParent(transform, false);

        var body = CreatePart(PrimitiveType.Sphere, "Body", _visualRoot, new Vector3(0f, 0.5f, 0f), new Vector3(1.0f, 0.9f, 1.0f), false);
        Paint(body, bodyColor, bodyColor * 0.25f);

        var white = Color.white;
        var black = new Color(0.05f, 0.04f, 0.05f, 1f);
        for (int side = -1; side <= 1; side += 2)
        {
            var eye = CreatePart(PrimitiveType.Sphere, "Eye", _visualRoot, new Vector3(0.22f * side, 0.62f, 0.38f), Vector3.one * 0.26f, false);
            Paint(eye, white, Color.black);
            var pupil = CreatePart(PrimitiveType.Sphere, "Pupil", _visualRoot, new Vector3(0.22f * side, 0.62f, 0.5f), Vector3.one * 0.12f, false);
            Paint(pupil, black, Color.black);
            var brow = CreatePart(PrimitiveType.Cube, "Brow", _visualRoot, new Vector3(0.22f * side, 0.8f, 0.4f), new Vector3(0.3f, 0.06f, 0.06f), false);
            brow.transform.localRotation = Quaternion.Euler(0f, 0f, -22f * side);
            Paint(brow, black, Color.black);

            var foot = CreatePart(PrimitiveType.Sphere, "Foot", _visualRoot, new Vector3(0.25f * side, 0.1f, 0.05f), new Vector3(0.3f, 0.2f, 0.4f), false);
            Paint(foot, bodyColor * 0.6f, Color.black);
        }

        var contact = gameObject.AddComponent<SphereCollider>();
        contact.isTrigger = true;
        contact.radius = contactRadius;
        contact.center = new Vector3(0f, 0.55f, 0f);
        _contact = contact;
    }

    private void OnEnable()
    {
        HPlatformerPlayer.OnRespawned += HandlePlayerRespawned;
    }

    private void OnDisable()
    {
        HPlatformerPlayer.OnRespawned -= HandlePlayerRespawned;
    }

    private void HandlePlayerRespawned()
    {
        ResetObject();
    }

    private void Update()
    {
        if (_isDefeated || _visualRoot == null) return;

        float range = Mathf.Max(0.1f, patrolRange);
        float phase = (Time.time + timeOffset) * patrolSpeed / range;
        float x = Mathf.Sin(phase) * range;

        transform.position = _origin + _axis * x;

        float deltaX = x - _lastX;
        if (Mathf.Abs(deltaX) > 0.0001f)
            _visualRoot.localRotation = Quaternion.Euler(0f, deltaX > 0f ? 90f : -90f, 0f);
        _lastX = x;
    }

    private void OnTriggerStay(Collider other)
    {
        if (_isDefeated) return;
        if (!TryGetPlayer(other, out var player)) return;

        bool isAbove = player.GetFootPosition().y >= transform.position.y + 0.55f;
        bool isFalling = player.Velocity.y <= 0.5f;

        if (isAbove && isFalling)
        {
            Defeat();
            player.LaunchUpward(stompBounce);
            Debug.Log("<color=lime>[몹 처치]</color> 몹을 밟아 처치했습니다.");
        }
        else
        {
            KillPlayer(player, "몹에게 닿았습니다");
        }
    }

    private void Defeat()
    {
        _isDefeated = true;
        if (_visualRoot != null) _visualRoot.gameObject.SetActive(false);
        if (_contact != null) _contact.enabled = false;
    }

    public override void ResetObject()
    {
        if (_visualRoot == null) return; // 아직 한 번도 활성화되지 않은 몹
        _isDefeated = false;
        _visualRoot.gameObject.SetActive(true);
        if (_contact != null) _contact.enabled = true;
        transform.position = _origin;
        _lastX = 0f;
    }
}
