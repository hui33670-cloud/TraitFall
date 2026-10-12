using UnityEngine;

/// <summary>
/// 불 뿜는 발판. 일정 주기로 [대기 → 예고(발판이 달아오름) → 분출(불꽃, 닿으면 즉사)]를 반복합니다.
/// 예고 구간이 있어 타이밍을 읽고 건널 수 있습니다. 오브젝트 원점은 발판 중앙이며 BoxCollider는 프리팹에 있습니다.
/// </summary>
public class HFirePlatform : HStageObject
{
    private enum E_FirePhase
    {
        Idle,
        Warning,
        Fire
    }

    [Header("[발판 / 불꽃 설정]")]
    public Vector3 size = new Vector3(4f, 0.8f, 2.8f);
    public float flameHeight = 2.2f;

    [Header("[주기(초)]")]
    public float idleSeconds = 1.6f;
    public float warningSeconds = 0.9f;
    public float fireSeconds = 1.3f;
    [Tooltip("여러 개를 놓을 때 서로 타이밍이 어긋나도록 주는 시간 오프셋")]
    public float timeOffset = 0f;

    private Renderer _vent;
    private Renderer[] _flames;
    private E_FirePhase _phase = E_FirePhase.Idle;

    private void Awake()
    {
        var slab = CreatePart(PrimitiveType.Cube, "FireSlab", transform, Vector3.zero, size, false);
        Paint(slab, new Color(0.17f, 0.14f, 0.14f, 1f), Color.black);

        float topY = size.y * 0.5f;
        _vent = CreatePart(PrimitiveType.Cube, "Vent", transform, new Vector3(0f, topY + 0.03f, 0f), new Vector3(size.x * 0.85f, 0.06f, size.z * 0.85f), false);

        _flames = new Renderer[4];
        for (int i = 0; i < _flames.Length; i++)
        {
            float x = Mathf.Lerp(-size.x * 0.32f, size.x * 0.32f, i / (float)(_flames.Length - 1));
            _flames[i] = CreatePart(PrimitiveType.Sphere, $"Flame{i}", transform, new Vector3(x, topY, 0f), new Vector3(0.7f, 0.01f, 0.7f), true);
            Paint(_flames[i], new Color(1f, 0.45f, 0.1f, 0.6f), new Color(2.2f, 0.8f, 0.1f, 1f));
            _flames[i].enabled = false;
        }

        // 분출 구간에만 즉사시키는 감지 트리거 (발판 위 공간)
        var trigger = gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(size.x * 0.9f, 1.8f, size.z * 0.9f);
        trigger.center = new Vector3(0f, topY + 0.9f, 0f);

        ApplyPhase(E_FirePhase.Idle, 0f);
    }

    private void Update()
    {
        float cycle = idleSeconds + warningSeconds + fireSeconds;
        if (cycle <= 0.01f) return;

        float t = (Time.time + timeOffset) % cycle;
        E_FirePhase phase = t < idleSeconds ? E_FirePhase.Idle : (t < idleSeconds + warningSeconds ? E_FirePhase.Warning : E_FirePhase.Fire);
        float progress = phase == E_FirePhase.Idle ? 0f
            : phase == E_FirePhase.Warning ? (t - idleSeconds) / Mathf.Max(0.01f, warningSeconds)
            : (t - idleSeconds - warningSeconds) / Mathf.Max(0.01f, fireSeconds);

        if (phase != _phase || phase != E_FirePhase.Idle)
            ApplyPhase(phase, progress);
        _phase = phase;
    }

    private void ApplyPhase(E_FirePhase phase, float progress)
    {
        switch (phase)
        {
            case E_FirePhase.Idle:
                Paint(_vent, new Color(0.35f, 0.08f, 0.05f, 1f), new Color(0.12f, 0.02f, 0.01f, 1f));
                foreach (var flame in _flames) flame.enabled = false;
                break;

            case E_FirePhase.Warning:
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(progress * Mathf.PI * 6f);
                Paint(_vent, Color.Lerp(new Color(0.6f, 0.15f, 0.05f), new Color(1f, 0.55f, 0.1f), pulse), new Color(1.2f, 0.4f, 0.05f, 1f) * (0.4f + pulse));
                foreach (var flame in _flames) flame.enabled = false;
                break;
            }

            default:
            {
                Paint(_vent, new Color(1f, 0.7f, 0.2f, 1f), new Color(2.6f, 1.1f, 0.15f, 1f));
                float grow = Mathf.Clamp01(progress * 6f) * (1f - Mathf.Clamp01((progress - 0.85f) / 0.15f));
                for (int i = 0; i < _flames.Length; i++)
                {
                    float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 18f + i * 1.7f);
                    float height = Mathf.Max(0.01f, flameHeight * grow * flicker);
                    var t = _flames[i].transform;
                    t.localScale = new Vector3(0.7f, height, 0.7f);
                    t.localPosition = new Vector3(t.localPosition.x, size.y * 0.5f + height * 0.5f, 0f);
                    _flames[i].enabled = true;
                }
                break;
            }
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (_phase != E_FirePhase.Fire) return;
        if (TryGetPlayer(other, out var player))
            KillPlayer(player, "불길에 휩싸였습니다");
    }

    public override void ResetObject()
    {
        _phase = E_FirePhase.Idle;
        if (_vent != null) ApplyPhase(E_FirePhase.Idle, 0f);
    }
}
