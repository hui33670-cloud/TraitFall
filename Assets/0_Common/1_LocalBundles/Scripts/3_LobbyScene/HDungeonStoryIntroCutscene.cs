using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 게임 타이틀 진입 전 스토리를 인게임 5_Renew 다크-플럼/골드 톤과 통일해 보여주는 오프닝 시네마틱 컷씬.
/// - 각 막의 간결한 2줄 자막 + 수습 기사 토마스 음성(Vo_Intro_Act1~4) + 효과음(Intro_*) 자동 재생
/// - HRenewUIThemeAssets / HDungeonUITheme(UIPanelBase, Quest_Ribbon, Quest_RowBar, Card_Medallion 등) 통일 적용
/// </summary>
public class HDungeonStoryIntroCutscene : MonoBehaviour
{
    private static HDungeonStoryIntroCutscene _instance;
    public static HDungeonStoryIntroCutscene Instance => _instance;
    public static bool IsPlaying => _instance != null && _instance._isPlaying;

    [Header("[폰트 에셋]")]
    public TMP_FontAsset fontAsset;

    private Canvas _canvas;
    private CanvasGroup _canvasGroup;
    private GraphicRaycaster _raycaster;

    // 비주얼 무대 요소 (상단~중앙)
    private RectTransform _visualStageContainer;
    private GameObject _act1Stage;
    private GameObject _act2Stage;
    private GameObject _act3Stage;
    private GameObject _act4Stage;
    private TextMeshProUGUI _stageBannerText;

    private readonly List<RectTransform> _speedLines = new List<RectTransform>();
    private RectTransform _act2FallingHero;
    private RectTransform _act1Grimoire;
    private RectTransform _act3Platform;
    private GameObject _act4CardsContainer;

    // 하단 시네마틱 나레이션 자막 바
    private RectTransform _bottomNarrationBar;
    private Image _narrationPortraitImg;
    private TextMeshProUGUI _narrationSpeakerTag;
    private TextMeshProUGUI _narrationSubtitleText;
    private TextMeshProUGUI _pageDotsText;
    private Button _nextButton;
    private TextMeshProUGUI _nextBtnText;
    private Button _skipButton;

    // 테마 & 스프라이트 캐시
    private HRenewUIThemeAssets _theme;
    private Sprite _spriteGuide;
    private Sprite _spriteSurprised;
    private Sprite _spriteGlowFallback;
    private Sprite _spriteDungeonBg;
    private Sprite _spriteTitleBg;

    private bool _isPlaying = false;
    private int _currentSlideIndex = 0;
    private Coroutine _typewriterRoutine;
    private bool _isTyping = false;
    private Action _onCompleteCallback;

    public struct StorySlide
    {
        public string episodeTag;
        public string episodeTitle;
        public string speaker;
        public string fullText;
        public int actNumber; // 1 ~ 4
        public bool triggerShake;
        public string soundCue;
        public string voiceCue;
    }

    private static readonly StorySlide[] Slides = new StorySlide[]
    {
        new StorySlide
        {
            actNumber = 1,
            episodeTag = "EPISODE 01",
            episodeTitle = "왕실 서고의 금기",
            speaker = "수습 기사 토마스",
            fullText = "왕실 서고 깊은 곳에서 봉인되어 있던 고대 마법서를 발견했습니다.\n조심스레 손을 뻗은 그 순간, 눈부신 마력의 빛이 서고를 가득 채웠습니다.",
            triggerShake = false,
            soundCue = "Intro_BookOpen",
            voiceCue = "Vo_Intro_Act1"
        },
        new StorySlide
        {
            actNumber = 2,
            episodeTag = "EPISODE 02",
            episodeTitle = "끝없는 심연으로의 추락",
            speaker = "수습 기사 토마스",
            fullText = "거센 마력의 소용돌이와 함께 발밑의 바닥이 무너져 내렸고,\n저는 아득한 심연의 지하 미궁으로 끝없이 추락하고 말았습니다.",
            triggerShake = true,
            soundCue = "Intro_AbyssFall",
            voiceCue = "Vo_Intro_Act2"
        },
        new StorySlide
        {
            actNumber = 3,
            episodeTag = "EPISODE 03",
            episodeTitle = "아득한 심연의 미궁",
            speaker = "수습 기사 토마스",
            fullText = "정신을 차려보니 차가운 절벽과 함정으로 둘러싸인 낯선 던전이었습니다.\n막막했지만, 수습 기사로서 이대로 주저앉을 수는 없었습니다.",
            triggerShake = false,
            soundCue = "Intro_CrashLand",
            voiceCue = "Vo_Intro_Act3"
        },
        new StorySlide
        {
            actNumber = 4,
            episodeTag = "EPISODE 04",
            episodeTitle = "차원 너머의 지휘관님",
            speaker = "수습 기사 토마스",
            fullText = "바로 그때, 마법서가 은은한 빛을 내며 차원 너머의 {PLAYER} 님과 저를 이어주었습니다.\n{PLAYER} 님의 특성 카드로 제게 길을 열어주십시오. 함께라면 이 미궁을 반드시 빠져나갈 수 있습니다.",
            triggerShake = false,
            soundCue = "Intro_CardAwaken",
            voiceCue = "Vo_Intro_Act4"
        }
    };

    /// <summary>
    /// 외부에서 정적 호출로 스토리 컷씬을 실행합니다.
    /// </summary>
    public static void ShowCutscene(Action onComplete = null)
    {
        if (_instance == null)
        {
            var existing = FindFirstObjectByType<HDungeonStoryIntroCutscene>(FindObjectsInactive.Include);
            if (existing != null)
            {
                _instance = existing;
            }
            else
            {
                var go = new GameObject("[HDungeonStoryIntroCutscene]");
                _instance = go.AddComponent<HDungeonStoryIntroCutscene>();
            }
        }

        if (!_instance.gameObject.activeSelf)
            _instance.gameObject.SetActive(true);

        _instance._onCompleteCallback = onComplete;
        _instance.StartCutscene();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);

