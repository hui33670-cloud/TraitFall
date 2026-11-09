using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// 스테이지 선택 화면에서 각 스테이지의 콘셉트를 압축한 고품질 3D 미니어처 부유 섬(Diorama)을 렌더링하고
/// 좌우 스왑(Carousel)을 관리하는 시스템.
/// - 실제 인게임 던전 벽돌 머티리얼(M_DungeonBrickPlatform)과 특성 발판 머티리얼(슬라임, 가속, 빙판, 슈퍼바운스),
///   용암 머티리얼 및 던전 건축 프리팹을 사용하여 정교한 미니어처 성채로 구성.
/// - 상/하단 UI 및 좌/우 화살표와 절대 겹치지 않도록 카메라 앵글과 섬 스케일을 깔끔하게 프레이밍.
/// </summary>
[ExecuteAlways]
public class HDungeonStagePreviewCarousel : MonoBehaviour
{
    private static HDungeonStagePreviewCarousel _instance;
    public static HDungeonStagePreviewCarousel Instance => _instance;

    public const int TotalPlayableStages = 5;
    public const int TotalCarouselSlots = 5; // 1~5: 실제 스테이지 (미완성 맵 제거)

    private Camera _previewCamera;
    public Camera PreviewCamera => _previewCamera;
    private RenderTexture _previewRT;
    private GameObject _worldRoot;
    public GameObject WorldRoot => _worldRoot;

    private Light _keyLight;
    private Light _fillLight;
    private Light _rimLight;
    private Light _torchLightL;
    private Light _torchLightR;

    private readonly List<StageDioramaSlot> _slots = new List<StageDioramaSlot>();
    private readonly List<Transform> _spinningObjects = new List<Transform>();

    private int _currentIndex = 1;
    public int CurrentIndex => _currentIndex;

    public Action<int> OnStageChanged;

    // 실제 던전 텍스처 기반 머티리얼 캐시
    private Material _matBrickBase;
    private Material _matBrickDark;
    private Material _matBrickLight;
    private Material _matObsidian;
    private Material _matLava;
    private Material _matGold;
    private Material _matBronze;
    private Material _matCyanPortal;
    private Material _matPurpleRoyal;
    private Material _matSlimePad;
    private Material _matConveyorPad;
    private Material _matSuperBouncePad;
    private Material _matIcePad;
    private Material _matWood;
    private Material _matYellowCrane;
    private Material _matDarkMetal;

    private class StageDioramaSlot
    {
        public int index; // 1 ~ 6
        public GameObject rootObj;
        public Vector3 baseLocalPos;
        public Quaternion baseLocalRot;
        public float idleFloatPhase;
    }

    public static HDungeonStagePreviewCarousel CreateOrGet()
    {
        if (_instance == null)
        {
            var existing = FindFirstObjectByType<HDungeonStagePreviewCarousel>();
            if (existing != null)
            {
                _instance = existing;
            }
            else
            {
                var go = new GameObject("HDungeonStagePreviewCarousel");
                _instance = go.AddComponent<HDungeonStagePreviewCarousel>();
            }
        }
        _instance.Initialize();
        return _instance;
    }

    private void Awake()
    {
        _instance = this;
        Initialize();
    }

    public void Initialize()
    {
        CreateMaterials();
        SetupWorldRootAndCamera();
        BuildStageDioramas();

        int unlocked = Mathf.Clamp(PlayerPrefs.GetInt("UnlockedStage", 1), 1, TotalPlayableStages);
        int selected = Mathf.Clamp(PlayerPrefs.GetInt("SelectedStage", unlocked), 1, TotalPlayableStages);
        SetIndexImmediate(selected);
    }

