using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 리뉴얼 실전 조작 가이드(튜토리얼) 창. PF_R_TutorialGuide 프리팹 루트에 붙이고 UIRoot의 FrontField에 둡니다.
///
/// 기존 HTutorialVideoGuide(코드로 창 생성, 별도 캔버스)를 대체합니다.
/// 3D 시연 화면은 기존 HTutorialVideoStage(오프스크린 스테이지 + 카메라 → 렌더 텍스처)를 그대로 쓰고,
/// 이 창은 그 렌더 텍스처를 RawImage로 보여주며 챕터 탭·입력 표시·카드 드래그 연출·자막·버튼을 담당합니다.
/// HTutorialVideoGuide.ShowTutorial()이 이 창이 있으면 이 창을, 없으면(로비 등) 기존 창을 엽니다.
/// 모든 표시 요소는 인스펙터에서 연결하고, 버튼 이벤트는 코드에서 연결합니다. TMP 리치텍스트는 쓰지 않습니다.
/// </summary>
public class HRenewTutorialGuide : MonoBehaviour
{
    private const int ChapterCount = 3;
    private const string NextLabel = "다음 단계";
    private const string StartLabel = "던전 출발!";
    private const string CardUsesLabel = "1회용";
    private const string CardSpentLabel = "소진";
    private const string TutorialCompletedKey = "TutorialCompleted";
    private const string FinishSpeaker = "수습 기사 토마스";
    private const string FinishMessageFormat = "{0} 님, 기초 훈련을 모두 마쳤습니다. 이제 본격적으로 던전에 올라가 보겠습니다.";

    private static readonly string[] ChapterTitles =
    {
        "CH.01 기본 이동",
        "CH.02 벽 잡고 오르기",
        "CH.03 특성 카드 설치 & 도약",
    };

    // 입력 안내는 빌드 플랫폼으로 나눈다: PC는 키보드(WASD/스페이스바), 모바일 빌드는 조이스틱/점프 버튼
#if UNITY_STANDALONE || !(UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR)
    private const bool IsMobileBuild = false;
#else
    private const bool IsMobileBuild = true;
#endif

    private static readonly string[] PcChapterSubtitles =
    {
        "WASD 또는 방향키로 이동하고, 스페이스바로 발판을 가볍게 뛰어넘을 수 있습니다.",
        "발판 모서리에 닿았을 때 스페이스바를 한 번 더 누르면, 벽을 짚고 올라설 수 있습니다.",
        "아래의 특성 카드를 발판에 놓아주시면, 마법의 힘으로 높은 곳까지 단번에 도약할 수 있습니다.",
    };

    private static readonly string[] MobileChapterSubtitles =
    {
        "왼쪽 조이스틱으로 이동하고, 점프 버튼으로 발판을 가볍게 뛰어넘을 수 있습니다.",
        "발판 모서리에 닿았을 때 점프 버튼을 한 번 더 누르면, 벽을 짚고 올라설 수 있습니다.",
        "아래의 특성 카드를 발판에 놓아주시면, 마법의 힘으로 높은 곳까지 단번에 도약할 수 있습니다.",
    };

    private const string PcDragHintLabel = "클릭 & 드래그";
    private const string MobileDragHintLabel = "터치 & 드래그";

    public static HRenewTutorialGuide I { get; private set; }

    /// <summary>리뉴얼 튜토리얼 창이 열려 있는지.</summary>
    public static bool IsOpen => I != null && I._modalRoot != null && I._modalRoot.activeSelf;

    [Header("창")]
    [Tooltip("딤 배경 + 창 전체 (열고 닫을 때 켜고 끔)")]
    [SerializeField] private GameObject _modalRoot;
    [SerializeField] private CanvasGroup _modalCanvasGroup;
    [SerializeField] private RectTransform _windowRect;
    [SerializeField] private Button _closeButton;