        EnsureSpritesAndFont();
        if (_narrationSubtitleText == null)
        {
            BuildCutsceneUI();
        }
    }

    private void OnEnable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (scene.name != "3_LobbyScene")
        {
            if (_isPlaying) FinishCutscene();
            if (_canvas != null) _canvas.enabled = false;
            gameObject.SetActive(false);
            return;
        }

        if (_narrationSubtitleText == null)
        {
            BuildCutsceneUI();
        }
    }

    private void EnsureSpritesAndFont()
    {
        if (fontAsset == null)
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (fontAsset == null)
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");

        _theme = HRenewUIThemeAssets.Load();

        if (_spriteGuide == null)
            _spriteGuide = Resources.Load<Sprite>("UI/Character_Portrait_Guide");
        if (_spriteSurprised == null)
            _spriteSurprised = Resources.Load<Sprite>("UI/Character_Portrait_Surprised");
        if (_spriteGlowFallback == null)
            _spriteGlowFallback = Resources.Load<Sprite>("UI/card_selected_glow");
        if (_spriteDungeonBg == null)
            _spriteDungeonBg = Resources.Load<Sprite>("UI/bg_dungeon_stages");
        if (_spriteTitleBg == null)
            _spriteTitleBg = Resources.Load<Sprite>("UI/bg_dungeon_title");
    }

    private void BuildCutsceneUI()
    {
        gameObject.hideFlags = HideFlags.DontSave;

        // 1. Root Canvas
        _canvas = gameObject.GetComponent<Canvas>();
        if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 950;

        var scaler = gameObject.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _raycaster = gameObject.GetComponent<GraphicRaycaster>();
        if (_raycaster == null) _raycaster = gameObject.AddComponent<GraphicRaycaster>();

        _canvasGroup = gameObject.GetComponent<CanvasGroup>();
        if (_canvasGroup == null) _raycaster = _raycaster ?? gameObject.AddComponent<GraphicRaycaster>();
        if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        _canvasGroup.alpha = 0f;
        _canvasGroup.blocksRaycasts = false;
        _canvas.enabled = false;

        // 2. 전체 화면 다크 플럼/던전 배경 (화면 클릭 시 다음 슬라이드 진행)
        var bgObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        bgObj.transform.SetParent(transform, false);
        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        var bgImg = bgObj.GetComponent<Image>();
        if (_spriteTitleBg != null)
        {
            bgImg.sprite = _spriteTitleBg;
            bgImg.preserveAspect = false;
            bgImg.color = new Color(0.18f, 0.12f, 0.14f, 1f);
        }
        else
        {
            bgImg.color = new Color(0.06f, 0.04f, 0.05f, 1f);
        }

        // 따뜻한 다크 플럼 딤 오버레이
        var tintObj = new GameObject("BackdropDim", typeof(RectTransform), typeof(Image));
        tintObj.transform.SetParent(bgObj.transform, false);
        var tintRect = tintObj.GetComponent<RectTransform>();
        tintRect.anchorMin = Vector2.zero;
        tintRect.anchorMax = Vector2.one;
        tintRect.offsetMin = Vector2.zero;
        tintRect.offsetMax = Vector2.zero;
        var tintImg = tintObj.GetComponent<Image>();
        tintImg.color = new Color(0.045f, 0.030f, 0.040f, 0.72f);
        tintImg.raycastTarget = false;

        var backdropBtn = bgObj.GetComponent<Button>();
        backdropBtn.transition = Selectable.Transition.None;
        backdropBtn.onClick.AddListener(OnNextButtonClicked);

        // 3. 노치/펀치홀 대응 SafeArea 컨테이너
        var safeObj = new GameObject("SafeAreaPanel", typeof(RectTransform), typeof(Crystal.SafeArea));
        safeObj.transform.SetParent(bgObj.transform, false);
        var safeRect = safeObj.GetComponent<RectTransform>();
        safeRect.anchorMin = Vector2.zero;
        safeRect.anchorMax = Vector2.one;
        safeRect.offsetMin = Vector2.zero;
        safeRect.offsetMax = Vector2.zero;

        // 4. 비주얼 스토리북 무대 프레임 (SafeArea 상단~중앙)
        BuildVisualStage(safeObj.transform);

        // 5. 하단 나레이션 자막 바 (5_Renew UIPanelBase + 토마스 초상화 + 메달리온)
        BuildBottomNarrationBar(safeObj.transform);

        // 6. 우상단 건너뛰기 버튼 (Quest_RowBar)
        BuildSkipButton(safeObj.transform);

        // 무대 내부 장식이 전체 터치를 가로막지 않도록 raycastTarget 일괄 비활성화
        if (_visualStageContainer != null)
        {
            foreach (var img in _visualStageContainer.GetComponentsInChildren<Image>(true))
                img.raycastTarget = false;
            foreach (var tmp in _visualStageContainer.GetComponentsInChildren<TextMeshProUGUI>(true))
                tmp.raycastTarget = false;
        }

        if (_bottomNarrationBar != null)
        {
            foreach (var tmp in _bottomNarrationBar.GetComponentsInChildren<TextMeshProUGUI>(true))
                tmp.raycastTarget = false;
            if (_narrationPortraitImg != null) _narrationPortraitImg.raycastTarget = false;
        }
    }

    // =========================================================================
    // 비주얼 무대 프레임 & 각 막(ACT 1~4) 연출
    // =========================================================================
    private void BuildVisualStage(Transform parent)
    {
        var frameObj = new GameObject("VisualStageFrame", typeof(RectTransform), typeof(Image));
        frameObj.transform.SetParent(parent, false);
        var frameRect = frameObj.GetComponent<RectTransform>();
        frameRect.anchorMin = new Vector2(0.035f, 0.255f);
        frameRect.anchorMax = new Vector2(0.965f, 0.935f);
        frameRect.offsetMin = Vector2.zero;
        frameRect.offsetMax = Vector2.zero;
        HDungeonUITheme.StylePanel(frameObj.GetComponent<Image>(), 1.0f);

        // 내부 마스크 뷰포트 (일체가 테두리 밖으로 삐져나오지 않음)
        var stageObj = new GameObject("VisualStageContainer", typeof(RectTransform), typeof(RectMask2D));
        stageObj.transform.SetParent(frameObj.transform, false);
        _visualStageContainer = stageObj.GetComponent<RectTransform>();
        _visualStageContainer.anchorMin = Vector2.zero;
        _visualStageContainer.anchorMax = Vector2.one;
        _visualStageContainer.offsetMin = new Vector2(10f, 10f);
        _visualStageContainer.offsetMax = new Vector2(-10f, -10f);

        BuildAct1Stage(_visualStageContainer);
        BuildAct2Stage(_visualStageContainer);
        BuildAct3Stage(_visualStageContainer);
        BuildAct4Stage(_visualStageContainer);

        // 상단 중앙 에피소드 리본 배너 (Quest_Ribbon 통일 스타일)
        var bannerObj = new GameObject("EpisodeRibbonBanner", typeof(RectTransform), typeof(Image));
        bannerObj.transform.SetParent(frameObj.transform, false);
        var bRect = bannerObj.GetComponent<RectTransform>();
        bRect.anchorMin = new Vector2(0.5f, 1f);
        bRect.anchorMax = new Vector2(0.5f, 1f);
        bRect.pivot = new Vector2(0.5f, 0.5f);
        bRect.anchoredPosition = new Vector2(0f, -4f);
        bRect.sizeDelta = new Vector2(620f, 58f);

        var bannerImg = bannerObj.GetComponent<Image>();
        HDungeonUITheme.StyleHeader(bannerImg, 1.15f);
        bannerImg.raycastTarget = false;

        var bTextObj = new GameObject("BannerText", typeof(RectTransform), typeof(TextMeshProUGUI));
        bTextObj.transform.SetParent(bannerObj.transform, false);
        var btRect = bTextObj.GetComponent<RectTransform>();
        btRect.anchorMin = Vector2.zero;
        btRect.anchorMax = Vector2.one;
        btRect.offsetMin = new Vector2(28f, 4f);
        btRect.offsetMax = new Vector2(-28f, -4f);

        _stageBannerText = bTextObj.GetComponent<TextMeshProUGUI>();
        _stageBannerText.font = fontAsset;
        _stageBannerText.fontSize = 23f;
        _stageBannerText.fontStyle = FontStyles.Bold;
        _stageBannerText.alignment = TextAlignmentOptions.Center;
        _stageBannerText.color = HDungeonUITheme.Gold;
        _stageBannerText.raycastTarget = false;
        _stageBannerText.text = "";
    }

    private Image CreateStageBackgroundTint(Transform parent, string objName, Color tint, bool useDungeonArt = false)
    {
        var amb = new GameObject(objName, typeof(RectTransform), typeof(Image));
        amb.transform.SetParent(parent, false);
        var ambRect = amb.GetComponent<RectTransform>();
        ambRect.anchorMin = Vector2.zero;
        ambRect.anchorMax = Vector2.one;
        ambRect.offsetMin = Vector2.zero;
        ambRect.offsetMax = Vector2.zero;
        var img = amb.GetComponent<Image>();
        if (useDungeonArt && _spriteDungeonBg != null)
        {
            img.sprite = _spriteDungeonBg;
            img.preserveAspect = false;
        }
        img.color = tint;
        return img;
    }

    private Sprite GlowSprite => _theme != null && _theme.cardHoverGlow != null ? _theme.cardHoverGlow : _spriteGlowFallback;

    private void BuildAct1Stage(Transform parent)
    {
        _act1Stage = new GameObject("Act1_Stage", typeof(RectTransform));
        _act1Stage.transform.SetParent(parent, false);
        var rect = _act1Stage.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // 왕실 서고 촛불/플럼 엠비언트
        CreateStageBackgroundTint(_act1Stage.transform, "LibraryBackdrop", new Color(0.32f, 0.20f, 0.22f, 0.58f), true);
        CreateStageBackgroundTint(_act1Stage.transform, "LibraryWarmWash", new Color(0.08f, 0.045f, 0.08f, 0.65f));

        // 좌측: 수습 기사 토마스
        var heroObj = new GameObject("Hero_Knight", typeof(RectTransform), typeof(Image));
        heroObj.transform.SetParent(_act1Stage.transform, false);
        var hRect = heroObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.30f, 0.02f);
        hRect.anchorMax = new Vector2(0.30f, 0.02f);
        hRect.pivot = new Vector2(0.5f, 0f);
        hRect.sizeDelta = new Vector2(410f, 520f);
        var heroImg = heroObj.GetComponent<Image>();
        heroImg.sprite = _spriteGuide;
        heroImg.preserveAspect = true;

        // 우측: 허공에 부유하는 황금빛 고대 마법서
        var bookContainer = new GameObject("FloatingGrimoire", typeof(RectTransform));
        bookContainer.transform.SetParent(_act1Stage.transform, false);
        _act1Grimoire = bookContainer.GetComponent<RectTransform>();
        _act1Grimoire.anchorMin = new Vector2(0.67f, 0.48f);
        _act1Grimoire.anchorMax = new Vector2(0.67f, 0.48f);
        _act1Grimoire.pivot = new Vector2(0.5f, 0.5f);
        _act1Grimoire.sizeDelta = new Vector2(260f, 330f);

        // 마법서 뒤편 황금/자주 아우라 광륜
        var auraObj = new GameObject("AuraGlow", typeof(RectTransform), typeof(Image));
        auraObj.transform.SetParent(bookContainer.transform, false);
        var auraRect = auraObj.GetComponent<RectTransform>();
        auraRect.anchorMin = new Vector2(0.5f, 0.5f);
        auraRect.anchorMax = new Vector2(0.5f, 0.5f);
        auraRect.pivot = new Vector2(0.5f, 0.5f);
        auraRect.sizeDelta = new Vector2(440f, 440f);
        var auraImg = auraObj.GetComponent<Image>();
        if (GlowSprite != null) auraImg.sprite = GlowSprite;
        auraImg.color = new Color(0.95f, 0.72f, 0.28f, 0.72f);
        auraObj.transform.DOScale(1.14f, 1.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);

        // 마법서 표지 (UIPanelBase 통일 프레임)
        var bookObj = new GameObject("BookCover", typeof(RectTransform), typeof(Image));
        bookObj.transform.SetParent(bookContainer.transform, false);
        var bRect = bookObj.GetComponent<RectTransform>();
        bRect.anchorMin = Vector2.zero;
        bRect.anchorMax = Vector2.one;
        bRect.offsetMin = Vector2.zero;
        bRect.offsetMax = Vector2.zero;
        HDungeonUITheme.StylePanel(bookObj.GetComponent<Image>(), 1.25f);

        // 마법서 중앙 메달리온 + 별 인장
        if (_theme != null && _theme.cardMedallion != null)
        {
            var medObj = new GameObject("SealMedallion", typeof(RectTransform), typeof(Image));
            medObj.transform.SetParent(bookObj.transform, false);
            var mRect = medObj.GetComponent<RectTransform>();
            mRect.anchorMin = new Vector2(0.5f, 0.58f);
            mRect.anchorMax = new Vector2(0.5f, 0.58f);
            mRect.pivot = new Vector2(0.5f, 0.5f);
            mRect.sizeDelta = new Vector2(140f, 140f);
            var mImg = medObj.GetComponent<Image>();
            mImg.sprite = _theme.cardMedallion;
            mImg.preserveAspect = true;

            if (_theme.starGold != null)
            {
                var starObj = new GameObject("SealStar", typeof(RectTransform), typeof(Image));
                starObj.transform.SetParent(medObj.transform, false);
                var sRect = starObj.GetComponent<RectTransform>();
                sRect.anchorMin = new Vector2(0.5f, 0.5f);
                sRect.anchorMax = new Vector2(0.5f, 0.5f);
                sRect.pivot = new Vector2(0.5f, 0.5f);
                sRect.sizeDelta = new Vector2(68f, 68f);
                var sImg = starObj.GetComponent<Image>();
                sImg.sprite = _theme.starGold;
                sImg.preserveAspect = true;
            }
        }

        // 마법서 하단 금빛 칭호 라벨
        var sealText = new GameObject("SealText", typeof(RectTransform), typeof(TextMeshProUGUI));
        sealText.transform.SetParent(bookObj.transform, false);
        var stRect = sealText.GetComponent<RectTransform>();
        stRect.anchorMin = new Vector2(0.08f, 0.08f);
        stRect.anchorMax = new Vector2(0.92f, 0.34f);
        stRect.offsetMin = Vector2.zero;
        stRect.offsetMax = Vector2.zero;
        var st = sealText.GetComponent<TextMeshProUGUI>();
        st.font = fontAsset;
        st.fontSize = 21f;
        st.fontStyle = FontStyles.Bold;
        st.alignment = TextAlignmentOptions.Center;
        st.color = HDungeonUITheme.Gold;
        st.text = "ANCIENT GRIMOIRE\n<size=80%><color=#FFB35C>고대 마법서</color></size>";

        _act1Grimoire.DOAnchorPosY(_act1Grimoire.anchoredPosition.y + 14f, 2.0f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
    }

    private void BuildAct2Stage(Transform parent)
    {
        _act2Stage = new GameObject("Act2_Stage", typeof(RectTransform));
        _act2Stage.transform.SetParent(parent, false);
        var rect = _act2Stage.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // 따뜻한 심연의 불길/균열 배경
        CreateStageBackgroundTint(_act2Stage.transform, "AbyssAmbient", new Color(0.16f, 0.05f, 0.065f, 0.94f));

        // 하단에서 피어오르는 용암 심연 광채
        if (GlowSprite != null)
        {
            var lavaGlow = new GameObject("AbyssEmberGlow", typeof(RectTransform), typeof(Image));
            lavaGlow.transform.SetParent(_act2Stage.transform, false);
            var lgRect = lavaGlow.GetComponent<RectTransform>();
            lgRect.anchorMin = new Vector2(0.5f, 0f);
            lgRect.anchorMax = new Vector2(0.5f, 0f);
            lgRect.pivot = new Vector2(0.5f, 0.35f);
            lgRect.sizeDelta = new Vector2(1200f, 520f);
            var lgImg = lavaGlow.GetComponent<Image>();
            lgImg.sprite = GlowSprite;
            lgImg.color = new Color(1.0f, 0.42f, 0.16f, 0.55f);
        }

        // 상승하는 주황/금빛 속도선 (추락 속도감)
        float[] xPositions = new float[] { -640f, -420f, -210f, 0f, 210f, 420f, 640f };
        for (int i = 0; i < xPositions.Length; i++)
        {
            var lineObj = new GameObject($"SpeedLine_{i}", typeof(RectTransform), typeof(Image));
            lineObj.transform.SetParent(_act2Stage.transform, false);
            var lRect = lineObj.GetComponent<RectTransform>();
            lRect.anchorMin = new Vector2(0.5f, 0.5f);
            lRect.anchorMax = new Vector2(0.5f, 0.5f);
            lRect.pivot = new Vector2(0.5f, 0.5f);
            lRect.anchoredPosition = new Vector2(xPositions[i], UnityEngine.Random.Range(-200f, 200f));
            lRect.sizeDelta = new Vector2(UnityEngine.Random.Range(3f, 6f), UnityEngine.Random.Range(180f, 360f));
            var lImg = lineObj.GetComponent<Image>();
            lImg.color = new Color(1.0f, 0.62f, 0.28f, 0.42f);
            _speedLines.Add(lRect);
        }

        // 중앙: 당황하며 추락하는 토마스
        var heroObj = new GameObject("FallingHero", typeof(RectTransform), typeof(Image));
        heroObj.transform.SetParent(_act2Stage.transform, false);
        _act2FallingHero = heroObj.GetComponent<RectTransform>();
        _act2FallingHero.anchorMin = new Vector2(0.5f, 0.45f);
        _act2FallingHero.anchorMax = new Vector2(0.5f, 0.45f);
        _act2FallingHero.pivot = new Vector2(0.5f, 0.5f);
        _act2FallingHero.sizeDelta = new Vector2(400f, 510f);
        _act2FallingHero.localRotation = Quaternion.Euler(0f, 0f, -14f);

        var heroImg = heroObj.GetComponent<Image>();
        heroImg.sprite = _spriteSurprised;
        heroImg.preserveAspect = true;

        _act2FallingHero.DORotate(new Vector3(0f, 0f, 15f), 0.35f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        _act2FallingHero.DOAnchorPosY(_act2FallingHero.anchoredPosition.y + 22f, 0.4f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
    }

    private void BuildAct3Stage(Transform parent)
    {
        _act3Stage = new GameObject("Act3_Stage", typeof(RectTransform));
        _act3Stage.transform.SetParent(parent, false);
        var rect = _act3Stage.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // 던전 배경 일러스트 (따뜻한 횃불/플럼 톤)
        CreateStageBackgroundTint(_act3Stage.transform, "DungeonBg", new Color(0.45f, 0.32f, 0.28f, 0.74f), true);
        CreateStageBackgroundTint(_act3Stage.transform, "DungeonWarmOverlay", new Color(0.08f, 0.05f, 0.07f, 0.42f));

        // 우상단: 아득히 높은 곳에 떠 있는 목표 발판 실루엣 + 황금 별 비콘 (시각적 스토리텔링)
        CreateDistantHighPlatform(_act3Stage.transform, new Vector2(0.76f, 0.54f), new Vector2(180f, 34f), showBeacon: false);
        CreateDistantHighPlatform(_act3Stage.transform, new Vector2(0.84f, 0.74f), new Vector2(210f, 38f), showBeacon: true);

        // 중앙 좌측: 부유 발판 위에서 높은 탑을 바라보는 토마스
        var platObj = new GameObject("FloatingPlatform", typeof(RectTransform), typeof(Image));
        platObj.transform.SetParent(_act3Stage.transform, false);
        _act3Platform = platObj.GetComponent<RectTransform>();
        _act3Platform.anchorMin = new Vector2(0.42f, 0.12f);
        _act3Platform.anchorMax = new Vector2(0.42f, 0.12f);
        _act3Platform.pivot = new Vector2(0.5f, 0f);
        _act3Platform.sizeDelta = new Vector2(520f, 64f);
        HDungeonUITheme.StyleButton(platObj.GetComponent<Image>(), HDungeonUITheme.ButtonStyle.Secondary, 1.25f);

        // 발판 상단 횃불 골드 림 라인
        var rimLine = new GameObject("GoldRimGlow", typeof(RectTransform), typeof(Image));
        rimLine.transform.SetParent(platObj.transform, false);
        var rlRect = rimLine.GetComponent<RectTransform>();
        rlRect.anchorMin = new Vector2(0.03f, 1f);
        rlRect.anchorMax = new Vector2(0.97f, 1f);
        rlRect.pivot = new Vector2(0.5f, 1f);
        rlRect.sizeDelta = new Vector2(0f, 4f);
        rimLine.GetComponent<Image>().color = HDungeonUITheme.EmberLight;

        var heroObj = new GameObject("StandingHero", typeof(RectTransform), typeof(Image));
        heroObj.transform.SetParent(platObj.transform, false);
        var hRect = heroObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.5f, 1f);
        hRect.anchorMax = new Vector2(0.5f, 1f);
        hRect.pivot = new Vector2(0.5f, 0f);
        hRect.anchoredPosition = new Vector2(0f, -6f);
        hRect.sizeDelta = new Vector2(350f, 460f);

        var heroImg = heroObj.GetComponent<Image>();
        heroImg.sprite = _spriteGuide;
        heroImg.preserveAspect = true;

        _act3Platform.DOAnchorPosY(_act3Platform.anchoredPosition.y + 12f, 2.2f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
    }

    private void CreateDistantHighPlatform(Transform parent, Vector2 anchor, Vector2 size, bool showBeacon)
    {
        var platObj = new GameObject("DistantPlatform", typeof(RectTransform), typeof(Image));
        platObj.transform.SetParent(parent, false);
        var pRect = platObj.GetComponent<RectTransform>();
        pRect.anchorMin = anchor;
        pRect.anchorMax = anchor;
        pRect.pivot = new Vector2(0.5f, 0.5f);
        pRect.sizeDelta = size;
        var pImg = platObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(pImg, HDungeonUITheme.ButtonStyle.Secondary, 1.5f);
        pImg.color = new Color(0.85f, 0.78f, 0.82f, 0.75f);

        if (showBeacon && _theme != null && _theme.starGold != null)
        {
            var starObj = new GameObject("GoalBeaconStar", typeof(RectTransform), typeof(Image));
            starObj.transform.SetParent(platObj.transform, false);
            var sRect = starObj.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0.5f, 1f);
            sRect.anchorMax = new Vector2(0.5f, 1f);
            sRect.pivot = new Vector2(0.5f, 0f);
            sRect.anchoredPosition = new Vector2(0f, 10f);
            sRect.sizeDelta = new Vector2(54f, 54f);
            var sImg = starObj.GetComponent<Image>();
            sImg.sprite = _theme.starGold;
            sImg.preserveAspect = true;
            starObj.transform.DOScale(1.18f, 1.2f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        }
    }

    private void BuildAct4Stage(Transform parent)
    {
        _act4Stage = new GameObject("Act4_Stage", typeof(RectTransform));
        _act4Stage.transform.SetParent(parent, false);
        var rect = _act4Stage.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // 황금빛 다크-플럼 각성 배경
        CreateStageBackgroundTint(_act4Stage.transform, "AwakenBackdrop", new Color(0.28f, 0.18f, 0.24f, 0.55f), true);
        CreateStageBackgroundTint(_act4Stage.transform, "MagicAmbient", new Color(0.08f, 0.05f, 0.08f, 0.72f));

        // 좌측: 손을 뻗어 지휘관과 연결된 토마스
        var heroObj = new GameObject("ResolvedHero", typeof(RectTransform), typeof(Image));
        heroObj.transform.SetParent(_act4Stage.transform, false);
        var hRect = heroObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.26f, 0.02f);
        hRect.anchorMax = new Vector2(0.26f, 0.02f);
        hRect.pivot = new Vector2(0.5f, 0f);
        hRect.sizeDelta = new Vector2(380f, 500f);
        var heroImg = heroObj.GetComponent<Image>();
        heroImg.sprite = _spriteGuide;
        heroImg.preserveAspect = true;

        // 우측: 5_Renew 카드 스타일과 통일된 3대 핵심 특성 카드 팬
        _act4CardsContainer = new GameObject("MagicalCardsFan", typeof(RectTransform));
        _act4CardsContainer.transform.SetParent(_act4Stage.transform, false);
        var cfRect = _act4CardsContainer.GetComponent<RectTransform>();
        cfRect.anchorMin = new Vector2(0.65f, 0.46f);
        cfRect.anchorMax = new Vector2(0.65f, 0.46f);
        cfRect.pivot = new Vector2(0.5f, 0.5f);
        cfRect.sizeDelta = new Vector2(580f, 280f);

        // 카드 뒤 황금빛 연결 오라
        if (GlowSprite != null)
        {
            var fanGlow = new GameObject("CardsAuraGlow", typeof(RectTransform), typeof(Image));
            fanGlow.transform.SetParent(_act4CardsContainer.transform, false);
            var fgRect = fanGlow.GetComponent<RectTransform>();
            fgRect.anchorMin = new Vector2(0.5f, 0.5f);
            fgRect.anchorMax = new Vector2(0.5f, 0.5f);
            fgRect.pivot = new Vector2(0.5f, 0.5f);
            fgRect.sizeDelta = new Vector2(640f, 360f);
            var fgImg = fanGlow.GetComponent<Image>();
            fgImg.sprite = GlowSprite;
            fgImg.color = new Color(1.0f, 0.78f, 0.30f, 0.45f);
        }

        (string cardId, string label, Color glowColor)[] cardDefs = new (string, string, Color)[]
        {
            ("Jump", "슬라임 도약", new Color(0.45f, 0.94f, 0.62f, 1f)),
            ("Scale", "골렘 거대화", new Color(1.00f, 0.84f, 0.36f, 1f)),
            ("Updraft", "하피 상승기류", new Color(0.48f, 0.84f, 1.00f, 1f))
        };

        float[] xOffsets = new float[] { -175f, 0f, 175f };
        float[] rotations = new float[] { -7f, 0f, 7f };

        for (int i = 0; i < cardDefs.Length; i++)
        {
            var def = cardDefs[i];
            var cardGo = new GameObject($"Card_{def.cardId}", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(_act4CardsContainer.transform, false);
            var cRect = cardGo.GetComponent<RectTransform>();
            cRect.sizeDelta = new Vector2(158f, 212f);
            cRect.anchoredPosition = new Vector2(xOffsets[i], 0f);
            cRect.localRotation = Quaternion.Euler(0f, 0f, rotations[i]);

            HDungeonUITheme.StylePanel(cardGo.GetComponent<Image>(), 1.8f);

            // 카드 상단 메달리온 링
            if (_theme != null && _theme.cardMedallion != null)
            {
                var medGo = new GameObject("Medallion", typeof(RectTransform), typeof(Image));
                medGo.transform.SetParent(cardGo.transform, false);
                var mRect = medGo.GetComponent<RectTransform>();
                mRect.anchorMin = new Vector2(0.5f, 0.62f);
                mRect.anchorMax = new Vector2(0.5f, 0.62f);
                mRect.pivot = new Vector2(0.5f, 0.5f);
                mRect.sizeDelta = new Vector2(106f, 106f);
                var mImg = medGo.GetComponent<Image>();
                mImg.sprite = _theme.cardMedallion;
                mImg.preserveAspect = true;
            }

            // 카드 아이콘
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(cardGo.transform, false);
            var iRect = iconGo.GetComponent<RectTransform>();
            iRect.anchorMin = new Vector2(0.5f, 0.62f);
            iRect.anchorMax = new Vector2(0.5f, 0.62f);
            iRect.pivot = new Vector2(0.5f, 0.5f);
            iRect.sizeDelta = new Vector2(74f, 74f);

            var iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = CardData.LoadCardIcon(def.cardId);
            iconImg.preserveAspect = true;

            // 카드 이름 라벨
            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(cardGo.transform, false);
            var lRect = labelGo.GetComponent<RectTransform>();
            lRect.anchorMin = new Vector2(0.06f, 0.14f);
            lRect.anchorMax = new Vector2(0.94f, 0.34f);
            lRect.offsetMin = Vector2.zero;
            lRect.offsetMax = Vector2.zero;

            var lText = labelGo.GetComponent<TextMeshProUGUI>();
            lText.font = fontAsset;
            lText.fontSize = 18f;
            lText.fontStyle = FontStyles.Bold;
            lText.alignment = TextAlignmentOptions.Center;
            lText.color = def.glowColor;
            lText.text = def.label;

            // 하단 1회용 배지 (인게임 카드와 동일한 Uses_Pill 톤)
            if (_theme != null && _theme.usesPill != null)
            {
                var pillGo = new GameObject("TraitPill", typeof(RectTransform), typeof(Image));
                pillGo.transform.SetParent(cardGo.transform, false);
                var pRect = pillGo.GetComponent<RectTransform>();
                pRect.anchorMin = new Vector2(0.5f, 0.08f);
                pRect.anchorMax = new Vector2(0.5f, 0.08f);
                pRect.pivot = new Vector2(0.5f, 0.5f);
                pRect.sizeDelta = new Vector2(84f, 22f);
                var pImg = pillGo.GetComponent<Image>();
                pImg.sprite = _theme.usesPill;
                pImg.type = Image.Type.Sliced;

                var ptGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                ptGo.transform.SetParent(pillGo.transform, false);
                var ptRect = ptGo.GetComponent<RectTransform>();
                ptRect.anchorMin = Vector2.zero;
                ptRect.anchorMax = Vector2.one;
                ptRect.offsetMin = Vector2.zero;
                ptRect.offsetMax = Vector2.zero;
                var pt = ptGo.GetComponent<TextMeshProUGUI>();
                pt.font = fontAsset;
                pt.fontSize = 12f;
                pt.fontStyle = FontStyles.Bold;
                pt.alignment = TextAlignmentOptions.Center;
                pt.color = HDungeonUITheme.Gold;
                pt.text = "특성 카드";
            }

            float delay = i * 0.2f;
            cRect.DOAnchorPosY(10f, 1.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetDelay(delay).SetUpdate(true);
        }
    }

    // =========================================================================
    // 하단 시네마틱 나레이션 자막 바 (5_Renew 가이드 대사창과 통일)
    // =========================================================================
    private void BuildBottomNarrationBar(Transform parent)
    {
        var barObj = new GameObject("BottomNarrationBar", typeof(RectTransform), typeof(Image));
        barObj.transform.SetParent(parent, false);
        _bottomNarrationBar = barObj.GetComponent<RectTransform>();
        _bottomNarrationBar.anchorMin = new Vector2(0.035f, 0.025f);
        _bottomNarrationBar.anchorMax = new Vector2(0.965f, 0.235f);
        _bottomNarrationBar.offsetMin = Vector2.zero;
        _bottomNarrationBar.offsetMax = Vector2.zero;
        HDungeonUITheme.StylePanel(barObj.GetComponent<Image>(), 1.15f);

        // 좌측: 초상화 메달리온 프레임
        var portraitFrame = new GameObject("PortraitMedallion", typeof(RectTransform), typeof(Image));
        portraitFrame.transform.SetParent(barObj.transform, false);
        var pfRect = portraitFrame.GetComponent<RectTransform>();
        pfRect.anchorMin = new Vector2(0f, 0.5f);
        pfRect.anchorMax = new Vector2(0f, 0.5f);
        pfRect.pivot = new Vector2(0f, 0.5f);
        pfRect.anchoredPosition = new Vector2(28f, 0f);
        pfRect.sizeDelta = new Vector2(138f, 138f);
        var pfImg = portraitFrame.GetComponent<Image>();
        if (_theme != null && _theme.cardMedallion != null)
        {
            pfImg.sprite = _theme.cardMedallion;
            pfImg.preserveAspect = true;
        }
        else
        {
            HDungeonUITheme.StylePanel(pfImg, 1.6f);
        }

        var portObj = new GameObject("PortraitImage", typeof(RectTransform), typeof(Image));
        portObj.transform.SetParent(portraitFrame.transform, false);
        var portRect = portObj.GetComponent<RectTransform>();
        portRect.anchorMin = new Vector2(0.5f, 0.5f);
        portRect.anchorMax = new Vector2(0.5f, 0.5f);
        portRect.pivot = new Vector2(0.5f, 0.5f);
        portRect.sizeDelta = new Vector2(104f, 104f);
        _narrationPortraitImg = portObj.GetComponent<Image>();
        _narrationPortraitImg.sprite = _spriteGuide;
        _narrationPortraitImg.preserveAspect = true;

        // 상단 헤더: 화자 리본 + 페이지 도트
        var speakerBadge = new GameObject("SpeakerRibbon", typeof(RectTransform), typeof(Image));
        speakerBadge.transform.SetParent(barObj.transform, false);
        var sbRect = speakerBadge.GetComponent<RectTransform>();
        sbRect.anchorMin = new Vector2(0f, 1f);
        sbRect.anchorMax = new Vector2(0f, 1f);
        sbRect.pivot = new Vector2(0f, 1f);
        sbRect.anchoredPosition = new Vector2(188f, -16f);
        sbRect.sizeDelta = new Vector2(460f, 36f);
        HDungeonUITheme.StyleHeader(speakerBadge.GetComponent<Image>(), 1.5f);

        var headerObj = new GameObject("HeaderTag", typeof(RectTransform), typeof(TextMeshProUGUI));
        headerObj.transform.SetParent(speakerBadge.transform, false);
        var hRect = headerObj.GetComponent<RectTransform>();
        hRect.anchorMin = Vector2.zero;
        hRect.anchorMax = Vector2.one;
        hRect.offsetMin = new Vector2(16f, 2f);
        hRect.offsetMax = new Vector2(-16f, -2f);

        _narrationSpeakerTag = headerObj.GetComponent<TextMeshProUGUI>();
        _narrationSpeakerTag.font = fontAsset;
        _narrationSpeakerTag.fontSize = 18f;
        _narrationSpeakerTag.fontStyle = FontStyles.Bold;
        _narrationSpeakerTag.alignment = TextAlignmentOptions.Left;
        _narrationSpeakerTag.color = HDungeonUITheme.Gold;
        _narrationSpeakerTag.text = "수습 기사 토마스";

        // 구분선 (Divider)
        if (_theme != null && _theme.divider != null)
        {
            var divObj = new GameObject("Divider", typeof(RectTransform), typeof(Image));
            divObj.transform.SetParent(barObj.transform, false);
            var divRect = divObj.GetComponent<RectTransform>();
            divRect.anchorMin = new Vector2(0f, 1f);
            divRect.anchorMax = new Vector2(1f, 1f);
            divRect.pivot = new Vector2(0f, 1f);
            divRect.offsetMin = new Vector2(188f, -60f);
            divRect.offsetMax = new Vector2(-266f, -56f);
            var divImg = divObj.GetComponent<Image>();
            divImg.sprite = _theme.divider;
            divImg.type = Image.Type.Sliced;
            divImg.color = new Color(1f, 0.88f, 0.62f, 0.55f);
        }

        // 페이지 도트 인디케이터
        var dotsObj = new GameObject("PageDots", typeof(RectTransform), typeof(TextMeshProUGUI));
        dotsObj.transform.SetParent(barObj.transform, false);
        var dRect = dotsObj.GetComponent<RectTransform>();
        dRect.anchorMin = new Vector2(1f, 1f);
        dRect.anchorMax = new Vector2(1f, 1f);
        dRect.pivot = new Vector2(1f, 1f);
        dRect.anchoredPosition = new Vector2(-34f, -20f);
        dRect.sizeDelta = new Vector2(240f, 30f);

        _pageDotsText = dotsObj.GetComponent<TextMeshProUGUI>();
        _pageDotsText.font = fontAsset;
        _pageDotsText.fontSize = 17f;
        _pageDotsText.alignment = TextAlignmentOptions.Right;
        _pageDotsText.color = new Color(0.85f, 0.72f, 0.35f, 0.95f);
        _pageDotsText.text = "● ○ ○ ○  [1 / 4]";

        // 나레이션 본문 자막 (2줄 깔끔한 가독성)
        var textObj = new GameObject("NarrationSubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(barObj.transform, false);
        var tRect = textObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = new Vector2(190f, 20f);
        tRect.offsetMax = new Vector2(-270f, -68f);

        _narrationSubtitleText = textObj.GetComponent<TextMeshProUGUI>();
        _narrationSubtitleText.font = fontAsset;
        _narrationSubtitleText.fontSize = 24f;
        _narrationSubtitleText.enableAutoSizing = true;
        _narrationSubtitleText.fontSizeMax = 24f;
        _narrationSubtitleText.fontSizeMin = 18f;
        _narrationSubtitleText.lineSpacing = 10f;
        _narrationSubtitleText.alignment = TextAlignmentOptions.MidlineLeft;
        _narrationSubtitleText.color = HDungeonUITheme.TextBody;
        _narrationSubtitleText.richText = true;
        _narrationSubtitleText.text = "";

        // 우측 하단: 다음 버튼 (Quest_Ribbon 통일 스타일)
        var nextBtnObj = new GameObject("Btn_Next", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        nextBtnObj.transform.SetParent(barObj.transform, false);
        var nbRect = nextBtnObj.GetComponent<RectTransform>();
        nbRect.anchorMin = new Vector2(1f, 0.42f);
        nbRect.anchorMax = new Vector2(1f, 0.42f);
        nbRect.pivot = new Vector2(1f, 0.5f);
        nbRect.anchoredPosition = new Vector2(-32f, 0f);
        nbRect.sizeDelta = new Vector2(216f, 64f);

        var nbImg = nextBtnObj.GetComponent<Image>();
        _nextButton = nextBtnObj.GetComponent<Button>();
        HDungeonUITheme.StyleButton(nbImg, HDungeonUITheme.ButtonStyle.Primary, 1.2f);
        _nextButton.onClick.AddListener(OnNextButtonClicked);

        var nTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        nTextObj.transform.SetParent(nextBtnObj.transform, false);
        var ntRect = nTextObj.GetComponent<RectTransform>();
        ntRect.anchorMin = Vector2.zero;
        ntRect.anchorMax = Vector2.one;
        ntRect.offsetMin = Vector2.zero;
        ntRect.offsetMax = Vector2.zero;

        _nextBtnText = nTextObj.GetComponent<TextMeshProUGUI>();
        _nextBtnText.font = fontAsset;
        _nextBtnText.fontSize = 21f;
        _nextBtnText.fontStyle = FontStyles.Bold;
        _nextBtnText.alignment = TextAlignmentOptions.Center;
        _nextBtnText.color = HDungeonUITheme.Gold;
        _nextBtnText.text = "다음  ▶";

        var fullTouchBtn = barObj.AddComponent<Button>();
        fullTouchBtn.transition = Selectable.Transition.None;
        fullTouchBtn.onClick.AddListener(OnNextButtonClicked);
    }

    private void BuildSkipButton(Transform parent)
    {
        var skipBtnObj = new GameObject("Btn_Skip", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        skipBtnObj.transform.SetParent(parent, false);
        var sbRect = skipBtnObj.GetComponent<RectTransform>();
        sbRect.anchorMin = new Vector2(0.965f, 0.96f);
        sbRect.anchorMax = new Vector2(0.965f, 0.96f);
        sbRect.pivot = new Vector2(1f, 0.5f);
        sbRect.anchoredPosition = Vector2.zero;
        sbRect.sizeDelta = new Vector2(168f, 46f);

        var sbImg = skipBtnObj.GetComponent<Image>();
        _skipButton = skipBtnObj.GetComponent<Button>();
        HDungeonUITheme.StyleButton(sbImg, HDungeonUITheme.ButtonStyle.Secondary, 1.35f);
        _skipButton.onClick.AddListener(SkipCutscene);

        var sTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        sTextObj.transform.SetParent(skipBtnObj.transform, false);
        var stRect = sTextObj.GetComponent<RectTransform>();
        stRect.anchorMin = Vector2.zero;
        stRect.anchorMax = Vector2.one;
        stRect.offsetMin = Vector2.zero;
        stRect.offsetMax = Vector2.zero;

        var sText = sTextObj.GetComponent<TextMeshProUGUI>();
        sText.font = fontAsset;
        sText.fontSize = 18f;
        sText.fontStyle = FontStyles.Bold;
        sText.alignment = TextAlignmentOptions.Center;
        sText.color = HDungeonUITheme.Gold;
        sText.text = "건너뛰기 ▶▶";
    }

    private void Update()
    {
        if (!_isPlaying) return;

        // 2막 추락 속도선 연속 스크롤
        if (_act2Stage != null && _act2Stage.activeSelf && _speedLines != null)
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _speedLines.Count; i++)
            {
                var line = _speedLines[i];
                if (line == null) continue;
                Vector2 pos = line.anchoredPosition;
                pos.y += dt * 900f;
                if (pos.y > 450f)
                {
                    pos.y = -450f;
                    pos.x = UnityEngine.Random.Range(-700f, 700f);
                }
                line.anchoredPosition = pos;
            }
        }

        bool nextPressed = false;
        bool skipPressed = false;

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                nextPressed = true;
            else if (kb.escapeKey.wasPressedThisFrame)
                skipPressed = true;
        }

        try
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                nextPressed = true;
            else if (Input.GetKeyDown(KeyCode.Escape))
                skipPressed = true;
        }
        catch { }

        if (nextPressed)
        {
            OnNextButtonClicked();
        }
        else if (skipPressed)
        {
            SkipCutscene();
        }
    }

    private void StartCutscene()
    {
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        EnsureSpritesAndFont();
        if (_narrationSubtitleText == null || _canvas == null)
        {
            BuildCutsceneUI();
        }

        _isPlaying = true;
        _currentSlideIndex = 0;

        if (_canvas != null) _canvas.enabled = true;
        if (_canvasGroup != null)
        {
            _canvasGroup.interactable = true;
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.DOKill();
            _canvasGroup.alpha = 0f;
            _canvasGroup.DOFade(1f, 0.45f).SetUpdate(true);
        }

        ShowSlide(_currentSlideIndex);
    }

    private void ShowSlide(int index)
    {
        if (index < 0 || index >= Slides.Length)
        {
            FinishCutscene();
            return;
        }

        _currentSlideIndex = index;
        var slide = Slides[index];

        // 1. 비주얼 무대 액트 전환
        if (_act1Stage != null) _act1Stage.SetActive(slide.actNumber == 1);
        if (_act2Stage != null) _act2Stage.SetActive(slide.actNumber == 2);
        if (_act3Stage != null) _act3Stage.SetActive(slide.actNumber == 3);
        if (_act4Stage != null) _act4Stage.SetActive(slide.actNumber == 4);

        // 2. 상단 에피소드 배너 & 하단 초상화/화자 갱신
        if (_stageBannerText != null)
        {
            _stageBannerText.text = $"<color=#FFB35C>{slide.episodeTag}</color>  ·  {slide.episodeTitle}";
        }

        if (_narrationSpeakerTag != null)
        {
            _narrationSpeakerTag.text = $"<color=#FFB35C>◆</color> {slide.speaker}  <color=#D9BF8C>|  {slide.episodeTitle}</color>";
        }

        if (_narrationPortraitImg != null)
        {
            _narrationPortraitImg.sprite = (slide.actNumber == 2 && _spriteSurprised != null)
                ? _spriteSurprised
                : _spriteGuide;
        }

        if (_nextBtnText != null)
        {
            if (index == Slides.Length - 1)
            {
                _nextBtnText.text = HClearRecordBoard.HasNickName ? "던전 진입!" : "지휘관 등록  >";
            }
            else
            {
                _nextBtnText.text = "다음  >";
            }
        }

        UpdatePageDots(index);

        // 3. 2막 심연 추락 셰이크 연출
        if (slide.triggerShake && _visualStageContainer != null)
        {
            _visualStageContainer.DOKill();
            _visualStageContainer.DOShakePosition(0.95f, strength: new Vector3(22f, 22f, 0f), vibrato: 22, randomness: 90, snapping: false, fadeOut: true).SetUpdate(true);
        }

        // 4. 사운드 효과음 & 토마스 음성 대사 재생
        if (!string.IsNullOrEmpty(slide.soundCue))
        {
            HSoundMng.PlayEffectIfExists(slide.soundCue, 0.55f);
        }
        if (!string.IsNullOrEmpty(slide.voiceCue))
        {
            HSoundMng.PlayVoice(slide.voiceCue);
        }

        // 5. 하단 자막 타자기 효과 시작
        string formattedNarration = FormatText(slide.fullText);
        if (_typewriterRoutine != null) StopCoroutine(_typewriterRoutine);
        _typewriterRoutine = StartCoroutine(TypewriterRoutine(formattedNarration));
    }

    private string FormatText(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return raw;
        string name = HClearRecordBoard.HasNickName ? $"<color=#FDE047><b>{HClearRecordBoard.NickName}</b></color>" : "<color=#FDE047><b>지휘관</b></color>";
        return raw.Replace("{PLAYER}", name)
                  .Replace("{PLAYER_NAME}", name)
                  .Replace("{NAME}", name);
    }

    private IEnumerator TypewriterRoutine(string fullText)
    {
        if (_narrationSubtitleText == null) yield break;
        _isTyping = true;
        _narrationSubtitleText.text = fullText;
        _narrationSubtitleText.maxVisibleCharacters = 0;
        _narrationSubtitleText.ForceMeshUpdate();

        int totalVisibleChars = _narrationSubtitleText.textInfo != null ? _narrationSubtitleText.textInfo.characterCount : fullText.Length;
        float charDelay = 0.018f;

        for (int i = 1; i <= totalVisibleChars; i++)
        {
            if (_narrationSubtitleText == null) yield break;
            _narrationSubtitleText.maxVisibleCharacters = i;
            yield return new WaitForSecondsRealtime(charDelay);
        }

        if (_narrationSubtitleText != null)
            _narrationSubtitleText.maxVisibleCharacters = int.MaxValue;
        _isTyping = false;
    }

    private void OnNextButtonClicked()
    {
        HSoundMng.PlayButtonClick();

        if (_isTyping)
        {
            if (_typewriterRoutine != null) StopCoroutine(_typewriterRoutine);
            if (_narrationSubtitleText != null)
                _narrationSubtitleText.maxVisibleCharacters = int.MaxValue;
            _isTyping = false;
            return;
        }

        _currentSlideIndex++;
        if (_currentSlideIndex < Slides.Length)
        {
            ShowSlide(_currentSlideIndex);
        }
        else
        {
            FinishCutscene();
        }
    }

    public void SkipCutscene()
    {
        HSoundMng.PlayButtonClick();
        FinishCutscene();
    }

    private void UpdatePageDots(int currentIndex)
    {
        if (_pageDotsText == null) return;
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < Slides.Length; i++)
        {
            sb.Append(i == currentIndex ? "<color=#FBBF24>●</color> " : "<color=#5A4A38>○</color> ");
        }
        sb.Append($"  <color=#A8977E>[{currentIndex + 1} / {Slides.Length}]</color>");
        _pageDotsText.text = sb.ToString();
    }

    private void FinishCutscene()
    {
        if (!_isPlaying) return;
        _isPlaying = false;

        HSoundMng.StopVoice();

        if (_typewriterRoutine != null)
        {
            StopCoroutine(_typewriterRoutine);
            _typewriterRoutine = null;
        }
        _isTyping = false;

        PlayerPrefs.SetInt("IntroStorySeen", 1);
        PlayerPrefs.Save();

        if (_canvasGroup != null)
        {
            _canvasGroup.DOKill();
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;
            _canvasGroup.alpha = 0f;
        }

        if (_canvas != null) _canvas.enabled = false;
        gameObject.SetActive(false);

        _onCompleteCallback?.Invoke();
        _onCompleteCallback = null;
    }
}
