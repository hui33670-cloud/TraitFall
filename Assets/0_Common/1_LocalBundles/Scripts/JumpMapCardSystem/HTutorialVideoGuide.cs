using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// 1스테이지 진입 시 재생되는 실전 비디오 가이드 팝업 시스템.
/// 게임의 모든 기능을 일시정지시키고, 복제된 예시 캐릭터(토마스)가
/// 1) 조작키 이동, 2) 벽 오르기(Ledge Climb), 3) 특성 카드 설치 및 도약 상호작용을
/// 마치 게임 프리뷰 비디오 영상처럼 생생하게 시연해줍니다.
/// </summary>
public class HTutorialVideoGuide : MonoBehaviour
{
    private static HTutorialVideoGuide _instance;
    public static HTutorialVideoGuide Instance
    {
        get
        {
            if (_instance == null)
            {
                var existing = FindFirstObjectByType<HTutorialVideoGuide>();
                if (existing != null)
                {
                    _instance = existing;
                }
                else
                {
                    var go = new GameObject("[HTutorialVideoGuide]");
                    _instance = go.AddComponent<HTutorialVideoGuide>();
                    if (Application.isPlaying) DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
    }

    /// <summary>현재 튜토리얼 비디오 가이드가 재생 중인지 여부 (타이머 및 조작 정지용)</summary>
    /// [리뉴얼] 리뉴얼 튜토리얼 창(HRenewTutorialGuide)이 열려 있어도 true를 돌려준다.
    public static bool IsTutorialActive
    {
        get => _isLegacyTutorialActive || HRenewTutorialGuide.IsOpen;
        private set => _isLegacyTutorialActive = value;
    }
    private static bool _isLegacyTutorialActive;

    [Header("[폰트]")]
    public TMP_FontAsset fontAsset;

    private Canvas _canvas;
    private GraphicRaycaster _raycaster;

    // UI 계층 구조
    private GameObject _modalRoot;
    private CanvasGroup _modalGroup;
    private RectTransform _windowRect;
    private RawImage _videoRawImage;
    private Image _recDotImage;
    private TextMeshProUGUI _chapterHeaderBadge;
    private Image _progressBarFill;

    // 키보드 & 터치 입력 인디케이터 오버레이
    private GameObject _inputOverlayChapter1;
    private Image _keyWImg, _keyAImg, _keySImg, _keyDImg;
    private GameObject _inputOverlayChapter2;
    private Image _keyJumpImg;
    private GameObject _climbBadgeObj;
    private GameObject _inputOverlayChapter3;
    private RectTransform _virtualCardHand;
    private CanvasGroup _virtualCardGroup;
    private Image _virtualCardGlow;
    private TextMeshProUGUI _virtualCardUsesText;
    private CanvasGroup _sideCardsGroup;
    private GameObject _dragPointerBadge;

    // 자막 및 오퍼레이터
    private Image _portraitImage;
    private TextMeshProUGUI _dialogueSubtitleText;

    // 탭 버튼들
    private Image[] _tabBgs = new Image[3];
    private TextMeshProUGUI[] _tabTexts = new TextMeshProUGUI[3];
    private GameObject _prevArrowBtn;
    private GameObject _nextArrowBtn;
    private GameObject _startDungeonBtn;
    private TextMeshProUGUI _nextBtnText;

    // 3D 스테이지 참조
    private HTutorialVideoStage _stage;
    private int _currentChapter = 1;
    private Action _onCompleteCallback;

    private Sprite _spriteGuide;
    private Sprite _spriteSurprised;

    private struct ChapterInfo
    {
        public string tabTitle;
        public string headerTitle;
        public string subtitle;
    }

    private static readonly ChapterInfo[] Chapters = new ChapterInfo[]
    {
        new ChapterInfo
        {
            tabTitle = "1. 이동 조작",
            headerTitle = "CH.01 기본 이동 & 조작키 가이드",
            subtitle = "PC <color=#FFE880><b>WASD / 방향키</b></color> 또는 모바일 <color=#FFE880><b>조이스틱</b></color>으로 이동하고, 점프 버튼으로 발판을 가볍게 뛰어넘을 수 있습니다."
        },
        new ChapterInfo
        {
            tabTitle = "2. 벽 오르기",
            headerTitle = "CH.02 벽 모서리 잡고 오르기 (파쿠르)",
            subtitle = "발판 모서리에 닿았을 때 <color=#FFB35C><b>[JUMP / 스페이스바]</b></color>를 한 번 더 누르면, 벽을 짚고 올라설 수 있습니다."
        },
        new ChapterInfo
        {
            tabTitle = "3. 카드 설치 & 도약",
            headerTitle = "CH.03 특성 카드 설치 & 슈퍼 도약 상호작용",
            subtitle = "아래의 <color=#4ADE80><b>[특성 카드]</b></color>를 발판에 놓아주시면, 마법의 힘으로 높은 곳까지 단번에 도약할 수 있습니다. <color=#FF7878><b>(단, 움직이는 발판에는 카드 배치 불가)</b></color>"
        }
    };

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        if (Application.isPlaying) DontDestroyOnLoad(gameObject);

        EnsureSpritesAndFont();
        BuildUI();
    }

    private void Update()
    {
        if (!IsTutorialActive || _modalRoot == null || !_modalRoot.activeSelf) return;

        // 1. 단축키 입력
        bool enterPressed = false;
        bool escPressed = false;
        bool leftPressed = false;
        bool rightPressed = false;
        bool rPressed = false;

#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) enterPressed = true;
            if (kb.escapeKey.wasPressedThisFrame) escPressed = true;
            if (kb.leftArrowKey.wasPressedThisFrame) leftPressed = true;
            if (kb.rightArrowKey.wasPressedThisFrame) rightPressed = true;
            if (kb.rKey.wasPressedThisFrame) rPressed = true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (!enterPressed && !escPressed && !leftPressed && !rightPressed && !rPressed)
        {
            try
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) enterPressed = true;
                if (Input.GetKeyDown(KeyCode.Escape)) escPressed = true;
                if (Input.GetKeyDown(KeyCode.LeftArrow)) leftPressed = true;
                if (Input.GetKeyDown(KeyCode.RightArrow)) rightPressed = true;
                if (Input.GetKeyDown(KeyCode.R)) rPressed = true;
            }
            catch (InvalidOperationException) { }
        }
#endif

        if (enterPressed) OnClickNext();
        else if (escPressed) OnClickSkip();
        else if (leftPressed) OnClickPrev();
        else if (rightPressed) OnClickNext();
        else if (rPressed) OnClickReplay();

        // 2. REC 점멸
        if (_recDotImage != null)
        {
            float blink = Mathf.PingPong(Time.unscaledTime * 2.2f, 1f);
            _recDotImage.color = new Color(1f, 0.25f, 0.25f, Mathf.Lerp(0.2f, 1f, blink));
        }

        // 3. 퍼펫 진행도 및 키 오버레이 연동
        if (_stage != null && _stage.puppet != null)
        {
            if (_progressBarFill != null)
            {
                _progressBarFill.fillAmount = Mathf.Clamp01(_stage.puppet.chapterProgress);
            }

            UpdateInputOverlayVisuals(_stage.puppet.activeKey, _stage.puppet.chapterProgress);
        }
    }

    private void EnsureSpritesAndFont()
    {
        if (fontAsset == null || fontAsset.name.Contains("Maplestory"))
        {
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (fontAsset == null)
            {
                fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
            }
        }

        if (_spriteGuide == null)
            _spriteGuide = Resources.Load<Sprite>("UI/Character_Portrait_Guide");
        if (_spriteSurprised == null)
            _spriteSurprised = Resources.Load<Sprite>("UI/Character_Portrait_Surprised");
    }

