using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 1층(잊혀진 회랑) 진입 시 땅 끝 이동·화면 멈춤 점프·3회 실전 카드 배치를
/// 스포트라이트·화살표·입력 잠금·음성 안내와 함께 단계별로 이끄는 인터랙티브 튜토리얼 매니저입니다.
/// </summary>
[DefaultExecutionOrder(200)]
public class HStage1InteractiveTutorial : MonoBehaviour
{
    public enum E_Stage1TutorialStep
    {
        None = 0,
        MoveToEdge = 1,
        JumpToFirstPlatform = 2,
        PlaceCard1Conveyor = 3,
        TransitToPlat3 = 4,
        PlaceCard2Jump = 5,
        TransitToA3b = 6,
        StompMonster = 7,
        PlaceCard3SuperBounce = 8,
        Complete = 9
    }

    private const float BlockedNoticeCooldown = 0.9f;
    private const int DragDotCount = 6;

    private static HStage1InteractiveTutorial _instance;

    public static bool IsActive =>
        _instance != null &&
        _instance._step != E_Stage1TutorialStep.None &&
        _instance._step != E_Stage1TutorialStep.Complete;

    public static bool IsTimerPaused =>
        _instance != null &&
        _instance._step != E_Stage1TutorialStep.None &&
        _instance._step != E_Stage1TutorialStep.Complete;

    private E_Stage1TutorialStep _step = E_Stage1TutorialStep.None;
    private float _stepElapsed;
    private bool _isJumpPromptPaused;
    private bool _hasLaunchedTutorialJump;
    private bool _isTimeScalePausedByTutorial;
    private float _savedTimeScale = 1f;
    private bool _hasPendingTransitionGuide;
    private bool _hasReachedTurnInTransit1;
    private bool _hasShownCard2LandedDialogue;
    private bool _hasStompedStage1Mob;
    private bool _hasWarnedBypassStomp;
    private float _lastBlockedNotifyTime = -10f;
    private bool _isSubscribedToCardEvents;

    // 씬 참조 캐시
    private HPlatformerPlayer _player;
    private HJoyStick _joyStick;
    private HMobileJumpButton _jumpButton;
    private UICardInventoryHUD _cardHud;
    private Camera _worldCamera;
    private Camera _hudUiCamera;

    // 1스테이지 핵심 타겟·경유 발판
    private PuzzleInteractableObject _platStart;
    private PuzzleInteractableObject _platCard1;
    private PuzzleInteractableObject _platTurn;
    private PuzzleInteractableObject _platCard2;
    private PuzzleInteractableObject _platHighWall;
    private PuzzleInteractableObject _platHub;
    private PuzzleInteractableObject _platStepA1;
    private PuzzleInteractableObject _platStepA2;
    private PuzzleInteractableObject _platStepA3;
    private PuzzleInteractableObject _platCard3;
    private PuzzleInteractableObject _platA4;
    private HPatrolMob _stage1Mob;

    // UI 루트 & 스포트라이트 컷아웃 딤
    private Canvas _overlayCanvas;
    private RectTransform _overlayRootRect;
    private RawImage _spotlightDimImg;
    private RectTransform _spotlightDimRect;
    private Material _spotlightDimMaterial;
    private Button _skipButton;

    // 스포트라이트 딤 보간 상태
    private float _spotlightAlpha;
    private float _spotlightTargetAlpha;
    private float _spotlightDimOpacity = 0.88f;
    private Vector4 _hole1Curr;
    private Vector4 _hole1ParamsCurr;
    private Vector4 _hole2Curr;
    private Vector4 _hole2ParamsCurr;
    private Vector4 _hole3Curr;
    private Vector4 _hole3ParamsCurr;
    private bool _snapSpotlightNextFrame = true;

    // 가이드 대사창(토마스) 딤 위 정렬 승격 캐시
    private Canvas _elevatedDialogueCanvas;
    private bool _addedDialogueCanvas;
    private Coroutine _completeFollowUpCoroutine;

    // 차단 경고 토스트
    private RectTransform _toastRect;
    private CanvasGroup _toastGroup;
    private TextMeshProUGUI _toastText;
    private float _toastHideTime;

    // 조작 유도 화살표 및 링
    private RectTransform _controlArrowRect;
    private Image _controlArrowImg;
    private RectTransform _controlHaloRect;
    private Image _controlHaloImg;

    // 카드 드래그 유도 점선 화살표 + 목표 캡슐
    private RectTransform _dragArrowHeadRect;
    private readonly List<RectTransform> _dragDots = new List<RectTransform>(DragDotCount);
    private readonly List<Image> _dragDotImages = new List<Image>(DragDotCount);
    private RectTransform _targetBadgeRect;
    private Image _targetBadgeIconImg;
    private RectTransform _targetBadgeTextRect;
    private TextMeshProUGUI _targetBadgeText;

    // 피그마 제작 UI 스프라이트 리소스 (Resources.Load — OnDestroy에서 Destroy 금지)
    private Sprite _sprSkipBtnBg;
    private Sprite _sprToastWarning;
    private Sprite _sprPointerArrow;
    private Sprite _sprDragDot;
    private Sprite _sprFocusRingRound;
    private Sprite _sprTargetBadgeBg;
    private Sprite _sprIconWarning;
    private TMP_FontAsset _koreanFont;
    private bool _isUiBuilt;

    private static readonly Vector3[] RectCornersBuffer = new Vector3[4];
    private static readonly int ShaderPropDimColor = Shader.PropertyToID("_DimColor");
    private static readonly int ShaderPropOverallAlpha = Shader.PropertyToID("_OverallAlpha");
    private static readonly int ShaderPropRectSize = Shader.PropertyToID("_RectSize");
    private static readonly int ShaderPropHole1 = Shader.PropertyToID("_Hole1");
    private static readonly int ShaderPropHole1Params = Shader.PropertyToID("_Hole1Params");
    private static readonly int ShaderPropHole2 = Shader.PropertyToID("_Hole2");
    private static readonly int ShaderPropHole2Params = Shader.PropertyToID("_Hole2Params");
    private static readonly int ShaderPropHole3 = Shader.PropertyToID("_Hole3");
    private static readonly int ShaderPropHole3Params = Shader.PropertyToID("_Hole3Params");

    /// <summary>1스테이지 시작·재시작 시 실전 인터랙티브 튜토리얼을 시작합니다.</summary>
    public static void BeginForStage1()
    {
        EnsureInstance().StartStage1Tutorial();
    }

    /// <summary>스테이지 변경/클리어 시 튜토리얼 상태·잠금·화살표를 모두 정리합니다.</summary>
    public static void StopAndReset()
    {
        if (_instance == null) return;
        _instance.ResetAllInternal(stopVoice: false);
    }

    /// <summary>무응답 복귀 등 외부 강제 종료 시 즉각 정리합니다.</summary>
    public static void ForceCleanupIfActive()
    {
        if (_instance == null) return;
        _instance.ResetAllInternal(stopVoice: true);
    }

    /// <summary>현재 단계에서 해당 카드 슬롯을 드래그할 수 있는지 검사합니다.</summary>
    public static bool CanDragCardSlot(int slotIndex, out string blockMessage)
    {
        blockMessage = null;
        if (!IsActive) return true;
        return _instance.CheckCanDragCardSlot(slotIndex, out blockMessage);
    }

    /// <summary>현재 단계에서 지정 발판에 카드를 내려놓을 수 있는지 검사합니다.</summary>
    public static bool CanDropCardOnTarget(int slotIndex, PuzzleInteractableObject target, out string blockMessage)
    {
        blockMessage = null;
        if (!IsActive) return true;
        return _instance.CheckCanDropCardOnTarget(slotIndex, target, out blockMessage);
    }

    /// <summary>호버/자석 보정 시 튜토리얼이 허용한 발판·카드 조합인지 반환합니다.</summary>
    public static bool IsTargetAllowedByTutorial(PuzzleInteractableObject target, CardData card)
    {
        if (!IsActive) return true;
        return _instance.CheckTargetAllowed(target, card);
    }

    /// <summary>잠긴 이동/점프 조작을 시도했을 때 쿨다운에 맞춰 차단 안내와 펄스를 띄웁니다.</summary>
    public static void NotifyBlockedAction(string actionType)
    {
        if (!IsActive) return;
        _instance.HandleBlockedAction(actionType);
    }

    /// <summary>땅 끝에서 화면 멈춤 상태로 점프 키/버튼을 누르면 멈춤을 풀고 다음 블럭으로 도약시킵니다.</summary>
    public static bool TryConsumePausedJumpPress()
    {
        if (!IsActive || _instance._step != E_Stage1TutorialStep.JumpToFirstPlatform || !_instance._isJumpPromptPaused)
            return false;

        _instance.ExecutePausedJumpToFirstPlatform();
        return true;
    }

    /// <summary>플로팅 경고 토스트를 띄웁니다.</summary>
    public static void ShowBlockedToast(string message)
    {
        if (_instance == null || string.IsNullOrEmpty(message)) return;
        _instance.DisplayBlockedToast(message);
    }

    private static HStage1InteractiveTutorial EnsureInstance()
    {
        if (_instance != null) return _instance;

        var existing = FindFirstObjectByType<HStage1InteractiveTutorial>(FindObjectsInactive.Include);
        if (existing != null)
        {
            _instance = existing;
            return _instance;
        }

        var go = new GameObject("[HStage1InteractiveTutorial]");
        _instance = go.AddComponent<HStage1InteractiveTutorial>();
        return _instance;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        EnsureKoreanFont();
        BuildOverlayUIIfNeeded();
        HideAllVisualsImmediate();
    }

    private void OnDestroy()
    {
        StopCompleteFollowUp();
        UnsubscribeCardEvents();
        ReleaseAllTutorialLocks();
        SetGuideDialogueElevated(false);
        KillAllUiTweens();

        DestroyObj(ref _spotlightDimMaterial);

        _sprSkipBtnBg = null;
        _sprToastWarning = null;
        _sprPointerArrow = null;
        _sprDragDot = null;
        _sprFocusRingRound = null;
        _sprTargetBadgeBg = null;
        _sprIconWarning = null;

        if (_instance == this) _instance = null;
    }

    private static void DestroyObj<T>(ref T obj) where T : Object
    {
        if (obj == null) return;
        Destroy(obj);
        obj = null;
    }

    private void StartStage1Tutorial()
    {
        StopCompleteFollowUp();
        if (GameScene.I != null && GameScene.I.currentStageNumber != 1)
        {
            ResetAllInternal(stopVoice: false);
            return;
        }

        // 기존 3챕터 비디오 팝업이 혹시 열려 있다면 닫고 1스테이지 실전 튜토리얼로 일원화
        HRenewTutorialGuide.ForceCloseIfOpen();

        ResolveSceneReferences();
        ResolveStage1Platforms();
        BuildOverlayUIIfNeeded();
        SubscribeCardEvents();

        _hasShownCard2LandedDialogue = false;
        _hasStompedStage1Mob = false;
        _hasWarnedBypassStomp = false;

        EnterStep(E_Stage1TutorialStep.MoveToEdge);
    }

    private void ResetAllInternal(bool stopVoice)
    {
        StopCompleteFollowUp();
        _step = E_Stage1TutorialStep.None;
        _stepElapsed = 0f;
        _isJumpPromptPaused = false;
        _hasLaunchedTutorialJump = false;
        _hasPendingTransitionGuide = false;
        _hasReachedTurnInTransit1 = false;
        _hasShownCard2LandedDialogue = false;
        _hasStompedStage1Mob = false;
        _hasWarnedBypassStomp = false;
        _stage1Mob = null;

        UnsubscribeCardEvents();
        ReleaseAllTutorialLocks();
        SetGuideDialogueElevated(false);
        HideAllVisualsImmediate();

        if (stopVoice) HSoundMng.StopVoice();
    }

    private void SubscribeCardEvents()
    {
        if (_isSubscribedToCardEvents) return;
        CardDragDropSlot.OnCardApplied += HandleCardApplied;
        HPlatformerPlayer.OnRespawned += HandlePlayerRespawned;
        HPatrolMob.OnAnyMobDefeated += HandleMobDefeated;
        _isSubscribedToCardEvents = true;
    }

    private void UnsubscribeCardEvents()
    {
        if (!_isSubscribedToCardEvents) return;
        CardDragDropSlot.OnCardApplied -= HandleCardApplied;
        HPlatformerPlayer.OnRespawned -= HandlePlayerRespawned;
        HPatrolMob.OnAnyMobDefeated -= HandleMobDefeated;
        _isSubscribedToCardEvents = false;
    }