    [Header("챕터 탭")]
    [SerializeField] private Button[] _tabButtons = new Button[ChapterCount];
    [SerializeField] private Image[] _tabImages = new Image[ChapterCount];
    [SerializeField] private TextMeshProUGUI[] _tabTexts = new TextMeshProUGUI[ChapterCount];

    [Header("시연 화면")]
    [SerializeField] private RawImage _videoRawImage;
    [SerializeField] private Image _liveDotImage;
    [SerializeField] private TextMeshProUGUI _chapterTitleText;
    [SerializeField] private Image _progressFillImage;

    [Header("입력 표시 (챕터 1·2) - PC·에디터: 키보드")]
    [SerializeField] private GameObject _moveKeysRoot;
    [SerializeField] private Image _keyWImage;
    [SerializeField] private Image _keyAImage;
    [SerializeField] private Image _keySImage;
    [SerializeField] private Image _keyDImage;
    [SerializeField] private GameObject _jumpKeyRoot;
    [SerializeField] private Image _jumpKeyImage;
    [SerializeField] private GameObject _climbBadgeRoot;

    [Header("입력 표시 (챕터 1·2) - 모바일 빌드: 조이스틱·점프 버튼")]
    [SerializeField] private GameObject _joystickRoot;
    [SerializeField] private RectTransform _joystickKnobRect;
    [SerializeField] private float _joystickKnobRange = 24f;
    [SerializeField] private GameObject _mobileJumpRoot;
    [SerializeField] private Image _mobileJumpImage;

#if UNITY_EDITOR
    [Tooltip("빌드 대상이 PC(Standalone)인 에디터에서도 모바일 화면(조이스틱·점프 버튼)을 미리 보기")]
    [SerializeField] private bool _previewMobileLayoutInEditor;
#endif

    [Header("카드 드래그 연출 (챕터 3)")]
    [SerializeField] private GameObject _cardOverlayRoot;
    [SerializeField] private CanvasGroup _sideCardsCanvasGroup;
    [SerializeField] private RectTransform _mainCardRect;
    [SerializeField] private CanvasGroup _mainCardCanvasGroup;
    [SerializeField] private Image _mainCardGlowImage;
    [SerializeField] private TextMeshProUGUI _mainCardUsesText;
    [SerializeField] private GameObject _dragHintRoot;
    [SerializeField] private TextMeshProUGUI _dragHintText;

    [Header("자막")]
    [SerializeField] private TextMeshProUGUI _subtitleText;

    [Header("하단 버튼")]
    [SerializeField] private Button _replayButton;
    [SerializeField] private Button _prevButton;
    [SerializeField] private Button _nextButton;
    [SerializeField] private TextMeshProUGUI _nextButtonText;
    [SerializeField] private Button _skipButton;

    [Header("색")]
    [SerializeField] private Color _tabActiveColor = Color.white;
    [SerializeField] private Color _tabInactiveColor = new Color(0.55f, 0.5f, 0.55f, 1f);
    [SerializeField] private Color _tabActiveTextColor = new Color32(255, 200, 110, 255);
    [SerializeField] private Color _tabInactiveTextColor = new Color32(168, 151, 126, 255);
    [SerializeField] private Color _keyIdleColor = new Color(1f, 1f, 1f, 0.55f);
    [SerializeField] private Color _keyActiveColor = new Color32(120, 240, 160, 255);
    [SerializeField] private Color _keyClimbColor = new Color32(255, 200, 70, 255);
    [SerializeField] private Color _usesColor = new Color32(60, 22, 30, 255);
    [SerializeField] private Color _spentColor = new Color32(150, 30, 30, 255);

    private HTutorialVideoStage _stage;
    private int _currentChapter = 1;
    private Action _onComplete;
    private bool _isClosing;
    private Vector2 _mainCardBasePos;

