using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 튜토리얼 예시 시연용 독립 3D 던전 스테이지.
/// 실제 플레이어나 본 게임 코스를 건드리지 않고 격리된 공간(2500, 600, 2500)에
/// 성벽 기둥·촛불·수정·용암 심연과 석재 단차·이동 발판·슬라임 도약 발판·깃발 목표 지점을 배치해
/// 1600x900 고해상도 RenderTexture로 선명한 실시간 3D 데모 영상을 송출합니다.
/// </summary>
public class HTutorialVideoStage : MonoBehaviour
{
    public static readonly Vector3 StageOrigin = new Vector3(2500f, 600f, 2500f);

    public Camera demoCamera;
    public RenderTexture renderTexture;
    public HTutorialGhostPuppet puppet;

    /// <summary>현재 튜토리얼 스테이지의 월드 기준 원점</summary>
    public Vector3 StageRootPos => transform.position;

    /// <summary>챕터 3 특성 카드 장착 대상 발판의 월드 중심 좌표 (UI 카드 드래그 목표점 계산용)</summary>
    public Vector3 CardPadWorldPos => _cardPadPlatform != null
        ? _cardPadPlatform.transform.position + Vector3.up * 0.55f
        : StageRootPos + new Vector3(-0.9f, 0.5f, 3.0f);

    /// <summary>챕터 3 움직이는 발판(배치 불가 시연용)의 현재 월드 중심 좌표</summary>
    public Vector3 MovingPadWorldPos => _movingDemoPlatform != null
        ? _movingDemoPlatform.transform.position + Vector3.up * 0.45f
        : StageRootPos + new Vector3(2.8f, 0.65f, 2.0f);

    // 챕터별 발판 및 장식 오브젝트
    private GameObject _startPlatform;
    private GameObject _nextPlatform;
    private GameObject _wallPlatform;
    private GameObject _ledgePromptObj;
    private GameObject _cardPadPlatform;
    private Renderer _cardPadRenderer;
    private Renderer[] _cardPadRuneRenderers;
    private TextMeshPro _cardPadLabel3D;
    private GameObject _movingDemoRoot;
    private GameObject _movingDemoPlatform;
    private Renderer _movingDemoRenderer;
    private TextMeshPro _movingDenyLabel3D;
    private GameObject _highGoalPlatform;

    // 캐릭터 접지 그림자 디스크
    private GameObject _puppetShadowQuad;
    private Renderer _puppetShadowRenderer;
    private Material _puppetShadowMat;
    private Texture2D _puppetShadowTex;

    // 머티리얼 캐시
    private Material _dungeonBrickMat;
    private Material _trimStoneMat;
    private Material _ironTrimMat;
    private Material _cardPadDefaultMat;
    private Material _cardPadHoverMat;
    private Material _cardPadRuneMat;
    private Material _slimeMat;
    private Material _movingDefaultMat;
    private Material _movingDenyMat;
    private Material _lavaMat;

    // 쿼터뷰 카메라 팔로우 파라미터
    private int _currentChapter = 1;
    private Vector3 _camFocusPos;
    private float _camYaw = 26f;
    private float _camPitch = 24f;
    private float _camDist = 8.0f;

    private Coroutine _padSquashRoutine;
    private float _movingDemoTime = 0f;
    private bool _isMovingDenied = false;
    private readonly Vector3 _cardPadBaseScale = new Vector3(3.4f, 1.0f, 3.4f);
    private readonly Vector3 _movingBaseLocalPos = new Vector3(3.8f, 0.25f, 2.8f);

    public static HTutorialVideoStage CreateStage()
    {
        // 혹시 남은 이전 시연 스테이지가 있으면 제거해 동일 좌표 중복 겹침 방지
        foreach (var existing in FindObjectsByType<HTutorialVideoStage>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (existing != null) existing.Cleanup();
        }

        var root = new GameObject("[TutorialDemoStage]");
        root.transform.position = StageOrigin;

        var stage = root.AddComponent<HTutorialVideoStage>();
        stage.BuildEnvironment();
        return stage;
    }

    private void BuildEnvironment()
    {
        LoadRealDungeonMaterials();
        CreateLighting();
        CloneOrBuildDungeonBackdrop();
        CreateDungeonPlatforms();
        CreateCameraAndRenderTexture();
        CreatePuppetDropShadow();
        SpawnDemoPuppet();
    }