    private void CreateMaterials()
    {
        var litShader = Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Standard")
                        ?? Shader.Find("Mobile/Diffuse")
                        ?? Shader.Find("Unlit/Color");

        // 1. 실제 인게임 던전 벽돌 머티리얼 로드
        Material brickSrc = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
#if UNITY_EDITOR
        if (brickSrc == null)
        {
            brickSrc = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/M_DungeonBrickPlatform.mat");
        }
#endif
        if (brickSrc != null)
        {
            _matBrickBase = CreateTiledBrick(brickSrc, new Color(0.76f, 0.72f, 0.68f), 1.6f, 1.6f);
            _matBrickDark = CreateTiledBrick(brickSrc, new Color(0.38f, 0.35f, 0.34f), 2.0f, 1.2f);
            _matBrickLight = CreateTiledBrick(brickSrc, new Color(0.88f, 0.84f, 0.78f), 1.4f, 1.4f);
            _matObsidian = CreateTiledBrick(brickSrc, new Color(0.22f, 0.20f, 0.25f), 2.2f, 1.5f);
        }
        else
        {
            _matBrickBase = CreateColorMat(litShader, new Color(0.42f, 0.40f, 0.38f));
            _matBrickDark = CreateColorMat(litShader, new Color(0.24f, 0.22f, 0.22f));
            _matBrickLight = CreateColorMat(litShader, new Color(0.56f, 0.54f, 0.50f));
            _matObsidian = CreateColorMat(litShader, new Color(0.14f, 0.13f, 0.17f));
        }

        // 2. 실제 특성 발판 머티리얼 로드
        Material slimeSrc = Resources.Load<Material>("Materials/PassivePlatforms/M_Passive_Slime");
        _matSlimePad = slimeSrc != null
            ? new Material(slimeSrc)
            : CreateColorMat(litShader, new Color(0.25f, 0.90f, 0.45f), new Color(0.10f, 0.45f, 0.20f));

        Material convSrc = Resources.Load<Material>("Materials/PassivePlatforms/M_Passive_Goblin");
        _matConveyorPad = convSrc != null
            ? new Material(convSrc)
            : CreateColorMat(litShader, new Color(0.95f, 0.65f, 0.18f), new Color(0.45f, 0.25f, 0.05f));

        Material superSrc = Resources.Load<Material>("Materials/PassivePlatforms/M_Passive_KingSlime");
        _matSuperBouncePad = superSrc != null
            ? new Material(superSrc)
            : CreateColorMat(litShader, new Color(1.0f, 0.42f, 0.68f), new Color(0.55f, 0.15f, 0.35f));

        Material iceSrc = Resources.Load<Material>("Materials/PassivePlatforms/M_Passive_Ghost");
        _matIcePad = iceSrc != null
            ? new Material(iceSrc)
            : CreateColorMat(litShader, new Color(0.45f, 0.85f, 1.0f), new Color(0.18f, 0.42f, 0.65f));

        // 3. 금속 / 보석 / 포탈 / 용암 머티리얼 (과도한 네온 번짐 없이 고급스러운 질감 유지)
        _matLava = CreateColorMat(litShader, new Color(1.0f, 0.36f, 0.06f), emission: new Color(0.95f, 0.35f, 0.06f) * 1.3f);
        _matGold = CreateColorMat(litShader, new Color(0.92f, 0.74f, 0.28f), emission: new Color(0.24f, 0.17f, 0.04f));
        _matBronze = CreateColorMat(litShader, new Color(0.56f, 0.40f, 0.22f), emission: new Color(0.10f, 0.06f, 0.02f));
        _matCyanPortal = CreateColorMat(litShader, new Color(0.22f, 0.82f, 0.98f), emission: new Color(0.16f, 0.58f, 0.85f) * 1.2f);
        _matPurpleRoyal = CreateColorMat(litShader, new Color(0.50f, 0.16f, 0.65f), emission: new Color(0.20f, 0.06f, 0.32f));
        _matWood = Resources.Load<Material>("Materials/Mat_Mini6_WoodSign") ?? CreateColorMat(litShader, new Color(0.52f, 0.35f, 0.20f));
        _matYellowCrane = Resources.Load<Material>("Materials/Mat_Mini6_YellowCrane") ?? CreateColorMat(litShader, new Color(0.92f, 0.72f, 0.15f));
        _matDarkMetal = Resources.Load<Material>("Materials/Mat_Mini6_DarkMetal") ?? CreateColorMat(litShader, new Color(0.20f, 0.21f, 0.25f));
    }

    private Material CreateTiledBrick(Material src, Color tint, float tileX, float tileY)
    {
        var m = new Material(src);
        m.color = tint;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
        Vector2 scale = new Vector2(tileX, tileY);
        m.mainTextureScale = scale;
        if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", scale);
        if (m.HasProperty("_BumpMap")) m.SetTextureScale("_BumpMap", scale);
        return m;
    }

