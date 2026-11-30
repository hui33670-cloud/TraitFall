using UnityEngine;

/// <summary>
/// 제2챕터(고대숲) 전용 늪지 돌풍 토템 함정.
/// [Calm -> Warning(>=0.65s 예고 회전) -> ActiveGust(측풍 밀어내기)] 주기로 바람을 일으키며,
/// 'PurifyWind' 카드로 정화하면 온화한 미풍으로 바뀝니다.
/// </summary>
public class HForestWindGust : HStageObject, IForestPurifiable
{
    private enum E_GustPhase
    {
        Calm,
        Warning,
        ActiveGust
    }

    [Header("[돌풍 토템 설정]")]
    public Vector3 windDirection = Vector3.right;
    public float pushSpeed = 6.2f;
    public float rangeLength = 5.0f;
    public float laneWidth = 3.2f;
    public float calmSeconds = 1.6f;
    public float warningSeconds = 0.72f;
    public float gustSeconds = 1.45f;
    public float timeOffset = 0f;

    private E_GustPhase _phase = E_GustPhase.Calm;
    private bool _isPurified;
    private Transform _windmillPivot;
    private Renderer _totemRuneRenderer;
    private ParticleSystem _windParticles;
    private MaterialPropertyBlock _propBlock;
    private float _spinAngle;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    public bool IsPurified => _isPurified;

    private void Awake()
    {
        EnsureBaseMaterials();
        _propBlock = new MaterialPropertyBlock();
        if (windDirection.sqrMagnitude < 0.001f) windDirection = Vector3.right;
        windDirection.y = 0f;
        windDirection.Normalize();
        BuildVisuals();
        ApplyPhase(E_GustPhase.Calm, 0f);
    }

