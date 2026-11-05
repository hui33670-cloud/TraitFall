using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// 스테이지 선택 화면에서 3D 부유 섬 디오라마를 렌더링하고, 좌우 화살표를 통한 맵 스왑(Carousel)을 관리하는 시스템.
/// 사용자 첨부 참조 이미지(media_1793882301373_8fa98d6b.jpg) 스타일을 구현합니다:
/// - 중앙: 현재 선택된 스테이지의 3D 맵 구조 디오라마 (발판, 기믹, 골 지점 등)
/// - 좌/우: 인접한 스테이지(또는 제작 예정 섬)가 원근감 있게 축소 배치되어 표시됨
/// - 원경: 구름 속에 떠 있는 원경 부유 섬들로 깊이감 형성
/// - 좌우 화살표 클릭 또는 드래그 시 부드러운 스왑 애니메이션 진행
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
    private Light _previewLight;

    private readonly List<StageDioramaSlot> _slots = new List<StageDioramaSlot>();
    private readonly List<GameObject> _bgDistantIslands = new List<GameObject>();
    private GameObject _centerAuraRing;

    private int _currentIndex = 1;
    public int CurrentIndex => _currentIndex;

    public Action<int> OnStageChanged;

    // 공용 머티리얼 캐시 (URP/Standard 호환, 핑크 셰이더 방지)
    private Material _matGrass;
    private Material _matDirt;
    private Material _matStone;
    private Material _matLava;
    private Material _matObsidian;
    private Material _matCloud;
    private Material _matGold;
    private Material _matWood;
    private Material _matYellowMetal;
    private Material _matCyanPortal;
    private Material _matPurpleDemon;
    private Material _matHazard;

    private class StageDioramaSlot
    {
        public int index; // 1 ~ 6
        public GameObject rootObj;
        public Vector3 baseLocalPos;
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
        BuildDistantBackgroundIslands();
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

        _matGrass = CreateColorMat(shader, new Color(0.32f, 0.74f, 0.28f));
        _matDirt = CreateColorMat(shader, new Color(0.48f, 0.32f, 0.18f));
        _matStone = CreateColorMat(shader, new Color(0.58f, 0.62f, 0.68f));
        _matLava = CreateColorMat(shader, new Color(1.0f, 0.35f, 0.05f), emission: new Color(1.0f, 0.45f, 0.1f));
        _matObsidian = CreateColorMat(shader, new Color(0.12f, 0.10f, 0.16f));
        _matCloud = CreateColorMat(shader, new Color(1.0f, 1.0f, 1.0f, 0.92f));
        _matGold = CreateColorMat(shader, new Color(1.0f, 0.82f, 0.22f), emission: new Color(0.6f, 0.45f, 0.1f));
        _matWood = CreateColorMat(shader, new Color(0.68f, 0.46f, 0.25f));
        _matYellowMetal = CreateColorMat(shader, new Color(0.96f, 0.75f, 0.12f));
        _matCyanPortal = CreateColorMat(shader, new Color(0.20f, 0.80f, 1.0f), emission: new Color(0.2f, 0.65f, 1.0f));
        _matPurpleDemon = CreateColorMat(shader, new Color(0.32f, 0.12f, 0.44f));
        _matHazard = CreateColorMat(shader, new Color(0.90f, 0.78f, 0.10f));
    }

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

        // 1. 프리뷰 전용 카메라
        var camObj = new GameObject("CarouselPreviewCamera", typeof(Camera));
        camObj.transform.SetParent(_worldRoot.transform, false);
        camObj.transform.localPosition = new Vector3(0f, 3.4f, -7.2f);
        camObj.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);

        _previewCamera = camObj.GetComponent<Camera>();
        _previewCamera.fieldOfView = 48f;
        _previewCamera.nearClipPlane = 0.1f;
        _previewCamera.farClipPlane = 100f;
        _previewCamera.clearFlags = CameraClearFlags.SolidColor;
        _previewCamera.backgroundColor = new Color(0.40f, 0.70f, 0.98f, 0f);

        if (_previewRT == null)
        {
            _previewRT = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            _previewRT.Create();
        }
        _previewCamera.targetTexture = _previewRT;

        // 2. 조명
        var lightObj = new GameObject("CarouselLight", typeof(Light));
        lightObj.transform.SetParent(_worldRoot.transform, false);
        lightObj.transform.localPosition = new Vector3(3f, 8f, -4f);
        lightObj.transform.localRotation = Quaternion.Euler(45f, -30f, 0f);

        _previewLight = lightObj.GetComponent<Light>();
        _previewLight.type = LightType.Directional;
        _previewLight.color = new Color(1.0f, 0.98f, 0.90f);
        _previewLight.intensity = 1.35f;

        // 3. 중앙 섬 하단 황금빛 오라 링
        _centerAuraRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _centerAuraRing.name = "CenterAuraRing";
        _centerAuraRing.transform.SetParent(_worldRoot.transform, false);
        _centerAuraRing.transform.localPosition = new Vector3(0f, -0.7f, 0f);
        _centerAuraRing.transform.localScale = new Vector3(3.6f, 0.02f, 3.6f);
        DestroyImmediate(_centerAuraRing.GetComponent<Collider>());
        _centerAuraRing.GetComponent<Renderer>().material = _matGold;

        if (Application.isPlaying)
        {
            _centerAuraRing.transform.DOScale(new Vector3(4.0f, 0.02f, 4.0f), 2.2f)
                .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }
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

    private void BuildDistantBackgroundIslands()
    {
        _bgDistantIslands.Clear();
        var bgRoot = new GameObject("DistantIslands");
        bgRoot.transform.SetParent(_worldRoot.transform, false);

        Vector3[] bgPositions = new Vector3[]
        {
            new Vector3(-7.5f, 2.5f, 8.5f),
            new Vector3(-4.0f, 3.2f, 9.5f),
            new Vector3(0.0f, 3.6f, 10.5f),
            new Vector3(4.0f, 3.0f, 9.5f),
            new Vector3(7.5f, 2.4f, 8.5f),
            new Vector3(-5.5f, -0.8f, 6.5f),
            new Vector3(5.5f, -0.8f, 6.5f)
        };

        for (int i = 0; i < bgPositions.Length; i++)
        {
            var island = new GameObject($"BgIsland_{i}");
            island.transform.SetParent(bgRoot.transform, false);
            island.transform.localPosition = bgPositions[i];
            island.transform.localScale = Vector3.one * 0.42f;

            CreateBox("Base", island.transform, Vector3.zero, new Vector3(2.4f, 0.7f, 2.4f), _matStone);
            CreateBox("Dirt", island.transform, new Vector3(0f, -0.6f, 0f), new Vector3(1.8f, 0.6f, 1.8f), _matDirt);
            CreateBox("Grass", island.transform, new Vector3(0f, 0.38f, 0f), new Vector3(2.5f, 0.15f, 2.5f), _matGrass);

            CreateCylinder("Trunk", island.transform, new Vector3(-0.4f, 0.7f, -0.3f), new Vector3(0.18f, 0.4f, 0.18f), _matWood);
            CreateSphere("Leaves", island.transform, new Vector3(-0.4f, 1.2f, -0.3f), new Vector3(0.7f, 0.7f, 0.7f), _matGrass);
            CreateSphere("Cloud", island.transform, new Vector3(0.5f, 0.5f, 0.4f), new Vector3(0.8f, 0.5f, 0.8f), _matCloud);

            _bgDistantIslands.Add(island);
        }

        // 배경에 부드러운 구름 군집 추가 (화사한 하늘 분위기 극대화)
        Vector3[] cloudPositions = new Vector3[]
        {
            new Vector3(-8.5f, 4.5f, 11f),
            new Vector3(-3.2f, 5.0f, 12f),
            new Vector3(3.8f, 4.8f, 12f),
            new Vector3(8.5f, 4.2f, 11f),
            new Vector3(-9.0f, 0.5f, 8f),
            new Vector3(9.0f, 0.5f, 8f)
        };
        for (int c = 0; c < cloudPositions.Length; c++)
        {
            var cloudGroup = new GameObject($"BgCloudGroup_{c}");
            cloudGroup.transform.SetParent(bgRoot.transform, false);
            cloudGroup.transform.localPosition = cloudPositions[c];

            CreateSphere("Puff1", cloudGroup.transform, Vector3.zero, new Vector3(2.6f, 1.5f, 1.8f), _matCloud);
            CreateSphere("Puff2", cloudGroup.transform, new Vector3(-1.0f, -0.2f, 0.1f), new Vector3(1.8f, 1.2f, 1.4f), _matCloud);
            CreateSphere("Puff3", cloudGroup.transform, new Vector3(1.0f, -0.1f, -0.1f), new Vector3(1.9f, 1.3f, 1.5f), _matCloud);
        }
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
                case 3: BuildStage3Diorama(slotRoot.transform); break;
                case 4: BuildStage4Diorama(slotRoot.transform); break;
                case 5: BuildStage5Diorama(slotRoot.transform); break;
                case 6: BuildStage6UnderConstructionDiorama(slotRoot.transform); break;
            }

            var slot = new StageDioramaSlot
            {
                index = i,
                rootObj = slotRoot,
                baseLocalPos = Vector3.zero,
                idleFloatPhase = i * 1.25f
            };
            _slots.Add(slot);
        }
    }

    // =========================================================================
    // 1층: 잊혀진 회랑 (초심자의 유적 탑)
    // =========================================================================
    private void BuildStage1Diorama(Transform parent)
    {
        CreateVoxelIslandBase(parent, _matGrass, _matDirt, _matStone);

        // 출발 관문
        CreateBox("Arch_L", parent, new Vector3(-1.1f, 0.7f, -1.0f), new Vector3(0.22f, 1.2f, 0.22f), _matStone);
        CreateBox("Arch_R", parent, new Vector3(-0.5f, 0.7f, -1.0f), new Vector3(0.22f, 1.2f, 0.22f), _matStone);
        CreateBox("Arch_Top", parent, new Vector3(-0.8f, 1.35f, -1.0f), new Vector3(0.85f, 0.18f, 0.25f), _matStone);
        CreateBox("PortalGlow", parent, new Vector3(-0.8f, 0.7f, -1.0f), new Vector3(0.40f, 1.0f, 0.05f), _matCyanPortal);

        // 점프 경로
        CreateBox("Step1", parent, new Vector3(-0.3f, 0.45f, -0.6f), new Vector3(0.55f, 0.25f, 0.55f), _matStone);
        CreateBox("Step2", parent, new Vector3(0.35f, 0.75f, -0.2f), new Vector3(0.55f, 0.25f, 0.55f), _matStone);
        CreateBox("Step3", parent, new Vector3(-0.1f, 1.05f, 0.35f), new Vector3(0.55f, 0.25f, 0.55f), _matStone);
        CreateBox("Step4", parent, new Vector3(0.55f, 1.4f, 0.85f), new Vector3(0.65f, 0.3f, 0.65f), _matStone);

        // 골 지점 황금 제단 & 빛 기둥
        CreateCylinder("GoalAltar", parent, new Vector3(0.55f, 1.6f, 0.85f), new Vector3(0.45f, 0.18f, 0.45f), _matGold);
        CreateCylinder("GoalBeam", parent, new Vector3(0.55f, 2.5f, 0.85f), new Vector3(0.10f, 1.6f, 0.10f), _matGold);

        // 횃불 기둥
        CreateCylinder("Pillar1", parent, new Vector3(1.1f, 0.6f, -1.0f), new Vector3(0.18f, 0.9f, 0.18f), _matStone);
        CreateSphere("Torch1", parent, new Vector3(1.1f, 1.1f, -1.0f), new Vector3(0.22f, 0.22f, 0.22f), _matLava);
    }

    // =========================================================================
    // 2층: 룬의 디딤돌 (불타는 용암 심연)
    // =========================================================================
    private void BuildStage2Diorama(Transform parent)
    {
        CreateBox("Base_L", parent, new Vector3(-0.9f, 0f, 0f), new Vector3(1.4f, 0.8f, 2.8f), _matObsidian);
        CreateBox("Base_R", parent, new Vector3(0.9f, 0f, 0f), new Vector3(1.4f, 0.8f, 2.8f), _matObsidian);
        CreateBox("LavaRiver", parent, new Vector3(0f, -0.05f, 0f), new Vector3(0.85f, 0.6f, 3.0f), _matLava);
        CreateBox("DirtUnder", parent, new Vector3(0f, -0.65f, 0f), new Vector3(2.2f, 0.6f, 2.2f), _matDirt);

        // 룬 디딤돌
        CreateBox("LavaStep1", parent, new Vector3(-0.1f, 0.35f, -0.8f), new Vector3(0.5f, 0.25f, 0.5f), _matStone);
        CreateBox("RuneGlow1", parent, new Vector3(-0.1f, 0.49f, -0.8f), new Vector3(0.35f, 0.02f, 0.35f), _matLava);

        CreateBox("LavaStep2", parent, new Vector3(0.15f, 0.65f, -0.1f), new Vector3(0.5f, 0.25f, 0.5f), _matStone);
        CreateBox("RuneGlow2", parent, new Vector3(0.15f, 0.79f, -0.1f), new Vector3(0.35f, 0.02f, 0.35f), _matLava);

        CreateBox("LavaStep3", parent, new Vector3(-0.1f, 1.0f, 0.6f), new Vector3(0.55f, 0.25f, 0.55f), _matStone);
        CreateBox("RuneGlow3", parent, new Vector3(-0.1f, 1.14f, 0.6f), new Vector3(0.4f, 0.02f, 0.4f), _matLava);

        // 화염 노즐 & 골 성소
        CreateBox("Nozzle1", parent, new Vector3(-1.1f, 0.55f, 0.2f), new Vector3(0.3f, 0.3f, 0.3f), _matObsidian);
        CreateSphere("FireBurst1", parent, new Vector3(-1.1f, 0.85f, 0.2f), new Vector3(0.35f, 0.45f, 0.35f), _matLava);

        CreateBox("GoalShrine", parent, new Vector3(0.9f, 0.8f, 0.9f), new Vector3(0.7f, 0.4f, 0.7f), _matObsidian);
        CreateCylinder("GoalFlame", parent, new Vector3(0.9f, 1.5f, 0.9f), new Vector3(0.15f, 1.1f, 0.15f), _matGold);
    }

    // =========================================================================
    // 3층: 부유하는 첨탑 (상공의 폭풍 회랑)
    // =========================================================================
    private void BuildStage3Diorama(Transform parent)
    {
        CreateVoxelIslandBase(parent, _matStone, _matStone, _matStone);
        CreateSphere("CloudRing1", parent, new Vector3(-1.2f, 0.2f, -1.0f), new Vector3(0.9f, 0.5f, 0.9f), _matCloud);
        CreateSphere("CloudRing2", parent, new Vector3(1.2f, 0.2f, 1.0f), new Vector3(1.0f, 0.6f, 1.0f), _matCloud);

        // 상승 첨탑들
        CreateCylinder("Spire1", parent, new Vector3(-0.8f, 0.9f, -0.4f), new Vector3(0.22f, 1.3f, 0.22f), _matStone);
        CreateCylinder("Spire2", parent, new Vector3(0.1f, 1.3f, 0.1f), new Vector3(0.26f, 1.9f, 0.26f), _matStone);
        CreateCylinder("Spire3", parent, new Vector3(0.8f, 1.7f, 0.7f), new Vector3(0.30f, 2.6f, 0.30f), _matStone);

        CreateCylinder("WindRing1", parent, new Vector3(-0.4f, 1.0f, -0.1f), new Vector3(0.55f, 0.04f, 0.55f), _matCyanPortal);
        CreateCylinder("WindRing2", parent, new Vector3(0.5f, 1.6f, 0.4f), new Vector3(0.65f, 0.04f, 0.65f), _matCyanPortal);

        CreateCylinder("SkyAltar", parent, new Vector3(0.8f, 3.1f, 0.7f), new Vector3(0.5f, 0.2f, 0.5f), _matGold);
        CreateSphere("SkyBeacon", parent, new Vector3(0.8f, 3.5f, 0.7f), new Vector3(0.3f, 0.3f, 0.3f), _matCyanPortal);
    }

    // =========================================================================
    // 4층: 중력의 균열 (기계 미궁)
    // =========================================================================
    private void BuildStage4Diorama(Transform parent)
    {
        CreateBox("SteelBase", parent, new Vector3(0f, 0f, 0f), new Vector3(2.8f, 0.7f, 2.8f), _matObsidian);
        CreateBox("CopperPlates", parent, new Vector3(0f, 0.38f, 0f), new Vector3(2.9f, 0.08f, 2.9f), _matWood);
        CreateBox("UnderPipes", parent, new Vector3(0f, -0.6f, 0f), new Vector3(2.0f, 0.6f, 2.0f), _matStone);

        var gear1 = CreateCylinder("Gear1", parent, new Vector3(-0.7f, 0.65f, -0.6f), new Vector3(0.8f, 0.15f, 0.8f), _matYellowMetal);
        var gear2 = CreateCylinder("Gear2", parent, new Vector3(0.3f, 0.95f, 0.1f), new Vector3(0.85f, 0.15f, 0.85f), _matStone);

        if (Application.isPlaying)
        {
            gear1.transform.DORotate(new Vector3(0f, 360f, 0f), 8f, RotateMode.LocalAxisAdd).SetEase(Ease.Linear).SetLoops(-1);
            gear2.transform.DORotate(new Vector3(0f, -360f, 0f), 9f, RotateMode.LocalAxisAdd).SetEase(Ease.Linear).SetLoops(-1);
        }

        CreateBox("Conveyor", parent, new Vector3(0.7f, 1.15f, 0.7f), new Vector3(0.5f, 0.12f, 1.2f), _matObsidian);
        CreateBox("CatapultPad", parent, new Vector3(-0.6f, 0.8f, 0.6f), new Vector3(0.5f, 0.2f, 0.5f), _matHazard);
        CreateCylinder("CoreAltar", parent, new Vector3(0.7f, 1.4f, 1.1f), new Vector3(0.45f, 0.25f, 0.45f), _matGold);
        CreateSphere("CorePlasma", parent, new Vector3(0.7f, 1.8f, 1.1f), new Vector3(0.28f, 0.28f, 0.28f), _matCyanPortal);
    }

    // =========================================================================
    // 5층: 마왕의 옥좌 (최종장: 마왕성 탈출 게이트)
    // =========================================================================
    private void BuildStage5Diorama(Transform parent)
    {
        CreateBox("CitadelBase", parent, new Vector3(0f, 0f, 0f), new Vector3(2.8f, 0.8f, 2.8f), _matPurpleDemon);
        CreateBox("CarpetRunner", parent, new Vector3(0f, 0.42f, -0.2f), new Vector3(0.8f, 0.05f, 2.2f), _matLava);
        CreateBox("CitadelUnder", parent, new Vector3(0f, -0.7f, 0f), new Vector3(2.1f, 0.7f, 2.1f), _matObsidian);

        CreateBox("Wall_L", parent, new Vector3(-1.2f, 0.8f, 0f), new Vector3(0.35f, 1.2f, 2.6f), _matObsidian);
        CreateBox("Wall_R", parent, new Vector3(1.2f, 0.8f, 0f), new Vector3(0.35f, 1.2f, 2.6f), _matObsidian);
        CreateBox("Horn_L", parent, new Vector3(-1.2f, 1.6f, -1.1f), new Vector3(0.25f, 0.6f, 0.25f), _matPurpleDemon);
        CreateBox("Horn_R", parent, new Vector3(1.2f, 1.6f, -1.1f), new Vector3(0.25f, 0.6f, 0.25f), _matPurpleDemon);

        CreateBox("ThroneStep1", parent, new Vector3(0f, 0.6f, 0.3f), new Vector3(1.2f, 0.3f, 0.7f), _matObsidian);
        CreateBox("ThroneStep2", parent, new Vector3(0f, 0.9f, 0.8f), new Vector3(0.9f, 0.4f, 0.6f), _matObsidian);

        // 마왕성 탈출 게이트 (찬란한 황금빛)
        CreateBox("GatePost_L", parent, new Vector3(-0.55f, 1.6f, 1.1f), new Vector3(0.2f, 1.6f, 0.2f), _matGold);
        CreateBox("GatePost_R", parent, new Vector3(0.55f, 1.6f, 1.1f), new Vector3(0.2f, 1.6f, 0.2f), _matGold);
        CreateBox("GateTop", parent, new Vector3(0f, 2.45f, 1.1f), new Vector3(1.4f, 0.25f, 0.3f), _matGold);

        var escapeLight = CreateBox("EscapeLightBeam", parent, new Vector3(0f, 1.6f, 1.1f), new Vector3(0.85f, 1.5f, 0.1f), _matGold);
        if (Application.isPlaying)
        {
            escapeLight.transform.DOScale(new Vector3(0.95f, 1.6f, 0.1f), 1.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }
    }

    // =========================================================================
    // 6번 슬롯: 제작 예정.. (공사 크레인 & 렌치 안내판 - 참조 사진 완벽 재현)
    // =========================================================================
    private void BuildStage6UnderConstructionDiorama(Transform parent)
    {
        CreateVoxelIslandBase(parent, _matStone, _matDirt, _matStone);

        // 타워 크레인
        CreateBox("CraneTower", parent, new Vector3(-0.85f, 1.2f, -0.6f), new Vector3(0.20f, 1.9f, 0.20f), _matYellowMetal);
        CreateBox("CraneBoom", parent, new Vector3(-0.35f, 2.15f, -0.6f), new Vector3(1.4f, 0.16f, 0.16f), _matYellowMetal);
        CreateBox("CraneBackWeight", parent, new Vector3(-1.25f, 2.15f, -0.6f), new Vector3(0.45f, 0.22f, 0.22f), _matObsidian);

        // 케이블 & 렌치 안내판
        CreateCylinder("Cable", parent, new Vector3(0.1f, 1.7f, -0.6f), new Vector3(0.03f, 0.8f, 0.03f), _matObsidian);
        var wrenchSign = CreateBox("WrenchSignBoard", parent, new Vector3(0.1f, 1.1f, -0.6f), new Vector3(0.85f, 0.55f, 0.08f), _matWood);
        CreateBox("WrenchIcon", parent, new Vector3(0.1f, 1.1f, -0.54f), new Vector3(0.45f, 0.15f, 0.06f), _matStone);

        if (Application.isPlaying)
        {
            wrenchSign.transform.DORotate(new Vector3(0f, 0f, 6f), 2.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }

        // 안전 바리케이드
        CreateBox("Barricade_1", parent, new Vector3(0.3f, 0.45f, 0.4f), new Vector3(1.4f, 0.25f, 0.1f), _matHazard);
        CreateCylinder("Post_L", parent, new Vector3(-0.35f, 0.35f, 0.4f), new Vector3(0.08f, 0.5f, 0.08f), _matObsidian);
        CreateCylinder("Post_R", parent, new Vector3(0.95f, 0.35f, 0.4f), new Vector3(0.08f, 0.5f, 0.08f), _matObsidian);

        CreateBox("UnfinishedBlock1", parent, new Vector3(0.8f, 0.6f, -0.1f), new Vector3(0.6f, 0.5f, 0.6f), _matStone);
    }

    private void CreateVoxelIslandBase(Transform parent, Material topMat, Material dirtMat, Material stoneMat)
    {
        CreateBox("TopLayer", parent, new Vector3(0f, 0.35f, 0f), new Vector3(2.8f, 0.2f, 2.8f), topMat);
        CreateBox("MidLayer", parent, new Vector3(0f, 0.05f, 0f), new Vector3(2.6f, 0.45f, 2.6f), dirtMat);
        CreateBox("BotLayer1", parent, new Vector3(0f, -0.35f, 0f), new Vector3(2.1f, 0.4f, 2.1f), stoneMat);
        CreateBox("BotLayer2", parent, new Vector3(0f, -0.7f, 0f), new Vector3(1.3f, 0.4f, 1.3f), stoneMat);
    }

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
        float spacing = 5.2f;

        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            int diff = slot.index - _currentIndex;

            bool isVisible = Mathf.Abs(diff) <= 2;
            slot.rootObj.SetActive(isVisible);

            if (isVisible)
            {
                Vector3 targetPos = new Vector3(diff * spacing, diff == 0 ? 0f : 0.35f, diff == 0 ? 0f : 2.4f);
                Vector3 targetScale = (diff == 0) ? Vector3.one : (Vector3.one * 0.65f);

                slot.rootObj.transform.DOKill();
                slot.rootObj.transform.DOLocalMove(targetPos, 0.42f).SetEase(Ease.OutCubic);
                slot.rootObj.transform.DOScale(targetScale, 0.42f).SetEase(Ease.OutCubic);

                slot.baseLocalPos = targetPos;
            }
        }
    }

    private void UpdateSlotTransformsImmediate()
    {
        float spacing = 5.2f;
        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            int diff = slot.index - _currentIndex;

            bool isVisible = Mathf.Abs(diff) <= 2;
            slot.rootObj.SetActive(isVisible);

            if (isVisible)
            {
                Vector3 targetPos = new Vector3(diff * spacing, diff == 0 ? 0f : 0.35f, diff == 0 ? 0f : 2.4f);
                Vector3 targetScale = (diff == 0) ? Vector3.one : (Vector3.one * 0.65f);

                slot.rootObj.transform.localPosition = targetPos;
                slot.rootObj.transform.localScale = targetScale;
                slot.baseLocalPos = targetPos;
            }
        }
    }

    private void BounceCurrentSlot(bool isRight)
    {
        var slot = _slots.Find(s => s.index == _currentIndex);
        if (slot != null && slot.rootObj != null)
        {
            float offset = isRight ? 0.4f : -0.4f;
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

            float bob = Mathf.Sin(t * 2.0f + slot.idleFloatPhase) * 0.08f;
            var pos = slot.baseLocalPos;
            pos.y += bob;
            slot.rootObj.transform.localPosition = pos;

            if (slot.index == _currentIndex)
            {
                float yaw = Mathf.Sin(t * 0.8f) * 2.5f;
                slot.rootObj.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
            else
            {
                slot.rootObj.transform.localRotation = Quaternion.identity;
            }
        }

        for (int i = 0; i < _bgDistantIslands.Count; i++)
        {
            var bg = _bgDistantIslands[i];
            if (bg != null)
            {
                float bob = Mathf.Sin(t * 1.2f + i * 1.5f) * 0.06f;
                var p = bg.transform.localPosition;
                p.y += bob * Time.deltaTime;
                bg.transform.localPosition = p;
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
