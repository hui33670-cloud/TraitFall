using UnityEngine;

/// <summary>
/// 밟으면 미세하게 진동하며 돌가루 파티클과 함께 가라앉고, 플레이어가 내려오면 원래 높이로 복귀하는 블록.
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
    private float _dustTimer = 0f;
    private bool _wasWeighted = false;

    public override bool IsMovingPlatform => true;
    public override bool CanAcceptCard(CardData card) => false;

    private void Awake()
    {
        InitializePlatformBase();
        _topPosition = transform.position;
    }

    private void Update()
    {
        var ridingPlayer = GetRidingPlayer();
        bool isWeighted = ridingPlayer != null;
        if (isWeighted && !_wasWeighted)
        {
            HSoundMng.PlayEffect(SoundClipNames.PlatformSink);
        }
        _wasWeighted = isWeighted;

        float targetOffset = isWeighted ? sinkDepth : 0f;
        float speed = isWeighted ? sinkSpeed : riseSpeed;

        float prevOffset = _currentSinkOffset;
        _currentSinkOffset = Mathf.MoveTowards(_currentSinkOffset, targetOffset, speed * Time.deltaTime);

        // 밟고 있는 동안 특유의 미세 진동(Tremor) 및 돌가루 스파크 연출
        Vector3 tremor = Vector3.zero;
        if (isWeighted && _currentSinkOffset < sinkDepth - 0.02f)
        {
            tremor = new Vector3(
                Mathf.Sin(Time.time * 48f) * 0.028f,
                0f,
                Mathf.Cos(Time.time * 54f) * 0.028f);

            _dustTimer -= Time.deltaTime;
            if (_dustTimer <= 0f)
            {
                _dustTimer = 0.22f;
                HVfxManager.SpawnParticleBurst(
                    transform.position + Vector3.up * 0.1f,
                    new Color(0.85f, 0.72f, 0.45f, 0.85f),
                    new Color(0.65f, 0.58f, 0.48f, 0.75f),
                    count: 6, speedMin: 0.8f, speedMax: 2.2f,
                    sizeMin: 0.14f, sizeMax: 0.26f, gravity: 0.5f, useStar: false);
            }
        }

        Vector3 targetPos = _topPosition + Vector3.down * _currentSinkOffset + tremor;
        Vector3 delta = targetPos - transform.position;
        transform.position = targetPos;
        if (ridingPlayer != null && Mathf.Abs(_currentSinkOffset - prevOffset) > 0.0001f)
        {
            ridingPlayer.ApplyExternalMotion(Vector3.down * (_currentSinkOffset - prevOffset));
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