    private void HandlePlayerRespawned()
    {
        if (!IsActive) return;

        // 도약 중이거나 상호작용 잠금 단계 도중 추락·리스폰되었다면 이전 이동 단계로 안전하게 복구
        if (_step == E_Stage1TutorialStep.JumpToFirstPlatform)
        {
            EnterStep(E_Stage1TutorialStep.MoveToEdge);
        }
        else if (_step == E_Stage1TutorialStep.PlaceCard1Conveyor &&
            !IsPlayerGroundedOnPlatform(_platCard1, 0.1f))
        {
            EnterStep(E_Stage1TutorialStep.MoveToEdge);
        }
        else if (_step == E_Stage1TutorialStep.PlaceCard2Jump &&
            !IsPlayerGroundedOnPlatform(_platCard2, 0.1f))
        {
            EnterStep(E_Stage1TutorialStep.TransitToPlat3);
        }
        else if (_step == E_Stage1TutorialStep.StompMonster)
        {
            if (HPlatformerPlayer.LastDeathCause == HPlatformerPlayer.EDeathCause.Monster)
            {
                _hasPendingTransitionGuide = true;
                PlayGuide("몬스터의 정면에 닿으면 위험해요! 점프해서 머리 위를 밟아 처치해 보세요!", 25f, null);
            }
            EnterStep(E_Stage1TutorialStep.TransitToA3b);
        }
        else if (_step == E_Stage1TutorialStep.PlaceCard3SuperBounce &&
            !IsPlayerGroundedOnPlatform(_platCard3, 0.1f))
        {
            EnterStep(E_Stage1TutorialStep.TransitToA3b);
        }
    }