    private void LoadRealDungeonMaterials()
    {
        var fallbackLitShader = Shader.Find("TraitFall/ToonWorldTexture")
            ?? Shader.Find("Universal Render Pipeline/Lit")
            ?? Shader.Find("Standard")
            ?? Shader.Find("Diffuse");
        var fallbackUnlitShader = Shader.Find("TraitFall/ToonTextured")
            ?? Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Unlit/Color");

        // 1. 실제 인게임 던전 벽돌 발판 머티리얼 (Resources 경유로 PC·모바일 빌드 동일 동작)
        Material brickSrc = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
#if UNITY_EDITOR
        if (brickSrc == null)
        {
            brickSrc = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/M_DungeonBrickPlatform.mat");
        }
#endif
        _dungeonBrickMat = brickSrc != null
            ? new Material(brickSrc)
            : new Material(fallbackLitShader) { color = new Color(0.32f, 0.30f, 0.28f) };

        // 2. 석재 테두리·기둥용 다크 스톤 벽돌 머티리얼 (Resources 공용 에셋 사용 — 모바일 빌드 누락 방지)
        Material backdropBrickSrc = Resources.Load<Material>("Materials/Lobby3D/M_Lobby_BrickBackdrop");
        if (backdropBrickSrc != null)
        {
            _trimStoneMat = new Material(backdropBrickSrc);
        }
        else
        {
            _trimStoneMat = new Material(_dungeonBrickMat);
            SetMaterialTint(_trimStoneMat, new Color(0.45f, 0.42f, 0.52f, 1f));
        }

        // 철제 레일·테두리는 URP/Lit 런타임 생성 대신 Resources의 TraitFall/ToonTextured 에셋 기반 사용
        Material ironSrc = Resources.Load<Material>("Materials/Lobby3D/M_Carousel_AbyssPillar");
        _ironTrimMat = ironSrc != null
            ? new Material(ironSrc)
            : new Material(fallbackUnlitShader);
        SetMaterialTint(_ironTrimMat, new Color(0.18f, 0.19f, 0.24f, 1f));
        if (_ironTrimMat.HasProperty("_ShadowColor")) _ironTrimMat.SetColor("_ShadowColor", new Color(0.10f, 0.10f, 0.16f, 1f));
        if (_ironTrimMat.HasProperty("_RimColor")) _ironTrimMat.SetColor("_RimColor", new Color(0.28f, 0.32f, 0.42f, 1f));

        // 3. 카드 설치 전 석재 발판 & 드래그 호버 하이라이트 머티리얼
        _cardPadDefaultMat = CreateTiledBrickMaterial(_dungeonBrickMat, 1.4f, 1.4f);
        _cardPadHoverMat = CreateTiledBrickMaterial(_dungeonBrickMat, 1.4f, 1.4f);
        SetMaterialTint(_cardPadHoverMat, new Color(1.08f, 0.94f, 0.38f, 1f));
        if (_cardPadHoverMat.HasProperty("_RimColor")) _cardPadHoverMat.SetColor("_RimColor", new Color(0.95f, 0.80f, 0.20f, 1f));

        Material runeSrc = Resources.Load<Material>("Materials/Lobby3D/M_Lobby_RuneGlow");
        _cardPadRuneMat = runeSrc != null
            ? new Material(runeSrc)
            : new Material(fallbackUnlitShader);
        SetRuneGlowColor(new Color(0.95f, 0.78f, 0.28f, 1f));

        // 4. 실제 슬라임 도약 머티리얼 (M_Passive_Slime)
        Material slimeSrc = PuzzleInteractableObject.GetPassiveMaterial(E_CardEffect.Jump)
            ?? Resources.Load<Material>("Materials/PassivePlatforms/M_Passive_Slime");
#if UNITY_EDITOR
        if (slimeSrc == null)
        {
            slimeSrc = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/PassivePlatforms/M_Passive_Slime.mat");
        }
#endif
        _slimeMat = slimeSrc != null
            ? new Material(slimeSrc)
            : new Material(fallbackLitShader) { color = new Color(0.25f, 0.92f, 0.45f) };

        // 5. 움직이는 발판 머티리얼: 인게임 HMovingBlock과 동일한 TraitFall/ToonWorldTexture 기반
        // (기존 MT_JumpPlatform은 Resources에 없어 모바일 빌드 시 URP/Lit 폴백으로 깨지던 문제 수정)
        _movingDefaultMat = CreateTiledBrickMaterial(_dungeonBrickMat, 1.4f, 1.4f);
        SetMaterialTint(_movingDefaultMat, new Color(0.62f, 0.86f, 1.05f, 1f));
        if (_movingDefaultMat.HasProperty("_ShadowColor")) _movingDefaultMat.SetColor("_ShadowColor", new Color(0.28f, 0.42f, 0.66f, 1f));
        if (_movingDefaultMat.HasProperty("_RimColor")) _movingDefaultMat.SetColor("_RimColor", new Color(0.32f, 0.65f, 0.90f, 1f));

        _movingDenyMat = CreateTiledBrickMaterial(_dungeonBrickMat, 1.4f, 1.4f);
        SetMaterialTint(_movingDenyMat, new Color(1.15f, 0.32f, 0.28f, 1f));
        if (_movingDenyMat.HasProperty("_ShadowColor")) _movingDenyMat.SetColor("_ShadowColor", new Color(0.55f, 0.14f, 0.16f, 1f));
        if (_movingDenyMat.HasProperty("_RimColor")) _movingDenyMat.SetColor("_RimColor", new Color(1.0f, 0.28f, 0.24f, 1f));

        // 6. 용암 바닥 머티리얼 (실제 1스테이지 Lava_DeathZone_Stage1 또는 Resources 공용 용암 머티리얼)
        Material lavaSrc = null;
        var realDungeon = GameObject.Find("[Stage_1_DungeonMap]");
        if (realDungeon != null)
        {
            var lavaTr = realDungeon.transform.Find("Lava_DeathZone_Stage1");
            if (lavaTr != null && lavaTr.TryGetComponent<Renderer>(out var lavaRen) && lavaRen.sharedMaterial != null)
            {
                lavaSrc = lavaRen.sharedMaterial;
            }
        }
        if (lavaSrc == null)
        {
            lavaSrc = Resources.Load<Material>("Materials/Lobby3D/M_Lobby_LavaAccent");
        }
#if UNITY_EDITOR
        if (lavaSrc == null)
        {
            lavaSrc = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/5_Renew/Materials/M_R_LavaTexture.mat")
                ?? UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Stylized Lava Materials/Lava01/M_Lava01.mat");
        }
#endif
        _lavaMat = lavaSrc != null
            ? new Material(lavaSrc)
            : new Material(fallbackUnlitShader) { color = new Color(0.95f, 0.34f, 0.07f, 1f) };
    }

    private static void SetMaterialTint(Material mat, Color tint)
    {
        if (mat == null) return;
        if (mat.HasProperty("_Color")) mat.color = tint;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", tint);
    }

    private Material CreateTiledBrickMaterial(Material baseBrick, float tileX, float tileY)
    {
        var mat = new Material(baseBrick);
        Vector2 scale = new Vector2(tileX, tileY);
        if (mat.HasProperty("_MainTex")) mat.mainTextureScale = scale;
        if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", scale);
        if (mat.HasProperty("_BumpMap")) mat.SetTextureScale("_BumpMap", scale);
        return mat;
    }

    private void CreateLighting()
    {
        // URP 단일 메인 섀도우 제약을 지키기 위해 튜토리얼 라이트는 shadows=None으로 두고
        // 부드러운 접지 그림자는 전용 DropShadow 디스크로 선명하게 표현합니다.
        var keyLightObj = new GameObject("DemoKeyLight", typeof(Light));
        keyLightObj.transform.SetParent(transform, false);
        keyLightObj.transform.localPosition = new Vector3(-4f, 9f, -5f);
        keyLightObj.transform.rotation = Quaternion.Euler(44f, 30f, 0f);
        var kl = keyLightObj.GetComponent<Light>();
        kl.type = LightType.Directional;
        kl.color = new Color(1.0f, 0.94f, 0.84f);
        kl.intensity = 1.32f;
        kl.shadows = LightShadows.None;

        var fillLightObj = new GameObject("DemoCoolRimLight", typeof(Light));
        fillLightObj.transform.SetParent(transform, false);
        fillLightObj.transform.localPosition = new Vector3(5f, 5f, 8f);
        fillLightObj.transform.rotation = Quaternion.Euler(26f, -145f, 0f);
        var fl = fillLightObj.GetComponent<Light>();
        fl.type = LightType.Directional;
        fl.color = new Color(0.48f, 0.65f, 0.95f);
        fl.intensity = 0.62f;
        fl.shadows = LightShadows.None;

        var lavaBounceObj = new GameObject("DemoLavaUnderLight", typeof(Light));
        lavaBounceObj.transform.SetParent(transform, false);
        lavaBounceObj.transform.localPosition = new Vector3(0f, -3.0f, 3f);
        lavaBounceObj.transform.rotation = Quaternion.Euler(-75f, 0f, 0f);
        var ul = lavaBounceObj.GetComponent<Light>();
        ul.type = LightType.Directional;
        ul.color = new Color(1.0f, 0.44f, 0.14f);
        ul.intensity = 0.48f;
        ul.shadows = LightShadows.None;

        CreateWarmPointLight("DungeonTorchLight_Left", new Vector3(-4.5f, 3.6f, 2.2f), 20f, new Color(1.0f, 0.66f, 0.28f), 2.4f);
        CreateWarmPointLight("DungeonTorchLight_Right", new Vector3(4.5f, 3.6f, 3.5f), 20f, new Color(1.0f, 0.62f, 0.26f), 2.3f);
        CreateWarmPointLight("DungeonTorchLight_Goal", new Vector3(-0.9f, 6.2f, 10.2f), 18f, new Color(1.0f, 0.72f, 0.34f), 2.0f);
    }

