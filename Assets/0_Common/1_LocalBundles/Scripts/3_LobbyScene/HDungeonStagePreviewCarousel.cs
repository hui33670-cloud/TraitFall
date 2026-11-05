using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// 스테이지 선택 화면에서 3D 실물 미니어처 디오라마를 렌더링하고, 좌우 화살표를 통한 맵 스왑(Carousel)을 관리하는 시스템.
/// - 4_GameScene의 실제 스테이지 지형/발판/기믹/골 제단을 0.055 배율로 정밀 복제한 미니어처 프리뷰
/// - 전면 성벽(Wall_South)을 컷어웨이(Cutaway)하여 내부 장애물 코스와 고지대 골 지점이 한눈에 내려다보임
/// - 던전 테마에 맞춘 어둡고 깊이감 있는 횃불 조명 및 황금빛 룬 오라 링
/// - 슬롯 1~5: 실제 스테이지, 슬롯 6: '제작 예정..' (공사 크레인/렌치 안내판)
/// - 좌/우 슬롯은 원근감 있게 축소/회전 배치되어 부드러운 스왑 애니메이션 진행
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
    private Light _torchLightL;
    private Light _torchLightR;

    private readonly List<StageDioramaSlot> _slots = new List<StageDioramaSlot>();
    private GameObject _centerAuraRing;

    private int _currentIndex = 1;
    public int CurrentIndex => _currentIndex;

    public Action<int> OnStageChanged;

    // 공용 머티리얼 캐시 (URP/Standard 호환, 핑크 셰이더 방지)
    private Material _matGold;
    private Material _matStone;
    private Material _matObsidian;
    private Material _matLava;
    private Material _matCyanPortal;
    private Material _matWood;
    private Material _matYellowMetal;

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

        _matGold = CreateColorMat(shader, new Color(0.98f, 0.85f, 0.35f), emission: new Color(0.6f, 0.45f, 0.1f));
        _matStone = CreateColorMat(shader, new Color(0.45f, 0.48f, 0.52f));
        _matObsidian = CreateColorMat(shader, new Color(0.12f, 0.10f, 0.16f));
        _matLava = CreateColorMat(shader, new Color(1.0f, 0.35f, 0.05f), emission: new Color(1.0f, 0.45f, 0.1f));
        _matCyanPortal = CreateColorMat(shader, new Color(0.20f, 0.80f, 1.0f), emission: new Color(0.2f, 0.65f, 1.0f));
        _matWood = CreateColorMat(shader, new Color(0.60f, 0.42f, 0.24f));
        _matYellowMetal = CreateColorMat(shader, new Color(0.96f, 0.75f, 0.12f));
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

        // 1. 프리뷰 전용 카메라: 전면 컷어웨이 시점에서 내부 코스 전체가 명확히 보이는 쿼터뷰
        var camObj = new GameObject("CarouselPreviewCamera", typeof(Camera));
        camObj.transform.SetParent(_worldRoot.transform, false);
        camObj.transform.localPosition = new Vector3(-0.6f, 3.3f, -4.8f);
        camObj.transform.localRotation = Quaternion.Euler(26f, 7f, 0f);

        _previewCamera = camObj.GetComponent<Camera>();
        _previewCamera.fieldOfView = 46f;
        _previewCamera.nearClipPlane = 0.1f;
        _previewCamera.farClipPlane = 100f;
        _previewCamera.clearFlags = CameraClearFlags.SolidColor;
        // 배경 투명 처리: UI 뒷배경(bg_dungeon_stages의 석벽과 횃불)이 그대로 비치도록 설정
        _previewCamera.backgroundColor = new Color(0.04f, 0.03f, 0.05f, 0f);

        if (_previewRT == null)
        {
            _previewRT = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            _previewRT.Create();
        }
        _previewCamera.targetTexture = _previewRT;

        // 2. 던전 방향 조명 (따뜻한 성채 앰비언트)
        var lightObj = new GameObject("CarouselDirectionalLight", typeof(Light));
        lightObj.transform.SetParent(_worldRoot.transform, false);
        lightObj.transform.localPosition = new Vector3(2.5f, 6.0f, -3.5f);
        lightObj.transform.localRotation = Quaternion.Euler(38f, -25f, 0f);

        _previewLight = lightObj.GetComponent<Light>();
        _previewLight.type = LightType.Directional;
        _previewLight.color = new Color(1.0f, 0.90f, 0.78f);
        _previewLight.intensity = 1.15f;

        // 3. 좌/우 횃불 포인트 라이트 (UI 횃불 위치와 매칭되는 앰버 광원)
        var torchLObj = new GameObject("TorchPointLight_L", typeof(Light));
        torchLObj.transform.SetParent(_worldRoot.transform, false);
        torchLObj.transform.localPosition = new Vector3(-3.2f, 2.2f, 0.5f);
        _torchLightL = torchLObj.GetComponent<Light>();
        _torchLightL.type = LightType.Point;
        _torchLightL.color = new Color(1.0f, 0.55f, 0.15f);
        _torchLightL.range = 8.5f;
        _torchLightL.intensity = 1.8f;

        var torchRObj = new GameObject("TorchPointLight_R", typeof(Light));
        torchRObj.transform.SetParent(_worldRoot.transform, false);
        torchRObj.transform.localPosition = new Vector3(3.2f, 2.2f, 0.5f);
        _torchLightR = torchRObj.GetComponent<Light>();
        _torchLightR.type = LightType.Point;
        _torchLightR.color = new Color(1.0f, 0.55f, 0.15f);
        _torchLightR.range = 8.5f;
        _torchLightR.intensity = 1.8f;

        // 4. 중앙 활성 슬롯 하단 황금빛 룬 오라 링
        _centerAuraRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _centerAuraRing.name = "CenterAuraRing";
        _centerAuraRing.transform.SetParent(_worldRoot.transform, false);
        _centerAuraRing.transform.localPosition = new Vector3(0f, -0.6f, 0f);
        _centerAuraRing.transform.localScale = new Vector3(3.8f, 0.02f, 3.8f);
        DestroyImmediate(_centerAuraRing.GetComponent<Collider>());
        _centerAuraRing.GetComponent<Renderer>().material = _matGold;

        if (Application.isPlaying)
        {
            _centerAuraRing.transform.DOScale(new Vector3(4.2f, 0.02f, 4.2f), 2.2f)
                .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }

        // 5. 배경 다크 석벽(BackdropWall) & 던전 바닥(DungeonFloor)
        var backdropObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
        backdropObj.name = "BackdropWall";
        backdropObj.transform.SetParent(_worldRoot.transform, false);
        backdropObj.transform.localPosition = new Vector3(-0.6f, 3.2f, 5.8f);
        backdropObj.transform.localScale = new Vector3(26.0f, 14.0f, 1.0f);
        DestroyImmediate(backdropObj.GetComponent<Collider>());
        var texDungeon = Resources.Load<Texture2D>("UI/bg_dungeon_stages");
        var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Standard");
        var backdropMat = new Material(unlitShader);
        if (texDungeon != null) backdropMat.mainTexture = texDungeon;
        backdropObj.GetComponent<Renderer>().material = backdropMat;

        var floorObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floorObj.name = "DungeonFloor";
        floorObj.transform.SetParent(_worldRoot.transform, false);
        floorObj.transform.localPosition = new Vector3(-0.6f, -0.6f, 1.5f);
        floorObj.transform.localScale = new Vector3(30.0f, 0.4f, 16.0f);
        DestroyImmediate(floorObj.GetComponent<Collider>());
        var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var floorMat = new Material(litShader);
        floorMat.color = new Color(0.06f, 0.05f, 0.07f);
        floorObj.GetComponent<Renderer>().material = floorMat;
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

            // Resources/StageMiniatures/StageMini_{i} 실물 프리팹 로드
            var miniPrefab = Resources.Load<GameObject>($"StageMiniatures/StageMini_{i}");
            if (miniPrefab != null)
            {
                var mini = Instantiate(miniPrefab, slotRoot.transform);
                mini.name = $"StageMini_{i}";
                mini.transform.localPosition = Vector3.zero;
                mini.transform.localRotation = Quaternion.identity;
                mini.transform.localScale = Vector3.one;
            }
            else
            {
                Debug.LogWarning($"[Carousel] StageMini_{i} 프리팹을 찾지 못하여 기본 폴백 생성");
                BuildFallbackDiorama(slotRoot.transform, i);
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

    private void BuildFallbackDiorama(Transform parent, int stageIndex)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = "FallbackBase";
        box.transform.SetParent(parent, false);
        box.transform.localPosition = Vector3.zero;
        box.transform.localScale = new Vector3(2.5f, 0.4f, 2.5f);
        DestroyImmediate(box.GetComponent<Collider>());
        box.GetComponent<Renderer>().material = _matStone;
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
        float spacing = 5.0f;

        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            int diff = slot.index - _currentIndex;

            bool isVisible = Mathf.Abs(diff) <= 2;
            slot.rootObj.SetActive(isVisible);

            if (isVisible)
            {
                Vector3 targetPos = new Vector3(diff * spacing, diff == 0 ? 0f : 0.40f, diff == 0 ? 0f : 2.4f);
                Vector3 targetScale = (diff == 0) ? Vector3.one : (Mathf.Abs(diff) == 1 ? Vector3.one * 0.54f : Vector3.one * 0.32f);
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
        float spacing = 5.0f;
        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            int diff = slot.index - _currentIndex;

            bool isVisible = Mathf.Abs(diff) <= 2;
            slot.rootObj.SetActive(isVisible);

            if (isVisible)
            {
                Vector3 targetPos = new Vector3(diff * spacing, diff == 0 ? 0f : 0.40f, diff == 0 ? 0f : 2.4f);
                Vector3 targetScale = (diff == 0) ? Vector3.one : (Mathf.Abs(diff) == 1 ? Vector3.one * 0.54f : Vector3.one * 0.32f);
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