    /// <summary>
    /// 모바일 입력 안내(조이스틱·점프 버튼)를 쓸지. IsMobileBuild를 따른다.
    /// 에디터는 빌드 대상이 Android/iOS면 조이스틱, PC(Standalone)면 키보드이며,
    /// PC 대상일 때도 미리 보기 옵션을 켜면 조이스틱으로 볼 수 있다.
    /// </summary>
    private bool IsMobileLayout
    {
        get
        {
#if UNITY_EDITOR
            return IsMobileBuild || _previewMobileLayoutInEditor;
#else
            return IsMobileBuild;
#endif
        }
    }

    /// <summary>창을 엽니다. 리뉴얼 창이 씬에 없으면 false를 돌려줍니다(호출부가 기존 창으로 대체).</summary>
    public static bool Open(Action onComplete)
    {
        if (I == null) return false;
        I.OpenInternal(onComplete);
        return true;
    }

    private void Awake()
    {
        I = this;

        if (_closeButton != null) _closeButton.onClick.AddListener(OnClickSkip);
        if (_replayButton != null) _replayButton.onClick.AddListener(OnClickReplay);
        if (_prevButton != null) _prevButton.onClick.AddListener(OnClickPrev);
        if (_nextButton != null) _nextButton.onClick.AddListener(OnClickNext);
        if (_skipButton != null) _skipButton.onClick.AddListener(OnClickSkip);
        for (int i = 0; i < _tabButtons.Length; i++)
        {
            int chapter = i + 1;
            if (_tabButtons[i] != null) _tabButtons[i].onClick.AddListener(() => OnClickTab(chapter));
        }

        if (_mainCardRect != null) _mainCardBasePos = _mainCardRect.anchoredPosition;
        if (_modalRoot != null) _modalRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
        if (_modalCanvasGroup != null) _modalCanvasGroup.DOKill();
        if (_windowRect != null) _windowRect.DOKill();
        CleanupStage();
    }

    private void OpenInternal(Action onComplete)
    {
        _onComplete = onComplete;
        _isClosing = false;

        if (HPlatformerPlayer.I != null) HPlatformerPlayer.I.SetFreeze(true);

        // 3D 오프스크린 시연 스테이지 (카메라가 렌더 텍스처에 그림)
        if (_stage == null) _stage = HTutorialVideoStage.CreateStage();
        if (_videoRawImage != null && _stage != null) _videoRawImage.texture = _stage.renderTexture;

        transform.SetAsLastSibling();
        _modalRoot.SetActive(true);
        _modalCanvasGroup.blocksRaycasts = true;
        _modalCanvasGroup.alpha = 0f;
        _windowRect.localScale = Vector3.one * 0.88f;

        _modalCanvasGroup.DOKill();
        _modalCanvasGroup.DOFade(1f, 0.25f).SetUpdate(true);
        _windowRect.DOKill();
        _windowRect.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetUpdate(true);

        SwitchToChapter(1);
    }

    private void Update()
    {
        if (!IsOpen || _isClosing) return;

        HandleShortcuts();

        if (_liveDotImage != null)
        {
            float blink = Mathf.PingPong(Time.unscaledTime * 2.2f, 1f);
            Color dotColor = _liveDotImage.color;
            dotColor.a = Mathf.Lerp(0.25f, 1f, blink);
            _liveDotImage.color = dotColor;
        }

        if (_stage != null && _stage.puppet != null)
        {
            float progress = Mathf.Clamp01(_stage.puppet.chapterProgress);
            if (_progressFillImage != null) _progressFillImage.fillAmount = progress;
            UpdateInputOverlay(_stage.puppet.activeKey, progress);
        }
    }

    // ------------------------------------------------------------------ chapter