    private void ResolveSceneReferences()
    {
        if (_player == null)
            _player = HPlatformerPlayer.I != null ? HPlatformerPlayer.I : FindFirstObjectByType<HPlatformerPlayer>();
        if (_joyStick == null)
            _joyStick = GameScene.I != null && GameScene.I.leftJoystick != null
                ? GameScene.I.leftJoystick
                : FindFirstObjectByType<HJoyStick>(FindObjectsInactive.Include);
        if (_jumpButton == null)
            _jumpButton = FindFirstObjectByType<HMobileJumpButton>(FindObjectsInactive.Include);
        if (_cardHud == null)
            _cardHud = UICardInventoryHUD.I != null
                ? UICardInventoryHUD.I
                : (GameScene.I != null ? GameScene.I.cardInventoryHUD : FindFirstObjectByType<UICardInventoryHUD>(FindObjectsInactive.Include));

        if (_cardHud != null && _hudUiCamera == null)
        {
            var srcCanvas = _cardHud.GetComponentInParent<Canvas>();
            if (srcCanvas != null && srcCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                _hudUiCamera = srcCanvas.worldCamera;
        }
        ResolveWorldCamera();
    }

    private void ResolveWorldCamera()
    {
        if (_worldCamera != null && _worldCamera.isActiveAndEnabled) return;
        _worldCamera = Camera.main;
        if (_worldCamera == null && HQuarterViewCamera.I != null)
            _worldCamera = HQuarterViewCamera.I.GetComponent<Camera>();
    }

    private void ResolveStage1Platforms()
    {
        _platStart = FindPlatformByNameOrPos("Plat_0", new Vector3(0f, 0f, 0f), 4f);
        _platCard1 = FindPlatformByNameOrPos("Plat_1_Basic", new Vector3(7.5f, 0.2f, 1.2f), 4.5f);
        if (_platCard1 == null)
            _platCard1 = FindPlatformByNameOrPos("Plat_1", new Vector3(7.5f, 0.2f, 1.2f), 4.5f);

        _platTurn = FindPlatformByNameOrPos("Plat_2_Turn", new Vector3(16.0f, 1.2f, 11.5f), 5f);
        _platCard2 = FindPlatformByNameOrPos("Plat_3_LongJump", new Vector3(14.8f, 1.5f, 17.5f), 5f);
        if (_platCard2 == null)
            _platCard2 = FindPlatformByNameOrPos("Plat_3", new Vector3(14.8f, 1.5f, 17.5f), 5f);

        _platHighWall = FindPlatformByNameOrPos("Plat_4_HighWall", new Vector3(18.0f, 6.2f, 24.2f), 5f);
        _platHub = FindPlatformByNameOrPos("S1_Hub", new Vector3(12.0f, 6.8f, 31.0f), 5f);
        _platStepA1 = FindPlatformByNameOrPos("S1_Step_A1", new Vector3(13.5f, 7.2f, 36.5f), 5f);
        _platStepA2 = FindPlatformByNameOrPos("S1_Step_A2", new Vector3(15.5f, 7.8f, 42.0f), 5f);
        _platStepA3 = FindPlatformByNameOrPos("S1_A3", new Vector3(17.5f, 8.5f, 48.0f), 4.5f);
        _platCard3 = FindPlatformByNameOrPos("S1_A3b", new Vector3(18.5f, 9.1f, 53.5f), 5.5f);
        _platA4 = FindPlatformByNameOrPos("S1_A4", new Vector3(20.0f, 14.0f, 60.5f), 5.5f);
        _stage1Mob = ResolveStage1PatrolMob();
    }

    private HPatrolMob ResolveStage1PatrolMob()
    {
        var mobs = FindObjectsByType<HPatrolMob>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        HPatrolMob best = null;
        float bestDistSqr = 36f;
        Vector3 expectedPos = _platStepA3 != null
            ? _platStepA3.transform.position + new Vector3(0f, 0.45f, 0.35f)
            : new Vector3(17.5f, 8.95f, 48.35f);

        for (int i = 0; i < mobs.Length; i++)
        {
            var m = mobs[i];
            if (m == null) continue;
            if (m.name.IndexOf("S1_A3_Mob", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return m;

            if (!m.gameObject.activeInHierarchy) continue;
            float sqr = (m.transform.position - expectedPos).sqrMagnitude;
            if (sqr < bestDistSqr)
            {
                bestDistSqr = sqr;
                best = m;
            }
        }
        return best;
    }

    private static PuzzleInteractableObject FindPlatformByNameOrPos(string keyword, Vector3 expectedPos, float maxDist)
    {
        var all = PuzzleInteractableObject.AllPlatforms;
        PuzzleInteractableObject bestByName = null;
        float bestNameDist = float.MaxValue;

        for (int i = 0; i < all.Count; i++)
        {
            var p = all[i];
            if (p == null || !p.gameObject.activeInHierarchy) continue;
            if (p.name.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                float d = Vector3.Distance(p.transform.position, expectedPos);
                if (d < bestNameDist)
                {
                    bestNameDist = d;
                    bestByName = p;
                }
            }
        }
        if (bestByName != null) return bestByName;

        PuzzleInteractableObject bestByDist = null;
        float minSqr = maxDist * maxDist;
        for (int i = 0; i < all.Count; i++)
        {
            var p = all[i];
            if (p == null || !p.gameObject.activeInHierarchy || p.IsAbilityRestricted) continue;
            float sqr = (p.transform.position - expectedPos).sqrMagnitude;
            if (sqr < minSqr)
            {
                minSqr = sqr;
                bestByDist = p;
            }
        }
        return bestByDist;
    }

    private void EnterStep(E_Stage1TutorialStep nextStep)
    {
        _step = nextStep;
        _stepElapsed = 0f;
        _isJumpPromptPaused = false;
        _hasLaunchedTutorialJump = false;

        ResolveSceneReferences();
        SetTutorialTimePause(false);

        if (_overlayCanvas != null)
            _overlayCanvas.enabled = nextStep != E_Stage1TutorialStep.None && nextStep != E_Stage1TutorialStep.Complete;

        if (_skipButton != null)
            _skipButton.gameObject.SetActive(IsActive);

        if (_spotlightAlpha <= 0.02f)
            _snapSpotlightNextFrame = true;

        HideStepVisualsBeforeSwitch();

        switch (nextStep)
        {
            case E_Stage1TutorialStep.MoveToEdge:
                ApplyLocks(blockMove: false, blockJump: true, stopHorizVel: false, restrictCards: true, allowedEffect: null);
                PlayGuide("지휘관님, 1층에서는 기본 조작과 카드 배치를 익혀보겠습니다! 먼저 앞쪽 발판 끝까지 이동해 보세요.", 120f, null);
                break;

            case E_Stage1TutorialStep.JumpToFirstPlatform:
                if (_player != null && (!_player.IsGrounded || !IsPlayerOnPlatformXZ(_platStart, 0.05f)))
                {
                    _player.PlaceFootAtSafePosition(ResolveStartEdgeWorldPos());
                }
                _isJumpPromptPaused = true;
                SetTutorialTimePause(true);
                ApplyLocks(blockMove: true, blockJump: false, stopHorizVel: true, restrictCards: true, allowedEffect: null);
                PlayGuide("발판 끝에 도착했습니다! 지금 점프 버튼(또는 Space)을 눌러 앞 발판으로 건너가 보세요!", 120f, null);
                break;

            case E_Stage1TutorialStep.PlaceCard1Conveyor:
                if (HasPlacedTrait(_platCard1, E_CardEffect.Conveyor) || GetSlotIndexForStep(E_CardEffect.Conveyor) < 0)
                {
                    EnterStep(E_Stage1TutorialStep.TransitToPlat3);
                    return;
                }
                ApplyLocks(blockMove: true, blockJump: true, stopHorizVel: true, restrictCards: true, allowedEffect: E_CardEffect.Conveyor);
                if (_targetBadgeText != null) _targetBadgeText.text = "고블린 돌진 카드를 이 발판에 드래그";
                PlayGuide("앞쪽 협곡이 너무 넓어 일반 점프로는 건널 수 없습니다! '고블린의 돌진 가속' 카드를 이 발판에 끌어다 놓아주세요.", 120f, "Vo_Stage1Tut_Card1_Conveyor");
                break;

            case E_Stage1TutorialStep.TransitToPlat3:
                _hasReachedTurnInTransit1 = false;
                ApplyLocks(blockMove: false, blockJump: false, stopHorizVel: false, restrictCards: true, allowedEffect: null);
                if (!_hasPendingTransitionGuide)
                    PlayGuide("가속 발판을 타고 저편을 건넌 뒤, 화살표가 가리키는 다음 카드 발판까지 이동하세요.", 120f, null);
                _hasPendingTransitionGuide = false;
                break;

            case E_Stage1TutorialStep.PlaceCard2Jump:
                if (HasPlacedTrait(_platCard2, E_CardEffect.Jump) || GetSlotIndexForStep(E_CardEffect.Jump) < 0)
                {
                    EnterStep(E_Stage1TutorialStep.TransitToA3b);
                    return;
                }
                ApplyLocks(blockMove: true, blockJump: true, stopHorizVel: true, restrictCards: true, allowedEffect: E_CardEffect.Jump);
                if (_targetBadgeText != null) _targetBadgeText.text = "튕겨내기 카드를 이 발판에 드래그";
                PlayGuide("저 앞 성벽이 너무 높아서 그냥 점프로는 올라갈 수 없군요! '슬라임의 튕겨내기' 카드를 이 발판에 배치해 주세요.", 120f, "Vo_Stage1Tut_Card2_Jump");
                break;

            case E_Stage1TutorialStep.TransitToA3b:
                ApplyLocks(blockMove: false, blockJump: false, stopHorizVel: false, restrictCards: true, allowedEffect: null);
                if (!_hasPendingTransitionGuide)
                    PlayGuide(_hasStompedStage1Mob
                        ? "몬스터를 처치했습니다! 화살표를 따라 마지막 카드 발판까지 이동하세요."
                        : "체크포인트 깃발을 지나 화살표를 따라 마지막 도약 발판까지 이동하세요.", 120f, null);
                _hasPendingTransitionGuide = false;
                break;

            case E_Stage1TutorialStep.StompMonster:
                if (_stage1Mob == null)
                    _stage1Mob = ResolveStage1PatrolMob();
                if (_stage1Mob == null || _stage1Mob.IsDefeated)
                {
                    _hasStompedStage1Mob = true;
                    EnterStep(E_Stage1TutorialStep.TransitToA3b);
                    return;
                }
                _hasWarnedBypassStomp = false;
                ApplyLocks(blockMove: false, blockJump: false, stopHorizVel: false, restrictCards: true, allowedEffect: null);
                PlayGuide("앞에 순찰 몬스터가 길을 막고 있습니다! 점프해서 머리 위를 밟으면 처치하고 공중 추가 점프도 얻을 수 있어요!", 120f, "Vo_Stage1Tut_MonsterStomp");
                break;

            case E_Stage1TutorialStep.PlaceCard3SuperBounce:
                if (HasPlacedTrait(_platCard3, E_CardEffect.SuperBounce) || GetSlotIndexForStep(E_CardEffect.SuperBounce) < 0)
                {
                    CompleteTutorial();
                    return;
                }
                ApplyLocks(blockMove: true, blockJump: true, stopHorizVel: true, restrictCards: true, allowedEffect: E_CardEffect.SuperBounce);
                if (_targetBadgeText != null) _targetBadgeText.text = "대도약 카드를 이 발판에 드래그";
                PlayGuide("마지막 관문입니다! 거대한 절벽을 넘으려면 아껴둔 '킹 슬라임의 대도약' 카드를 지금 발판에 배치해 주세요.", 120f, "Vo_Stage1Tut_Card3_SuperBounce");
                break;

            case E_Stage1TutorialStep.Complete:
                CompleteTutorial();
                break;
        }

        SetGuideDialogueElevated(IsActive);
        UpdateSpotlightDim(0f);
    }

    private void CompleteTutorial()
    {
        StopCompleteFollowUp();
        _step = E_Stage1TutorialStep.Complete;
        UnsubscribeCardEvents();
        ReleaseAllTutorialLocks();
        SetGuideDialogueElevated(false);
        HideAllVisualsImmediate();

        PlayerPrefs.SetInt("TutorialCompleted", 1);
        PlayerPrefs.Save();

        PlayGuide("마지막 카드까지 완벽하게 활용하셨습니다! 이제 사다리를 타고 올라가 황금빛 골 지점까지 함께 나아가시죠!", 11.2f, "Vo_Stage1Tut_Complete");
        _step = E_Stage1TutorialStep.None;
        HBeginnerGuideController.RefreshForCurrentStage(1);
        _completeFollowUpCoroutine = StartCoroutine(CoExplainBeginnerGuideAfterComplete());
    }

    private void SkipTutorial()
    {
        StopCompleteFollowUp();
        HSoundMng.PlayButtonClick();
        HSoundMng.StopVoice();
        _step = E_Stage1TutorialStep.None;
        UnsubscribeCardEvents();
        ReleaseAllTutorialLocks();
        SetGuideDialogueElevated(false);
        HideAllVisualsImmediate();

        PlayerPrefs.SetInt("TutorialCompleted", 1);
        PlayerPrefs.Save();

        HBeginnerGuideController.RefreshForCurrentStage(1);
        HRenewGuideDialogue.Show("튜토리얼을 건너뛰었습니다. 초보자 추천 배치는 설정에서 켜고 끌 수 있습니다!", 4.2f, false, "수습 기사 토마스");
    }

    private void StopCompleteFollowUp()
    {
        if (_completeFollowUpCoroutine == null) return;
        StopCoroutine(_completeFollowUpCoroutine);
        _completeFollowUpCoroutine = null;
    }

    private System.Collections.IEnumerator CoExplainBeginnerGuideAfterComplete()
    {
        yield return new WaitForSeconds(11.1f);
        _completeFollowUpCoroutine = null;

        if (IsActive || (GameScene.I != null && (GameScene.I.currentStageNumber != 1 || GameScene.I.IsStageCleared)))
            yield break;

        PlayGuide(
            "다음 층부터는 발판 위에 '초보자 추천 배치'가 표시됩니다! 직접 풀고 싶다면 설정에서 언제든 껐다 켤 수 있어요.",
            10.2f,
            "Vo_Stage1Tut_BeginnerGuide");
    }

    private void ApplyLocks(bool blockMove, bool blockJump, bool stopHorizVel, bool restrictCards, E_CardEffect? allowedEffect)
    {
        ResolveSceneReferences();

        if (_player != null)
            _player.SetTutorialInputLock(blockMove, blockJump, stopHorizVel);

        if (_joyStick != null)
        {
            _joyStick.isInputBlocked = blockMove;
            if (blockMove) _joyStick.ForceRelease();
        }

        if (_jumpButton != null)
        {
            _jumpButton.isInputBlocked = blockJump;
            if (blockJump) _jumpButton.ForceRelease();
        }

        if (_cardHud != null)
        {
            int allowedSlot = restrictCards && allowedEffect.HasValue
                ? GetSlotIndexForStep(allowedEffect)
                : -1;
            _cardHud.SetTutorialSlotDim(restrictCards, allowedSlot);
        }
    }

    private void ReleaseAllTutorialLocks()
    {
        SetTutorialTimePause(false);

        if (_player != null)
            _player.SetTutorialInputLock(false, false, false);
        else if (HPlatformerPlayer.I != null)
            HPlatformerPlayer.I.SetTutorialInputLock(false, false, false);

        if (_joyStick != null) _joyStick.isInputBlocked = false;
        if (_jumpButton != null) _jumpButton.isInputBlocked = false;

        if (_cardHud != null)
            _cardHud.SetTutorialSlotDim(false, -1);
        else if (UICardInventoryHUD.I != null)
            UICardInventoryHUD.I.SetTutorialSlotDim(false, -1);
    }

    private void SetTutorialTimePause(bool paused)
    {
        if (paused)
        {
            if (!_isTimeScalePausedByTutorial)
            {
                _savedTimeScale = Time.timeScale > 0.01f ? Time.timeScale : 1f;
                _isTimeScalePausedByTutorial = true;
            }
            Time.timeScale = 0f;
        }
        else if (_isTimeScalePausedByTutorial)
        {
            Time.timeScale = _savedTimeScale > 0.01f ? _savedTimeScale : 1f;
            _isTimeScalePausedByTutorial = false;
        }
    }

    private int GetSlotIndexForStep(E_CardEffect? effect)
    {
        ResolveSceneReferences();
        if (_cardHud == null || !effect.HasValue) return -1;
        int idx = _cardHud.FindSlotIndexByEffect(effect.Value);
        if (idx >= 0 && !_cardHud.CanUseSlot(idx)) return -1;
        return idx;
    }

    private E_CardEffect? GetExpectedEffectForCurrentStep()
    {
        switch (_step)
        {
            case E_Stage1TutorialStep.PlaceCard1Conveyor: return E_CardEffect.Conveyor;
            case E_Stage1TutorialStep.PlaceCard2Jump: return E_CardEffect.Jump;
            case E_Stage1TutorialStep.PlaceCard3SuperBounce: return E_CardEffect.SuperBounce;
            default: return null;
        }
    }

    private PuzzleInteractableObject GetExpectedPlatformForCurrentStep()
    {
        switch (_step)
        {
            case E_Stage1TutorialStep.PlaceCard1Conveyor: return _platCard1;
            case E_Stage1TutorialStep.PlaceCard2Jump: return _platCard2;
            case E_Stage1TutorialStep.PlaceCard3SuperBounce: return _platCard3;
            default: return null;
        }
    }

    private bool CheckCanDragCardSlot(int slotIndex, out string blockMessage)
    {
        blockMessage = null;
        if (!IsActive) return true;

        E_CardEffect? expectedEffect = GetExpectedEffectForCurrentStep();
        if (!expectedEffect.HasValue)
        {
            switch (_step)
            {
                case E_Stage1TutorialStep.MoveToEdge:
                    blockMessage = "먼저 앞쪽 발판 끝까지 이동해 보세요!";
                    break;
                case E_Stage1TutorialStep.JumpToFirstPlatform:
                    blockMessage = "먼저 점프 버튼으로 앞 발판까지 뛰어넘어 보세요!";
                    break;
                case E_Stage1TutorialStep.StompMonster:
                    blockMessage = "먼저 점프해서 몬스터의 머리 위를 밟아 처치해 주세요!";
                    break;
                default:
                    blockMessage = "먼저 화살표가 가리키는 다음 발판으로 이동하세요!";
                    break;
            }
            return false;
        }

        ResolveSceneReferences();
        CardData card = _cardHud != null ? _cardHud.GetCardData(slotIndex) : null;
        if (card == null || card.effectType != expectedEffect.Value)
        {
            blockMessage = "빛나는 화살표가 강조한 카드를 먼저 사용해 주세요!";
            return false;
        }
        return true;
    }

    private bool CheckCanDropCardOnTarget(int slotIndex, PuzzleInteractableObject target, out string blockMessage)
    {
        blockMessage = null;
        if (!IsActive) return true;

        if (!CheckCanDragCardSlot(slotIndex, out blockMessage))
            return false;

        if (target == null) return true;

        PuzzleInteractableObject expectedPlat = GetExpectedPlatformForCurrentStep();
        if (expectedPlat != null && target != expectedPlat)
        {
            blockMessage = "잘못된 위치예요! 황금 화살표가 가리키는 발판에 놓아야 합니다!";
            return false;
        }
        return true;
    }

    private bool CheckTargetAllowed(PuzzleInteractableObject target, CardData card)
    {
        if (!IsActive) return true;
        E_CardEffect? expectedEffect = GetExpectedEffectForCurrentStep();
        if (!expectedEffect.HasValue) return false;
        if (card != null && card.effectType != expectedEffect.Value) return false;
        PuzzleInteractableObject expectedPlat = GetExpectedPlatformForCurrentStep();
        return expectedPlat == null || target == expectedPlat;
    }

    private void HandleBlockedAction(string actionType)
    {
        if (!IsActive) return;

        if (Time.unscaledTime - _lastBlockedNotifyTime < BlockedNoticeCooldown) return;
        _lastBlockedNotifyTime = Time.unscaledTime;

        HSoundMng.PlayEffect(SoundClipNames.CardDeny);

        if (_step == E_Stage1TutorialStep.MoveToEdge && actionType == "jump")
        {
            DisplayBlockedToast("먼저 앞쪽 발판 끝까지 달려가 주세요!");
            PulseRect(_targetBadgeRect);
            return;
        }

        if (_step == E_Stage1TutorialStep.JumpToFirstPlatform && _isJumpPromptPaused && actionType == "move")
        {
            DisplayBlockedToast("지금은 오른쪽 점프 버튼(또는 Space)을 눌러 건너가세요!");
            PulseRect(_controlArrowRect);
            return;
        }

        E_CardEffect? expectedEffect = GetExpectedEffectForCurrentStep();
        if (expectedEffect.HasValue)
        {
            DisplayBlockedToast("먼저 아래 강조된 카드를 화살표 발판에 배치해야 움직일 수 있어요!");
            PulseRect(_dragArrowHeadRect);
            return;
        }

        DisplayBlockedToast("현재 단계 안내를 먼저 완료해 주세요!");
    }

    private static bool HasPlacedTrait(PuzzleInteractableObject plat, E_CardEffect effect)
    {
        return plat != null && plat.HasTrait && plat.CurrentTrait == effect;
    }

    private void HandleCardApplied(CardData card, PuzzleInteractableObject target)
    {
        if (!IsActive || card == null || target == null) return;

        if (_step == E_Stage1TutorialStep.PlaceCard1Conveyor &&
            card.effectType == E_CardEffect.Conveyor &&
            (_platCard1 == null || target == _platCard1))
        {
            _hasPendingTransitionGuide = true;
            PlayGuide("완벽합니다! 방금 쓴 카드는 사라져서 다시 되돌릴 수 없어요. 이제 가속 발판을 타고 저편으로 힘껏 도약해 보세요!", 25f, "Vo_Stage1Tut_Card1_Done");
            EnterStep(E_Stage1TutorialStep.TransitToPlat3);
            return;
        }

        if (_step == E_Stage1TutorialStep.PlaceCard2Jump &&
            card.effectType == E_CardEffect.Jump &&
            (_platCard2 == null || target == _platCard2))
        {
            _hasPendingTransitionGuide = true;
            PlayGuide("좋아요! 튕겨내기 발판으로 위쪽 높은 발판까지 뛰어올라 보세요!", 25f, null);
            EnterStep(E_Stage1TutorialStep.TransitToA3b);
            return;
        }

        if (_step == E_Stage1TutorialStep.PlaceCard3SuperBounce &&
            card.effectType == E_CardEffect.SuperBounce &&
            (_platCard3 == null || target == _platCard3))
        {
            CompleteTutorial();
        }
    }

    private void HandleMobDefeated(HPatrolMob mob)
    {
        if (!IsActive) return;
        if (_stage1Mob != null && mob != null && mob != _stage1Mob) return;

        _hasStompedStage1Mob = true;
        if (_step == E_Stage1TutorialStep.StompMonster || _step == E_Stage1TutorialStep.TransitToA3b)
        {
            _hasPendingTransitionGuide = true;
            PlayGuide("나이스 스톰프! 몬스터를 밟아 처치하고 공중 추가 점프도 얻었습니다! 이제 마지막 카드 발판으로 이동하세요.", 25f, null);
            EnterStep(E_Stage1TutorialStep.TransitToA3b);
        }
    }

    private void Update()
    {
        if (!IsActive)
        {
            if (_overlayCanvas != null && _overlayCanvas.enabled)
                _overlayCanvas.enabled = false;
            return;
        }

        // 스테이지 1이 아니게 되면 즉시 정리
        if (GameScene.I != null && GameScene.I.currentStageNumber != 1)
        {
            ResetAllInternal(stopVoice: false);
            return;
        }

        // 설정 모달, 확인 팝업, 무응답 경고가 열려 있으면 오버레이 숨겨 버튼 충돌 방지
        bool modalBlocking = IsModalBlocking();

        if (_overlayCanvas != null)
            _overlayCanvas.enabled = !modalBlocking;

        SetGuideDialogueElevated(!modalBlocking && IsActive);

        if (modalBlocking) return;

        float dt = GetSafeUnscaledDeltaTime();
        _stepElapsed += dt;

        ResolveSceneReferences();
        UpdateStepCompletionLogic(dt);
        if (!IsActive) return;

        UpdateToastTimer();
    }

    private void LateUpdate()
    {
        if (!IsActive) return;
        if (IsModalBlocking()) return;

        float dt = GetSafeUnscaledDeltaTime();
        ResolveSceneReferences();
        UpdateOverlayVisuals();
        UpdateSpotlightDim(dt);
    }

    private static bool IsModalBlocking()
    {
        return HDungeonSettingsModal.IsOpen ||
               HRenewSettingsModal.IsOpen ||
               UIMng.IsMsgBoxOpen ||
               HInactivityReturnMonitor.IsWarningOpen ||
               (HSceneLoadingOverlay.Instance != null && HSceneLoadingOverlay.Instance.IsLoading);
    }

    private static float GetSafeUnscaledDeltaTime()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f || dt > 0.1f) dt = 0.016f;
        return dt;
    }

    private void UpdateStepCompletionLogic(float dt)
    {
        if (_player == null) return;

        switch (_step)
        {
            case E_Stage1TutorialStep.MoveToEdge:
            {
                if (IsPlayerAtStartPlatformEdge())
                {
                    EnterStep(E_Stage1TutorialStep.JumpToFirstPlatform);
                }
                break;
            }

            case E_Stage1TutorialStep.JumpToFirstPlatform:
            {
                if (_isJumpPromptPaused)
                {
                    var kb = Keyboard.current;
                    if (kb != null && kb.spaceKey.wasPressedThisFrame)
                    {
                        ExecutePausedJumpToFirstPlatform();
                    }
                    break;
                }

                if (_hasLaunchedTutorialJump && IsPlayerGroundedOnPlatform(_platCard1, 0.10f))
                {
                    EnterStep(E_Stage1TutorialStep.PlaceCard1Conveyor);
                }
                break;
            }

            case E_Stage1TutorialStep.PlaceCard1Conveyor:
            {
                if (HasPlacedTrait(_platCard1, E_CardEffect.Conveyor))
                {
                    EnterStep(E_Stage1TutorialStep.TransitToPlat3);
                }
                else if (GetSlotIndexForStep(E_CardEffect.Conveyor) < 0 && _stepElapsed > 0.5f)
                {
                    EnterStep(E_Stage1TutorialStep.TransitToPlat3);
                }
                break;
            }

            case E_Stage1TutorialStep.TransitToPlat3:
            {
                if (!_hasReachedTurnInTransit1 && IsPlayerGroundedOnPlatform(_platTurn, 0.25f))
                    _hasReachedTurnInTransit1 = true;

                if (IsPlayerGroundedOnPlatform(_platCard2, 0.05f))
                {
                    EnterStep(E_Stage1TutorialStep.PlaceCard2Jump);
                }
                break;
            }

            case E_Stage1TutorialStep.PlaceCard2Jump:
            {
                if (HasPlacedTrait(_platCard2, E_CardEffect.Jump))
                {
                    EnterStep(E_Stage1TutorialStep.TransitToA3b);
                }
                else if (GetSlotIndexForStep(E_CardEffect.Jump) < 0 && _stepElapsed > 0.5f)
                {
                    EnterStep(E_Stage1TutorialStep.TransitToA3b);
                }
                break;
            }

            case E_Stage1TutorialStep.TransitToA3b:
            {
                if (!_hasShownCard2LandedDialogue && IsPlayerGroundedOnPlatform(_platHighWall, 0.25f))
                {
                    _hasShownCard2LandedDialogue = true;
                    PlayGuide("훌륭합니다! 슬라임의 탄성으로 단숨에 올라왔네요! 이제 체크포인트 깃발을 지나 위쪽 마지막 도약 발판까지 나아갑시다!", 25f, "Vo_Stage1Tut_Card2_Done");
                }

                if (_stage1Mob == null)
                    _stage1Mob = ResolveStage1PatrolMob();
                bool isMobAlive = _stage1Mob != null && !_stage1Mob.IsDefeated;

                if (isMobAlive &&
                    (IsPlayerGroundedOnPlatform(_platStepA2, 0.25f) ||
                     IsPlayerGroundedOnPlatform(_platStepA3, 0.25f) ||
                     IsPlayerGroundedOnPlatform(_platCard3, 0.25f)))
                {
                    EnterStep(E_Stage1TutorialStep.StompMonster);
                    break;
                }

                if (!isMobAlive && IsPlayerGroundedOnPlatform(_platCard3, 0.05f))
                {
                    EnterStep(E_Stage1TutorialStep.PlaceCard3SuperBounce);
                }
                break;
            }

            case E_Stage1TutorialStep.StompMonster:
            {
                if (_stage1Mob == null || _stage1Mob.IsDefeated)
                {
                    HandleMobDefeated(_stage1Mob);
                    break;
                }

                if (!_hasWarnedBypassStomp && IsPlayerGroundedOnPlatform(_platCard3, 0.10f))
                {
                    _hasWarnedBypassStomp = true;
                    DisplayBlockedToast("먼저 뒤쪽 발판의 순찰 몬스터 머리 위를 밟아 처치해 주세요!");
                }
                break;
            }

            case E_Stage1TutorialStep.PlaceCard3SuperBounce:
            {
                if (HasPlacedTrait(_platCard3, E_CardEffect.SuperBounce))
                {
                    CompleteTutorial();
                }
                else if (GetSlotIndexForStep(E_CardEffect.SuperBounce) < 0 && _stepElapsed > 0.5f)
                {
                    CompleteTutorial();
                }
                break;
            }
        }
    }

    private bool IsPlayerGroundedOnPlatform(PuzzleInteractableObject plat, float marginXZ)
    {
        if (_player == null || plat == null || !_player.IsGrounded) return false;
        if (_player.GetCurrentStandingPlatform() == plat) return true;

        var col = plat.GetComponent<Collider>();
        if (col == null) return false;

        Bounds b = col.bounds;
        Vector3 foot = _player.GetFootPosition();
        bool inXZ = foot.x >= b.min.x - marginXZ && foot.x <= b.max.x + marginXZ &&
                    foot.z >= b.min.z - marginXZ && foot.z <= b.max.z + marginXZ;
        return inXZ && foot.y >= b.max.y - 0.45f && foot.y <= b.max.y + 0.65f;
    }

    private bool IsPlayerStandingOnPlatform(PuzzleInteractableObject plat, float marginXZ)
    {
        if (_player == null || plat == null) return false;
        if (_player.IsGrounded && _player.GetCurrentStandingPlatform() == plat) return true;

        var col = plat.GetComponent<Collider>();
        if (col == null) return false;

        Bounds b = col.bounds;
        Vector3 foot = _player.GetFootPosition();
        bool inXZ = foot.x >= b.min.x - marginXZ && foot.x <= b.max.x + marginXZ &&
                    foot.z >= b.min.z - marginXZ && foot.z <= b.max.z + marginXZ;
        if (!inXZ) return false;

        if (_player.IsGrounded)
            return foot.y >= b.max.y - 0.55f && foot.y <= b.max.y + 0.85f;

        return _player.Velocity.y <= 0.6f && foot.y >= b.max.y - 0.30f && foot.y <= b.max.y + 0.35f;
    }

    private bool IsPlayerNearPlatformForPlacement(PuzzleInteractableObject plat, float maxHorizDist, float maxVertDiff)
    {
        if (_player == null || plat == null) return false;
        if (IsPlayerStandingOnPlatform(plat, 0.7f)) return true;

        if (!_player.IsGrounded) return false;
        Vector3 p = _player.transform.position;
        Vector3 t = plat.transform.position;
        float dx = p.x - t.x;
        float dz = p.z - t.z;
        float horizSq = dx * dx + dz * dz;
        return horizSq <= maxHorizDist * maxHorizDist && Mathf.Abs(p.y - t.y) <= maxVertDiff;
    }

    private void ExecutePausedJumpToFirstPlatform()
    {
        if (_step != E_Stage1TutorialStep.JumpToFirstPlatform || !_isJumpPromptPaused)
            return;

        _isJumpPromptPaused = false;
        _hasLaunchedTutorialJump = true;
        SetTutorialTimePause(false);
        ApplyLocks(blockMove: false, blockJump: false, stopHorizVel: false, restrictCards: true, allowedEffect: null);

        if (_player != null)
            _player.ExecuteTutorialJumpToPlatform(_platCard1);

        HideStepVisualsBeforeSwitch();
    }

    private Vector3 ResolveStartEdgeWorldPos()
    {
        if (_platStart == null)
            return new Vector3(2.4f, 0.5f, 0.4f);

        var startCol = _platStart.GetComponent<Collider>();
        Bounds b = startCol != null ? startCol.bounds : new Bounds(_platStart.transform.position, new Vector3(6.5f, 1.0f, 6.5f));
        Vector3 nextPos = _platCard1 != null ? _platCard1.transform.position : (b.center + Vector3.right * 7.5f);
        Vector3 dir = nextPos - b.center;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) dir = Vector3.right;
        dir.Normalize();

        float tx = Mathf.Abs(dir.x) > 0.001f ? b.extents.x / Mathf.Abs(dir.x) : float.MaxValue;
        float tz = Mathf.Abs(dir.z) > 0.001f ? b.extents.z / Mathf.Abs(dir.z) : float.MaxValue;
        float edgeDist = Mathf.Min(tx, tz);
        float safeDist = Mathf.Max(0.4f, edgeDist - 0.85f);
        return new Vector3(b.center.x + dir.x * safeDist, b.max.y, b.center.z + dir.z * safeDist);
    }

