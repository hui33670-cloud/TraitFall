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
    public const int TotalCarouselSlots = 3; // 1: 던전, 2: 자연, 3: 바다 // 1~5: 실제 스테이지 (5스테이지 구성)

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
    private Material _matTeleportPad;
    private Material _matBridgePad;
    private Material _matScalePad;
    private Material _matCatapultPad;
    private Material _matUpdraftPad;
    private Material _matWood;
    private Material _matYellowCrane;
    private Material _matDarkMetal;
    private Material _matGrassDeck;
    private Material _matWoodBark;
    private Material _matFoliageCanopy;
    private Material _matEmeraldCrystal;
    private Material _matAncientMossStone;
    private Material _matOceanWater;
    private Material _matSapphireCrystal;
    private Material _matAbyssPillar;
    private Material _matSeafoamTrim;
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

        // 2. 실제 특성 발판 머티리얼 로드 (스테이지별 제공 카드와 100% 매칭)
        _matSlimePad = LoadPassiveMaterial("M_Passive_Slime", new Color(0.25f, 0.90f, 0.45f), new Color(0.10f, 0.45f, 0.20f));
        _matConveyorPad = LoadPassiveMaterial("M_Passive_Goblin", new Color(0.95f, 0.65f, 0.18f), new Color(0.45f, 0.25f, 0.05f));
        _matSuperBouncePad = LoadPassiveMaterial("M_Passive_KingSlime", new Color(1.0f, 0.42f, 0.68f), new Color(0.55f, 0.15f, 0.35f));
        _matIcePad = LoadPassiveMaterial("M_Passive_Ghost", new Color(0.45f, 0.85f, 1.0f), new Color(0.18f, 0.42f, 0.65f));

        _matTeleportPad = LoadPassiveMaterial("M_Passive_ShadowFiend", new Color(0.65f, 0.30f, 0.95f), new Color(0.35f, 0.10f, 0.60f));
        _matBridgePad = LoadPassiveMaterial("M_Passive_EarthElemental", new Color(0.55f, 0.42f, 0.28f), new Color(0.20f, 0.14f, 0.08f));
        _matScalePad = LoadPassiveMaterial("M_Passive_RockGolem", new Color(0.48f, 0.48f, 0.52f), new Color(0.15f, 0.15f, 0.18f));
        _matCatapultPad = LoadPassiveMaterial("M_Passive_Ogre", new Color(0.85f, 0.45f, 0.20f), new Color(0.35f, 0.15f, 0.05f));
        _matUpdraftPad = LoadPassiveMaterial("M_Passive_Harpy", new Color(0.35f, 0.88f, 0.85f), new Color(0.12f, 0.42f, 0.40f));

        // 3. 금속 / 보석 / 포탈 / 용암 머티리얼 (과도한 네온 번짐 없이 고급스러운 질감 유지)
        _matLava = CreateColorMat(litShader, new Color(1.0f, 0.36f, 0.06f), emission: new Color(0.95f, 0.35f, 0.06f) * 1.3f);
        _matGold = CreateColorMat(litShader, new Color(0.92f, 0.74f, 0.28f), emission: new Color(0.24f, 0.17f, 0.04f));
        _matBronze = CreateColorMat(litShader, new Color(0.56f, 0.40f, 0.22f), emission: new Color(0.10f, 0.06f, 0.02f));
        _matCyanPortal = CreateColorMat(litShader, new Color(0.22f, 0.82f, 0.98f), emission: new Color(0.16f, 0.58f, 0.85f) * 1.2f);
        _matPurpleRoyal = CreateColorMat(litShader, new Color(0.50f, 0.16f, 0.65f), emission: new Color(0.20f, 0.06f, 0.32f));
        _matWood = Resources.Load<Material>("Materials/Mat_Mini6_WoodSign") ?? CreateColorMat(litShader, new Color(0.52f, 0.35f, 0.20f));
        _matYellowCrane = Resources.Load<Material>("Materials/Mat_Mini6_YellowCrane") ?? CreateColorMat(litShader, new Color(0.92f, 0.72f, 0.15f));
        _matDarkMetal = Resources.Load<Material>("Materials/Mat_Mini6_DarkMetal") ?? CreateColorMat(litShader, new Color(0.20f, 0.21f, 0.25f));

        // 4. 자연(숲) 및 바다(심연) 테마 머티리얼
        _matGrassDeck = CreateColorMat(litShader, new Color(0.20f, 0.65f, 0.28f));
        _matWoodBark = CreateColorMat(litShader, new Color(0.38f, 0.25f, 0.14f));
        _matFoliageCanopy = CreateColorMat(litShader, new Color(0.25f, 0.78f, 0.32f));
        _matEmeraldCrystal = CreateColorMat(litShader, new Color(0.20f, 0.95f, 0.55f), emission: new Color(0.15f, 0.85f, 0.45f) * 1.5f);
        _matAncientMossStone = CreateColorMat(litShader, new Color(0.35f, 0.45f, 0.32f));
        _matOceanWater = CreateColorMat(litShader, new Color(0.12f, 0.48f, 0.82f), emission: new Color(0.06f, 0.28f, 0.55f) * 1.3f);
        _matSapphireCrystal = CreateColorMat(litShader, new Color(0.22f, 0.78f, 1.0f), emission: new Color(0.15f, 0.65f, 0.98f) * 1.8f);
        _matAbyssPillar = CreateColorMat(litShader, new Color(0.24f, 0.38f, 0.48f));
        _matSeafoamTrim = CreateColorMat(litShader, new Color(0.55f, 0.88f, 0.92f));
    }

    private Material LoadPassiveMaterial(string matName, Color fallbackColor, Color fallbackEmission = default)
    {
        Material src = Resources.Load<Material>("Materials/PassivePlatforms/" + matName);
#if UNITY_EDITOR
        if (src == null)
        {
            src = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"Assets/Resources/Materials/PassivePlatforms/{matName}.mat");
        }
        if (src == null)
        {
            src = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"Assets/0_Common/1_LocalBundles/Materials/PassivePlatforms/{matName}.mat");
        }
