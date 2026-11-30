using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// 타이틀 화면 및 로비 배경을 2D 이미지 대신 실제 3D 던전 오브젝트(아치형 석조 문, 성벽, 기둥, 바닥, 횃불)로
/// 직접 구성하고, HCam이 TraitFall 셰이더로 렌더링하도록 관리합니다.
/// </summary>
[ExecuteAlways]
public class HDungeonTitle3DTorchRenderer : MonoBehaviour
{
    private static HDungeonTitle3DTorchRenderer _instance;
    public static HDungeonTitle3DTorchRenderer Instance => _instance;

    private static readonly Vector3 WorldOrigin = new Vector3(0f, -850f, 0f);
    private static readonly Vector3 CameraLocalPos = new Vector3(0f, 2.55f, -9.2f);
    private static readonly Vector3 CameraLocalEuler = new Vector3(2.2f, 0f, 0f);
    private const float CameraFov = 42f;

    private GameObject _worldRoot;
    public GameObject WorldRoot => _worldRoot;
    private Camera _sceneCamera;
    private Vector3 _savedCamPos;
    private Quaternion _savedCamRot;
    private float _savedCamFov = 60f;
    private CameraClearFlags _savedCamClearFlags = CameraClearFlags.SolidColor;
    private Color _savedCamBgColor = new Color(0.012f, 0.01f, 0.015f, 1f);
    private bool _hasSavedCamState;

    private readonly List<Light> _disabledSceneLights = new List<Light>();
    private readonly List<Transform> _swayingBanners = new List<Transform>();
    private readonly List<ParticleSystem> _particleSystems = new List<ParticleSystem>();
    private readonly List<Material> _runtimeAllocatedMaterials = new List<Material>();

    private Light _leftPointLight;
    private Light _rightPointLight;
    private Material _matBrickBackdrop;
    private Material _matLavaAccent;
    private Material _matRuneGlow;
    private bool _isVisible = true;

