using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 타이틀 및 스테이지 선택 화면 배경의 좌/우 벽면에 3D 횃불(Torch.001)과
/// 다층 3D 화염/불씨/열기 오라 이펙트 및 실시간 흔들리는 조명을 렌더링하여
/// 풀스크린 배경 레이어 위에 투명 RenderTexture로 합성하는 전용 렌더러.
/// </summary>
[ExecuteAlways]
public class HDungeonTitle3DTorchRenderer : MonoBehaviour
{
    private static HDungeonTitle3DTorchRenderer _instance;
    public static HDungeonTitle3DTorchRenderer Instance => _instance;

    private GameObject _worldRoot;
    private Camera _torchCamera;
    private RenderTexture _torchRT;
    private RawImage _overlayRawImage;

    private Transform _leftTorchRoot;
    private Transform _rightTorchRoot;

    private Light _leftPointLight;
    private Light _rightPointLight;

    private readonly List<Transform> _animatedFlames = new List<Transform>();
    private readonly List<Vector3> _flameBaseScales = new List<Vector3>();
    private readonly List<ParticleSystem> _particleSystems = new List<ParticleSystem>();

    private Material _matIronSconce;
    private Material _matBronzeTrim;
    private Material _matEmberCoal;
    private Material _matFlameCore;
    private Material _matFlameMid;
    private Material _matParticleAdditive;
    private Texture2D _radialGlowTex;

    public static HDungeonTitle3DTorchRenderer AttachOrGet(Transform fullscreenBgTransform)
    {
        if (fullscreenBgTransform == null) return null;

        var existing = fullscreenBgTransform.GetComponent<HDungeonTitle3DTorchRenderer>();
        if (existing == null)
        {
            existing = fullscreenBgTransform.gameObject.AddComponent<HDungeonTitle3DTorchRenderer>();
        }
        existing.Initialize(fullscreenBgTransform);
        return existing;
    }

    private void Awake()
    {
        _instance = this;
        Initialize(transform);
    }

    public void Initialize(Transform bgTransform)
    {
        _instance = this;
        EnsureMaterials();
        Setup3DTorchWorld();
        SetupOverlayRawImage(bgTransform);
    }

    private void EnsureMaterials()
    {
        if (_radialGlowTex == null)
        {
            int size = 64;
            _radialGlowTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _radialGlowTex.wrapMode = TextureWrapMode.Clamp;
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float maxR = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center) / maxR;
                    float a = Mathf.Clamp01(1f - dist);
                    a = a * a * a; // 더욱 부드러운 가우시안 감쇠
                    _radialGlowTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            _radialGlowTex.Apply();
        }

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Standard")
                        ?? Shader.Find("Unlit/Color");

        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                          ?? Shader.Find("Unlit/Color");

        if (_matIronSconce == null)
        {
            _matIronSconce = new Material(litShader);
            _matIronSconce.color = new Color(0.18f, 0.15f, 0.13f);
            if (_matIronSconce.HasProperty("_Smoothness")) _matIronSconce.SetFloat("_Smoothness", 0.55f);
            if (_matIronSconce.HasProperty("_Metallic")) _matIronSconce.SetFloat("_Metallic", 0.70f);
        }

        if (_matBronzeTrim == null)
        {
            _matBronzeTrim = new Material(litShader);
            _matBronzeTrim.color = new Color(0.62f, 0.45f, 0.24f);
            if (_matBronzeTrim.HasProperty("_Smoothness")) _matBronzeTrim.SetFloat("_Smoothness", 0.65f);
            if (_matBronzeTrim.HasProperty("_Metallic")) _matBronzeTrim.SetFloat("_Metallic", 0.80f);
        }

        if (_matEmberCoal == null)
        {
            _matEmberCoal = new Material(litShader);
            _matEmberCoal.color = new Color(1.0f, 0.35f, 0.05f);
            _matEmberCoal.EnableKeyword("_EMISSION");
            if (_matEmberCoal.HasProperty("_EmissionColor"))
                _matEmberCoal.SetColor("_EmissionColor", new Color(1.0f, 0.42f, 0.08f) * 2.5f);
        }

        if (_matFlameMid == null)
        {
            _matFlameMid = new Material(unlitShader);
            _matFlameMid.color = new Color(1.0f, 0.42f, 0.04f, 1f);
            if (_matFlameMid.HasProperty("_BaseColor"))
                _matFlameMid.SetColor("_BaseColor", new Color(1.0f, 0.42f, 0.04f, 1f));
        }