    private Material CreateColorMat(Shader s, Color color, Color? emission = null)
    {
        var m = new Material(s);
        m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
        }
        return m;
    }

    private void SetupWorldRootAndCamera()
    {
        var oldRoots = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var go in oldRoots)
        {
            if (go != null && go.name == "CarouselWorldRoot" && go.transform.parent != transform)
            {
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
        }

        if (_worldRoot == null)
        {
            var existing = transform.Find("CarouselWorldRoot");
            if (existing != null) _worldRoot = existing.gameObject;
            else
            {
                _worldRoot = new GameObject("CarouselWorldRoot");
                _worldRoot.transform.SetParent(transform, false);
                _worldRoot.transform.localPosition = new Vector3(0f, -600f, 0f);
            }
        }

        if (_previewCamera != null)
        {
            _previewCamera.targetTexture = null;
        }

        for (int i = _worldRoot.transform.childCount - 1; i >= 0; i--)
        {
            var child = _worldRoot.transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }

        // 1. 프리뷰 전용 카메라: 부유 섬이 상/하단 UI와 전혀 겹치지 않고 중앙 뷰포트에 깔끔히 들어오도록 프레이밍
        var camObj = new GameObject("CarouselPreviewCamera", typeof(Camera));
        camObj.transform.SetParent(_worldRoot.transform, false);
        camObj.transform.localPosition = new Vector3(0f, 2.38f, -4.85f);
        camObj.transform.localRotation = Quaternion.Euler(22.5f, 0f, 0f);

        _previewCamera = camObj.GetComponent<Camera>();
        _previewCamera.fieldOfView = 33f;
        _previewCamera.nearClipPlane = 0.1f;
        _previewCamera.farClipPlane = 100f;
        _previewCamera.clearFlags = CameraClearFlags.SolidColor;
        _previewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);

        if (_previewRT == null || !_previewRT.IsCreated())
        {
            _previewRT = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 2
            };
            _previewRT.Create();
        }
        _previewCamera.targetTexture = _previewRT;

        // 2. 조명 시스템: 그림자 아틀라스 부하 방지를 위해 모든 보조 조명은 LightShadows.None 사용
        var keyObj = new GameObject("KeyLight", typeof(Light));
        keyObj.transform.SetParent(_worldRoot.transform, false);
        keyObj.transform.localPosition = new Vector3(2.8f, 5.5f, -3.2f);
        keyObj.transform.localRotation = Quaternion.Euler(40f, -32f, 0f);
        _keyLight = keyObj.GetComponent<Light>();
        _keyLight.type = LightType.Directional;
        _keyLight.color = new Color(1.0f, 0.94f, 0.84f);
        _keyLight.intensity = 1.25f;
        _keyLight.shadows = LightShadows.None;

        var fillObj = new GameObject("FillLight", typeof(Light));
        fillObj.transform.SetParent(_worldRoot.transform, false);
        fillObj.transform.localPosition = new Vector3(-3.5f, 3.5f, -2.0f);
        fillObj.transform.localRotation = Quaternion.Euler(28f, 42f, 0f);
        _fillLight = fillObj.GetComponent<Light>();
        _fillLight.type = LightType.Directional;
        _fillLight.color = new Color(0.52f, 0.60f, 0.80f);
        _fillLight.intensity = 0.65f;
        _fillLight.shadows = LightShadows.None;

        var rimObj = new GameObject("RimLight", typeof(Light));
        rimObj.transform.SetParent(_worldRoot.transform, false);
        rimObj.transform.localPosition = new Vector3(0f, 3.2f, 3.8f);
        rimObj.transform.localRotation = Quaternion.Euler(-22f, 180f, 0f);
        _rimLight = rimObj.GetComponent<Light>();
        _rimLight.type = LightType.Directional;
        _rimLight.color = new Color(0.70f, 0.86f, 1.0f);
        _rimLight.intensity = 0.95f;
        _rimLight.shadows = LightShadows.None;

        var torchLObj = new GameObject("TorchPointLight_L", typeof(Light));
        torchLObj.transform.SetParent(_worldRoot.transform, false);
        torchLObj.transform.localPosition = new Vector3(-2.2f, 1.6f, -0.6f);
        _torchLightL = torchLObj.GetComponent<Light>();
        _torchLightL.type = LightType.Point;
        _torchLightL.color = new Color(1.0f, 0.58f, 0.18f);
        _torchLightL.range = 6.5f;
        _torchLightL.intensity = 1.8f;
        _torchLightL.shadows = LightShadows.None;

        var torchRObj = new GameObject("TorchPointLight_R", typeof(Light));
        torchRObj.transform.SetParent(_worldRoot.transform, false);
        torchRObj.transform.localPosition = new Vector3(2.2f, 1.6f, -0.6f);
        _torchLightR = torchRObj.GetComponent<Light>();
        _torchLightR.type = LightType.Point;
        _torchLightR.color = new Color(1.0f, 0.58f, 0.18f);
        _torchLightR.range = 6.5f;
        _torchLightR.intensity = 1.8f;
        _torchLightR.shadows = LightShadows.None;
    }

    public RenderTexture GetRenderTexture()
    {
        if (_previewRT == null || !_previewRT.IsCreated())
        {
            _previewRT = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 2
            };
            _previewRT.Create();
            if (_previewCamera != null) _previewCamera.targetTexture = _previewRT;
        }
        return _previewRT;
    }

    private void BuildStageDioramas()
    {
        _slots.Clear();
        _spinningObjects.Clear();

        for (int i = 1; i <= TotalCarouselSlots; i++)
        {
            var slotRoot = new GameObject($"StageDioramaSlot_{i}");
            slotRoot.transform.SetParent(_worldRoot.transform, false);

            switch (i)
            {
                case 1: BuildStage1Diorama(slotRoot.transform); break;
                case 2: BuildStage2Diorama(slotRoot.transform); break;
                case 3: BuildStage3Diorama(slotRoot.transform); break;
                case 4: BuildStage4Diorama(slotRoot.transform); break;
                case 5: BuildStage5Diorama(slotRoot.transform); break;
            }

            var slot = new StageDioramaSlot
            {
                index = i,
                rootObj = slotRoot,
                baseLocalPos = Vector3.zero,
                baseLocalRot = Quaternion.identity,
                idleFloatPhase = i * 1.15f
            };
            _slots.Add(slot);
        }
    }

    /// <summary>
    /// 실제 게임의 골 지점(골드 베이스 + 시안 룬 플레이트 + 회전하는 황금 링 + 빛기둥)을 정교하게 미니어처화한 골 스테이션
    /// </summary>
    private GameObject CreateGoalPad(Transform parent, Vector3 localPos)
    {
        var goalRoot = new GameObject("GoalStation");
        goalRoot.transform.SetParent(parent, false);
        goalRoot.transform.localPosition = localPos;

        // 1) 원형 골드/룬 베이스
        CreateCylinder("GoalBaseRim", goalRoot.transform, Vector3.zero, new Vector3(0.50f, 0.04f, 0.50f), _matGold);
        CreateCylinder("GoalRunePlate", goalRoot.transform, new Vector3(0f, 0.025f, 0f), new Vector3(0.42f, 0.02f, 0.42f), _matCyanPortal);

        // 2) 회전하는 황금 링
        var ring = CreateCylinder("GoalRing", goalRoot.transform, new Vector3(0f, 0.18f, 0f), new Vector3(0.34f, 0.022f, 0.34f), _matGold);
        _spinningObjects.Add(ring.transform);

        // 3) 수직 탈출 빛기둥 (골 비콘 - 상단 네비게이션과 전혀 겹치지 않는 미니어처 높이)
        CreateCylinder("GoalBeacon", goalRoot.transform, new Vector3(0f, 0.15f, 0f), new Vector3(0.08f, 0.11f, 0.08f), _matCyanPortal);

        return goalRoot;
    }

    /// <summary>
    /// 실제 인게임 순찰 몬스터(HPatrolMob)의 3D 비주얼(투구, 뿔, 발, 눈)을 정교하게 디오라마에 배치
    /// </summary>
    private GameObject CreateDioramaMob(Transform parent, Vector3 localPos, Vector3 localScale, Quaternion? rot = null, Color? bodyColor = null)
    {
        var prefab = Resources.Load<GameObject>("Prefabs/DungeonDiorama/PF_Mob_Patrol");
        if (prefab != null)
        {
            var go = Instantiate(prefab, parent);
            go.name = "DioramaMob";
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;

            var mob = go.GetComponent<HPatrolMob>();
            if (mob != null)
            {
                if (bodyColor.HasValue) mob.bodyColor = bodyColor.Value;
                var buildMethod = typeof(HPatrolMob).GetMethod("BuildMonsterVisual", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (buildMethod != null) buildMethod.Invoke(mob, null);
                mob.enabled = false;
            }

            var cols = go.GetComponentsInChildren<Collider>(true);
            foreach (var c in cols)
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
            return go;
        }
        return null;
    }

    private GameObject InstantiateDungeonPrefab(string path, Transform parent, Vector3 localPos, Vector3 localScale, Quaternion? localRot = null)
    {
        var prefab = Resources.Load<GameObject>(path);
        if (prefab != null)
        {
            var go = Instantiate(prefab, parent);
            go.name = System.IO.Path.GetFileNameWithoutExtension(path);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (localRot.HasValue) go.transform.localRotation = localRot.Value;

            var cols = go.GetComponentsInChildren<Collider>(true);
            foreach (var c in cols)
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }

            // 프리팹 내장 Point Light의 그림자를 비활성화하여 URP Shadow Atlas 경고 방지
            var lights = go.GetComponentsInChildren<Light>(true);
            foreach (var l in lights)
            {
                if (l != null)
                {
                    l.shadows = LightShadows.None;
                    l.intensity = Mathf.Min(l.intensity, 1.5f);
                }
            }
            return go;
        }
        return null;
    }

    /// <summary>
    /// 고품질 던전 석조 타일과 브론즈/골드 몰딩, 하단 다단 부유 암석으로 이루어진 깔끔한 부유 섬 받침대
    /// </summary>
    private void CreateFloatingIslandBase(Transform parent, Material rockMat = null, Material trimMat = null)
    {
        var baseRoot = new GameObject("IslandBase");
        baseRoot.transform.SetParent(parent, false);

        // 1) 상단 던전 석조 타일 덱
        var floor = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Floor_Flat", baseRoot.transform, Vector3.zero, new Vector3(0.38f, 0.38f, 0.38f));
        if (floor == null)
        {
            CreateBox("Deck", baseRoot.transform, Vector3.zero, new Vector3(1.82f, 0.14f, 1.82f), _matBrickBase);
        }

        // 2) 외곽 석조 성벽 몰딩 & 골드/브론즈 트림
        if (trimMat == null) trimMat = _matBronze;
        CreateBox("StoneRim_N", baseRoot.transform, new Vector3(0f, 0.02f, 0.91f), new Vector3(1.90f, 0.15f, 0.09f), _matBrickDark);
        CreateBox("StoneRim_S", baseRoot.transform, new Vector3(0f, 0.02f, -0.91f), new Vector3(1.90f, 0.15f, 0.09f), _matBrickDark);
        CreateBox("StoneRim_E", baseRoot.transform, new Vector3(0.91f, 0.02f, 0f), new Vector3(0.09f, 0.15f, 1.90f), _matBrickDark);
        CreateBox("StoneRim_W", baseRoot.transform, new Vector3(-0.91f, 0.02f, 0f), new Vector3(0.09f, 0.15f, 1.90f), _matBrickDark);

        CreateBox("GoldTrim_N", baseRoot.transform, new Vector3(0f, 0.08f, 0.93f), new Vector3(1.92f, 0.04f, 0.04f), trimMat);
        CreateBox("GoldTrim_S", baseRoot.transform, new Vector3(0f, 0.08f, -0.93f), new Vector3(1.92f, 0.04f, 0.04f), trimMat);
        CreateBox("GoldTrim_E", baseRoot.transform, new Vector3(0.93f, 0.08f, 0f), new Vector3(0.04f, 0.04f, 1.92f), trimMat);
        CreateBox("GoldTrim_W", baseRoot.transform, new Vector3(-0.93f, 0.08f, 0f), new Vector3(0.04f, 0.04f, 1.92f), trimMat);

        // 4개 모서리 장식 기둥 캡 (Corner Bastions)
        Vector3[] corners =
        {
            new Vector3(-0.91f, 0.04f, -0.91f),
            new Vector3(0.91f, 0.04f, -0.91f),
            new Vector3(-0.91f, 0.04f, 0.91f),
            new Vector3(0.91f, 0.04f, 0.91f)
        };
        foreach (var cPos in corners)
        {
            CreateBox("CornerBastion", baseRoot.transform, cPos, new Vector3(0.16f, 0.22f, 0.16f), _matBrickBase);
            CreateBox("CornerCap", baseRoot.transform, cPos + new Vector3(0f, 0.12f, 0f), new Vector3(0.18f, 0.035f, 0.18f), trimMat);
        }

        // 3) 하단 다단 부유 성채 암석층 (텍스처가 적용된 던전 벽돌 암석)
        if (rockMat == null) rockMat = _matObsidian;
        CreateBox("UnderTier1", baseRoot.transform, new Vector3(0f, -0.13f, 0f), new Vector3(1.66f, 0.20f, 1.66f), _matBrickDark);
        CreateBox("UnderTier2", baseRoot.transform, new Vector3(0f, -0.29f, 0f), new Vector3(1.24f, 0.18f, 1.24f), rockMat);
        CreateBox("UnderTier3", baseRoot.transform, new Vector3(0f, -0.43f, 0f), new Vector3(0.76f, 0.16f, 0.76f), rockMat);
        CreateBox("UnderSpike", baseRoot.transform, new Vector3(0f, -0.55f, 0f), new Vector3(0.34f, 0.14f, 0.34f), trimMat);
    }

    // =========================================================================
    // 1층: 잊혀진 회랑 (고대 유적 관문 & 슬라임 도약 발판 & 가시 함정 & 골 제단)
    // =========================================================================
    private void BuildStage1Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matBronze);

        // 후방 좌측 고대 석조 아치 관문 & 횃불
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_DoorStand", parent, new Vector3(-0.44f, 0.04f, 0.46f), new Vector3(0.19f, 0.19f, 0.19f));
        CreateBox("PortalGlow", parent, new Vector3(-0.44f, 0.42f, 0.46f), new Vector3(0.28f, 0.62f, 0.03f), _matCyanPortal);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(-0.68f, 0.26f, 0.42f), new Vector3(0.32f, 0.32f, 0.32f));

        // 전방 좌측 시작 석재 발판
        CreateBox("StartPad", parent, new Vector3(-0.48f, 0.13f, -0.38f), new Vector3(0.48f, 0.12f, 0.46f), _matBrickLight);

        // 중앙 실제 슬라임 도약 발판 (M_Passive_Slime)
        CreateBox("SlimeJumpPad", parent, new Vector3(-0.02f, 0.24f, -0.04f), new Vector3(0.46f, 0.12f, 0.46f), _matSlimePad);
        CreateBox("SlimePadTrim", parent, new Vector3(-0.02f, 0.16f, -0.04f), new Vector3(0.50f, 0.06f, 0.50f), _matBrickBase);

        // 우측 전방 실제 가시 함정
        CreateBox("SpikeStep", parent, new Vector3(0.48f, 0.08f, -0.25f), new Vector3(0.44f, 0.08f, 0.44f), _matBrickDark);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Hazard_Spike", parent, new Vector3(0.48f, 0.12f, -0.25f), new Vector3(0.22f, 0.22f, 0.22f));

        // 우측 후방 고단차 골 제단 & 실제 골 플랫폼 (회전 골드 링 & 탈출 빔)
        CreateBox("GoalAltarPad", parent, new Vector3(0.46f, 0.38f, 0.38f), new Vector3(0.54f, 0.20f, 0.54f), _matBrickLight);
        CreateBox("GoalAltarStep", parent, new Vector3(0.46f, 0.50f, 0.38f), new Vector3(0.46f, 0.04f, 0.46f), _matBrickDark);
        CreateGoalPad(parent, new Vector3(0.46f, 0.54f, 0.38f));

        // 장식 오크통
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_C", parent, new Vector3(-0.10f, 0.05f, -0.52f), new Vector3(0.32f, 0.32f, 0.32f));
    }

    // =========================================================================
    // 2층: 룬의 디딤돌 (타오르는 용암 해자 & 가속 발판 & 움직이는 발판 & 순찰 몬스터 & 골 지점)
    // =========================================================================
    private void BuildStage2Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matGold);

        // 중앙 타오르는 용암 해자 (실제 인게임 용암)
        CreateBox("LavaMoatRim", parent, new Vector3(0f, 0.08f, 0f), new Vector3(1.56f, 0.04f, 1.56f), _matObsidian);
        CreateBox("LavaMoat", parent, new Vector3(0f, 0.098f, 0f), new Vector3(1.46f, 0.03f, 1.46f), _matLava);

        // 시작 석재 발판
        CreateBox("LavaStepStart", parent, new Vector3(-0.48f, 0.18f, -0.40f), new Vector3(0.46f, 0.16f, 0.46f), _matBrickBase);

        // 가속 컨베이어 발판 (M_Passive_Goblin)
        CreateBox("ConveyorStep", parent, new Vector3(-0.25f, 0.28f, 0.08f), new Vector3(0.44f, 0.12f, 0.44f), _matConveyorPad);
        CreateBox("ConveyorRim", parent, new Vector3(-0.25f, 0.20f, 0.08f), new Vector3(0.48f, 0.06f, 0.48f), _matBronze);

        // 움직이는 발판 (레일 가이드 & 브론즈 트림 발판)
        CreateBox("MovingRail", parent, new Vector3(0.18f, 0.16f, -0.12f), new Vector3(0.65f, 0.03f, 0.06f), _matBronze);
        CreateBox("MovingStep", parent, new Vector3(0.18f, 0.24f, -0.12f), new Vector3(0.44f, 0.11f, 0.42f), _matBrickLight);

        // 실제 인게임 순찰 가디언 몬스터 (카메라를 향하도록 배치)
        CreateDioramaMob(parent, new Vector3(0.20f, 0.29f, -0.12f), new Vector3(0.36f, 0.36f, 0.36f), Quaternion.Euler(0f, 150f, 0f));

        // 화염 함정 발판
        CreateBox("FireHazardPad", parent, new Vector3(-0.46f, 0.20f, 0.42f), new Vector3(0.40f, 0.12f, 0.40f), _matBrickDark);
        CreateBox("FireHazardCore", parent, new Vector3(-0.46f, 0.26f, 0.42f), new Vector3(0.30f, 0.02f, 0.30f), _matLava);

        // 상단 골 제단 & 실제 골 플랫폼
        CreateBox("LavaGoalStep", parent, new Vector3(0.42f, 0.44f, 0.38f), new Vector3(0.50f, 0.20f, 0.50f), _matBrickLight);
        CreateGoalPad(parent, new Vector3(0.42f, 0.56f, 0.38f));

        // 석조 기둥 & 횃불
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(0.68f, 0.04f, -0.42f), new Vector3(0.16f, 0.18f, 0.16f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(0.68f, 0.36f, -0.42f), new Vector3(0.30f, 0.30f, 0.30f));
    }

    // =========================================================================
    // 3층: 중력의 균열 (가라앉는 발판 & 회전 톱날 함정 & 빙판/슬로우 & 가시 함정 & 골 제단)
    // =========================================================================
    private void BuildStage3Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matCyanPortal);

        // 철제 그레이트 바닥
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Sewer_Square", parent, new Vector3(0f, 0.04f, 0f), new Vector3(0.35f, 0.35f, 0.35f));

        // 시작 발판
        CreateBox("StepStart", parent, new Vector3(-0.48f, 0.15f, -0.40f), new Vector3(0.44f, 0.14f, 0.44f), _matBrickLight);

        // 가라앉는 발판 (PF_SinkingBlock 스타일 균열 석재)
        CreateBox("SinkingBlockPad", parent, new Vector3(-0.30f, 0.26f, 0.05f), new Vector3(0.42f, 0.12f, 0.42f), _matBrickDark);
        CreateBox("SinkingRuneTrim", parent, new Vector3(-0.30f, 0.20f, 0.05f), new Vector3(0.46f, 0.04f, 0.46f), _matCyanPortal);

        // 중앙 기계 트랩 트랙 & 실제 회전 톱날 (3D 회전 애니메이션 동작)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Traphome_Mid", parent, new Vector3(-0.02f, 0.06f, -0.16f), new Vector3(0.34f, 0.34f, 0.34f));
        var blade = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Sawblade", parent, new Vector3(-0.02f, 0.27f, -0.16f), new Vector3(0.36f, 0.36f, 0.36f), Quaternion.Euler(0f, 0f, 45f));
        if (blade != null) _spinningObjects.Add(blade.transform);

        // 미끄러운 빙판 발판 (M_Passive_Ghost)
        CreateBox("IcePad", parent, new Vector3(0.05f, 0.34f, 0.28f), new Vector3(0.44f, 0.12f, 0.44f), _matIcePad);

        // 전방 우측 가시 함정
        CreateBox("SpikeStep3", parent, new Vector3(0.48f, 0.08f, -0.32f), new Vector3(0.42f, 0.08f, 0.42f), _matBrickDark);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Hazard_Spike", parent, new Vector3(0.48f, 0.12f, -0.32f), new Vector3(0.22f, 0.22f, 0.22f));

        // 상공 첨탑 제단 & 실제 골 플랫폼
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(0.42f, 0.04f, 0.38f), new Vector3(0.18f, 0.18f, 0.18f));
        CreateBox("SpireTopPad", parent, new Vector3(0.42f, 0.50f, 0.38f), new Vector3(0.50f, 0.12f, 0.50f), _matBrickLight);
        CreateGoalPad(parent, new Vector3(0.42f, 0.58f, 0.38f));
    }

    // =========================================================================
    // 4층: 마왕의 결투장 (중앙 아레나 & 슈퍼 바운스 & 정예 몬스터 & 화염 함정 & 골 제단)
    // =========================================================================
    private void BuildStage4Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matGold);

        // 결투장 후방 석조 기둥 & 횃불
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(-0.58f, 0.04f, 0.38f), new Vector3(0.17f, 0.21f, 0.17f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(0.58f, 0.04f, -0.32f), new Vector3(0.17f, 0.21f, 0.17f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(-0.58f, 0.42f, 0.26f), new Vector3(0.32f, 0.32f, 0.32f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(0.58f, 0.42f, -0.44f), new Vector3(0.32f, 0.32f, 0.32f));

        // 시작 발판
        CreateBox("ArenaStartPad", parent, new Vector3(-0.44f, 0.15f, -0.42f), new Vector3(0.46f, 0.14f, 0.46f), _matBrickBase);

        // 중앙 결투장 아레나 광장
        CreateBox("ArenaPlaza", parent, new Vector3(0.04f, 0.20f, 0.02f), new Vector3(0.72f, 0.12f, 0.72f), _matBrickDark);
        CreateBox("ArenaGoldTrim", parent, new Vector3(0.04f, 0.26f, 0.02f), new Vector3(0.74f, 0.02f, 0.74f), _matGold);

        // 아레나 중앙 정예 가디언 몬스터 (카메라를 향하도록 배치)
        CreateDioramaMob(parent, new Vector3(0.04f, 0.28f, 0.05f), new Vector3(0.40f, 0.40f, 0.40f), Quaternion.Euler(0f, 160f, 0f), new Color(0.92f, 0.16f, 0.22f));

        // 중앙 전방 슈퍼 바운스 발판 (M_Passive_KingSlime)
        CreateBox("SuperBouncePad", parent, new Vector3(-0.25f, 0.30f, -0.25f), new Vector3(0.44f, 0.12f, 0.44f), _matSuperBouncePad);
        CreateBox("SuperBounceTrim", parent, new Vector3(-0.25f, 0.22f, -0.25f), new Vector3(0.48f, 0.06f, 0.48f), _matBronze);

        // 화염 함정 발판
        CreateBox("ArenaFirePad", parent, new Vector3(-0.42f, 0.18f, 0.22f), new Vector3(0.40f, 0.12f, 0.40f), _matBrickDark);
        CreateBox("ArenaFireCore", parent, new Vector3(-0.42f, 0.24f, 0.22f), new Vector3(0.30f, 0.02f, 0.30f), _matLava);

        // 가시 함정
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Hazard_Spike", parent, new Vector3(0.48f, 0.05f, -0.42f), new Vector3(0.22f, 0.22f, 0.22f));

        // 결투장 정상 골 제단 & 실제 골 플랫폼
        CreateBox("ArenaGoalPedestal", parent, new Vector3(0.44f, 0.46f, 0.40f), new Vector3(0.50f, 0.22f, 0.50f), _matBrickLight);
        CreateGoalPad(parent, new Vector3(0.44f, 0.58f, 0.40f));
    }

    // =========================================================================
    // 5층: 마왕의 옥좌 (최종장 - 로열 카펫 & 옥좌 단상 & 친위대 몬스터 & 황금 탈출 포탈)
    // =========================================================================
    private void BuildStage5Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matGold);

        // 마왕성 로열 퍼플/골드 카펫 로드
        CreateBox("RoyalCarpetGoldTrim", parent, new Vector3(0f, 0.06f, -0.12f), new Vector3(0.56f, 0.02f, 1.34f), _matGold);
        CreateBox("RoyalCarpet", parent, new Vector3(0f, 0.07f, -0.12f), new Vector3(0.46f, 0.025f, 1.30f), _matPurpleRoyal);

        // 좌우 대칭 마왕성 고딕 기둥 4개 & 횃불
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(-0.58f, 0.04f, -0.32f), new Vector3(0.17f, 0.20f, 0.17f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(0.58f, 0.04f, -0.32f), new Vector3(0.17f, 0.20f, 0.17f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(-0.58f, 0.04f, 0.38f), new Vector3(0.19f, 0.23f, 0.19f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(0.58f, 0.04f, 0.38f), new Vector3(0.19f, 0.23f, 0.19f));

        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(-0.58f, 0.42f, 0.26f), new Vector3(0.32f, 0.32f, 0.32f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(0.58f, 0.42f, 0.26f), new Vector3(0.32f, 0.32f, 0.32f));

        // 마왕의 옥좌 계단 단상 & 옥좌
        CreateBox("ThroneStep1", parent, new Vector3(0f, 0.13f, 0.22f), new Vector3(0.72f, 0.11f, 0.54f), _matBrickDark);
        CreateBox("ThroneStep2", parent, new Vector3(0f, 0.22f, 0.26f), new Vector3(0.54f, 0.11f, 0.42f), _matObsidian);
        CreateBox("ThroneBack", parent, new Vector3(0f, 0.50f, 0.38f), new Vector3(0.38f, 0.46f, 0.10f), _matObsidian);
        CreateBox("ThroneGoldCrest", parent, new Vector3(0f, 0.74f, 0.38f), new Vector3(0.26f, 0.10f, 0.12f), _matGold);

        // 옥좌 우측 수호 마왕 친위대 몬스터 (카메라를 향하도록 배치)
        CreateDioramaMob(parent, new Vector3(0.36f, 0.28f, 0.18f), new Vector3(0.38f, 0.38f, 0.38f), Quaternion.Euler(0f, 140f, 0f), new Color(0.85f, 0.12f, 0.18f));

        // 좌측 화염 함정 & 전방 빙판 함정
        CreateBox("ThroneFirePad", parent, new Vector3(-0.38f, 0.18f, 0.15f), new Vector3(0.36f, 0.10f, 0.36f), _matBrickDark);
        CreateBox("ThroneFireCore", parent, new Vector3(-0.38f, 0.23f, 0.15f), new Vector3(0.26f, 0.02f, 0.26f), _matLava);

        // 옥좌 너머 황금빛 최종 탈출 포탈 (이중 골드 링 & 탈출 빔)
        CreateCylinder("EscapePortalBase", parent, new Vector3(0f, 0.08f, 0.58f), new Vector3(0.56f, 0.035f, 0.56f), _matGold);
        CreateCylinder("EscapeBeam", parent, new Vector3(0f, 0.22f, 0.58f), new Vector3(0.10f, 0.14f, 0.10f), _matCyanPortal);
        var ring1 = CreateCylinder("EscapeRing1", parent, new Vector3(0f, 0.18f, 0.58f), new Vector3(0.36f, 0.02f, 0.36f), _matGold);
        var ring2 = CreateCylinder("EscapeRing2", parent, new Vector3(0f, 0.28f, 0.58f), new Vector3(0.26f, 0.02f, 0.26f), _matGold);
        _spinningObjects.Add(ring1.transform);
        _spinningObjects.Add(ring2.transform);
    }

    private GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        var col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private GameObject CreateCylinder(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        var col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private GameObject CreateSphere(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        var col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    public void NextStage()
    {
        if (_currentIndex < TotalCarouselSlots)
        {
            SetIndex(_currentIndex + 1);
        }
        else
        {
            BounceCurrentSlot(true);
        }
    }

    public void PrevStage()
    {
        if (_currentIndex > 1)
        {
            SetIndex(_currentIndex - 1);
        }
        else
        {
            BounceCurrentSlot(false);
        }
    }

    public void SetIndex(int targetIndex)
    {
        targetIndex = Mathf.Clamp(targetIndex, 1, TotalCarouselSlots);
        if (_currentIndex == targetIndex) return;

        _currentIndex = targetIndex;
        AnimateSlotsToPositions();

        HSoundMng.PlayButtonClick();
        OnStageChanged?.Invoke(_currentIndex);
    }

    public void SetIndexImmediate(int targetIndex)
    {
        _currentIndex = Mathf.Clamp(targetIndex, 1, TotalCarouselSlots);
        UpdateSlotTransformsImmediate();
        if (OnStageChanged != null)
        {
            var invocationList = OnStageChanged.GetInvocationList();
            foreach (var del in invocationList)
            {
                try
                {
                    ((Action<int>)del)(_currentIndex);
                }
                catch (MissingReferenceException)
                {
                    OnStageChanged -= (Action<int>)del;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Carousel] Listener error: {e.Message}");
                }
            }
        }
    }

    private void AnimateSlotsToPositions()
    {
        float spacing = 3.65f;
        float centerYOffset = 0.28f;

        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            int diff = slot.index - _currentIndex;

            bool isVisible = Mathf.Abs(diff) <= 2;
            slot.rootObj.SetActive(isVisible);

            if (isVisible)
            {
                Vector3 targetPos = new Vector3(
                    diff * spacing,
                    diff == 0 ? centerYOffset : centerYOffset + 0.28f,
                    diff == 0 ? 0f : 1.75f);
                Vector3 targetScale = (diff == 0)
                    ? Vector3.one * 0.88f
                    : (Mathf.Abs(diff) == 1 ? Vector3.one * 0.52f : Vector3.one * 0.34f);
                Quaternion targetRot = Quaternion.Euler(0f, -diff * 20f, 0f);

                slot.rootObj.transform.DOKill();
                slot.rootObj.transform.DOLocalMove(targetPos, 0.42f).SetEase(Ease.OutCubic);
                slot.rootObj.transform.DOScale(targetScale, 0.42f).SetEase(Ease.OutCubic);
                slot.rootObj.transform.DOLocalRotateQuaternion(targetRot, 0.42f).SetEase(Ease.OutCubic);

                slot.baseLocalPos = targetPos;
                slot.baseLocalRot = targetRot;
            }
        }
    }

    private void UpdateSlotTransformsImmediate()
    {
        float spacing = 3.65f;
        float centerYOffset = 0.28f;

        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            int diff = slot.index - _currentIndex;

            bool isVisible = Mathf.Abs(diff) <= 2;
            slot.rootObj.SetActive(isVisible);

            if (isVisible)
            {
                Vector3 targetPos = new Vector3(
                    diff * spacing,
                    diff == 0 ? centerYOffset : centerYOffset + 0.28f,
                    diff == 0 ? 0f : 1.75f);
                Vector3 targetScale = (diff == 0)
                    ? Vector3.one * 0.88f
                    : (Mathf.Abs(diff) == 1 ? Vector3.one * 0.52f : Vector3.one * 0.34f);
                Quaternion targetRot = Quaternion.Euler(0f, -diff * 20f, 0f);

                slot.rootObj.transform.localPosition = targetPos;
                slot.rootObj.transform.localScale = targetScale;
                slot.rootObj.transform.localRotation = targetRot;

                slot.baseLocalPos = targetPos;
                slot.baseLocalRot = targetRot;
            }
        }
    }

    private void BounceCurrentSlot(bool isRight)
    {
        var slot = _slots.Find(s => s.index == _currentIndex);
        if (slot != null && slot.rootObj != null)
        {
            float offset = isRight ? 0.35f : -0.35f;
            slot.rootObj.transform.DOPunchPosition(new Vector3(offset, 0f, 0f), 0.28f, 8, 0.5f);
        }
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        float t = Time.time;
        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            if (slot.rootObj == null || !slot.rootObj.activeSelf) continue;

            float bob = Mathf.Sin(t * 1.6f + slot.idleFloatPhase) * 0.045f;
            var pos = slot.baseLocalPos;
            pos.y += bob;
            slot.rootObj.transform.localPosition = pos;

            if (slot.index == _currentIndex)
            {
                float yaw = Mathf.Sin(t * 0.65f) * 3.2f;
                slot.rootObj.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
            else
            {
                slot.rootObj.transform.localRotation = slot.baseLocalRot;
            }
        }

        // 크리스탈 및 회전 톱날 애니메이션
        float dt = Time.deltaTime;
        for (int i = 0; i < _spinningObjects.Count; i++)
        {
            var tr = _spinningObjects[i];
            if (tr != null && tr.gameObject.activeInHierarchy)
            {
                tr.Rotate(0f, 48f * dt, 0f, Space.World);
            }
        }
    }

    public void SetVisible(bool visible)
    {
        if (_worldRoot != null)
        {
            _worldRoot.SetActive(visible);
        }
        if (_previewCamera != null)
        {
            _previewCamera.enabled = visible;
        }
    }

    private void OnDestroy()
    {
        if (_previewCamera != null)
        {
            _previewCamera.targetTexture = null;
        }
        if (_previewRT != null)
        {
            if (RenderTexture.active == _previewRT)
            {
                RenderTexture.active = null;
            }
            _previewRT.Release();
            DestroyImmediate(_previewRT);
            _previewRT = null;
        }
        if (_worldRoot != null)
        {
            if (Application.isPlaying) Destroy(_worldRoot);
            else DestroyImmediate(_worldRoot);
        }
    }
}