    /// <summary>배경 레이어에 컴포넌트를 부착하거나 기존 인스턴스를 반환합니다.</summary>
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
        if (_instance == null || _instance == this)
        {
            _instance = this;
        }
    }

    /// <summary>3D 타이틀 던전 배경을 초기화하고, 씬에 이미 구워진 월드가 있으면 재생성 없이 재사용합니다.</summary>
    public void Initialize(Transform bgTransform)
    {
        _instance = this;
        RemoveLegacyOverlay(bgTransform);
        EnsureMaterials();
        if (!TryBindExistingWorld())
        {
            BuildDungeonBackdropWorld();
        }
        SetVisible(_isVisible);
    }

    /// <summary>에디터에서 3D 타이틀 던전 배경 및 머티리얼 에셋을 강제로 다시 생성해 씬에 베이크합니다.</summary>
    public void RebuildAndBake(Transform bgTransform = null)
    {
        _instance = this;
        RemoveLegacyOverlay(bgTransform ?? transform);
        EnsureMaterials();
        BuildDungeonBackdropWorld();
        SetVisible(true);
    }

    private bool TryBindExistingWorld()
    {
        if (_worldRoot == null)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.IsValid())
            {
                foreach (var r in scene.GetRootGameObjects())
                {
                    if (r != null && r.name == "Title3DTorchWorldRoot")
                    {
                        _worldRoot = r;
                        break;
                    }
                }
            }
            if (_worldRoot == null) _worldRoot = GameObject.Find("Title3DTorchWorldRoot");
        }

        if (_worldRoot == null) return false;
        var leftTorch = _worldRoot.transform.Find("Torch3D_Left");
        var rightTorch = _worldRoot.transform.Find("Torch3D_Right");
        if (_worldRoot.transform.Find("BackdropStoneWall") == null ||
            leftTorch == null ||
            rightTorch == null)
        {
            return false;
        }
        // 이전 구체/스파크 기반 구버전 타이틀 횃불이면 인게임 횃불로 재구성
        if (leftTorch.Find("EmberCoal_Core") != null || rightTorch.Find("EmberCoal_Core") != null)
        {
            return false;
        }

        _worldRoot.hideFlags = HideFlags.None;
        _leftPointLight = leftTorch.Find("Torch3DPointLight")?.GetComponent<Light>();
        _rightPointLight = rightTorch.Find("Torch3DPointLight")?.GetComponent<Light>();

        _swayingBanners.Clear();
        _particleSystems.Clear();
        for (int i = 0; i < _worldRoot.transform.childCount; i++)
        {
            var c = _worldRoot.transform.GetChild(i);
            if (c.name == "Flag.004") _swayingBanners.Add(c);
        }
        foreach (var ps in _worldRoot.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (ps == null) continue;
            var main = ps.main;
            main.useUnscaledTime = true;
            if (main.loop) main.prewarm = true;
            _particleSystems.Add(ps);
        }

        EnsureSceneCamera();
        ApplyCameraToTitleBackdrop(_isVisible);
        return true;
    }

    private void RemoveLegacyOverlay(Transform bgTransform)
    {
        if (bgTransform == null) return;
        var legacyOverlay = bgTransform.Find("Title3DTorchOverlay");
        if (legacyOverlay != null)
        {
            var rawImg = legacyOverlay.GetComponent<RawImage>();
            if (rawImg != null) rawImg.texture = null;
            if (Application.isPlaying) Destroy(legacyOverlay.gameObject);
            else DestroyImmediate(legacyOverlay.gameObject);
        }

        // 3_LobbyScene 씬 상에 남은 옛 Environment 바닥 그리드는 타이틀 배경과 겹치지 않도록 비활성화
        var oldEnv = GameObject.Find("Environment");
        if (oldEnv != null && oldEnv.transform.parent == null && oldEnv.activeSelf)
        {
            oldEnv.SetActive(false);
        }
    }

    private void EnsureMaterials()
    {
        Shader litTextured = Shader.Find("TraitFall/ToonTextured")
                          ?? Shader.Find("Universal Render Pipeline/Lit")
                          ?? Shader.Find("Standard")
                          ?? Shader.Find("Unlit/Color");

        Shader worldTexShader = Shader.Find("TraitFall/ToonWorldTexture") ?? litTextured;

        // 외벽 뒤쪽을 빈틈없이 메우는 어두운 던전 석벽 머티리얼 (TraitFall/ToonWorldTexture 기반)
        if (_matBrickBackdrop == null)
        {
            _matBrickBackdrop = LoadOrCreateLobbyMaterial("M_Lobby_BrickBackdrop", () =>
            {
                Material src = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
#if UNITY_EDITOR
                if (src == null)
                {
                    src = AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/M_DungeonBrickPlatform.mat");
                }
#endif
                if (src != null)
                {
                    var m = new Material(src);
                    var tint = new Color(0.42f, 0.39f, 0.48f, 1f);
                    if (m.HasProperty("_Tint")) m.SetColor("_Tint", tint);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
                    if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", new Color(0.32f, 0.28f, 0.46f, 1f));
                    if (m.HasProperty("_TopTile")) m.SetFloat("_TopTile", 1.1f);
                    if (m.HasProperty("_SideTile")) m.SetFloat("_SideTile", 1.1f);
                    return m;
                }
                return CreateSolidToonMaterial(worldTexShader, new Color(0.24f, 0.21f, 0.28f));
            }, _runtimeAllocatedMaterials);
        }

        if (_matLavaAccent == null)
        {
            _matLavaAccent = LoadOrCreateLobbyMaterial("M_Lobby_LavaAccent", () =>
            {
                Material lavaSrc = Resources.Load<Material>("Materials/Lava");
                if (lavaSrc != null) return new Material(lavaSrc);

                Shader lavaShader = Shader.Find("TraitFall/ToonLava") ?? litTextured;
                var m = new Material(lavaShader);
                if (m.HasProperty("_DeepColor")) m.SetColor("_DeepColor", new Color(0.26f, 0.04f, 0.06f, 1f));
                if (m.HasProperty("_MidColor")) m.SetColor("_MidColor", new Color(0.95f, 0.30f, 0.05f, 1f));
                if (m.HasProperty("_HotColor")) m.SetColor("_HotColor", new Color(1.0f, 0.78f, 0.24f, 1f));
                return m;
            }, _runtimeAllocatedMaterials);
        }

        if (_matRuneGlow == null)
        {
            _matRuneGlow = LoadOrCreateLobbyMaterial("M_Lobby_RuneGlow", () =>
                CreateSolidToonMaterial(litTextured, new Color(0.96f, 0.78f, 0.36f, 1f), new Color(1.35f, 0.75f, 0.18f, 1f)), _runtimeAllocatedMaterials);
        }
    }

    private const string LobbyMaterialResourceDir = "Materials/Lobby3D/";

    private static Material LoadOrCreateLobbyMaterial(string assetName, System.Func<Material> factory, List<Material> runtimeTracker = null)
    {
        var loaded = Resources.Load<Material>(LobbyMaterialResourceDir + assetName);
        if (loaded != null) return loaded;

        var mat = factory();
        if (mat == null) return null;
        mat.name = assetName;
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            EnsureLobbyAssetFolder();
            string path = "Assets/Resources/" + LobbyMaterialResourceDir + assetName + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            AssetDatabase.CreateAsset(mat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path) ?? mat;
        }
