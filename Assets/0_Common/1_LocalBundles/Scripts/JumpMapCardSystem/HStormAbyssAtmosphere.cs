using System.Collections;

using System.Collections.Generic;

using UnityEngine;



/// <summary>

/// 던전 발판 바깥쪽(세계 밖) 상공을 감싸는 소용돌이치는 거대한 암흑 폭풍 구름대와

/// 주기적으로 번개가 치고 천둥이 울리는 고공 심연(High-Altitude Storm Abyss) 대기 연출 시스템입니다.

/// </summary>

public class HStormAbyssAtmosphere : MonoBehaviour

{

    private static HStormAbyssAtmosphere _instance;

    public static HStormAbyssAtmosphere Instance => _instance;



    [Header("[머티리얼 및 에셋]")]

    public Material cloudMaterial;

    public Material lightningMaterial;

    public AudioClip lightningSfx;

    public AudioClip thunderSfx;



    [Header("[폭풍 구름 설정]")]

    public int midVortexCount = 22;

    public int bottomSeaCount = 14;

    public int upperThunderCount = 10;

    public float vortexRadiusMin = 36f;

    public float vortexRadiusMax = 72f;



    [Header("[번개 설정]")]

    public float minStrikeInterval = 6.0f;

    public float maxStrikeInterval = 11.5f;

    [Header("[천둥 사운드 (Assets/Jong/천둥번개.wav)]")]
    [Tooltip("클립 앞부분 무음을 건너뛰는 시작 지점(초)")]
    public float thunderStartOffset = 0.42f;
    [Tooltip("벼락 + 첫 우르릉 구간을 풀 볼륨으로 유지하는 시간(초)")]
    public float thunderHoldDuration = 0.95f;
    [Tooltip("잔음(리버브)이 부드럽게 사라지는 페이드아웃 시간(초)")]
    public float thunderTailDuration = 1.7f;
    [Range(0f, 1f)] public float thunderPeakVolume = 0.85f;



    private class CloudPuff

    {

        public Transform transform;

        public float radius;

        public float angle;

        public float speed;

        public float baseHeight;

        public float bobPhase;

        public float bobSpeed;

        public float bobAmp;

        public Vector3 baseScale;

        public float rollAngle;

        public float rollSpeed;

        public bool faceCamera;

    }



    private readonly List<CloudPuff> _clouds = new List<CloudPuff>();

    private LineRenderer _mainBoltLine;

    private LineRenderer _branchBoltLine;

    private Light _flashLight;

    private AudioSource _audioSource;
    private Coroutine _soundFadeRoutine;



    private float _nextStrikeTime;

    private bool _isStriking;

    private Camera _mainCam;

    private Color _baseAmbient = new Color(0.25f, 0.22f, 0.20f, 1f);

    private readonly Color _abyssBgColor = new Color(0.012f, 0.010f, 0.015f, 1f);

    private readonly Color _lightningFlashColor = new Color(0.12f, 0.14f, 0.26f, 1f);



    /// <summary>

    /// 대기 시스템이 씬에 항상 존재하도록 보장합니다.

    /// </summary>

    public static HStormAbyssAtmosphere EnsureAtmosphere()

    {

        if (_instance != null) return _instance;



        var existing = FindFirstObjectByType<HStormAbyssAtmosphere>();

        if (existing != null)

        {

            _instance = existing;

            return _instance;

        }



        var go = new GameObject("[HStormAbyssAtmosphere]");

        _instance = go.AddComponent<HStormAbyssAtmosphere>();

        return _instance;

    }



    private void Awake()

    {

        if (_instance != null && _instance != this)

        {

            Destroy(gameObject);

            return;

        }

        _instance = this;



        LoadAssets();

        BuildAtmosphereHierarchy();

        _nextStrikeTime = Time.time + Random.Range(3.5f, 7.0f);

    }



    private void LoadAssets()

