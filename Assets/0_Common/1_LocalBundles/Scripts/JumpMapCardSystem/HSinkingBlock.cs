using UnityEngine;

/// <summary>
/// 밟으면 천천히 가라앉고, 플레이어가 내려오면 천천히 원래 높이로 되돌아오는 블록.
/// PuzzleInteractableObject를 상속해 카드 타겟팅/호버 피드백/탑승자 감지 등 기존 인프라를 그대로 활용하되,
/// 가라앉는 동작 자체는 카드 트레잇 시스템(E_CardEffect)과 완전히 분리된 독자적인 로직으로 처리합니다.
/// 특성 카드는 부여할 수 없습니다(CanAcceptCard = false).
/// </summary>
public class HSinkingBlock : PuzzleInteractableObject
{
    [Header("[밟으면 가라앉는 블록]")]
    [Tooltip("최대로 가라앉는 깊이(m)")]
    public float sinkDepth = 1.5f;
    [Tooltip("가라앉는 속도(m/s)")]
    public float sinkSpeed = 0.8f;
    [Tooltip("플레이어가 내려오면 원래 높이로 복귀하는 속도(m/s)")]
    public float riseSpeed = 0.5f;

    private Vector3 _topPosition;
    private float _currentSinkOffset = 0f;

    /// <summary>가라앉는 도중일 수 있으므로 항상 무빙 발판으로 취급 — 체크포인트/리스폰 안전 판정용.</summary>
    public override bool IsMovingPlatform => true;

    /// <summary>밟으면 가라앉는 블록에는 어떤 특성 카드도 부여할 수 없습니다.</summary>
    public override bool CanAcceptCard(CardData card) => false;

    private void Awake()
    {
        // 부모 Awake가 private이라 가려지므로, 공용 초기화 + 가라앉기 원점을 함께 세팅
        InitializePlatformBase();
        _topPosition = transform.position;
    }

    private void Update()
    {
        var ridingPlayer = GetRidingPlayer();
        bool isWeighted = ridingPlayer != null;

        float targetOffset = isWeighted ? sinkDepth : 0f;
        float speed = isWeighted ? sinkSpeed : riseSpeed;

        float prevOffset = _currentSinkOffset;
        _currentSinkOffset = Mathf.MoveTowards(_currentSinkOffset, targetOffset, speed * Time.deltaTime);

        if (!Mathf.Approximately(_currentSinkOffset, prevOffset))
        {
            Vector3 targetPos = _topPosition + Vector3.down * _currentSinkOffset;
            Vector3 delta = targetPos - transform.position;
            transform.position = targetPos;
            if (ridingPlayer != null) ridingPlayer.ApplyExternalMotion(delta);
        }
    }

    public override CardData RemoveTrait()
    {
        CardData prev = base.RemoveTrait();
        _currentSinkOffset = 0f;
        transform.position = _topPosition;
        return prev;
    }
}