    private void SwitchToChapter(int chapter)
    {
        _currentChapter = Mathf.Clamp(chapter, 1, ChapterCount);
        if (_stage != null) _stage.SwitchChapter(_currentChapter);

        for (int i = 0; i < ChapterCount; i++)
        {
            bool isActive = i + 1 == _currentChapter;
            if (_tabImages[i] != null) _tabImages[i].color = isActive ? _tabActiveColor : _tabInactiveColor;
            if (_tabTexts[i] != null) _tabTexts[i].color = isActive ? _tabActiveTextColor : _tabInactiveTextColor;
        }

        bool isMobile = IsMobileLayout;
        string[] subtitles = isMobile ? MobileChapterSubtitles : PcChapterSubtitles;
        if (_chapterTitleText != null) _chapterTitleText.text = ChapterTitles[_currentChapter - 1];
        if (_subtitleText != null) _subtitleText.text = subtitles[_currentChapter - 1];
        if (_dragHintText != null) _dragHintText.text = isMobile ? MobileDragHintLabel : PcDragHintLabel;
        if (_nextButtonText != null) _nextButtonText.text = _currentChapter >= ChapterCount ? StartLabel : NextLabel;
        if (_prevButton != null) _prevButton.interactable = _currentChapter > 1;

        bool isMoveChapter = _currentChapter <= 2;
        if (_moveKeysRoot != null) _moveKeysRoot.SetActive(isMoveChapter && !isMobile);
        if (_jumpKeyRoot != null) _jumpKeyRoot.SetActive(isMoveChapter && !isMobile);
        if (_joystickRoot != null) _joystickRoot.SetActive(isMoveChapter && isMobile);
        if (_mobileJumpRoot != null) _mobileJumpRoot.SetActive(isMoveChapter && isMobile);
        if (_joystickKnobRect != null) _joystickKnobRect.anchoredPosition = Vector2.zero;
        if (_climbBadgeRoot != null) _climbBadgeRoot.SetActive(false);
        if (_cardOverlayRoot != null) _cardOverlayRoot.SetActive(_currentChapter == ChapterCount);
        if (_progressFillImage != null) _progressFillImage.fillAmount = 0f;

        HSoundMng.PlayVoice($"Vo_Tut_Ch{_currentChapter}");
    }

    private void UpdateInputOverlay(HTutorialGhostPuppet.EDemoKey activeKey, float progress)
    {
        if (_currentChapter <= 2)
        {
            SetKeyColor(_keyWImage, activeKey == HTutorialGhostPuppet.EDemoKey.KeyW);
            SetKeyColor(_keyAImage, activeKey == HTutorialGhostPuppet.EDemoKey.KeyA);
            SetKeyColor(_keySImage, activeKey == HTutorialGhostPuppet.EDemoKey.KeyS);
            SetKeyColor(_keyDImage, activeKey == HTutorialGhostPuppet.EDemoKey.KeyD);

            bool isClimb = activeKey == HTutorialGhostPuppet.EDemoKey.ClimbPrompt;
            bool isJump = activeKey == HTutorialGhostPuppet.EDemoKey.KeyJump;
            Color jumpColor = isClimb ? _keyClimbColor : (isJump ? _keyActiveColor : _keyIdleColor);
            if (_jumpKeyImage != null) _jumpKeyImage.color = jumpColor;
            if (_mobileJumpImage != null) _mobileJumpImage.color = isClimb || isJump ? jumpColor : Color.white;
            if (_climbBadgeRoot != null) _climbBadgeRoot.SetActive(_currentChapter == 2 && isClimb);
            UpdateJoystickKnob(activeKey);
            return;
        }

        UpdateCardDemo(activeKey, progress);
    }

    /// <summary>모바일: 시연 캐릭터가 누르는 방향으로 조이스틱 손잡이를 밀어 보여준다.</summary>
    private void UpdateJoystickKnob(HTutorialGhostPuppet.EDemoKey activeKey)
    {
        if (_joystickKnobRect == null || !_joystickKnobRect.gameObject.activeInHierarchy) return;

        Vector2 direction = Vector2.zero;
        switch (activeKey)
        {
            case HTutorialGhostPuppet.EDemoKey.KeyW: direction = Vector2.up; break;
            case HTutorialGhostPuppet.EDemoKey.KeyA: direction = Vector2.left; break;
            case HTutorialGhostPuppet.EDemoKey.KeyS: direction = Vector2.down; break;
            case HTutorialGhostPuppet.EDemoKey.KeyD: direction = Vector2.right; break;
        }

        Vector2 target = direction * _joystickKnobRange;
        float t = Mathf.Clamp01(Time.unscaledDeltaTime * 14f);
        _joystickKnobRect.anchoredPosition = Vector2.Lerp(_joystickKnobRect.anchoredPosition, target, t);
    }

