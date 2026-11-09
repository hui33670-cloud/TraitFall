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
    public const int TotalCarouselSlots = 5; // 1~5: 실제 스테이지 (5스테이지 구성)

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
    private Shader _litShader;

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
        var litShader = Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Standard")
                        ?? Shader.Find("Mobile/Diffuse")
                        ?? Shader.Find("Unlit/Color");
        _litShader = litShader;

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
    // 1층: 잊혀진 회랑 (고대 유적 관문 & 슬라임 도약 발판 & 보물 제단)
    // - 아치 관문을 섬 뒤쪽(Z > 0)에 배치하여 전면 시야를 가리지 않도록 설계
    // =========================================================================
    private void BuildStage1Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matBronze);

        // 후방 좌측 고대 석조 아치 관문 (시야를 가리지 않도록 Z = +0.46 후방 배치)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_DoorStand", parent, new Vector3(-0.44f, 0.04f, 0.46f), new Vector3(0.19f, 0.19f, 0.19f));
        CreateBox("PortalGlow", parent, new Vector3(-0.44f, 0.42f, 0.46f), new Vector3(0.28f, 0.62f, 0.03f), _matCyanPortal);

        // 전방 좌측 시작 석재 발판
        CreateBox("StartPad", parent, new Vector3(-0.48f, 0.13f, -0.38f), new Vector3(0.48f, 0.12f, 0.46f), _matBrickLight);

        // 중앙 슬라임 도약 발판 (실제 M_Passive_Slime 적용)
        CreateBox("SlimeJumpPad", parent, new Vector3(0.0f, 0.24f, -0.04f), new Vector3(0.46f, 0.12f, 0.46f), _matSlimePad);
        CreateBox("SlimePadTrim", parent, new Vector3(0.0f, 0.16f, -0.04f), new Vector3(0.50f, 0.06f, 0.50f), _matBrickBase);

        // 우측 후방 골인 석재 제단
        CreateBox("GoalAltarPad", parent, new Vector3(0.46f, 0.38f, 0.34f), new Vector3(0.54f, 0.20f, 0.54f), _matBrickLight);
        CreateBox("GoalAltarStep", parent, new Vector3(0.46f, 0.50f, 0.34f), new Vector3(0.46f, 0.04f, 0.46f), _matBrickDark);

        // 골 제단 보물 상자 & 회전 크리스탈
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", parent, new Vector3(0.46f, 0.53f, 0.34f), new Vector3(0.22f, 0.22f, 0.22f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", parent, new Vector3(0.46f, 0.65f, 0.34f), new Vector3(0.22f, 0.22f, 0.22f), Quaternion.Euler(-22f, 0f, 0f));

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0.46f, 0.92f, 0.34f), new Vector3(0.20f, 0.20f, 0.20f), Quaternion.Euler(15f, 35f, 15f));
        if (crystal != null) _spinningObjects.Add(crystal.transform);

        // 장식 오크통 & 횃불
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_C", parent, new Vector3(0.52f, 0.05f, -0.45f), new Vector3(0.34f, 0.34f, 0.34f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(-0.68f, 0.26f, 0.42f), new Vector3(0.32f, 0.32f, 0.32f));
    }

    // =========================================================================
    // 2층: 룬의 디딤돌 (용암 협곡 & 가속 발판 & 화염 가마솥)
    // =========================================================================
    private void BuildStage2Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matGold);

        // 중앙 타오르는 용암 해자 (석재 바닥 위로 선명하게 드러나도록 Y = 0.095 배치)
        CreateBox("LavaMoatRim", parent, new Vector3(0f, 0.08f, 0f), new Vector3(1.56f, 0.04f, 1.56f), _matObsidian);
        CreateBox("LavaMoat", parent, new Vector3(0f, 0.098f, 0f), new Vector3(1.46f, 0.03f, 1.46f), _matLava);

        // 시작 석재 발판
        CreateBox("LavaStepStart", parent, new Vector3(-0.48f, 0.18f, -0.40f), new Vector3(0.46f, 0.16f, 0.46f), _matBrickBase);

        // 가속 컨베이어 발판 (M_Passive_Goblin)
        CreateBox("ConveyorStep", parent, new Vector3(0.0f, 0.30f, -0.04f), new Vector3(0.46f, 0.12f, 0.46f), _matConveyorPad);
        CreateBox("ConveyorRim", parent, new Vector3(0.0f, 0.22f, -0.04f), new Vector3(0.50f, 0.06f, 0.50f), _matBronze);

        // 상단 룬 제단 발판
        CreateBox("LavaGoalStep", parent, new Vector3(0.42f, 0.44f, 0.38f), new Vector3(0.50f, 0.20f, 0.50f), _matBrickLight);

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0.42f, 0.80f, 0.38f), new Vector3(0.20f, 0.20f, 0.20f));
        if (crystal != null) _spinningObjects.Add(crystal.transform);

        // 화염 가마솥 (시야를 가리는 기둥 제거 후 양측 가마솥으로 깔끔하게 연출)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Cauldron", parent, new Vector3(0.50f, 0.11f, -0.42f), new Vector3(0.36f, 0.36f, 0.36f));
        CreateSphere("CauldronFireR", parent, new Vector3(0.50f, 0.29f, -0.42f), new Vector3(0.20f, 0.10f, 0.20f), _matLava);

        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Cauldron", parent, new Vector3(-0.48f, 0.11f, 0.42f), new Vector3(0.34f, 0.34f, 0.34f));
        CreateSphere("CauldronFireL", parent, new Vector3(-0.48f, 0.28f, 0.42f), new Vector3(0.18f, 0.09f, 0.18f), _matLava);
    }

    // =========================================================================
    // 3층: 중력의 균열 (고대 균열 관문 & 부유 발판 & 골 제단)
    // - 톱날, 철창, 시야 차단 기둥을 전면 배제하고 1·2층과 동일한 깔끔한 부유 발판 코스로 구성
    // =========================================================================
    private void BuildStage3Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matCyanPortal);

        // 후방 좌측 고대 석조 아치 관문 (시야 가림 방지 Z = 0.46)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_DoorStand", parent, new Vector3(-0.44f, 0.04f, 0.46f), new Vector3(0.19f, 0.19f, 0.19f));
        CreateBox("PortalGlow", parent, new Vector3(-0.44f, 0.42f, 0.46f), new Vector3(0.28f, 0.62f, 0.03f), _matCyanPortal);

        // 전방 좌측 시작 석재 발판
        CreateBox("StartPad", parent, new Vector3(-0.48f, 0.14f, -0.38f), new Vector3(0.48f, 0.12f, 0.46f), _matBrickBase);

        // 중앙 부유 중력 발판 (빙판/부유 테마의 청록색 M_Passive_Ghost 머티리얼 적용)
        CreateBox("GravityFloatPad", parent, new Vector3(-0.02f, 0.25f, -0.06f), new Vector3(0.46f, 0.12f, 0.46f), _matIcePad);
        CreateBox("GravityPadTrim", parent, new Vector3(-0.02f, 0.17f, -0.06f), new Vector3(0.50f, 0.06f, 0.50f), _matCyanPortal);

        // 공중 징검다리 디딤돌
        CreateBox("BridgeStep", parent, new Vector3(0.22f, 0.36f, 0.14f), new Vector3(0.38f, 0.10f, 0.38f), _matBrickLight);

        // 우측 후방 골인 석재 제단
        CreateBox("GoalAltarPad", parent, new Vector3(0.46f, 0.48f, 0.34f), new Vector3(0.54f, 0.20f, 0.54f), _matBrickLight);
        CreateBox("GoalAltarStep", parent, new Vector3(0.46f, 0.60f, 0.34f), new Vector3(0.46f, 0.04f, 0.46f), _matBrickDark);

        // 골 제단 보물 상자 & 회전 크리스탈
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", parent, new Vector3(0.46f, 0.63f, 0.34f), new Vector3(0.22f, 0.22f, 0.22f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", parent, new Vector3(0.46f, 0.75f, 0.34f), new Vector3(0.22f, 0.22f, 0.22f), Quaternion.Euler(-22f, 0f, 0f));

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0.46f, 1.02f, 0.34f), new Vector3(0.20f, 0.20f, 0.20f), Quaternion.Euler(15f, 35f, 15f));
        if (crystal != null) _spinningObjects.Add(crystal.transform);

        // 장식 오크통 & 횃불
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_C", parent, new Vector3(0.52f, 0.05f, -0.45f), new Vector3(0.34f, 0.34f, 0.34f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(-0.68f, 0.26f, 0.42f), new Vector3(0.32f, 0.32f, 0.32f));
    }

    // =========================================================================
    // 4층: 마왕의 결투장 (마왕 결투 링 & 정예 수호 몬스터 & 화염 가마솥)
    // - 전면 시야를 가리는 기둥들을 완전히 제거하고, 넓은 결투장 원형 링과 수호 몬스터를 중앙에 배치
    // =========================================================================
    private void BuildStage4Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matGold);

        // 전방 좌측 시작 석재 발판
        CreateBox("ArenaStartPad", parent, new Vector3(-0.48f, 0.14f, -0.38f), new Vector3(0.48f, 0.12f, 0.46f), _matBrickBase);

        // 중앙 결투장 원형 링 단상 (넓은 다크 브릭 & 골드 트림)
        CreateBox("ArenaPlatform", parent, new Vector3(-0.02f, 0.24f, -0.04f), new Vector3(0.68f, 0.12f, 0.68f), _matBrickDark);
        CreateBox("ArenaGoldTrim", parent, new Vector3(-0.02f, 0.16f, -0.04f), new Vector3(0.72f, 0.06f, 0.72f), _matGold);

        // 중앙 결투장 위 정예 순찰 몬스터 (유저 요청: "몬스터 나오는 곳 기둥 없애고 몬스터 있는 스테이지만 몬스터 넣기")
        CreateMiniMob(parent, new Vector3(-0.02f, 0.30f, -0.04f));

        // 좌측 후방 화염 가마솥 (결투장 분위기 연출, Z = 0.42 후방 배치)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Cauldron", parent, new Vector3(-0.48f, 0.11f, 0.42f), new Vector3(0.34f, 0.34f, 0.34f));
        CreateSphere("CauldronFire", parent, new Vector3(-0.48f, 0.28f, 0.42f), new Vector3(0.18f, 0.09f, 0.18f), _matLava);

        // 우측 후방 골인 석재 제단
        CreateBox("ArenaGoalPedestal", parent, new Vector3(0.46f, 0.42f, 0.34f), new Vector3(0.54f, 0.20f, 0.54f), _matBrickLight);
        CreateBox("ArenaGoalStep", parent, new Vector3(0.46f, 0.54f, 0.34f), new Vector3(0.46f, 0.04f, 0.46f), _matBrickDark);

        // 골 제단 보물 상자 & 회전 크리스탈
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", parent, new Vector3(0.46f, 0.57f, 0.34f), new Vector3(0.22f, 0.22f, 0.22f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", parent, new Vector3(0.46f, 0.69f, 0.34f), new Vector3(0.22f, 0.22f, 0.22f), Quaternion.Euler(-22f, 0f, 0f));

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0.46f, 0.96f, 0.34f), new Vector3(0.20f, 0.20f, 0.20f), Quaternion.Euler(15f, 35f, 15f));
        if (crystal != null) _spinningObjects.Add(crystal.transform);

        // 장식 오크통 & 횃불
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_C", parent, new Vector3(0.52f, 0.05f, -0.45f), new Vector3(0.34f, 0.34f, 0.34f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(0.68f, 0.26f, 0.42f), new Vector3(0.32f, 0.32f, 0.32f));
    }

    private void CreateMiniMob(Transform parent, Vector3 localPos)
    {
        var mobRoot = new GameObject("MiniMob");
        mobRoot.transform.SetParent(parent, false);
        mobRoot.transform.localPosition = localPos;
        mobRoot.transform.localScale = new Vector3(0.28f, 0.28f, 0.28f);

        Color bodyCrimson = new Color(0.85f, 0.18f, 0.24f);
        Color armorDark = new Color(0.16f, 0.17f, 0.22f);
        Color hornGold = new Color(0.95f, 0.76f, 0.22f);
        Color eyeGlow = new Color(1.0f, 0.92f, 0.25f);

        var litShader = _litShader ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var matBody = CreateColorMat(litShader, bodyCrimson, bodyCrimson * 0.3f);
        var matArmor = CreateColorMat(litShader, armorDark);
        var matGold = CreateColorMat(litShader, hornGold, hornGold * 0.4f);
        var matEye = CreateColorMat(litShader, eyeGlow, eyeGlow * 1.2f);

        // 몸통
        CreateSphere("Body", mobRoot.transform, new Vector3(0f, 0.48f, 0f), new Vector3(0.95f, 0.85f, 0.92f), matBody);
        // 투구
        CreateSphere("Helm", mobRoot.transform, new Vector3(0f, 0.68f, -0.02f), new Vector3(0.90f, 0.50f, 0.88f), matArmor);
        // 볏
        CreateBox("Crest", mobRoot.transform, new Vector3(0f, 0.92f, -0.04f), new Vector3(0.12f, 0.22f, 0.50f), matGold);
        // 뿔
        var hornL = CreateCylinder("HornL", mobRoot.transform, new Vector3(-0.32f, 0.82f, 0.04f), new Vector3(0.12f, 0.18f, 0.12f), matGold);
        hornL.transform.localRotation = Quaternion.Euler(-15f, 0f, 35f);
        var hornR = CreateCylinder("HornR", mobRoot.transform, new Vector3(0.32f, 0.82f, 0.04f), new Vector3(0.12f, 0.18f, 0.12f), matGold);
        hornR.transform.localRotation = Quaternion.Euler(-15f, 0f, -35f);
        // 빛나는 눈
        CreateSphere("EyeL", mobRoot.transform, new Vector3(-0.20f, 0.54f, 0.38f), new Vector3(0.20f, 0.18f, 0.14f), matEye);
        CreateSphere("EyeR", mobRoot.transform, new Vector3(0.20f, 0.54f, 0.38f), new Vector3(0.20f, 0.18f, 0.14f), matEye);
        // 발
        CreateSphere("FootL", mobRoot.transform, new Vector3(-0.24f, 0.12f, 0.04f), new Vector3(0.28f, 0.20f, 0.38f), matArmor);
        CreateSphere("FootR", mobRoot.transform, new Vector3(0.24f, 0.12f, 0.04f), new Vector3(0.28f, 0.20f, 0.38f), matArmor);
    }

    // =========================================================================
    // 5층: 마왕의 옥좌 (최종장 - 마왕성 로열 카펫 & 옥좌 & 황금빛 탈출 빛기둥)
    // =========================================================================
    private void BuildStage5Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matGold);

        // 마왕성 로열 퍼플/골드 카펫 로드
        CreateBox("RoyalCarpetGoldTrim", parent, new Vector3(0f, 0.06f, -0.06f), new Vector3(0.60f, 0.02f, 1.46f), _matGold);
        CreateBox("RoyalCarpet", parent, new Vector3(0f, 0.07f, -0.06f), new Vector3(0.50f, 0.025f, 1.42f), _matPurpleRoyal);

        // 후방 좌우 대칭 마왕성 고딕 기둥 2개 (후방 배치하여 옥좌 프레이밍, 전면 시야 차단 방지) & 횃불
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(-0.58f, 0.04f, 0.38f), new Vector3(0.19f, 0.23f, 0.19f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(0.58f, 0.04f, 0.38f), new Vector3(0.19f, 0.23f, 0.19f));

        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(-0.58f, 0.42f, 0.26f), new Vector3(0.32f, 0.32f, 0.32f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(0.58f, 0.42f, 0.26f), new Vector3(0.32f, 0.32f, 0.32f));

        // 마왕의 옥좌 계단 단상 & 옥좌
        CreateBox("ThroneStep1", parent, new Vector3(0f, 0.13f, 0.26f), new Vector3(0.76f, 0.11f, 0.58f), _matBrickDark);
        CreateBox("ThroneStep2", parent, new Vector3(0f, 0.22f, 0.30f), new Vector3(0.58f, 0.11f, 0.44f), _matObsidian);
        CreateBox("ThroneBack", parent, new Vector3(0f, 0.50f, 0.42f), new Vector3(0.40f, 0.48f, 0.11f), _matObsidian);
        CreateBox("ThroneGoldCrest", parent, new Vector3(0f, 0.76f, 0.42f), new Vector3(0.28f, 0.10f, 0.13f), _matGold);

        // 황금 보물 상자
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", parent, new Vector3(-0.36f, 0.19f, 0.20f), new Vector3(0.20f, 0.20f, 0.20f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", parent, new Vector3(-0.36f, 0.30f, 0.20f), new Vector3(0.20f, 0.20f, 0.20f));

        // 옥좌 너머 황금빛 마왕성 탈출 포탈
        CreateCylinder("EscapePortalBase", parent, new Vector3(0f, 0.08f, 0.64f), new Vector3(0.60f, 0.035f, 0.60f), _matGold);
        CreateCylinder("EscapeBeam", parent, new Vector3(0f, 0.72f, 0.64f), new Vector3(0.18f, 0.85f, 0.18f), _matCyanPortal);
        CreateCylinder("EscapeRing1", parent, new Vector3(0f, 0.48f, 0.64f), new Vector3(0.36f, 0.02f, 0.36f), _matGold);
        CreateCylinder("EscapeRing2", parent, new Vector3(0f, 0.88f, 0.64f), new Vector3(0.28f, 0.02f, 0.28f), _matGold);
    }

    // =========================================================================
    // 6번 슬롯: 신규 모험: 제작 예정.. (봉인된 고대 차원문 & 발굴 현장)
    // =========================================================================
    private void BuildStage6UnderConstructionDiorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matBronze);

        // 봉인된 고대 석조 아치 차원문 (후방 배치)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_DoorStand", parent, new Vector3(0f, 0.04f, 0.34f), new Vector3(0.22f, 0.22f, 0.22f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(-0.56f, 0.04f, 0.30f), new Vector3(0.17f, 0.20f, 0.17f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(0.56f, 0.04f, 0.30f), new Vector3(0.17f, 0.20f, 0.17f));

        // 발굴 현장 오크통 & 보물 상자 & 바리케이드
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_C", parent, new Vector3(-0.46f, 0.05f, -0.22f), new Vector3(0.35f, 0.35f, 0.35f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", parent, new Vector3(0.44f, 0.06f, -0.22f), new Vector3(0.22f, 0.22f, 0.22f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", parent, new Vector3(0.44f, 0.18f, -0.22f), new Vector3(0.22f, 0.22f, 0.22f));

        CreateBox("BarricadeLegL", parent, new Vector3(-0.40f, 0.15f, -0.46f), new Vector3(0.09f, 0.22f, 0.16f), _matDarkMetal);
        CreateBox("BarricadeLegR", parent, new Vector3(0.40f, 0.15f, -0.46f), new Vector3(0.09f, 0.22f, 0.16f), _matDarkMetal);
        CreateBox("BarricadeBeam", parent, new Vector3(0f, 0.21f, -0.46f), new Vector3(0.96f, 0.08f, 0.05f), _matYellowCrane);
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
        float spacing = 14.0f;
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
        float spacing = 14.0f;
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