    private bool IsPlayerAtStartPlatformEdge()
    {
        if (_player == null || !_player.IsGrounded || _platStart == null)
            return false;

        var startCol = _platStart.GetComponent<Collider>();
        if (startCol == null) return false;

        Bounds b = startCol.bounds;
        Vector3 foot = _player.GetFootPosition();
        if (!IsPlayerOnPlatformXZ(_platStart, 0.25f))
            return false;

        Vector3 edgePos = ResolveStartEdgeWorldPos();
        Vector2 footXZ = new Vector2(foot.x, foot.z);
        Vector2 edgeXZ = new Vector2(edgePos.x, edgePos.z);
        if (Vector2.Distance(footXZ, edgeXZ) <= 1.20f)
            return true;

        Vector2 centerXZ = new Vector2(b.center.x, b.center.z);
        Vector2 dir = (edgeXZ - centerXZ).normalized;
        float edgeProj = Vector2.Dot(edgeXZ - centerXZ, dir);
        float footProj = Vector2.Dot(footXZ - centerXZ, dir);
        return footProj >= edgeProj - 0.45f;
    }

    private bool IsPlayerOnPlatformXZ(PuzzleInteractableObject plat, float marginXZ)
    {
        if (_player == null || plat == null) return false;
        var col = plat.GetComponent<Collider>();
        if (col == null) return false;

        Bounds b = col.bounds;
        Vector3 foot = _player.GetFootPosition();
        return foot.x >= b.min.x - marginXZ && foot.x <= b.max.x + marginXZ &&
               foot.z >= b.min.z - marginXZ && foot.z <= b.max.z + marginXZ;
    }

    private void PlayGuide(string message, float duration, string voiceClip)
    {
        HRenewGuideDialogue.Show(message, duration, false, "수습 기사 토마스", voiceClip);
    }