    private void CreateWarmPointLight(string name, Vector3 localPos, float range, Color color, float intensity)
    {
        var obj = new GameObject(name, typeof(Light));
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = localPos;
        var l = obj.GetComponent<Light>();
        l.type = LightType.Point;
        l.range = range;
        l.color = color;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
    }

    private void CloneOrBuildDungeonBackdrop()
    {
        var backdropRoot = new GameObject("DungeonBackdropStage");
        backdropRoot.transform.SetParent(transform, false);
        backdropRoot.transform.localPosition = Vector3.zero;

        // 1. 시연 스테이지 바로 아래 심연 전체를 채우는 생동감 있는 용암 바닥 (모든 씬 공통)
        var lavaFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lavaFloor.name = "TutorialLavaAbyss";
        lavaFloor.transform.SetParent(backdropRoot.transform, false);
        lavaFloor.transform.localPosition = new Vector3(0.5f, -3.95f, 5.5f);
        lavaFloor.transform.localScale = new Vector3(54f, 0.5f, 58f);
        Destroy(lavaFloor.GetComponent<Collider>());
        lavaFloor.GetComponent<Renderer>().sharedMaterial = _lavaMat;

        // 2. 가까이서 프레임의 완성도를 잡아주는 뒷 성벽 & 좌우 대칭 기둥 회랑
        CreateCleanBlock(backdropRoot.transform, "BackdropWall_Back", new Vector3(0.5f, 3.2f, 17.5f), new Vector3(32f, 18f, 1.6f), _trimStoneMat);
        CreateCleanBlock(backdropRoot.transform, "BackdropWall_Left", new Vector3(-11.5f, 2.5f, 4.5f), new Vector3(1.8f, 17f, 30f), _trimStoneMat);
        CreateCleanBlock(backdropRoot.transform, "BackdropWall_Right", new Vector3(12.5f, 2.5f, 4.5f), new Vector3(1.8f, 17f, 30f), _trimStoneMat);
        CreateCleanBlock(backdropRoot.transform, "BackdropCornice_Back", new Vector3(0.5f, 6.2f, 16.5f), new Vector3(26f, 0.55f, 0.9f), _ironTrimMat);

        // 3. 실제 던전 기둥, 횃불 프리팹 배치 (Resources 경유로 빌드에서도 동일 동작)
        var colPrefab = Resources.Load<GameObject>("Prefabs/DungeonDiorama/Column_Half");
        var torchPrefab = Resources.Load<GameObject>("Prefabs/DungeonDiorama/Torch.001");
        var torchFxPrefab = Resources.Load<GameObject>("Prefabs/PF_VFX_TorchFire_Red");

        Vector3[] pillarPositions =
        {
            new Vector3(-9.6f, -3.7f, 2.0f),
            new Vector3(11.0f, -3.7f, 2.0f),
            new Vector3(-9.6f, -3.7f, 8.2f),
            new Vector3(11.0f, -3.7f, 8.2f),
            new Vector3(-9.6f, -3.7f, 14.4f),
            new Vector3(11.0f, -3.7f, 14.4f),
        };

        for (int i = 0; i < pillarPositions.Length; i++)
        {
            Vector3 pPos = pillarPositions[i];
            if (colPrefab != null)
            {
                var col = Instantiate(colPrefab, backdropRoot.transform);
                col.transform.localPosition = pPos;
                col.transform.localScale = new Vector3(1.55f, 2.45f, 1.55f);
                PrepareDecorHierarchy(col);
            }
            else
            {
                CreateCleanBlock(backdropRoot.transform, $"StoneColumn_{i}", pPos + Vector3.up * 4.2f, new Vector3(1.3f, 9.0f, 1.3f), _trimStoneMat);
            }

            if (torchPrefab != null)
            {
                var torch = Instantiate(torchPrefab, backdropRoot.transform);
                float facingYaw = pPos.x < 0f ? 90f : -90f;
                torch.transform.localPosition = pPos + new Vector3(pPos.x < 0f ? 0.8f : -0.8f, 5.2f, 0f);
                torch.transform.localRotation = Quaternion.Euler(0f, facingYaw, 0f);
                torch.transform.localScale = Vector3.one * 1.45f;
                PrepareDecorHierarchy(torch);

                if (torchFxPrefab != null)
                {
                    var fx = Instantiate(torchFxPrefab, torch.transform);
                    fx.transform.localPosition = new Vector3(0f, 0.55f, 0.22f);
                    fx.transform.localScale = Vector3.one * 0.72f;
                    PrepareDecorHierarchy(fx);
                }
            }
        }

        // BackdropWall_Back이 연속된 던전 벽돌 배경을 제공하므로 틈이 생기는 Wall_Chiseled와 큐브형 PF_Env_Crystal은 배치하지 않음
        CreateAmbientEmberParticles(backdropRoot.transform);
    }