    private void BuildVisuals()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var ch = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(ch);
            else DestroyImmediate(ch);
        }

        Material stoneMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_StoneDark") ?? solidMaterial;
        Material woodMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_WoodPlank") ?? stoneMat;
        Material leafMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_FoliageBright") ?? stoneMat;

        var baseStone = CreatePart(PrimitiveType.Cylinder, "TotemBase", transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.95f, 0.25f, 0.95f), false);
        if (stoneMat != null) baseStone.sharedMaterial = stoneMat;

        var pillar = CreatePart(PrimitiveType.Cylinder, "TotemColumn", transform, new Vector3(0f, 0.95f, 0f), new Vector3(0.56f, 0.75f, 0.56f), false);
        if (stoneMat != null) pillar.sharedMaterial = stoneMat;

        _totemRuneRenderer = CreatePart(PrimitiveType.Sphere, "TotemCrystal", transform, new Vector3(0f, 1.85f, 0f), new Vector3(0.46f, 0.46f, 0.46f), false);
        if (solidMaterial != null) _totemRuneRenderer.sharedMaterial = solidMaterial;

        _windmillPivot = new GameObject("WindVanes").transform;
        _windmillPivot.SetParent(transform, false);
        _windmillPivot.localPosition = new Vector3(0f, 1.35f, 0f);
        _windmillPivot.rotation = Quaternion.LookRotation(windDirection, Vector3.up);

        for (int i = 0; i < 4; i++)
        {
            var blade = CreatePart(PrimitiveType.Cube, $"Blade_{i}", _windmillPivot, Vector3.zero, new Vector3(0.16f, 1.25f, 0.06f), false);
            blade.transform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
            blade.transform.localPosition = blade.transform.localRotation * (Vector3.up * 0.45f) + new Vector3(0f, 0f, 0.36f);
            Material vaneMat = i % 2 == 0 ? woodMat : leafMat;
            if (vaneMat != null) blade.sharedMaterial = vaneMat;
        }

        var psGo = new GameObject("WindStreamParticles");
        psGo.transform.SetParent(transform, false);
        psGo.transform.localPosition = new Vector3(0f, 1.0f, 0f);
        psGo.transform.rotation = Quaternion.LookRotation(windDirection, Vector3.up);
        _windParticles = psGo.AddComponent<ParticleSystem>();
        var main = _windParticles.main;
        main.loop = true;
        main.startLifetime = Mathf.Clamp(rangeLength / 7f, 0.45f, 1.1f);
        main.startSpeed = 7.5f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
        main.startColor = new Color(0.74f, 0.90f, 0.86f, 0.65f);
        var shape = _windParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(laneWidth * 0.45f, 1.2f, 0.25f);
        var emission = _windParticles.emission;
        emission.rateOverTime = 0f;
        var psr = psGo.GetComponent<ParticleSystemRenderer>();
        if (psr != null && HVfxManager.GetStreakMaterial() != null)
        {
            psr.sharedMaterial = HVfxManager.GetStreakMaterial();
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private void Update()
    {
        if (_isPurified)
        {
            ApplyPhase(E_GustPhase.Calm, 0f);
            SpinVanes(45f);
            return;
        }

        float warn = Mathf.Max(0.65f, warningSeconds);
        float cycle = Mathf.Max(0.4f, calmSeconds) + warn + Mathf.Max(0.4f, gustSeconds);
        float t = Mathf.Repeat(Time.time + timeOffset, cycle);

        if (t < calmSeconds)
        {
            ApplyPhase(E_GustPhase.Calm, 0f);
            SpinVanes(55f);
        }
        else if (t < calmSeconds + warn)
        {
            ApplyPhase(E_GustPhase.Warning, (t - calmSeconds) / warn);
            SpinVanes(240f);
        }
        else
        {
            ApplyPhase(E_GustPhase.ActiveGust, 1f);
            SpinVanes(520f);
            ApplyGustForceToPlayer();
        }
    }

    private void SpinVanes(float degPerSec)
    {
        if (_windmillPivot == null) return;
        _spinAngle = (_spinAngle + degPerSec * Time.deltaTime) % 360f;
        Quaternion baseRot = Quaternion.LookRotation(windDirection, Vector3.up);
        _windmillPivot.rotation = baseRot * Quaternion.AngleAxis(_spinAngle, Vector3.forward);
    }

    private void ApplyGustForceToPlayer()
    {
        var player = HPlatformerPlayer.I;
        if (player == null || player.IsDying || player.IsVineZipping) return;

        Vector3 offset = player.transform.position - transform.position;
        if (offset.y < -0.6f || offset.y > 2.8f) return;

        float forward = Vector3.Dot(offset, windDirection);
        if (forward < -0.5f || forward > rangeLength) return;

        Vector3 right = Vector3.Cross(Vector3.up, windDirection).normalized;
        float lateral = Mathf.Abs(Vector3.Dot(offset, right));
        if (lateral > laneWidth * 0.5f) return;

        player.ApplyExternalMotion(windDirection * (pushSpeed * Time.deltaTime));
    }

    private void ApplyPhase(E_GustPhase phase, float warnNorm)
    {
        _phase = phase;
        Color runeCol = new Color(0.42f, 0.60f, 0.56f, 1f);
        Color emitCol = Color.black;

        if (_isPurified)
        {
            runeCol = new Color(0.62f, 0.88f, 0.74f, 1f);
            emitCol = runeCol * 0.45f;
        }
        else if (phase == E_GustPhase.Warning)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(warnNorm * Mathf.PI * 6f);
            runeCol = Color.Lerp(runeCol, new Color(0.66f, 0.86f, 0.90f, 1f), pulse);
            emitCol = new Color(0.45f, 0.78f, 0.84f, 1f) * (0.4f + 0.5f * pulse);
        }
        else if (phase == E_GustPhase.ActiveGust)
        {
            runeCol = new Color(0.64f, 0.92f, 0.95f, 1f);
            emitCol = runeCol * 0.85f;
        }

        if (_totemRuneRenderer != null)
        {
            _totemRuneRenderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor(BaseColorId, runeCol);
            _propBlock.SetColor(ColorId, runeCol);
            _propBlock.SetColor(EmissionColorId, emitCol);
            _totemRuneRenderer.SetPropertyBlock(_propBlock);
        }

        if (_windParticles != null)
        {
            var emission = _windParticles.emission;
            var main = _windParticles.main;
            if (_isPurified)
            {
                emission.rateOverTime = 3f;
                main.startSpeed = 2.0f;
            }
            else if (phase == E_GustPhase.Warning)
            {
                emission.rateOverTime = 10f;
                main.startSpeed = 4.2f;
            }
            else if (phase == E_GustPhase.ActiveGust)
            {
                emission.rateOverTime = 26f;
                main.startSpeed = 8.0f;
            }
            else
            {
                emission.rateOverTime = 0f;
            }
        }
    }

    public bool TryPurify(Vector3 sourcePos)
    {
        if (_isPurified) return false;
        _isPurified = true;
        ApplyPhase(E_GustPhase.Calm, 0f);
        return true;
    }

    public void RestoreFromPurify()
    {
        if (!_isPurified) return;
        _isPurified = false;
        ApplyPhase(E_GustPhase.Calm, 0f);
    }

    public override void ResetObject()
    {
        base.ResetObject();
        _isPurified = false;
        _spinAngle = 0f;
        ApplyPhase(E_GustPhase.Calm, 0f);
    }
}
