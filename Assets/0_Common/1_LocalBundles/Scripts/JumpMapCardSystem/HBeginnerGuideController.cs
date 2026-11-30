using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 초보자 전용 추천 배치 가이드 컨트롤러입니다.
/// - 설정(`Settings_BeginnerRecommendedGuide`, 기본 ON)에 따라 발판 위에 은은한 추천 배지를 띄웁니다.
/// - 해당 카드를 드래그하는 동안에는 목표 발판을 강한 골드 링과 화살표·강조 배지로 표시합니다.
/// - 1층 튜토리얼 진행 중(`HStage1InteractiveTutorial.IsActive`)에는 중복 표시를 막기 위해 자동으로 숨깁니다.
/// </summary>
public class HBeginnerGuideController : MonoBehaviour
{
    private const string BeginnerGuidePrefKey = "Settings_BeginnerRecommendedGuide";
    private const int CourseCount = 6;
    private const int MaxRecommendationsPerStage = 3;

    private readonly struct RecommendationSpec
    {
        public readonly int courseIndex;
        public readonly string platformName;
        public readonly E_CardEffect effect;

        public RecommendationSpec(int courseIndex, string platformName, E_CardEffect effect)
        {
            this.courseIndex = courseIndex;
            this.platformName = platformName;
            this.effect = effect;
        }
    }

    private sealed class BoundRecommendation
    {
        public string platformName;
        public E_CardEffect effect;
        public Sprite iconSprite;
        public PuzzleInteractableObject platform;
        public Collider cachedCollider;
    }

    private sealed class RecommendationWidget
    {
        public GameObject rootObject;
        public RectTransform rootRect;
        public Image ringImage;
        public RectTransform ringRect;
        public RectTransform pillRect;
        public CanvasGroup pillCanvasGroup;
        public Image pillBgImage;
        public Image iconImage;
        public TextMeshProUGUI labelText;
        public RectTransform arrowRect;
        public Image arrowImage;
    }

    // 1~6코스(7~32층 순환 포함)별 카드 3종 정석 추천 배치
    private static readonly RecommendationSpec[] RecommendationTable =
    {
        // 코스 0 (1층 및 6k+1층)
        new RecommendationSpec(0, "Plat_1_Basic", E_CardEffect.Conveyor),
        new RecommendationSpec(0, "Plat_3_LongJump_Gap", E_CardEffect.Jump),
        new RecommendationSpec(0, "S1_A3b", E_CardEffect.SuperBounce),

        // 코스 1 (2층 및 6k+2층)
        new RecommendationSpec(1, "S2_03_RunwayDeck", E_CardEffect.Bridge),
        new RecommendationSpec(1, "S2_08_TwinGuard", E_CardEffect.Float),
        new RecommendationSpec(1, "S2_11_LaunchDeck", E_CardEffect.Scale),

        // 코스 2 (3층 및 6k+3층)
        new RecommendationSpec(2, "S3_04b_Launch", E_CardEffect.Bridge),
        new RecommendationSpec(2, "S3_10_Deck", E_CardEffect.Float),
        new RecommendationSpec(2, "S3_12_Launch", E_CardEffect.SuperBounce),

        // 코스 3 (4층 및 6k+4층)
        new RecommendationSpec(3, "S4_04_LaunchDeck", E_CardEffect.Catapult),
        new RecommendationSpec(3, "S4_11_JumpDeck", E_CardEffect.Updraft),
        new RecommendationSpec(3, "S4_13_FinalDeck", E_CardEffect.Teleport),

        // 코스 4 (5층 및 6k+5층)
        new RecommendationSpec(4, "S5_05_LaunchWest", E_CardEffect.Float),
        new RecommendationSpec(4, "S5_12_UpdraftDeck", E_CardEffect.Updraft),
        new RecommendationSpec(4, "S5_14_CatapultOverlook", E_CardEffect.Catapult),

        // 코스 5 (6층 및 6k층)
        new RecommendationSpec(5, "S6_H2", E_CardEffect.Float),
        new RecommendationSpec(5, "S6_D3", E_CardEffect.Bridge),
        new RecommendationSpec(5, "S6_E1_Arena", E_CardEffect.Catapult),
    };