        if (_matFlameCore == null)
        {
            _matFlameCore = new Material(unlitShader);
            _matFlameCore.color = new Color(1.0f, 0.88f, 0.42f, 1f);
            if (_matFlameCore.HasProperty("_BaseColor"))
                _matFlameCore.SetColor("_BaseColor", new Color(1.0f, 0.88f, 0.42f, 1f));
        }

        if (_matParticleAdditive == null)
        {
            var baseFireMat = Resources.Load<Material>("Materials/M_TrapFireAdditive");
            if (baseFireMat != null)
            {
                _matParticleAdditive = new Material(baseFireMat);
                _matParticleAdditive.mainTexture = _radialGlowTex;
                if (_matParticleAdditive.HasProperty("_BaseMap"))
                    _matParticleAdditive.SetTexture("_BaseMap", _radialGlowTex);
            }
            else
            {
                Shader partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? unlitShader;
                _matParticleAdditive = new Material(partShader);
                _matParticleAdditive.mainTexture = _radialGlowTex;
                if (_matParticleAdditive.HasProperty("_BaseMap"))
                    _matParticleAdditive.SetTexture("_BaseMap", _radialGlowTex);
                if (_matParticleAdditive.HasProperty("_Surface"))
                    _matParticleAdditive.SetFloat("_Surface", 1f);
                if (_matParticleAdditive.HasProperty("_Blend"))
                    _matParticleAdditive.SetFloat("_Blend", 2f);
                _matParticleAdditive.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _matParticleAdditive.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _matParticleAdditive.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                _matParticleAdditive.SetInt("_ZWrite", 0);
                _matParticleAdditive.renderQueue = 3000;
            }
        }
    }

    private void Setup3DTorchWorld()
    {
        var allGos = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var go in allGos)
        {
            if (go != null && go.name == "Title3DTorchWorldRoot" && (_worldRoot == null || go != _worldRoot))
            {
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
        }

        if (_worldRoot == null)
        {
            _worldRoot = new GameObject("Title3DTorchWorldRoot");
            _worldRoot.transform.position = new Vector3(0f, -850f, 0f);
        }

        if (_torchCamera != null)
        {
            _torchCamera.targetTexture = null;
        }

        for (int i = _worldRoot.transform.childCount - 1; i >= 0; i--)
        {
            var c = _worldRoot.transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }

        _animatedFlames.Clear();
        _flameBaseScales.Clear();
        _particleSystems.Clear();

        // 1. 전용 3D 횃불 카메라
        var camObj = new GameObject("Title3DTorchCamera", typeof(Camera));
        camObj.transform.SetParent(_worldRoot.transform, false);
        camObj.transform.localPosition = new Vector3(0f, 0f, -5.0f);
        camObj.transform.localRotation = Quaternion.identity;

        _torchCamera = camObj.GetComponent<Camera>();
        _torchCamera.fieldOfView = 30f;
        _torchCamera.nearClipPlane = 0.1f;
        _torchCamera.farClipPlane = 30f;
        _torchCamera.clearFlags = CameraClearFlags.SolidColor;
        _torchCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);

        if (_torchRT == null || !_torchRT.IsCreated())
        {
            _torchRT = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            _torchRT.Create();
        }
        _torchCamera.targetTexture = _torchRT;

        // 2. 3D 횃불 전용 은은한 림/필 라이트
        var keyLightObj = new GameObject("TorchRimKeyLight", typeof(Light));
        keyLightObj.transform.SetParent(_worldRoot.transform, false);
        keyLightObj.transform.localRotation = Quaternion.Euler(22f, -18f, 0f);
        var keyLight = keyLightObj.GetComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.color = new Color(1.0f, 0.85f, 0.65f);
        keyLight.intensity = 1.15f;

        // 3. 좌/우 3D 횃불 어셈블리 생성
        // 배경 벽면의 황금빛 횃불 광원 중심(x ≈ 360 / 1560)과 정확히 일치하도록 배치
        _leftTorchRoot = BuildSingle3DTorch(_worldRoot.transform, "Torch3D_Left", new Vector3(-1.32f, 0.10f, 0f), isLeft: true, out _leftPointLight);
        _rightTorchRoot = BuildSingle3DTorch(_worldRoot.transform, "Torch3D_Right", new Vector3(1.32f, 0.10f, 0f), isLeft: false, out _rightPointLight);

        // 에디터 및 초기 프레임에서도 파티클 불꽃이 풍성하게 피어오른 상태로 보이도록 시뮬레이션
        foreach (var ps in _particleSystems)
        {
            if (ps != null)
            {
                ps.Simulate(1.6f, true, true);
                if (Application.isPlaying) ps.Play(true);
            }
        }
    }

    private Transform BuildSingle3DTorch(Transform parent, string name, Vector3 localPos, bool isLeft, out Light pointLight)
    {
        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        root.localPosition = localPos;
        // 안쪽(중앙 아치문 방향)으로 살짝 비스듬히 돌아간 입체 앵글 부여
        root.localRotation = Quaternion.Euler(5f, isLeft ? 16f : -16f, 0f);

        // A. 실제 3D Torch.001 프리팹 인스턴스화 (팔각형 벽면 방패 마운트 + 대각선 횃불 봉 + 철제 화로 바구니 일체형 3D 메쉬)
        Vector3 basketWorldOffset = new Vector3(0f, 0.14f, -0.44f);
        var torchPrefab = Resources.Load<GameObject>("Prefabs/DungeonDiorama/Torch.001");
        if (torchPrefab != null)
        {
            var torchInstance = Instantiate(torchPrefab, root);
            torchInstance.name = "TorchMesh_3D";
            torchInstance.transform.localPosition = new Vector3(0f, -0.08f, -0.12f);
            // 카메라 쪽(-Z)으로 횃불이 뻗어 나오도록 Y축 180도 회전
            torchInstance.transform.localRotation = Quaternion.Euler(6f, 180f, 0f);
            torchInstance.transform.localScale = new Vector3(0.88f, 0.88f, 0.88f);

            var cols = torchInstance.GetComponentsInChildren<Collider>(true);
            foreach (var c in cols) DestroyImmediate(c);

            var childLights = torchInstance.GetComponentsInChildren<Light>(true);
            foreach (var l in childLights)
            {
                if (l != null)
                {
                    if (Application.isPlaying) Destroy(l.gameObject);
                    else DestroyImmediate(l.gameObject);
                }
            }

            // 프리팹 내장 Fire_Effect 위치 기준 바구니 좌표 추출 후 커스텀 소프트 글로우 파티클로 통합
            var fireEffectTr = torchInstance.transform.Find("Fire_Effect");
            if (fireEffectTr != null)
            {
                basketWorldOffset = root.InverseTransformPoint(fireEffectTr.position);
                var psList = fireEffectTr.GetComponentsInChildren<ParticleSystem>(true);
                foreach (var ps in psList)
                {
                    if (ps != null)
                    {
                        _particleSystems.Add(ps);
                    }
                }
            }
        }
        else
        {
            var shaft = CreatePrimitiveMesh(PrimitiveType.Cylinder, "TorchShaft", root, new Vector3(0f, -0.12f, -0.18f), new Vector3(0.08f, 0.26f, 0.08f), _matIronSconce);
            shaft.localRotation = Quaternion.Euler(-22f, 0f, 0f);
        }

        // B. 3D 횃불 철제 화로 바구니 내부에서 이글거리는 숯불(Glowing Coals)과 입체 불꽃 심지(Inner Flame Core)
        Vector3 coalCenter = basketWorldOffset + new Vector3(0f, -0.02f, 0f);
        CreatePrimitiveMesh(PrimitiveType.Sphere, "EmberCoal_C", root, coalCenter, new Vector3(0.11f, 0.07f, 0.11f), _matEmberCoal);
        CreatePrimitiveMesh(PrimitiveType.Sphere, "EmberCoal_L", root, coalCenter + new Vector3(-0.04f, 0.01f, -0.01f), new Vector3(0.075f, 0.055f, 0.075f), _matEmberCoal);
        CreatePrimitiveMesh(PrimitiveType.Sphere, "EmberCoal_R", root, coalCenter + new Vector3(0.04f, 0.01f, 0.01f), new Vector3(0.075f, 0.055f, 0.075f), _matEmberCoal);

        // 화로 바구니 바로 위에서 타오르는 날렵한 입체 3D 불꽃 심지 + 소프트 글로우 화염 파티클 조합
        var flameCoreGroup = new GameObject("Inner3DFlameWick").transform;
        flameCoreGroup.SetParent(root, false);
        flameCoreGroup.localPosition = basketWorldOffset + new Vector3(0f, 0.06f, 0f);

        var midFlame = CreatePrimitiveMesh(PrimitiveType.Sphere, "FlameMidWick", flameCoreGroup, new Vector3(0f, 0.03f, 0f), new Vector3(0.095f, 0.21f, 0.095f), _matFlameMid);
        var coreFlame = CreatePrimitiveMesh(PrimitiveType.Sphere, "FlameBrightCore", flameCoreGroup, new Vector3(0f, -0.01f, -0.01f), new Vector3(0.062f, 0.13f, 0.062f), _matFlameCore);
        var tongueL = CreatePrimitiveMesh(PrimitiveType.Sphere, "FlameTongueL", flameCoreGroup, new Vector3(-0.04f, 0.07f, 0f), new Vector3(0.050f, 0.14f, 0.050f), _matFlameMid);
        tongueL.localRotation = Quaternion.Euler(0f, 0f, -14f);
        var tongueR = CreatePrimitiveMesh(PrimitiveType.Sphere, "FlameTongueR", flameCoreGroup, new Vector3(0.04f, 0.06f, 0f), new Vector3(0.046f, 0.13f, 0.046f), _matFlameMid);
        tongueR.localRotation = Quaternion.Euler(0f, 0f, 13f);

        RegisterAnimatedFlame(midFlame);
        RegisterAnimatedFlame(coreFlame);
        RegisterAnimatedFlame(tongueL);
        RegisterAnimatedFlame(tongueR);

        // C. 풍성한 3D 소프트 애디티브 화염 & 상승 불티(Sparks) 파티클 이펙트 (바구니 정중앙에서 피어오름)
        BuildFireAndEmberParticles(root, basketWorldOffset);

        // D. 실시간 다이나믹 포인트 라이트
        var lightObj = new GameObject("Torch3DPointLight", typeof(Light));
        lightObj.transform.SetParent(root, false);
        lightObj.transform.localPosition = basketWorldOffset + new Vector3(0f, 0.15f, -0.22f);
        pointLight = lightObj.GetComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = new Color(1.0f, 0.58f, 0.18f);
        pointLight.intensity = 4.2f;
        pointLight.range = 4.5f;

        return root;
    }

    private void RegisterAnimatedFlame(Transform t)
    {
        _animatedFlames.Add(t);
        _flameBaseScales.Add(t.localScale);
    }

    private void BuildFireAndEmberParticles(Transform torchRoot, Vector3 emitPos)
    {
        // 1. 주 화염 파티클 (Soft Additive Fire Plume)
        var fireGo = new GameObject("VFX_TorchFirePlume");
        fireGo.transform.SetParent(torchRoot, false);
        fireGo.transform.localPosition = emitPos;
        fireGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        var firePs = fireGo.AddComponent<ParticleSystem>();
        var main = firePs.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.40f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
        main.maxParticles = 65;

        var emission = firePs.emission;
        emission.rateOverTime = 42f;

        var shape = firePs.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 10f;
        shape.radius = 0.04f;

        var colLife = firePs.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(1.0f, 0.95f, 0.68f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.52f, 0.10f), 0.45f),
                new GradientColorKey(new Color(0.85f, 0.16f, 0.02f), 1.0f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.88f, 0.20f),
                new GradientAlphaKey(0.55f, 0.65f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeLife = firePs.sizeOverLifetime;
        sizeLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0.0f, 0.70f),
            new Keyframe(0.28f, 1.0f),
            new Keyframe(1.0f, 0.12f)
        );
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var firePsr = fireGo.GetComponent<ParticleSystemRenderer>();
        firePsr.sharedMaterial = _matParticleAdditive;
        firePsr.renderMode = ParticleSystemRenderMode.Billboard;

        _particleSystems.Add(firePs);

        // 2. 떠오르는 황금/오렌지 불티 스파크 (Rising Sparks & Embers)
        var sparkGo = new GameObject("VFX_TorchRisingSparks");
        sparkGo.transform.SetParent(torchRoot, false);
        sparkGo.transform.localPosition = emitPos + new Vector3(0f, 0.05f, 0f);
        sparkGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        var sparkPs = sparkGo.AddComponent<ParticleSystem>();
        var sMain = sparkPs.main;
        sMain.loop = true;
        sMain.playOnAwake = true;
        sMain.simulationSpace = ParticleSystemSimulationSpace.Local;
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.50f);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.065f);
        sMain.maxParticles = 50;

        var sEmission = sparkPs.emission;
        sEmission.rateOverTime = 24f;

        var sShape = sparkPs.shape;
        sShape.enabled = true;
        sShape.shapeType = ParticleSystemShapeType.Cone;
        sShape.angle = 22f;
        sShape.radius = 0.05f;

        var sCol = sparkPs.colorOverLifetime;
        sCol.enabled = true;
        Gradient sGrad = new Gradient();
        sGrad.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(1.0f, 0.94f, 0.55f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.45f, 0.08f), 0.70f),
                new GradientColorKey(new Color(0.75f, 0.15f, 0.02f), 1.0f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(1.0f, 0.15f),
                new GradientAlphaKey(0.80f, 0.70f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        sCol.color = new ParticleSystem.MinMaxGradient(sGrad);

        var sparkPsr = sparkGo.GetComponent<ParticleSystemRenderer>();
        sparkPsr.sharedMaterial = _matParticleAdditive;
        sparkPsr.renderMode = ParticleSystemRenderMode.Billboard;

        _particleSystems.Add(sparkPs);
    }

    private Transform CreatePrimitiveMesh(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;

        var col = go.GetComponent<Collider>();
        if (col != null) DestroyImmediate(col);

        var mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) mr.sharedMaterial = mat;

        return go.transform;
    }

    private void SetupOverlayRawImage(Transform bgTransform)
    {
        if (bgTransform == null) return;

        var existing = bgTransform.Find("Title3DTorchOverlay");
        GameObject overlayGo;
        if (existing != null)
        {
            overlayGo = existing.gameObject;
        }
        else
        {
            overlayGo = new GameObject("Title3DTorchOverlay", typeof(RectTransform), typeof(RawImage));
            overlayGo.transform.SetParent(bgTransform, false);
        }

        overlayGo.transform.SetAsFirstSibling();

        var rect = overlayGo.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        _overlayRawImage = overlayGo.GetComponent<RawImage>();
        if (_overlayRawImage == null) _overlayRawImage = overlayGo.AddComponent<RawImage>();
        _overlayRawImage.texture = _torchRT;
        _overlayRawImage.color = Color.white;
        _overlayRawImage.raycastTarget = false;

        // 3D 횃불 화로 위치에 해상도 독립적(Normalized Anchor)으로 정확히 일치하는 열기 글로우 헤일로
        EnsureWallHalo(overlayGo.transform, "TorchHalo_Left", new Vector2(0.165f, 0.575f));
        EnsureWallHalo(overlayGo.transform, "TorchHalo_Right", new Vector2(0.835f, 0.575f));
    }

    private void EnsureWallHalo(Transform parent, string name, Vector2 normAnchor)
    {
        var existing = parent.Find(name);
        GameObject haloGo = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(RawImage));
        haloGo.transform.SetParent(parent, false);

        var rect = haloGo.GetComponent<RectTransform>();
        rect.anchorMin = normAnchor;
        rect.anchorMax = normAnchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(680f, 680f);

        var raw = haloGo.GetComponent<RawImage>();
        raw.texture = _radialGlowTex;
        raw.color = new Color(1.0f, 0.54f, 0.12f, 0.30f);
        raw.raycastTarget = false;
    }

    private void Update()
    {
        float t = Application.isPlaying ? Time.unscaledTime : (float)(System.DateTime.Now.Ticks % 100000000L) / 10000000f;

        for (int i = 0; i < _animatedFlames.Count; i++)
        {
            var flame = _animatedFlames[i];
            if (flame == null) continue;

            Vector3 baseScale = _flameBaseScales[i];
            float phase = i * 1.37f;
            float scaleY = 1.0f + 0.18f * Mathf.Sin(t * 11.5f + phase) + 0.08f * Mathf.Cos(t * 19.3f + phase);
            float scaleXZ = 1.0f - 0.07f * Mathf.Sin(t * 11.5f + phase);
            flame.localScale = new Vector3(baseScale.x * scaleXZ, baseScale.y * scaleY, baseScale.z * scaleXZ);
        }

        if (_leftPointLight != null)
        {
            _leftPointLight.intensity = 4.2f + 0.85f * Mathf.Sin(t * 9.8f) + 0.45f * Mathf.Cos(t * 17.2f);
        }
        if (_rightPointLight != null)
        {
            _rightPointLight.intensity = 4.2f + 0.85f * Mathf.Sin(t * 10.4f + 1.8f) + 0.45f * Mathf.Cos(t * 16.1f + 0.9f);
        }
    }

    public void SetVisible(bool visible)
    {
        if (_worldRoot != null) _worldRoot.SetActive(visible);
        if (_torchCamera != null) _torchCamera.enabled = visible;
        if (_overlayRawImage != null) _overlayRawImage.gameObject.SetActive(visible);
    }

    private void OnDestroy()
    {
        if (_torchCamera != null)
        {
            _torchCamera.targetTexture = null;
        }
        if (_torchRT != null)
        {
            if (RenderTexture.active == _torchRT) RenderTexture.active = null;
            _torchRT.Release();
            DestroyImmediate(_torchRT);
            _torchRT = null;
        }
        if (_worldRoot != null)
        {
            if (Application.isPlaying) Destroy(_worldRoot);
            else DestroyImmediate(_worldRoot);
        }
    }
}
