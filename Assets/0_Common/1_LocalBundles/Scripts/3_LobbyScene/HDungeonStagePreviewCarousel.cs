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
    private readonly List<Material> _runtimeAllocatedMaterials = new List<Material>();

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
            if (i == 1 && slotTr.Find("AssetDiorama_v2") == null) return false;
            if (i == 2 && slotTr.Find("NatureGrassDeck") == null) return false;
            if (i == 3 && slotTr.Find("OceanWaterSurface") == null) return false;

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
                if (t.gameObject.isStatic) return false;
                if (t.name == "Sawblade" || t.name == "PF_Env_Crystal" || t.name == "CitadelCrownGem")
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
            ? CreateTiledBrick(brickSrc, new Color(0.68f, 0.70f, 0.88f), 0.65f, 0.65f)
            : CreateColorMat(litShader, new Color(0.42f, 0.40f, 0.48f)),
            m => ApplyBrickTuning(m, new Color(0.68f, 0.70f, 0.88f), 0.65f, 0.65f));
        _matBrickDark = LoadOrCreateCarouselMaterial("M_Carousel_BrickDark", () => brickSrc != null
            ? CreateTiledBrick(brickSrc, new Color(0.38f, 0.37f, 0.54f), 0.65f, 0.65f)
            : CreateColorMat(litShader, new Color(0.24f, 0.22f, 0.30f)),
            m => ApplyBrickTuning(m, new Color(0.38f, 0.37f, 0.54f), 0.65f, 0.65f));
        _matBrickLight = LoadOrCreateCarouselMaterial("M_Carousel_BrickLight", () => brickSrc != null
            ? CreateTiledBrick(brickSrc, new Color(0.84f, 0.85f, 0.96f), 0.65f, 0.65f)
            : CreateColorMat(litShader, new Color(0.56f, 0.54f, 0.62f)),
            m => ApplyBrickTuning(m, new Color(0.84f, 0.85f, 0.96f), 0.65f, 0.65f));
        _matObsidian = LoadOrCreateCarouselMaterial("M_Carousel_Obsidian", () => brickSrc != null
            ? CreateTiledBrick(brickSrc, new Color(0.22f, 0.20f, 0.32f), 0.65f, 0.65f)
            : CreateColorMat(litShader, new Color(0.14f, 0.13f, 0.19f)),
            m => ApplyBrickTuning(m, new Color(0.22f, 0.20f, 0.32f), 0.65f, 0.65f));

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
            ApplyCarouselLavaTuning(m);
            return m;
        }, ApplyCarouselLavaTuning);
        _matGold = LoadOrCreateCarouselMaterial("M_Carousel_Gold", () => CreateColorMat(litShader, new Color(0.92f, 0.74f, 0.28f), emission: new Color(0.24f, 0.17f, 0.04f)));
        _matBronze = LoadOrCreateCarouselMaterial("M_Carousel_Bronze", () => CreateColorMat(litShader, new Color(0.56f, 0.40f, 0.22f), emission: new Color(0.10f, 0.06f, 0.02f)));
        _matCyanPortal = LoadOrCreateCarouselMaterial("M_Carousel_CyanPortal", () => CreateColorMat(litShader, new Color(0.22f, 0.82f, 0.98f), emission: new Color(0.16f, 0.58f, 0.85f) * 1.2f));
        _matPurpleRoyal = LoadOrCreateCarouselMaterial("M_Carousel_PurpleRoyal", () => CreateColorMat(litShader, new Color(0.28f, 0.10f, 0.48f), emission: new Color(0.24f, 0.08f, 0.46f)),
            m =>
            {
                var c = new Color(0.28f, 0.10f, 0.48f);
                var em = new Color(0.24f, 0.08f, 0.46f);
                m.color = c;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", new Color(0.14f, 0.06f, 0.28f, 1f));
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em);
            });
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

    private Material LoadOrCreateCarouselMaterial(string assetName, Func<Material> factory, Action<Material> onUpdate = null)
    {
        var loaded = Resources.Load<Material>(CarouselResourceDir + assetName);
        if (loaded != null)
        {
            if (onUpdate != null)
            {
                onUpdate(loaded);
#if UNITY_EDITOR
                if (!Application.isPlaying) EditorUtility.SetDirty(loaded);
#endif
            }
            return loaded;
        }

        var mat = factory();
        if (mat == null) return null;
        mat.name = assetName;
        onUpdate?.Invoke(mat);
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            EnsureLobbyAssetFolder();
            string path = "Assets/Resources/" + CarouselResourceDir + assetName + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                if (onUpdate != null)
                {
                    onUpdate(existing);
                    EditorUtility.SetDirty(existing);
                }
                return existing;
            }
            AssetDatabase.CreateAsset(mat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path) ?? mat;
        }
