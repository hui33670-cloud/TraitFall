using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// 스테이지 선택 화면에서 각 스테이지의 콘셉트를 압축한 고품질 3D 미니어처 부유 섬(Diorama)을 렌더링하고
/// 좌우 스왑(Carousel)을 관리하는 시스템.
/// - 크기를 컴팩트하고 균형 잡힌 부유 섬(Floating Pedestal Island)으로 새로 제작
/// - 깊이감 있는 다크 판타지 던전 분위기: 3점 스튜디오 조명 + 황금빛 룬 오라 링 + 다크 심연 배경
/// - 슬롯 1~5: 각 층별 상징 기믹을 담은 미니어처 (유적 관문/용암 룬/천공 첨탑/기계 미궁/마왕성 탈출구)
/// - 슬롯 6: '신규 모험: 제작 예정..' (안전 크레인/렌치 안내판/바리케이드)
/// </summary>
[ExecuteAlways]
public class HDungeonStagePreviewCarousel : MonoBehaviour
{
    private static HDungeonStagePreviewCarousel _instance;
    public static HDungeonStagePreviewCarousel Instance => _instance;

    public const int TotalPlayableStages = 5;
    public const int TotalCarouselSlots = 6; // 1~5: 실제 스테이지, 6: 제작 예정...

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

    private int _currentIndex = 1;
    public int CurrentIndex => _currentIndex;

    public Action<int> OnStageChanged;

    // 공용 머티리얼 캐시 (URP/Standard 호환, 핑크 셰이더 방지)
    private Material _matStone;
    private Material _matStoneLight;
    private Material _matObsidian;
    private Material _matLava;
    private Material _matGold;
    private Material _matBronze;
    private Material _matCyanPortal;
    private Material _matPurple;
    private Material _matWood;
    private Material _matYellowCrane;
    private Material _matMoss;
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
        OnStageChanged = null;
        CreateMaterials();
        SetupWorldRootAndCamera();
        BuildStageDioramas();

