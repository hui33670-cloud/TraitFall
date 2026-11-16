using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
#if UNITY_EDITOR
using UnityEditor;
#endif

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
    private readonly List<Light> _disabledExternalLights = new List<Light>();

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
    private Material _matTorchFlame;
    private Material _matTorchFlameCore;
    private Material _matLockedGrayBase;
    private Material _matLockedGrayDark;
    private Material _matLockedGrayLight;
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
        if (!TryBindExistingWorld())
        {
            SetupWorldRootAndCamera();
            BuildStageDioramas();
        }

        int selectedTheme = Mathf.Clamp(PlayerPrefs.GetInt("SelectedTheme", 1), 1, TotalCarouselSlots);
        SetIndexImmediate(selectedTheme);
    }

    /// <summary>에디터에서 캐러셀 3D 미니어처·머티리얼·RenderTexture 에셋을 강제로 다시 생성해 베이크합니다.</summary>
    public void RebuildAndBake()
    {
        _instance = this;
        OnStageChanged = null;
        CreateMaterials();
        SetupWorldRootAndCamera();
        BuildStageDioramas();
        if (_worldRoot != null) _worldRoot.SetActive(true);
        if (_previewCamera != null) _previewCamera.enabled = true;
        SetIndexImmediate(1);
    }

    private bool TryBindExistingWorld()
    {
        var rootTr = transform.Find("CarouselWorldRoot");
        if (rootTr == null) return false;
        _worldRoot = rootTr.gameObject;

        var camTr = rootTr.Find("CarouselPreviewCamera");
        if (camTr == null) return false;
        _previewCamera = camTr.GetComponent<Camera>();
        if (_previewCamera == null) return false;

        _keyLight = rootTr.Find("KeyLight")?.GetComponent<Light>();
        _fillLight = rootTr.Find("FillLight")?.GetComponent<Light>();
        _rimLight = rootTr.Find("RimLight")?.GetComponent<Light>();
        _torchLightL = rootTr.Find("TorchPointLight_L")?.GetComponent<Light>();
        _torchLightR = rootTr.Find("TorchPointLight_R")?.GetComponent<Light>();

        _slots.Clear();
        _spinningObjects.Clear();
        for (int i = 1; i <= TotalCarouselSlots; i++)
        {
            var slotTr = rootTr.Find($"WorldDioramaSlot_{i}");
            if (slotTr == null) return false;

            _slots.Add(new StageDioramaSlot
            {
                index = i,
                rootObj = slotTr.gameObject,
                baseLocalPos = Vector3.zero,
                baseLocalRot = Quaternion.identity,
                idleFloatPhase = i * 1.15f
            });

            foreach (var t in slotTr.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Sawblade" || t.name == "PF_Env_Crystal")
                {
                    _spinningObjects.Add(t);
                }
            }
        }

        _previewCamera.targetTexture = GetRenderTexture();
        return true;
    }

    private void CreateMaterials()
    {
        var litShader = Shader.Find("TraitFall/ToonTextured")
                        ?? Shader.Find("TraitFall/ToonVertexColor")
                        ?? Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Standard")
                        ?? Shader.Find("Mobile/Diffuse")
                        ?? Shader.Find("Unlit/Color");
        _litShader = litShader;

        // 1. 실제 인게임 던전 벽돌 머티리얼 로드/캐시
        Material brickSrc = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
#if UNITY_EDITOR
        if (brickSrc == null)
        {
            brickSrc = AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/M_DungeonBrickPlatform.mat");
        }
#endif
        _matBrickBase = LoadOrCreateCarouselMaterial("M_Carousel_BrickBase", () => brickSrc != null
            ? CreateTiledBrick(brickSrc, new Color(0.78f, 0.76f, 0.88f), 0.65f, 0.65f)
            : CreateColorMat(litShader, new Color(0.42f, 0.40f, 0.38f)));
        _matBrickDark = LoadOrCreateCarouselMaterial("M_Carousel_BrickDark", () => brickSrc != null
            ? CreateTiledBrick(brickSrc, new Color(0.42f, 0.39f, 0.54f), 0.65f, 0.65f)
            : CreateColorMat(litShader, new Color(0.24f, 0.22f, 0.22f)));
        _matBrickLight = LoadOrCreateCarouselMaterial("M_Carousel_BrickLight", () => brickSrc != null
            ? CreateTiledBrick(brickSrc, new Color(0.88f, 0.86f, 0.96f), 0.65f, 0.65f)
            : CreateColorMat(litShader, new Color(0.56f, 0.54f, 0.50f)));
        _matObsidian = LoadOrCreateCarouselMaterial("M_Carousel_Obsidian", () => brickSrc != null
            ? CreateTiledBrick(brickSrc, new Color(0.24f, 0.21f, 0.32f), 0.65f, 0.65f)
            : CreateColorMat(litShader, new Color(0.14f, 0.13f, 0.17f)));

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

        // 3. 금속 / 보석 / 포탈 / 용암 머티리얼 (영구 에셋 로드/저장)
        _matLava = LoadOrCreateCarouselMaterial("M_Carousel_Lava", () =>
        {
            var lavaRes = Resources.Load<Material>("Materials/Lava");
            Material m;
            if (lavaRes != null) m = new Material(lavaRes);
            else
            {
                var lavaShader = Shader.Find("TraitFall/ToonLava");
                m = lavaShader != null
                    ? new Material(lavaShader)
                    : CreateColorMat(litShader, new Color(1.0f, 0.36f, 0.06f), emission: new Color(0.95f, 0.35f, 0.06f) * 1.3f);
            }
            if (m.HasProperty("_Scale")) m.SetFloat("_Scale", 1.65f);
            if (m.HasProperty("_CrustScale")) m.SetFloat("_CrustScale", 1.15f);
            if (m.HasProperty("_BubbleScale")) m.SetFloat("_BubbleScale", 4.2f);
            if (m.HasProperty("_DeepColor")) m.SetColor("_DeepColor", new Color(0.28f, 0.05f, 0.06f, 1f));
            if (m.HasProperty("_MidColor")) m.SetColor("_MidColor", new Color(0.92f, 0.28f, 0.05f, 1f));
            if (m.HasProperty("_HotColor")) m.SetColor("_HotColor", new Color(1.35f, 0.76f, 0.20f, 1f));
            if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", new Color(1.45f, 0.72f, 0.22f, 1f));
            return m;
        });
        _matGold = LoadOrCreateCarouselMaterial("M_Carousel_Gold", () => CreateColorMat(litShader, new Color(0.92f, 0.74f, 0.28f), emission: new Color(0.24f, 0.17f, 0.04f)));
        _matBronze = LoadOrCreateCarouselMaterial("M_Carousel_Bronze", () => CreateColorMat(litShader, new Color(0.56f, 0.40f, 0.22f), emission: new Color(0.10f, 0.06f, 0.02f)));
        _matCyanPortal = LoadOrCreateCarouselMaterial("M_Carousel_CyanPortal", () => CreateColorMat(litShader, new Color(0.22f, 0.82f, 0.98f), emission: new Color(0.16f, 0.58f, 0.85f) * 1.2f));
        _matPurpleRoyal = LoadOrCreateCarouselMaterial("M_Carousel_PurpleRoyal", () => CreateColorMat(litShader, new Color(0.50f, 0.16f, 0.65f), emission: new Color(0.20f, 0.06f, 0.32f)));
        _matWood = Resources.Load<Material>("Materials/Mat_Mini6_WoodSign") ?? LoadOrCreateCarouselMaterial("M_Carousel_Wood", () => CreateColorMat(litShader, new Color(0.52f, 0.35f, 0.20f)));
        _matYellowCrane = Resources.Load<Material>("Materials/Mat_Mini6_YellowCrane") ?? LoadOrCreateCarouselMaterial("M_Carousel_YellowCrane", () => CreateColorMat(litShader, new Color(0.92f, 0.72f, 0.15f)));
        _matDarkMetal = Resources.Load<Material>("Materials/Mat_Mini6_DarkMetal") ?? LoadOrCreateCarouselMaterial("M_Carousel_DarkMetal", () => CreateColorMat(litShader, new Color(0.20f, 0.21f, 0.25f)));

        // 4. 자연(숲) 및 바다(심연) 테마 머티리얼
        _matGrassDeck = LoadOrCreateCarouselMaterial("M_Carousel_GrassDeck", () => CreateColorMat(litShader, new Color(0.20f, 0.65f, 0.28f)));
        _matWoodBark = LoadOrCreateCarouselMaterial("M_Carousel_WoodBark", () => CreateColorMat(litShader, new Color(0.38f, 0.25f, 0.14f)));
        _matFoliageCanopy = LoadOrCreateCarouselMaterial("M_Carousel_FoliageCanopy", () => CreateColorMat(litShader, new Color(0.25f, 0.78f, 0.32f)));
        _matEmeraldCrystal = LoadOrCreateCarouselMaterial("M_Carousel_EmeraldCrystal", () => CreateColorMat(litShader, new Color(0.20f, 0.95f, 0.55f), emission: new Color(0.15f, 0.85f, 0.45f) * 1.5f));
        _matAncientMossStone = LoadOrCreateCarouselMaterial("M_Carousel_AncientMossStone", () => CreateColorMat(litShader, new Color(0.35f, 0.45f, 0.32f)));
        _matOceanWater = LoadOrCreateCarouselMaterial("M_Carousel_OceanWater", () => CreateColorMat(litShader, new Color(0.12f, 0.48f, 0.82f), emission: new Color(0.06f, 0.28f, 0.55f) * 1.3f));
        _matSapphireCrystal = LoadOrCreateCarouselMaterial("M_Carousel_SapphireCrystal", () => CreateColorMat(litShader, new Color(0.22f, 0.78f, 1.0f), emission: new Color(0.15f, 0.65f, 0.98f) * 1.8f));
        _matAbyssPillar = LoadOrCreateCarouselMaterial("M_Carousel_AbyssPillar", () => CreateColorMat(litShader, new Color(0.24f, 0.38f, 0.48f)));
        _matSeafoamTrim = LoadOrCreateCarouselMaterial("M_Carousel_SeafoamTrim", () => CreateColorMat(litShader, new Color(0.55f, 0.88f, 0.92f)));

        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? litShader;
        _matTorchFlame = LoadOrCreateCarouselMaterial("M_Carousel_TorchFlame", () => CreateColorMat(unlitShader, new Color(1.0f, 0.68f, 0.16f, 1f), new Color(1.55f, 0.65f, 0.12f, 1f)));
        _matTorchFlameCore = LoadOrCreateCarouselMaterial("M_Carousel_TorchFlameCore", () => CreateColorMat(unlitShader, new Color(1.0f, 0.94f, 0.55f, 1f), new Color(1.9f, 1.35f, 0.45f, 1f)));

        // 5. 잠금(개발중) 월드 전용 회색 석재 머티리얼 3종 (명도 대비만 유지한 무채색 실루엣)
        _matLockedGrayBase = LoadOrCreateCarouselMaterial("M_Carousel_LockedGrayBase", () => CreateLockedGrayMat(litShader, new Color(0.46f, 0.47f, 0.50f), new Color(0.25f, 0.26f, 0.29f)));
        _matLockedGrayDark = LoadOrCreateCarouselMaterial("M_Carousel_LockedGrayDark", () => CreateLockedGrayMat(litShader, new Color(0.30f, 0.31f, 0.34f), new Color(0.16f, 0.17f, 0.20f)));
        _matLockedGrayLight = LoadOrCreateCarouselMaterial("M_Carousel_LockedGrayLight", () => CreateLockedGrayMat(litShader, new Color(0.62f, 0.63f, 0.67f), new Color(0.34f, 0.35f, 0.39f)));
    }

    private static Material CreateLockedGrayMat(Shader s, Color baseColor, Color shadowColor)
    {
        var m = new Material(s);
        m.color = baseColor;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
        if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", shadowColor);
        if (m.HasProperty("_UseVertexColor")) m.SetFloat("_UseVertexColor", 0f);
        m.DisableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
        if (m.HasProperty("_EmissionStrength")) m.SetFloat("_EmissionStrength", 0f);
        return m;
    }

    private const string CarouselResourceDir = "Materials/Lobby3D/";

    private static Material LoadOrCreateCarouselMaterial(string assetName, Func<Material> factory)
    {
        var loaded = Resources.Load<Material>(CarouselResourceDir + assetName);
        if (loaded != null) return loaded;

        var mat = factory();
        if (mat == null) return null;
        mat.name = assetName;
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            EnsureLobbyAssetFolder();
            string path = "Assets/Resources/" + CarouselResourceDir + assetName + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            AssetDatabase.CreateAsset(mat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path) ?? mat;
        }