#endif
        if (Application.isPlaying && runtimeTracker != null)
            runtimeTracker.Add(mat);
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

    private static Material CreateSolidToonMaterial(Shader shader, Color baseColor, Color? emission = null)
    {
        var mat = new Material(shader);
        mat.color = baseColor;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_UseVertexColor")) mat.SetFloat("_UseVertexColor", 0f);
        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            if (mat.HasProperty("_EmissionStrength")) mat.SetFloat("_EmissionStrength", 1f);
        }
        return mat;
    }

    private void BuildDungeonBackdropWorld()
    {
        // 기존 고아 루트 정리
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
            _worldRoot.hideFlags = HideFlags.None;
            _worldRoot.transform.position = WorldOrigin;
        }
        else
        {
            _worldRoot.hideFlags = HideFlags.None;
        }

        _swayingBanners.Clear();
        _particleSystems.Clear();

        for (int i = _worldRoot.transform.childCount - 1; i >= 0; i--)
        {
            var c = _worldRoot.transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }

        // 1. 조명 (단일 쿨 톤 키 Directional Light + 2개 횃불 점광원 + 아치문 보라빛 악센트 광원)
        BuildTitleLighting(_worldRoot.transform);

        // 2. 끊김 없는 배경 석벽 백플레이트 & 좌우 경사 벽 (TraitFall/ToonWorldTexture)
        BuildBackdropWalls(_worldRoot.transform);

        // 3. 중앙 아치형 던전 문틀(Wall_DoorStand) + 이중 철문(Door_Middle) + 양옆 돌벽(Wall_Chiseled) + 기둥(Column_Half)
        BuildPortalAndWalls(_worldRoot.transform);

        // 4. 석재 바닥(Floor_Flat), 계단(Stair), 외곽 용암 해자(TraitFall/ToonLava), 소품(상자/솥/배너)
        BuildCourtyardAndProps(_worldRoot.transform);

        // 5. 좌우 영웅 3D 벽면 횃불 2개 + 화염 파티클 + 흔들리는 포인트 라이트
        BuildHeroTorches(_worldRoot.transform);

        // 6. HCam을 타이틀 3D 던전 정면 구도로 배치
        EnsureSceneCamera();
        ApplyCameraToTitleBackdrop(true);
    }

    private void BuildTitleLighting(Transform root)
    {
        var keyLightObj = new GameObject("TitleKeyDirectionalLight", typeof(Light));
        keyLightObj.transform.SetParent(root, false);
        keyLightObj.transform.localRotation = Quaternion.Euler(28f, -22f, 0f);
        var keyLight = keyLightObj.GetComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.color = new Color(0.56f, 0.64f, 0.88f);
        keyLight.intensity = 0.48f;
        keyLight.shadows = LightShadows.None;

        // 중앙 문과 룬 각인을 은은하게 비추는 전면 필 라이트
        var portalFillObj = new GameObject("PortalSoftFillLight", typeof(Light));
        portalFillObj.transform.SetParent(root, false);
        portalFillObj.transform.localPosition = new Vector3(0f, 3.0f, -4.6f);
        var portalFill = portalFillObj.GetComponent<Light>();
        portalFill.type = LightType.Point;
        portalFill.color = new Color(0.42f, 0.32f, 0.72f);
        portalFill.range = 12f;
        portalFill.intensity = 0.85f;
        portalFill.shadows = LightShadows.None;
    }

    private void BuildBackdropWalls(Transform root)
    {
        // 어떠한 화면비(울트라와이드/모바일)에서도 빈 배경이 보이지 않도록 넓은 석조 뒷벽 배치
        var backBrick = GameObject.CreatePrimitive(PrimitiveType.Cube);
        backBrick.name = "BackdropStoneWall";
        backBrick.transform.SetParent(root, false);
        backBrick.transform.localPosition = new Vector3(0f, 3.6f, 0.68f);
        backBrick.transform.localScale = new Vector3(36f, 18f, 0.5f);
        ApplyMaterial(backBrick, _matBrickBackdrop);

        // 좌우 원근감을 주는 측벽
        for (int side = -1; side <= 1; side += 2)
        {
            var sideWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sideWall.name = side < 0 ? "BackdropWing_L" : "BackdropWing_R";
            sideWall.transform.SetParent(root, false);
            sideWall.transform.localPosition = new Vector3(side * 9.8f, 3.4f, -3.5f);
            sideWall.transform.localRotation = Quaternion.Euler(0f, side * -18f, 0f);
            sideWall.transform.localScale = new Vector3(0.8f, 14f, 12f);
            ApplyMaterial(sideWall, _matBrickBackdrop);
        }
    }

    private void BuildPortalAndWalls(Transform root)
    {
        // 중앙 아치형 던전 게이트
        InstantiateDungeonAsset("Wall_DoorStand", root, new Vector3(0f, -0.05f, 0f), new Vector3(1.06f, 1.06f, 1.06f), Quaternion.identity);

        // 아치 안에 닫혀 있는 이중 철제 나무 문짝 2개 (피벗 기준 외곽 아치 곡선 정합, 음수 스케일 미사용)
        InstantiateDungeonAsset("Door_Middle", root, new Vector3(-1.49f, -0.02f, 0.04f), new Vector3(1.02f, 1.06f, 1.0f), Quaternion.Euler(0f, 180f, 0f));
        InstantiateDungeonAsset("Door_Middle", root, new Vector3(1.49f, -0.02f, 0.04f), new Vector3(1.02f, 1.06f, 1.0f), Quaternion.identity);

        // 문틀 위쪽 고대 룬 키스톤 심볼
        var runeKeystone = GameObject.CreatePrimitive(PrimitiveType.Cube);
        runeKeystone.name = "PortalRuneKeystone";
        runeKeystone.transform.SetParent(root, false);
        runeKeystone.transform.localPosition = new Vector3(0f, 3.06f, -0.36f);
        runeKeystone.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        runeKeystone.transform.localScale = new Vector3(0.22f, 0.22f, 0.14f);
        ApplyMaterial(runeKeystone, _matRuneGlow);

        // 아치 좌우 1층 돌벽
        float[] lowerWallX = { -4.85f, 4.85f, -9.65f, 9.65f };
        for (int i = 0; i < lowerWallX.Length; i++)
        {
            InstantiateDungeonAsset("Wall_Chiseled", root, new Vector3(lowerWallX[i], -0.05f, 0.14f), Vector3.one, Quaternion.identity);
        }

        // 아치 상단 2층 돌벽 코스 (로고 뒤 석벽)
        float[] upperWallX = { -9.65f, -4.85f, 0f, 4.85f, 9.65f };
        for (int i = 0; i < upperWallX.Length; i++)
        {
            InstantiateDungeonAsset("Wall_Chiseled", root, new Vector3(upperWallX[i], 4.55f, 0.18f), Vector3.one, Quaternion.identity);
        }

        // 기둥: 중앙 게이트 양옆 영웅 기둥 + 외곽 기둥
        InstantiateDungeonAsset("Column_Half", root, new Vector3(-2.55f, -0.05f, -0.32f), new Vector3(0.95f, 1.12f, 0.95f), Quaternion.identity);
        InstantiateDungeonAsset("Column_Half", root, new Vector3(2.55f, -0.05f, -0.32f), new Vector3(0.95f, 1.12f, 0.95f), Quaternion.identity);
        InstantiateDungeonAsset("Column_Half", root, new Vector3(-6.45f, -0.05f, -0.45f), new Vector3(1.05f, 1.25f, 1.05f), Quaternion.identity);
        InstantiateDungeonAsset("Column_Half", root, new Vector3(6.45f, -0.05f, -0.45f), new Vector3(1.05f, 1.25f, 1.05f), Quaternion.identity);
    }

    private void BuildCourtyardAndProps(Transform root)
    {
        // 전경 돌 바닥 타일
        float[] floorX = { -9.6f, -4.8f, 0f, 4.8f, 9.6f };
        float[] floorZ = { -2.4f, -7.2f };
        foreach (float z in floorZ)
        {
            foreach (float x in floorX)
            {
                InstantiateDungeonAsset("Floor_Flat", root, new Vector3(x, -0.36f, z), Vector3.one, Quaternion.identity);
            }
        }

        // 문으로 이어지는 낮은 석재 계단 단
        InstantiateDungeonAsset("Stair", root, new Vector3(0f, -0.34f, -1.55f), new Vector3(1.15f, 0.16f, 0.55f), Quaternion.Euler(0f, 180f, 0f));

        // 외곽 바닥 좌우의 용암 틈새(TraitFall/ToonLava)로 던전의 심연 분위기 연출
        for (int side = -1; side <= 1; side += 2)
        {
            var lavaTrench = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lavaTrench.name = side < 0 ? "AbyssalLavaChannel_L" : "AbyssalLavaChannel_R";
            lavaTrench.transform.SetParent(root, false);
            lavaTrench.transform.localPosition = new Vector3(side * 5.6f, -0.27f, -4.4f);
            lavaTrench.transform.localScale = new Vector3(2.2f, 0.06f, 5.2f);
            ApplyMaterial(lavaTrench, _matLavaAccent);

            // 돌 난간 림으로 용암 채널 마감
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rim.name = side < 0 ? "LavaChannelRim_L" : "LavaChannelRim_R";
            rim.transform.SetParent(root, false);
            rim.transform.localPosition = new Vector3(side * 4.45f, -0.22f, -4.4f);
            rim.transform.localScale = new Vector3(0.24f, 0.18f, 5.4f);
            ApplyMaterial(rim, _matBrickBackdrop);
        }

        // 좌우 외곽 깃발 배너 (Wall_Chiseled 앞면에 걸리도록 z = -0.46f 배치)
        var flagL = InstantiateDungeonAsset("Flag.004", root, new Vector3(-4.55f, 4.28f, -0.46f), new Vector3(0.72f, 0.72f, 0.72f), Quaternion.Euler(0f, -90f, 0f));
        if (flagL != null) _swayingBanners.Add(flagL.transform);
        var flagR = InstantiateDungeonAsset("Flag.004", root, new Vector3(4.55f, 4.28f, -0.46f), new Vector3(0.72f, 0.72f, 0.72f), Quaternion.Euler(0f, -90f, 0f));
        if (flagR != null) _swayingBanners.Add(flagR.transform);

        // 측면 구석 던전 소품 (보물상자 & 가마솥)
        InstantiateDungeonAsset("SquareChest_Bottom", root, new Vector3(-4.15f, -0.10f, -1.65f), new Vector3(0.85f, 0.85f, 0.85f), Quaternion.Euler(0f, 22f, 0f));
        InstantiateDungeonAsset("SquareChest_Top", root, new Vector3(-4.15f, 0.34f, -1.65f), new Vector3(0.85f, 0.85f, 0.85f), Quaternion.Euler(0f, 22f, 0f));
        InstantiateDungeonAsset("Cauldron", root, new Vector3(4.25f, -0.10f, -1.55f), new Vector3(0.90f, 0.90f, 0.90f), Quaternion.identity);
    }

    private void BuildHeroTorches(Transform root)
    {
        BuildSingleWallTorch(
            root,
            "Torch3D_Left",
            new Vector3(-2.55f, 2.48f, -1.14f),
            Quaternion.Euler(-4f, 168f, 0f),
            out _leftPointLight);

        BuildSingleWallTorch(
            root,
            "Torch3D_Right",
            new Vector3(2.55f, 2.48f, -1.14f),
            Quaternion.Euler(-4f, 192f, 0f),
            out _rightPointLight);
    }

    private void BuildSingleWallTorch(Transform root, string name, Vector3 localPos, Quaternion localRot, out Light pointLight)
    {
        var torchAnchor = new GameObject(name);
        torchAnchor.transform.SetParent(root, false);
        torchAnchor.transform.localPosition = localPos;
        torchAnchor.transform.localRotation = localRot;

        var torchMesh = InstantiateDungeonAsset("Torch.001", torchAnchor.transform, Vector3.zero, new Vector3(0.95f, 0.95f, 0.95f), Quaternion.identity);
        if (torchMesh != null)
        {
            // 인게임(4_GameScene) 성벽 횃불과 동일하게 Torch.001 자식으로 Fire_Effect(상승 불티 VFX) 부착
            InstantiateDungeonAsset("Fire_Effect", torchMesh.transform, new Vector3(0f, 0.35f, 0.25f), new Vector3(0.7f, 0.7f, 0.7f), Quaternion.identity);

            var pSystems = torchMesh.GetComponentsInChildren<ParticleSystem>(true);
            foreach (var ps in pSystems)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = true;
                main.useUnscaledTime = true;
                if (main.loop) main.prewarm = true;
                ps.Simulate(1.0f, true, false);
                ps.Play(true);
                _particleSystems.Add(ps);
            }
        }

        // 인게임 Torch.001의 Point Light 설정(위치·색상·강도)을 반영한 따뜻한 주황빛 포인트 라이트
        var lightObj = new GameObject("Torch3DPointLight", typeof(Light));
        lightObj.transform.SetParent(torchAnchor.transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 0.404f, 0.616f);
        pointLight = lightObj.GetComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = new Color(1.0f, 0.48f, 0.15f, 1.0f);
        pointLight.range = 4.2f;
        pointLight.intensity = 3.2f;
        pointLight.shadows = LightShadows.None;
    }

    private GameObject InstantiateDungeonAsset(string prefabName, Transform parent, Vector3 localPos, Vector3 localScale, Quaternion localRot)
    {
        var prefab = Resources.Load<GameObject>("Prefabs/DungeonDiorama/" + prefabName);
#if UNITY_EDITOR
        if (prefab == null)
        {
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Gridness Studios/Elementary Dungeon Pack Lite/Prefabs/{prefabName}.prefab");
        }
        if (prefab == null)
        {
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Gridness Studios/Elementary Dungeon Pack Lite/VFX/{prefabName}.prefab");
        }
#endif
        if (prefab == null) return null;

        var go = Instantiate(prefab, parent);
        go.name = prefabName;
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;

        foreach (var col in go.GetComponentsInChildren<Collider>(true))
        {
            col.enabled = false;
        }
        foreach (var l in go.GetComponentsInChildren<Light>(true))
        {
            l.enabled = false;
        }
        return go;
    }

    private static void ApplyMaterial(GameObject go, Material mat)
    {
        if (go == null) return;
        var col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
        var rend = go.GetComponent<Renderer>();
        if (rend != null && mat != null)
        {
            rend.sharedMaterial = mat;
        }
    }

    private void EnsureSceneCamera()
    {
        if (_sceneCamera != null) return;
        _sceneCamera = Camera.main;
        if (_sceneCamera == null)
        {
            var camObj = GameObject.Find("HCam");
            if (camObj != null) _sceneCamera = camObj.GetComponent<Camera>();
        }
        if (_sceneCamera != null && !_hasSavedCamState)
        {
            _savedCamPos = _sceneCamera.transform.position;
            _savedCamRot = _sceneCamera.transform.rotation;
            _savedCamFov = _sceneCamera.fieldOfView;
            _savedCamClearFlags = _sceneCamera.clearFlags;
            _savedCamBgColor = _sceneCamera.backgroundColor;
            _hasSavedCamState = true;
        }
    }

    private void ApplyCameraToTitleBackdrop(bool active)
    {
        EnsureSceneCamera();
        if (_sceneCamera == null) return;

        if (active)
        {
            _sceneCamera.transform.position = WorldOrigin + CameraLocalPos;
            _sceneCamera.transform.rotation = Quaternion.Euler(CameraLocalEuler);
            _sceneCamera.fieldOfView = CameraFov;
            _sceneCamera.clearFlags = CameraClearFlags.SolidColor;
            _sceneCamera.backgroundColor = new Color(0.025f, 0.02f, 0.045f, 1f);

            var urpData = _sceneCamera.GetComponent<UniversalAdditionalCameraData>();
            if (urpData != null)
            {
                urpData.renderPostProcessing = true;
            }

            var camCtrl = _sceneCamera.GetComponent<HLobbyCamCtrl>();
            if (camCtrl != null)
            {
                camCtrl.Initialized();
            }
        }
        else if (_hasSavedCamState && _worldRoot != null)
        {
            _sceneCamera.transform.position = _savedCamPos;
            _sceneCamera.transform.rotation = _savedCamRot;
            _sceneCamera.fieldOfView = _savedCamFov;
            _sceneCamera.clearFlags = _savedCamClearFlags;
            _sceneCamera.backgroundColor = _savedCamBgColor;
        }
    }

    private void SetStraySceneLightsSuppressed(bool suppress)
    {
        if (suppress)
        {
            var allLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var carousel = HDungeonStagePreviewCarousel.Instance;
            foreach (var l in allLights)
            {
                if (l == null || l.type != LightType.Directional || !l.enabled) continue;
                bool isTitleLight = _worldRoot != null && l.transform.IsChildOf(_worldRoot.transform);
                bool isCarouselLight = carousel != null && (l.transform.IsChildOf(carousel.transform) ||
                    (carousel.WorldRoot != null && l.transform.IsChildOf(carousel.WorldRoot.transform)));
                if (!isTitleLight && !isCarouselLight)
                {
                    l.enabled = false;
                    if (!_disabledSceneLights.Contains(l)) _disabledSceneLights.Add(l);
                }
            }
        }
        else
        {
            var carousel = HDungeonStagePreviewCarousel.Instance;
            bool isCarouselActive = carousel != null && carousel.WorldRoot != null && carousel.WorldRoot.activeInHierarchy;
            if (!isCarouselActive)
            {
                for (int i = 0; i < _disabledSceneLights.Count; i++)
                {
                    if (_disabledSceneLights[i] != null) _disabledSceneLights[i].enabled = true;
                }
            }
            _disabledSceneLights.Clear();
        }
    }

    private void Update()
    {
        if (!_isVisible || !Application.isPlaying) return;

        float t = Time.unscaledTime;

        if (_leftPointLight != null)
        {
            _leftPointLight.intensity = 3.2f + 0.42f * Mathf.Sin(t * 9.8f) + 0.22f * Mathf.Cos(t * 17.2f);
        }
        if (_rightPointLight != null)
        {
            _rightPointLight.intensity = 3.2f + 0.42f * Mathf.Sin(t * 10.4f + 1.8f) + 0.22f * Mathf.Cos(t * 16.1f + 0.9f);
        }

        for (int i = 0; i < _swayingBanners.Count; i++)
        {
            var banner = _swayingBanners[i];
            if (banner != null)
            {
                float sway = Mathf.Sin(t * 1.4f + i * 1.3f) * 2.5f;
                banner.localRotation = Quaternion.Euler(sway, -90f, 0f);
            }
        }
    }

    /// <summary>타이틀 3D 배경 표시 여부 및 조명·카메라 격리를 전환합니다.</summary>
    public void SetVisible(bool visible)
    {
        _isVisible = visible;
        if (_worldRoot != null)
        {
            _worldRoot.SetActive(visible);
        }

        SetStraySceneLightsSuppressed(visible);
        ApplyCameraToTitleBackdrop(visible);

        if (visible && Application.isPlaying)
        {
            for (int i = 0; i < _particleSystems.Count; i++)
            {
                var ps = _particleSystems[i];
                if (ps != null && !ps.isPlaying) ps.Play(true);
            }
        }
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
        SetStraySceneLightsSuppressed(false);
        if (_worldRoot != null && Application.isPlaying)
        {
            Destroy(_worldRoot);
        }
        for (int i = 0; i < _runtimeAllocatedMaterials.Count; i++)
        {
            if (_runtimeAllocatedMaterials[i] != null)
                Destroy(_runtimeAllocatedMaterials[i]);
        }
        _runtimeAllocatedMaterials.Clear();
    }
}