        int unlocked = Mathf.Clamp(PlayerPrefs.GetInt("UnlockedStage", 1), 1, TotalPlayableStages);
        int selected = Mathf.Clamp(PlayerPrefs.GetInt("SelectedStage", unlocked), 1, TotalPlayableStages);
        SetIndexImmediate(selected);
    }

    private void CreateMaterials()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Mobile/Diffuse");
        if (shader == null) shader = Shader.Find("Unlit/Color");

        _matStone = CreateColorMat(shader, new Color(0.38f, 0.40f, 0.45f));
        _matStoneLight = CreateColorMat(shader, new Color(0.58f, 0.60f, 0.65f));
        _matObsidian = CreateColorMat(shader, new Color(0.12f, 0.11f, 0.15f));
        _matLava = CreateColorMat(shader, new Color(1.0f, 0.38f, 0.05f), emission: new Color(1.0f, 0.50f, 0.10f) * 1.6f);
        _matGold = CreateColorMat(shader, new Color(1.0f, 0.84f, 0.28f), emission: new Color(0.65f, 0.48f, 0.12f));
        _matBronze = CreateColorMat(shader, new Color(0.55f, 0.40f, 0.22f));
        _matCyanPortal = CreateColorMat(shader, new Color(0.20f, 0.85f, 1.0f), emission: new Color(0.25f, 0.75f, 1.0f) * 1.8f);
        _matPurple = CreateColorMat(shader, new Color(0.44f, 0.16f, 0.62f), emission: new Color(0.30f, 0.10f, 0.45f));
        _matWood = CreateColorMat(shader, new Color(0.56f, 0.38f, 0.22f));
        _matYellowCrane = CreateColorMat(shader, new Color(0.96f, 0.76f, 0.12f));
        _matMoss = CreateColorMat(shader, new Color(0.28f, 0.52f, 0.25f));
        _matDarkMetal = CreateColorMat(shader, new Color(0.18f, 0.18f, 0.22f));

        var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        _matAura = new Material(unlitShader);
        _matAura.color = new Color(1.0f, 0.82f, 0.25f, 0.65f);
    }

    private Material _matAura;

    private Material CreateColorMat(Shader s, Color color, Color? emission = null)
    {
        var m = new Material(s);
        m.color = color;
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
        }
        return m;
    }

    private void SetupWorldRootAndCamera()
    {
        // 씬 내 잔존하는 고아 CarouselWorldRoot 전수 정리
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

        // 기존 자식 정리
        for (int i = _worldRoot.transform.childCount - 1; i >= 0; i--)
        {
            var child = _worldRoot.transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }

        // 1. 프리뷰 전용 카메라 (미니어처가 가장 균형있고 또렷하게 보이는 쿼터뷰)
        var camObj = new GameObject("CarouselPreviewCamera", typeof(Camera));
        camObj.transform.SetParent(_worldRoot.transform, false);
        camObj.transform.localPosition = new Vector3(0f, 2.20f, -4.0f);
        camObj.transform.localRotation = Quaternion.Euler(21f, 0f, 0f);

        _previewCamera = camObj.GetComponent<Camera>();
        _previewCamera.fieldOfView = 36f;
        _previewCamera.nearClipPlane = 0.1f;
        _previewCamera.farClipPlane = 100f;
        _previewCamera.clearFlags = CameraClearFlags.SolidColor;
        _previewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f); // UI 배경(bg_dungeon_stages)과 투명 블렌딩

        if (_previewRT == null)
        {
            _previewRT = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            _previewRT.Create();
        }
        _previewCamera.targetTexture = _previewRT;

        // 2. 조명 시스템: 미니어처 디오라마를 돋보이게 하는 3점 스튜디오 + 횃불 라이팅
        // 2-1) 주광 (Warm Key Light)
        var keyObj = new GameObject("KeyLight", typeof(Light));
        keyObj.transform.SetParent(_worldRoot.transform, false);
        keyObj.transform.localPosition = new Vector3(2.5f, 5.0f, -3.0f);
        keyObj.transform.localRotation = Quaternion.Euler(38f, -30f, 0f);
        _keyLight = keyObj.GetComponent<Light>();
        _keyLight.type = LightType.Directional;
        _keyLight.color = new Color(1.0f, 0.94f, 0.85f);
        _keyLight.intensity = 1.2f;

        // 2-2) 보조광 (Cool Fill Light - 음영부 디테일 살림)
        var fillObj = new GameObject("FillLight", typeof(Light));
        fillObj.transform.SetParent(_worldRoot.transform, false);
        fillObj.transform.localPosition = new Vector3(-3.5f, 3.5f, -2.0f);
        fillObj.transform.localRotation = Quaternion.Euler(25f, 45f, 0f);
        _fillLight = fillObj.GetComponent<Light>();
        _fillLight.type = LightType.Directional;
        _fillLight.color = new Color(0.45f, 0.50f, 0.70f);
        _fillLight.intensity = 0.6f;

        // 2-3) 림라이트 (Mystic Rim Light - 외곽선 실루엣 강조)
        var rimObj = new GameObject("RimLight", typeof(Light));
        rimObj.transform.SetParent(_worldRoot.transform, false);
        rimObj.transform.localPosition = new Vector3(0f, 3.0f, 3.5f);
        rimObj.transform.localRotation = Quaternion.Euler(-20f, 180f, 0f);
        _rimLight = rimObj.GetComponent<Light>();
        _rimLight.type = LightType.Directional;
        _rimLight.color = new Color(0.65f, 0.85f, 1.0f);
        _rimLight.intensity = 1.1f;

        // 2-4) 좌/우 횃불 포인트 라이트 (따뜻한 앰버 엠비언트)
        var torchLObj = new GameObject("TorchPointLight_L", typeof(Light));
        torchLObj.transform.SetParent(_worldRoot.transform, false);
        torchLObj.transform.localPosition = new Vector3(-2.4f, 1.5f, -0.5f);
        _torchLightL = torchLObj.GetComponent<Light>();
        _torchLightL.type = LightType.Point;
        _torchLightL.color = new Color(1.0f, 0.55f, 0.15f);
        _torchLightL.range = 6.0f;
        _torchLightL.intensity = 1.8f;

        var torchRObj = new GameObject("TorchPointLight_R", typeof(Light));
        torchRObj.transform.SetParent(_worldRoot.transform, false);
        torchRObj.transform.localPosition = new Vector3(2.4f, 1.5f, -0.5f);
        _torchLightR = torchRObj.GetComponent<Light>();
        _torchLightR.type = LightType.Point;
        _torchLightR.color = new Color(1.0f, 0.55f, 0.15f);
        _torchLightR.range = 6.0f;
        _torchLightR.intensity = 1.8f;
    }

    public RenderTexture GetRenderTexture()
    {
        if (_previewRT == null || !_previewRT.IsCreated())
        {
            _previewRT = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            _previewRT.Create();
            if (_previewCamera != null) _previewCamera.targetTexture = _previewRT;
        }
        return _previewRT;
    }

    private void BuildStageDioramas()
    {
        _slots.Clear();

        for (int i = 1; i <= TotalCarouselSlots; i++)
        {
            var slotRoot = new GameObject($"StageDioramaSlot_{i}");
            slotRoot.transform.SetParent(_worldRoot.transform, false);

            switch (i)
            {
                case 1: BuildStage1Diorama(slotRoot.transform); break;
                case 2: BuildStage2Diorama(slotRoot.transform); break;
                case 3: BuildStage4Diorama(slotRoot.transform); break; // 3층: 중력의 균열 (톱날/트랩)
                case 4: BuildStage3Diorama(slotRoot.transform); break; // 4층: 마왕의 결투장 (고딕 첨탑/제단)
                case 5: BuildStage5Diorama(slotRoot.transform); break; // 5층: 마왕의 옥좌 - 엔딩 탈출구
                case 6: BuildStage6UnderConstructionDiorama(slotRoot.transform); break;
            }

            var slot = new StageDioramaSlot
            {
                index = i,
                rootObj = slotRoot,
                baseLocalPos = Vector3.zero,
                baseLocalRot = Quaternion.identity,
                idleFloatPhase = i * 1.25f
            };
            _slots.Add(slot);
        }
    }

    // =========================================================================
    // 프리팹 인스턴스화 헬퍼 (Resources/Prefabs/DungeonDiorama 활용)
    // =========================================================================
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
            var cols = go.GetComponentsInChildren<Collider>();
            foreach (var c in cols) DestroyImmediate(c);
            return go;
        }
        return null;
    }

    // =========================================================================
    // 공용 헬퍼: 떠 있는 고딕 스톤 섬 받침대 (Floating Pedestal Island)
    // =========================================================================
    private void CreateFloatingIslandBase(Transform parent, Material rockMat = null, Material trimMat = null)
    {
        var baseRoot = new GameObject("IslandBase");
        baseRoot.transform.SetParent(parent, false);

        // 1) 고품질 던전 석조 타일 덱 (Floor_Flat 1.84m x 1.84m)
        var floor = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Floor_Flat", baseRoot.transform, Vector3.zero, new Vector3(0.38f, 0.38f, 0.38f));
        if (floor == null)
        {
            CreateBox("Deck", baseRoot.transform, Vector3.zero, new Vector3(1.84f, 0.12f, 1.84f), _matStone);
        }

        // 2) 브론즈/골드 테두리 몰딩 트림
        if (trimMat == null) trimMat = _matBronze;
        CreateBox("Trim_N", baseRoot.transform, new Vector3(0f, 0.05f, 0.94f), new Vector3(1.92f, 0.10f, 0.06f), trimMat);
        CreateBox("Trim_S", baseRoot.transform, new Vector3(0f, 0.05f, -0.94f), new Vector3(1.92f, 0.10f, 0.06f), trimMat);
        CreateBox("Trim_E", baseRoot.transform, new Vector3(0.94f, 0.05f, 0f), new Vector3(0.06f, 0.10f, 1.92f), trimMat);
        CreateBox("Trim_W", baseRoot.transform, new Vector3(-0.94f, 0.05f, 0f), new Vector3(0.06f, 0.10f, 1.92f), trimMat);

        // 3) 하단 테이퍼드 암석층 (자연스럽게 심연으로 이어지는 부유 섬 실루엣)
        if (rockMat == null) rockMat = _matObsidian;
        CreateBox("CragLayer1", baseRoot.transform, new Vector3(0f, -0.12f, 0f), new Vector3(1.72f, 0.24f, 1.72f), rockMat);
        CreateBox("CragLayer2", baseRoot.transform, new Vector3(0f, -0.30f, 0f), new Vector3(1.22f, 0.20f, 1.22f), rockMat);
        CreateBox("CragTip", baseRoot.transform, new Vector3(0f, -0.46f, 0f), new Vector3(0.65f, 0.18f, 0.65f), rockMat);
    }

    // =========================================================================
    // 1층: 잊혀진 회랑 (고대 유적 관문 & 빛나는 시안 룬 제단)
    // =========================================================================
    private void BuildStage1Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matBronze);

        // 출발 관문 고대 석조 아치
        var arch = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_DoorStand", parent, new Vector3(-0.45f, 0.02f, -0.40f), new Vector3(0.24f, 0.24f, 0.24f));
        if (arch == null)
        {
            CreateBox("ArchPillarL", parent, new Vector3(-0.65f, 0.55f, -0.4f), new Vector3(0.20f, 0.95f, 0.20f), _matStone);
            CreateBox("ArchPillarR", parent, new Vector3(-0.25f, 0.55f, -0.4f), new Vector3(0.20f, 0.95f, 0.20f), _matStone);
            CreateBox("ArchTop", parent, new Vector3(-0.45f, 1.05f, -0.4f), new Vector3(0.85f, 0.16f, 0.24f), _matStone);
        }
        // 관문 내부 신비로운 시안 포탈 면
        CreateBox("PortalGlow", parent, new Vector3(-0.45f, 0.55f, -0.40f), new Vector3(0.36f, 0.82f, 0.02f), _matCyanPortal);

        // 점프 디딤돌 3개
        CreateBox("Step1", parent, new Vector3(0.22f, 0.18f, -0.35f), new Vector3(0.38f, 0.14f, 0.38f), _matStone);
        CreateBox("Step2", parent, new Vector3(-0.12f, 0.34f, 0.10f), new Vector3(0.38f, 0.14f, 0.38f), _matStone);
        CreateBox("Step3", parent, new Vector3(0.32f, 0.52f, 0.42f), new Vector3(0.42f, 0.14f, 0.42f), _matStone);

        // 골 제단 보물 상자 & 부유 크리스탈
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", parent, new Vector3(0.32f, 0.60f, 0.42f), new Vector3(0.22f, 0.22f, 0.22f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", parent, new Vector3(0.32f, 0.72f, 0.42f), new Vector3(0.22f, 0.22f, 0.22f), Quaternion.Euler(-20f, 0f, 0f));

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0.32f, 0.95f, 0.42f), new Vector3(0.20f, 0.20f, 0.20f), Quaternion.Euler(20f, 35f, 15f));
        if (crystal == null)
        {
            var gem = CreateBox("GoalGem", parent, new Vector3(0.32f, 0.95f, 0.42f), new Vector3(0.16f, 0.16f, 0.16f), _matCyanPortal);
            gem.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
        }

        // 전면 던전 횃불 화로 기둥
        CreateCylinder("TorchPost", parent, new Vector3(0.70f, 0.22f, -0.65f), new Vector3(0.14f, 0.36f, 0.14f), _matDarkMetal);
        CreateSphere("TorchFlame", parent, new Vector3(0.70f, 0.46f, -0.65f), new Vector3(0.16f, 0.22f, 0.16f), _matLava);

        // 이끼 포인트
        CreateBox("Moss1", parent, new Vector3(-0.45f, 0.08f, 0.35f), new Vector3(0.55f, 0.02f, 0.55f), _matMoss);
    }

    // =========================================================================
    // 2층: 룬의 디딤돌 (불타는 용암 호수 & 부유 룬 발판)
    // =========================================================================
    private void BuildStage2Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matBronze);

        // 중앙 용암 호수
        CreateBox("LavaPool", parent, new Vector3(0f, 0.08f, 0f), new Vector3(1.35f, 0.02f, 1.35f), _matLava);

        // 용암 위를 떠다니는 룬 디딤돌
        CreateBox("LavaStep1", parent, new Vector3(-0.35f, 0.18f, -0.35f), new Vector3(0.38f, 0.12f, 0.38f), _matStone);
        CreateBox("Rune1", parent, new Vector3(-0.35f, 0.25f, -0.35f), new Vector3(0.26f, 0.02f, 0.26f), _matLava);

        CreateBox("LavaStep2", parent, new Vector3(0.25f, 0.32f, -0.10f), new Vector3(0.38f, 0.12f, 0.38f), _matStone);
        CreateBox("Rune2", parent, new Vector3(0.25f, 0.39f, -0.10f), new Vector3(0.26f, 0.02f, 0.26f), _matLava);

        CreateBox("LavaStep3", parent, new Vector3(-0.15f, 0.48f, 0.35f), new Vector3(0.42f, 0.12f, 0.42f), _matStone);
        CreateBox("Rune3", parent, new Vector3(-0.15f, 0.55f, 0.35f), new Vector3(0.28f, 0.02f, 0.28f), _matLava);

        // 화염 솥단지
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Cauldron", parent, new Vector3(0.48f, 0.08f, 0.45f), new Vector3(0.38f, 0.38f, 0.38f));
        CreateSphere("CauldronLava", parent, new Vector3(0.48f, 0.28f, 0.45f), new Vector3(0.22f, 0.12f, 0.22f), _matLava);

        // 화산 기둥 & 불꽃
        CreateCylinder("VolcanoPillar", parent, new Vector3(-0.55f, 0.28f, 0.45f), new Vector3(0.22f, 0.55f, 0.22f), _matObsidian);
        CreateSphere("PillarFlame", parent, new Vector3(-0.55f, 0.60f, 0.45f), new Vector3(0.20f, 0.26f, 0.20f), _matLava);
    }

    // =========================================================================
    // 3층: 부유하는 첨탑 (상공의 고대 천공 첨탑 & 공중 부양 발판)
    // =========================================================================
    private void BuildStage3Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matStoneLight, _matCyanPortal);

        // 중앙 고대 고딕 석조 첨탑 기둥
        var col = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(0.35f, 0.02f, 0.35f), new Vector3(0.20f, 0.24f, 0.20f));
        if (col == null)
        {
            CreateBox("SpireBase", parent, new Vector3(0.35f, 0.55f, 0.35f), new Vector3(0.45f, 1.10f, 0.45f), _matStoneLight);
        }

        // 나선형 상승 공중 부양 발판
        CreateBox("Pad1", parent, new Vector3(-0.45f, 0.18f, -0.40f), new Vector3(0.35f, 0.08f, 0.35f), _matStoneLight);
        CreateBox("Rune1", parent, new Vector3(-0.45f, 0.23f, -0.40f), new Vector3(0.22f, 0.02f, 0.22f), _matCyanPortal);

        CreateBox("Pad2", parent, new Vector3(0.08f, 0.34f, -0.30f), new Vector3(0.35f, 0.08f, 0.35f), _matStoneLight);
        CreateBox("Rune2", parent, new Vector3(0.08f, 0.39f, -0.30f), new Vector3(0.22f, 0.02f, 0.22f), _matCyanPortal);

        CreateBox("Pad3", parent, new Vector3(-0.25f, 0.50f, 0.05f), new Vector3(0.38f, 0.08f, 0.38f), _matStoneLight);
        CreateBox("Rune3", parent, new Vector3(-0.25f, 0.55f, 0.05f), new Vector3(0.25f, 0.02f, 0.25f), _matCyanPortal);

        CreateBox("Pad4", parent, new Vector3(0.05f, 0.68f, 0.35f), new Vector3(0.40f, 0.08f, 0.40f), _matStoneLight);

        // 첨탑 정상: 고대 마도서 & 부유 사파이어 크리스탈
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Book_Holy_C", parent, new Vector3(0.05f, 0.76f, 0.35f), new Vector3(0.35f, 0.35f, 0.35f), Quaternion.Euler(0f, 25f, 0f));
        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0.05f, 1.05f, 0.35f), new Vector3(0.24f, 0.24f, 0.24f), Quaternion.Euler(15f, 45f, 20f));
        if (crystal == null)
        {
            var gem = CreateBox("SkyCrystal", parent, new Vector3(0.05f, 1.05f, 0.35f), new Vector3(0.20f, 0.30f, 0.20f), _matCyanPortal);
            gem.transform.localRotation = Quaternion.Euler(0f, 45f, 25f);
        }
    }

    // =========================================================================
    // 4층: 중력의 균열 (기계 톱니 미궁 & 컨베이어 에너지 코어)
    // =========================================================================
    private void BuildStage4Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matDarkMetal);

        // 하수구 철제 그레이트 바닥
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Sewer_Square", parent, new Vector3(0f, 0.03f, 0f), new Vector3(0.35f, 0.35f, 0.35f));

        // 기계 트랩 트랙 & 회전 톱날
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Traphome_Mid", parent, new Vector3(-0.15f, 0.04f, -0.20f), new Vector3(0.35f, 0.35f, 0.35f));
        var blade = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Sawblade", parent, new Vector3(-0.15f, 0.25f, -0.20f), new Vector3(0.38f, 0.38f, 0.38f), Quaternion.Euler(0f, 0f, 45f));
        if (blade == null)
        {
            CreateCylinder("GearLarge", parent, new Vector3(-0.15f, 0.25f, -0.20f), new Vector3(0.45f, 0.05f, 0.45f), _matBronze);
        }

        // 가시 함정
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Hazard_Spike", parent, new Vector3(0.45f, 0.04f, -0.35f), new Vector3(0.24f, 0.24f, 0.24f));

        // 던전 오크통
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_C", parent, new Vector3(-0.52f, 0.04f, 0.45f), new Vector3(0.40f, 0.40f, 0.40f));

        // 기계 에너지 코어 골 제단
        CreateBox("CorePedestal", parent, new Vector3(0.35f, 0.30f, 0.40f), new Vector3(0.42f, 0.25f, 0.42f), _matDarkMetal);
        CreateSphere("EnergyCore", parent, new Vector3(0.35f, 0.55f, 0.40f), new Vector3(0.26f, 0.26f, 0.26f), _matGold);
    }

    // =========================================================================
    // 5층: 마왕의 옥좌 (탈출구 - 마왕성 테라스 & 황금빛 탈출 빛기둥)
    // =========================================================================
    private void BuildStage5Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matPurple);

        // 진홍/퍼플 로열 카펫
        CreateBox("RedCarpet", parent, new Vector3(0f, 0.03f, -0.10f), new Vector3(0.55f, 0.02f, 1.40f), _matPurple);

        // 마왕성 고딕 석조 기둥 2개
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(-0.55f, 0.02f, 0.45f), new Vector3(0.20f, 0.24f, 0.20f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(0.55f, 0.02f, 0.45f), new Vector3(0.20f, 0.24f, 0.20f));

        // 마왕의 옥좌 단상 & 등받이
        CreateBox("ThroneBase", parent, new Vector3(0f, 0.20f, 0.25f), new Vector3(0.48f, 0.18f, 0.42f), _matObsidian);
        CreateBox("ThroneBack", parent, new Vector3(0f, 0.54f, 0.38f), new Vector3(0.42f, 0.50f, 0.10f), _matObsidian);
        CreateBox("ThroneCrown", parent, new Vector3(0f, 0.84f, 0.38f), new Vector3(0.28f, 0.12f, 0.12f), _matGold);

        // 전면 황금 왕실 보물 상자
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", parent, new Vector3(-0.35f, 0.06f, -0.20f), new Vector3(0.22f, 0.22f, 0.22f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", parent, new Vector3(-0.35f, 0.18f, -0.20f), new Vector3(0.22f, 0.22f, 0.22f));

        // 마왕성 탈출구! 눈부신 황금빛 탈출 빛기둥 (Beaming Escape Portal)
        CreateCylinder("PortalBase", parent, new Vector3(0f, 0.05f, 0.65f), new Vector3(0.65f, 0.03f, 0.65f), _matGold);
        CreateCylinder("EscapeBeam", parent, new Vector3(0f, 0.95f, 0.65f), new Vector3(0.20f, 1.40f, 0.20f), _matGold);
        CreateCylinder("EscapeRing1", parent, new Vector3(0f, 0.60f, 0.65f), new Vector3(0.38f, 0.02f, 0.38f), _matGold);
        CreateCylinder("EscapeRing2", parent, new Vector3(0f, 1.20f, 0.65f), new Vector3(0.32f, 0.02f, 0.32f), _matGold);

        // 기둥 횃불
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(-0.55f, 0.45f, 0.30f), new Vector3(0.35f, 0.35f, 0.35f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(0.55f, 0.45f, 0.30f), new Vector3(0.35f, 0.35f, 0.35f));
    }

    // =========================================================================
    // 6번 슬롯: 신규 모험: 제작 예정.. (공사 크레인 & 렌치 안내판 & 바리케이드)
    // =========================================================================
    private void BuildStage6UnderConstructionDiorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matBronze);

        // 노란색 안전 공사 크레인
        CreateBox("CraneMast", parent, new Vector3(-0.50f, 0.65f, 0.25f), new Vector3(0.14f, 1.15f, 0.14f), _matYellowCrane);
        CreateBox("CraneJib", parent, new Vector3(-0.10f, 1.22f, 0.25f), new Vector3(0.95f, 0.12f, 0.12f), _matYellowCrane);
        CreateBox("CraneCable", parent, new Vector3(0.25f, 0.95f, 0.25f), new Vector3(0.03f, 0.42f, 0.03f), _matDarkMetal);

        // 매달린 목재 안내판
        CreateBox("WoodSignboard", parent, new Vector3(0.25f, 0.65f, 0.25f), new Vector3(0.70f, 0.40f, 0.06f), _matWood);

        // 안전 위험 바리케이드
        CreateBox("BarricadeLegL", parent, new Vector3(-0.45f, 0.16f, -0.45f), new Vector3(0.12f, 0.26f, 0.26f), _matDarkMetal);
        CreateBox("BarricadeLegR", parent, new Vector3(0.45f, 0.16f, -0.45f), new Vector3(0.12f, 0.26f, 0.26f), _matDarkMetal);
        CreateBox("BarricadeBeam", parent, new Vector3(0f, 0.24f, -0.45f), new Vector3(1.10f, 0.10f, 0.05f), _matYellowCrane);

        // 발굴 오크통 및 석판 블록
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_C", parent, new Vector3(-0.48f, 0.04f, -0.15f), new Vector3(0.38f, 0.38f, 0.38f));
        CreateBox("ExBlock1", parent, new Vector3(-0.15f, 0.12f, 0.05f), new Vector3(0.34f, 0.16f, 0.34f), _matStone);
        CreateBox("ExBlock2", parent, new Vector3(0.30f, 0.10f, -0.10f), new Vector3(0.28f, 0.14f, 0.28f), _matStone);
    }

    // =========================================================================
    // 프리미티브 생성 헬퍼
    // =========================================================================
    private GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().material = mat;
        return go;
    }

    private GameObject CreateCylinder(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().material = mat;
        return go;
    }

    private GameObject CreateSphere(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().material = mat;
        return go;
    }

    // =========================================================================
    // 캐러셀 슬롯 전환 및 위치 애니메이션
    // =========================================================================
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
        float spacing = 3.2f;

        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            int diff = slot.index - _currentIndex;

            bool isVisible = Mathf.Abs(diff) <= 2;
            slot.rootObj.SetActive(isVisible);

            if (isVisible)
            {
                Vector3 targetPos = new Vector3(diff * spacing, diff == 0 ? 0f : 0.28f, diff == 0 ? 0f : 1.35f);
                Vector3 targetScale = (diff == 0) ? Vector3.one : (Mathf.Abs(diff) == 1 ? Vector3.one * 0.65f : Vector3.one * 0.40f);
                Quaternion targetRot = Quaternion.Euler(0f, -diff * 18f, 0f);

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
        float spacing = 3.2f;
        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            int diff = slot.index - _currentIndex;

            bool isVisible = Mathf.Abs(diff) <= 2;
            slot.rootObj.SetActive(isVisible);

            if (isVisible)
            {
                Vector3 targetPos = new Vector3(diff * spacing, diff == 0 ? 0f : 0.28f, diff == 0 ? 0f : 1.35f);
                Vector3 targetScale = (diff == 0) ? Vector3.one : (Mathf.Abs(diff) == 1 ? Vector3.one * 0.65f : Vector3.one * 0.40f);
                Quaternion targetRot = Quaternion.Euler(0f, -diff * 18f, 0f);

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

            float bob = Mathf.Sin(t * 1.6f + slot.idleFloatPhase) * 0.05f;
            var pos = slot.baseLocalPos;
            pos.y += bob;
            slot.rootObj.transform.localPosition = pos;

            if (slot.index == _currentIndex)
            {
                float yaw = Mathf.Sin(t * 0.7f) * 1.8f;
                slot.rootObj.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
            else
            {
                slot.rootObj.transform.localRotation = slot.baseLocalRot;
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
        if (_previewRT != null)
        {
            _previewRT.Release();
            DestroyImmediate(_previewRT);
            _previewRT = null;
        }
        if (_worldRoot != null)
        {
            DestroyImmediate(_worldRoot);
        }
    }
}