#endif
        return mat;
    }

#if UNITY_EDITOR
    private static void EnsureLobbyAssetFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Materials"))
            AssetDatabase.CreateFolder("Assets/Resources", "Materials");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Materials/Lobby3D"))
            AssetDatabase.CreateFolder("Assets/Resources/Materials", "Lobby3D");
    }
#endif

    private Material LoadPassiveMaterial(string matName, Color fallbackColor, Color fallbackEmission = default)
    {
        Material src = Resources.Load<Material>("Materials/PassivePlatforms/" + matName);
#if UNITY_EDITOR
        if (src == null)
        {
            src = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Resources/Materials/PassivePlatforms/{matName}.mat");
        }
        if (src == null)
        {
            src = AssetDatabase.LoadAssetAtPath<Material>($"Assets/0_Common/1_LocalBundles/Materials/PassivePlatforms/{matName}.mat");
        }
#endif
        if (src != null)
        {
            return src;
        }
        return CreateColorMat(_litShader, fallbackColor, fallbackEmission);
    }

    private Material CreateTiledBrick(Material src, Color tint, float tileX, float tileY)
    {
        var m = new Material(src);
        m.color = tint;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
        if (m.HasProperty("_Tint")) m.SetColor("_Tint", tint);
        if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", new Color(0.38f, 0.32f, 0.56f, 1f));
        if (m.HasProperty("_TopTile")) m.SetFloat("_TopTile", Mathf.Max(0.25f, tileX));
        if (m.HasProperty("_SideTile")) m.SetFloat("_SideTile", Mathf.Max(0.25f, tileY));
        return m;
    }

    private Material CreateColorMat(Shader s, Color color, Color? emission = null)
    {
        var m = new Material(s);
        m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", new Color(0.38f, 0.32f, 0.56f, 1f));
        if (m.HasProperty("_UseVertexColor")) m.SetFloat("_UseVertexColor", 0f);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            if (m.HasProperty("_EmissionStrength")) m.SetFloat("_EmissionStrength", 1f);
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
            child.SetActive(false);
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

        _previewCamera.targetTexture = GetRenderTexture();
        _previewCamera.Render();

        // 2. 조명 시스템: Title3D 배경과 Directional Light 간섭을 물리적으로 차단하기 위해 유한 범위 Point Light 사용
        var keyObj = new GameObject("KeyLight", typeof(Light));
        keyObj.transform.SetParent(_worldRoot.transform, false);
        keyObj.transform.localPosition = new Vector3(2.2f, 3.6f, -2.8f);
        _keyLight = keyObj.GetComponent<Light>();
        _keyLight.type = LightType.Point;
        _keyLight.range = 12f;
        _keyLight.color = new Color(0.76f, 0.80f, 0.98f);
        _keyLight.intensity = 1.15f;
        _keyLight.shadows = LightShadows.None;

        var fillObj = new GameObject("FillLight", typeof(Light));
        fillObj.transform.SetParent(_worldRoot.transform, false);
        fillObj.transform.localPosition = new Vector3(-2.6f, 2.4f, -2.0f);
        _fillLight = fillObj.GetComponent<Light>();
        _fillLight.type = LightType.Point;
        _fillLight.range = 10f;
        _fillLight.color = new Color(0.48f, 0.42f, 0.76f);
        _fillLight.intensity = 0.65f;
        _fillLight.shadows = LightShadows.None;

        var rimObj = new GameObject("RimLight", typeof(Light));
        rimObj.transform.SetParent(_worldRoot.transform, false);
        rimObj.transform.localPosition = new Vector3(0f, 2.8f, 2.6f);
        _rimLight = rimObj.GetComponent<Light>();
        _rimLight.type = LightType.Point;
        _rimLight.range = 10f;
        _rimLight.color = new Color(0.62f, 0.74f, 1.0f);
        _rimLight.intensity = 0.55f;
        _rimLight.shadows = LightShadows.None;

        var torchLObj = new GameObject("TorchPointLight_L", typeof(Light));
        torchLObj.transform.SetParent(_worldRoot.transform, false);
        torchLObj.transform.localPosition = new Vector3(-0.52f, 0.62f, 0.16f);
        _torchLightL = torchLObj.GetComponent<Light>();
        _torchLightL.type = LightType.Point;
        _torchLightL.color = new Color(1.0f, 0.56f, 0.18f);
        _torchLightL.range = 1.4f;
        _torchLightL.intensity = 0.75f;
        _torchLightL.shadows = LightShadows.None;

        var torchRObj = new GameObject("TorchPointLight_R", typeof(Light));
        torchRObj.transform.SetParent(_worldRoot.transform, false);
        torchRObj.transform.localPosition = new Vector3(0.52f, 0.62f, 0.16f);
        _torchLightR = torchRObj.GetComponent<Light>();
        _torchLightR.type = LightType.Point;
        _torchLightR.color = new Color(1.0f, 0.56f, 0.18f);
        _torchLightR.range = 1.4f;
        _torchLightR.intensity = 0.75f;
        _torchLightR.shadows = LightShadows.None;
    }

    public RenderTexture GetRenderTexture()
    {
        if (_previewRT == null)
        {
            _previewRT = Resources.Load<RenderTexture>(CarouselResourceDir + "RT_StageCarouselPreview");
        }
        if (_previewRT == null)
        {
            _previewRT = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32)
            {
                name = "RT_StageCarouselPreview",
                antiAliasing = 2
            };
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                EnsureLobbyAssetFolder();
                string rtPath = "Assets/Resources/" + CarouselResourceDir + "RT_StageCarouselPreview.renderTexture";
                var existingRt = AssetDatabase.LoadAssetAtPath<RenderTexture>(rtPath);
                if (existingRt == null)
                {
                    _previewRT.Create();
                    AssetDatabase.CreateAsset(_previewRT, rtPath);
                }
                _previewRT = AssetDatabase.LoadAssetAtPath<RenderTexture>(rtPath) ?? _previewRT;
            }
