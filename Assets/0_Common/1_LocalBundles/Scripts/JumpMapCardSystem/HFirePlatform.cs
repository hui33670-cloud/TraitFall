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

    [Header("[모델]")]
    [Tooltip("불 발판 모델(block-fire_trap.fbx). 비워두면 코드로 만든 기본 발판을 사용")]
    public GameObject slabModel;

    [Header("[주기(초)]")]
    public float idleSeconds = 2.2f;
    public float warningSeconds = 1.2f;
    public float fireSeconds = 1.0f;
    [Tooltip("여러 개를 놓을 때 서로 타이밍이 어긋나도록 주는 시간 오프셋")]
    public float timeOffset = 0f;

    private Renderer _vent;
    private Renderer[] _flames;
    private E_FirePhase _phase = E_FirePhase.Idle;
    private bool _useModel;
    private float _currentFlameGrow = 0f;
    private float _currentFlameHeight = 0f;
    private float _playerContactTimer = 0f;

    private void Awake()
    {
        _useModel = TryBuildModelSlab();
        if (!_useModel)
        {
            var slab = CreatePart(PrimitiveType.Cube, "FireSlab", transform, Vector3.zero, size, false);
            Paint(slab, new Color(0.17f, 0.14f, 0.14f, 1f), Color.black);
        }

        float topY = size.y * 0.5f;
        // 모델을 쓸 때는 통풍구 무늬가 보이도록 반투명 발광층만 얹음(대기 중에는 숨김)
        _vent = CreatePart(PrimitiveType.Cube, "Vent", transform, new Vector3(0f, topY + 0.03f, 0f), new Vector3(size.x * 0.85f, 0.06f, size.z * 0.85f), _useModel);

        _flames = new Renderer[4];
        for (int i = 0; i < _flames.Length; i++)
        {
            float x = Mathf.Lerp(-size.x * 0.32f, size.x * 0.32f, i / (float)(_flames.Length - 1));
            _flames[i] = CreatePart(PrimitiveType.Sphere, $"Flame{i}", transform, new Vector3(x, topY, 0f), new Vector3(0.7f, 0.01f, 0.7f), true);
            Paint(_flames[i], new Color(1f, 0.45f, 0.1f, 0.6f), new Color(2.2f, 0.8f, 0.1f, 1f));
            _flames[i].enabled = false;
        }

        // 분출 구간에만 반응하는 감지 트리거 (실제 화염 분출구 영역에 정밀 정렬)
        var trigger = gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        float trigWidth = size.x * 0.72f;
        float trigDepth = Mathf.Min(size.z * 0.60f, 1.6f);
        float trigHeight = 1.35f;
        trigger.size = new Vector3(trigWidth, trigHeight, trigDepth);
        trigger.center = new Vector3(0f, topY + trigHeight * 0.5f, 0f);

        ApplyPhase(E_FirePhase.Idle, 0f);
    }

    /// <summary>FBX 모델 메시를 발판 크기(size)에 맞춰 늘려 붙입니다. 모델이 없으면 false.</summary>
    private bool TryBuildModelSlab()
    {
        if (slabModel == null) return false;

        MeshFilter source = null;
        foreach (var mf in slabModel.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != null) { source = mf; break; }
        }
        if (source == null) return false;

        Bounds b = source.sharedMesh.bounds;
        var go = new GameObject("FireSlab");
        go.transform.SetParent(transform, false);
        Vector3 scale = new Vector3(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z);
        go.transform.localScale = scale;
        // 모델 윗면이 발판 윗면(size.y/2)에 오도록, 가로/세로는 중심이 원점에 오도록 배치
        go.transform.localPosition = new Vector3(-b.center.x * scale.x, size.y * 0.5f - b.max.y * scale.y, -b.center.z * scale.z);

        go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        var rend = go.AddComponent<MeshRenderer>();
        var srcRend = source.GetComponent<MeshRenderer>();
        if (srcRend != null) rend.sharedMaterials = srcRend.sharedMaterials;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return true;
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
                if (_useModel) _vent.enabled = false;
                else Paint(_vent, new Color(0.35f, 0.08f, 0.05f, 1f), new Color(0.12f, 0.02f, 0.01f, 1f));
                foreach (var flame in _flames) flame.enabled = false;
                break;

            case E_FirePhase.Warning:
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(progress * Mathf.PI * 6f);
                if (_useModel)
                {
                    _vent.enabled = true;
                    Paint(_vent, new Color(1f, 0.45f, 0.1f, 0.12f + 0.25f * pulse), new Color(1.2f, 0.4f, 0.05f, 1f) * (0.4f + pulse));
                }
                else
                    Paint(_vent, Color.Lerp(new Color(0.6f, 0.15f, 0.05f), new Color(1f, 0.55f, 0.1f), pulse), new Color(1.2f, 0.4f, 0.05f, 1f) * (0.4f + pulse));
                foreach (var flame in _flames) flame.enabled = false;
                break;
            }

            default:
            {
                if (_useModel)
                {
                    _vent.enabled = true;
                    Paint(_vent, new Color(1f, 0.7f, 0.2f, 0.5f), new Color(2.6f, 1.1f, 0.15f, 1f));
                }
                else
                    Paint(_vent, new Color(1f, 0.7f, 0.2f, 1f), new Color(2.6f, 1.1f, 0.15f, 1f));
                float grow = Mathf.Clamp01(progress * 6f) * (1f - Mathf.Clamp01((progress - 0.85f) / 0.15f));
                _currentFlameGrow = grow;
                float avgHeight = 0f;
                for (int i = 0; i < _flames.Length; i++)
                {
                    float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 18f + i * 1.7f);
                    float height = Mathf.Max(0.01f, flameHeight * grow * flicker);
                    avgHeight += height;
                    var t = _flames[i].transform;
                    t.localScale = new Vector3(0.7f, height, 0.7f);
                    t.localPosition = new Vector3(t.localPosition.x, size.y * 0.5f + height * 0.5f, 0f);
                    _flames[i].enabled = true;
                }
                _currentFlameHeight = avgHeight / _flames.Length;
                break;
            }
        }
    }

    private void OnTriggerStay(Collider other)
    {
        // 1. 화염 분출 단계 및 최소 성장치(25% 이상) 검증 - 초기 점화 및 잔불에서는 즉사하지 않음
        if (_phase != E_FirePhase.Fire || _currentFlameGrow < 0.25f)
        {
            _playerContactTimer = 0f;
            return;
        }

        if (TryGetPlayer(other, out var player))
        {
            // 2. 점프 체공 높이 판정 (플레이어 발 높이가 실제 화염 꼭대기보다 높으면 안전하게 뛰어넘음)
            float flameTopWorldY = transform.position.y + size.y * 0.5f + _currentFlameHeight * 0.85f;
            if (player.transform.position.y > flameTopWorldY)
            {
                _playerContactTimer = 0f;
                return;
            }

            // 3. 발판 로컬 좌표 기반 수평 안전 마진 체크 (가장자리 디딤 공간 보호)
            Vector3 localPos = transform.InverseTransformPoint(player.transform.position);
            if (Mathf.Abs(localPos.x) > size.x * 0.38f || Mathf.Abs(localPos.z) > 0.75f)
            {
                _playerContactTimer = 0f;
                return;
            }

            // 4. 관용 판정 (Grace Buffer)
            // - 점프/대시로 화염 경계면을 아슬아슬하게 통과할 때의 1프레임 억울한 즉사 방지 (0.12초 누적 접촉 필요)
            _playerContactTimer += Time.deltaTime;
            if (_playerContactTimer >= 0.12f)
            {
                KillPlayer(player, "불길에 휩싸였습니다");
                _playerContactTimer = 0f;
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (TryGetPlayer(other, out _))
        {
            _playerContactTimer = 0f;
        }
    }

    public override void ResetObject()
    {
        _phase = E_FirePhase.Idle;
        _currentFlameGrow = 0f;
        _currentFlameHeight = 0f;
        _playerContactTimer = 0f;
        if (_vent != null) ApplyPhase(E_FirePhase.Idle, 0f);
    }
}