    // 제2챕터 (신비의 고대숲 201~205) 코스별 카드 3종 정석 추천 배치
    private static readonly RecommendationSpec[] ForestRecommendationTable =
    {
        // 숲 1층 (201)
        new RecommendationSpec(0, "F1_03_WindLaunch", E_CardEffect.VineZip),
        new RecommendationSpec(0, "F1_05_VineStep", E_CardEffect.PurifyWind),
        new RecommendationSpec(0, "F1_07_CanopyLeap", E_CardEffect.SporeFloat),

        // 숲 2층 (202)
        new RecommendationSpec(1, "F2_03_RavineBridge", E_CardEffect.VineZip),
        new RecommendationSpec(1, "F2_05_StoneStep", E_CardEffect.PurifyWind),
        new RecommendationSpec(1, "F2_07_AncientLift", E_CardEffect.SporeFloat),

        // 숲 3층 (203)
        new RecommendationSpec(2, "F3_03_BounceDeck", E_CardEffect.VineZip),
        new RecommendationSpec(2, "F3_07_UpdraftDeck", E_CardEffect.SporeFloat),
        new RecommendationSpec(2, "F3_09_WarpStone", E_CardEffect.AmberShield),

        // 숲 4층 (204)
        new RecommendationSpec(3, "F4_02_CatapultDeck", E_CardEffect.VineZip),
        new RecommendationSpec(3, "F4_07_DruidElevator", E_CardEffect.SporeFloat),
        new RecommendationSpec(3, "F4_08_UpperShrine", E_CardEffect.AmberShield),

        // 숲 5층 (205)
        new RecommendationSpec(4, "F5_03_CanopyDeck", E_CardEffect.SporeFloat),
        new RecommendationSpec(4, "F5_09_CrownLanding", E_CardEffect.PurifyWind),
        new RecommendationSpec(4, "F5_10_SummitPad", E_CardEffect.VineZip),
    };

    private static HBeginnerGuideController _instance;

    /// <summary>초보자 전용 추천 배치 표시 여부 (기본 ON).</summary>
    public static bool IsBeginnerGuideEnabled => PlayerPrefs.GetInt(BeginnerGuidePrefKey, 1) != 0;

    /// <summary>설정 변경 시 즉시 알립니다.</summary>
    public static event Action<bool> OnSettingChanged;

    /// <summary>초보자 전용 추천 배치 표시 설정을 저장하고 즉시 반영합니다.</summary>
    public static void SetBeginnerGuideEnabled(bool isEnabled)
    {
        PlayerPrefs.SetInt(BeginnerGuidePrefKey, isEnabled ? 1 : 0);
        PlayerPrefs.Save();

        if (_instance != null && !isEnabled)
            _instance.HideAllWidgets();

        OnSettingChanged?.Invoke(isEnabled);
    }

    /// <summary>지정 스테이지에 맞춰 추천 발판 목록을 갱신합니다.</summary>
    public static void RefreshForCurrentStage(int stageNumber)
    {
        var inst = EnsureInstance();
        if (inst == null) return;
        inst.BindStage(stageNumber);
    }

    private static HBeginnerGuideController EnsureInstance()
    {
        if (_instance != null) return _instance;

        _instance = FindFirstObjectByType<HBeginnerGuideController>();
        if (_instance != null) return _instance;

        var go = new GameObject("[HBeginnerGuideController]");
        _instance = go.AddComponent<HBeginnerGuideController>();
        return _instance;
    }

    private readonly List<BoundRecommendation> _boundRecommendations = new List<BoundRecommendation>(MaxRecommendationsPerStage);
    private readonly List<RecommendationWidget> _widgets = new List<RecommendationWidget>(MaxRecommendationsPerStage);

    private int _boundStageNumber = -1;
    private float _nextResolveRetryTime = 0f;

    private GameObject _canvasObj;
    private RectTransform _canvasRect;
    private TMP_FontAsset _guideFont;
    private Sprite _idlePillSprite;
    private Sprite _highlightPillSprite;
    private Sprite _ringSprite;
    private Sprite _arrowSprite;