    private void SetKeyColor(Image keyImage, bool isActive)
    {
        if (keyImage != null) keyImage.color = isActive ? _keyActiveColor : _keyIdleColor;
    }

    /// <summary>챕터 3: 가운데 카드를 집어 시연 화면 속 발판 위로 끌어다 놓는 연출 (기존 가이드와 같은 단계).</summary>
    private void UpdateCardDemo(HTutorialGhostPuppet.EDemoKey activeKey, float progress)
    {
        if (_mainCardRect == null) return;

        bool isDragging = activeKey == HTutorialGhostPuppet.EDemoKey.CardDrag;
        bool isDropped = activeKey == HTutorialGhostPuppet.EDemoKey.CardDrop;

        if (progress < 0.08f && !isDragging)
        {
            // 1) 대기: 카드가 빛나며 살짝 들림
            float t = Mathf.Clamp01(progress / 0.08f);
            _mainCardRect.anchoredPosition = _mainCardBasePos + new Vector2(0f, t * 14f);
            _mainCardRect.localScale = Vector3.one * Mathf.Lerp(1f, 1.08f, t);
            SetCardState(1f, true, true, false, 0.92f);
        }
        else if (isDragging)
        {
            // 2) 드래그: 시연 화면 속 발판 위치로 이동하며 반투명해짐
            float dragT = Mathf.Clamp01((progress - 0.08f) / 0.21f);
            float smoothT = Mathf.SmoothStep(0f, 1f, dragT);
            _mainCardRect.anchoredPosition = Vector2.Lerp(_mainCardBasePos + new Vector2(0f, 14f), GetCardPadLocalPos(), smoothT);
            _mainCardRect.localScale = Vector3.one * Mathf.Lerp(1.08f, 0.9f, smoothT);
            float alpha = dragT > 0.38f ? 0.58f : Mathf.Lerp(1f, 0.72f, dragT / 0.38f);
            SetCardState(alpha, true, true, false, 0.75f);
        }
        else
        {
            // 3) 놓은 뒤: 카드는 제자리로 돌아와 '소진'
            _mainCardRect.anchoredPosition = _mainCardBasePos;
            _mainCardRect.localScale = Vector3.one * 0.92f;
            SetCardState(isDropped ? 0.4f : 0.32f, false, false, true, isDropped ? 0.45f : 0.35f);
        }
    }

    private void SetCardState(float alpha, bool isGlowing, bool isShowingHint, bool isSpent, float sideAlpha)
    {
        if (_mainCardCanvasGroup != null) _mainCardCanvasGroup.alpha = alpha;
        if (_mainCardGlowImage != null) _mainCardGlowImage.enabled = isGlowing;
        if (_dragHintRoot != null) _dragHintRoot.SetActive(isShowingHint);
        if (_sideCardsCanvasGroup != null) _sideCardsCanvasGroup.alpha = sideAlpha;
        if (_mainCardUsesText != null)
        {
            _mainCardUsesText.text = isSpent ? CardSpentLabel : CardUsesLabel;
            _mainCardUsesText.color = isSpent ? _spentColor : _usesColor;
        }
    }

    /// <summary>시연 카메라 기준 발판 위치를 카드 오버레이 좌표로 바꿉니다.</summary>
    private Vector2 GetCardPadLocalPos()
    {
        Vector2 fallback = _mainCardBasePos + new Vector2(0f, 220f);
        if (_stage == null || _stage.demoCamera == null || _videoRawImage == null) return fallback;

        Vector3 viewport = _stage.demoCamera.WorldToViewportPoint(_stage.CardPadWorldPos);
        if (viewport.z <= 0f) return fallback;

        Rect rawRect = _videoRawImage.rectTransform.rect;
        // 카드 오버레이는 시연 화면 하단 중앙 기준
        float x = (viewport.x - 0.5f) * rawRect.width;
        float y = viewport.y * rawRect.height;
        return new Vector2(x, Mathf.Clamp(y, _mainCardBasePos.y + 60f, rawRect.height - 80f));
    }