#endif
        }
        if (_previewRT != null && !_previewRT.IsCreated())
        {
            _previewRT.Create();
            var prevActive = RenderTexture.active;
            RenderTexture.active = _previewRT;
            GL.Clear(true, true, Color.clear);
            RenderTexture.active = prevActive;
        }
        if (_previewCamera != null) _previewCamera.targetTexture = _previewRT;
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
                case 2:
                    BuildNatureWorldDiorama(slotRoot.transform);
                    ApplyLockedGrayMaterials(slotRoot.transform);
                    break;
                case 3:
                    BuildOceanWorldDiorama(slotRoot.transform);
                    ApplyLockedGrayMaterials(slotRoot.transform);
                    break;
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

        // 1) 상단 인게임 벽돌 질감(M_DungeonBrickPlatform) 데크
        CreateBox("Deck", baseRoot.transform, new Vector3(0f, 0f, 0f), new Vector3(1.82f, 0.14f, 1.82f), _matBrickBase);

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
        private GameObject InstantiateDungeonChest(Transform parent, Vector3 bottomPos, Vector3 scale)
    {
        var bottom = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", parent, bottomPos, scale);
        Vector3 topPos = new Vector3(bottomPos.x, bottomPos.y + 0.52f * scale.y, bottomPos.z - 0.39f * scale.z);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", parent, topPos, scale, Quaternion.identity);
        return bottom;
    }

    private void BuildDungeonWorldDiorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matObsidian, _matBrickDark);

        // 1. 전방~중반 타오르는 용암 해자 (후방 제단 및 외곽 모서리 기둥과 바운딩 박스 분리)
        CreateBox("LavaMoatRim", parent, new Vector3(0f, 0.075f, -0.18f), new Vector3(1.52f, 0.024f, 0.84f), _matObsidian);
        CreateBox("LavaMoat", parent, new Vector3(0f, 0.088f, -0.18f), new Vector3(1.42f, 0.024f, 0.74f), _matLava);

        // 2. 용암 위 3단 징검다리 코스 (상호 0.08m 이상 간격 유지)
        CreateBox("Step1_Base", parent, new Vector3(-0.48f, 0.14f, -0.32f), new Vector3(0.38f, 0.14f, 0.34f), _matBrickLight);
        CreateBox("Step1_SlimePad", parent, new Vector3(-0.48f, 0.22f, -0.32f), new Vector3(0.32f, 0.03f, 0.28f), _matSlimePad);

        CreateBox("Step2_Base", parent, new Vector3(0f, 0.18f, -0.12f), new Vector3(0.42f, 0.18f, 0.34f), _matBrickBase);
        var saw = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Sawblade", parent, new Vector3(0f, 0.29f, -0.12f), new Vector3(0.20f, 0.20f, 0.20f), Quaternion.identity);
        if (saw != null) _spinningObjects.Add(saw.transform);

        CreateBox("Step3_Base", parent, new Vector3(0.48f, 0.22f, 0.06f), new Vector3(0.38f, 0.20f, 0.34f), _matBrickBase);
        CreateBox("Step3_BridgePad", parent, new Vector3(0.48f, 0.33f, 0.06f), new Vector3(0.32f, 0.03f, 0.28f), _matBridgePad);

        // 3. 후방 성탑 제단 (용암 해자 Z <= +0.24 와 완전히 분리된 Z = 0.32 .. 0.78 구간)
        CreateBox("RearSanctuaryDeck", parent, new Vector3(0f, 0.15f, 0.55f), new Vector3(1.56f, 0.16f, 0.46f), _matBrickBase);
        CreateBox("SanctuaryCenterStep", parent, new Vector3(0f, 0.26f, 0.56f), new Vector3(0.68f, 0.06f, 0.34f), _matBrickDark);

        // 4. 좌·우 고딕 기둥 + 전면 횃불 (제단 중앙 단차와 X 간격 확보)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(-0.56f, 0.23f, 0.56f), new Vector3(0.15f, 0.18f, 0.15f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", parent, new Vector3(0.56f, 0.23f, 0.56f), new Vector3(0.15f, 0.18f, 0.15f));

        BuildMiniTorch(parent, new Vector3(-0.56f, 0.56f, 0.42f));
        BuildMiniTorch(parent, new Vector3(0.56f, 0.56f, 0.42f));

        // 5. 제단 중앙 보물 상자 & 상단 부유 크리스탈
        InstantiateDungeonChest(parent, new Vector3(0f, 0.29f, 0.56f), new Vector3(0.20f, 0.20f, 0.20f));
        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0f, 0.72f, 0.56f), new Vector3(0.14f, 0.22f, 0.14f), Quaternion.identity);
        if (crystal != null)
        {
            var r = crystal.GetComponentInChildren<Renderer>();
            if (r != null) r.sharedMaterial = _matGold;
            _spinningObjects.Add(crystal.transform);
        }
    }

    private void ApplyLockedGrayMaterials(Transform slotRoot)
    {
        if (slotRoot == null) return;
        foreach (var renderer in slotRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null) continue;
            string n = renderer.gameObject.name;
            Material[] current = renderer.sharedMaterials;
            if (current == null || current.Length == 0) continue;

            Material chosen = SelectLockedGrayMaterial(n, current[0] != null ? current[0].name : string.Empty);
            Material[] replaced = new Material[current.Length];
            for (int i = 0; i < replaced.Length; i++)
            {
                replaced[i] = chosen;
            }
            renderer.sharedMaterials = replaced;
        }
    }

    private Material SelectLockedGrayMaterial(string objName, string srcMatName)
    {
        string lowerObj = (objName ?? string.Empty).ToLowerInvariant();
        string key = lowerObj + " " + (srcMatName ?? string.Empty).ToLowerInvariant();

        if (key.Contains("crystal") || key.Contains("light") || key.Contains("trim") ||
            key.Contains("crest") || key.Contains("cap") || key.Contains("seafoam") ||
            key.Contains("canopy") || key.Contains("pad") || key.Contains("flame") ||
            key.Contains("lintel") || key.Contains("bush"))
        {
            return _matLockedGrayLight;
        }
        if (key.Contains("dark") || key.Contains("obsidian") ||
            lowerObj.Contains("rim_") || lowerObj.EndsWith("rim") ||
            key.Contains("bark") || key.Contains("under") || key.Contains("trunk") || key.Contains("pillar"))
        {
            return _matLockedGrayDark;
        }
        return _matLockedGrayBase;
    }

    private void BuildMiniTorch(Transform parent, Vector3 localPos)
    {
        var anchor = new GameObject("MiniTorch");
        anchor.transform.SetParent(parent, false);
        anchor.transform.localPosition = localPos;
        anchor.transform.localRotation = Quaternion.Euler(6f, 180f, 0f);

        var torch = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", anchor.transform, Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f));
        Transform fireRoot = (torch != null ? torch.transform.Find("Fire_Effect") : null) ?? anchor.transform;

        CreateSphere("EmberCoal_Core", fireRoot, new Vector3(0f, 0.02f, 0f), new Vector3(0.22f, 0.16f, 0.22f), _matTorchFlame);
        CreateSphere("EmberFlame_Tip", fireRoot, new Vector3(0f, 0.16f, 0f), new Vector3(0.16f, 0.30f, 0.16f), _matTorchFlame);
        CreateSphere("EmberFlame_Inner", fireRoot, new Vector3(0f, 0.12f, -0.02f), new Vector3(0.10f, 0.20f, 0.10f), _matTorchFlameCore);
    }


    // =========================================================================
    // 제 2 세계: 신비의 고대숲 (잠금 월드 — 회색 석재 머티리얼 적용 & 비겹침 배치)
    // =========================================================================
    private void BuildNatureWorldDiorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matAncientMossStone, _matWoodBark);

        // 잔디/이끼 덱 (모서리 기둥 X/Z ±0.83 안쪽인 ±0.82로 배치)
        CreateBox("NatureGrassDeck", parent, new Vector3(0f, 0.09f, 0f), new Vector3(1.64f, 0.10f, 1.64f), _matGrassDeck);

        // 후방 고대 드루이드 유적 문 (중앙 제단 Z=0.00과 완전히 분리된 Z=0.48)
        CreateBox("MonolithL", parent, new Vector3(-0.28f, 0.36f, 0.48f), new Vector3(0.14f, 0.44f, 0.14f), _matAncientMossStone);
        CreateBox("MonolithR", parent, new Vector3(0.28f, 0.36f, 0.48f), new Vector3(0.14f, 0.44f, 0.14f), _matAncientMossStone);
        CreateBox("Lintel", parent, new Vector3(0f, 0.62f, 0.48f), new Vector3(0.68f, 0.09f, 0.18f), _matAncientMossStone);

        // 좌측 고대 거목 (유적 문 및 모서리와 간격 확보)
        CreateBox("TreeTrunkL", parent, new Vector3(-0.60f, 0.38f, 0.22f), new Vector3(0.16f, 0.50f, 0.16f), _matWoodBark);
        CreateBox("CanopyL1", parent, new Vector3(-0.60f, 0.68f, 0.22f), new Vector3(0.42f, 0.22f, 0.42f), _matFoliageCanopy);
        CreateBox("CanopyL2", parent, new Vector3(-0.60f, 0.85f, 0.22f), new Vector3(0.28f, 0.14f, 0.28f), _matGrassDeck);

        // 우측 고대 거목
        CreateBox("TreeTrunkR", parent, new Vector3(0.60f, 0.34f, 0.22f), new Vector3(0.15f, 0.42f, 0.15f), _matWoodBark);
        CreateBox("CanopyR1", parent, new Vector3(0.60f, 0.59f, 0.22f), new Vector3(0.40f, 0.20f, 0.40f), _matFoliageCanopy);
        CreateBox("CanopyR2", parent, new Vector3(0.60f, 0.74f, 0.22f), new Vector3(0.26f, 0.14f, 0.26f), _matGrassDeck);

        // 중앙 에메랄드 제단 & 부유 크리스탈 (Z = 0.00)
        CreateBox("NatureAltar", parent, new Vector3(0f, 0.19f, 0f), new Vector3(0.46f, 0.10f, 0.46f), _matAncientMossStone);
        CreateBox("NatureAltarTrim", parent, new Vector3(0f, 0.25f, 0f), new Vector3(0.38f, 0.03f, 0.38f), _matFoliageCanopy);

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0f, 0.52f, 0f), new Vector3(0.15f, 0.22f, 0.15f), Quaternion.identity);
        if (crystal != null)
        {
            var r = crystal.GetComponentInChildren<Renderer>();
            if (r != null) r.sharedMaterial = _matEmeraldCrystal;
            _spinningObjects.Add(crystal.transform);
        }

        // 전방 자연 바위 & 풀숲 디테일 (Z = -0.40)
        CreateBox("RockDetail1", parent, new Vector3(-0.44f, 0.19f, -0.40f), new Vector3(0.24f, 0.12f, 0.24f), _matAncientMossStone);
        CreateBox("RockDetail2", parent, new Vector3(0.44f, 0.18f, -0.38f), new Vector3(0.22f, 0.10f, 0.22f), _matAncientMossStone);
        CreateBox("FoliageBush1", parent, new Vector3(-0.18f, 0.18f, -0.42f), new Vector3(0.16f, 0.10f, 0.16f), _matFoliageCanopy);
        CreateBox("FoliageBush2", parent, new Vector3(0.18f, 0.18f, -0.42f), new Vector3(0.16f, 0.10f, 0.16f), _matFoliageCanopy);
    }

    // =========================================================================
    // 제 3 세계: 심연의 침묵해 (잠금 월드 — 회색 석재 머티리얼 적용 & 비겹침 배치)
    // =========================================================================
    private void BuildOceanWorldDiorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matAbyssPillar, _matSeafoamTrim);

        // 해저 수면 덱 & 외곽
        CreateBox("OceanPoolRim", parent, new Vector3(0f, 0.09f, 0f), new Vector3(1.64f, 0.09f, 1.64f), _matAbyssPillar);
        CreateBox("OceanWaterSurface", parent, new Vector3(0f, 0.125f, 0f), new Vector3(1.44f, 0.04f, 1.44f), _matOceanWater);

        // 후방 심연의 침식 기둥들 (Z = 0.46)
        CreateBox("OceanPillar1", parent, new Vector3(-0.52f, 0.38f, 0.46f), new Vector3(0.20f, 0.52f, 0.20f), _matAbyssPillar);
        CreateBox("OceanPillar2", parent, new Vector3(0.52f, 0.34f, 0.46f), new Vector3(0.20f, 0.44f, 0.20f), _matAbyssPillar);
        CreateBox("OceanPillarBroken", parent, new Vector3(-0.54f, 0.21f, -0.06f), new Vector3(0.16f, 0.22f, 0.16f), _matAbyssPillar);

        // 중앙 심연의 해저 제단 & 부유 크리스탈 (Z = 0.06)
        CreateBox("SeaAltar", parent, new Vector3(0f, 0.20f, 0.06f), new Vector3(0.50f, 0.12f, 0.50f), _matAbyssPillar);
        CreateBox("SeafoamCrest", parent, new Vector3(0f, 0.275f, 0.06f), new Vector3(0.40f, 0.03f, 0.40f), _matSeafoamTrim);

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0f, 0.54f, 0.06f), new Vector3(0.15f, 0.22f, 0.15f), Quaternion.identity);
        if (crystal != null)
        {
            var r = crystal.GetComponentInChildren<Renderer>();
            if (r != null) r.sharedMaterial = _matSapphireCrystal;
            _spinningObjects.Add(crystal.transform);
        }

        // 전방 아쿠아 도약 디딤돌 3개 (Z = -0.36)
        CreateBox("AquaPad1", parent, new Vector3(-0.44f, 0.17f, -0.34f), new Vector3(0.28f, 0.07f, 0.28f), _matOceanWater);
        CreateBox("AquaPad2", parent, new Vector3(0f, 0.19f, -0.36f), new Vector3(0.28f, 0.09f, 0.28f), _matSeafoamTrim);
        CreateBox("AquaPad3", parent, new Vector3(0.44f, 0.17f, -0.34f), new Vector3(0.28f, 0.07f, 0.28f), _matAbyssPillar);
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
        InstantiateDungeonChest(parent, new Vector3(0.48f, 0.57f, 0.36f), new Vector3(0.22f, 0.22f, 0.22f));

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
        InstantiateDungeonChest(parent, new Vector3(0.54f, 0.69f, 0.42f), new Vector3(0.20f, 0.20f, 0.20f));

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
        InstantiateDungeonChest(parent, new Vector3(0.56f, 0.63f, 0.40f), new Vector3(0.20f, 0.20f, 0.20f));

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
        InstantiateDungeonChest(parent, new Vector3(-0.36f, 0.19f, 0.20f), new Vector3(0.20f, 0.20f, 0.20f));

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
        InstantiateDungeonChest(parent, new Vector3(0.44f, 0.06f, -0.22f), new Vector3(0.22f, 0.22f, 0.22f));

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

        HSoundMng.PlayEffect(SoundClipNames.ScrollSound);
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
        if (_previewCamera != null && _previewCamera.gameObject.activeInHierarchy)
        {
            _previewCamera.Render();
        }
    }

    private void AnimateSlotsToPositions()
    {
        float spacing = 14.0f;
        float centerYOffset = 0.08f;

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
        SyncLightsForCurrentWorld();
    }

    private void UpdateSlotTransformsImmediate()
    {
        float spacing = 14.0f;
        float centerYOffset = 0.08f;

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
        SyncLightsForCurrentWorld();
    }

    private void SyncLightsForCurrentWorld()
    {
        bool isPlayableWorld = (_currentIndex == 1);
        if (_torchLightL != null) _torchLightL.enabled = isPlayableWorld;
        if (_torchLightR != null) _torchLightR.enabled = isPlayableWorld;

        if (_keyLight != null)
        {
            _keyLight.color = isPlayableWorld ? new Color(0.76f, 0.80f, 0.98f) : new Color(0.86f, 0.88f, 0.92f);
            _keyLight.intensity = isPlayableWorld ? 1.15f : 1.05f;
        }
        if (_fillLight != null)
        {
            _fillLight.color = isPlayableWorld ? new Color(0.48f, 0.42f, 0.76f) : new Color(0.58f, 0.60f, 0.65f);
            _fillLight.intensity = isPlayableWorld ? 0.65f : 0.72f;
        }
        if (_rimLight != null)
        {
            _rimLight.color = isPlayableWorld ? new Color(0.62f, 0.74f, 1.0f) : new Color(0.74f, 0.76f, 0.80f);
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
                if (tr.name == "Sawblade")
                {
                    tr.Rotate(0f, 0f, -140f * dt, Space.Self);
                }
                else
                {
                    tr.Rotate(0f, 48f * dt, 0f, Space.World);
                }
            }
        }
    }

    public void SetVisible(bool visible)
    {
        if (_worldRoot != null)
        {
            _worldRoot.SetActive(visible);
        }
        SuppressExternalDirectionalLights(visible);
        if (_previewCamera != null)
        {
            _previewCamera.enabled = visible;
            if (visible)
            {
                _previewCamera.Render();
            }
        }
    }

    private void SuppressExternalDirectionalLights(bool suppress)
    {
        if (suppress)
        {
            var allLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var titleRenderer = HDungeonTitle3DTorchRenderer.Instance;
            foreach (var l in allLights)
            {
                if (l == null || l.type != LightType.Directional || !l.enabled) continue;
                bool isOwnLight = (_worldRoot != null && l.transform.IsChildOf(_worldRoot.transform)) ||
                                  l.transform.IsChildOf(transform);
                bool isTitleLight = l.name == "TitleKeyDirectionalLight" ||
                                    (titleRenderer != null &&
                                     ((titleRenderer.WorldRoot != null && l.transform.IsChildOf(titleRenderer.WorldRoot.transform)) ||
                                      l.transform.IsChildOf(titleRenderer.transform)));
                bool isStormLight = l.name == "LightningFlashLight" ||
                                    l.transform.root.name.Contains("StormAbyss");
                if (!isOwnLight && !isTitleLight && !isStormLight)
                {
                    l.enabled = false;
                    if (!_disabledExternalLights.Contains(l)) _disabledExternalLights.Add(l);
                }
            }
        }
        else
        {
            var titleRenderer = HDungeonTitle3DTorchRenderer.Instance;
            bool isTitleActive = titleRenderer != null && titleRenderer.WorldRoot != null && titleRenderer.WorldRoot.activeInHierarchy;
            if (!isTitleActive)
            {
                for (int i = 0; i < _disabledExternalLights.Count; i++)
                {
                    if (_disabledExternalLights[i] != null) _disabledExternalLights[i].enabled = true;
                }
            }
            _disabledExternalLights.Clear();
        }
    }

    private void OnDestroy()
    {
        SuppressExternalDirectionalLights(false);
        if (_previewCamera != null)
        {
            _previewCamera.targetTexture = null;
        }
        if (_previewRT != null)
        {
#if UNITY_EDITOR
            bool isAsset = AssetDatabase.Contains(_previewRT);
            if (!isAsset)
            {
                if (RenderTexture.active == _previewRT) RenderTexture.active = null;
                _previewRT.Release();
                DestroyImmediate(_previewRT);
            }
#endif
            _previewRT = null;
        }
        if (_worldRoot != null && Application.isPlaying)
        {
            Destroy(_worldRoot);
        }
    }
}
