using UnityEngine;

/// <summary>
/// 점프맵 완주 골(Goal) 트리거 컴포넌트.
/// 플레이어가 최종 골 영역에 실제로 도달했을 때만 클리어 처리를 요청합니다.
/// </summary>
public class HJumpMapGoal : MonoBehaviour
{
    [Header("[골 상태]")]
    [SerializeField] private bool _isCleared = false;
    [SerializeField] private ParticleSystem _clearParticle;

    [Header("[거리 판정 보정]")]
    [Tooltip("골 중심점으로부터 플레이어가 이 반경(미터) 이내로 들어와야 클리어로 인정")]
    public float triggerRadius = 4.2f;

    [Header("[도파민 클리어 연출]")]
    [Tooltip("스테이지 클리어 시 슬로우모션 및 축하 폭죽 연출")]
    public bool enableCinematicClear = true;

    private void OnTriggerEnter(Collider other)
    {
        TryTriggerGoal(other.gameObject);
    }

    private void OnTriggerStay(Collider other)
    {
        TryTriggerGoal(other.gameObject);
    }

    private static bool _anyGoalClearedInStage = false;
    private static float _lastResetTime = -10f;

    private void TryTriggerGoal(GameObject hitObj)
    {
        if (_isCleared || _anyGoalClearedInStage) return;

        // 스테이지 전환 직후 0.5초 동안은 이전 골 잔여 물리 충돌 무시
        if (Time.unscaledTime - _lastResetTime < 0.5f) return;

        // 게임이 시작되지 않았으면 무시
        if (HGameInstance.I != null && !HGameInstance.I.isGameStarted) return;

        // 플레이어 컴포넌트 탐색
        var player = hitObj.GetComponent<HPlatformerPlayer>();
        if (player == null)
        {
            player = hitObj.GetComponentInParent<HPlatformerPlayer>();
        }

        if (player != null || hitObj.CompareTag("Player") || hitObj.name.Contains("Player"))
        {
            Vector3 playerPos = player != null ? player.transform.position : hitObj.transform.position;
            float dist = Vector3.Distance(transform.position, playerPos);

            // 골 발판 중심 반경 이내에 실제로 플레이어가 들어왔을 때만 클리어!
            if (dist <= triggerRadius)
            {
                _isCleared = true;
                _anyGoalClearedInStage = true;

                if (_clearParticle != null)
                    _clearParticle.Play();

                if (enableCinematicClear)
                {
                    StartCoroutine(CinematicClearRoutine());
                }

                Debug.Log($"<color=green>[점프맵 완주!]</color> 플레이어가 골 지점에 도달했습니다! (거리: {dist:F2}m)");

                if (GameScene.I != null)
                {
                    GameScene.I.OnStageClear();
                }
            }
        }
    }

    public void ResetGoal()
    {
        _isCleared = false;
        _anyGoalClearedInStage = false;
        _lastResetTime = Time.unscaledTime;
        Time.timeScale = 1.0f;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        // 씬 뷰에서 오브젝트를 직접 선택했을 때만 골 판정 반경 표시 (평상시 및 게임 뷰에서는 미표시)
        Gizmos.color = _isCleared ? Color.green : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, triggerRadius);
    }
#endif

    private System.Collections.IEnumerator CinematicClearRoutine()
    {
        // 1. 극적인 슬로우 모션 (0.22배속 순간 감속)
        Time.timeScale = 0.22f;

        // 2. 축하 폭죽 방출
        SpawnVictoryConfettiBurst();

        // 3. 카메라 클로즈업 펀치
        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.TriggerFovPunch(9.0f);
            HQuarterViewCamera.I.TriggerShake(0.35f, 0.30f);
        }

        // 4. 슬로우 모션 자연 복원 (실시간 0.35초 동안 스무스하게 1.0f 복귀)
        float elapsed = 0f;
        float duration = 0.35f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            Time.timeScale = Mathf.Lerp(0.22f, 1.0f, elapsed / duration);
            yield return null;
        }
        Time.timeScale = 1.0f;
    }

    private static Material _sharedConfettiMat = null;

    private static Material GetOrCreateConfettiMaterial()
    {
        if (_sharedConfettiMat != null) return _sharedConfettiMat;

        // 1. Resources 폴더의 URP 전용 폭죽 머테리얼 로드 시도
        var resMat = Resources.Load<Material>("Materials/MT_ConfettiParticle");
        if (resMat != null)
        {
            _sharedConfettiMat = resMat;
            return _sharedConfettiMat;
        }

        // 2. 발 먼지 파티클 머테리얼 대체 로드 시도
        var dustMat = Resources.Load<Material>("Materials/MT_FootDustParticle");
        if (dustMat != null)
        {
            _sharedConfettiMat = dustMat;
            return _sharedConfettiMat;
        }

        // 3. URP 파티클 전용 런타임 머테리얼 안전 생성
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");

        int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - center) / center;
                float ny = (y - center) / center;
                float d = Mathf.Sqrt(nx * nx + ny * ny);
                float a = Mathf.Clamp01((1f - d) * 3f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();

        _sharedConfettiMat = new Material(shader);
        _sharedConfettiMat.SetTexture("_BaseMap", tex);
        _sharedConfettiMat.SetTexture("_MainTex", tex);
        _sharedConfettiMat.SetColor("_BaseColor", Color.white);
        _sharedConfettiMat.SetColor("_Color", Color.white);
        _sharedConfettiMat.SetFloat("_Surface", 1f);
        _sharedConfettiMat.SetFloat("_Blend", 0f);
        _sharedConfettiMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        _sharedConfettiMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        _sharedConfettiMat.SetFloat("_ZWrite", 0f);
        _sharedConfettiMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        _sharedConfettiMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return _sharedConfettiMat;
    }

    private void SpawnVictoryConfettiBurst()
    {
        GameObject fxObj = new GameObject("VictoryConfettiEffect");
        fxObj.transform.position = transform.position + Vector3.up * 1.5f;

        var ps = fxObj.AddComponent<ParticleSystem>();
        var psr = fxObj.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = GetOrCreateConfettiMaterial();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        var main = ps.main;
        main.duration = 2.0f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(8.0f, 16.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0.85f;

        var grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(1f, 0.88f, 0.2f), 0f),     // 찬란한 골드
                new GradientColorKey(new Color(0.2f, 0.95f, 1f), 0.3f),    // 시원한 시안
                new GradientColorKey(new Color(1f, 0.35f, 0.75f), 0.65f),  // 화사한 네온 로즈
                new GradientColorKey(new Color(0.35f, 1f, 0.55f), 1f)      // 산뜻한 에메랄드
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        main.startColor = new ParticleSystem.MinMaxGradient(grad);

        var emission = ps.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 120) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.6f;

        var rotOverLife = ps.rotationOverLifetime;
        rotOverLife.enabled = true;
        rotOverLife.z = new ParticleSystem.MinMaxCurve(-6.0f, 6.0f);

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        var sizeCurve = new AnimationCurve();
        sizeCurve.AddKey(0f, 0.7f);
        sizeCurve.AddKey(0.2f, 1.2f);
        sizeCurve.AddKey(1f, 0.4f);
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1.0f, sizeCurve);

        ps.Play();
        Destroy(fxObj, 3.5f);
    }
}