    private static readonly Color IdlePillTint = Color.white;
    private static readonly Color HighlightPillTint = Color.white;
    private static readonly Color IdleTextColor = new Color(1.0f, 0.96f, 0.82f, 1f);
    private static readonly Color HighlightTextColor = new Color(0.992f, 0.902f, 0.541f, 1f);
    private static readonly Color IdleRingColor = new Color(1.0f, 0.88f, 0.48f, 0.42f);
    private static readonly Color HighlightRingColor = new Color(1.0f, 0.90f, 0.36f, 0.95f);

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        OnSettingChanged += HandleSettingChanged;
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;

        OnSettingChanged -= HandleSettingChanged;

        if (_canvasObj != null)
        {
            Destroy(_canvasObj);
            _canvasObj = null;
        }
    }

    private void HandleSettingChanged(bool isEnabled)
    {
        if (!isEnabled)
            HideAllWidgets();
    }

    private void BindStage(int stageNumber)
    {
        _boundStageNumber = stageNumber;
        _boundRecommendations.Clear();

        if (stageNumber <= 0)
        {
            HideAllWidgets();
            return;
        }

        bool isForest = HChapterContext.GetChapterFromStorageStage(stageNumber) == HChapterContext.ChapterForest;
        var table = isForest ? ForestRecommendationTable : RecommendationTable;
        int courseIndex = isForest
            ? Mathf.Clamp(HChapterContext.ToLocalStageNumber(stageNumber) - 1, 0, HChapterContext.StagesPerChapter - 1)
            : (stageNumber - 1) % CourseCount;

        for (int i = 0; i < table.Length; i++)
        {
            var spec = table[i];
            if (spec.courseIndex != courseIndex) continue;

            var cardSample = CardData.CreateCard(spec.effect);
            _boundRecommendations.Add(new BoundRecommendation
            {
                platformName = spec.platformName,
                effect = spec.effect,
                iconSprite = cardSample != null ? cardSample.icon : null,
                platform = null,
                cachedCollider = null
            });
        }

        ResolveMissingPlatforms();
    }

    private void ResolveMissingPlatforms()
    {
        bool needsResolve = false;
        for (int i = 0; i < _boundRecommendations.Count; i++)
        {
            if (_boundRecommendations[i].platform == null || !_boundRecommendations[i].platform.gameObject.activeInHierarchy)
            {
                needsResolve = true;
                break;
            }
        }
        if (!needsResolve) return;

        var allPlatforms = FindObjectsByType<PuzzleInteractableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < _boundRecommendations.Count; i++)
        {
            var rec = _boundRecommendations[i];
            if (rec.platform != null && rec.platform.gameObject.activeInHierarchy)
                continue;

            rec.platform = null;
            rec.cachedCollider = null;

            for (int p = 0; p < allPlatforms.Length; p++)
            {
                var plat = allPlatforms[p];
                if (plat == null || !plat.gameObject.activeInHierarchy) continue;
                if (string.Equals(plat.name, rec.platformName, StringComparison.OrdinalIgnoreCase))
                {
                    rec.platform = plat;
                    rec.cachedCollider = plat.GetComponent<Collider>();
                    break;
                }
            }
        }
    }

    private void LateUpdate()
    {
        if (ShouldSuppressOverlay())
        {
            HideAllWidgets();
            return;
        }

        int activeStage = GameScene.I != null ? GameScene.I.currentStageNumber : 0;
        if (activeStage <= 0)
        {
            HideAllWidgets();
            return;
        }

        if (_boundStageNumber != activeStage)
            BindStage(activeStage);

        if (Time.unscaledTime >= _nextResolveRetryTime)
        {
            _nextResolveRetryTime = Time.unscaledTime + 0.5f;
            ResolveMissingPlatforms();
        }

        Camera cam = ResolveGameplayCamera();
        var hud = UICardInventoryHUD.I;
        if (cam == null || hud == null)
        {
            HideAllWidgets();
            return;
        }

        EnsureOverlayCanvasAndWidgets();

        CardData draggingCard = hud.DraggingCardData;
        bool isDraggingAnyCard = draggingCard != null;
        PuzzleInteractableObject hoveredTarget = CardDragDropSlot.CurrentHoveredTarget;
        PuzzleInteractableObject playerStandingPlat = HPlatformerPlayer.I != null ? HPlatformerPlayer.I.GetCurrentStandingPlatform() : null;

        for (int i = 0; i < _widgets.Count; i++)
        {
            if (i >= _boundRecommendations.Count)
            {
                SetWidgetActive(_widgets[i], false);
                continue;
            }

            UpdateRecommendationWidget(_widgets[i], _boundRecommendations[i], hud, cam, draggingCard, isDraggingAnyCard, hoveredTarget, playerStandingPlat);
        }
    }

    private void UpdateRecommendationWidget(
        RecommendationWidget widget,
        BoundRecommendation rec,
        UICardInventoryHUD hud,
        Camera cam,
        CardData draggingCard,
        bool isDraggingAnyCard,
        PuzzleInteractableObject hoveredTarget,
        PuzzleInteractableObject playerStandingPlat)
    {
        if (rec.platform == null ||
            !rec.platform.gameObject.activeInHierarchy ||
            rec.platform.HasTrait ||
            rec.platform.AssignedCard != null ||
            !hud.HasRemainingCard(rec.effect))
        {
            SetWidgetActive(widget, false);
            return;
        }

        if (rec.cachedCollider == null)
            rec.cachedCollider = rec.platform.GetComponent<Collider>();

        Vector3 surfaceCenter = rec.cachedCollider != null
            ? new Vector3(rec.cachedCollider.bounds.center.x, rec.cachedCollider.bounds.max.y, rec.cachedCollider.bounds.center.z)
            : rec.platform.transform.position + Vector3.up * (rec.platform.transform.lossyScale.y * 0.5f);

        Vector3 ringScreen = cam.WorldToScreenPoint(surfaceCenter + Vector3.up * 0.08f);
        if (ringScreen.z <= 0.1f)
        {
            SetWidgetActive(widget, false);
            return;
        }

        bool isMatchDragged = isDraggingAnyCard && draggingCard.effectType == rec.effect;
        bool isOtherDragged = isDraggingAnyCard && !isMatchDragged;
        bool isHoveredNow = hoveredTarget == rec.platform;
        bool isPlayerStanding = playerStandingPlat == rec.platform;

        SetWidgetActive(widget, true);

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, ringScreen, null, out Vector2 ringLocalPos))
        {
            if (widget.ringRect != null)
            {
                widget.ringRect.anchoredPosition = ringLocalPos;
                float ringPulse = isMatchDragged
                    ? 1.0f + Mathf.Sin(Time.unscaledTime * 6.5f) * 0.11f
                    : 0.88f + Mathf.Sin(Time.unscaledTime * 2.4f) * 0.04f;
                float baseRingSize = isMatchDragged ? 124f : 86f;
                widget.ringRect.sizeDelta = new Vector2(baseRingSize * ringPulse, baseRingSize * 0.56f * ringPulse);
            }

            if (widget.ringImage != null)
            {
                if (isOtherDragged)
                    widget.ringImage.gameObject.SetActive(false);
                else
                {
                    widget.ringImage.gameObject.SetActive(true);
                    widget.ringImage.color = isMatchDragged ? HighlightRingColor : IdleRingColor;
                }
            }
        }

        float badgeHeightOffset = isPlayerStanding ? 2.25f : (isMatchDragged ? 1.35f : 1.08f);
        Vector3 badgeScreen = cam.WorldToScreenPoint(surfaceCenter + Vector3.up * badgeHeightOffset);
        if (badgeScreen.z <= 0.1f || isHoveredNow)
        {
            if (widget.pillRect != null) widget.pillRect.gameObject.SetActive(false);
            if (widget.arrowRect != null) widget.arrowRect.gameObject.SetActive(false);
            return;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, badgeScreen, null, out Vector2 badgeLocalPos))
            return;

        if (widget.pillRect != null)
        {
            widget.pillRect.gameObject.SetActive(true);
            float bobY = isMatchDragged
                ? Mathf.Sin(Time.unscaledTime * 6.0f) * 5f
                : Mathf.Sin(Time.unscaledTime * 2.2f) * 2.5f;
            widget.pillRect.anchoredPosition = badgeLocalPos + new Vector2(0f, bobY);
            widget.pillRect.sizeDelta = isMatchDragged ? new Vector2(158f, 44f) : new Vector2(104f, 36f);
            float scale = isMatchDragged ? 1.08f + Mathf.Sin(Time.unscaledTime * 6.0f) * 0.04f : 1.0f;
            widget.pillRect.localScale = new Vector3(scale, scale, 1f);
        }

        if (widget.pillCanvasGroup != null)
        {
            widget.pillCanvasGroup.alpha = isMatchDragged ? 1.0f : (isOtherDragged ? 0.30f : 0.94f);
        }

        if (widget.pillBgImage != null)
        {
            Sprite bg = isMatchDragged ? (_highlightPillSprite ?? _idlePillSprite) : _idlePillSprite;
            if (bg != null) widget.pillBgImage.sprite = bg;
            widget.pillBgImage.color = isMatchDragged ? HighlightPillTint : IdlePillTint;
        }

        if (widget.iconImage != null)
        {
            widget.iconImage.sprite = rec.iconSprite;
            widget.iconImage.enabled = rec.iconSprite != null;
            widget.iconImage.color = Color.white;
        }

        if (widget.labelText != null)
        {
            widget.labelText.text = isMatchDragged ? "추천 배치!" : "추천";
            widget.labelText.color = isMatchDragged ? HighlightTextColor : IdleTextColor;
        }

        if (widget.arrowRect != null)
        {
            bool showArrow = isMatchDragged && _arrowSprite != null;
            widget.arrowRect.gameObject.SetActive(showArrow);
            if (showArrow)
            {
                float arrowBounce = Mathf.Sin(Time.unscaledTime * 7.0f) * 6f;
                widget.arrowRect.anchoredPosition = badgeLocalPos + new Vector2(0f, 38f + arrowBounce);
            }
        }
    }

    private static bool ShouldSuppressOverlay()
    {
        if (!IsBeginnerGuideEnabled) return true;
        if (HDungeonStoryIntroCutscene.IsPlaying) return true;
        if (HStage1InteractiveTutorial.IsActive) return true;
        if (HRenewSettingsModal.IsOpen || HDungeonSettingsModal.IsOpen || UIMng.IsMsgBoxOpen) return true;
        if (GameScene.I == null || GameScene.I.IsStageCleared) return true;
        if (HGameInstance.I != null && !HGameInstance.I.isGameStarted) return true;
        return false;
    }

    private static Camera ResolveGameplayCamera()
    {
        if (Camera.main != null && Camera.main.isActiveAndEnabled)
            return Camera.main;
        if (HQuarterViewCamera.I != null)
            return HQuarterViewCamera.I.GetComponent<Camera>();
        return null;
    }

    private void EnsureOverlayCanvasAndWidgets()
    {
        if (_canvasObj != null && _widgets.Count >= MaxRecommendationsPerStage)
            return;

        LoadGuideResources();

        _canvasObj = new GameObject("[HBeginnerGuideCanvas]", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        _canvasObj.transform.SetParent(transform, false);

        var canvas = _canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // UIRoot(0)·HoverGuideOverlayCanvas(62)·Tutorial(55/60) 아래, 3D 월드 위에 표시합니다.
        canvas.sortingOrder = -2;

        var scaler = _canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _canvasRect = _canvasObj.GetComponent<RectTransform>();

        while (_widgets.Count < MaxRecommendationsPerStage)
        {
            _widgets.Add(CreateWidget(_widgets.Count));
        }
    }

    private void LoadGuideResources()
    {
        if (_guideFont == null)
        {
            _guideFont = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (_guideFont == null)
                _guideFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        }

        if (_idlePillSprite == null)
            _idlePillSprite = Resources.Load<Sprite>("UI/Tutorial/Tut_TargetBadge_Bg")
                ?? Resources.Load<Sprite>("UI/Tutorial/Tut_WorldMarker_Badge");

        if (_highlightPillSprite == null)
            _highlightPillSprite = Resources.Load<Sprite>("UI/Tutorial/Tut_WorldHover_Valid")
                ?? _idlePillSprite;

        if (_ringSprite == null)
            _ringSprite = Resources.Load<Sprite>("UI/Tutorial/Tut_FocusRing_Round");

        if (_arrowSprite == null)
            _arrowSprite = Resources.Load<Sprite>("UI/Tutorial/Tut_PointerArrow");
    }

    private RecommendationWidget CreateWidget(int index)
    {
        var rootObj = new GameObject($"BeginnerRec_{index}", typeof(RectTransform));
        rootObj.transform.SetParent(_canvasObj.transform, false);
        var rootRect = rootObj.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);

        // 1) 발판 바닥 원형 포커스 링
        var ringObj = new GameObject("Ring", typeof(RectTransform), typeof(Image));
        ringObj.transform.SetParent(rootObj.transform, false);
        var ringRect = ringObj.GetComponent<RectTransform>();
        ringRect.anchorMin = new Vector2(0.5f, 0.5f);
        ringRect.anchorMax = new Vector2(0.5f, 0.5f);
        ringRect.pivot = new Vector2(0.5f, 0.5f);
        ringRect.sizeDelta = new Vector2(86f, 48f);
        var ringImg = ringObj.GetComponent<Image>();
        ringImg.sprite = _ringSprite;
        ringImg.raycastTarget = false;
        ringImg.enabled = _ringSprite != null;

        // 2) 추천 카드 배지 (카드 아이콘 + "추천" / "추천 배치!")
        var pillObj = new GameObject("BadgePill", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        pillObj.transform.SetParent(rootObj.transform, false);
        var pillRect = pillObj.GetComponent<RectTransform>();
        pillRect.anchorMin = new Vector2(0.5f, 0.5f);
        pillRect.anchorMax = new Vector2(0.5f, 0.5f);
        pillRect.pivot = new Vector2(0.5f, 0.5f);
        pillRect.sizeDelta = new Vector2(104f, 36f);

        var pillCg = pillObj.GetComponent<CanvasGroup>();
        pillCg.blocksRaycasts = false;
        pillCg.interactable = false;

        var pillBg = pillObj.GetComponent<Image>();
        pillBg.sprite = _idlePillSprite;
        pillBg.type = _idlePillSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        pillBg.pixelsPerUnitMultiplier = 2.0f;
        pillBg.raycastTarget = false;

        var iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(pillObj.transform, false);
        var iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(10f, 0f);
        iconRect.sizeDelta = new Vector2(24f, 24f);
        var iconImg = iconObj.GetComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        var textObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(pillObj.transform, false);
        var textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(36f, 2f);
        textRect.offsetMax = new Vector2(-10f, -2f);
        var labelTmp = textObj.GetComponent<TextMeshProUGUI>();
        if (_guideFont != null) labelTmp.font = _guideFont;
        labelTmp.alignment = TextAlignmentOptions.Center;
        labelTmp.fontStyle = FontStyles.Bold;
        labelTmp.enableAutoSizing = true;
        labelTmp.fontSizeMin = 14f;
        labelTmp.fontSizeMax = 19f;
        labelTmp.raycastTarget = false;

        // 3) 카드 드래그 시 강조용 하향 화살표
        var arrowObj = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
        arrowObj.transform.SetParent(rootObj.transform, false);
        var arrowRect = arrowObj.GetComponent<RectTransform>();
        arrowRect.anchorMin = new Vector2(0.5f, 0.5f);
        arrowRect.anchorMax = new Vector2(0.5f, 0.5f);
        arrowRect.pivot = new Vector2(0.5f, 0.5f);
        arrowRect.sizeDelta = new Vector2(34f, 34f);
        arrowRect.localRotation = Quaternion.Euler(0f, 0f, -90f);
        var arrowImg = arrowObj.GetComponent<Image>();
        arrowImg.sprite = _arrowSprite;
        arrowImg.preserveAspect = true;
        arrowImg.color = HighlightRingColor;
        arrowImg.raycastTarget = false;
        arrowObj.SetActive(false);

        rootObj.SetActive(false);
        return new RecommendationWidget
        {
            rootObject = rootObj,
            rootRect = rootRect,
            ringImage = ringImg,
            ringRect = ringRect,
            pillRect = pillRect,
            pillCanvasGroup = pillCg,
            pillBgImage = pillBg,
            iconImage = iconImg,
            labelText = labelTmp,
            arrowRect = arrowRect,
            arrowImage = arrowImg
        };
    }

    private void HideAllWidgets()
    {
        for (int i = 0; i < _widgets.Count; i++)
            SetWidgetActive(_widgets[i], false);
    }

    private static void SetWidgetActive(RecommendationWidget widget, bool isActive)
    {
        if (widget != null && widget.rootObject != null && widget.rootObject.activeSelf != isActive)
            widget.rootObject.SetActive(isActive);
    }
}