    // ------------------------------------------------------------------ input

    private void HandleShortcuts()
    {
        bool isNext = false, isSkip = false, isPrev = false, isReplay = false;

#if ENABLE_INPUT_SYSTEM
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null)
        {
            isNext = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
                     || keyboard.spaceKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame;
            isSkip = keyboard.escapeKey.wasPressedThisFrame;
            isPrev = keyboard.leftArrowKey.wasPressedThisFrame;
            isReplay = keyboard.rKey.wasPressedThisFrame;
        }
#endif
        if (!isNext && !isSkip && !isPrev && !isReplay)
        {
            try
            {
                isNext = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.RightArrow);
                isSkip = Input.GetKeyDown(KeyCode.Escape);
                isPrev = Input.GetKeyDown(KeyCode.LeftArrow);
                isReplay = Input.GetKeyDown(KeyCode.R);
            }
            catch (InvalidOperationException) { }
        }

        if (isNext) OnClickNext();
        else if (isSkip) OnClickSkip();
        else if (isPrev) OnClickPrev();
        else if (isReplay) OnClickReplay();
    }

    // ------------------------------------------------------------------ buttons

    private void OnClickTab(int chapter)
    {
        PlayClick(null);
        SwitchToChapter(chapter);
    }

    private void OnClickPrev()
    {
        if (_currentChapter <= 1) return;
        PlayClick(_prevButton);
        SwitchToChapter(_currentChapter - 1);
    }

    private void OnClickNext()
    {
        PlayClick(_nextButton);
        if (_currentChapter < ChapterCount) SwitchToChapter(_currentChapter + 1);
        else CompleteAndClose();
    }

    private void OnClickReplay()
    {
        PlayClick(_replayButton);
        SwitchToChapter(_currentChapter);
    }

    private void OnClickSkip()
    {
        PlayClick(_skipButton);
        CompleteAndClose();
    }

    private static void PlayClick(Button button)
    {
        HSoundMng.PlayButtonClick();
        if (button == null) return;
        var buttonTransform = button.transform;
        buttonTransform.DOKill(true);
        buttonTransform.DOPunchScale(Vector3.one * -0.06f, 0.15f, 10, 1f).SetUpdate(true);
    }

    private void CompleteAndClose()
    {
        if (_isClosing) return;
        _isClosing = true;

        HSoundMng.StopVoice();
        PlayerPrefs.SetInt(TutorialCompletedKey, 1);
        PlayerPrefs.Save();

        _modalCanvasGroup.blocksRaycasts = false;
        _windowRect.DOKill();
        _windowRect.DOScale(0.9f, 0.2f).SetEase(Ease.InBack).SetUpdate(true);
        _modalCanvasGroup.DOKill();
        _modalCanvasGroup.DOFade(0f, 0.2f).SetUpdate(true).OnComplete(FinishClose);
    }

    private void FinishClose()
    {
        _modalRoot.SetActive(false);
        _isClosing = false;
        CleanupStage();

        if (HPlatformerPlayer.I != null) HPlatformerPlayer.I.SetFreeze(false);

        var onComplete = _onComplete;
        _onComplete = null;
        onComplete?.Invoke();

        HRenewGuideDialogue.Show(string.Format(FinishMessageFormat, HClearRecordBoard.NickName), 3.2f, false, FinishSpeaker, "Vo_Guide_TutFinish");
    }

    private void CleanupStage()
    {
        if (_videoRawImage != null) _videoRawImage.texture = null;
        if (_stage == null) return;
        _stage.Cleanup();
        _stage = null;
    }
}