    private void SetGuideDialogueElevated(bool isElevated)
    {
        if (!isElevated)
        {
            if (_elevatedDialogueCanvas != null)
            {
                _elevatedDialogueCanvas.overrideSorting = false;
                if (_addedDialogueCanvas)
                    Destroy(_elevatedDialogueCanvas);
            }
            _elevatedDialogueCanvas = null;
            _addedDialogueCanvas = false;
            return;
        }

        if (HRenewGuideDialogue.I == null) return;

        if (_elevatedDialogueCanvas == null || _elevatedDialogueCanvas.gameObject != HRenewGuideDialogue.I.gameObject)
        {
            var existingCanvas = HRenewGuideDialogue.I.GetComponent<Canvas>();
            if (existingCanvas == null)
            {
                _elevatedDialogueCanvas = HRenewGuideDialogue.I.gameObject.AddComponent<Canvas>();
                _addedDialogueCanvas = true;
            }
            else
            {
                _elevatedDialogueCanvas = existingCanvas;
                _addedDialogueCanvas = false;
            }
        }

        if (_elevatedDialogueCanvas != null)
        {
            _elevatedDialogueCanvas.overrideSorting = true;
            if (_elevatedDialogueCanvas.sortingOrder < 60)
                _elevatedDialogueCanvas.sortingOrder = 60;
        }
    }

    private void UpdateSpotlightDim(float dt)
    {
        if (_spotlightDimRect == null || _spotlightDimImg == null || _spotlightDimMaterial == null)
            return;

        if (_spotlightDimRect.rect.width < 10f || _spotlightDimRect.rect.height < 10f)
            Canvas.ForceUpdateCanvases();

        if (_spotlightDimRect.rect.width < 10f || _spotlightDimRect.rect.height < 10f)
            return;

        ComputeTargetSpotlight(out float targetAlpha, out float dimOpacity, out bool raycastBlock,
            out Vector4 h1, out Vector4 hp1, out Vector4 h2, out Vector4 hp2, out Vector4 h3, out Vector4 hp3);

        _spotlightTargetAlpha = targetAlpha;
        _spotlightDimOpacity = dimOpacity;
        _spotlightDimImg.raycastTarget = raycastBlock;

        if (_snapSpotlightNextFrame)
        {
            _hole1Curr = h1;
            _hole1ParamsCurr = hp1;
            _hole2Curr = h2;
            _hole2ParamsCurr = hp2;
            _hole3Curr = h3;
            _hole3ParamsCurr = hp3;
            _snapSpotlightNextFrame = false;
        }
        else
        {
            // 비활성 구멍은 좌표를 중앙으로 끌어오지 않고 제자리에서 사라지게 유지
            if (hp1.y < 0.01f) h1 = _hole1Curr;
            if (hp2.y < 0.01f) h2 = _hole2Curr;
            if (hp3.y < 0.01f) h3 = _hole3Curr;

            float lerpT = Mathf.Clamp01(dt * 11f);
            _hole1Curr = Vector4.Lerp(_hole1Curr, h1, lerpT);
            _hole1ParamsCurr = Vector4.Lerp(_hole1ParamsCurr, hp1, lerpT);
            _hole2Curr = Vector4.Lerp(_hole2Curr, h2, lerpT);
            _hole2ParamsCurr = Vector4.Lerp(_hole2ParamsCurr, hp2, lerpT);
            _hole3Curr = Vector4.Lerp(_hole3Curr, h3, lerpT);
            _hole3ParamsCurr = Vector4.Lerp(_hole3ParamsCurr, hp3, lerpT);
        }

        float fadeSpeed = _spotlightTargetAlpha > _spotlightAlpha ? 7.5f : 9.0f;
        _spotlightAlpha = dt > 0f
            ? Mathf.MoveTowards(_spotlightAlpha, _spotlightTargetAlpha, dt * fadeSpeed)
            : (_spotlightTargetAlpha > 0f ? 0.35f : 0f);

        bool shouldDraw = _spotlightAlpha > 0.005f || _spotlightTargetAlpha > 0.005f;
        _spotlightDimImg.enabled = shouldDraw;
        if (shouldDraw)
            PushSpotlightParams();
    }

    private void ComputeTargetSpotlight(
        out float targetAlpha,
        out float dimOpacity,
        out bool raycastBlock,
        out Vector4 h1,
        out Vector4 hp1,
        out Vector4 h2,
        out Vector4 hp2,
        out Vector4 h3,
        out Vector4 hp3)
    {
        Vector2 rectSize = _spotlightDimRect.rect.size;
        Vector2 centerFallback = rectSize * 0.5f;
        h1 = new Vector4(centerFallback.x, centerFallback.y, 120f, 120f);
        hp1 = new Vector4(120f, 0f, 10f, 0f);
        h2 = new Vector4(centerFallback.x, centerFallback.y, 120f, 80f);
        hp2 = new Vector4(28f, 0f, 12f, 0f);
        h3 = new Vector4(centerFallback.x, centerFallback.y, 120f, 80f);
        hp3 = new Vector4(28f, 0f, 12f, 0f);
        targetAlpha = 0f;
        dimOpacity = 0.88f;
        raycastBlock = false;

        switch (_step)
        {
            case E_Stage1TutorialStep.MoveToEdge:
            {
                targetAlpha = 1f;
                dimOpacity = 0.84f;
                RectTransform joyRect = _joyStick != null ? _joyStick.GetComponent<RectTransform>() : null;
                if (TryGetUiRectInSpotlightCoords(joyRect, 14f, 14f, out Vector4 joyHole))
                {
                    float r = Mathf.Max(joyHole.z, joyHole.w);
                    h1 = new Vector4(joyHole.x, joyHole.y, r, r);
                    hp1 = new Vector4(r, 1f, 12f, 0f);
                }

                Bounds areaBounds = GetPlayerWorldBounds();
                if (_platStart != null && _platStart.GetComponent<Collider>() != null)
                    areaBounds.Encapsulate(_platStart.GetComponent<Collider>().bounds);
                areaBounds.Encapsulate(new Bounds(ResolveStartEdgeWorldPos(), new Vector3(1.8f, 1.2f, 1.8f)));
                if (TryGetWorldBoundsInSpotlightCoords(areaBounds, 34f, 28f, 120f, 92f, 240f, 175f, out Vector4 pHole))
                {
                    h2 = pHole;
                    hp2 = new Vector4(36f, 1f, 22f, 0f);
                }
                break;
            }

            case E_Stage1TutorialStep.JumpToFirstPlatform:
            {
                if (!_isJumpPromptPaused)
                {
                    targetAlpha = 0f;
                    break;
                }

                targetAlpha = 1f;
                dimOpacity = 0.88f;
                RectTransform jumpRect = _jumpButton != null ? _jumpButton.GetComponent<RectTransform>() : null;
                if (TryGetUiRectInSpotlightCoords(jumpRect, 16f, 16f, out Vector4 jumpHole))
                {
                    float r = Mathf.Max(jumpHole.z, jumpHole.w);
                    h1 = new Vector4(jumpHole.x, jumpHole.y, r, r);
                    hp1 = new Vector4(r, 1f, 12f, 0f);
                }

                // 땅 끝에 멈춘 플레이어와 건너갈 목표 발판(Plat_1_Basic)을 함께 밝게 비춘다
                Bounds jumpAreaBounds = GetPlayerWorldBounds();
                if (_platCard1 != null)
                {
                    var pCol = _platCard1.GetComponent<Collider>();
                    if (pCol != null) jumpAreaBounds.Encapsulate(pCol.bounds);
                    else jumpAreaBounds.Encapsulate(new Bounds(_platCard1.transform.position, new Vector3(2.8f, 1.2f, 2.8f)));
                }
                if (TryGetWorldBoundsInSpotlightCoords(jumpAreaBounds, 36f, 32f, 120f, 88f, 320f, 210f, out Vector4 platHole))
                {
                    h2 = platHole;
                    hp2 = new Vector4(36f, 1f, 20f, 0f);
                }
                break;
            }

            case E_Stage1TutorialStep.StompMonster:
            {
                targetAlpha = 1f;
                dimOpacity = 0.64f;

                RectTransform joyRect = _joyStick != null ? _joyStick.GetComponent<RectTransform>() : null;
                if (TryGetUiRectInSpotlightCoords(joyRect, 14f, 14f, out Vector4 joyHole))
                {
                    float r = Mathf.Max(joyHole.z, joyHole.w);
                    h1 = new Vector4(joyHole.x, joyHole.y, r, r);
                    hp1 = new Vector4(r, 1f, 12f, 0f);
                }

                RectTransform jumpRect = _jumpButton != null ? _jumpButton.GetComponent<RectTransform>() : null;
                if (TryGetUiRectInSpotlightCoords(jumpRect, 16f, 16f, out Vector4 jumpHole))
                {
                    float r = Mathf.Max(jumpHole.z, jumpHole.w);
                    h2 = new Vector4(jumpHole.x, jumpHole.y, r, r);
                    hp2 = new Vector4(r, 1f, 12f, 0f);
                }

                Vector3 mobPos = _stage1Mob != null
                    ? _stage1Mob.transform.position
                    : (_platStepA3 != null ? _platStepA3.transform.position + Vector3.up * 0.6f : new Vector3(17.5f, 8.95f, 48.35f));
                Bounds focusBounds = new Bounds(mobPos + Vector3.up * 0.6f, new Vector3(2.2f, 2.0f, 2.2f));
                if (_platStepA3 != null && _platStepA3.TryGetComponent<Collider>(out var a3Col))
                    focusBounds.Encapsulate(a3Col.bounds);
                if (_player != null && Vector3.Distance(_player.transform.position, mobPos) <= 10.5f)
                    focusBounds.Encapsulate(GetPlayerWorldBounds());

                if (TryGetWorldBoundsInSpotlightCoords(focusBounds, 34f, 28f, 120f, 92f, 340f, 240f, out Vector4 mobHole))
                {
                    h3 = mobHole;
                    hp3 = new Vector4(36f, 1f, 20f, 0f);
                }
                break;
            }

            case E_Stage1TutorialStep.PlaceCard1Conveyor:
            case E_Stage1TutorialStep.PlaceCard2Jump:
            case E_Stage1TutorialStep.PlaceCard3SuperBounce:
            {
                targetAlpha = 1f;
                dimOpacity = 0.88f;
                E_CardEffect? effect = GetExpectedEffectForCurrentStep();
                int slotIdx = GetSlotIndexForStep(effect);
                bool isDragging = _cardHud != null && _cardHud.IsDraggingCard;

                // 드래그 전에는 카드 홈 좌표에만 스포트라이트를 고정하고, 드래그 중에는 카드 구멍을 닫아 발판 강조가 위로 밀리지 않게 한다
                if (!isDragging && TryGetSlotHomeSpotlightHole(slotIdx, 10f, 10f, out Vector4 cardHole))
                {
                    h1 = cardHole;
                    hp1 = new Vector4(16f, 1f, 10f, 0f);
                }

                PuzzleInteractableObject plat = GetExpectedPlatformForCurrentStep();
                if (plat != null)
                {
                    var col = plat.GetComponent<Collider>();
                    Bounds b = col != null ? col.bounds : new Bounds(plat.transform.position, new Vector3(2.8f, 1.4f, 2.8f));
                    b.Encapsulate(GetPlayerWorldBounds());
                    if (TryGetWorldBoundsInSpotlightCoords(b, 32f, 28f, 115f, 88f, 210f, 160f, out Vector4 targetHole))
                    {
                        h2 = targetHole;
                        hp2 = new Vector4(32f, 1f, 16f, 0f);
                    }
                }

                // 다음 건너편 목적지 발판도 3번째 구멍으로 밝혀 이동 방향을 직관적으로 인지시킨다
                PuzzleInteractableObject destPlat = _step == E_Stage1TutorialStep.PlaceCard1Conveyor
                    ? _platTurn
                    : (_step == E_Stage1TutorialStep.PlaceCard2Jump ? _platHighWall : _platA4);
                if (destPlat != null)
                {
                    var dCol = destPlat.GetComponent<Collider>();
                    Bounds db = dCol != null ? dCol.bounds : new Bounds(destPlat.transform.position, new Vector3(2.8f, 1.2f, 2.8f));
                    if (TryGetWorldBoundsInSpotlightCoords(db, 20f, 18f, 75f, 52f, 145f, 100f, out Vector4 destHole))
                    {
                        h3 = destHole;
                        hp3 = new Vector4(28f, 1f, 16f, 0f);
                    }
                }
                break;
            }

            default:
                targetAlpha = 0f;
                raycastBlock = false;
                break;
        }
    }

    private Bounds GetPlayerWorldBounds()
    {
        var col = _player != null ? _player.GetComponent<Collider>() : null;
        if (col != null) return col.bounds;
        Vector3 pos = _player != null ? _player.transform.position + Vector3.up * 0.8f : Vector3.zero;
        return new Bounds(pos, new Vector3(1.4f, 1.8f, 1.4f));
    }