#endif
        if (Application.isPlaying)
            _runtimeAllocatedMaterials.Add(mat);
        return mat;
    }

    private static void ApplyBrickTuning(Material m, Color tint, float tileTop, float tileSide)
    {
        if (m == null) return;
        m.color = tint;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
        if (m.HasProperty("_Tint")) m.SetColor("_Tint", tint);
        if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", new Color(0.30f, 0.27f, 0.50f, 1f));
        if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", new Color(0.18f, 0.16f, 0.30f, 1f));
        if (m.HasProperty("_TopTile")) m.SetFloat("_TopTile", Mathf.Max(0.25f, tileTop));
        if (m.HasProperty("_SideTile")) m.SetFloat("_SideTile", Mathf.Max(0.25f, tileSide));
    }

    private static void ApplyCarouselLavaTuning(Material m)
    {
        if (m == null) return;
        if (m.HasProperty("_Scale")) m.SetFloat("_Scale", 2.9f);
        if (m.HasProperty("_CrustScale")) m.SetFloat("_CrustScale", 2.1f);
        if (m.HasProperty("_CrustAmount")) m.SetFloat("_CrustAmount", 0.38f);
        if (m.HasProperty("_Band1")) m.SetFloat("_Band1", 0.44f);
        if (m.HasProperty("_Band2")) m.SetFloat("_Band2", 0.76f);
        if (m.HasProperty("_BubbleScale")) m.SetFloat("_BubbleScale", 5.2f);
        if (m.HasProperty("_DeepColor")) m.SetColor("_DeepColor", new Color(0.24f, 0.03f, 0.05f, 1f));
        if (m.HasProperty("_MidColor")) m.SetColor("_MidColor", new Color(0.86f, 0.22f, 0.03f, 1f));
        if (m.HasProperty("_HotColor")) m.SetColor("_HotColor", new Color(1.12f, 0.54f, 0.12f, 1f));
        if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", new Color(1.18f, 0.46f, 0.10f, 1f));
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
        var fallback = CreateColorMat(_litShader, fallbackColor, fallbackEmission);
        if (Application.isPlaying && fallback != null)
            _runtimeAllocatedMaterials.Add(fallback);
        return fallback;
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

        // 1. 프리뷰 전용 카메라: 부유 섬과 성탑 첨탑이 상/하단 UI와 겹치지 않고 중앙 뷰포트에 깔끔히 들어오도록 프레이밍
        var camObj = new GameObject("CarouselPreviewCamera", typeof(Camera));
        camObj.transform.SetParent(_worldRoot.transform, false);
        camObj.transform.localPosition = new Vector3(0f, 2.52f, -5.08f);
        camObj.transform.localRotation = Quaternion.Euler(20.5f, 0f, 0f);

        _previewCamera = camObj.GetComponent<Camera>();
        _previewCamera.fieldOfView = 34f;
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
        _keyLight.color = new Color(0.72f, 0.78f, 0.98f);
        _keyLight.intensity = 0.95f;
        _keyLight.shadows = LightShadows.None;

        var fillObj = new GameObject("FillLight", typeof(Light));
        fillObj.transform.SetParent(_worldRoot.transform, false);
        fillObj.transform.localPosition = new Vector3(-2.6f, 2.4f, -2.0f);
        _fillLight = fillObj.GetComponent<Light>();
        _fillLight.type = LightType.Point;
        _fillLight.range = 10f;
        _fillLight.color = new Color(0.42f, 0.36f, 0.72f);
        _fillLight.intensity = 0.48f;
        _fillLight.shadows = LightShadows.None;

        var rimObj = new GameObject("RimLight", typeof(Light));
        rimObj.transform.SetParent(_worldRoot.transform, false);
        rimObj.transform.localPosition = new Vector3(0f, 2.8f, 2.6f);
        _rimLight = rimObj.GetComponent<Light>();
        _rimLight.type = LightType.Point;
        _rimLight.range = 10f;
        _rimLight.color = new Color(0.58f, 0.72f, 1.0f);
        _rimLight.intensity = 0.58f;
        _rimLight.shadows = LightShadows.None;

        var torchLObj = new GameObject("TorchPointLight_L", typeof(Light));
        torchLObj.transform.SetParent(_worldRoot.transform, false);
        torchLObj.transform.localPosition = new Vector3(-0.36f, 0.86f, -0.22f);
        _torchLightL = torchLObj.GetComponent<Light>();
        _torchLightL.type = LightType.Point;
        _torchLightL.color = new Color(1.0f, 0.54f, 0.16f);
        _torchLightL.range = 1.65f;
        _torchLightL.intensity = 1.25f;
        _torchLightL.shadows = LightShadows.None;

        var torchRObj = new GameObject("TorchPointLight_R", typeof(Light));
        torchRObj.transform.SetParent(_worldRoot.transform, false);
        torchRObj.transform.localPosition = new Vector3(0.36f, 0.86f, -0.22f);
        _torchLightR = torchRObj.GetComponent<Light>();
        _torchLightR.type = LightType.Point;
        _torchLightR.color = new Color(1.0f, 0.54f, 0.16f);
        _torchLightR.range = 1.65f;
        _torchLightR.intensity = 1.25f;
        _torchLightR.shadows = LightShadows.None;
    }

    /// <summary>
    /// 플랫폼(Android Vulkan/GLES 포함) 호환이 보장된 런타임 캐러셀 프리뷰 RenderTexture를 반환합니다.
    /// Windows DX11 전용 depth/stencil 포맷(D32_SFloat_S8_UInt)이 박힌 에셋을 로드하지 않고
    /// 기기 지원 포맷과 depth(24 -> 16)로 직접 생성합니다.
    /// </summary>
    public RenderTexture GetRenderTexture()
    {
        if (_previewRT != null && _previewRT.antiAliasing > 1)
        {
            ReleasePreviewRenderTexture();
        }
        if (_previewRT == null)
        {
            _previewRT = CreatePreviewRenderTexture();
        }
        if (_previewRT != null && !_previewRT.IsCreated())
        {
            _previewRT.Create();
            ClearRenderTexture(_previewRT);
        }
        if (_previewCamera != null) _previewCamera.targetTexture = _previewRT;
        return _previewRT;
    }

    /// <summary>화면 좌표가 현재 중앙에 표시 중인 3D 부유 섬(맵) 영역 위를 클릭했는지 판정합니다.</summary>
    public bool IsScreenPointOnCurrentMap(Vector2 screenPosition, RectTransform dioramaRect, Camera uiEventCamera)
    {
        if (_previewCamera == null || dioramaRect == null) return false;

        var activeSlot = _slots.Find(s => s.index == _currentIndex);
        if (activeSlot == null || activeSlot.rootObj == null || !activeSlot.rootObj.activeInHierarchy)
            return false;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(dioramaRect, screenPosition, uiEventCamera, out Vector2 localPt))
            return false;

        Rect rect = dioramaRect.rect;
        if (rect.width <= 1f || rect.height <= 1f) return false;

        float u = (localPt.x - rect.xMin) / rect.width;
        float v = (localPt.y - rect.yMin) / rect.height;
        if (u < 0f || u > 1f || v < 0f || v > 1f) return false;

        Ray ray = _previewCamera.ViewportPointToRay(new Vector3(u, v, 0f));
        var renderers = activeSlot.rootObj.GetComponentsInChildren<MeshRenderer>(false);
        for (int i = 0; i < renderers.Length; i++)
        {
            var rend = renderers[i];
            if (rend == null || !rend.enabled) continue;
            Bounds bounds = rend.bounds;
            bounds.Expand(0.16f);
            if (bounds.IntersectRay(ray))
                return true;
        }
        return false;
    }

    private static RenderTexture CreatePreviewRenderTexture()
    {
        int width = Application.isPlaying && Application.isMobilePlatform ? 1280 : 1920;
        int height = Application.isPlaying && Application.isMobilePlatform ? 720 : 1080;
        RenderTextureFormat colorFormat = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32)
            ? RenderTextureFormat.ARGB32
            : RenderTextureFormat.Default;
        int[] depthCandidates = { 24, 16 };

        foreach (int depth in depthCandidates)
        {
            var rt = new RenderTexture(width, height, depth, colorFormat)
            {
                name = "RT_StageCarouselPreview_Runtime",
                antiAliasing = 1,
                useMipMap = false,
                autoGenerateMips = false,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!Application.isPlaying)
                rt.hideFlags = HideFlags.DontSave;

            if (rt.Create())
            {
                ClearRenderTexture(rt);
                return rt;
            }

            Debug.LogWarning($"[HDungeonStagePreviewCarousel] 프리뷰 렌더 텍스처 생성 실패 (format={colorFormat}, depth={depth}). 하위 사양으로 재시도합니다.");
            rt.Release();
            if (Application.isPlaying) Destroy(rt);
            else DestroyImmediate(rt);
        }

        var fallback = new RenderTexture(1024, 576, 16)
        {
            name = "RT_StageCarouselPreview_Fallback",
            antiAliasing = 1,
            useMipMap = false,
            autoGenerateMips = false
        };
        if (!Application.isPlaying)
            fallback.hideFlags = HideFlags.DontSave;
        fallback.Create();
        ClearRenderTexture(fallback);
        return fallback;
    }

    private static void ClearRenderTexture(RenderTexture rt)
    {
        if (rt == null) return;
        var prevActive = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(true, true, Color.clear);
        RenderTexture.active = prevActive;
    }

    private void ReleasePreviewRenderTexture()
    {
        if (_previewRT == null) return;
        if (RenderTexture.active == _previewRT) RenderTexture.active = null;
        _previewRT.Release();
#if UNITY_EDITOR
        bool isAsset = AssetDatabase.Contains(_previewRT);
        if (!isAsset)
        {
            if (Application.isPlaying) Destroy(_previewRT);
            else DestroyImmediate(_previewRT);
        }
#else
        Destroy(_previewRT);
#endif
        _previewRT = null;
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

            // 프리팹 원본에 Static 플래그가 켜져 있으면 캐러셀 슬롯 이동 시 Static Batching으로 원점에 고착되므로 모두 해제
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.isStatic = false;
#if UNITY_EDITOR
                if (!Application.isPlaying) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
#endif
            }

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

    private GameObject InstantiateDungeonChest(Transform parent, Vector3 bottomPos, Vector3 scale, Quaternion? rot = null)
    {
        var chestRoot = new GameObject("DungeonChest");
        chestRoot.transform.SetParent(parent, false);
        chestRoot.transform.localPosition = bottomPos;
        chestRoot.transform.localScale = scale;
        if (rot.HasValue) chestRoot.transform.localRotation = rot.Value;

        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Bottom", chestRoot.transform, Vector3.zero, Vector3.one, Quaternion.identity);
        // 뚜껑(SquareChest_Top) 피벗이 뒤쪽 경첩(Z=0) 기준이므로 본체 뒷면(-0.37)에 맞춰 약간 열린 각도로 배치
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/SquareChest_Top", chestRoot.transform, new Vector3(0f, 0.50f, -0.37f), Vector3.one, Quaternion.Euler(-16f, 0f, 0f));
        return chestRoot;
    }

    private GameObject InstantiateCenteredSewer(Transform parent, Vector3 centerPos, Vector3 scale, Quaternion? rot = null)
    {
        var holder = new GameObject("SewerGrate");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = centerPos;
        holder.transform.localScale = scale;
        if (rot.HasValue) holder.transform.localRotation = rot.Value;

        // Sewer_Square 메시 중심이 Z=+1.25이므로 피벗 보정
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Sewer_Square", holder.transform, new Vector3(0f, 0f, -1.25f), Vector3.one, Quaternion.identity);
        return holder;
    }

    private void BuildFloatingAssetIslandBase(Transform gridRoot)
    {
        // 상단 3x3 석재 바닥(Floor_Flat) + 하단 조각 석조 코니스/받침(Ceiling_SquareLarge)으로 부유 섬 구성
        float[] gridCoords = { -4.84f, 0f, 4.84f };
        foreach (float z in gridCoords)
        {
            foreach (float x in gridCoords)
            {
                InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Floor_Flat", gridRoot, new Vector3(x, 0f, z), Vector3.one, Quaternion.identity);
                InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Ceiling_SquareLarge", gridRoot, new Vector3(x, -0.38f, z), Vector3.one, Quaternion.identity);
            }
        }

        // 하단 다단 부유 암석 받침대 (모듈 석조 슬래브 축소 적층)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Ceiling_SquareLarge", gridRoot, new Vector3(0f, -1.35f, 0f), new Vector3(2.15f, 1.35f, 2.15f), Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Ceiling_SquareLarge", gridRoot, new Vector3(0f, -2.45f, 0f), new Vector3(1.25f, 1.45f, 1.25f), Quaternion.identity);
    }

    private void PrewarmFireEffect(GameObject fireRoot)
    {
        if (fireRoot == null) return;
        foreach (var ps in fireRoot.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            main.playOnAwake = true;
            main.useUnscaledTime = true;
            main.prewarm = true;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ps.Clear(true);
            ps.Simulate(1.0f, true, true);
            ps.Play(true);
        }
    }

    // =========================================================================
    // 제 1 세계: 마왕의 성탑 (DungeonPackLite 3D 모듈 에셋 100% 기반 성채 디오라마)
    // =========================================================================
    private void BuildDungeonWorldDiorama(Transform parent)
    {
        var marker = new GameObject("AssetDiorama_v2");
        marker.transform.SetParent(parent, false);

        var gridRoot = new GameObject("DungeonModularGrid").transform;
        gridRoot.SetParent(parent, false);
        gridRoot.localScale = Vector3.one * 0.132f;

        // 1. 부유 석조 기단 (3x3 타일 = 14.52 x 14.52 모듈 단위)
        BuildFloatingAssetIslandBase(gridRoot);

        // 2. 전방 모서리 석주 화로대 (Column_Half 축소 받침 + Cauldron + 화염 VFX)
        float[] brazierX = { -6.30f, 6.30f };
        foreach (float bx in brazierX)
        {
            InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", gridRoot, new Vector3(bx, 0.25f, -6.30f), new Vector3(0.80f, 0.42f, 0.80f), Quaternion.identity);
            InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Cauldron", gridRoot, new Vector3(bx, 2.24f, -6.30f), new Vector3(1.10f, 1.10f, 1.10f), Quaternion.identity);
            var brazierFire = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Fire_Effect", gridRoot, new Vector3(bx, 3.05f, -6.30f), new Vector3(1.25f, 1.25f, 1.25f), Quaternion.identity);
            PrewarmFireEffect(brazierFire);
        }

        // 3. 전방 좌측 마당: 배수 격자(Sewer_Square) + 회전 톱날(Sawblade) + 오크통 & 항아리
        InstantiateCenteredSewer(gridRoot, new Vector3(-4.60f, 0.24f, -3.95f), new Vector3(1.12f, 1.0f, 1.12f));
        var saw = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Sawblade", gridRoot, new Vector3(-4.60f, 1.05f, -3.95f), new Vector3(2.20f, 2.20f, 2.20f), Quaternion.identity);
        if (saw != null) _spinningObjects.Add(saw.transform);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_C", gridRoot, new Vector3(-6.20f, 0.25f, -1.35f), new Vector3(1.45f, 1.45f, 1.45f), Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Pot", gridRoot, new Vector3(-5.05f, 0.25f, -1.25f), new Vector3(1.35f, 1.35f, 1.35f), Quaternion.identity);

        // 4. 전방 우측 마당: 단상 배수 격자 + 보물 상자(SquareChest) + 오크통
        InstantiateCenteredSewer(gridRoot, new Vector3(4.60f, 0.24f, -3.95f), new Vector3(1.10f, 1.0f, 1.10f));
        InstantiateDungeonChest(gridRoot, new Vector3(4.60f, 0.52f, -3.95f), new Vector3(1.65f, 1.65f, 1.65f), Quaternion.Euler(0f, -16f, 0f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Barrel_C", gridRoot, new Vector3(6.15f, 0.25f, -1.35f), new Vector3(1.45f, 1.45f, 1.45f), Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Pot", gridRoot, new Vector3(5.05f, 0.25f, -1.25f), new Vector3(1.35f, 1.35f, 1.35f), Quaternion.identity);

        // 5. 중앙 성문 진입 석조 계단 (Stair) -> Y=0.25에서 Y=1.60 상단 테라스로 연결
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Stair", gridRoot, new Vector3(0f, 0.25f, -3.10f), new Vector3(1.12f, 0.56f, 0.66f), Quaternion.Euler(0f, 180f, 0f));

        // 6. 후방 2단 성채 테라스 바닥 (Z = +1.40 .. +5.80, 상단 Y = 1.66)
        float[] keepColsX = { -4.84f, 0f, 4.84f };
        float[] keepRowsZ = { 1.40f, 5.20f };
        foreach (float kz in keepRowsZ)
        {
            foreach (float kx in keepColsX)
            {
                InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Ceiling_SquareLarge", gridRoot, new Vector3(kx, 1.12f, kz), Vector3.one, Quaternion.identity);
                InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Floor_Flat", gridRoot, new Vector3(kx, 1.45f, kz), Vector3.one, Quaternion.identity);
            }
        }

        // 7. 1층 성벽 본체: 중앙 아치 문틀 + 이중 철제 나무 문 + 좌/우/측/후방 성벽 + 4대 코너 기둥
        const float keepBaseY = 1.66f;
        const float frontWallZ = 0.05f;
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_DoorStand", gridRoot, new Vector3(0f, keepBaseY, frontWallZ), Vector3.one, Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Door_Middle", gridRoot, new Vector3(-1.49f, keepBaseY, frontWallZ + 0.04f), Vector3.one, Quaternion.Euler(0f, 180f, 0f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Door_Middle", gridRoot, new Vector3(1.49f, keepBaseY, frontWallZ + 0.04f), Vector3.one, Quaternion.identity);

        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_Chiseled", gridRoot, new Vector3(-4.84f, keepBaseY, frontWallZ + 0.08f), Vector3.one, Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_Chiseled", gridRoot, new Vector3(4.84f, keepBaseY, frontWallZ + 0.08f), Vector3.one, Quaternion.identity);

        // 측면·후면 성벽 폐합 (측면에서도 입체적인 성채 유지)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_Chiseled", gridRoot, new Vector3(-7.05f, keepBaseY, 2.55f), new Vector3(1.0f, 1.0f, 1.0f), Quaternion.Euler(0f, 90f, 0f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_Chiseled", gridRoot, new Vector3(7.05f, keepBaseY, 2.55f), new Vector3(1.0f, 1.0f, 1.0f), Quaternion.Euler(0f, -90f, 0f));
        foreach (float bx in keepColsX)
        {
            InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_Chiseled", gridRoot, new Vector3(bx, keepBaseY, 5.05f), Vector3.one, Quaternion.identity);
        }

        // 성문 양옆 & 외곽 코너 기둥 (Column_Half)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", gridRoot, new Vector3(-2.52f, keepBaseY, frontWallZ - 0.30f), new Vector3(0.95f, 1.04f, 0.95f), Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", gridRoot, new Vector3(2.52f, keepBaseY, frontWallZ - 0.30f), new Vector3(0.95f, 1.04f, 0.95f), Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", gridRoot, new Vector3(-6.95f, keepBaseY, frontWallZ - 0.15f), new Vector3(1.02f, 1.06f, 1.02f), Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", gridRoot, new Vector3(6.95f, keepBaseY, frontWallZ - 0.15f), new Vector3(1.02f, 1.06f, 1.02f), Quaternion.identity);

        // 8. 1층 성벽 깃발(Flag.004) & 벽면 횃불(Torch.001 + Fire_Effect)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Flag.004", gridRoot, new Vector3(-4.70f, keepBaseY + 4.30f, frontWallZ - 0.56f), new Vector3(0.82f, 0.82f, 0.82f), Quaternion.Euler(0f, -90f, 0f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Flag.004", gridRoot, new Vector3(4.70f, keepBaseY + 4.30f, frontWallZ - 0.56f), new Vector3(0.82f, 0.82f, 0.82f), Quaternion.Euler(0f, -90f, 0f));

        BuildMiniTorch(gridRoot, new Vector3(-2.52f, keepBaseY + 2.65f, frontWallZ - 1.12f), 1.45f);
        BuildMiniTorch(gridRoot, new Vector3(2.52f, keepBaseY + 2.65f, frontWallZ - 1.12f), 1.45f);

        // 9. 1층 성채 지붕 슬래브(Ceiling_SquareLarge)
        const float roofY = keepBaseY + 5.15f;
        foreach (float rx in keepColsX)
        {
            InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Ceiling_SquareLarge", gridRoot, new Vector3(rx, roofY, 2.55f), Vector3.one, Quaternion.identity);
        }

        // 좌·우 상단 흉벽 코너 탑캡 (Column_Half 소형 포탑)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", gridRoot, new Vector3(-5.65f, roofY + 0.35f, 2.40f), new Vector3(0.88f, 0.38f, 0.88f), Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", gridRoot, new Vector3(5.65f, roofY + 0.35f, 2.40f), new Vector3(0.88f, 0.38f, 0.88f), Quaternion.identity);

        // 10. 2층 중앙 마왕의 첨탑 누각 (모듈 에셋 축소 적층)
        var upperKeep = new GameObject("UpperSanctuaryKeep").transform;
        upperKeep.SetParent(gridRoot, false);
        upperKeep.localPosition = new Vector3(0f, roofY + 0.36f, 2.65f);
        upperKeep.localScale = Vector3.one * 0.62f;

        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_DoorStand", upperKeep, new Vector3(0f, 0f, -2.05f), Vector3.one, Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Door_Middle", upperKeep, new Vector3(-1.49f, 0f, -2.01f), Vector3.one, Quaternion.Euler(0f, 180f, 0f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Door_Middle", upperKeep, new Vector3(1.49f, 0f, -2.01f), Vector3.one, Quaternion.identity);

        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_Chiseled", upperKeep, new Vector3(-2.30f, 0f, 0.25f), Vector3.one, Quaternion.Euler(0f, 90f, 0f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_Chiseled", upperKeep, new Vector3(2.30f, 0f, 0.25f), Vector3.one, Quaternion.Euler(0f, -90f, 0f));
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Wall_Chiseled", upperKeep, new Vector3(0f, 0f, 2.35f), Vector3.one, Quaternion.identity);

        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", upperKeep, new Vector3(-2.45f, 0f, -2.15f), Vector3.one, Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", upperKeep, new Vector3(2.45f, 0f, -2.15f), Vector3.one, Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", upperKeep, new Vector3(-2.45f, 0f, 2.35f), Vector3.one, Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", upperKeep, new Vector3(2.45f, 0f, 2.35f), Vector3.one, Quaternion.identity);

        // 2층 지붕 슬래브 & 최상단 성화 봉화(Column_Half 받침 + Cauldron + Fire_Effect)
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Ceiling_SquareLarge", upperKeep, new Vector3(0f, 5.10f, 0.15f), new Vector3(1.22f, 1.0f, 1.15f), Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Column_Half", upperKeep, new Vector3(0f, 5.45f, 0.15f), new Vector3(0.95f, 0.34f, 0.95f), Quaternion.identity);
        InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Cauldron", upperKeep, new Vector3(0f, 7.05f, 0.15f), new Vector3(1.55f, 1.45f, 1.55f), Quaternion.identity);
        var crownFire = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Fire_Effect", upperKeep, new Vector3(0f, 8.20f, 0.15f), new Vector3(1.95f, 1.95f, 1.95f), Quaternion.identity);
        PrewarmFireEffect(crownFire);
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

    private void CreateFloatingIslandBase(Transform parent, Material rockMat = null, Material trimMat = null)
    {
        var baseRoot = new GameObject("IslandBase");
        baseRoot.transform.SetParent(parent, false);

        CreateBox("Deck", baseRoot.transform, new Vector3(0f, 0f, 0f), new Vector3(1.82f, 0.14f, 1.82f), _matBrickBase);

        if (trimMat == null) trimMat = _matBronze;
        CreateBox("StoneRim_N", baseRoot.transform, new Vector3(0f, 0.02f, 0.91f), new Vector3(1.90f, 0.15f, 0.09f), _matBrickDark);
        CreateBox("StoneRim_S", baseRoot.transform, new Vector3(0f, 0.02f, -0.91f), new Vector3(1.90f, 0.15f, 0.09f), _matBrickDark);
        CreateBox("StoneRim_E", baseRoot.transform, new Vector3(0.91f, 0.02f, 0f), new Vector3(0.09f, 0.15f, 1.90f), _matBrickDark);
        CreateBox("StoneRim_W", baseRoot.transform, new Vector3(-0.91f, 0.02f, 0f), new Vector3(0.09f, 0.15f, 1.90f), _matBrickDark);

        CreateBox("GoldTrim_N", baseRoot.transform, new Vector3(0f, 0.08f, 0.93f), new Vector3(1.92f, 0.04f, 0.04f), trimMat);
        CreateBox("GoldTrim_S", baseRoot.transform, new Vector3(0f, 0.08f, -0.93f), new Vector3(1.92f, 0.04f, 0.04f), trimMat);
        CreateBox("GoldTrim_E", baseRoot.transform, new Vector3(0.93f, 0.08f, 0f), new Vector3(0.04f, 0.04f, 1.92f), trimMat);
        CreateBox("GoldTrim_W", baseRoot.transform, new Vector3(-0.93f, 0.08f, 0f), new Vector3(0.04f, 0.04f, 1.92f), trimMat);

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

        if (rockMat == null) rockMat = _matObsidian;
        CreateBox("UnderTier1", baseRoot.transform, new Vector3(0f, -0.13f, 0f), new Vector3(1.66f, 0.20f, 1.66f), _matBrickDark);
        CreateBox("UnderTier2", baseRoot.transform, new Vector3(0f, -0.29f, 0f), new Vector3(1.24f, 0.18f, 1.24f), rockMat);
        CreateBox("UnderTier3", baseRoot.transform, new Vector3(0f, -0.43f, 0f), new Vector3(0.76f, 0.16f, 0.76f), rockMat);
        CreateBox("UnderSpike", baseRoot.transform, new Vector3(0f, -0.55f, 0f), new Vector3(0.34f, 0.14f, 0.34f), trimMat);
    }

    private void BuildMiniTorch(Transform parent, Vector3 localPos, float torchScale = 1.0f)
    {
        var anchor = new GameObject("MiniTorch");
        anchor.transform.SetParent(parent, false);
        anchor.transform.localPosition = localPos;
        anchor.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);

        var torch = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Torch.001", anchor.transform, Vector3.zero, Vector3.one * torchScale);
        if (torch != null)
        {
            InstantiateDungeonPrefab("Prefabs/DungeonDiorama/Fire_Effect", torch.transform, new Vector3(0f, 0.35f, 0.25f), Vector3.one * 0.65f, Quaternion.identity);
            PrewarmFireEffect(torch);
        }
    }

    // =========================================================================
    // 제 2 세계: 신비의 고대숲 (입장 가능 — CC0 숲 에셋 + 드루이드 성소 디오라마)
    // =========================================================================
    private void BuildNatureWorldDiorama(Transform parent)
    {
        CreateFloatingIslandBase(parent, _matAncientMossStone, _matGrassDeck);

        // 잔디/이끼 덱 & 외곽 숲 바위
        CreateBox("NatureGrassDeck", parent, new Vector3(0f, 0.09f, 0f), new Vector3(1.64f, 0.10f, 1.64f), _matGrassDeck);
        bool hasCC0 = SpawnForestDioramaProp(parent, "cliff_block_rock", new Vector3(-0.62f, 0.08f, 0.56f), Quaternion.Euler(0f, 25f, 0f), Vector3.one * 0.42f);
        SpawnForestDioramaProp(parent, "cliff_block_rock", new Vector3(0.62f, 0.08f, 0.56f), Quaternion.Euler(0f, -25f, 0f), Vector3.one * 0.42f);

        // 후방 고대 드루이드 유적 문 (CC0 기둥·링 아치, 미로드 시 큐브 폴백)
        var colL = SpawnForestDioramaProp(parent, "statue_column", new Vector3(-0.32f, 0.14f, 0.48f), Quaternion.identity, Vector3.one * 0.62f);
        var colR = SpawnForestDioramaProp(parent, "statue_column", new Vector3(0.32f, 0.14f, 0.48f), Quaternion.identity, Vector3.one * 0.62f);
        SpawnForestDioramaProp(parent, "statue_ring", new Vector3(0f, 0.68f, 0.48f), Quaternion.identity, new Vector3(0.76f, 0.60f, 0.55f));
        SpawnForestDioramaProp(parent, "statue_obelisk", new Vector3(-0.56f, 0.14f, 0.22f), Quaternion.identity, Vector3.one * 0.44f);
        SpawnForestDioramaProp(parent, "statue_obelisk", new Vector3(0.56f, 0.14f, 0.22f), Quaternion.identity, Vector3.one * 0.44f);

        if (!hasCC0 || colL == null || colR == null)
        {
            CreateBox("MonolithL", parent, new Vector3(-0.28f, 0.36f, 0.48f), new Vector3(0.14f, 0.44f, 0.14f), _matAncientMossStone);
            CreateBox("MonolithR", parent, new Vector3(0.28f, 0.36f, 0.48f), new Vector3(0.14f, 0.44f, 0.14f), _matAncientMossStone);
            CreateBox("Lintel", parent, new Vector3(0f, 0.62f, 0.48f), new Vector3(0.68f, 0.09f, 0.18f), _matAncientMossStone);
        }

        // 좌/우 숲 수목 (참나무·소나무·둥근 소나무)
        var treeL = SpawnForestDioramaProp(parent, "tree_oak", new Vector3(-0.62f, 0.14f, 0.08f), Quaternion.Euler(0f, 20f, 0f), Vector3.one * 0.68f);
        var treeR = SpawnForestDioramaProp(parent, "tree_pineTallA", new Vector3(0.64f, 0.14f, 0.12f), Quaternion.Euler(0f, -35f, 0f), Vector3.one * 0.64f);
        SpawnForestDioramaProp(parent, "tree_pineRoundA", new Vector3(0.52f, 0.14f, -0.44f), Quaternion.Euler(0f, 40f, 0f), Vector3.one * 0.56f);
        if (treeL == null || treeR == null)
        {
            CreateBox("TreeTrunkL", parent, new Vector3(-0.60f, 0.38f, 0.22f), new Vector3(0.16f, 0.50f, 0.16f), _matWoodBark);
            CreateBox("CanopyL1", parent, new Vector3(-0.60f, 0.68f, 0.22f), new Vector3(0.42f, 0.22f, 0.42f), _matFoliageCanopy);
            CreateBox("TreeTrunkR", parent, new Vector3(0.60f, 0.34f, 0.22f), new Vector3(0.15f, 0.42f, 0.15f), _matWoodBark);
            CreateBox("CanopyR1", parent, new Vector3(0.60f, 0.59f, 0.22f), new Vector3(0.40f, 0.20f, 0.40f), _matFoliageCanopy);
        }

        // 중앙 에메랄드 제단 & 부유 크리스탈 + 전방 나무 다리 & 버섯/꽃 디테일
        CreateBox("NatureAltar", parent, new Vector3(0f, 0.19f, 0.02f), new Vector3(0.46f, 0.10f, 0.46f), _matAncientMossStone);
        CreateBox("NatureAltarTrim", parent, new Vector3(0f, 0.25f, 0.02f), new Vector3(0.38f, 0.03f, 0.38f), _matFoliageCanopy);
        SpawnForestDioramaProp(parent, "bridge_wood", new Vector3(0f, 0.12f, -0.44f), Quaternion.identity, new Vector3(0.48f, 0.35f, 0.42f));
        SpawnForestDioramaProp(parent, "stump_round", new Vector3(-0.42f, 0.14f, -0.42f), Quaternion.identity, Vector3.one * 0.42f);
        SpawnForestDioramaProp(parent, "mushroom_red", new Vector3(-0.28f, 0.14f, -0.26f), Quaternion.identity, Vector3.one * 0.65f);
        SpawnForestDioramaProp(parent, "plant_bushLarge", new Vector3(0.34f, 0.14f, -0.24f), Quaternion.identity, Vector3.one * 0.42f);
        SpawnForestDioramaProp(parent, "flower_yellowA", new Vector3(0.18f, 0.14f, -0.52f), Quaternion.identity, Vector3.one * 0.55f);
        SpawnForestDioramaProp(parent, "rock_smallA", new Vector3(-0.56f, 0.14f, -0.22f), Quaternion.identity, Vector3.one * 0.45f);

        var crystal = InstantiateDungeonPrefab("Prefabs/DungeonDiorama/PF_Env_Crystal", parent, new Vector3(0f, 0.52f, 0.02f), new Vector3(0.15f, 0.22f, 0.15f), Quaternion.identity);
        if (crystal != null)
        {
            var r = crystal.GetComponentInChildren<Renderer>();
            if (r != null) r.sharedMaterial = _matEmeraldCrystal;
            _spinningObjects.Add(crystal.transform);
        }
    }

    private GameObject SpawnForestDioramaProp(Transform parent, string assetName, Vector3 localPos, Quaternion localRot, Vector3 localScale)
    {
        var prefab = Resources.Load<GameObject>("ForestDiorama/" + assetName);
        if (prefab == null) return null;
        var go = Instantiate(prefab, parent);
        go.name = "ForestProp_" + assetName;
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        foreach (var col in go.GetComponentsInChildren<Collider>(true))
        {
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
        return go;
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


    public void NextStage()
    {
        int nextIndex = (_currentIndex % TotalCarouselSlots) + 1;
        SetIndex(nextIndex);
    }

    public void PrevStage()
    {
        int prevIndex = ((_currentIndex - 2 + TotalCarouselSlots) % TotalCarouselSlots) + 1;
        SetIndex(prevIndex);
    }

    public void SetIndex(int targetIndex)
    {
        targetIndex = Mathf.Clamp(targetIndex, 1, TotalCarouselSlots);
        if (_currentIndex == targetIndex) return;

        _currentIndex = targetIndex;
        AnimateSlotsToPositions();

        HSoundMng.PlayEffect(SoundClipNames.StageSwitch);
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
            if (_previewCamera.targetTexture == null)
                _previewCamera.targetTexture = GetRenderTexture();
            if (!Application.isPlaying)
                _previewCamera.Render();
        }
    }

    private int GetCircularSlotDiff(int slotIndex)
    {
        int half = TotalCarouselSlots / 2;
        int diff = slotIndex - _currentIndex;
        if (diff > half) diff -= TotalCarouselSlots;
        else if (diff < -half) diff += TotalCarouselSlots;
        return diff;
    }

    private static void ComputeSlotTransform(int diff, out Vector3 targetPos, out Vector3 targetScale, out Quaternion targetRot)
    {
        const float spacing = 14.0f;
        const float centerYOffset = 0.08f;

        targetPos = new Vector3(
            diff * spacing,
            diff == 0 ? centerYOffset : centerYOffset + 0.28f,
            diff == 0 ? 0f : 1.75f);
        targetScale = (diff == 0)
            ? Vector3.one * 0.88f
            : (Mathf.Abs(diff) == 1 ? Vector3.one * 0.52f : Vector3.one * 0.34f);
        targetRot = Quaternion.Euler(0f, -diff * 20f, 0f);
    }

    private void AnimateSlotsToPositions()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            int diff = GetCircularSlotDiff(slot.index);
            bool wasActive = slot.rootObj.activeSelf;
            bool isVisible = Mathf.Abs(diff) <= 2;
            slot.rootObj.SetActive(isVisible);

            if (isVisible)
            {
                ComputeSlotTransform(diff, out Vector3 targetPos, out Vector3 targetScale, out Quaternion targetRot);
                float prevX = slot.rootObj.transform.localPosition.x;
                // 원형 래핑 시 반대편 끝에서 돌아가는 슬롯이 중앙 카메라 앞을 가로지르지 않도록 즉시 재배치
                bool isWrappingOppositeSide = !wasActive || (diff != 0 && prevX * targetPos.x < -1f);

                slot.rootObj.transform.DOKill();
                if (isWrappingOppositeSide)
                {
                    slot.rootObj.transform.localPosition = targetPos;
                    slot.rootObj.transform.localScale = targetScale;
                    slot.rootObj.transform.localRotation = targetRot;
                }
                else
                {
                    slot.rootObj.transform.DOLocalMove(targetPos, 0.42f).SetEase(Ease.OutCubic);
                    slot.rootObj.transform.DOScale(targetScale, 0.42f).SetEase(Ease.OutCubic);
                    slot.rootObj.transform.DOLocalRotateQuaternion(targetRot, 0.42f).SetEase(Ease.OutCubic);
                }

                slot.baseLocalPos = targetPos;
                slot.baseLocalRot = targetRot;
            }
        }
        SyncLightsForCurrentWorld();
    }

    private void UpdateSlotTransformsImmediate()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            int diff = GetCircularSlotDiff(slot.index);

            bool isVisible = Mathf.Abs(diff) <= 2;
            slot.rootObj.SetActive(isVisible);

            if (isVisible)
            {
                ComputeSlotTransform(diff, out Vector3 targetPos, out Vector3 targetScale, out Quaternion targetRot);

                slot.rootObj.transform.DOKill();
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
        bool isDungeonWorld = (_currentIndex == 1);
        bool isForestWorld = (_currentIndex == 2);
        if (_torchLightL != null) _torchLightL.enabled = isDungeonWorld;
        if (_torchLightR != null) _torchLightR.enabled = isDungeonWorld;

        if (_keyLight != null)
        {
            _keyLight.color = isDungeonWorld
                ? new Color(0.72f, 0.78f, 0.98f)
                : (isForestWorld ? new Color(1.0f, 0.96f, 0.84f) : new Color(0.86f, 0.88f, 0.92f));
            _keyLight.intensity = isForestWorld ? 1.25f : (isDungeonWorld ? 0.95f : 1.05f);
        }
        if (_fillLight != null)
        {
            _fillLight.color = isDungeonWorld
                ? new Color(0.42f, 0.36f, 0.72f)
                : (isForestWorld ? new Color(0.46f, 0.78f, 0.56f) : new Color(0.58f, 0.60f, 0.65f));
            _fillLight.intensity = isForestWorld ? 0.68f : (isDungeonWorld ? 0.48f : 0.72f);
        }
        if (_rimLight != null)
        {
            _rimLight.color = isDungeonWorld
                ? new Color(0.58f, 0.72f, 1.0f)
                : (isForestWorld ? new Color(0.72f, 1.0f, 0.68f) : new Color(0.74f, 0.76f, 0.80f));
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

        // 크리스탈 및 회전 톱날 애니메이션 (조형물 본체는 위아래 부유/흔들림 없이 고정)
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
            if (visible)
            {
                _previewCamera.targetTexture = GetRenderTexture();
                _previewCamera.enabled = true;
                if (!Application.isPlaying)
                    _previewCamera.Render();
            }
            else
            {
                _previewCamera.enabled = false;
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
        ReleasePreviewRenderTexture();
        if (Application.isPlaying)
        {
            for (int i = 0; i < _runtimeAllocatedMaterials.Count; i++)
            {
                if (_runtimeAllocatedMaterials[i] != null)
                    Destroy(_runtimeAllocatedMaterials[i]);
            }
            _runtimeAllocatedMaterials.Clear();
        }
        if (_worldRoot != null && Application.isPlaying)
        {
            Destroy(_worldRoot);
        }
    }
}