    {

        if (cloudMaterial == null)

        {

            cloudMaterial = Resources.Load<Material>("Materials/M_StormCloud");

#if UNITY_EDITOR

            if (cloudMaterial == null)

                cloudMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/M_StormCloud.mat");

#endif

            if (cloudMaterial == null)

            {

                Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit")

                    ?? Shader.Find("Universal Render Pipeline/Unlit")

                    ?? Shader.Find("Sprites/Default");

                if (s != null)

                {

                    cloudMaterial = new Material(s);

                    cloudMaterial.SetFloat("_Surface", 1);

                    cloudMaterial.SetFloat("_Blend", 0);

                    cloudMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);

                    cloudMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);

                    cloudMaterial.SetInt("_ZWrite", 0);

                    cloudMaterial.renderQueue = 3000;

                    cloudMaterial.color = new Color(0.06f, 0.06f, 0.10f, 0.75f);

                }

            }

        }



        if (lightningMaterial == null)

        {

            lightningMaterial = Resources.Load<Material>("Materials/M_LightningBolt");

#if UNITY_EDITOR

            if (lightningMaterial == null)

                lightningMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/M_LightningBolt.mat");

#endif

            if (lightningMaterial == null)

            {

                Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit")

                    ?? Shader.Find("Universal Render Pipeline/Unlit")

                    ?? Shader.Find("Sprites/Default");

                if (s != null)

                {

                    lightningMaterial = new Material(s);

                    lightningMaterial.SetFloat("_Surface", 1);

                    lightningMaterial.SetFloat("_Blend", 1);

                    lightningMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);

                    lightningMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);

                    lightningMaterial.SetInt("_ZWrite", 0);

                    lightningMaterial.renderQueue = 3100;

                    lightningMaterial.color = new Color(0.85f, 0.95f, 1.3f, 1f);

                }

            }

        }



        if (lightningSfx == null)
        {
            lightningSfx = Resources.Load<AudioClip>("Sounds/천둥번개");
#if UNITY_EDITOR
            if (lightningSfx == null)
                lightningSfx = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Jong/천둥번개.wav");
#endif
            if (lightningSfx == null)
                lightningSfx = Resources.Load<AudioClip>("Sounds/etfx_shoot_lightning");
            if (lightningSfx == null)
                lightningSfx = Resources.Load<AudioClip>("Sounds/etfx_shoot_lightning2");
        }



        if (thunderSfx == null)

        {

            thunderSfx = Resources.Load<AudioClip>("Sounds/etfx_explosion_fireball");

            if (thunderSfx == null)

                thunderSfx = Resources.Load<AudioClip>("Sounds/etfx_explosion_dark01");

        }

    }



    private void BuildAtmosphereHierarchy()

    {

        _audioSource = gameObject.AddComponent<AudioSource>();

        _audioSource.playOnAwake = false;

        _audioSource.spatialBlend = 0f; // 2D 앰비언트 번개/천둥



        // 1. 번개 라인 렌더러 생성

        GameObject boltGo = new GameObject("LightningBolt");

        boltGo.transform.SetParent(transform, false);

        _mainBoltLine = boltGo.AddComponent<LineRenderer>();

        ConfigureLineRenderer(_mainBoltLine, 0.65f, 0.28f);



        GameObject branchGo = new GameObject("LightningBranch");

        branchGo.transform.SetParent(transform, false);

        _branchBoltLine = branchGo.AddComponent<LineRenderer>();

        ConfigureLineRenderer(_branchBoltLine, 0.35f, 0.08f);



        // 2. 번개 순간 섬광 라이트

        GameObject lightGo = new GameObject("LightningFlashLight");

        lightGo.transform.SetParent(transform, false);

        _flashLight = lightGo.AddComponent<Light>();

        _flashLight.type = LightType.Directional;

        _flashLight.color = new Color(0.82f, 0.90f, 1.25f, 1f);

        _flashLight.intensity = 0f;

        _flashLight.shadows = LightShadows.None;

        _flashLight.enabled = false;



        // 3. 구름 레이어 생성

        Mesh quadMesh = CreateQuadMesh();



        // (1) 중층 소용돌이 구름 띠 (Mid Vortex) - 세계 외곽을 둘러싸고 회전

        Transform vortexRoot = new GameObject("MidVortexClouds").transform;

        vortexRoot.SetParent(transform, false);



        for (int i = 0; i < midVortexCount; i++)

        {

            float angle = (i / (float)midVortexCount) * 360f + Random.Range(-8f, 8f);

            float radius = Random.Range(vortexRadiusMin, vortexRadiusMax);

            float height = Random.Range(-6f, 32f);

            float scaleBase = Random.Range(24f, 42f);



            var puffGo = new GameObject($"Cloud_Mid_{i}");

            puffGo.transform.SetParent(vortexRoot, false);

            puffGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;

            var mr = puffGo.AddComponent<MeshRenderer>();

            mr.sharedMaterial = cloudMaterial;

            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            mr.receiveShadows = false;



            var puff = new CloudPuff

            {

                transform = puffGo.transform,

                radius = radius,

                angle = angle,

                speed = Random.Range(1.4f, 2.8f) * (Random.value > 0.15f ? 1f : -0.7f),

                baseHeight = height,

                bobPhase = Random.Range(0f, 360f),

                bobSpeed = Random.Range(0.6f, 1.4f),

                bobAmp = Random.Range(1.8f, 4.2f),

                baseScale = new Vector3(scaleBase * Random.Range(0.9f, 1.35f), scaleBase * Random.Range(0.85f, 1.2f), 1f),

                rollAngle = Random.Range(0f, 360f),

                rollSpeed = Random.Range(-1.5f, 1.5f),

                faceCamera = true

            };

            _clouds.Add(puff);

        }



        // (2) 하층 구름 바다 (Bottom Cloud Sea) - 발판 아래 끝없는 암흑 폭풍의 바다

        Transform seaRoot = new GameObject("BottomCloudSea").transform;

        seaRoot.SetParent(transform, false);



        for (int i = 0; i < bottomSeaCount; i++)

        {

            float angle = (i / (float)bottomSeaCount) * 360f + Random.Range(-12f, 12f);

            float radius = Random.Range(15f, 62f);

            float height = Random.Range(-22f, -14f);

            float scaleBase = Random.Range(35f, 58f);



            var seaGo = new GameObject($"Cloud_Sea_{i}");

            seaGo.transform.SetParent(seaRoot, false);

            seaGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;

            var mr = seaGo.AddComponent<MeshRenderer>();

            mr.sharedMaterial = cloudMaterial;

            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            mr.receiveShadows = false;



            var puff = new CloudPuff

            {

                transform = seaGo.transform,

                radius = radius,

                angle = angle,

                speed = Random.Range(0.8f, 1.6f),

                baseHeight = height,

                bobPhase = Random.Range(0f, 360f),

                bobSpeed = Random.Range(0.4f, 0.8f),

                bobAmp = Random.Range(1.2f, 2.5f),

                baseScale = new Vector3(scaleBase, scaleBase, 1f),

                rollAngle = Random.Range(0f, 360f),

                rollSpeed = Random.Range(-0.8f, 0.8f),

                faceCamera = false // 바닥면 수평 배치

            };

            seaGo.transform.rotation = Quaternion.Euler(90f, puff.rollAngle, 0f);

            _clouds.Add(puff);

        }



        // (3) 상공 뇌운 (Upper Thunderheads) - 거대한 먹구름 천장

        Transform upperRoot = new GameObject("UpperThunderheads").transform;

        upperRoot.SetParent(transform, false);



        for (int i = 0; i < upperThunderCount; i++)

        {

            float angle = (i / (float)upperThunderCount) * 360f + Random.Range(-15f, 15f);

            float radius = Random.Range(20f, 65f);

            float height = Random.Range(42f, 58f);

            float scaleBase = Random.Range(40f, 68f);



            var upGo = new GameObject($"Cloud_Upper_{i}");

            upGo.transform.SetParent(upperRoot, false);

            upGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;

            var mr = upGo.AddComponent<MeshRenderer>();

            mr.sharedMaterial = cloudMaterial;

            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            mr.receiveShadows = false;



            var puff = new CloudPuff

            {

                transform = upGo.transform,

                radius = radius,

                angle = angle,

                speed = -Random.Range(0.6f, 1.4f), // 역회전으로 시차/원근감 극대화

                baseHeight = height,

                bobPhase = Random.Range(0f, 360f),

                bobSpeed = Random.Range(0.3f, 0.7f),

                bobAmp = Random.Range(2f, 4.5f),

                baseScale = new Vector3(scaleBase, scaleBase, 1f),

                rollAngle = Random.Range(0f, 360f),

                rollSpeed = Random.Range(-0.6f, 0.6f),

                faceCamera = true

            };

            _clouds.Add(puff);

        }

    }



    private void ConfigureLineRenderer(LineRenderer lr, float startWidth, float endWidth)

    {

        lr.material = lightningMaterial;

        lr.startWidth = startWidth;

        lr.endWidth = endWidth;

        lr.useWorldSpace = true;

        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        lr.receiveShadows = false;

        lr.positionCount = 0;

        lr.enabled = false;

    }



    private Mesh CreateQuadMesh()

    {

        Mesh mesh = new Mesh { name = "StormCloudQuad" };

        mesh.vertices = new[]

        {

            new Vector3(-0.5f, -0.5f, 0f),

            new Vector3( 0.5f, -0.5f, 0f),

            new Vector3(-0.5f,  0.5f, 0f),

            new Vector3( 0.5f,  0.5f, 0f)

        };

        mesh.uv = new[]

        {

            new Vector2(0f, 0f),

            new Vector2(1f, 0f),

            new Vector2(0f, 1f),

            new Vector2(1f, 1f)

        };

        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };

        mesh.normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };

        mesh.RecalculateBounds();

        return mesh;

    }



    private void Update()

    {

        TrackFocusTarget();

        UpdateClouds();



        if (Time.time >= _nextStrikeTime && !_isStriking)

        {

            StartCoroutine(LightningStrikeRoutine());

            _nextStrikeTime = Time.time + Random.Range(minStrikeInterval, maxStrikeInterval);

        }

    }



    private void TrackFocusTarget()

    {

        Vector3 target = Vector3.zero;

        if (HPlatformerPlayer.I != null)

        {

            target = HPlatformerPlayer.I.transform.position;

        }

        else if (HQuarterViewCamera.I != null)

        {

            target = HQuarterViewCamera.I.transform.position;

        }



        // 플레이어/카메라 X, Z 위치를 부드럽게 추종하여 항상 주위가 검은 구름으로 감싸이도록 함

        Vector3 current = transform.position;

        float nx = Mathf.Lerp(current.x, target.x, Time.deltaTime * 2.0f);

        float nz = Mathf.Lerp(current.z, target.z, Time.deltaTime * 2.0f);

        transform.position = new Vector3(nx, 0f, nz);

    }



    private void UpdateClouds()

    {

        if (_mainCam == null) _mainCam = Camera.main;

        Transform camTrans = _mainCam != null ? _mainCam.transform : null;

        float dt = Time.deltaTime;

        float time = Time.time;



        for (int i = 0; i < _clouds.Count; i++)

        {

            var c = _clouds[i];

            if (c.transform == null) continue;



            // 1. 공전(소용돌이 회전)

            c.angle += c.speed * dt;

            float rad = c.angle * Mathf.Deg2Rad;

            float px = Mathf.Cos(rad) * c.radius;

            float pz = Mathf.Sin(rad) * c.radius;



            // 2. 상하 율동(Bobbing)

            float py = c.baseHeight + Mathf.Sin((time * c.bobSpeed) + c.bobPhase) * c.bobAmp;



            c.transform.localPosition = new Vector3(px, py, pz);



            // 3. 자전(Roll) 및 스케일 펄스

            c.rollAngle += c.rollSpeed * dt;

            float scaleMult = 1f + Mathf.Sin(time * 0.7f + c.bobPhase) * 0.08f;

            c.transform.localScale = c.baseScale * scaleMult;



            // 4. 빌보드 회전 (카메라 정면 응시)

            if (c.faceCamera && camTrans != null)

            {

                c.transform.rotation = camTrans.rotation * Quaternion.Euler(0f, 0f, c.rollAngle);

            }

            else if (!c.faceCamera)

            {

                // 수평 구름 바다는 살짝 기울여 롤 회전

                c.transform.rotation = Quaternion.Euler(90f, c.rollAngle, 0f);

            }

        }

    }



    /// <summary>

    /// 원경의 먹구름 사이로 지그재그 번개가 내리치고, 섬광과 천둥소리가 울려 퍼지는 시퀀스

    /// </summary>

    private IEnumerator LightningStrikeRoutine()

    {

        _isStriking = true;



        if (_mainCam == null) _mainCam = Camera.main;



        // 1. 번개 낙뢰 위치 계산 (원경 42 ~ 65m, 고도 45m -> -5m)

        float strikeAngle = Random.Range(0f, 360f) * Mathf.Deg2Rad;

        float strikeDist = Random.Range(42f, 65f);

        Vector3 anchor = transform.position;

        Vector3 centerStrike = anchor + new Vector3(Mathf.Cos(strikeAngle) * strikeDist, 0f, Mathf.Sin(strikeAngle) * strikeDist);



        Vector3 startPt = centerStrike + new Vector3(Random.Range(-5f, 5f), Random.Range(42f, 52f), Random.Range(-5f, 5f));

        Vector3 endPt = centerStrike + new Vector3(Random.Range(-8f, 8f), Random.Range(-6f, 4f), Random.Range(-8f, 8f));



        // 2. 지그재그 낙뢰 경로 생성

        List<Vector3> mainPoints = GenerateJaggedBoltPoints(startPt, endPt, 16, 2.2f);

        List<Vector3> branchPoints = null;



        if (mainPoints.Count > 10)

        {

            int branchIdx = Random.Range(6, 11);

            Vector3 branchStart = mainPoints[branchIdx];

            Vector3 branchDir = (endPt - startPt).normalized;

            Vector3 branchSide = Quaternion.Euler(0f, Random.Range(30f, 65f) * (Random.value > 0.5f ? 1 : -1), 0f) * branchDir;

            Vector3 branchEnd = branchStart + branchSide * Random.Range(10f, 18f) + Vector3.down * Random.Range(5f, 10f);

            branchPoints = GenerateJaggedBoltPoints(branchStart, branchEnd, 8, 1.4f);

        }



        // 라인 렌더러에 좌표 설정

        if (_mainBoltLine != null)

        {

            _mainBoltLine.positionCount = mainPoints.Count;

            _mainBoltLine.SetPositions(mainPoints.ToArray());

        }

        if (_branchBoltLine != null && branchPoints != null)

        {

            _branchBoltLine.positionCount = branchPoints.Count;

            _branchBoltLine.SetPositions(branchPoints.ToArray());

        }



        // 섬광 조명 방향 설정

        if (_flashLight != null)

        {

            _flashLight.transform.position = startPt;

            _flashLight.transform.LookAt(centerStrike);

        }



        _baseAmbient = RenderSettings.ambientLight;



        // [사운드 재생]: 낙뢰 벼락음 + 저음 천둥 굉음

        PlayLightningAndThunder();



        // [Phase 1: 사전 미세 섬광 (Pre-flash flicker)]

        SetAtmosphereLight(0.55f, 1.2f, 0.4f);

        yield return new WaitForSeconds(0.04f);



        // 짧은 암전 간격

        SetAtmosphereLight(0.28f, 0f, 0f);

        yield return new WaitForSeconds(0.025f);



        // [Phase 2: 본 번개 타격 (Main Strike Flash)]

        if (_mainBoltLine != null) _mainBoltLine.enabled = true;

        if (_branchBoltLine != null && branchPoints != null) _branchBoltLine.enabled = true;



        SetAtmosphereLight(0.95f, 3.4f, 1.0f);



        // 카메라 진동 연출 (화면 흔들림)

        if (HQuarterViewCamera.I != null)

        {

            HQuarterViewCamera.I.TriggerShake(0.18f, 0.22f);

        }



        yield return new WaitForSeconds(0.11f);



        // [Phase 3: 2차 깜빡임 (After-pulse)]

        SetAtmosphereLight(0.62f, 1.5f, 0.5f);

        yield return new WaitForSeconds(0.05f);



        // 번개 궤적 소멸

        if (_mainBoltLine != null) _mainBoltLine.enabled = false;

        if (_branchBoltLine != null) _branchBoltLine.enabled = false;



        // [Phase 4: 부드러운 잔광 감쇠 (Decay)]

        float decayTime = 0.32f;

        float elapsed = 0f;

        while (elapsed < decayTime)

        {

            elapsed += Time.deltaTime;

            float t = elapsed / decayTime;

            float flashFactor = Mathf.Lerp(0.5f, 0f, t);

            SetAtmosphereLight(Mathf.Lerp(0.62f, 0.25f, t), Mathf.Lerp(1.5f, 0f, t), flashFactor);

            yield return null;

        }



        // 복원 완료

        RestoreNormalLighting();

        _isStriking = false;

    }



    private List<Vector3> GenerateJaggedBoltPoints(Vector3 start, Vector3 end, int segments, float maxJitter)

    {

        var points = new List<Vector3>(segments + 1) { start };

        Vector3 totalDiff = end - start;

        Vector3 dir = totalDiff.normalized;

        Vector3 perp1 = Vector3.Cross(dir, Vector3.up).normalized;

        if (perp1.sqrMagnitude < 0.01f) perp1 = Vector3.right;

        Vector3 perp2 = Vector3.Cross(dir, perp1).normalized;



        for (int i = 1; i < segments; i++)

        {

            float progress = (float)i / segments;

            Vector3 basePoint = Vector3.Lerp(start, end, progress);



            // 중앙부에서 변위가 가장 크고 양 끝에서는 수렴하도록 포물선 감쇠

            float envelope = Mathf.Sin(progress * Mathf.PI);

            float jitterMag = maxJitter * envelope;



            Vector3 offset = (perp1 * Random.Range(-1f, 1f) + perp2 * Random.Range(-1f, 1f)).normalized

                             * Random.Range(0.2f, jitterMag);



            points.Add(basePoint + offset);

        }



        points.Add(end);

        return points;

    }



    private void SetAtmosphereLight(float ambientIntensity, float lightIntensity, float bgFlashFactor)

    {

        // 1. 앰비언트 라이트 섬광 (차가운 청백색 펄스)

        RenderSettings.ambientLight = Color.Lerp(_baseAmbient, new Color(0.85f, 0.90f, 1.05f, 1f), ambientIntensity);



        // 2. 방향성 섬광 라이트

        if (_flashLight != null)

        {

            _flashLight.intensity = lightIntensity;

            _flashLight.enabled = lightIntensity > 0.01f;

        }



        // 3. 카메라 배경색 섬광 (심연 칠흑 -> 번개 보랏빛)

        if (_mainCam != null)

        {

            _mainCam.backgroundColor = Color.Lerp(_abyssBgColor, _lightningFlashColor, bgFlashFactor);

        }

    }



    private void RestoreNormalLighting()

    {

        RenderSettings.ambientLight = _baseAmbient;

        if (_flashLight != null)

        {

            _flashLight.intensity = 0f;

            _flashLight.enabled = false;

        }

        if (_mainCam != null)

        {

            _mainCam.backgroundColor = _abyssBgColor;

        }

    }



    private void PlayLightningAndThunder()
    {
        if (_audioSource != null)
        {
            if (lightningSfx == null)
            {
                lightningSfx = Resources.Load<AudioClip>("Sounds/천둥번개");
#if UNITY_EDITOR
                if (lightningSfx == null)
                    lightningSfx = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Jong/천둥번개.wav");
#endif
            }

            if (lightningSfx != null)
            {
                if (_soundFadeRoutine != null)
                    StopCoroutine(_soundFadeRoutine);
                _soundFadeRoutine = StartCoroutine(PlayLightningSoundWithDecayRoutine());
            }
        }
    }

    /// <summary>
    /// 번개 이펙트의 섬광과 진동에 맞춰 천둥번개 사운드를 재생하며,
    /// 이펙트 종료 직후 잔음(reverb rumble)이 잠깐 자연스럽게 울려 퍼지다 서서히 페이드아웃되어 꺼지도록 조절합니다.
    /// </summary>
    private IEnumerator PlayLightningSoundWithDecayRoutine()
    {
        if (_audioSource == null || lightningSfx == null) yield break;

        if (lightningSfx.loadState == AudioDataLoadState.Unloaded)
            lightningSfx.LoadAudioData();

        float sfxVolume = HSoundMng.IsSfxMuted() ? 0f : HSoundMng.GetSfxVolume();
        float peakVolume = thunderPeakVolume * sfxVolume;

        _audioSource.Stop();
        _audioSource.clip = lightningSfx;
        _audioSource.loop = false;
        _audioSource.volume = peakVolume;
        _audioSource.pitch = Random.Range(0.97f, 1.03f);
        _audioSource.Play();

        // 천둥번개.wav 앞부분 약 0.3초 무음을 건너뛰어, 벼락 소리가 섬광(Phase 2) 직후에 바로 터지도록 맞춤
        float startOffset = Mathf.Clamp(thunderStartOffset, 0f, Mathf.Max(0f, lightningSfx.length - 0.1f));
        if (startOffset > 0f) _audioSource.time = startOffset;

        // 1. 본 벼락 + 첫 우르릉 구간: 섬광/화면 흔들림 동안 풀 볼륨 유지
        float holdElapsed = 0f;
        while (holdElapsed < thunderHoldDuration)
        {
            if (_audioSource == null) yield break;
            holdElapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        // 2. 잔음(리버브 럼블) 구간: 잠깐 귀에 남아 울리다가 지수 곡선으로 부드럽게 0까지 페이드아웃
        const float k = 4f;
        float tailEnd = Mathf.Exp(-k);
        float elapsed = 0f;
        float startVol = _audioSource.volume;
        while (elapsed < thunderTailDuration)
        {
            if (_audioSource == null) yield break;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / thunderTailDuration);
            float gain = (Mathf.Exp(-k * t) - tailEnd) / (1f - tailEnd);
            _audioSource.volume = startVol * gain;
            yield return null;
        }

        _audioSource.volume = 0f;
        _audioSource.Stop();
        _soundFadeRoutine = null;
    }



    private IEnumerator PlayDelayedThunderRoutine(float delay, float volume)

    {

        yield break;

    }



    private void OnDestroy()

    {

        if (_instance == this)

        {

            RestoreNormalLighting();

            _instance = null;

        }

    }

}

