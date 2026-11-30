using UnityEngine;

/// <summary>
/// 점프맵 고정 장애물(용암 데스존, 가시 등) 트리거 컴포넌트.
/// 카드 특성과 무관하게 플레이어가 닿으면 즉시 마지막 안전 지점으로 리스폰시킵니다.
/// </summary>
public class HJumpMapHazard : MonoBehaviour
{
    [Header("[용암 데스존 연출 설정]")]
    [Tooltip("용암 머티리얼이 적용된 경우 UV를 천천히 흘러가게 연출할지 여부")]
    public bool animateLavaFlow = true;
    public Vector2 lavaScrollSpeed = new Vector2(0.025f, 0.018f);
    public Vector2 lavaTiling = new Vector2(12f, 24f);

    private Collider _hazardCollider;
    private float _lastTriggerTime = -10f;
    private static HPlatformerPlayer _cachedPlayer;

    private void Awake()
    {
        _hazardCollider = GetComponent<Collider>();
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        // CharacterController가 Rigidbody 없이도 용암 표면에 닿는 즉시 100% 판정되도록 바운드 교차 검사
        if (_hazardCollider != null && Time.time - _lastTriggerTime > 0.25f)
        {
            if (_cachedPlayer == null)
                _cachedPlayer = HPlatformerPlayer.I != null ? HPlatformerPlayer.I : FindObjectOfType<HPlatformerPlayer>();

            if (_cachedPlayer != null && _cachedPlayer.gameObject.activeInHierarchy)
            {
                Vector3 footPos = _cachedPlayer.GetFootPosition();
                Bounds b = _hazardCollider.bounds;
                if (footPos.x >= b.min.x && footPos.x <= b.max.x &&
                    footPos.z >= b.min.z && footPos.z <= b.max.z &&
                    footPos.y <= b.max.y + 0.25f && footPos.y >= b.min.y - 2.0f)
                {
                    TriggerPlayerRespawn(_cachedPlayer);
                }
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryTriggerHazard(other.gameObject);
    }

    private void OnTriggerStay(Collider other)
    {
        TryTriggerHazard(other.gameObject);
    }

    private void OnCollisionEnter(Collision collision)
    {
        TryTriggerHazard(collision.gameObject);
    }

    private void OnCollisionStay(Collision collision)
    {
        TryTriggerHazard(collision.gameObject);
    }

    private void TryTriggerHazard(GameObject hitObj)
    {
        if (Time.time - _lastTriggerTime <= 0.25f) return;

        var player = hitObj.GetComponent<HPlatformerPlayer>();
        if (player == null)
        {
            player = hitObj.GetComponentInParent<HPlatformerPlayer>();
        }

        if (player == null) return;

        TriggerPlayerRespawn(player);
    }

    private void TriggerPlayerRespawn(HPlatformerPlayer player)
    {
        if (player == null || player.IsDying) return;
        _lastTriggerTime = Time.time;
        bool isForest = HChapterContext.GetActiveSceneChapter() == HChapterContext.ChapterForest;
        bool isSwamp = gameObject.name.IndexOf("Swamp", System.StringComparison.OrdinalIgnoreCase) >= 0;
        bool isFall = gameObject.name.IndexOf("Fall", System.StringComparison.OrdinalIgnoreCase) >= 0;
        bool isLava = !isForest && (gameObject.name.IndexOf("Lava", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                      gameObject.name.IndexOf("SpikeFloor", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                      isFall);
        bool isFire = !isLava && gameObject.name.IndexOf("Fire", System.StringComparison.OrdinalIgnoreCase) >= 0;
        bool isWater = isForest && (isSwamp || isFall);

        HPlatformerPlayer.EDeathCause cause = isFire
            ? HPlatformerPlayer.EDeathCause.Fire
            : (isWater
                ? HPlatformerPlayer.EDeathCause.Water
                : (isLava ? HPlatformerPlayer.EDeathCause.Lava : HPlatformerPlayer.EDeathCause.Spike));
        string reason = isFire
            ? "불길에 휩싸였습니다"
            : (isSwamp ? "깊은 숲 늪에 빠졌습니다" : (isWater ? "숲 협곡 수면에 빠졌습니다" : (isLava ? "용암/낙하 구역에 빠졌습니다" : "위험 지대에 닿았습니다")));
        Debug.Log($"<color=red>[데스존 발동]</color> 플레이어가 '{gameObject.name}'에 닿아 사망합니다 ({cause}).");
        player.Die(cause, reason, transform.position);
    }
}