    private bool TryGetSlotHomeSpotlightHole(int slotIdx, float padX, float padY, out Vector4 rectCenterHalf)
    {
        rectCenterHalf = Vector4.zero;
        if (_cardHud == null || _spotlightDimRect == null || slotIdx < 0)
            return false;

        if (!_cardHud.TryGetSlotHomeRectInfo(slotIdx, out Vector2 centerScreenPos, out Vector2 slotSize, out float rotZ))
            return false;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_spotlightDimRect, centerScreenPos, null, out Vector2 lp))
            return false;

        Vector2 p = lp - _spotlightDimRect.rect.min;
        float rad = Mathf.Abs(rotZ) * Mathf.Deg2Rad;
        float cos = Mathf.Abs(Mathf.Cos(rad));
        float sin = Mathf.Abs(Mathf.Sin(rad));
        float halfW = (slotSize.x * cos + slotSize.y * sin) * 0.5f + padX;
        float halfH = (slotSize.x * sin + slotSize.y * cos) * 0.5f + padY;
        rectCenterHalf = new Vector4(p.x, p.y, Mathf.Max(4f, halfW), Mathf.Max(4f, halfH));
        return true;
    }

    private bool TryGetUiRectInSpotlightCoords(RectTransform target, float padX, float padY, out Vector4 rectCenterHalf)
    {
        rectCenterHalf = Vector4.zero;
        if (target == null || !target.gameObject.activeInHierarchy || _spotlightDimRect == null)
            return false;

        Canvas srcCanvas = target.GetComponentInParent<Canvas>();
        Camera srcCam = (srcCanvas != null && srcCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? srcCanvas.worldCamera
            : null;

        target.GetWorldCorners(RectCornersBuffer);
        Vector2 rectMin = _spotlightDimRect.rect.min;
        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;

        for (int i = 0; i < 4; i++)
        {
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(srcCam, RectCornersBuffer[i]);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_spotlightDimRect, sp, null, out Vector2 lp))
                return false;
            Vector2 p = lp - rectMin;
            if (p.x < minX) minX = p.x;
            if (p.y < minY) minY = p.y;
            if (p.x > maxX) maxX = p.x;
            if (p.y > maxY) maxY = p.y;
        }

        float cx = (minX + maxX) * 0.5f;
        float cy = (minY + maxY) * 0.5f;
        float hw = Mathf.Max(4f, (maxX - minX) * 0.5f + padX);
        float hh = Mathf.Max(4f, (maxY - minY) * 0.5f + padY);
        rectCenterHalf = new Vector4(cx, cy, hw, hh);
        return true;
    }

    private bool TryGetWorldBoundsInSpotlightCoords(
        Bounds worldBounds,
        float padX,
        float padY,
        float minHalfW,
        float minHalfH,
        float maxHalfW,
        float maxHalfH,
        out Vector4 rectCenterHalf)
    {
        rectCenterHalf = Vector4.zero;
        if (_spotlightDimRect == null) return false;
        ResolveWorldCamera();
        if (_worldCamera == null) return false;

        Vector3 bMin = worldBounds.min;
        Vector3 bMax = worldBounds.max;
        Vector2 rectMin = _spotlightDimRect.rect.min;

        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;
        int validCount = 0;

        for (int ix = 0; ix < 2; ix++)
        {
            float wx = ix == 0 ? bMin.x : bMax.x;
            for (int iy = 0; iy < 2; iy++)
            {
                float wy = iy == 0 ? bMin.y : bMax.y;
                for (int iz = 0; iz < 2; iz++)
                {
                    float wz = iz == 0 ? bMin.z : bMax.z;
                    Vector3 sp = _worldCamera.WorldToScreenPoint(new Vector3(wx, wy, wz));
                    if (sp.z < 0.05f) continue;
                    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_spotlightDimRect, new Vector2(sp.x, sp.y), null, out Vector2 lp))
                        continue;

                    Vector2 p = lp - rectMin;
                    if (p.x < minX) minX = p.x;
                    if (p.y < minY) minY = p.y;
                    if (p.x > maxX) maxX = p.x;
                    if (p.y > maxY) maxY = p.y;
                    validCount++;
                }
            }
        }

        if (validCount == 0) return false;

        Vector2 size = _spotlightDimRect.rect.size;
        float cx = Mathf.Clamp((minX + maxX) * 0.5f, 40f, Mathf.Max(40f, size.x - 40f));
        float cy = Mathf.Clamp((minY + maxY) * 0.5f, 40f, Mathf.Max(40f, size.y - 40f));
        float hw = Mathf.Clamp((maxX - minX) * 0.5f + padX, minHalfW, maxHalfW);
        float hh = Mathf.Clamp((maxY - minY) * 0.5f + padY, minHalfH, maxHalfH);
        rectCenterHalf = new Vector4(cx, cy, hw, hh);
        return true;
    }

    private void PushSpotlightParams()
    {
        if (_spotlightDimMaterial == null || _spotlightDimRect == null) return;
        Vector2 size = _spotlightDimRect.rect.size;
        _spotlightDimMaterial.SetColor(ShaderPropDimColor, new Color(0f, 0f, 0f, _spotlightDimOpacity));
        _spotlightDimMaterial.SetFloat(ShaderPropOverallAlpha, _spotlightAlpha);
        _spotlightDimMaterial.SetVector(ShaderPropRectSize, new Vector4(size.x, size.y, 0f, 0f));
        _spotlightDimMaterial.SetVector(ShaderPropHole1, _hole1Curr);
        _spotlightDimMaterial.SetVector(ShaderPropHole1Params, _hole1ParamsCurr);
        _spotlightDimMaterial.SetVector(ShaderPropHole2, _hole2Curr);
        _spotlightDimMaterial.SetVector(ShaderPropHole2Params, _hole2ParamsCurr);
        _spotlightDimMaterial.SetVector(ShaderPropHole3, _hole3Curr);
        _spotlightDimMaterial.SetVector(ShaderPropHole3Params, _hole3ParamsCurr);
    }

    private void DisplayBlockedToast(string message)
    {
        if (_toastRect == null || _toastText == null) return;
        _toastText.text = $"<b><color=#FCA5A5>안내</color></b>  <color=#FFF4EC>{message}</color>";
        _toastRect.gameObject.SetActive(true);
        _toastHideTime = Time.unscaledTime + 2.1f;

        if (_toastGroup != null)
        {
            _toastGroup.DOKill();
            _toastGroup.alpha = 1f;
        }
        PulseRect(_toastRect);
    }

    private void UpdateToastTimer()
    {
        if (_toastRect == null || !_toastRect.gameObject.activeSelf) return;
        if (Time.unscaledTime >= _toastHideTime)
        {
            if (_toastGroup != null)
            {
                _toastGroup.DOKill();
                _toastGroup.DOFade(0f, 0.20f).SetUpdate(true)
                    .OnComplete(() => { if (_toastRect != null) _toastRect.gameObject.SetActive(false); });
                _toastHideTime = float.MaxValue;
            }
            else
            {
                _toastRect.gameObject.SetActive(false);
            }
        }
    }

    private void UpdateOverlayVisuals()
    {
        float t = Time.unscaledTime;

        switch (_step)
        {
            case E_Stage1TutorialStep.MoveToEdge:
            {
                RectTransform joyRect = _joyStick != null ? _joyStick.GetComponent<RectTransform>() : null;
                if (joyRect != null && TryRectCenterToOverlayLocal(joyRect, out Vector2 joyCenter, out Vector2 joySize))
                {
                    if (_controlHaloRect != null)
                    {
                        _controlHaloRect.gameObject.SetActive(true);
                        _controlHaloRect.anchoredPosition = joyCenter;
                        float pulse = 1.0f + Mathf.Sin(t * 4.5f) * 0.025f;
                        float ringSize = (Mathf.Max(joySize.x, joySize.y) + 16f) * pulse;
                        _controlHaloRect.sizeDelta = new Vector2(ringSize, ringSize);
                        _controlHaloRect.localRotation = Quaternion.identity;
                    }

                    if (_controlArrowRect != null)
                    {
                        _controlArrowRect.gameObject.SetActive(true);
                        float bounce = Mathf.Sin(t * 6.0f) * 8f;
                        _controlArrowRect.anchoredPosition = joyCenter + new Vector2(joySize.x * 0.5f + 48f + bounce, 4f);
                        _controlArrowRect.localRotation = Quaternion.Euler(0f, 0f, 180f); // 왼쪽 조이스틱을 가리킴
                    }
                }

                Vector3 edgeWorldPos = ResolveStartEdgeWorldPos() + Vector3.up * 0.45f;
                if (TryWorldPointToOverlayLocal(edgeWorldPos, out Vector2 edgeLocal))
                {
                    UpdatePointerAndBadgeAtLocalPos(edgeLocal, "여기까지 이동", new Vector2(168f, 36f), t);
                }
                else
                {
                    if (_dragArrowHeadRect != null) _dragArrowHeadRect.gameObject.SetActive(false);
                    if (_targetBadgeRect != null) _targetBadgeRect.gameObject.SetActive(false);
                }
                break;
            }

            case E_Stage1TutorialStep.JumpToFirstPlatform:
            {
                if (_isJumpPromptPaused)
                {
                    UpdateJumpButtonHighlight(t);
                    UpdatePlatformPointerOnly(_platCard1, "여기로 점프!", new Vector2(168f, 36f), t);
                }
                else
                {
                    if (_controlHaloRect != null) _controlHaloRect.gameObject.SetActive(false);
                    if (_controlArrowRect != null) _controlArrowRect.gameObject.SetActive(false);
                    if (_dragArrowHeadRect != null) _dragArrowHeadRect.gameObject.SetActive(false);
                    if (_targetBadgeRect != null) _targetBadgeRect.gameObject.SetActive(false);
                }
                break;
            }

            case E_Stage1TutorialStep.StompMonster:
            {
                UpdateJumpButtonHighlight(t);

                Vector3 mobHeadPos = _stage1Mob != null
                    ? _stage1Mob.transform.position + Vector3.up * 1.35f
                    : (_platStepA3 != null ? _platStepA3.transform.position + Vector3.up * 1.8f : new Vector3(17.5f, 10.3f, 48.35f));
                if (TryWorldPointToOverlayLocal(mobHeadPos, out Vector2 mobLocal))
                {
                    bool isPastMob = _player != null && _stage1Mob != null &&
                                     (_player.transform.position.z > _stage1Mob.transform.position.z + 2.2f ||
                                      IsPlayerOnPlatformXZ(_platCard3, 0.05f));
                    string label = isPastMob ? "뒤로 돌아가 머리 위를 밟아 처치!" : "점프해서 머리 위를 밟아 처치!";
                    float width = isPastMob ? 286f : 264f;
                    UpdatePointerAndBadgeAtLocalPos(mobLocal, label, new Vector2(width, 38f), t);
                }
                else
                {
                    if (_dragArrowHeadRect != null) _dragArrowHeadRect.gameObject.SetActive(false);
                    if (_targetBadgeRect != null) _targetBadgeRect.gameObject.SetActive(false);
                }
                break;
            }

            case E_Stage1TutorialStep.TransitToPlat3:
            {
                bool goToTurn = !_hasReachedTurnInTransit1 && _platTurn != null;
                PuzzleInteractableObject targetPlat = goToTurn ? _platTurn : _platCard2;
                string badgeLabel = goToTurn ? "가속 도약 착지 지점" : "2번째 카드 발판";
                UpdatePlatformPointerOnly(targetPlat, badgeLabel, new Vector2(188f, 36f), t);
                break;
            }

            case E_Stage1TutorialStep.TransitToA3b:
            {
                ResolveTransitA3bPointer(out PuzzleInteractableObject targetPlat, out string badgeLabel);
                float heightOffset = targetPlat == _platHub ? 0.45f : 0.45f;
                UpdatePlatformPointerOnly(targetPlat, badgeLabel, new Vector2(188f, 36f), t, heightOffset);
                break;
            }

            case E_Stage1TutorialStep.PlaceCard1Conveyor:
            case E_Stage1TutorialStep.PlaceCard2Jump:
            case E_Stage1TutorialStep.PlaceCard3SuperBounce:
            {
                UpdateCardPlacementGuideArrows(t);
                break;
            }
        }
    }

    private void UpdateJumpButtonHighlight(float unscaledTime)
    {
        RectTransform jumpRect = _jumpButton != null && _jumpButton.gameObject.activeInHierarchy
            ? _jumpButton.GetComponent<RectTransform>()
            : null;
        if (jumpRect == null || !TryRectCenterToOverlayLocal(jumpRect, out Vector2 jumpCenter, out Vector2 jumpSize))
        {
            if (_controlHaloRect != null) _controlHaloRect.gameObject.SetActive(false);
            if (_controlArrowRect != null) _controlArrowRect.gameObject.SetActive(false);
            return;
        }

        if (_controlHaloRect != null)
        {
            _controlHaloRect.gameObject.SetActive(true);
            _controlHaloRect.anchoredPosition = jumpCenter;
            float pulse = 1.0f + Mathf.Sin(unscaledTime * 4.8f) * 0.025f;
            float ringSize = (Mathf.Max(jumpSize.x, jumpSize.y) + 14f) * pulse;
            _controlHaloRect.sizeDelta = new Vector2(ringSize, ringSize);
            _controlHaloRect.localRotation = Quaternion.identity;
        }

        if (_controlArrowRect != null)
        {
            _controlArrowRect.gameObject.SetActive(true);
            float bounce = Mathf.Sin(unscaledTime * 6.5f) * 8f;
            _controlArrowRect.anchoredPosition = jumpCenter + new Vector2(-jumpSize.x * 0.5f - 48f - bounce, 4f);
            _controlArrowRect.localRotation = Quaternion.identity; // 오른쪽 점프 버튼을 가리킴
        }
    }

    private void UpdatePlatformPointerOnly(PuzzleInteractableObject plat, string label, Vector2 badgeSize, float unscaledTime, float worldHeightOffset = 0.45f)
    {
        if (plat == null || !TryWorldPlatformTopToOverlayLocal(plat, out Vector2 platTop, worldHeightOffset))
        {
            if (_dragArrowHeadRect != null) _dragArrowHeadRect.gameObject.SetActive(false);
            if (_targetBadgeRect != null) _targetBadgeRect.gameObject.SetActive(false);
            return;
        }

        UpdatePointerAndBadgeAtLocalPos(platTop, label, badgeSize, unscaledTime);
    }

    private void UpdatePointerAndBadgeAtLocalPos(Vector2 screenLocal, string label, Vector2 badgeSize, float unscaledTime)
    {
        float bob = Mathf.Sin(unscaledTime * 5.2f) * 5f;
        if (_dragArrowHeadRect != null)
        {
            _dragArrowHeadRect.gameObject.SetActive(true);
            _dragArrowHeadRect.anchoredPosition = screenLocal + new Vector2(0f, 22f + bob);
            _dragArrowHeadRect.localRotation = Quaternion.Euler(0f, 0f, -90f);
        }

        if (_targetBadgeRect != null && _targetBadgeText != null)
        {
            _targetBadgeRect.gameObject.SetActive(true);
            _targetBadgeRect.sizeDelta = badgeSize + new Vector2(20f, 0f);
            _targetBadgeRect.anchoredPosition = screenLocal + new Vector2(0f, 66f + bob);
            SetTargetBadgeIcon(_sprPointerArrow, -90f);
            _targetBadgeText.text = $"<b><color=#F8EBC7>{label}</color></b>";
        }
    }

    private void SetTargetBadgeIcon(Sprite iconSprite, float rotationZ)
    {
        if (_targetBadgeIconImg != null)
        {
            bool hasIcon = iconSprite != null;
            _targetBadgeIconImg.gameObject.SetActive(hasIcon);
            if (hasIcon)
            {
                _targetBadgeIconImg.sprite = iconSprite;
                _targetBadgeIconImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotationZ);
            }
            if (_targetBadgeTextRect != null)
            {
                _targetBadgeTextRect.offsetMin = new Vector2(hasIcon ? 42f : 16f, 4f);
                _targetBadgeTextRect.offsetMax = new Vector2(-14f, -4f);
            }
        }
    }

    private void UpdateCardPlacementGuideArrows(float unscaledTime)
    {
        E_CardEffect? effect = GetExpectedEffectForCurrentStep();
        PuzzleInteractableObject plat = GetExpectedPlatformForCurrentStep();
        int slotIdx = GetSlotIndexForStep(effect);
        bool isDragging = _cardHud != null && _cardHud.IsDraggingCard;
        bool hasHoverTarget = isDragging && CardDragDropSlot.CurrentHoveredTarget != null;

        if (!TryWorldPlatformTopToOverlayLocal(plat, out Vector2 endPoint, worldHeightOffset: 2.25f))
        {
            SetCardGuideActive(false);
            if (_targetBadgeRect != null) _targetBadgeRect.gameObject.SetActive(false);
            return;
        }

        if (_targetBadgeRect != null)
        {
            _targetBadgeRect.gameObject.SetActive(!hasHoverTarget);
            if (!hasHoverTarget)
            {
                _targetBadgeRect.sizeDelta = new Vector2(320f, 42f);
                _targetBadgeRect.anchoredPosition = endPoint + new Vector2(0f, 48f + Mathf.Sin(unscaledTime * 4.5f) * 4f);
                CardData slotCard = _cardHud != null ? _cardHud.GetCardData(slotIdx) : null;
                Sprite cardIcon = slotCard != null && slotCard.icon != null ? slotCard.icon : _sprPointerArrow;
                SetTargetBadgeIcon(cardIcon, cardIcon == _sprPointerArrow ? -90f : 0f);
            }
        }

        // 드래그 중에는 카드 강조 테두리와 궤적 화살표를 숨겨 스포트라이트/목표 발판이 흔들리지 않게 함
        if (isDragging)
        {
            SetCardGuideActive(false);
            return;
        }

        if (_cardHud == null || slotIdx < 0
            || !_cardHud.TryGetSlotHomeRectInfo(slotIdx, out Vector2 centerScreenPos, out Vector2 slotSize, out float homeRotZ)
            || !RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlayRootRect, centerScreenPos, null, out Vector2 startLocal))
        {
            SetCardGuideActive(false);
            return;
        }

        Vector2 cardUp = Quaternion.Euler(0f, 0f, homeRotZ) * Vector3.up;
        Vector2 startPoint = startLocal + cardUp * (slotSize.y * 0.44f);
        Vector2 trailEnd = endPoint + new Vector2(0f, 18f);

        // 카드 홈 위치 상단 → 발판 머리 위 골드 궤적 도트
        Vector2 midControl = (startPoint + trailEnd) * 0.5f + new Vector2(0f, 80f);
        float flowOffset = (unscaledTime * 0.78f) % 1f;

        for (int i = 0; i < _dragDots.Count; i++)
        {
            float baseT = (i / (float)_dragDots.Count + flowOffset) % 1f;
            Vector2 pos = EvaluateQuadBezier(startPoint, midControl, trailEnd, baseT);
            var dotRect = _dragDots[i];
            dotRect.gameObject.SetActive(true);
            dotRect.anchoredPosition = pos;
            float arcSin = Mathf.Sin(baseT * Mathf.PI);
            float scale = Mathf.Lerp(0.8f, 1.15f, arcSin);
            dotRect.localScale = new Vector3(scale, scale, 1f);
            if (i < _dragDotImages.Count && _dragDotImages[i] != null)
                _dragDotImages[i].color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.55f + arcSin * 0.45f));
        }

        if (_dragArrowHeadRect != null)
        {
            _dragArrowHeadRect.gameObject.SetActive(true);
            float headBounce = Mathf.Sin(unscaledTime * 6.5f) * 5f;
            _dragArrowHeadRect.anchoredPosition = endPoint + new Vector2(0f, 6f + headBounce);
            _dragArrowHeadRect.localRotation = Quaternion.Euler(0f, 0f, -90f);
        }
    }

    private static Vector2 EvaluateQuadBezier(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        float u = 1f - t;
        return u * u * p0 + 2f * u * t * p1 + t * t * p2;
    }

    private bool TryRectCenterToOverlayLocal(RectTransform sourceRect, out Vector2 localPos, out Vector2 localSize)
    {
        localPos = Vector2.zero;
        localSize = sourceRect != null ? sourceRect.rect.size : Vector2.zero;
        if (sourceRect == null || _overlayRootRect == null) return false;

        Vector3 worldCenter = sourceRect.TransformPoint(sourceRect.rect.center);
        Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(_hudUiCamera, worldCenter);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlayRootRect, screenPt, null, out localPos);
    }

    private bool TryWorldPlatformTopToOverlayLocal(PuzzleInteractableObject plat, out Vector2 localPos, float worldHeightOffset = 0.45f)
    {
        localPos = Vector2.zero;
        if (plat == null || _overlayRootRect == null) return false;

        var col = plat.GetComponent<Collider>();
        Vector3 worldTop = col != null
            ? new Vector3(col.bounds.center.x, col.bounds.max.y + worldHeightOffset, col.bounds.center.z)
            : plat.transform.position + Vector3.up * worldHeightOffset;

        return TryWorldPointToOverlayLocal(worldTop, out localPos);
    }

    private bool TryWorldPointToOverlayLocal(Vector3 worldPos, out Vector2 localPos)
    {
        localPos = Vector2.zero;
        if (_overlayRootRect == null) return false;

        ResolveWorldCamera();
        if (_worldCamera == null) return false;

        Vector3 vp = _worldCamera.WorldToViewportPoint(worldPos);
        if (vp.z < 0.05f)
        {
            vp.x = 1f - vp.x;
            vp.y = 0.12f;
        }
        vp.x = Mathf.Clamp(vp.x, 0.08f, 0.92f);
        vp.y = Mathf.Clamp(vp.y, 0.22f, 0.80f);

        // 상단 토마스 대사창(중앙 X: 0.28~0.72, 상단 Y: 0.70 이상)과 배지(+66px)가 겹치지 않도록 대사창 아래로 보정
        if (vp.y > 0.64f && vp.x > 0.26f && vp.x < 0.74f)
        {
            vp.y = 0.64f;
        }

        Vector2 screenPt = new Vector2(vp.x * Screen.width, vp.y * Screen.height);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlayRootRect, screenPt, null, out localPos);
    }

    private void ResolveTransitA3bPointer(out PuzzleInteractableObject targetPlat, out string label)
    {
        float pz = _player != null ? _player.transform.position.z : 0f;
        float py = _player != null ? _player.GetFootPosition().y : 0f;

        if (py < 6.0f && _platHighWall != null)
        {
            targetPlat = _platHighWall;
            label = "탄성 도약 착지 지점";
            return;
        }
        if (pz < 29.0f && _platHub != null)
        {
            targetPlat = _platHub;
            label = "체크포인트로 이동";
            return;
        }
        if (pz < 35.0f && _platStepA1 != null)
        {
            targetPlat = _platStepA1;
            label = "위쪽 발판으로 이동";
            return;
        }
        if (pz < 40.5f && _platStepA2 != null)
        {
            targetPlat = _platStepA2;
            label = "위쪽 발판으로 이동";
            return;
        }
        if (pz < 46.5f && _platStepA3 != null)
        {
            targetPlat = _platStepA3;
            label = "위쪽 발판으로 이동";
            return;
        }

        targetPlat = _platCard3;
        label = "마지막 카드 발판";
    }

    private void SetCardGuideActive(bool active)
    {
        if (!active) SetDragTrailActive(false);
    }

    private void SetDragTrailActive(bool active)
    {
        for (int i = 0; i < _dragDots.Count; i++)
        {
            if (_dragDots[i] != null) _dragDots[i].gameObject.SetActive(active);
        }
        if (_dragArrowHeadRect != null) _dragArrowHeadRect.gameObject.SetActive(active);
    }

    private void HideStepVisualsBeforeSwitch()
    {
        if (_controlArrowRect != null) _controlArrowRect.gameObject.SetActive(false);
        if (_controlHaloRect != null) _controlHaloRect.gameObject.SetActive(false);
        if (_targetBadgeRect != null) _targetBadgeRect.gameObject.SetActive(false);
        SetCardGuideActive(false);
    }

    private void HideAllVisualsImmediate()
    {
        HideStepVisualsBeforeSwitch();

        _spotlightAlpha = 0f;
        _spotlightTargetAlpha = 0f;
        _snapSpotlightNextFrame = true;
        if (_spotlightDimImg != null)
        {
            _spotlightDimImg.enabled = false;
            _spotlightDimImg.raycastTarget = false;
        }

        if (_toastRect != null)
        {
            if (_toastGroup != null) _toastGroup.DOKill();
            _toastRect.DOKill();
            _toastRect.gameObject.SetActive(false);
        }
        if (_skipButton != null)
            _skipButton.gameObject.SetActive(false);
        if (_overlayCanvas != null)
            _overlayCanvas.enabled = false;
    }

    private void KillAllUiTweens()
    {
        if (_toastGroup != null) _toastGroup.DOKill();
        if (_toastRect != null) _toastRect.DOKill();
        if (_controlArrowRect != null) _controlArrowRect.DOKill();
    }

    private static void PulseRect(RectTransform rect)
    {
        if (rect == null || !rect.gameObject.activeInHierarchy) return;
        rect.DOKill(complete: true);
        rect.localScale = Vector3.one;
        rect.DOPunchScale(new Vector3(0.06f, 0.06f, 0f), 0.22f, 5, 0.5f).SetUpdate(true);
    }

    private void EnsureKoreanFont()
    {
        if (_koreanFont == null || _koreanFont.name.Contains("Maplestory"))
        {
            _koreanFont = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (_koreanFont == null)
                _koreanFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        }
    }

    private static Sprite LoadTutSprite(string spriteName)
    {
        return Resources.Load<Sprite>($"UI/Tutorial/{spriteName}");
    }

    private void LoadTutorialAssets()
    {
        _sprSkipBtnBg = LoadTutSprite("Tut_SkipBtn_Bg");
        _sprToastWarning = LoadTutSprite("Tut_Toast_Warning");
        _sprPointerArrow = LoadTutSprite("Tut_PointerArrow");
        _sprDragDot = LoadTutSprite("Tut_DragDot");
        _sprFocusRingRound = LoadTutSprite("Tut_FocusRing_Round");
        _sprTargetBadgeBg = LoadTutSprite("Tut_TargetBadge_Bg");
        _sprIconWarning = LoadTutSprite("Tut_Icon_Warning");

        if (_spotlightDimMaterial == null)
        {
            var templateMat = Resources.Load<Material>("Materials/M_UI_TutorialSpotlightDim");
            if (templateMat != null)
            {
                _spotlightDimMaterial = new Material(templateMat);
            }
            else
            {
                Shader fallbackShader = Shader.Find("TraitFall/UI/TutorialSpotlightDim");
                if (fallbackShader != null)
                    _spotlightDimMaterial = new Material(fallbackShader);
            }
        }
    }

    private void BuildOverlayUIIfNeeded()
    {
        if (_isUiBuilt) return;
        _isUiBuilt = true;

        EnsureKoreanFont();
        LoadTutorialAssets();

        _overlayCanvas = GetComponent<Canvas>();
        if (_overlayCanvas == null) _overlayCanvas = gameObject.AddComponent<Canvas>();
        _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _overlayCanvas.sortingOrder = 55;

        var scaler = GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        if (GetComponent<GraphicRaycaster>() == null)
            gameObject.AddComponent<GraphicRaycaster>();

        _overlayRootRect = GetComponent<RectTransform>();

        BuildSpotlightDim();
        BuildControlGuideWidgets();
        BuildDragGuideWidgets();
        BuildBlockedToast();
        BuildSkipButton();
    }

    private void BuildSpotlightDim()
    {
        var dimObj = new GameObject("TutorialSpotlightDim", typeof(RectTransform), typeof(RawImage), typeof(HRenewFullScreenRect));
        dimObj.transform.SetParent(transform, false);
        dimObj.transform.SetAsFirstSibling();

        _spotlightDimRect = dimObj.GetComponent<RectTransform>();
        _spotlightDimRect.anchorMin = Vector2.zero;
        _spotlightDimRect.anchorMax = Vector2.one;
        _spotlightDimRect.offsetMin = Vector2.zero;
        _spotlightDimRect.offsetMax = Vector2.zero;

        _spotlightDimImg = dimObj.GetComponent<RawImage>();
        _spotlightDimImg.texture = null;
        _spotlightDimImg.uvRect = new Rect(0f, 0f, 1f, 1f);
        _spotlightDimImg.color = Color.white;
        if (_spotlightDimMaterial != null)
            _spotlightDimImg.material = _spotlightDimMaterial;
        _spotlightDimImg.raycastTarget = false;
        _spotlightDimImg.enabled = false;
    }

    private void BuildBlockedToast()
    {
        var obj = new GameObject("BlockedToast", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        obj.transform.SetParent(transform, false);
        _toastRect = obj.GetComponent<RectTransform>();
        _toastRect.anchorMin = new Vector2(0.5f, 1f);
        _toastRect.anchorMax = new Vector2(0.5f, 1f);
        _toastRect.pivot = new Vector2(0.5f, 1f);
        // PF_R_GuideDialogue 바로 아래 여백 배치
        _toastRect.anchoredPosition = new Vector2(0f, -250f);
        _toastRect.sizeDelta = new Vector2(580f, 50f);

        _toastGroup = obj.GetComponent<CanvasGroup>();
        _toastGroup.blocksRaycasts = false;

        var bg = obj.GetComponent<Image>();
        if (_sprToastWarning != null)
        {
            bg.sprite = _sprToastWarning;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 2.0f;
            bg.color = Color.white;
        }
        else
        {
            bg.color = new Color(0.16f, 0.05f, 0.07f, 0.94f);
        }
        bg.raycastTarget = false;

        var iconObj = new GameObject("WarnIcon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(obj.transform, false);
        var ir = iconObj.GetComponent<RectTransform>();
        ir.anchorMin = new Vector2(0f, 0.5f);
        ir.anchorMax = new Vector2(0f, 0.5f);
        ir.pivot = new Vector2(0f, 0.5f);
        ir.anchoredPosition = new Vector2(22f, 0f);
        ir.sizeDelta = new Vector2(24f, 24f);
        var iconImg = iconObj.GetComponent<Image>();
        iconImg.sprite = _sprIconWarning;
        iconImg.preserveAspect = true;
        iconImg.color = Color.white;
        iconImg.raycastTarget = false;
        iconObj.SetActive(_sprIconWarning != null);

        var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(obj.transform, false);
        var tr = txtObj.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(_sprIconWarning != null ? 54f : 22f, 5f);
        tr.offsetMax = new Vector2(-22f, -5f);

        _toastText = txtObj.GetComponent<TextMeshProUGUI>();
        _toastText.text = string.Empty;
        _toastText.alignment = TextAlignmentOptions.Center;
        _toastText.enableAutoSizing = true;
        _toastText.fontSizeMin = 13.5f;
        _toastText.fontSizeMax = 17.5f;
        _toastText.raycastTarget = false;
        if (_koreanFont != null) _toastText.font = _koreanFont;

        obj.SetActive(false);
    }

    private void BuildSkipButton()
    {
        var obj = new GameObject("Btn_SkipTutorial", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        obj.transform.SetParent(transform, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        // PF_R_StageHUD Btn_Pause(-24,-20, 84x84) 바로 아래 오른쪽 정렬 여백 배치
        rect.anchoredPosition = new Vector2(-24f, -120f);
        rect.sizeDelta = new Vector2(228f, 52f);

        var bg = obj.GetComponent<Image>();
        if (_sprSkipBtnBg != null)
        {
            bg.sprite = _sprSkipBtnBg;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 2.0f;
            bg.color = Color.white;
        }
        else
        {
            HDungeonUITheme.StyleButton(bg, HDungeonUITheme.ButtonStyle.Secondary, 1.4f);
        }

        _skipButton = obj.GetComponent<Button>();
        _skipButton.transition = Selectable.Transition.None;
        var nav = _skipButton.navigation;
        nav.mode = Navigation.Mode.None;
        _skipButton.navigation = nav;
        _skipButton.onClick.AddListener(SkipTutorial);

        var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(obj.transform, false);
        var tr = txtObj.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(12f, 4f);
        tr.offsetMax = new Vector2(-12f, -4f);

        var tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.text = "<b><color=#F6E7C1>튜토리얼 건너뛰기 ></color></b>";
        tmp.fontSize = 18f;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 14f;
        tmp.fontSizeMax = 19f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        if (_koreanFont != null) tmp.font = _koreanFont;
    }

    private void BuildControlGuideWidgets()
    {
        var haloObj = new GameObject("ControlHalo", typeof(RectTransform), typeof(Image));
        haloObj.transform.SetParent(transform, false);
        _controlHaloRect = haloObj.GetComponent<RectTransform>();
        _controlHaloImg = haloObj.GetComponent<Image>();
        _controlHaloImg.sprite = _sprFocusRingRound;
        _controlHaloImg.type = Image.Type.Simple;
        _controlHaloImg.preserveAspect = true;
        _controlHaloImg.color = Color.white;
        _controlHaloImg.raycastTarget = false;

        var arrowObj = new GameObject("ControlArrow", typeof(RectTransform), typeof(Image));
        arrowObj.transform.SetParent(transform, false);
        _controlArrowRect = arrowObj.GetComponent<RectTransform>();
        _controlArrowRect.sizeDelta = new Vector2(56f, 56f);
        _controlArrowImg = arrowObj.GetComponent<Image>();
        _controlArrowImg.sprite = _sprPointerArrow;
        _controlArrowImg.preserveAspect = true;
        _controlArrowImg.color = Color.white;
        _controlArrowImg.raycastTarget = false;
    }

    private void BuildDragGuideWidgets()
    {
        _dragDots.Clear();
        _dragDotImages.Clear();
        for (int i = 0; i < DragDotCount; i++)
        {
            var dotObj = new GameObject($"DragGuideDot_{i}", typeof(RectTransform), typeof(Image));
            dotObj.transform.SetParent(transform, false);
            var dRect = dotObj.GetComponent<RectTransform>();
            dRect.sizeDelta = new Vector2(18f, 18f);
            var dImg = dotObj.GetComponent<Image>();
            dImg.sprite = _sprDragDot;
            dImg.preserveAspect = true;
            dImg.color = Color.white;
            dImg.raycastTarget = false;
            _dragDots.Add(dRect);
            _dragDotImages.Add(dImg);
        }

        var headObj = new GameObject("DragGuideHead", typeof(RectTransform), typeof(Image));
        headObj.transform.SetParent(transform, false);
        _dragArrowHeadRect = headObj.GetComponent<RectTransform>();
        _dragArrowHeadRect.sizeDelta = new Vector2(46f, 46f);
        var headImg = headObj.GetComponent<Image>();
        headImg.sprite = _sprPointerArrow;
        headImg.preserveAspect = true;
        headImg.color = Color.white;
        headImg.raycastTarget = false;

        var badgeObj = new GameObject("TargetPlaceBadge", typeof(RectTransform), typeof(Image));
        badgeObj.transform.SetParent(transform, false);
        _targetBadgeRect = badgeObj.GetComponent<RectTransform>();
        _targetBadgeRect.sizeDelta = new Vector2(320f, 42f);
        var bImg = badgeObj.GetComponent<Image>();
        if (_sprTargetBadgeBg != null)
        {
            bImg.sprite = _sprTargetBadgeBg;
            bImg.type = Image.Type.Sliced;
            bImg.pixelsPerUnitMultiplier = 2.0f;
            bImg.color = Color.white;
        }
        else
        {
            bImg.color = new Color(0.07f, 0.05f, 0.11f, 0.94f);
        }
        bImg.raycastTarget = false;

        var bIconObj = new GameObject("BadgeIcon", typeof(RectTransform), typeof(Image));
        bIconObj.transform.SetParent(badgeObj.transform, false);
        var bir = bIconObj.GetComponent<RectTransform>();
        bir.anchorMin = new Vector2(0f, 0.5f);
        bir.anchorMax = new Vector2(0f, 0.5f);
        bir.pivot = new Vector2(0f, 0.5f);
        bir.anchoredPosition = new Vector2(14f, 0f);
        bir.sizeDelta = new Vector2(24f, 24f);
        _targetBadgeIconImg = bIconObj.GetComponent<Image>();
        _targetBadgeIconImg.preserveAspect = true;
        _targetBadgeIconImg.color = Color.white;
        _targetBadgeIconImg.raycastTarget = false;
        bIconObj.SetActive(false);

        var bTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        bTxtObj.transform.SetParent(badgeObj.transform, false);
        _targetBadgeTextRect = bTxtObj.GetComponent<RectTransform>();
        _targetBadgeTextRect.anchorMin = Vector2.zero;
        _targetBadgeTextRect.anchorMax = Vector2.one;
        _targetBadgeTextRect.offsetMin = new Vector2(16f, 4f);
        _targetBadgeTextRect.offsetMax = new Vector2(-16f, -4f);
        _targetBadgeText = bTxtObj.GetComponent<TextMeshProUGUI>();
        _targetBadgeText.alignment = TextAlignmentOptions.Center;
        _targetBadgeText.enableAutoSizing = true;
        _targetBadgeText.fontSizeMin = 12f;
        _targetBadgeText.fontSizeMax = 15.5f;
        _targetBadgeText.color = new Color(0.97f, 0.92f, 0.78f, 1f);
        _targetBadgeText.raycastTarget = false;
        if (_koreanFont != null) _targetBadgeText.font = _koreanFont;
    }
}