    private void BuildUI()
    {
        // Root Canvas
        _canvas = gameObject.GetComponent<Canvas>();
        if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 9999;

        var scaler = gameObject.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _raycaster = gameObject.GetComponent<GraphicRaycaster>();
        if (_raycaster == null) _raycaster = gameObject.AddComponent<GraphicRaycaster>();

        // Modal Root
        _modalRoot = new GameObject("VideoGuideRoot", typeof(RectTransform));
        _modalRoot.transform.SetParent(transform, false);
        var rootRect = _modalRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        _modalGroup = _modalRoot.AddComponent<CanvasGroup>();
        _modalGroup.alpha = 0f;
        _modalGroup.blocksRaycasts = false;
        _modalRoot.SetActive(false);

        // 딤 배경
        var dimObj = new GameObject("ModalDim", typeof(RectTransform), typeof(Image));
        dimObj.transform.SetParent(_modalRoot.transform, false);
        var dimRect = dimObj.GetComponent<RectTransform>();
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = Vector2.zero;
        dimRect.offsetMax = Vector2.zero;
        var dimImg = dimObj.GetComponent<Image>();
        HDungeonUITheme.StyleDim(dimImg);

        // SafeArea
        var safeObj = new GameObject("SafeAreaPanel", typeof(RectTransform), typeof(Crystal.SafeArea));
        safeObj.transform.SetParent(_modalRoot.transform, false);
        var safeRect = safeObj.GetComponent<RectTransform>();
        safeRect.anchorMin = Vector2.zero;
        safeRect.anchorMax = Vector2.one;
        safeRect.offsetMin = Vector2.zero;
        safeRect.offsetMax = Vector2.zero;

        // 메인 비디오 가이드 윈도우 (16:9 영상 비율에 맞춘 폭 1020, 높이 790)
        var winObj = new GameObject("VideoGuideWindow", typeof(RectTransform), typeof(Image));
        winObj.transform.SetParent(safeObj.transform, false);
        _windowRect = winObj.GetComponent<RectTransform>();
        _windowRect.anchorMin = new Vector2(0.5f, 0.5f);
        _windowRect.anchorMax = new Vector2(0.5f, 0.5f);
        _windowRect.pivot = new Vector2(0.5f, 0.5f);
        _windowRect.anchoredPosition = Vector2.zero;
        _windowRect.sizeDelta = new Vector2(1080f, 816f);

        var winImg = winObj.GetComponent<Image>();
        HDungeonUITheme.StylePanel(winImg, 1.2f);

        BuildHeader(winObj);
        BuildTabBar(winObj);
        BuildVideoViewport(winObj);
        BuildSideChapterArrows(winObj);
        BuildSubtitleBox(winObj);
        BuildBottomControls(winObj);
    }

    private void BuildHeader(GameObject parent)
    {
        var headerObj = new GameObject("HeaderBanner", typeof(RectTransform), typeof(Image));
        headerObj.transform.SetParent(parent.transform, false);
        var hRect = headerObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0f, 1f);
        hRect.anchorMax = new Vector2(1f, 1f);
        hRect.pivot = new Vector2(0.5f, 1f);
        hRect.offsetMin = new Vector2(28f, -68f);
        hRect.offsetMax = new Vector2(-88f, -14f);
        HDungeonUITheme.StyleHeader(headerObj.GetComponent<Image>());

        var hTxtObj = new GameObject("HeaderText", typeof(RectTransform), typeof(TextMeshProUGUI));
        hTxtObj.transform.SetParent(headerObj.transform, false);
        var htRect = hTxtObj.GetComponent<RectTransform>();
        htRect.anchorMin = Vector2.zero;
        htRect.anchorMax = Vector2.one;
        htRect.offsetMin = Vector2.zero;
        htRect.offsetMax = Vector2.zero;

        var hText = hTxtObj.GetComponent<TextMeshProUGUI>();
        hText.text = "<b><color=#FFF4D0>지휘관 훈련소 : 실전 조작 비디오 가이드</color></b>";
        hText.fontSize = 25f;
        hText.characterSpacing = 3f;
        hText.alignment = TextAlignmentOptions.Center;
        if (fontAsset != null) hText.font = fontAsset;