#endif
        if (src != null)
        {
            return new Material(src);
        }
        return CreateColorMat(_litShader, fallbackColor, fallbackEmission);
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

            var prevActive = RenderTexture.active;
            RenderTexture.active = _previewRT;
            GL.Clear(true, true, Color.clear);
            RenderTexture.active = prevActive;
        }
        _previewCamera.targetTexture = _previewRT;
        _previewCamera.Render();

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
            var slotRoot = new GameObject($"WorldDioramaSlot_{i}");
            slotRoot.transform.SetParent(_worldRoot.transform, false);

            switch (i)
            {
                case 1: BuildDungeonWorldDiorama(slotRoot.transform); break;
                case 2: BuildNatureWorldDiorama(slotRoot.transform); break;
                case 3: BuildOceanWorldDiorama(slotRoot.transform); break;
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
    // 제 1 세계: 마왕의 성탑 (던전 테마 - 성벽, 어두운 석재, 횃불, 황금 보물 제단)
    // =========================================================================
    private void BuildDungeonWorldDiorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matBronze);

        // 후방 중앙 고대 석조 아치 관문
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_DoorStand", parent, new Vector3(0f, 0.04f, 0.44f), new Vector3(0.22f, 0.22f, 0.22f));
        CreateBox("PortalGlow", parent, new Vector3(0f, 0.46f, 0.44f), new Vector3(0.32f, 0.70f, 0.03f), _matCyanPortal);

        // 좌/우 고딕 석조 기둥 (Pillar_A)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Pillar_A", parent, new Vector3(-0.65f, 0.04f, 0.42f), new Vector3(0.24f, 0.32f, 0.24f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Pillar_A", parent, new Vector3(0.65f, 0.04f, 0.42f), new Vector3(0.24f, 0.32f, 0.24f));

        // 기둥 부착 횃불 (Torch)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(-0.65f, 0.35f, 0.38f), new Vector3(0.32f, 0.32f, 0.32f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(0.65f, 0.35f, 0.38f), new Vector3(0.32f, 0.32f, 0.32f));

        // 전방 중앙 테라스 & 골드 몰딩
        CreateBox("FrontTerrace", parent, new Vector3(0f, 0.12f, -0.15f), new Vector3(1.36f, 0.12f, 0.90f), _matBrickBase);
        CreateBox("TerraceTrim", parent, new Vector3(0f, 0.18f, -0.15f), new Vector3(1.40f, 0.04f, 0.94f), _matGold);

        // 좌/우 특성 룬 발판 (슬라임 도약 & 텔레포트 룬)
        CreateBox("SlimePad", parent, new Vector3(-0.42f, 0.22f, -0.15f), new Vector3(0.38f, 0.08f, 0.38f), _matSlimePad);
        CreateBox("TeleportPad", parent, new Vector3(0.42f, 0.22f, -0.15f), new Vector3(0.38f, 0.08f, 0.38f), _matTeleportPad);

        // 중앙 보물 상자 & 황금빛 회전 크리스탈
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", parent, new Vector3(0f, 0.21f, 0.10f), new Vector3(0.24f, 0.24f, 0.24f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", parent, new Vector3(0f, 0.33f, 0.10f), new Vector3(0.24f, 0.24f, 0.24f), Quaternion.Euler(-25f, 0f, 0f));

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0f, 0.65f, 0.10f), new Vector3(0.24f, 0.24f, 0.24f), Quaternion.Euler(15f, 35f, 15f));
        if (crystal != null) _spinningObjects.Add(crystal.transform);

        // 오크통 장식
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_C", parent, new Vector3(-0.52f, 0.05f, -0.42f), new Vector3(0.34f, 0.34f, 0.34f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_A", parent, new Vector3(0.52f, 0.05f, -0.42f), new Vector3(0.34f, 0.34f, 0.34f));
    }

    // =========================================================================
    // 제 2 세계: 신비의 고대숲 (자연 숲 테마 - 거목, 에메랄드 이끼, 자연 크리스탈)
    // =========================================================================
    private void BuildNatureWorldDiorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matAncientMossStone, _matWoodBark);

        // 녹색 잔디/이끼 덱
        CreateBox("NatureGrassDeck", parent, new Vector3(0f, 0.08f, 0f), new Vector3(1.76f, 0.14f, 1.76f), _matGrassDeck);

        // 좌측 고대 거목
        CreateBox("TreeTrunkL", parent, new Vector3(-0.52f, 0.38f, 0.22f), new Vector3(0.20f, 0.68f, 0.20f), _matWoodBark);
        CreateBox("CanopyL1", parent, new Vector3(-0.52f, 0.75f, 0.22f), new Vector3(0.68f, 0.30f, 0.68f), _matFoliageCanopy);
        CreateBox("CanopyL2", parent, new Vector3(-0.52f, 0.98f, 0.22f), new Vector3(0.44f, 0.22f, 0.44f), _matGrassDeck);

        // 우측 고대 거목
        CreateBox("TreeTrunkR", parent, new Vector3(0.52f, 0.32f, 0.25f), new Vector3(0.18f, 0.58f, 0.18f), _matWoodBark);
        CreateBox("CanopyR1", parent, new Vector3(0.52f, 0.64f, 0.25f), new Vector3(0.60f, 0.26f, 0.60f), _matFoliageCanopy);
        CreateBox("CanopyR2", parent, new Vector3(0.52f, 0.84f, 0.25f), new Vector3(0.38f, 0.20f, 0.38f), _matGrassDeck);

        // 중앙 고대 드루이드 유적 문 (모놀리스)
        CreateBox("MonolithL", parent, new Vector3(-0.25f, 0.30f, 0.05f), new Vector3(0.15f, 0.54f, 0.15f), _matAncientMossStone);
        CreateBox("MonolithR", parent, new Vector3(0.25f, 0.30f, 0.05f), new Vector3(0.15f, 0.54f, 0.15f), _matAncientMossStone);
        CreateBox("Lintel", parent, new Vector3(0f, 0.58f, 0.05f), new Vector3(0.68f, 0.10f, 0.18f), _matAncientMossStone);

        // 중앙 에메랄드 제단
        CreateBox("NatureAltar", parent, new Vector3(0f, 0.17f, 0.05f), new Vector3(0.50f, 0.14f, 0.50f), _matAncientMossStone);
        CreateBox("NatureAltarTrim", parent, new Vector3(0f, 0.24f, 0.05f), new Vector3(0.44f, 0.04f, 0.44f), _matFoliageCanopy);

        // 중앙 회전하는 에메랄드 자연 크리스탈
        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0f, 0.52f, 0.05f), new Vector3(0.24f, 0.24f, 0.24f), Quaternion.Euler(15f, 45f, 15f));
        if (crystal != null)
        {
            var r = crystal.GetComponentInChildren<Renderer>();
            if (r != null) r.material = _matEmeraldCrystal;
            _spinningObjects.Add(crystal.transform);
        }

        // 전방 자연 바위 & 풀숲 디테일
        CreateBox("RockDetail1", parent, new Vector3(-0.48f, 0.15f, -0.38f), new Vector3(0.28f, 0.18f, 0.28f), _matAncientMossStone);
        CreateBox("RockDetail2", parent, new Vector3(0.48f, 0.14f, -0.36f), new Vector3(0.26f, 0.16f, 0.26f), _matAncientMossStone);
        CreateBox("FoliageBush1", parent, new Vector3(-0.32f, 0.18f, -0.42f), new Vector3(0.18f, 0.18f, 0.18f), _matFoliageCanopy);
        CreateBox("FoliageBush2", parent, new Vector3(0.32f, 0.18f, -0.40f), new Vector3(0.18f, 0.18f, 0.18f), _matFoliageCanopy);
    }

    // =========================================================================
    // 제 3 세계: 심연의 침묵해 (바다 테마 - 심연 해저 신전, 수면, 사파이어 크리스탈)
    // =========================================================================
    private void BuildOceanWorldDiorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matAbyssPillar, _matSeafoamTrim);

        // 해저 수면 덱 & 수영장 외곽
        CreateBox("OceanPoolRim", parent, new Vector3(0f, 0.08f, 0f), new Vector3(1.78f, 0.14f, 1.78f), _matAbyssPillar);
        CreateBox("OceanWaterSurface", parent, new Vector3(0f, 0.14f, 0f), new Vector3(1.56f, 0.06f, 1.56f), _matOceanWater);

        // 후방 심연의 침식 기둥들
        CreateBox("OceanPillar1", parent, new Vector3(-0.50f, 0.36f, 0.36f), new Vector3(0.22f, 0.66f, 0.22f), _matAbyssPillar);
        CreateBox("OceanPillar2", parent, new Vector3(0.50f, 0.30f, 0.36f), new Vector3(0.22f, 0.56f, 0.22f), _matAbyssPillar);
        CreateBox("OceanPillarBroken", parent, new Vector3(-0.52f, 0.20f, -0.22f), new Vector3(0.18f, 0.34f, 0.18f), _matAbyssPillar);

        // 중앙 심연의 해저 제단
        CreateBox("SeaAltar", parent, new Vector3(0f, 0.22f, 0.04f), new Vector3(0.54f, 0.16f, 0.54f), _matAbyssPillar);
        CreateBox("SeafoamCrest", parent, new Vector3(0f, 0.31f, 0.04f), new Vector3(0.46f, 0.04f, 0.46f), _matSeafoamTrim);

        // 중앙 회전하는 사파이어 심연 크리스탈
        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0f, 0.62f, 0.04f), new Vector3(0.24f, 0.24f, 0.24f), Quaternion.Euler(15f, 35f, 15f));
        if (crystal != null)
        {
            var r = crystal.GetComponentInChildren<Renderer>();
            if (r != null) r.material = _matSapphireCrystal;
            _spinningObjects.Add(crystal.transform);
        }

        // 전방 아쿠아 도약 디딤돌
        CreateBox("AquaPad1", parent, new Vector3(0.38f, 0.20f, -0.16f), new Vector3(0.34f, 0.08f, 0.34f), _matOceanWater);
        CreateBox("AquaPad2", parent, new Vector3(-0.25f, 0.18f, -0.32f), new Vector3(0.30f, 0.08f, 0.30f), _matSeafoamTrim);
        CreateBox("AquaPad3", parent, new Vector3(0.48f, 0.18f, -0.38f), new Vector3(0.26f, 0.08f, 0.26f), _matAbyssPillar);
    }

    // =========================================================================
    // 1층: 잊혀진 회랑 (슬라임 도약 & 고블린 가속 & 보물 제단)
    // - 제공 카드: Jump (슬라임), Conveyor (고블린), SuperBounce (가고일) 100% 매칭
    // =========================================================================
    private void BuildStage1Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matBronze);

        // 후방 좌측 고대 석조 아치 관문 (시야 가림 방지 Z = +0.46)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_DoorStand", parent, new Vector3(-0.44f, 0.04f, 0.46f), new Vector3(0.19f, 0.19f, 0.19f));
        CreateBox("PortalGlow", parent, new Vector3(-0.44f, 0.42f, 0.46f), new Vector3(0.28f, 0.62f, 0.03f), _matCyanPortal);

        // 전방 좌측 시작 석재 발판
        CreateBox("StartPad", parent, new Vector3(-0.48f, 0.13f, -0.38f), new Vector3(0.48f, 0.12f, 0.46f), _matBrickLight);

        // [1스테이지 핵심 1: 슬라임 도약 발판] (M_Passive_Slime)
        CreateBox("SlimeJumpPad", parent, new Vector3(-0.06f, 0.22f, -0.12f), new Vector3(0.46f, 0.12f, 0.46f), _matSlimePad);
        CreateBox("SlimePadTrim", parent, new Vector3(-0.06f, 0.15f, -0.12f), new Vector3(0.50f, 0.06f, 0.50f), _matBrickBase);

        // [1스테이지 핵심 2: 고블린 돌진 가속 발판] (M_Passive_Goblin)
        CreateBox("ConveyorSpeedPad", parent, new Vector3(0.18f, 0.32f, 0.12f), new Vector3(0.44f, 0.11f, 0.44f), _matConveyorPad);
        CreateBox("ConveyorTrim", parent, new Vector3(0.18f, 0.25f, 0.12f), new Vector3(0.48f, 0.05f, 0.48f), _matBronze);

        // 우측 후방 골인 석재 제단
        CreateBox("GoalAltarPad", parent, new Vector3(0.48f, 0.42f, 0.36f), new Vector3(0.52f, 0.20f, 0.52f), _matBrickLight);
        CreateBox("GoalAltarStep", parent, new Vector3(0.48f, 0.54f, 0.36f), new Vector3(0.44f, 0.04f, 0.44f), _matBrickDark);

        // 골 제단 보물 상자 & 회전 크리스탈
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", parent, new Vector3(0.48f, 0.57f, 0.36f), new Vector3(0.22f, 0.22f, 0.22f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", parent, new Vector3(0.48f, 0.69f, 0.36f), new Vector3(0.22f, 0.22f, 0.22f), Quaternion.Euler(-22f, 0f, 0f));

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0.48f, 0.96f, 0.36f), new Vector3(0.20f, 0.20f, 0.20f), Quaternion.Euler(15f, 35f, 15f));
        if (crystal != null) _spinningObjects.Add(crystal.transform);

        // 장식 오크통 & 횃불
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_C", parent, new Vector3(0.52f, 0.05f, -0.45f), new Vector3(0.34f, 0.34f, 0.34f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(-0.68f, 0.26f, 0.42f), new Vector3(0.32f, 0.32f, 0.32f));
    }

    // =========================================================================
    // 2층: 룬의 디딤돌 (용암 협곡 & 공간 도약 텔레포트 & 대지 가교 다리)
    // - 제공 카드: Teleport (그림자마귀), Bridge (대지정령), Scale (바위골렘) 100% 매칭
    // - 유저 요청: 있지도 않은 고블린 가속 머티리얼 전면 제거, 텔레포트 룬 머티리얼 적용!
    // =========================================================================
    private void BuildStage2Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matGold);

        // 중앙 타오르는 용암 해자 (석재 바닥 위로 선명하게 드러나도록 Y = 0.098 배치)
        CreateBox("LavaMoatRim", parent, new Vector3(0f, 0.08f, 0f), new Vector3(1.56f, 0.04f, 1.56f), _matObsidian);
        CreateBox("LavaMoat", parent, new Vector3(0f, 0.098f, 0f), new Vector3(1.46f, 0.03f, 1.46f), _matLava);

        // 시작 석재 발판
        CreateBox("LavaStepStart", parent, new Vector3(-0.48f, 0.18f, -0.40f), new Vector3(0.46f, 0.16f, 0.46f), _matBrickBase);

        // [2스테이지 핵심 1: 그림자 마귀의 공간 도약(Teleport) 발판] (M_Passive_ShadowFiend 적용)
        CreateBox("TeleportPad", parent, new Vector3(-0.06f, 0.28f, -0.10f), new Vector3(0.48f, 0.12f, 0.48f), _matTeleportPad);
        CreateBox("TeleportRim", parent, new Vector3(-0.06f, 0.21f, -0.10f), new Vector3(0.52f, 0.06f, 0.52f), _matPurpleRoyal);
        // 공간 도약 룬 발광 링
        CreateCylinder("TeleportRuneRing", parent, new Vector3(-0.06f, 0.35f, -0.10f), new Vector3(0.34f, 0.015f, 0.34f), _matCyanPortal);

        // [2스테이지 핵심 2: 대지 정령의 가교 다리(Bridge) 디딤돌] (M_Passive_EarthElemental 적용)
        CreateBox("BridgeStep", parent, new Vector3(0.20f, 0.36f, 0.12f), new Vector3(0.42f, 0.10f, 0.42f), _matBridgePad);
        CreateBox("BridgeTrim", parent, new Vector3(0.20f, 0.30f, 0.12f), new Vector3(0.46f, 0.04f, 0.46f), _matBronze);

        // [2스테이지 핵심 3: 바위 골렘의 거대화(Scale) 골 제단 발판] (M_Passive_RockGolem 적용)
        CreateBox("ScaleGoalPad", parent, new Vector3(0.46f, 0.46f, 0.38f), new Vector3(0.58f, 0.20f, 0.58f), _matScalePad);
        CreateBox("ScaleGoalTrim", parent, new Vector3(0.46f, 0.57f, 0.38f), new Vector3(0.48f, 0.04f, 0.48f), _matBrickLight);

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0.46f, 0.88f, 0.38f), new Vector3(0.20f, 0.20f, 0.20f));
        if (crystal != null) _spinningObjects.Add(crystal.transform);

        // 화염 가마솥 (시야를 가리지 않도록 양측 외곽 배치)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Cauldron", parent, new Vector3(0.50f, 0.11f, -0.42f), new Vector3(0.36f, 0.36f, 0.36f));
        CreateSphere("CauldronFireR", parent, new Vector3(0.50f, 0.29f, -0.42f), new Vector3(0.20f, 0.10f, 0.20f), _matLava);

        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Cauldron", parent, new Vector3(-0.48f, 0.11f, 0.42f), new Vector3(0.34f, 0.34f, 0.34f));
        CreateSphere("CauldronFireL", parent, new Vector3(-0.48f, 0.28f, 0.42f), new Vector3(0.18f, 0.09f, 0.18f), _matLava);
    }

    // =========================================================================
    // 3층: 중력의 균열 (부유 발판 & 대지 가교 & 슈퍼 바운스)
    // - 제공 카드: Float (유령), Bridge (대지정령), SuperBounce (가고일) 100% 매칭
    // =========================================================================
    private void BuildStage3Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matCyanPortal);

        // 후방 좌측 고대 석조 아치 관문
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_DoorStand", parent, new Vector3(-0.44f, 0.04f, 0.46f), new Vector3(0.19f, 0.19f, 0.19f));
        CreateBox("PortalGlow", parent, new Vector3(-0.44f, 0.42f, 0.46f), new Vector3(0.28f, 0.62f, 0.03f), _matCyanPortal);

        // 전방 좌측 시작 석재 발판
        CreateBox("StartPad", parent, new Vector3(-0.48f, 0.14f, -0.38f), new Vector3(0.48f, 0.12f, 0.46f), _matBrickBase);

        // [3스테이지 핵심 1: 유령의 공중 부유(Float) 발판] (M_Passive_Ghost 적용)
        CreateBox("GravityFloatPad", parent, new Vector3(-0.06f, 0.28f, -0.10f), new Vector3(0.46f, 0.12f, 0.46f), _matIcePad);
        CreateBox("GravityPadTrim", parent, new Vector3(-0.06f, 0.20f, -0.10f), new Vector3(0.50f, 0.06f, 0.50f), _matCyanPortal);

        // [3스테이지 핵심 2: 대지 정령의 가교 다리(Bridge) 징검다리] (M_Passive_EarthElemental 적용)
        CreateBox("BridgeStep", parent, new Vector3(0.18f, 0.36f, 0.10f), new Vector3(0.40f, 0.10f, 0.40f), _matBridgePad);

        // [3스테이지 핵심 3: 가고일 슈퍼 바운스(SuperBounce) 도약대] (M_Passive_KingSlime 적용)
        CreateBox("SuperBounceStep", parent, new Vector3(0.38f, 0.46f, 0.24f), new Vector3(0.38f, 0.10f, 0.38f), _matSuperBouncePad);

        // 미니어처 회전 톱날 함정 (인게임 3스테이지 매칭)
        var saw3 = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Sawblade", parent, new Vector3(0.08f, 0.48f, 0.05f), new Vector3(0.30f, 0.30f, 0.30f), Quaternion.Euler(90f, 0f, 0f));
        if (saw3 != null) _spinningObjects.Add(saw3.transform);

        // 우측 후방 골인 석재 제단
        CreateBox("GoalAltarPad", parent, new Vector3(0.54f, 0.54f, 0.42f), new Vector3(0.50f, 0.20f, 0.50f), _matBrickLight);
        CreateBox("GoalAltarStep", parent, new Vector3(0.54f, 0.66f, 0.42f), new Vector3(0.42f, 0.04f, 0.42f), _matBrickDark);

        // 골 제단 보물 상자 & 회전 크리스탈
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", parent, new Vector3(0.54f, 0.69f, 0.42f), new Vector3(0.20f, 0.20f, 0.20f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", parent, new Vector3(0.54f, 0.79f, 0.42f), new Vector3(0.20f, 0.20f, 0.20f), Quaternion.Euler(-22f, 0f, 0f));

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0.54f, 1.04f, 0.42f), new Vector3(0.18f, 0.18f, 0.18f), Quaternion.Euler(15f, 35f, 15f));
        if (crystal != null) _spinningObjects.Add(crystal.transform);

        // 장식 오크통 & 횃불
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_C", parent, new Vector3(0.52f, 0.05f, -0.45f), new Vector3(0.34f, 0.34f, 0.34f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", parent, new Vector3(-0.68f, 0.26f, 0.42f), new Vector3(0.32f, 0.32f, 0.32f));
    }

    // =========================================================================
    // 4층: 마왕의 결투장 (마왕 결투 링 & 정예 수호 몬스터 & 투석기/공간도약)
    // - 제공 카드: Teleport (그림자마귀), Catapult (오우거), Updraft (하피) 100% 매칭
    // =========================================================================
    private void BuildStage4Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matGold);

        // 전방 좌측 시작 석재 발판
        CreateBox("ArenaStartPad", parent, new Vector3(-0.48f, 0.14f, -0.38f), new Vector3(0.48f, 0.12f, 0.46f), _matBrickBase);

        // [4스테이지 핵심 1: 오우거 투석기(Catapult) 도약 사출대] (M_Passive_Ogre 적용)
        CreateBox("CatapultPad", parent, new Vector3(-0.24f, 0.20f, -0.16f), new Vector3(0.40f, 0.10f, 0.40f), _matCatapultPad);

        // 중앙 결투장 단상 (다크 브릭 & 골드 트림)
        CreateBox("ArenaPlatform", parent, new Vector3(0.04f, 0.26f, 0.02f), new Vector3(0.68f, 0.12f, 0.68f), _matBrickDark);
        CreateBox("ArenaGoldTrim", parent, new Vector3(0.04f, 0.18f, 0.02f), new Vector3(0.72f, 0.06f, 0.72f), _matGold);

        // 중앙 결투장 위 정예 순찰 몬스터 (유일한 몬스터 스테이지)
        CreateMiniMob(parent, new Vector3(0.04f, 0.32f, 0.02f));

        // [4스테이지 핵심 2: 그림자 마귀 공간 도약(Teleport) 룬 발판] (M_Passive_ShadowFiend 적용)
        CreateBox("ArenaTeleportPad", parent, new Vector3(0.36f, 0.36f, 0.22f), new Vector3(0.42f, 0.10f, 0.42f), _matTeleportPad);

        // 미니어처 회전 톱날 함정 (인게임 4스테이지 매칭)
        var saw4 = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Sawblade", parent, new Vector3(0.20f, 0.42f, 0.10f), new Vector3(0.30f, 0.30f, 0.30f), Quaternion.Euler(90f, 0f, 0f));
        if (saw4 != null) _spinningObjects.Add(saw4.transform);
        CreateCylinder("ArenaTeleportRune", parent, new Vector3(0.36f, 0.42f, 0.22f), new Vector3(0.30f, 0.015f, 0.30f), _matCyanPortal);

        // 좌측 후방 화염 가마솥
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Cauldron", parent, new Vector3(-0.48f, 0.11f, 0.42f), new Vector3(0.34f, 0.34f, 0.34f));
        CreateSphere("CauldronFire", parent, new Vector3(-0.48f, 0.28f, 0.42f), new Vector3(0.18f, 0.09f, 0.18f), _matLava);

        // 우측 후방 골인 석재 제단
        CreateBox("ArenaGoalPedestal", parent, new Vector3(0.56f, 0.48f, 0.40f), new Vector3(0.50f, 0.20f, 0.50f), _matBrickLight);
        CreateBox("ArenaGoalStep", parent, new Vector3(0.56f, 0.60f, 0.40f), new Vector3(0.42f, 0.04f, 0.42f), _matBrickDark);

        // 골 제단 보물 상자 & 회전 크리스탈
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", parent, new Vector3(0.56f, 0.63f, 0.40f), new Vector3(0.20f, 0.20f, 0.20f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", parent, new Vector3(0.56f, 0.73f, 0.40f), new Vector3(0.20f, 0.20f, 0.20f), Quaternion.Euler(-22f, 0f, 0f));

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0.56f, 0.98f, 0.40f), new Vector3(0.18f, 0.18f, 0.18f), Quaternion.Euler(15f, 35f, 15f));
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
    // 5층: 마왕의 옥좌 (상승 기류 & 공중 부유 & 마왕 옥좌 & 탈출 빛기둥)
    // - 제공 카드: Float (유령), Catapult (오우거), Updraft (하피) 100% 매칭
    // =========================================================================
    private void BuildStage5Diorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matGold);

        // 마왕성 로열 퍼플/골드 카펫
        CreateBox("RoyalCarpetGoldTrim", parent, new Vector3(0f, 0.06f, -0.06f), new Vector3(0.60f, 0.02f, 1.46f), _matGold);
        CreateBox("RoyalCarpet", parent, new Vector3(0f, 0.07f, -0.06f), new Vector3(0.50f, 0.025f, 1.42f), _matPurpleRoyal);

        // [5스테이지 핵심 1: 하피 상승 기류(Updraft) 발판] (M_Passive_Harpy 적용)
        CreateBox("UpdraftStep", parent, new Vector3(-0.46f, 0.16f, -0.36f), new Vector3(0.44f, 0.12f, 0.44f), _matUpdraftPad);
        CreateBox("UpdraftTrim", parent, new Vector3(-0.46f, 0.09f, -0.36f), new Vector3(0.48f, 0.05f, 0.48f), _matGold);

        // [5스테이지 핵심 2: 유령 공중 부유(Float) 디딤돌] (M_Passive_Ghost 적용)
        CreateBox("FloatStep", parent, new Vector3(-0.46f, 0.32f, 0.04f), new Vector3(0.40f, 0.10f, 0.40f), _matIcePad);

        // 후방 좌우 대칭 마왕성 고딕 기둥 2개 & 횃불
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
        if (_previewCamera != null)
        {
            _previewCamera.Render();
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
            if (visible)
            {
                _previewCamera.Render();
            }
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