    private void CreateAmbientEmberParticles(Transform parent)
    {
        var emberObj = new GameObject("TutorialLavaEmbers", typeof(ParticleSystem));
        emberObj.transform.SetParent(parent, false);
        emberObj.transform.localPosition = new Vector3(0f, -2.5f, 4.5f);

        var ps = emberObj.GetComponent<ParticleSystem>();
        var main = ps.main;
        main.useUnscaledTime = true;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
        main.maxParticles = 45;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.72f, 0.22f, 0.9f),
            new Color(1.0f, 0.36f, 0.08f, 0.75f));

        var emission = ps.emission;
        emission.rateOverTime = 11f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(13f, 0.5f, 16f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.y = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
        vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

        var renderer = emberObj.GetComponent<ParticleSystemRenderer>();
        var emberMat = Resources.Load<Material>("Materials/Lobby3D/M_Lobby_TorchSpark");
#if UNITY_EDITOR
        if (emberMat == null)
        {
            emberMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/5_Renew/Materials/FX/M_R_FX_Ember.mat");
        }
#endif
        if (emberMat != null)
        {
            renderer.sharedMaterial = emberMat;
        }
    }

    private static void PrepareDecorHierarchy(GameObject root)
    {
        if (root == null) return;
        foreach (var h in root.GetComponentsInChildren<HJumpMapHazard>(true))
        {
            if (h != null) Destroy(h);
        }
        foreach (var c in root.GetComponentsInChildren<Collider>(true))
        {
            if (c != null) Destroy(c);
        }
        foreach (var a in root.GetComponentsInChildren<AudioSource>(true))
        {
            if (a != null) Destroy(a);
        }
        foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (ps == null) continue;
            var main = ps.main;
            main.useUnscaledTime = true;
        }
    }

    private GameObject CreateCleanBlock(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPos;
        cube.transform.localScale = scale;

        if (cube.TryGetComponent<Collider>(out var col)) Destroy(col);
        cube.GetComponent<Renderer>().sharedMaterial = mat;
        return cube;
    }

    /// <summary>
    /// 윗면 석재 데크 + 하단 성곽 띠 장식 + 심연까지 뻗은 받침 기둥을 함께 세워
    /// 공중에 뜬 단조로운 박스 대신 입체적인 던전 발판 구조를 만듭니다.
    /// </summary>
    private GameObject BuildFramedPlatform(
        string name, Vector3 localPos, Vector3 deckSize,
        Material deckMat, bool addSupportPillar = true, Material pillarMat = null)
    {
        var root = new GameObject(name);
        root.transform.SetParent(transform, false);
        root.transform.localPosition = localPos;

        CreateCleanBlock(root.transform, "Deck", Vector3.zero, deckSize, deckMat);

        // 하부 코니스 석재 테두리 (Deck 바로 아래에 겹침 없이 맞물리도록 배치)
        Vector3 trimPos = new Vector3(0f, -deckSize.y * 0.5f - 0.11f, 0f);
        Vector3 trimScale = new Vector3(deckSize.x - 0.16f, 0.22f, deckSize.z - 0.16f);
        CreateCleanBlock(root.transform, "Trim", trimPos, trimScale, _trimStoneMat);

        if (addSupportPillar)
        {
            float pillarTopY = -deckSize.y * 0.5f - 0.22f;
            float pillarHeight = Mathf.Max(5.6f, (localPos.y + pillarTopY) - (-4.35f));
            Vector3 pillarPos = new Vector3(0f, pillarTopY - pillarHeight * 0.5f, 0f);
            Vector3 pillarScale = new Vector3(
                Mathf.Max(1.4f, deckSize.x * 0.52f),
                pillarHeight,
                Mathf.Max(1.4f, deckSize.z * 0.52f));
            CreateCleanBlock(root.transform, "BasePillar", pillarPos, pillarScale, pillarMat != null ? pillarMat : _trimStoneMat);
        }

        return root;
    }

    private void CreateDungeonPlatforms()
    {
        Material startBrickMat = CreateTiledBrickMaterial(_dungeonBrickMat, 2.2f, 2.2f);
        Material nextBrickMat = CreateTiledBrickMaterial(_dungeonBrickMat, 1.8f, 1.8f);
        Material wallBrickMat = CreateTiledBrickMaterial(_dungeonBrickMat, 2.0f, 1.6f);

        // 1. 시작 석재 발판
        _startPlatform = BuildFramedPlatform("Plat_Tutorial_Start", Vector3.zero, new Vector3(5.5f, 1.0f, 6.0f), startBrickMat);

        // 2. 챕터 1 전용: 점프로 건너가는 다음 석재 발판 + 장식 깃발
        _nextPlatform = BuildFramedPlatform("Plat_Tutorial_Next", new Vector3(0f, 0f, 6.8f), new Vector3(4.8f, 1.0f, 4.8f), nextBrickMat);

        // 3. 챕터 2 전용: 파쿠르 벽 오르기용 높은 성벽 단차 + 양끝 흉벽 보루 (전면 Z = 2.95, 상단 Y = 2.80)
        _wallPlatform = BuildFramedPlatform("Plat_Tutorial_HighWall", new Vector3(0f, 0.9f, 4.75f), new Vector3(5.2f, 3.8f, 3.6f), wallBrickMat, addSupportPillar: false);
        CreateCleanBlock(_wallPlatform.transform, "WallBattlement_L", new Vector3(-2.15f, 2.225f, 1.15f), new Vector3(0.75f, 0.65f, 0.75f), _trimStoneMat);
        CreateCleanBlock(_wallPlatform.transform, "WallBattlement_R", new Vector3(2.15f, 2.225f, 1.15f), new Vector3(0.75f, 0.65f, 0.75f), _trimStoneMat);
        CreateCleanBlock(_wallPlatform.transform, "WallLedgeLip", new Vector3(0f, 1.83f, -1.88f), new Vector3(5.20f, 0.14f, 0.16f), _ironTrimMat);
        CreateLedgeClimbWorldPrompt();

        // 4. 챕터 3 전용: 카드 설치 대상 석재 발판 (왼쪽 중앙, 상단 Y = 0.45)
        var cardPadRoot = new GameObject("Plat_Tutorial_CardTargetRoot");
        cardPadRoot.transform.SetParent(transform, false);
        cardPadRoot.transform.localPosition = new Vector3(-0.9f, -0.05f, 3.0f);

        _cardPadPlatform = CreateCleanBlock(cardPadRoot.transform, "Plat_Tutorial_CardTarget", Vector3.zero, _cardPadBaseScale, _cardPadDefaultMat);
        _cardPadRenderer = _cardPadPlatform.GetComponent<Renderer>();

        CreateCleanBlock(cardPadRoot.transform, "CardPadPillar", new Vector3(0f, -3.42f, 0f), new Vector3(2.0f, 5.4f, 2.0f), _trimStoneMat);
        CreateCleanBlock(cardPadRoot.transform, "CardPadBaseCollar", new Vector3(0f, -0.61f, 0f), new Vector3(3.0f, 0.22f, 3.0f), _ironTrimMat);

        // 네 모서리 룬 기둥(호버/설치 시 함께 빛남)
        _cardPadRuneRenderers = new Renderer[4];
        Vector3[] runeOffsets =
        {
            new Vector3(-1.48f, 0.58f, -1.48f),
            new Vector3(1.48f, 0.58f, -1.48f),
            new Vector3(-1.48f, 0.58f, 1.48f),
            new Vector3(1.48f, 0.58f, 1.48f),
        };
        for (int i = 0; i < 4; i++)
        {
            var rune = CreateCleanBlock(cardPadRoot.transform, $"RuneBollard_{i}", runeOffsets[i], new Vector3(0.24f, 0.16f, 0.24f), _cardPadRuneMat);
            _cardPadRuneRenderers[i] = rune.GetComponent<Renderer>();
        }
        CreateCardPadFloatingLabel();

        // 5. 챕터 3 전용: 움직이는 발판 (배치 불가 비교 시연용 — 오른쪽)
        CreateMovingDemoPlatform();

        // 6. 챕터 3 전용: 슬라임 슈퍼 도약으로 올라가는 고공 성벽 발판 + 흉벽 보루
        _highGoalPlatform = BuildFramedPlatform("Plat_Tutorial_HighGoal", new Vector3(-0.9f, 4.0f, 10.2f), new Vector3(5.0f, 1.0f, 4.8f), nextBrickMat, pillarMat: wallBrickMat);
        CreateCleanBlock(_highGoalPlatform.transform, "GoalBattlement_L", new Vector3(-2.05f, 0.825f, 1.95f), new Vector3(0.75f, 0.65f, 0.75f), _trimStoneMat);
        CreateCleanBlock(_highGoalPlatform.transform, "GoalBattlement_R", new Vector3(2.05f, 0.825f, 1.95f), new Vector3(0.75f, 0.65f, 0.75f), _trimStoneMat);
    }

    private void CreateMovingDemoPlatform()
    {
        _movingDemoRoot = new GameObject("Plat_Tutorial_MovingDemoGroup");
        _movingDemoRoot.transform.SetParent(transform, false);
        _movingDemoRoot.transform.localPosition = Vector3.zero;

        // 왕복 궤적을 한눈에 보여주는 철제 레일 (블록 하단과 0.045m 간격 유지)
        CreateCleanBlock(
            _movingDemoRoot.transform,
            "MovingRailBar",
            _movingBaseLocalPos + new Vector3(0f, -0.44f, 0f),
            new Vector3(4.0f, 0.14f, 0.26f),
            _ironTrimMat);

        // 실제 이동 발판 본체 (측면 트림과 겹침/Z-fighting 없도록 좌우 X=±1.30 바깥에 밀착 배치)
        _movingDemoPlatform = new GameObject("Plat_Tutorial_MovingBlock");
        _movingDemoPlatform.transform.SetParent(_movingDemoRoot.transform, false);
        _movingDemoPlatform.transform.localPosition = _movingBaseLocalPos;

        var blockMesh = CreateCleanBlock(
            _movingDemoPlatform.transform,
            "MovingBlockBody",
            Vector3.zero,
            new Vector3(2.6f, 0.65f, 2.6f),
            _movingDefaultMat);
        _movingDemoRenderer = blockMesh.GetComponent<Renderer>();

        CreateCleanBlock(_movingDemoPlatform.transform, "MovingSideTrim_L", new Vector3(-1.35f, 0f, 0f), new Vector3(0.10f, 0.48f, 2.46f), _ironTrimMat);
        CreateCleanBlock(_movingDemoPlatform.transform, "MovingSideTrim_R", new Vector3(1.35f, 0f, 0f), new Vector3(0.10f, 0.48f, 2.46f), _ironTrimMat);

        var denyObj = new GameObject("MovingDenyLabel3D");
        denyObj.transform.SetParent(_movingDemoRoot.transform, false);
        denyObj.transform.localPosition = _movingBaseLocalPos + new Vector3(0f, 1.25f, 0f);

        _movingDenyLabel3D = denyObj.AddComponent<TextMeshPro>();
        _movingDenyLabel3D.text = "<color=#E0F7FF><b>[이동 발판]</b></color>";
        _movingDenyLabel3D.fontSize = 2.15f;
        _movingDenyLabel3D.alignment = TextAlignmentOptions.Center;
        _movingDenyLabel3D.outlineWidth = 0.32f;
        _movingDenyLabel3D.outlineColor = new Color32(12, 12, 18, 245);

        var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (font != null) _movingDenyLabel3D.font = font;
    }

    private void CreateLedgeClimbWorldPrompt()
    {
        _ledgePromptObj = new GameObject("LedgeClimbPrompt3D");
        _ledgePromptObj.transform.SetParent(transform, false);
        _ledgePromptObj.transform.localPosition = new Vector3(0f, 3.45f, 2.95f);

        var tmp = _ledgePromptObj.AddComponent<TextMeshPro>();
        tmp.text = "<color=#FFE880><b>[SPACE] 오르기!</b></color>";
        tmp.fontSize = 2.6f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.outlineWidth = 0.25f;
        tmp.outlineColor = new Color32(15, 10, 5, 240);

        var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (font != null) tmp.font = font;

        _ledgePromptObj.SetActive(false);
    }

    private void CreateCardPadFloatingLabel()
    {
        var labelObj = new GameObject("CardPadGuideLabel3D");
        labelObj.transform.SetParent(transform, false);
        labelObj.transform.localPosition = new Vector3(-0.9f, 1.35f, 3.0f);

        _cardPadLabel3D = labelObj.AddComponent<TextMeshPro>();
        _cardPadLabel3D.text = "<color=#FFEE00><b>[배치 가능]</b></color>";
        _cardPadLabel3D.fontSize = 2.4f;
        _cardPadLabel3D.alignment = TextAlignmentOptions.Center;
        _cardPadLabel3D.outlineWidth = 0.25f;
        _cardPadLabel3D.outlineColor = new Color32(10, 12, 18, 240);

        var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (font != null) _cardPadLabel3D.font = font;

        labelObj.SetActive(false);
    }

    private void CreatePuppetDropShadow()
    {
        const int texSize = 64;
        _puppetShadowTex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false)
        {
            name = "TutorialDropShadowTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float half = (texSize - 1) * 0.5f;
        for (int y = 0; y < texSize; y++)
        {
            for (int x = 0; x < texSize; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - d);
                alpha = alpha * alpha * 0.62f;
                _puppetShadowTex.SetPixel(x, y, new Color(0.03f, 0.02f, 0.05f, alpha));
            }
        }
        _puppetShadowTex.Apply(false, true);

        Shader shadowShader = Shader.Find("Sprites/Default")
            ?? Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Unlit/Transparent");
        _puppetShadowMat = new Material(shadowShader);
        _puppetShadowMat.mainTexture = _puppetShadowTex;
        _puppetShadowMat.color = Color.white;
        if (_puppetShadowMat.HasProperty("_BaseMap")) _puppetShadowMat.SetTexture("_BaseMap", _puppetShadowTex);
        if (_puppetShadowMat.HasProperty("_BaseColor")) _puppetShadowMat.SetColor("_BaseColor", Color.white);
        if (_puppetShadowMat.HasProperty("_Surface"))
        {
            _puppetShadowMat.SetFloat("_Surface", 1f);
            _puppetShadowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _puppetShadowMat.SetOverrideTag("RenderType", "Transparent");
        }
        if (_puppetShadowMat.HasProperty("_SrcBlend")) _puppetShadowMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (_puppetShadowMat.HasProperty("_DstBlend")) _puppetShadowMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (_puppetShadowMat.HasProperty("_ZWrite")) _puppetShadowMat.SetFloat("_ZWrite", 0f);
        _puppetShadowMat.renderQueue = 3000;

        _puppetShadowQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        _puppetShadowQuad.name = "PuppetDropShadow";
        _puppetShadowQuad.transform.SetParent(transform, false);
        _puppetShadowQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        if (_puppetShadowQuad.TryGetComponent<Collider>(out var col)) Destroy(col);
        _puppetShadowRenderer = _puppetShadowQuad.GetComponent<Renderer>();
        _puppetShadowRenderer.sharedMaterial = _puppetShadowMat;
    }

    private void UpdatePuppetDropShadow()
    {
        if (_puppetShadowQuad == null || puppet == null) return;

        Vector3 localPos = puppet.transform.position - StageRootPos;
        float groundY = ResolveSurfaceY(localPos.x, localPos.z, out bool hasSurface);
        if (!hasSurface)
        {
            _puppetShadowQuad.SetActive(false);
            return;
        }

        float footY = localPos.y - 1.0f;
        float height = Mathf.Max(0f, footY - groundY);
        if (height > 6.5f)
        {
            _puppetShadowQuad.SetActive(false);
            return;
        }

        _puppetShadowQuad.SetActive(true);
        _puppetShadowQuad.transform.position = StageRootPos + new Vector3(localPos.x, groundY + 0.025f, localPos.z);
        float scale = Mathf.Lerp(1.18f, 0.52f, Mathf.Clamp01(height / 4.2f));
        _puppetShadowQuad.transform.localScale = new Vector3(scale, scale, 1f);

        float alpha = Mathf.Lerp(0.88f, 0.24f, Mathf.Clamp01(height / 4.2f));
        if (_puppetShadowMat != null)
        {
            Color col = new Color(1f, 1f, 1f, alpha);
            if (_puppetShadowMat.HasProperty("_BaseColor")) _puppetShadowMat.SetColor("_BaseColor", col);
            else if (_puppetShadowMat.HasProperty("_Color")) _puppetShadowMat.color = col;
        }
    }

    private float ResolveSurfaceY(float lx, float lz, out bool hasSurface)
    {
        hasSurface = true;
        if (_currentChapter == 1)
        {
            if (Mathf.Abs(lx) <= 2.75f && lz >= -3.0f && lz <= 3.0f) return 0.50f;
            if (Mathf.Abs(lx) <= 2.4f && lz >= 4.4f && lz <= 9.2f) return 0.50f;
        }
        else if (_currentChapter == 2)
        {
            if (Mathf.Abs(lx) <= 2.6f && lz >= 2.95f && lz <= 6.55f) return 2.80f;
            if (Mathf.Abs(lx) <= 2.75f && lz >= -3.4f && lz <= 2.6f) return 0.50f;
        }
        else
        {
            if (Mathf.Abs(lx + 0.9f) <= 2.5f && lz >= 7.8f && lz <= 12.6f) return 4.50f;
            if (Mathf.Abs(lx + 0.9f) <= 1.7f && lz >= 1.3f && lz <= 4.7f) return 0.45f;
            if (Mathf.Abs(lx + 0.9f) <= 2.75f && lz >= -5.4f && lz <= 0.6f) return 0.50f;
        }

        hasSurface = false;
        return -99f;
    }

    private static RenderTexture CreateDemoRenderTexture()
    {
        RenderTextureFormat colorFormat = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32)
            ? RenderTextureFormat.ARGB32
            : RenderTextureFormat.Default;

        (int w, int h)[] resCandidates = Application.isMobilePlatform
            ? new[] { (1280, 720), (1024, 576) }
            : new[] { (1600, 900), (1280, 720), (1024, 576) };
        int[] depthCandidates = { 24, 16 };

        foreach (var (w, h) in resCandidates)
        {
            foreach (int depth in depthCandidates)
            {
                var texture = new RenderTexture(w, h, depth, colorFormat)
                {
                    name = $"TutorialDemoRT_{w}x{h}",
                    antiAliasing = 1, // Android Vulkan 검은 화면 방지
                    useMipMap = false,
                    autoGenerateMips = false,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                if (texture.Create()) return texture;

                texture.Release();
                Destroy(texture);
            }
        }

        Debug.LogError("[HTutorialVideoStage] 시연 화면 렌더 텍스처를 만들 수 없습니다.");
        var fallback = new RenderTexture(512, 288, 16) { name = "TutorialDemoRenderTexture_Fallback" };
        fallback.Create();
        return fallback;
    }

    private void CreateCameraAndRenderTexture()
    {
        renderTexture = CreateDemoRenderTexture();

        var camObj = new GameObject("DemoDungeonCamera", typeof(Camera));
        camObj.transform.SetParent(transform, false);
        demoCamera = camObj.GetComponent<Camera>();
        demoCamera.allowMSAA = false;
        demoCamera.allowHDR = false;
        demoCamera.targetTexture = renderTexture;
        demoCamera.aspect = 16f / 9f;
        demoCamera.fieldOfView = 36f;
        demoCamera.nearClipPlane = 0.5f;
        demoCamera.farClipPlane = 80f;
        demoCamera.cullingMask = ~(1 << 5);

        HQuarterViewCamera.ApplyDarkAbyssBackground(demoCamera);
    }

    private void SpawnDemoPuppet()
    {
        GameObject puppetObj = new GameObject("TutorialGhostPuppet");
        puppetObj.transform.SetParent(transform, false);

        GameObject chSource = null;
        if (HPlatformerPlayer.I != null)
        {
            var chTr = HPlatformerPlayer.I.transform.Find("ch");
            if (chTr != null) chSource = chTr.gameObject;
        }
        if (chSource == null) chSource = Resources.Load<GameObject>("Characters/ch");
#if UNITY_EDITOR
        if (chSource == null) chSource = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Jong/ch.fbx");
#endif

        if (chSource != null)
        {
            var chClone = Instantiate(chSource, puppetObj.transform);
            chClone.name = "ch";
            chClone.SetActive(true);
        }
        else
        {
            var fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            fallback.name = "ch";
            fallback.transform.SetParent(puppetObj.transform, false);
            if (fallback.TryGetComponent<Collider>(out var col)) Destroy(col);
        }

        puppet = puppetObj.AddComponent<HTutorialGhostPuppet>();
        puppet.Initialize(this);
    }

    private void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f || dt > 0.1f) dt = 0.016f;

        // 챕터 3 움직이는 발판 왕복 애니메이션 (좌우 최대 이동 시에도 시작/카드 발판과 충분한 간격 유지)
        if (_currentChapter == 3 && _movingDemoPlatform != null)
        {
            _movingDemoTime += dt;
            float offsetX = Mathf.Sin(_movingDemoTime * 1.9f) * 0.85f;
            _movingDemoPlatform.transform.localPosition = _movingBaseLocalPos + new Vector3(offsetX, 0f, 0f);

            if (_movingDenyLabel3D != null && demoCamera != null)
            {
                _movingDenyLabel3D.transform.rotation = demoCamera.transform.rotation;
                float extraBob = _isMovingDenied ? Mathf.Sin(Time.unscaledTime * 8f) * 0.10f : 0f;
                _movingDenyLabel3D.transform.position = MovingPadWorldPos + new Vector3(0f, 0.85f + extraBob, 0f);
            }
        }

        if (demoCamera == null || puppet == null) return;

        Vector3 targetFocus = puppet.transform.position + new Vector3(0f, 0.25f, 0.35f);
        if (_currentChapter == 2)
        {
            targetFocus = Vector3.Lerp(puppet.transform.position, StageRootPos + new Vector3(0f, 2.25f, 2.6f), 0.32f);
        }
        else if (_currentChapter == 3)
        {
            bool isUpperGoalPhase =
                puppet.transform.position.y >= StageRootPos.y + 2.4f ||
                puppet.transform.position.z >= StageRootPos.z + 5.2f;
            // 카드 시연~슬라임 도약 직전까지는 3개 발판과 상단 UI 라벨이 하단 카드 UI 위로 깔끔히 보이도록 고정 프레이밍
            targetFocus = isUpperGoalPhase
                ? Vector3.Lerp(puppet.transform.position, StageRootPos + new Vector3(0f, 3.6f, 8.2f), 0.35f)
                : StageRootPos + new Vector3(1.05f, -0.55f, 1.95f);
        }

        _camFocusPos = Vector3.Lerp(_camFocusPos, targetFocus, dt * 8.0f);

        Quaternion camRot = Quaternion.Euler(_camPitch, _camYaw, 0f);
        Vector3 camPos = _camFocusPos - (camRot * Vector3.forward * _camDist);
        demoCamera.transform.position = camPos;
        demoCamera.transform.rotation = camRot;

        UpdatePuppetDropShadow();

        if (_ledgePromptObj != null && _ledgePromptObj.activeSelf)
        {
            _ledgePromptObj.transform.rotation = demoCamera.transform.rotation;
        }
        if (_cardPadLabel3D != null && _cardPadLabel3D.gameObject.activeInHierarchy)
        {
            _cardPadLabel3D.transform.rotation = demoCamera.transform.rotation;
            float bob = Mathf.Sin(Time.unscaledTime * 5.5f) * 0.14f;
            _cardPadLabel3D.transform.localPosition = new Vector3(-0.9f, 1.35f + bob, 3.0f);
        }
    }

    public void SwitchChapter(int chapter)
    {
        _currentChapter = Mathf.Clamp(chapter, 1, 3);

        if (_currentChapter == 1)
        {
            SetPlatformPosition(_startPlatform, new Vector3(0f, 0f, 0f));
            if (_nextPlatform != null) _nextPlatform.SetActive(true);
            if (_wallPlatform != null) _wallPlatform.SetActive(false);
            if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);
            if (_cardPadPlatform != null && _cardPadPlatform.transform.parent != null)
            {
                _cardPadPlatform.transform.parent.gameObject.SetActive(false);
            }
            if (_cardPadLabel3D != null) _cardPadLabel3D.gameObject.SetActive(false);
            if (_movingDemoRoot != null) _movingDemoRoot.SetActive(false);
            if (_highGoalPlatform != null) _highGoalPlatform.SetActive(false);

            _camYaw = 26f;
            _camPitch = 24f;
            _camDist = 8.0f;
            _camFocusPos = StageRootPos + new Vector3(0f, 1.4f, -0.8f);
        }
        else if (_currentChapter == 2)
        {
            SetPlatformPosition(_startPlatform, new Vector3(0f, 0f, -0.4f));
            if (_nextPlatform != null) _nextPlatform.SetActive(false);
            if (_wallPlatform != null) _wallPlatform.SetActive(true);
            if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);
            if (_cardPadPlatform != null && _cardPadPlatform.transform.parent != null)
            {
                _cardPadPlatform.transform.parent.gameObject.SetActive(false);
            }
            if (_cardPadLabel3D != null) _cardPadLabel3D.gameObject.SetActive(false);
            if (_movingDemoRoot != null) _movingDemoRoot.SetActive(false);
            if (_highGoalPlatform != null) _highGoalPlatform.SetActive(false);

            _camYaw = 36f;
            _camPitch = 22f;
            _camDist = 7.8f;
            _camFocusPos = StageRootPos + new Vector3(0f, 1.85f, 1.5f);
        }
        else if (_currentChapter == 3)
        {
            SetPlatformPosition(_startPlatform, new Vector3(-0.9f, 0f, -2.4f));
            if (_nextPlatform != null) _nextPlatform.SetActive(false);
            if (_wallPlatform != null) _wallPlatform.SetActive(false);
            if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);
            if (_cardPadPlatform != null)
            {
                if (_cardPadPlatform.transform.parent != null)
                {
                    _cardPadPlatform.transform.parent.gameObject.SetActive(true);
                }
                _cardPadPlatform.SetActive(true);
                _cardPadPlatform.transform.localScale = _cardPadBaseScale;
            }
            if (_cardPadLabel3D != null) _cardPadLabel3D.gameObject.SetActive(false);
            if (_movingDemoRoot != null) _movingDemoRoot.SetActive(true);
            if (_highGoalPlatform != null) _highGoalPlatform.SetActive(true);

            _movingDemoTime = 0f;
            SetMovingPadDenyState(false);
            SetCardHoverState(false);
            SetCardInstalled(false);

            _camYaw = 24f;
            _camPitch = 25f;
            _camDist = 12.2f;
            _camFocusPos = StageRootPos + new Vector3(1.05f, -0.55f, 1.95f);
        }

        if (puppet != null) puppet.PlayChapter(_currentChapter);
    }

    private static void SetPlatformPosition(GameObject platformRoot, Vector3 localPos)
    {
        if (platformRoot == null) return;
        platformRoot.SetActive(true);
        platformRoot.transform.localPosition = localPos;
    }

    public void SetLedgePromptVisible(bool visible)
    {
        if (_ledgePromptObj != null) _ledgePromptObj.SetActive(visible);
    }

    public void SetMovingPadDenyState(bool denying)
    {
        _isMovingDenied = denying;
        if (_movingDemoRenderer != null)
        {
            _movingDemoRenderer.sharedMaterial = denying ? _movingDenyMat : _movingDefaultMat;
        }
        if (_movingDenyLabel3D != null)
        {
            _movingDenyLabel3D.text = denying
                ? "<color=#FF6259><b>[배치 불가]</b></color>"
                : "<color=#E0F7FF><b>[이동 발판]</b></color>";
            _movingDenyLabel3D.fontSize = denying ? 2.55f : 2.15f;
        }
    }

    public void SetCardHoverState(bool hovering)
    {
        if (_cardPadRenderer == null) return;

        if (hovering)
        {
            _cardPadRenderer.sharedMaterial = _cardPadHoverMat;
            SetRuneGlowColor(new Color(1.0f, 0.92f, 0.25f, 1f));
            if (_cardPadLabel3D != null)
            {
                _cardPadLabel3D.gameObject.SetActive(true);
                _cardPadLabel3D.text = "<color=#FFEE00><b>[배치 가능]</b></color>";
            }
        }
        else if (_cardPadLabel3D != null)
        {
            _cardPadLabel3D.gameObject.SetActive(false);
        }
    }

    public void SetCardInstalled(bool installed)
    {
        if (_cardPadRenderer == null) return;

        if (installed)
        {
            _cardPadRenderer.sharedMaterial = _slimeMat;
            SetRuneGlowColor(new Color(0.28f, 0.96f, 0.48f, 1f));
            if (_cardPadLabel3D != null) _cardPadLabel3D.gameObject.SetActive(false);

            HVfxManager.SpawnParticleBurst(
                CardPadWorldPos,
                new Color(0.25f, 0.98f, 0.50f, 1f),
                new Color(0.80f, 1.0f, 0.45f, 1f),
                count: 18, speedMin: 1.5f, speedMax: 4.2f, sizeMin: 0.18f, sizeMax: 0.34f, gravity: 0.25f, useStar: true);

            TriggerCardPadSquash(0.22f);
        }
        else
        {
            _cardPadRenderer.sharedMaterial = _cardPadDefaultMat;
            SetRuneGlowColor(new Color(0.75f, 0.60f, 0.25f, 1f));
            if (_cardPadLabel3D != null) _cardPadLabel3D.gameObject.SetActive(false);
        }
    }

    private void SetRuneGlowColor(Color col)
    {
        if (_cardPadRuneMat == null) return;
        _cardPadRuneMat.color = col;
        if (_cardPadRuneMat.HasProperty("_BaseColor")) _cardPadRuneMat.SetColor("_BaseColor", col);
        if (_cardPadRuneMat.HasProperty("_EmissionColor")) _cardPadRuneMat.SetColor("_EmissionColor", col * 1.4f);
    }

    public void TriggerSuperBounceFx()
    {
        HVfxManager.PlayBounceVfx(CardPadWorldPos, true);
        TriggerCardPadSquash(0.32f);
    }

    private void TriggerCardPadSquash(float intensity)
    {
        if (_cardPadPlatform == null) return;
        if (_padSquashRoutine != null) StopCoroutine(_padSquashRoutine);
        _padSquashRoutine = StartCoroutine(RoutinePadSquash(intensity));
    }

    private IEnumerator RoutinePadSquash(float intensity)
    {
        const float dur = 0.36f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / dur);
            float wave = Mathf.Sin(p * Mathf.PI * 2.5f) * Mathf.Exp(-p * 3.8f) * intensity;
            if (_cardPadPlatform != null)
            {
                _cardPadPlatform.transform.localScale = new Vector3(
                    _cardPadBaseScale.x * (1f + wave * 0.45f),
                    _cardPadBaseScale.y * (1f - wave),
                    _cardPadBaseScale.z * (1f + wave * 0.45f));
            }
            yield return null;
        }
        if (_cardPadPlatform != null) _cardPadPlatform.transform.localScale = _cardPadBaseScale;
    }

    private void ReleaseTemporaryResources()
    {
        if (demoCamera != null) demoCamera.targetTexture = null;
        if (renderTexture != null)
        {
            if (RenderTexture.active == renderTexture) RenderTexture.active = null;
            renderTexture.Release();
            DestroyObjectSafe(renderTexture);
            renderTexture = null;
        }
        if (_puppetShadowTex != null)
        {
            DestroyObjectSafe(_puppetShadowTex);
            _puppetShadowTex = null;
        }
        if (_puppetShadowMat != null)
        {
            DestroyObjectSafe(_puppetShadowMat);
            _puppetShadowMat = null;
        }
        DestroyMaterialRef(ref _dungeonBrickMat);
        DestroyMaterialRef(ref _trimStoneMat);
        DestroyMaterialRef(ref _ironTrimMat);
        DestroyMaterialRef(ref _cardPadDefaultMat);
        DestroyMaterialRef(ref _cardPadHoverMat);
        DestroyMaterialRef(ref _cardPadRuneMat);
        DestroyMaterialRef(ref _slimeMat);
        DestroyMaterialRef(ref _movingDefaultMat);
        DestroyMaterialRef(ref _movingDenyMat);
        DestroyMaterialRef(ref _lavaMat);
    }

    private static void DestroyMaterialRef(ref Material mat)
    {
        if (mat != null)
        {
            DestroyObjectSafe(mat);
            mat = null;
        }
    }

    private static void DestroyObjectSafe(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    private void OnDestroy()
    {
        ReleaseTemporaryResources();
    }

    public void Cleanup()
    {
        gameObject.SetActive(false);
        ReleaseTemporaryResources();
        DestroyObjectSafe(gameObject);
    }
}