        // 닫기 X 버튼
        var closeBtnObj = new GameObject("Btn_Close", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        closeBtnObj.transform.SetParent(parent.transform, false);
        var cRect = closeBtnObj.GetComponent<RectTransform>();
        cRect.anchorMin = new Vector2(1f, 1f);
        cRect.anchorMax = new Vector2(1f, 1f);
        cRect.pivot = new Vector2(1f, 1f);
        cRect.anchoredPosition = new Vector2(-26f, -18f);
        cRect.sizeDelta = new Vector2(50f, 50f);

        var cImg = closeBtnObj.GetComponent<Image>();
        cImg.raycastTarget = true;
        HDungeonUITheme.StyleButton(cImg, HDungeonUITheme.ButtonStyle.Icon, 1.8f);

        var cBtn = closeBtnObj.GetComponent<Button>();
        var dCloseBtn = closeBtnObj.GetComponent<HDungeonUIButton>();
        cBtn.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            if (dCloseBtn != null) dCloseBtn.AnimateClick(() => OnClickSkip());
            else OnClickSkip();
        });

        var xText = new GameObject("X", typeof(RectTransform), typeof(TextMeshProUGUI));
        xText.transform.SetParent(closeBtnObj.transform, false);
        var xRect = xText.GetComponent<RectTransform>();
        xRect.anchorMin = Vector2.zero;
        xRect.anchorMax = Vector2.one;
        xRect.offsetMin = Vector2.zero;
        xRect.offsetMax = Vector2.zero;
        var xTmp = xText.GetComponent<TextMeshProUGUI>();
        xTmp.text = "<b>X</b>";
        xTmp.fontSize = 24f;
        xTmp.alignment = TextAlignmentOptions.Center;
        xTmp.color = HDungeonUITheme.Gold;
        xTmp.raycastTarget = false;
        if (fontAsset != null) xTmp.font = fontAsset;
    }

    private void BuildTabBar(GameObject parent)
    {
        var tabRow = new GameObject("TabBar", typeof(RectTransform));
        tabRow.transform.SetParent(parent.transform, false);
        var rRect = tabRow.GetComponent<RectTransform>();
        rRect.anchorMin = new Vector2(0f, 1f);
        rRect.anchorMax = new Vector2(1f, 1f);
        rRect.pivot = new Vector2(0.5f, 1f);
        rRect.anchoredPosition = new Vector2(0f, -74f);
        rRect.sizeDelta = new Vector2(940f, 42f);

        float btnWidth = 296f;
        float spacing = 22f;
        float startX = -((btnWidth * 3f + spacing * 2f) * 0.5f) + btnWidth * 0.5f;

        for (int i = 0; i < 3; i++)
        {
            int chIdx = i + 1;
            var tabBtn = new GameObject($"Tab_{chIdx}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
            tabBtn.transform.SetParent(tabRow.transform, false);
            var tbRect = tabBtn.GetComponent<RectTransform>();
            tbRect.anchorMin = new Vector2(0.5f, 0.5f);
            tbRect.anchorMax = new Vector2(0.5f, 0.5f);
            tbRect.pivot = new Vector2(0.5f, 0.5f);
            tbRect.anchoredPosition = new Vector2(startX + i * (btnWidth + spacing), 0f);
            tbRect.sizeDelta = new Vector2(btnWidth, 38f);

            var tImg = tabBtn.GetComponent<Image>();
            HDungeonUITheme.StyleButton(tImg, HDungeonUITheme.ButtonStyle.Secondary, 1.4f);
            _tabBgs[i] = tImg;

            var tBtn = tabBtn.GetComponent<Button>();
            var dBtn = tabBtn.GetComponent<HDungeonUIButton>();
            tBtn.onClick.AddListener(() =>
            {
                HSoundMng.PlayButtonClick();
                if (dBtn != null) dBtn.AnimateClick(() => SwitchToChapter(chIdx));
                else SwitchToChapter(chIdx);
            });

            var tTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tTxtObj.transform.SetParent(tabBtn.transform, false);
            var ttRect = tTxtObj.GetComponent<RectTransform>();
            ttRect.anchorMin = Vector2.zero;
            ttRect.anchorMax = Vector2.one;
            ttRect.offsetMin = Vector2.zero;
            ttRect.offsetMax = Vector2.zero;

            var tmp = tTxtObj.GetComponent<TextMeshProUGUI>();
            tmp.text = $"<b>{Chapters[i].tabTitle}</b>";
            tmp.fontSize = 18f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = HDungeonUITheme.TextBody;
            tmp.raycastTarget = false;
            if (fontAsset != null) tmp.font = fontAsset;
            _tabTexts[i] = tmp;
        }
    }

    private void BuildVideoViewport(GameObject parent)
    {
        // 1. 비디오 프레임 외곽 (내부 RawImage 832x468 = 정확한 16:9 비율 유지)
        var frameObj = new GameObject("VideoFrame", typeof(RectTransform), typeof(Image));
        frameObj.transform.SetParent(parent.transform, false);
        var fRect = frameObj.GetComponent<RectTransform>();
        fRect.anchorMin = new Vector2(0.5f, 1f);
        fRect.anchorMax = new Vector2(0.5f, 1f);
        fRect.pivot = new Vector2(0.5f, 1f);
        fRect.anchoredPosition = new Vector2(0f, -122f);
        fRect.sizeDelta = new Vector2(844f, 480f);

        var fImg = frameObj.GetComponent<Image>();
        HDungeonUITheme.StyleInset(fImg);

        // 2. RenderTexture(1024x576, 16:9)를 가로 늘어남 없이 1:1 종횡비로 출력할 RawImage (832x468 = 16:9)
        var rawObj = new GameObject("VideoRawImage", typeof(RectTransform), typeof(RawImage));
        rawObj.transform.SetParent(frameObj.transform, false);
        var rawRect = rawObj.GetComponent<RectTransform>();
        rawRect.anchorMin = Vector2.zero;
        rawRect.anchorMax = Vector2.one;
        rawRect.offsetMin = new Vector2(6f, 6f);
        rawRect.offsetMax = new Vector2(-6f, -6f);

        _videoRawImage = rawObj.GetComponent<RawImage>();
        _videoRawImage.color = Color.white;

        // 3. REC 데모 뱃지 (상단 좌측)
        var recObj = new GameObject("RecBadge", typeof(RectTransform));
        recObj.transform.SetParent(rawObj.transform, false);
        var recRect = recObj.GetComponent<RectTransform>();
        recRect.anchorMin = new Vector2(0f, 1f);
        recRect.anchorMax = new Vector2(0f, 1f);
        recRect.pivot = new Vector2(0f, 1f);
        recRect.anchoredPosition = new Vector2(18f, -14f);
        recRect.sizeDelta = new Vector2(240f, 32f);

        var recTxtObj = new GameObject("RecText", typeof(RectTransform), typeof(TextMeshProUGUI));
        recTxtObj.transform.SetParent(recObj.transform, false);
        var rtRect = recTxtObj.GetComponent<RectTransform>();
        rtRect.anchorMin = Vector2.zero;
        rtRect.anchorMax = Vector2.one;
        rtRect.offsetMin = Vector2.zero;
        rtRect.offsetMax = Vector2.zero;
        var rtTmp = recTxtObj.GetComponent<TextMeshProUGUI>();
        rtTmp.text = "<b><color=#EF4444>[LIVE]</color> <color=#FDE68A>실전 시연 데모</color></b>";
        rtTmp.fontSize = 17f;
        rtTmp.alignment = TextAlignmentOptions.MidlineLeft;
        if (fontAsset != null) rtTmp.font = fontAsset;
        if (fontAsset != null) rtTmp.font = fontAsset;

        // 4. 챕터 타이틀 뱃지 (상단 우측)
        var chapBadgeObj = new GameObject("ChapterBadge", typeof(RectTransform), typeof(TextMeshProUGUI));
        chapBadgeObj.transform.SetParent(rawObj.transform, false);
        var cbRect = chapBadgeObj.GetComponent<RectTransform>();
        cbRect.anchorMin = new Vector2(1f, 1f);
        cbRect.anchorMax = new Vector2(1f, 1f);
        cbRect.pivot = new Vector2(1f, 1f);
        cbRect.anchoredPosition = new Vector2(-18f, -14f);
        cbRect.sizeDelta = new Vector2(400f, 32f);
        _chapterHeaderBadge = chapBadgeObj.GetComponent<TextMeshProUGUI>();
        _chapterHeaderBadge.text = "<b>CH.01 이동 조작</b>";
        _chapterHeaderBadge.fontSize = 17f;
        _chapterHeaderBadge.alignment = TextAlignmentOptions.MidlineRight;
        _chapterHeaderBadge.color = HDungeonUITheme.Gold;
        if (fontAsset != null) _chapterHeaderBadge.font = fontAsset;

        // 5. 하단 타임라인 프로그레스 바
        var pBarBg = new GameObject("ProgressBarBg", typeof(RectTransform), typeof(Image));
        pBarBg.transform.SetParent(rawObj.transform, false);
        var pbRect = pBarBg.GetComponent<RectTransform>();
        pbRect.anchorMin = new Vector2(0f, 0f);
        pbRect.anchorMax = new Vector2(1f, 0f);
        pbRect.pivot = new Vector2(0.5f, 0f);
        pbRect.anchoredPosition = new Vector2(0f, 0f);
        pbRect.sizeDelta = new Vector2(0f, 6f);
        var pbBgImg = pBarBg.GetComponent<Image>();
        pbBgImg.color = new Color(0.12f, 0.12f, 0.15f, 0.85f);

        var pBarFill = new GameObject("ProgressBarFill", typeof(RectTransform), typeof(Image));
        pBarFill.transform.SetParent(pBarBg.transform, false);
        var pbfRect = pBarFill.GetComponent<RectTransform>();
        pbfRect.anchorMin = Vector2.zero;
        pbfRect.anchorMax = Vector2.one;
        pbfRect.offsetMin = Vector2.zero;
        pbfRect.offsetMax = Vector2.zero;
        _progressBarFill = pBarFill.GetComponent<Image>();
        _progressBarFill.type = Image.Type.Filled;
        _progressBarFill.fillMethod = Image.FillMethod.Horizontal;
        _progressBarFill.fillAmount = 0.5f;
        _progressBarFill.color = new Color(1f, 0.78f, 0.35f, 0.95f);

        // 6. 실시간 가상 입력 오버레이 생성
        BuildInputOverlays(rawObj);
    }

    private void BuildInputOverlays(GameObject viewport)
    {
        // ── [챕터 1 오버레이: WASD 가상 키패드 & 조이스틱] ──
        _inputOverlayChapter1 = new GameObject("Overlay_Chapter1_Keys", typeof(RectTransform));
        _inputOverlayChapter1.transform.SetParent(viewport.transform, false);
        var o1Rect = _inputOverlayChapter1.GetComponent<RectTransform>();
        o1Rect.anchorMin = new Vector2(0f, 0f);
        o1Rect.anchorMax = new Vector2(0f, 0f);
        o1Rect.pivot = new Vector2(0f, 0f);
        o1Rect.anchoredPosition = new Vector2(24f, 24f);
        o1Rect.sizeDelta = new Vector2(160f, 110f);

        _keyWImg = CreateVirtualKeyBox(_inputOverlayChapter1, "Key_W", "W", new Vector2(55f, 55f));
        _keyAImg = CreateVirtualKeyBox(_inputOverlayChapter1, "Key_A", "A", new Vector2(5f, 5f));
        _keySImg = CreateVirtualKeyBox(_inputOverlayChapter1, "Key_S", "S", new Vector2(55f, 5f));
        _keyDImg = CreateVirtualKeyBox(_inputOverlayChapter1, "Key_D", "D", new Vector2(105f, 5f));

        // ── [챕터 2 오버레이: 점프 & 오르기(CLIMB) 버튼] ──
        _inputOverlayChapter2 = new GameObject("Overlay_Chapter2_Climb", typeof(RectTransform));
        _inputOverlayChapter2.transform.SetParent(viewport.transform, false);
        var o2Rect = _inputOverlayChapter2.GetComponent<RectTransform>();
        o2Rect.anchorMin = new Vector2(1f, 0f);
        o2Rect.anchorMax = new Vector2(1f, 0f);
        o2Rect.pivot = new Vector2(1f, 0f);
        o2Rect.anchoredPosition = new Vector2(-24f, 24f);
        o2Rect.sizeDelta = new Vector2(220f, 100f);

        _keyJumpImg = CreateVirtualKeyBox(_inputOverlayChapter2, "Key_Jump", "SPACE / JUMP", new Vector2(10f, 10f), new Vector2(200f, 44f));

        _climbBadgeObj = new GameObject("ClimbBadge", typeof(RectTransform), typeof(Image));
        _climbBadgeObj.transform.SetParent(_inputOverlayChapter2.transform, false);
        var cbRect = _climbBadgeObj.GetComponent<RectTransform>();
        cbRect.anchoredPosition = new Vector2(110f, 75f);
        cbRect.sizeDelta = new Vector2(180f, 36f);
        var cbImg = _climbBadgeObj.GetComponent<Image>();
        cbImg.color = new Color(1f, 0.65f, 0.2f, 0.95f);

        var cbTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        cbTxtObj.transform.SetParent(_climbBadgeObj.transform, false);
        var cbtRect = cbTxtObj.GetComponent<RectTransform>();
        cbtRect.anchorMin = Vector2.zero;
        cbtRect.anchorMax = Vector2.one;
        cbtRect.offsetMin = Vector2.zero;
        cbtRect.offsetMax = Vector2.zero;
        var cbTmp = cbTxtObj.GetComponent<TextMeshProUGUI>();
        cbTmp.text = "<b>오르기 (CLIMB)</b>";
        cbTmp.fontSize = 17f;
        cbTmp.alignment = TextAlignmentOptions.Center;
        cbTmp.color = Color.black;
        if (fontAsset != null) cbTmp.font = fontAsset;
        _climbBadgeObj.SetActive(false);

        // ── [챕터 3 오버레이: 실제 인게임 3장 부채꼴 카드 덱(UICardInventoryHUD) & 카드 드래그 배치 연출] ──
        _inputOverlayChapter3 = new GameObject("Overlay_Chapter3_Card", typeof(RectTransform));
        _inputOverlayChapter3.transform.SetParent(viewport.transform, false);
        var o3Rect = _inputOverlayChapter3.GetComponent<RectTransform>();
        o3Rect.anchorMin = new Vector2(0.5f, 0f);
        o3Rect.anchorMax = new Vector2(0.5f, 0f);
        o3Rect.pivot = new Vector2(0.5f, 0f);
        o3Rect.anchoredPosition = new Vector2(0f, 6f);
        o3Rect.sizeDelta = new Vector2(540f, 160f);

        BuildRealisticCardFanOverlay(_inputOverlayChapter3.transform);
    }

    private void BuildRealisticCardFanOverlay(Transform parent)
    {
        var renewTheme = HRenewUIThemeAssets.Load();
        Sprite frameSprite = renewTheme != null && renewTheme.panelBase != null
            ? renewTheme.panelBase
            : Resources.Load<Sprite>("UI/frame_dungeon_card");
        Sprite glowSprite = renewTheme != null && renewTheme.cardHoverGlow != null
            ? renewTheme.cardHoverGlow
            : Resources.Load<Sprite>("UI/card_selected_glow");
        Sprite artJump = Resources.Load<Sprite>("UI/Cards/card_art_jump");
        Sprite artConv = Resources.Load<Sprite>("UI/Cards/card_art_conveyor");
        Sprite artSuper = Resources.Load<Sprite>("UI/Cards/card_art_superbounce");

        // 양옆 보조 카드 2장 (부채꼴 배치: 좌측 가속 발판, 우측 슈퍼 바운스)
        var sideRoot = new GameObject("SideCardsFan", typeof(RectTransform), typeof(CanvasGroup));
        sideRoot.transform.SetParent(parent, false);
        var sideRect = sideRoot.GetComponent<RectTransform>();
        sideRect.anchorMin = new Vector2(0.5f, 0f);
        sideRect.anchorMax = new Vector2(0.5f, 0f);
        sideRect.pivot = new Vector2(0.5f, 0f);
        sideRect.anchoredPosition = Vector2.zero;
        sideRect.sizeDelta = new Vector2(540f, 160f);
        _sideCardsGroup = sideRoot.GetComponent<CanvasGroup>();

        CreateAuthenticCardVisual(
            sideRoot.transform, "CardSlot_Left",
            frameSprite, null, artConv,
            "가속 발판", "이동속도 대폭 증가!", "남음: 1/1",
            new Vector2(-118f, 52f), 7f, 0.88f,
            out _, out _, out _);

        CreateAuthenticCardVisual(
            sideRoot.transform, "CardSlot_Right",
            frameSprite, null, artSuper,
            "슈퍼 바운스", "초고공 점프 발판!", "남음: 1/1",
            new Vector2(118f, 52f), -7f, 0.88f,
            out _, out _, out _);

        // 중앙 메인 시연 카드: [슬라임 도약] (실제 드래그하여 발판에 놓는 카드)
        var centerCardObj = CreateAuthenticCardVisual(
            parent, "CardSlot_Center_SlimeJump",
            frameSprite, glowSprite, artJump,
            "슬라임 도약", "밟으면 높이 점프!", "남음: 1/1",
            new Vector2(0f, 60f), 0f, 0.95f,
            out _virtualCardGroup, out _virtualCardGlow, out _virtualCardUsesText);

        _virtualCardHand = centerCardObj.GetComponent<RectTransform>();

        // 카드 우측 하단에 손가락/커서 드래그 표시 배지 부착
        _dragPointerBadge = new GameObject("DragPointerBadge", typeof(RectTransform), typeof(Image));
        _dragPointerBadge.transform.SetParent(_virtualCardHand, false);
        var dpRect = _dragPointerBadge.GetComponent<RectTransform>();
        dpRect.anchorMin = new Vector2(0.5f, 0f);
        dpRect.anchorMax = new Vector2(0.5f, 0f);
        dpRect.pivot = new Vector2(0.5f, 0.5f);
        dpRect.anchoredPosition = new Vector2(28f, 18f);
        dpRect.sizeDelta = new Vector2(96f, 26f);
        var dpImg = _dragPointerBadge.GetComponent<Image>();
        dpImg.color = new Color(0.10f, 0.12f, 0.16f, 0.92f);

        var dpOutline = _dragPointerBadge.AddComponent<Outline>();
        dpOutline.effectColor = new Color(1f, 0.85f, 0.3f, 0.95f);
        dpOutline.effectDistance = new Vector2(1.2f, -1.2f);

        var dpTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        dpTxtObj.transform.SetParent(_dragPointerBadge.transform, false);
        var dptRect = dpTxtObj.GetComponent<RectTransform>();
        dptRect.anchorMin = Vector2.zero;
        dptRect.anchorMax = Vector2.one;
        dptRect.offsetMin = Vector2.zero;
        dptRect.offsetMax = Vector2.zero;
        var dpTmp = dpTxtObj.GetComponent<TextMeshProUGUI>();
        dpTmp.text = "<color=#FFE880><b>터치 & 드래그</b></color>";
        dpTmp.fontSize = 12f;
        dpTmp.alignment = TextAlignmentOptions.Center;
        dpTmp.raycastTarget = false;
        if (fontAsset != null) dpTmp.font = fontAsset;
    }

    private GameObject CreateAuthenticCardVisual(
        Transform parent, string name,
        Sprite frameSprite, Sprite glowSprite, Sprite artSprite,
        string title, string desc, string uses,
        Vector2 anchoredPos, float angleZ, float scale,
        out CanvasGroup canvasGroup, out Image glowImg, out TextMeshProUGUI usesTmp)
    {
        // 인게임 UICardSlot(200x285)의 비율을 그대로 축소한 112x160 카드 슬롯
        var cardObj = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        cardObj.transform.SetParent(parent, false);
        var rect = cardObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = new Vector2(112f, 160f);
        rect.localRotation = Quaternion.Euler(0f, 0f, angleZ);
        rect.localScale = Vector3.one * scale;

        canvasGroup = cardObj.GetComponent<CanvasGroup>();
        canvasGroup.blocksRaycasts = false;

        var renewTheme = HRenewUIThemeAssets.Load();

        // 1. 선택 발광 테두리 (SelectionGlow)
        glowImg = null;
        if (glowSprite != null)
        {
            var glowObj = new GameObject("SelectionGlow", typeof(RectTransform), typeof(Image));
            glowObj.transform.SetParent(cardObj.transform, false);
            var gRect = glowObj.GetComponent<RectTransform>();
            gRect.anchorMin = Vector2.zero;
            gRect.anchorMax = Vector2.one;
            gRect.offsetMin = new Vector2(-12f, -12f);
            gRect.offsetMax = new Vector2(12f, 12f);
            glowImg = glowObj.GetComponent<Image>();
            glowImg.sprite = glowSprite;
            glowImg.color = new Color(1f, 0.88f, 0.35f, 0.85f);
            glowImg.raycastTarget = false;
        }

        // 2. 카드 프레임 (5_Renew UIPanelBase 통일)
        var frameObj = new GameObject("CardFrame", typeof(RectTransform), typeof(Image));
        frameObj.transform.SetParent(cardObj.transform, false);
        var fRect = frameObj.GetComponent<RectTransform>();
        fRect.anchorMin = Vector2.zero;
        fRect.anchorMax = Vector2.one;
        fRect.offsetMin = Vector2.zero;
        fRect.offsetMax = Vector2.zero;
        var fImg = frameObj.GetComponent<Image>();
        if (frameSprite != null)
        {
            fImg.sprite = frameSprite;
            fImg.type = Image.Type.Sliced;
            fImg.color = Color.white;
        }
        else
        {
            fImg.color = new Color(0.18f, 0.09f, 0.12f, 0.96f);
        }
        fImg.raycastTarget = false;

        // 2.5. 원형 메달리온 (R_Medallion)
        if (renewTheme != null && renewTheme.cardMedallion != null)
        {
            var medObj = new GameObject("R_Medallion", typeof(RectTransform), typeof(Image));
            medObj.transform.SetParent(cardObj.transform, false);
            var mRect = medObj.GetComponent<RectTransform>();
            mRect.anchorMin = new Vector2(0.5f, 0.72f);
            mRect.anchorMax = new Vector2(0.5f, 0.72f);
            mRect.sizeDelta = new Vector2(66f, 66f);
            var mImg = medObj.GetComponent<Image>();
            mImg.sprite = renewTheme.cardMedallion;
            mImg.preserveAspect = true;
            mImg.raycastTarget = false;
        }

        // 3. 카드 일러스트 영역 (CardArt)
        var artObj = new GameObject("CardArt", typeof(RectTransform), typeof(Image));
        artObj.transform.SetParent(cardObj.transform, false);
        var aRect = artObj.GetComponent<RectTransform>();
        aRect.anchorMin = new Vector2(0.5f, 0.72f);
        aRect.anchorMax = new Vector2(0.5f, 0.72f);
        aRect.anchoredPosition = Vector2.zero;
        aRect.sizeDelta = new Vector2(52f, 52f);
        var aImg = artObj.GetComponent<Image>();
        if (artSprite != null)
        {
            aImg.sprite = artSprite;
            aImg.color = Color.white;
            aImg.preserveAspect = true;
        }
        else
        {
            aImg.color = new Color(0.25f, 0.85f, 0.45f, 1f);
        }
        aImg.raycastTarget = false;

        // 4. 이름 리본 & 카드 이름 (R_NameRibbon + TitleText)
        if (renewTheme != null && renewTheme.questRibbon != null)
        {
            var ribObj = new GameObject("R_NameRibbon", typeof(RectTransform), typeof(Image));
            ribObj.transform.SetParent(cardObj.transform, false);
            var rbRect = ribObj.GetComponent<RectTransform>();
            rbRect.anchorMin = new Vector2(0.5f, 0.43f);
            rbRect.anchorMax = new Vector2(0.5f, 0.43f);
            rbRect.sizeDelta = new Vector2(106f, 22f);
            var rbImg = ribObj.GetComponent<Image>();
            rbImg.sprite = renewTheme.questRibbon;
            rbImg.type = Image.Type.Sliced;
            rbImg.raycastTarget = false;
        }

        var titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(cardObj.transform, false);
        var tRect = titleObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0.5f, 0.43f);
        tRect.anchorMax = new Vector2(0.5f, 0.43f);
        tRect.sizeDelta = new Vector2(88f, 19f);
        tRect.anchoredPosition = Vector2.zero;
        var tTmp = titleObj.GetComponent<TextMeshProUGUI>();
        tTmp.text = $"<b>{title}</b>";
        tTmp.fontSize = 10f;
        tTmp.alignment = TextAlignmentOptions.Center;
        tTmp.color = new Color(1f, 0.965f, 0.863f, 1f);
        tTmp.raycastTarget = false;
        if (fontAsset != null) tTmp.font = fontAsset;

        // 5. 설명 명판 & 효과 설명 (R_DescPlate + DescText)
        if (renewTheme != null && renewTheme.questRowBar != null)
        {
            var dpObj = new GameObject("R_DescPlate", typeof(RectTransform), typeof(Image));
            dpObj.transform.SetParent(cardObj.transform, false);
            var dpRect = dpObj.GetComponent<RectTransform>();
            dpRect.anchorMin = new Vector2(0.5f, 0.23f);
            dpRect.anchorMax = new Vector2(0.5f, 0.23f);
            dpRect.sizeDelta = new Vector2(96f, 34f);
            var dpImg = dpObj.GetComponent<Image>();
            dpImg.sprite = renewTheme.questRowBar;
            dpImg.type = Image.Type.Sliced;
            dpImg.raycastTarget = false;
        }

        var descObj = new GameObject("DescText", typeof(RectTransform), typeof(TextMeshProUGUI));
        descObj.transform.SetParent(cardObj.transform, false);
        var dRect = descObj.GetComponent<RectTransform>();
        dRect.anchorMin = new Vector2(0.5f, 0.23f);
        dRect.anchorMax = new Vector2(0.5f, 0.23f);
        dRect.sizeDelta = new Vector2(86f, 30f);
        dRect.anchoredPosition = Vector2.zero;
        var dTmp = descObj.GetComponent<TextMeshProUGUI>();
        dTmp.text = desc;
        dTmp.fontSize = 8f;
        dTmp.alignment = TextAlignmentOptions.Center;
        dTmp.color = new Color(0.941f, 0.894f, 0.804f, 1f);
        dTmp.raycastTarget = false;
        if (fontAsset != null) dTmp.font = fontAsset;

        // 6. 횟수 알약 & 남은 횟수 (R_UsesPill + UsesText)
        if (renewTheme != null && renewTheme.usesPill != null)
        {
            var upObj = new GameObject("R_UsesPill", typeof(RectTransform), typeof(Image));
            upObj.transform.SetParent(cardObj.transform, false);
            var upRect = upObj.GetComponent<RectTransform>();
            upRect.anchorMin = new Vector2(0.5f, 0.08f);
            upRect.anchorMax = new Vector2(0.5f, 0.08f);
            upRect.sizeDelta = new Vector2(44f, 14f);
            var upImg = upObj.GetComponent<Image>();
            upImg.sprite = renewTheme.usesPill;
            upImg.type = Image.Type.Sliced;
            upImg.raycastTarget = false;
        }

        var usesObj = new GameObject("UsesText", typeof(RectTransform), typeof(TextMeshProUGUI));
        usesObj.transform.SetParent(cardObj.transform, false);
        var uRect = usesObj.GetComponent<RectTransform>();
        uRect.anchorMin = new Vector2(0.5f, 0.08f);
        uRect.anchorMax = new Vector2(0.5f, 0.08f);
        uRect.sizeDelta = new Vector2(40f, 13f);
        uRect.anchoredPosition = Vector2.zero;
        usesTmp = usesObj.GetComponent<TextMeshProUGUI>();
        usesTmp.text = uses;
        usesTmp.fontSize = 8.5f;
        usesTmp.alignment = TextAlignmentOptions.Center;
        usesTmp.color = renewTheme != null && renewTheme.usesPill != null
            ? new Color(0.235f, 0.086f, 0.118f, 1f)
            : new Color(1f, 0.85f, 0.3f, 1f);
        usesTmp.raycastTarget = false;
        if (fontAsset != null) usesTmp.font = fontAsset;

        return cardObj;
    }

    private Image CreateVirtualKeyBox(GameObject parent, string name, string label, Vector2 pos, Vector2? size = null)
    {
        var box = new GameObject(name, typeof(RectTransform), typeof(Image));
        box.transform.SetParent(parent.transform, false);
        var rect = box.GetComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = size ?? new Vector2(46f, 46f);

        var img = box.GetComponent<Image>();
        img.color = new Color(0.15f, 0.18f, 0.25f, 0.85f);

        var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(box.transform, false);
        var tRect = txtObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;

        var tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.text = $"<b>{label}</b>";
        tmp.fontSize = 16f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = HDungeonUITheme.TextBody;
        if (fontAsset != null) tmp.font = fontAsset;

        return img;
    }

    private void BuildSubtitleBox(GameObject parent)
    {
        var subBox = new GameObject("SubtitleBox", typeof(RectTransform), typeof(Image));
        subBox.transform.SetParent(parent.transform, false);
        var sRect = subBox.GetComponent<RectTransform>();
        sRect.anchorMin = new Vector2(0.5f, 0f);
        sRect.anchorMax = new Vector2(0.5f, 0f);
        sRect.pivot = new Vector2(0.5f, 0f);
        sRect.anchoredPosition = new Vector2(0f, 68f);
        sRect.sizeDelta = new Vector2(940f, 118f);

        var sImg = subBox.GetComponent<Image>();
        HDungeonUITheme.StyleInset(sImg);

        // 오퍼레이터 포트레이트
        var portObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
        portObj.transform.SetParent(subBox.transform, false);
        var pRect = portObj.GetComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0f, 0.5f);
        pRect.anchorMax = new Vector2(0f, 0.5f);
        pRect.pivot = new Vector2(0f, 0.5f);
        pRect.anchoredPosition = new Vector2(16f, 0f);
        pRect.sizeDelta = new Vector2(88f, 88f);

        _portraitImage = portObj.GetComponent<Image>();
        _portraitImage.sprite = _spriteGuide;
        _portraitImage.preserveAspect = true;

        // 대사 텍스트
        var textObj = new GameObject("SubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(subBox.transform, false);
        var tRect = textObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = new Vector2(118f, 8f);
        tRect.offsetMax = new Vector2(-16f, -8f);

        _dialogueSubtitleText = textObj.GetComponent<TextMeshProUGUI>();
        _dialogueSubtitleText.fontSize = 17f;
        _dialogueSubtitleText.lineSpacing = 3f;
        _dialogueSubtitleText.alignment = TextAlignmentOptions.MidlineLeft;
        _dialogueSubtitleText.color = HDungeonUITheme.TextBody;
        _dialogueSubtitleText.enableWordWrapping = true;
        _dialogueSubtitleText.overflowMode = TextOverflowModes.Ellipsis;
        if (fontAsset != null) _dialogueSubtitleText.font = fontAsset;
    }

    private void BuildSideChapterArrows(GameObject parent)
    {
        _prevArrowBtn = CreateArrowBtn(
            parent, "Btn_Prev", "UI/Carousel/iconRounded_ArrowLeft", "<",
            new Vector2(-476f, -362f), () => OnClickPrev());
        _nextArrowBtn = CreateArrowBtn(
            parent, "Btn_Next", "UI/Carousel/iconRounded_ArrowRight", ">",
            new Vector2(476f, -362f), () => OnClickNext());
    }

    private GameObject CreateArrowBtn(
        GameObject parent, string name, string iconResourcePath, string fallbackText,
        Vector2 pos, Action onClick)
    {
        var btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        btnObj.transform.SetParent(parent.transform, false);
        var rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(68f, 96f);

        var img = btnObj.GetComponent<Image>();
        var theme = HRenewUIThemeAssets.Load();
        if (theme != null && theme.btnRoundBlank != null)
        {
            img.sprite = theme.btnRoundBlank;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }
        else
        {
            HDungeonUITheme.StyleButton(img, HDungeonUITheme.ButtonStyle.Secondary, 1.2f);
        }

        var btn = btnObj.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;

        var dBtn = btnObj.GetComponent<HDungeonUIButton>();
        btn.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            if (dBtn != null) dBtn.AnimateClick(onClick);
            else onClick?.Invoke();
        });

        Sprite arrowSprite = Resources.Load<Sprite>(iconResourcePath);
        if (arrowSprite != null)
        {
            var iconObj = new GameObject("ArrowIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(btnObj.transform, false);
            var iRect = iconObj.GetComponent<RectTransform>();
            iRect.anchorMin = new Vector2(0.5f, 0.5f);
            iRect.anchorMax = new Vector2(0.5f, 0.5f);
            iRect.sizeDelta = new Vector2(34f, 34f);
            var iImg = iconObj.GetComponent<Image>();
            iImg.sprite = arrowSprite;
            iImg.color = new Color(1f, 0.85f, 0.54f, 1f);
            iImg.preserveAspect = true;
            iImg.raycastTarget = false;
        }
        else
        {
            var tObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tObj.transform.SetParent(btnObj.transform, false);
            var tRect = tObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            var tmp = tObj.GetComponent<TextMeshProUGUI>();
            tmp.text = $"<b>{fallbackText}</b>";
            tmp.fontSize = 30f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = HDungeonUITheme.Gold;
            tmp.raycastTarget = false;
            if (fontAsset != null) tmp.font = fontAsset;
        }

        return btnObj;
    }

    private void BuildBottomControls(GameObject parent)
    {
        var barObj = new GameObject("BottomControls", typeof(RectTransform));
        barObj.transform.SetParent(parent.transform, false);
        var bRect = barObj.GetComponent<RectTransform>();
        bRect.anchorMin = new Vector2(0.5f, 0f);
        bRect.anchorMax = new Vector2(0.5f, 0f);
        bRect.pivot = new Vector2(0.5f, 0f);
        bRect.anchoredPosition = new Vector2(0f, 14f);
        bRect.sizeDelta = new Vector2(940f, 48f);

        // 1. [다시 보기] (좌측 정렬)
        CreateControlBtn(barObj, "Btn_Replay", "<b>다시 보기</b>",
            anchorMin: new Vector2(0f, 0.5f), anchorMax: new Vector2(0f, 0.5f), pivot: new Vector2(0f, 0.5f),
            pos: new Vector2(0f, 0f), size: new Vector2(150f, 44f),
            style: HDungeonUITheme.ButtonStyle.Secondary, onClick: () => OnClickReplay());

        // 2. [던전 출발!] (마지막 챕터 중앙 노출)
        _startDungeonBtn = CreateControlBtn(barObj, "Btn_Start", "<b>던전 출발!</b>",
            anchorMin: new Vector2(0.5f, 0.5f), anchorMax: new Vector2(0.5f, 0.5f), pivot: new Vector2(0.5f, 0.5f),
            pos: new Vector2(0f, 0f), size: new Vector2(210f, 46f),
            style: HDungeonUITheme.ButtonStyle.Primary, onClick: () => OnClickNext());
        _nextBtnText = _startDungeonBtn.GetComponentInChildren<TextMeshProUGUI>();
        _startDungeonBtn.SetActive(false);

        // 3. [건너뛰기] (우측 정렬)
        CreateControlBtn(barObj, "Btn_Skip", "<b>건너뛰기</b>",
            anchorMin: new Vector2(1f, 0.5f), anchorMax: new Vector2(1f, 0.5f), pivot: new Vector2(1f, 0.5f),
            pos: new Vector2(0f, 0f), size: new Vector2(150f, 44f),
            style: HDungeonUITheme.ButtonStyle.Danger, onClick: () => OnClickSkip());
    }

    private GameObject CreateControlBtn(GameObject parent, string name, string label,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size,
        HDungeonUITheme.ButtonStyle style, Action onClick)
    {
        var btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        btnObj.transform.SetParent(parent.transform, false);
        var rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;

        var img = btnObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(img, style, 1.2f);

        var btn = btnObj.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;

        var dBtn = btnObj.GetComponent<HDungeonUIButton>();
        btn.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            if (dBtn != null) dBtn.AnimateClick(onClick);
            else onClick?.Invoke();
        });

        var tObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(btnObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;

        var tmp = tObj.GetComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 17f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = HDungeonUITheme.Gold;
        tmp.raycastTarget = false;
        if (fontAsset != null) tmp.font = fontAsset;

        return btnObj;
    }

    // =========================================================================
    // 공개 API: 튜토리얼 비디오 가이드 팝업 실행
    // =========================================================================

    public static void ShowTutorial(Action onComplete = null)
    {
        // [리뉴얼] 씬에 리뉴얼 튜토리얼 창(PF_R_TutorialGuide)이 있으면 그걸 연다. 없으면(로비·4_GameScene 등) 기존 창
        if (HRenewTutorialGuide.Open(onComplete)) return;

        Instance.Open(onComplete);
    }

    public void Open(Action onComplete = null)
    {
        EnsureSpritesAndFont();
        if (_modalRoot == null) BuildUI();

        _onCompleteCallback = onComplete;
        IsTutorialActive = true;

        // 플레이어 캐릭터 일시정지 (Freeze)
        if (HPlatformerPlayer.I != null)
        {
            HPlatformerPlayer.I.SetFreeze(true);
        }

        // 3D 오프스크린 데모 스테이지 구축
        if (_stage == null)
        {
            _stage = HTutorialVideoStage.CreateStage();
        }

        if (_videoRawImage != null && _stage != null)
        {
            _videoRawImage.texture = _stage.renderTexture;
        }

        _modalRoot.SetActive(true);
        _modalGroup.blocksRaycasts = true;
        _windowRect.localScale = Vector3.one * 0.85f;

        _modalGroup.DOKill();
        _modalGroup.DOFade(1f, 0.25f).SetUpdate(true);
        _windowRect.DOKill();
        _windowRect.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetUpdate(true);

        SwitchToChapter(1);
    }

    public void SwitchToChapter(int chapter)
    {
        _currentChapter = Mathf.Clamp(chapter, 1, 3);

        // 1. 3D 스테이지 챕터 전환
        if (_stage != null)
        {
            _stage.SwitchChapter(_currentChapter);
        }

        // 2. 탭 UI 갱신
        for (int i = 0; i < 3; i++)
        {
            bool active = (i + 1 == _currentChapter);
            if (_tabBgs[i] != null)
            {
                _tabBgs[i].color = active ? new Color(0.42f, 0.32f, 0.18f, 1f) : new Color(0.18f, 0.14f, 0.11f, 0.9f);
            }
            if (_tabTexts[i] != null)
            {
                _tabTexts[i].color = active ? HDungeonUITheme.Gold : HDungeonUITheme.Muted;
            }
        }

        // 3. 자막 & 뱃지 갱신
        var info = Chapters[_currentChapter - 1];
        if (_chapterHeaderBadge != null)
        {
            _chapterHeaderBadge.text = $"<b>{info.headerTitle}</b>";
        }
        if (_dialogueSubtitleText != null)
        {
            _dialogueSubtitleText.text = info.subtitle;
        }

        // 4. 화살표 및 하단 시작 버튼 갱신
        if (_prevArrowBtn != null) _prevArrowBtn.SetActive(_currentChapter > 1);
        if (_nextArrowBtn != null) _nextArrowBtn.SetActive(_currentChapter < 3);
        if (_startDungeonBtn != null) _startDungeonBtn.SetActive(_currentChapter >= 3);
        if (_nextBtnText != null)
        {
            _nextBtnText.text = "<b>던전 출발!</b>";
        }

        // 5. 오버레이 활성화 제어 (챕터 1·2 모두 좌측 WASD + 우측 JUMP 표시)
        if (_inputOverlayChapter1 != null) _inputOverlayChapter1.SetActive(_currentChapter == 1 || _currentChapter == 2);
        if (_inputOverlayChapter2 != null) _inputOverlayChapter2.SetActive(_currentChapter == 1 || _currentChapter == 2);
        if (_inputOverlayChapter3 != null) _inputOverlayChapter3.SetActive(_currentChapter == 3);

        HSoundMng.PlayVoice($"Vo_Tut_Ch{_currentChapter}");
        _windowRect.DOPunchScale(Vector3.one * 0.02f, 0.15f, 1, 0.5f).SetUpdate(true);
    }

    private void UpdateInputOverlayVisuals(HTutorialGhostPuppet.EDemoKey activeKey, float progress)
    {
        Color activeColor = new Color(0.35f, 0.95f, 0.6f, 1f);
        Color climbColor = new Color(1.0f, 0.78f, 0.25f, 1f);
        Color normalColor = new Color(0.15f, 0.18f, 0.25f, 0.85f);

        // 챕터 1 & 2 공통: WASD 키패드 + SPACE/JUMP 버튼 연동
        if (_currentChapter == 1 || _currentChapter == 2)
        {
            if (_keyWImg != null) _keyWImg.color = activeKey == HTutorialGhostPuppet.EDemoKey.KeyW ? activeColor : normalColor;
            if (_keyAImg != null) _keyAImg.color = activeKey == HTutorialGhostPuppet.EDemoKey.KeyA ? activeColor : normalColor;
            if (_keySImg != null) _keySImg.color = activeKey == HTutorialGhostPuppet.EDemoKey.KeyS ? activeColor : normalColor;
            if (_keyDImg != null) _keyDImg.color = activeKey == HTutorialGhostPuppet.EDemoKey.KeyD ? activeColor : normalColor;

            bool isJumpOrClimb = activeKey == HTutorialGhostPuppet.EDemoKey.KeyJump ||
                                 activeKey == HTutorialGhostPuppet.EDemoKey.ClimbPrompt;
            if (_keyJumpImg != null)
            {
                _keyJumpImg.color = activeKey == HTutorialGhostPuppet.EDemoKey.ClimbPrompt
                    ? climbColor
                    : (isJumpOrClimb ? activeColor : normalColor);
            }

            if (_climbBadgeObj != null)
            {
                bool showClimb = (_currentChapter == 2) && (activeKey == HTutorialGhostPuppet.EDemoKey.ClimbPrompt);
                _climbBadgeObj.SetActive(showClimb);
            }
        }
        // 챕터 3: 실제 인게임 3장 부채꼴 카드 덱 & 특성 카드 드래그 배치 연출
        else if (_currentChapter == 3)
        {
            if (_virtualCardHand != null)
            {
                Vector2 baseSlotPos = new Vector2(0f, 60f);

                // 1) 드래그 시작 전 대기 (0.00 ~ 0.06)
                if (progress < 0.06f && activeKey != HTutorialGhostPuppet.EDemoKey.CardDenyDrag && activeKey != HTutorialGhostPuppet.EDemoKey.CardDrag)
                {
                    _virtualCardHand.gameObject.SetActive(true);
                    float lift = Mathf.Clamp01(progress / 0.06f) * 14f;
                    _virtualCardHand.anchoredPosition = baseSlotPos + new Vector2(0f, lift);
                    _virtualCardHand.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.04f, progress / 0.06f);

                    if (_virtualCardGroup != null) _virtualCardGroup.alpha = 1f;
                    if (_virtualCardGlow != null)
                    {
                        _virtualCardGlow.gameObject.SetActive(true);
                        _virtualCardGlow.color = Color.white;
                    }
                    if (_dragPointerBadge != null)
                    {
                        _dragPointerBadge.SetActive(true);
                        var dpTxt = _dragPointerBadge.GetComponentInChildren<TextMeshProUGUI>();
                        if (dpTxt != null) dpTxt.text = "<color=#FFE880><b>터치 & 드래그</b></color>";
                    }
                    if (_virtualCardUsesText != null)
                    {
                        _virtualCardUsesText.text = "남음: 1/1";
                        _virtualCardUsesText.color = new Color(1f, 0.85f, 0.3f, 1f);
                    }
                    if (_sideCardsGroup != null) _sideCardsGroup.alpha = 0.92f;
                }
                // 2) 움직이는 발판 위로 드래그 시 거부 (CardDenyDrag)
                else if (activeKey == HTutorialGhostPuppet.EDemoKey.CardDenyDrag)
                {
                    _virtualCardHand.gameObject.SetActive(true);
                    float denyT = Mathf.Clamp01((progress - 0.06f) / 0.11f);
                    float smoothT = Mathf.SmoothStep(0f, 1f, denyT);
                    Vector2 targetLocalPos = GetFallbackTargetLocalPos(_stage != null ? _stage.MovingPadWorldPos : Vector3.zero, new Vector2(180f, 190f));
                    Vector2 pos = Vector2.Lerp(baseSlotPos + new Vector2(0f, 14f), targetLocalPos, smoothT);
                    bool rejected = progress > 0.13f;
                    if (rejected) pos.x += Mathf.Sin(Time.unscaledTime * 34f) * 5f;
                    _virtualCardHand.anchoredPosition = pos;
                    _virtualCardHand.localScale = Vector3.one * Mathf.Lerp(1.04f, 0.86f, smoothT);
                    if (_virtualCardGroup != null) _virtualCardGroup.alpha = 0.74f;
                    if (_virtualCardGlow != null)
                    {
                        _virtualCardGlow.gameObject.SetActive(true);
                        _virtualCardGlow.color = rejected ? new Color(1f, 0.32f, 0.28f, 1f) : Color.white;
                    }
                    if (_dragPointerBadge != null)
                    {
                        _dragPointerBadge.SetActive(true);
                        var dpTxt = _dragPointerBadge.GetComponentInChildren<TextMeshProUGUI>();
                        if (dpTxt != null) dpTxt.text = rejected ? "<color=#FF7878><b>배치 불가!</b></color>" : "<color=#FFE880><b>터치 & 드래그</b></color>";
                    }
                    if (_sideCardsGroup != null) _sideCardsGroup.alpha = 0.78f;
                }
                // 3) 일반 발판 위로 이동 -> 배치 가능 하이라이트 (CardDrag)
                else if (activeKey == HTutorialGhostPuppet.EDemoKey.CardDrag)
                {
                    _virtualCardHand.gameObject.SetActive(true);
                    float dragT = Mathf.Clamp01((progress - 0.304f) / 0.12f);
                    float smoothT = Mathf.SmoothStep(0f, 1f, dragT);

                    Vector2 startDragPos = GetFallbackTargetLocalPos(_stage != null ? _stage.MovingPadWorldPos : Vector3.zero, new Vector2(180f, 190f));
                    Vector2 targetLocalPos = GetFallbackTargetLocalPos(_stage != null ? _stage.CardPadWorldPos : Vector3.zero, new Vector2(0f, 220f));

                    _virtualCardHand.anchoredPosition = Vector2.Lerp(startDragPos, targetLocalPos, smoothT);
                    _virtualCardHand.localScale = Vector3.one * 0.86f;

                    if (_virtualCardGroup != null)
                    {
                        _virtualCardGroup.alpha = dragT > 0.35f ? 0.58f : Mathf.Lerp(0.74f, 0.62f, dragT / 0.35f);
                    }
                    if (_virtualCardGlow != null)
                    {
                        _virtualCardGlow.gameObject.SetActive(true);
                        _virtualCardGlow.color = Color.white;
                    }
                    if (_dragPointerBadge != null)
                    {
                        _dragPointerBadge.SetActive(true);
                        var dpTxt = _dragPointerBadge.GetComponentInChildren<TextMeshProUGUI>();
                        if (dpTxt != null) dpTxt.text = "<color=#FFE880><b>터치 & 드래그</b></color>";
                    }
                    if (_sideCardsGroup != null) _sideCardsGroup.alpha = 0.75f;
                }
                // 3) 카드 드롭 직후 (CardDrop): 발판에 카드가 흡수되며 슬라임 발판으로 변하고, 손패 슬롯은 '소진' 상태로 복귀
                else if (activeKey == HTutorialGhostPuppet.EDemoKey.CardDrop)
                {
                    _virtualCardHand.gameObject.SetActive(true);
                    _virtualCardHand.anchoredPosition = baseSlotPos;
                    _virtualCardHand.localScale = Vector3.one * 0.88f;

                    if (_virtualCardGroup != null) _virtualCardGroup.alpha = 0.38f;
                    if (_virtualCardGlow != null) _virtualCardGlow.gameObject.SetActive(false);
                    if (_dragPointerBadge != null) _dragPointerBadge.SetActive(false);
                    if (_virtualCardUsesText != null)
                    {
                        _virtualCardUsesText.text = "소진";
                        _virtualCardUsesText.color = new Color(0.95f, 0.35f, 0.35f, 1f);
                    }
                    if (_sideCardsGroup != null) _sideCardsGroup.alpha = 0.45f;
                }
                // 4) 장착 완료 후 캐릭터가 달려가 슬라임 슈퍼 도약을 시연하는 구간: 시야를 가리지 않도록 하단 손패를 은은하게 축소·반투명 유지
                else
                {
                    _virtualCardHand.gameObject.SetActive(true);
                    _virtualCardHand.anchoredPosition = baseSlotPos;
                    _virtualCardHand.localScale = Vector3.one * 0.88f;

                    if (_virtualCardGroup != null) _virtualCardGroup.alpha = 0.32f;
                    if (_virtualCardGlow != null) _virtualCardGlow.gameObject.SetActive(false);
                    if (_dragPointerBadge != null) _dragPointerBadge.SetActive(false);
                    if (_virtualCardUsesText != null)
                    {
                        _virtualCardUsesText.text = "소진";
                        _virtualCardUsesText.color = new Color(0.95f, 0.35f, 0.35f, 1f);
                    }
                    if (_sideCardsGroup != null) _sideCardsGroup.alpha = 0.35f;
                }
            }
        }
    }

    private Vector2 GetFallbackTargetLocalPos(Vector3 worldPos, Vector2 fallback)
    {
        if (_stage == null || _stage.demoCamera == null || _videoRawImage == null) return fallback;
        Vector3 vp = _stage.demoCamera.WorldToViewportPoint(worldPos);
        if (vp.z <= 0f) return fallback;
        Rect rawRect = _videoRawImage.rectTransform.rect;
        float lx = (vp.x - 0.5f) * rawRect.width;
        float ly = vp.y * rawRect.height - 6f;
        return new Vector2(lx, Mathf.Clamp(ly, 110f, 380f));
    }

    private void OnClickPrev()
    {
        if (_currentChapter > 1)
        {
            SwitchToChapter(_currentChapter - 1);
        }
    }

    private void OnClickNext()
    {
        if (_currentChapter < 3)
        {
            SwitchToChapter(_currentChapter + 1);
        }
        else
        {
            CompleteAndClose();
        }
    }

    private void OnClickReplay()
    {
        SwitchToChapter(_currentChapter);
    }

    private void OnClickSkip()
    {
        CompleteAndClose();
    }

    private void CompleteAndClose()
    {
        HSoundMng.StopVoice();
        // 튜토리얼 완료 플래그 저장
        PlayerPrefs.SetInt("TutorialCompleted", 1);
        PlayerPrefs.Save();

        // 창 닫기 애니메이션
        _windowRect.DOKill();
        _windowRect.DOScale(0.88f, 0.2f).SetEase(Ease.InBack).SetUpdate(true);
        _modalGroup.DOKill();
        _modalGroup.DOFade(0f, 0.2f).SetUpdate(true).OnComplete(() =>
        {
            _modalRoot.SetActive(false);
            _modalGroup.blocksRaycasts = false;
            IsTutorialActive = false;

            // 3D 데모 스테이지 정리
            if (_stage != null)
            {
                _stage.Cleanup();
                _stage = null;
            }

            // 플레이어 동결 해제 (게임 재개)
            if (HPlatformerPlayer.I != null)
            {
                HPlatformerPlayer.I.SetFreeze(false);
            }

            // 완료 콜백 실행
            _onCompleteCallback?.Invoke();

            // 인게임 하단 토마스 응원 대화창 출력
            string nick = HClearRecordBoard.NickName;
            HRenewGuideDialogue.Show(
                $"{nick} 님, 기초 훈련을 모두 마쳤습니다. 이제 본격적으로 던전에 올라가 보겠습니다.",
                3.2f, false, "수습 기사 토마스", "Vo_Guide_TutFinish");
        });
    }
}
