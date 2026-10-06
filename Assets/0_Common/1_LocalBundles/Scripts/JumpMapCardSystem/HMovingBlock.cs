using UnityEngine;

/// <summary>
/// 카드 없이도 항상 스스로 왕복 이동하는 블록.
/// PuzzleInteractableObject를 상속해 카드 드래그 타겟팅/호버 피드백/탑승자 감지 등 기존 인프라를
/// 그대로 활용하되, 이동 자체는 카드 트레잇 시스템(E_CardEffect)과 완전히 분리된 독자적인 로직으로 처리합니다.
/// "감속" 카드(E_CardEffect.SlowMovingBlock)를 이 블록에 드래그해서 놓으면 ApplySlowdown()이 호출되어
/// 이동 속도가 느려집니다 — 이 카드는 HMovingBlock에만 적용 가능합니다(PuzzleInteractableObject.ApplyCardTrait 참고).
/// </summary>
public class HMovingBlock : PuzzleInteractableObject
{
    [Header("[항상 이동하는 블록]")]
    public Vector3 moveOffset = new Vector3(5f, 0f, 0f);
    public float moveSpeed = 2.0f;
    public float movePauseDuration = 0.4f;

    [Header("[감속 카드 효과]")]
    [Tooltip("감속 카드가 적용되면 moveSpeed에 곱해지는 배율")]
    [Range(0.05f, 1f)]
    public float slowSpeedMultiplier = 0.4f;

    private Vector3 _moveOrigin;
    private Vector3 _moveBasePosition;
    private float _moveCycleTimer = 0f;
    private bool _isSlowed = false;

    /// <summary>이 블록은 카드 없이도 항상 움직이므로 무조건 true — 체크포인트/리스폰 안전 판정에 사용됩니다.</summary>
    public override bool IsMovingPlatform => true;

    private void Awake()
    {
        // 부모 Awake 가림으로 _basePosition이 (0,0,0)이 되어 특성 제거 시 발판이 원점으로 사라지던 문제 방지
        InitializePlatformBase();
        _moveOrigin = transform.position;
        _moveBasePosition = _moveOrigin;
    }

    private void Update()
    {
        float effectiveSpeed = _isSlowed ? moveSpeed * slowSpeedMultiplier : moveSpeed;
        var ridingPlayer = GetRidingPlayer();

        float oneWayTime = 1.0f / Mathf.Max(effectiveSpeed, 0.1f);
        float totalCycle = (oneWayTime + movePauseDuration) * 2f;
        _moveCycleTimer = (_moveCycleTimer + Time.deltaTime) % totalCycle;

        float progress;
        if (_moveCycleTimer < oneWayTime)
        {
            progress = Mathf.SmoothStep(0f, 1f, _moveCycleTimer / oneWayTime);
        }
        else if (_moveCycleTimer < oneWayTime + movePauseDuration)
        {
            progress = 1.0f;
        }
        else if (_moveCycleTimer < oneWayTime * 2f + movePauseDuration)
        {
            float returnTime = _moveCycleTimer - (oneWayTime + movePauseDuration);
            progress = Mathf.SmoothStep(1f, 0f, returnTime / oneWayTime);
        }
        else
        {
            progress = 0f;
        }

        Vector3 targetPos = _moveBasePosition + moveOffset * progress;
        Vector3 delta = targetPos - transform.position;
        transform.position = targetPos;
        if (ridingPlayer != null) ridingPlayer.ApplyExternalMotion(delta);
    }

    /// <summary>감속 카드가 적용되면 호출되어 이동 속도를 늦춥니다.</summary>
    public void ApplySlowdown()
    {
        _isSlowed = true;
    }

    /// <summary>스테이지 재시작 등으로 발판 특성이 제거될 때(RemoveTrait) 감속 상태도 함께 초기화합니다.</summary>
    public void ResetSlowdown()
    {
        _isSlowed = false;
    }

    public override CardData RemoveTrait()
    {
        CardData prev = base.RemoveTrait();
        ResetMovement();
        return prev;
    }

    /// <summary>
    /// 재시작 시 왕복 출발점을 처음 배치 위치로 되돌립니다.
    /// 현재 위치를 새 출발점으로 잡으면 끝점에서 반대 방향으로 출발합니다.
    /// </summary>
    public void ResetMovement()
    {
        _isSlowed = false;
        _moveCycleTimer = 0f;
        _moveBasePosition = _moveOrigin;
        transform.position = _moveOrigin;
    }
}
