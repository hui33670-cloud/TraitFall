using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// 메인 타이틀 및 3D 맵 구조 캐러셀(Carousel) 스테이지 선택 UI 관리자.
/// - 높은 가시성과 명쾌한 정보 위계를 위해 다크 옵시디언 고대비 패널 + 골드 프레임 + 큼직한 타이포그래피 적용
/// - 중앙 3D 부유 섬 디오라마를 가리지 않도록 상단/좌우/하단 레이아웃 여백 완벽 분리
/// - 폰트 미지원 특수문자(이모지 등) 사용을 원천 배제하여 □ 깨짐 경고 완벽 제거
/// </summary>
public class HDungeonStageSelectHUD : MonoBehaviour
{
    private static HDungeonStageSelectHUD _instance;
    public static HDungeonStageSelectHUD Instance
    {
        get
        {
            if (_instance == null) _instance = FindFirstObjectByType<HDungeonStageSelectHUD>();
            return _instance;
        }
        private set { _instance = value; }
    }

    [Header("[폰트 에셋]")]
    public TMP_FontAsset koreanFont;
    public TMP_FontAsset headerFont;

    [Header("[던전 UI 스프라이트]")]
    public Sprite bgTitleSprite;
    public Sprite bgStagesSprite;
    public Sprite bannerHeaderSprite;
    public Sprite btnMenuSprite;
    public Sprite btnBackSprite;
    public Sprite btnClearedSprite;
    public Sprite btnActiveSprite;
    public Sprite btnLockedSprite;
    public Sprite panelStoneSprite;
    public Sprite sliderTrackSprite;
    public Sprite sliderFillSprite;
    public Sprite avatarGuideSprite;
    public Sprite cardFrameSprite;

    [System.NonSerialized] public GameObject titlePanel;
    [System.NonSerialized] public GameObject stageSelectPanel;
    [System.NonSerialized] public GameObject rankingPanel;
    private HDungeonRankingPanel _rankingPanelView;

    [Header("[상태]")]
    public int totalStages = 5;

    private Transform _safeAreaContentTransform;
    private Transform _fullscreenBgTransform;
    private Image _fullscreenBgImage;
    private HDungeonAtmosphereVFX _atmosphereVFX;

    // 캐러셀 UI 컴포넌트
    private RawImage _dioramaRawImage;

    // 좌측 하단 원정 별 진행도
    private TextMeshProUGUI _starRewardsText;
    private Image _starRewardsFill;

    // 상단 층별 스텝 내비게이션 노드 (1~5)
    private readonly Image[] _stepNodeBgs = new Image[5];
    private readonly Outline[] _stepNodeOutlines = new Outline[5];
    private readonly TextMeshProUGUI[] _stepNodeLabels = new TextMeshProUGUI[5];
    private readonly TextMeshProUGUI[] _stepNodeSubLabels = new TextMeshProUGUI[5];

    // 좌우 화살표
    private Button _btnPrevStage;
    private Button _btnNextStage;
    private CanvasGroup _arrowLeftCg;
    private CanvasGroup _arrowRightCg;

    // 하단 중앙 스테이지 브리핑 카드 컴포넌트
    private Image _statusBadgeBg;
    private TextMeshProUGUI _stageStatusText;
    private TextMeshProUGUI _stageTitleText;
    private TextMeshProUGUI _stageCrestStarsText;
    private TextMeshProUGUI _stageDescText;
    private TextMeshProUGUI _stageRecordText;
    private TextMeshProUGUI _stageCardsInfoText;

    // 우측 하단 입장 액션 버튼
    private Button _btnPlay;
    private Image _btnPlayImg;
    private TextMeshProUGUI _btnPlayText;
    private TextMeshProUGUI _btnPlaySubText;

    private GameObject _toastRoot;
    private TextMeshProUGUI _toastText;
    private CanvasGroup _toastCg;

    private JumpMapStageDatabase _stageDb;

    private void Awake()
    {
        Instance = this;
        totalStages = 5;

        int unlocked = PlayerPrefs.GetInt("UnlockedStage", 1);
        if (unlocked > totalStages)
        {
            PlayerPrefs.SetInt("UnlockedStage", totalStages);
            PlayerPrefs.Save();
        }

        EnsureAssets();
        FindOrCreateCanvas();
    }

    private void Start()
    {
        totalStages = 5;
        BuildDungeonUI();

        if (PlayerPrefs.GetInt("OpenRankingOnLobby", 0) == 1)
        {
            PlayerPrefs.DeleteKey("OpenRankingOnLobby");
            PlayerPrefs.Save();
            ShowRanking();
        }
        else
        {
            ShowTitle();
        }

        HSoundMng.PlayBgmTrack(SoundClipNames.Bgm, fadeIn: 1.0f);
        PlayIntroCutsceneIfFirstTime();
    }

    private void PlayIntroCutsceneIfFirstTime()
    {
        if (PlayerPrefs.GetInt("IntroStorySeen", 0) == 0 || !HClearRecordBoard.HasNickName)
        {
            StartNewGameIntroAndNameFlow();
        }
    }

    public void OnGameStartButtonClicked()
    {
        if (!HClearRecordBoard.HasNickName)
        {
            StartNewGameIntroAndNameFlow();
        }
        else
        {
            ShowStageSelect();
        }
    }

    public void StartNewGameIntroAndNameFlow()
    {
        if (titlePanel != null)
        {
            var cg = titlePanel.GetComponent<CanvasGroup>();
            if (cg == null) cg = titlePanel.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }

        HDungeonStoryIntroCutscene.ShowCutscene(onComplete: () =>
        {
            HNicknameModal.Show(
                isRequired: true,
                onDone: () =>
                {
                    PlayerPrefs.SetInt("IntroStorySeen", 1);
                    PlayerPrefs.Save();

                    if (titlePanel != null)
                    {
                        var cg = titlePanel.GetComponent<CanvasGroup>();
                        if (cg != null)
                        {
                            cg.alpha = 1f;
                            cg.interactable = true;
                            cg.blocksRaycasts = true;
                        }
                    }

                    ShowStageSelect();
                }
            );
        });
    }

    private void EnsureAssets()
    {
        totalStages = 5;

        if (koreanFont == null)
        {
            koreanFont = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (koreanFont == null) koreanFont = Resources.Load<TMP_FontAsset>("Fonts/NotoSansKR-Regular SDF");
            if (koreanFont == null) koreanFont = TMP_Settings.defaultFontAsset;
        }
        if (headerFont == null)
        {
            headerFont = Resources.Load<TMP_FontAsset>("Fonts/Oswald-Bold SDF");
            if (headerFont == null) headerFont = koreanFont;
        }

        if (bgTitleSprite == null) bgTitleSprite = Resources.Load<Sprite>("UI/bg_dungeon_title");
        if (bgStagesSprite == null) bgStagesSprite = Resources.Load<Sprite>("UI/bg_dungeon_stages");
        if (bannerHeaderSprite == null) bannerHeaderSprite = Resources.Load<Sprite>("UI/banner_dungeon_header");
        if (btnMenuSprite == null) btnMenuSprite = Resources.Load<Sprite>("UI/btn_title_menu");
        if (btnBackSprite == null) btnBackSprite = Resources.Load<Sprite>("UI/btn_back");
        if (btnClearedSprite == null) btnClearedSprite = Resources.Load<Sprite>("UI/btn_stage_cleared");
        if (btnActiveSprite == null) btnActiveSprite = Resources.Load<Sprite>("UI/btn_stage_active");
        if (btnLockedSprite == null) btnLockedSprite = Resources.Load<Sprite>("UI/btn_stage_locked");
        if (panelStoneSprite == null) panelStoneSprite = Resources.Load<Sprite>("UI/panel_dungeon_stone");
        if (sliderTrackSprite == null) sliderTrackSprite = Resources.Load<Sprite>("UI/slider_dungeon_track");
        if (sliderFillSprite == null) sliderFillSprite = Resources.Load<Sprite>("UI/slider_dungeon_fill");
        if (avatarGuideSprite == null) avatarGuideSprite = Resources.Load<Sprite>("UI/Character_Portrait_Guide");
        if (cardFrameSprite == null) cardFrameSprite = Resources.Load<Sprite>("UI/frame_dungeon_card");

        if (_stageDb == null) _stageDb = JumpMapStageDatabase.LoadOrCreateDatabase();
    }

    private void FindOrCreateCanvas()
    {
        var canvas = FindAnyObjectByType<Canvas>();
        Transform rootParent = null;

        var uiRoot = GameObject.Find("UIRoot");
        if (uiRoot != null)
        {
            rootParent = uiRoot.transform;
        }
        else if (canvas != null)
        {
            rootParent = canvas.transform;
        }
        else
        {
            var canvasObj = new GameObject("Dungeon_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = canvasObj.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            rootParent = canvasObj.transform;
        }

        var existingBgLayer = rootParent.Find("FullScreen_Background_Layer");
        if (existingBgLayer != null)
        {
            _fullscreenBgTransform = existingBgLayer;
        }
        else
        {
            var bgRootObj = new GameObject("FullScreen_Background_Layer", typeof(RectTransform));
            bgRootObj.transform.SetParent(rootParent, false);
            bgRootObj.transform.SetAsFirstSibling();

            var bgRect = bgRootObj.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            _fullscreenBgTransform = bgRootObj.transform;
        }

        var safeAreaObj = GameObject.Find("SafeAreaPanel");
        if (safeAreaObj != null)
        {
            var saComp = safeAreaObj.GetComponent<Crystal.SafeArea>();
            if (saComp == null) saComp = safeAreaObj.AddComponent<Crystal.SafeArea>();
            saComp.enabled = true;
        }

        var frontField = GameObject.Find("FrontField");
        if (frontField != null)
        {
            _safeAreaContentTransform = frontField.transform;
        }
        else if (safeAreaObj != null)
        {
            _safeAreaContentTransform = safeAreaObj.transform;
        }
        else
        {
            var saGo = new GameObject("SafeAreaPanel", typeof(RectTransform), typeof(Crystal.SafeArea));
            saGo.transform.SetParent(rootParent, false);
            var saRect = saGo.GetComponent<RectTransform>();
            saRect.anchorMin = Vector2.zero;
            saRect.anchorMax = Vector2.one;
            saRect.offsetMin = Vector2.zero;
            saRect.offsetMax = Vector2.zero;
            _safeAreaContentTransform = saGo.transform;
        }
    }

    private void EnsureFullscreenBackground()
    {
        if (_fullscreenBgTransform == null) return;

        for (int i = _fullscreenBgTransform.childCount - 1; i >= 0; i--)
        {
            var child = _fullscreenBgTransform.GetChild(i);
            if (child.name == "DungeonFullscreenBG")
            {
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }
        }

        var img = _fullscreenBgTransform.GetComponent<Image>();
        if (img == null) img = _fullscreenBgTransform.gameObject.AddComponent<Image>();
        _fullscreenBgImage = img;
        _fullscreenBgImage.color = Color.white;
        _fullscreenBgImage.preserveAspect = false;
        _fullscreenBgImage.raycastTarget = false;

        if (_fullscreenBgTransform.GetComponent<HDungeonAtmosphereVFX>() == null)
        {
            _atmosphereVFX = _fullscreenBgTransform.gameObject.AddComponent<HDungeonAtmosphereVFX>();
        }

        HDungeonTitle3DTorchRenderer.AttachOrGet(_fullscreenBgTransform);
    }

    public void BuildDungeonUI()
    {
        totalStages = 5;
        EnsureAssets();
        FindOrCreateCanvas();
        EnsureFullscreenBackground();

        if (_safeAreaContentTransform != null)
        {
            for (int i = _safeAreaContentTransform.childCount - 1; i >= 0; i--)
            {
                var child = _safeAreaContentTransform.GetChild(i);
                if (child != null && (child.name == "Panel_DungeonTitle" || child.name == "Panel_StageSelect" || child.name == "Panel_Ranking"))
                {
                    child.DOKill();
                    DestroyImmediate(child.gameObject);
                }
            }
        }

        titlePanel = null;
        stageSelectPanel = null;
        rankingPanel = null;
        _rankingPanelView = null;

        var fixedField = GameObject.Find("FixedField");
        if (fixedField != null) fixedField.SetActive(false);
        var oldStartBtn = GameObject.Find("GotoGameSceneBtn");
        if (oldStartBtn != null) oldStartBtn.SetActive(false);
        var oldExitBtn = GameObject.Find("ExitBtn");
        if (oldExitBtn != null) oldExitBtn.SetActive(false);

        // 1. 타이틀 화면
        CreateTitlePanel();

        // 2. 3D 부유 섬 미니어처 캐러셀 스테이지 선택 화면
        CreateStageCarouselPanel();

        // 3. 랭킹 화면
        _rankingPanelView = HDungeonRankingPanel.Create(_safeAreaContentTransform, koreanFont, headerFont, btnBackSprite, totalStages, ShowTitle);
        rankingPanel = _rankingPanelView.gameObject;
    }

    // =========================================================================
    // 1. 타이틀 화면 (Title Panel)
    // =========================================================================
    private void CreateTitlePanel()
    {
        titlePanel = new GameObject("Panel_DungeonTitle", typeof(RectTransform));
        titlePanel.transform.SetParent(_safeAreaContentTransform, false);

        var rect = titlePanel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var headerObj = new GameObject("TitleHeaderSection", typeof(RectTransform));
        headerObj.transform.SetParent(titlePanel.transform, false);
        var hRect = headerObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.5f, 0.70f);
        hRect.anchorMax = new Vector2(0.5f, 0.70f);
        hRect.pivot = new Vector2(0.5f, 0.5f);
        hRect.sizeDelta = new Vector2(1400f, 260f);

        var titleTextObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleTextObj.transform.SetParent(headerObj.transform, false);
        var tTextRect = titleTextObj.GetComponent<RectTransform>();
        tTextRect.anchorMin = new Vector2(0.5f, 0.5f);
        tTextRect.anchorMax = new Vector2(0.5f, 0.5f);
        tTextRect.pivot = new Vector2(0.5f, 0.5f);
        tTextRect.anchoredPosition = new Vector2(0f, 52f);
        tTextRect.sizeDelta = new Vector2(1400f, 150f);
        var tText = titleTextObj.GetComponent<TextMeshProUGUI>();
        tText.text = "TRAIT FALL";
        tText.fontSize = 135f;
        tText.fontStyle = FontStyles.Bold;
        tText.characterSpacing = 16f;
        tText.alignment = TextAlignmentOptions.Center;
        tText.color = new Color(0.98f, 0.90f, 0.70f, 1f);
        if (headerFont != null) tText.font = headerFont;

        titleTextObj.transform.DOScale(1.025f, 2.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        tText.DOColor(new Color(1.0f, 0.95f, 0.80f, 1f), 2.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);

        if (bannerHeaderSprite != null)
        {
            var divObj = new GameObject("TitleDivider", typeof(RectTransform), typeof(Image));
            divObj.transform.SetParent(headerObj.transform, false);
            var dRect = divObj.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0.5f, 0.5f);
            dRect.anchorMax = new Vector2(0.5f, 0.5f);
            dRect.pivot = new Vector2(0.5f, 0.5f);
            dRect.anchoredPosition = new Vector2(0f, -32f);
            dRect.sizeDelta = new Vector2(800f, 85f);
            var dImg = divObj.GetComponent<Image>();
            dImg.sprite = bannerHeaderSprite;
            dImg.preserveAspect = true;
            dImg.color = Color.white;
            dImg.raycastTarget = false;
            dImg.DOFade(0.78f, 2.4f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }

        var subTextObj = new GameObject("SubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        subTextObj.transform.SetParent(headerObj.transform, false);
        var subRect = subTextObj.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0.5f, 0.5f);
        subRect.anchorMax = new Vector2(0.5f, 0.5f);
        subRect.pivot = new Vector2(0.5f, 0.5f);
        subRect.anchoredPosition = new Vector2(0f, -82f);
        subRect.sizeDelta = new Vector2(1200f, 36f);
        var subText = subTextObj.GetComponent<TextMeshProUGUI>();
        subText.raycastTarget = false;
        subText.text = "고대 룬의 심연 던전";
        subText.fontSize = 24f;
        subText.characterSpacing = 8f;
        subText.alignment = TextAlignmentOptions.Center;
        subText.color = new Color(0.85f, 0.75f, 0.55f, 0.95f);
        if (koreanFont != null) subText.font = koreanFont;

        var menuObj = new GameObject("TitleMenuButtons", typeof(RectTransform), typeof(VerticalLayoutGroup));
        menuObj.transform.SetParent(titlePanel.transform, false);
        var mRect = menuObj.GetComponent<RectTransform>();
        mRect.anchorMin = new Vector2(0.5f, 0.28f);
        mRect.anchorMax = new Vector2(0.5f, 0.28f);
        mRect.pivot = new Vector2(0.5f, 0.5f);
        mRect.sizeDelta = new Vector2(720f, 300f);

        var vLayout = menuObj.GetComponent<VerticalLayoutGroup>();
        vLayout.spacing = 18f;
        vLayout.childAlignment = TextAnchor.MiddleCenter;
        vLayout.childControlWidth = false;
        vLayout.childControlHeight = false;

        CreateCleanMenuButton(menuObj.transform, "<b><size=30><color=#FFF4D0>던전 탐사 시작</color></size></b>", () => OnGameStartButtonClicked(), new Color(1.0f, 0.95f, 0.85f));
        CreateCleanMenuButton(menuObj.transform, "<b><size=28><color=#E6D5B8>설정</color></size></b>", () => HDungeonSettingsModal.Open(isGameScene: false), new Color(0.90f, 0.82f, 0.68f));
        CreateCleanMenuButton(menuObj.transform, "<b><size=28><color=#E6B8B8>게임 종료</color></size></b>", () => Application.Quit(), new Color(0.92f, 0.70f, 0.70f));

        CreateTitleProfileBadge(titlePanel.transform);
        CreateTitleTopButtons(titlePanel.transform);
    }

    private void CreateTitleProfileBadge(Transform parent)
    {
        string currentNick = HClearRecordBoard.HasNickName ? HClearRecordBoard.NickName : "지휘관";

        var badgeObj = new GameObject("UserProfileBadge", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        badgeObj.transform.SetParent(parent, false);
        var bRect = badgeObj.GetComponent<RectTransform>();
        bRect.anchorMin = new Vector2(0f, 1f);
        bRect.anchorMax = new Vector2(0f, 1f);
        bRect.pivot = new Vector2(0f, 1f);
        bRect.anchoredPosition = new Vector2(36f, -28f);
        bRect.sizeDelta = new Vector2(330f, 86f);

        var bImg = badgeObj.GetComponent<Image>();
        StyleHighContrastCard(badgeObj, bImg, new Color(0.08f, 0.06f, 0.05f, 0.95f), new Color(0.85f, 0.65f, 0.30f, 0.95f));

        var bBtn = badgeObj.GetComponent<Button>();
        var bdBtn = badgeObj.GetComponent<HDungeonUIButton>();
        bBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            bdBtn.AnimateClick(() =>
            {
                HNicknameModal.Show(isRequired: false, onDone: () =>
                {
                    BuildDungeonUI();
                });
            });
        });

        var pObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
        pObj.transform.SetParent(badgeObj.transform, false);
        var pRect = pObj.GetComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0f, 0.5f);
        pRect.anchorMax = new Vector2(0f, 0.5f);
        pRect.pivot = new Vector2(0f, 0.5f);
        pRect.anchoredPosition = new Vector2(12f, 0f);
        pRect.sizeDelta = new Vector2(64f, 64f);
        var pImg = pObj.GetComponent<Image>();
        if (avatarGuideSprite != null) pImg.sprite = avatarGuideSprite;
        pImg.preserveAspect = true;
        pImg.raycastTarget = false;

        var tObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(badgeObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0f, 0f);
        tRect.anchorMax = new Vector2(1f, 1f);
        tRect.offsetMin = new Vector2(86f, 6f);
        tRect.offsetMax = new Vector2(-12f, -6f);
        var tm = tObj.GetComponent<TextMeshProUGUI>();
        tm.text = $"<b><size=17><color=#FDE68A>수습기사</color> <color=#A8977E>[이름 변경]</color></size></b>\n<b><size=24><color=#FFFFFF>{currentNick}</color></size></b>";
        tm.lineSpacing = 4f;
        tm.alignment = TextAlignmentOptions.MidlineLeft;
        tm.raycastTarget = false;
        if (koreanFont != null) tm.font = koreanFont;
    }

    private void CreateTitleTopButtons(Transform parent)
    {
        var stObj = new GameObject("Btn_TopSettings", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        stObj.transform.SetParent(parent, false);
        var stRect = stObj.GetComponent<RectTransform>();
        stRect.anchorMin = new Vector2(1f, 1f);
        stRect.anchorMax = new Vector2(1f, 1f);
        stRect.pivot = new Vector2(1f, 1f);
        stRect.anchoredPosition = new Vector2(-36f, -32f);
        stRect.sizeDelta = new Vector2(165f, 72f);

        var stImg = stObj.GetComponent<Image>();
        StyleHighContrastButton(stObj, stImg, new Color(0.14f, 0.11f, 0.08f, 0.96f), new Color(0.85f, 0.65f, 0.30f, 0.95f));

        var stdBtn = stObj.GetComponent<HDungeonUIButton>();
        var stBtn = stObj.GetComponent<Button>();
        stBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            stdBtn.AnimateClick(() => HDungeonSettingsModal.Open(isGameScene: false));
        });

        var stTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        stTextObj.transform.SetParent(stObj.transform, false);
        var sttRect = stTextObj.GetComponent<RectTransform>();
        sttRect.anchorMin = Vector2.zero;
        sttRect.anchorMax = Vector2.one;
        sttRect.offsetMin = Vector2.zero;
        sttRect.offsetMax = Vector2.zero;
        var stTmp = stTextObj.GetComponent<TextMeshProUGUI>();
        stTmp.text = "<b><color=#FFF4D0>설정</color></b>";
        stTmp.fontSize = 24f;
        stTmp.alignment = TextAlignmentOptions.Center;
        stTmp.raycastTarget = false;
        if (koreanFont != null) stTmp.font = koreanFont;

        var rkObj = new GameObject("Btn_TopRanking", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        rkObj.transform.SetParent(parent, false);
        var rkRect = rkObj.GetComponent<RectTransform>();
        rkRect.anchorMin = new Vector2(1f, 1f);
        rkRect.anchorMax = new Vector2(1f, 1f);
        rkRect.pivot = new Vector2(1f, 1f);
        rkRect.anchoredPosition = new Vector2(-216f, -32f);
        rkRect.sizeDelta = new Vector2(165f, 72f);

        var rkImg = rkObj.GetComponent<Image>();
        StyleHighContrastButton(rkObj, rkImg, new Color(0.14f, 0.11f, 0.08f, 0.96f), new Color(0.85f, 0.65f, 0.30f, 0.95f));

        var rkdBtn = rkObj.GetComponent<HDungeonUIButton>();
        var rkBtn = rkObj.GetComponent<Button>();
        rkBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            rkdBtn.AnimateClick(() => ShowRanking());
        });

        var rkTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        rkTextObj.transform.SetParent(rkObj.transform, false);
        var rktRect = rkTextObj.GetComponent<RectTransform>();
        rktRect.anchorMin = Vector2.zero;
        rktRect.anchorMax = Vector2.one;
        rktRect.offsetMin = Vector2.zero;
        rktRect.offsetMax = Vector2.zero;
        var rkTmp = rkTextObj.GetComponent<TextMeshProUGUI>();
        rkTmp.text = "<b><color=#FDE68A>랭킹</color></b>";
        rkTmp.fontSize = 24f;
        rkTmp.alignment = TextAlignmentOptions.Center;
        rkTmp.raycastTarget = false;
        if (koreanFont != null) rkTmp.font = koreanFont;
    }

    private GameObject CreateCleanMenuButton(Transform parent, string richText, Action onClick, Color textColor, float width = 720f, float height = 82f, float fontSize = 26f)
    {
        string cleanName = System.Text.RegularExpressions.Regex.Replace(richText, "<.*?>", "").Trim();
        var btnObj = new GameObject("Btn_" + cleanName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        btnObj.transform.SetParent(parent, false);
        var rect = btnObj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(width, height);

        var img = btnObj.GetComponent<Image>();
        if (btnMenuSprite != null)
        {
            img.sprite = btnMenuSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }
        else
        {
            HDungeonUITheme.StyleButton(img, HDungeonUITheme.ButtonStyle.Primary);
        }

        var dungeonBtn = btnObj.GetComponent<HDungeonUIButton>();
        var btn = btnObj.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            dungeonBtn.AnimateClick(() => onClick?.Invoke());
        });

        var tObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(btnObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = new Vector2(30f, 0f);
        tRect.offsetMax = new Vector2(-30f, 0f);
        var tm = tObj.GetComponent<TextMeshProUGUI>();
        tm.raycastTarget = false;
        tm.text = richText;
        tm.fontSize = fontSize;
        tm.fontStyle = FontStyles.Bold;
        tm.characterSpacing = 1f;
        tm.alignment = TextAlignmentOptions.Center;
        tm.color = textColor;
        if (koreanFont != null) tm.font = koreanFont;

        return btnObj;
    }

    // =========================================================================
    // 2. 스테이지 선택 패널 (고대비·고가시성 다크 판타지 레이아웃)
    // =========================================================================
    private void CreateStageCarouselPanel()
    {
        stageSelectPanel = new GameObject("Panel_StageSelect", typeof(RectTransform));
        stageSelectPanel.transform.SetParent(_safeAreaContentTransform, false);

        var rect = stageSelectPanel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // 1) 3D 부유 섬 디오라마 캐러셀 생성
        var carousel = HDungeonStagePreviewCarousel.CreateOrGet();
        if (carousel != null) carousel.OnStageChanged = null;

        // 2) 3D 프리뷰 렌더 텍스처 RawImage
        var rawObj = new GameObject("DioramaRawImage", typeof(RectTransform), typeof(RawImage), typeof(HCarouselSwipeHandler));
        rawObj.transform.SetParent(stageSelectPanel.transform, false);
        var rawRect = rawObj.GetComponent<RectTransform>();
        rawRect.anchorMin = Vector2.zero;
        rawRect.anchorMax = Vector2.one;
        rawRect.offsetMin = Vector2.zero;
        rawRect.offsetMax = Vector2.zero;

        _dioramaRawImage = rawObj.GetComponent<RawImage>();
        _dioramaRawImage.texture = carousel.GetRenderTexture();
        _dioramaRawImage.color = Color.white;
        _dioramaRawImage.raycastTarget = true;

        var swipe = rawObj.GetComponent<HCarouselSwipeHandler>();
        swipe.Init(
            onSwipeLeft: () => carousel.NextStage(),
            onSwipeRight: () => carousel.PrevStage()
        );

        // 3) 상단 네비게이션 바 (좌: 프로필 카드 / 중: STAGE SELECT & 층별 탭 바 / 우: 랭킹·설정·타이틀)
        CreateTopNavigation(stageSelectPanel.transform, carousel);

        // 4) 좌/우 대형 고가시성 캐러셀 이동 버튼 (3D 섬 외곽 여백 X = ±675에 배치하여 겹침 완벽 방지)
        CreateCarouselArrows(stageSelectPanel.transform, carousel);

        // 5) 하단 3분할 고가시성 스테이지 브리핑 & 액션 바 (좌: 별 수집 & 가이드 / 중: 스테이지 브리핑 카드 / 우: 던전 입장)
        CreateBottomStageCommandBar(stageSelectPanel.transform, carousel);

        // 6) 토스트 메시지 컨테이너
        CreateToastContainer(stageSelectPanel.transform);

        // 7) 캐러셀 이벤트 바인딩 및 즉시 갱신
        carousel.OnStageChanged += OnCarouselStageChanged;
        RefreshCarouselUI(carousel.CurrentIndex);
    }

    private void StyleHighContrastCard(GameObject obj, Image img, Color bgColor, Color borderColor)
    {
        if (panelStoneSprite != null)
        {
            img.sprite = panelStoneSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }
        else
        {
            img.color = bgColor;
            var outline = obj.GetComponent<Outline>();
            if (outline == null) outline = obj.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(2f, -2f);
        }

        var shadow = obj.GetComponent<Shadow>();
        if (shadow == null) shadow = obj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(0f, -4f);
    }

    private void StyleHighContrastButton(GameObject obj, Image img, Color bgColor, Color borderColor)
    {
        if (btnBackSprite != null)
        {
            img.sprite = btnBackSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }
        else
        {
            img.color = bgColor;
            var outline = obj.GetComponent<Outline>();
            if (outline == null) outline = obj.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(2f, -2f);
        }
    }

    private void CreateTopNavigation(Transform parent, HDungeonStagePreviewCarousel carousel)
    {
        // A. 좌측 상단: 지휘관 프로필 카드
        CreateTitleProfileBadge(parent);

        // B. 중앙 상단: 스테이지 선택 타이틀 (모든 곳에 한글 적용)
        var centerHeaderObj = new GameObject("TopCenterHeader", typeof(RectTransform));
        centerHeaderObj.transform.SetParent(parent, false);
        var chRect = centerHeaderObj.GetComponent<RectTransform>();
        chRect.anchorMin = new Vector2(0.5f, 1f);
        chRect.anchorMax = new Vector2(0.5f, 1f);
        chRect.pivot = new Vector2(0.5f, 1f);
        chRect.anchoredPosition = new Vector2(0f, -14f);
        chRect.sizeDelta = new Vector2(760f, 76f);

        var stTitleObj = new GameObject("StageSelectTitle", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(Shadow));
        stTitleObj.transform.SetParent(centerHeaderObj.transform, false);
        var sttRect = stTitleObj.GetComponent<RectTransform>();
        sttRect.anchorMin = new Vector2(0f, 0f);
        sttRect.anchorMax = new Vector2(1f, 1f);
        sttRect.offsetMin = Vector2.zero;
        sttRect.offsetMax = Vector2.zero;
        var stTitle = stTitleObj.GetComponent<TextMeshProUGUI>();
        stTitle.text = "스테이지 선택";
        stTitle.fontSize = 50f;
        stTitle.fontStyle = FontStyles.Bold;
        stTitle.characterSpacing = 8f;
        stTitle.alignment = TextAlignmentOptions.Center;
        stTitle.color = new Color(1.0f, 0.95f, 0.78f);
        stTitle.raycastTarget = false;
        if (koreanFont != null) stTitle.font = koreanFont;

        var stShadow = stTitleObj.GetComponent<Shadow>();
        stShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
        stShadow.effectDistance = new Vector2(0f, -3f);

        // C. 상단 층별 빠른 이동 탭 바 (1층 ~ 5층 + 신규) - 큼직하고 차분한 고대비 디자인 (지저분한 별 모양 제거)
        var stepBarObj = new GameObject("FloorStepNavigationBar", typeof(RectTransform), typeof(Image), typeof(Outline));
        stepBarObj.transform.SetParent(parent, false);
        var sbRect = stepBarObj.GetComponent<RectTransform>();
        sbRect.anchorMin = new Vector2(0.5f, 1f);
        sbRect.anchorMax = new Vector2(0.5f, 1f);
        sbRect.pivot = new Vector2(0.5f, 1f);
        sbRect.anchoredPosition = new Vector2(0f, -92f);
        sbRect.sizeDelta = new Vector2(936f, 62f);

        var sbBg = stepBarObj.GetComponent<Image>();
        sbBg.color = new Color(0.06f, 0.05f, 0.04f, 0.94f);
        sbBg.raycastTarget = false;

        var sbOut = stepBarObj.GetComponent<Outline>();
        sbOut.effectColor = new Color(0.65f, 0.48f, 0.22f, 0.85f);
        sbOut.effectDistance = new Vector2(1.5f, -1.5f);

        string[] floorNames = { "1층", "2층", "3층", "4층", "5층" };
        float nodeWidth = 158f;
        float nodeSpacing = 10f;
        float totalW = 5 * nodeWidth + 4 * nodeSpacing;
        float startX = -totalW * 0.5f + nodeWidth * 0.5f;

        for (int i = 0; i < 5; i++)
        {
            int slotIndex = i + 1;
            var nodeObj = new GameObject($"FloorStep_{slotIndex}", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(HDungeonUIButton));
            nodeObj.transform.SetParent(stepBarObj.transform, false);
            var nRect = nodeObj.GetComponent<RectTransform>();
            nRect.anchorMin = new Vector2(0.5f, 0.5f);
            nRect.anchorMax = new Vector2(0.5f, 0.5f);
            nRect.pivot = new Vector2(0.5f, 0.5f);
            nRect.anchoredPosition = new Vector2(startX + i * (nodeWidth + nodeSpacing), 0f);
            nRect.sizeDelta = new Vector2(nodeWidth, 50f);

            var nBg = nodeObj.GetComponent<Image>();
            nBg.color = new Color(0.14f, 0.11f, 0.09f, 0.98f);
            _stepNodeBgs[i] = nBg;

            var nOutline = nodeObj.GetComponent<Outline>();
            nOutline.effectColor = new Color(0.55f, 0.42f, 0.24f, 0.9f);
            nOutline.effectDistance = new Vector2(1.8f, -1.8f);
            _stepNodeOutlines[i] = nOutline;

            var nBtn = nodeObj.GetComponent<Button>();
            if (nBtn != null)
            {
                nBtn.transition = Selectable.Transition.None;
                var nav = nBtn.navigation;
                nav.mode = Navigation.Mode.None;
                nBtn.navigation = nav;
            }
            var ndBtn = nodeObj.GetComponent<HDungeonUIButton>();
            if (ndBtn != null) ndBtn.SetNormalColor(nBg.color);
            nBtn.onClick.AddListener(() =>
            {
                PlayButtonClickSound();
                ndBtn.AnimateClick(() => carousel.SetIndex(slotIndex));
            });

            var lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblObj.transform.SetParent(nodeObj.transform, false);
            var lRect = lblObj.GetComponent<RectTransform>();
            lRect.anchorMin = new Vector2(0f, 0.44f);
            lRect.anchorMax = new Vector2(1f, 0.98f);
            lRect.offsetMin = Vector2.zero;
            lRect.offsetMax = Vector2.zero;
            var lTmp = lblObj.GetComponent<TextMeshProUGUI>();
            lTmp.text = $"<b>{floorNames[i]}</b>";
            lTmp.fontSize = 18.5f;
            lTmp.alignment = TextAlignmentOptions.Center;
            lTmp.raycastTarget = false;
            if (koreanFont != null) lTmp.font = koreanFont;
            _stepNodeLabels[i] = lTmp;

            var subObj = new GameObject("SubStatus", typeof(RectTransform), typeof(TextMeshProUGUI));
            subObj.transform.SetParent(nodeObj.transform, false);
            var sRect = subObj.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0f, 0.04f);
            sRect.anchorMax = new Vector2(1f, 0.46f);
            sRect.offsetMin = Vector2.zero;
            sRect.offsetMax = Vector2.zero;
            var sTmp = subObj.GetComponent<TextMeshProUGUI>();
            sTmp.text = "도전 가능";
            sTmp.fontSize = 14.5f;
            sTmp.alignment = TextAlignmentOptions.Center;
            sTmp.raycastTarget = false;
            if (koreanFont != null) sTmp.font = koreanFont;
            _stepNodeSubLabels[i] = sTmp;
        }

        // D. 우측 상단 버튼 그룹 (랭킹 / 설정 / 타이틀)
        CreateTopRightActionBtn(parent, "Btn_StageRanking", new Vector2(-372f, -28f), new Vector2(154f, 68f), "<b><color=#FDE68A>랭킹</color></b>", () => ShowRanking());
        CreateTopRightActionBtn(parent, "Btn_StageSettings", new Vector2(-204f, -28f), new Vector2(154f, 68f), "<b><color=#FFF4D0>설정</color></b>", () => HDungeonSettingsModal.Open(isGameScene: false));
        CreateTopRightActionBtn(parent, "Btn_BackToTitle", new Vector2(-36f, -28f), new Vector2(154f, 68f), "<b><color=#FFF4D0>← 타이틀</color></b>", () => ShowTitle());
    }

    private void CreateTopRightActionBtn(Transform parent, string name, Vector2 anchoredPos, Vector2 size, string label, Action onClick)
    {
        var btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        btnObj.transform.SetParent(parent, false);
        var rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;

        var img = btnObj.GetComponent<Image>();
        StyleHighContrastButton(btnObj, img, new Color(0.14f, 0.11f, 0.08f, 0.96f), new Color(0.85f, 0.65f, 0.30f, 0.95f));

        var btn = btnObj.GetComponent<Button>();
        if (btn != null)
        {
            btn.transition = Selectable.Transition.None;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
        }
        var dBtn = btnObj.GetComponent<HDungeonUIButton>();
        btn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            dBtn.AnimateClick(() => onClick?.Invoke());
        });

        var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(btnObj.transform, false);
        var tRect = txtObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;
        var tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 22f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        if (koreanFont != null) tmp.font = koreanFont;
    }

    private void CreateCarouselArrows(Transform parent, HDungeonStagePreviewCarousel carousel)
    {
        // 3D 부유 섬과 절대 겹치지 않도록 좌/우 외곽 여백(X = ±680)에 큼직하고 선명하게 배치
        _btnPrevStage = CreateSingleArrowButton(parent, "Btn_PrevStage", new Vector2(-680f, 18f), "◀", "이전 층", () => carousel.PrevStage(), out _arrowLeftCg);
        _btnNextStage = CreateSingleArrowButton(parent, "Btn_NextStage", new Vector2(680f, 18f), "▶", "다음 층", () => carousel.NextStage(), out _arrowRightCg);
    }

    private Button CreateSingleArrowButton(Transform parent, string name, Vector2 pos, string symbol, string subLabel, Action onClick, out CanvasGroup cg)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton), typeof(CanvasGroup));
        obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(114f, 134f);

        cg = obj.GetComponent<CanvasGroup>();

        var img = obj.GetComponent<Image>();
        StyleHighContrastCard(obj, img, new Color(0.10f, 0.08f, 0.06f, 0.96f), new Color(0.95f, 0.74f, 0.28f, 0.98f));

        var btn = obj.GetComponent<Button>();
        if (btn != null)
        {
            btn.transition = Selectable.Transition.None;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
        }
        var dBtn = obj.GetComponent<HDungeonUIButton>();
        btn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            dBtn.AnimateClick(() => onClick?.Invoke());
        });

        var txtObj = new GameObject("ArrowSymbol", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(obj.transform, false);
        var tRect = txtObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0f, 0.34f);
        tRect.anchorMax = new Vector2(1f, 0.96f);
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;
        var tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.text = $"<b>{symbol}</b>";
        tmp.fontSize = 48f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(1.0f, 0.95f, 0.76f);
        tmp.raycastTarget = false;
        if (koreanFont != null) tmp.font = koreanFont;

        var subObj = new GameObject("SubLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        subObj.transform.SetParent(obj.transform, false);
        var sRect = subObj.GetComponent<RectTransform>();
        sRect.anchorMin = new Vector2(0f, 0.06f);
        sRect.anchorMax = new Vector2(1f, 0.36f);
        sRect.offsetMin = Vector2.zero;
        sRect.offsetMax = Vector2.zero;
        var sTmp = subObj.GetComponent<TextMeshProUGUI>();
        sTmp.text = $"<b>{subLabel}</b>";
        sTmp.fontSize = 17.5f;
        sTmp.alignment = TextAlignmentOptions.Center;
        sTmp.color = new Color(0.96f, 0.84f, 0.56f);
        sTmp.raycastTarget = false;
        if (koreanFont != null) sTmp.font = koreanFont;

        return btn;
    }

    // =========================================================================
    // 하단 3분할 깔끔한 고가시성 스테이지 브리핑 & 액션 바
    // - 좌측 하단: 원정 달성도 (0 / 15)
    // - 중앙 하단: 단순화된 브리핑 카드 (상태 배지 + 큼직한 층 제목 + 1줄 안내 + 내 최고 기록)
    // - 우측 하단: 대형 던전 입장 버튼 (완전 한글화)
    // =========================================================================
    private void CreateBottomStageCommandBar(Transform parent, HDungeonStagePreviewCarousel carousel)
    {
        // ─────────────────────────────────────────────────────────────────────
        // 1. 좌측 하단: 원정 달성도 카드 (330 x 106)
        // ─────────────────────────────────────────────────────────────────────
        var leftCardObj = new GameObject("BottomLeftStarAndGuidePanel", typeof(RectTransform), typeof(Image));
        leftCardObj.transform.SetParent(parent, false);
        var lcRect = leftCardObj.GetComponent<RectTransform>();
        lcRect.anchorMin = new Vector2(0f, 0f);
        lcRect.anchorMax = new Vector2(0f, 0f);
        lcRect.pivot = new Vector2(0f, 0f);
        lcRect.anchoredPosition = new Vector2(36f, 24f);
        lcRect.sizeDelta = new Vector2(330f, 106f);

        var lcImg = leftCardObj.GetComponent<Image>();
        StyleHighContrastCard(leftCardObj, lcImg, new Color(0.08f, 0.06f, 0.05f, 0.96f), new Color(0.85f, 0.65f, 0.30f, 0.95f));

        var starHeaderObj = new GameObject("StarHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
        starHeaderObj.transform.SetParent(leftCardObj.transform, false);
        var shRect = starHeaderObj.GetComponent<RectTransform>();
        shRect.anchorMin = new Vector2(0f, 1f);
        shRect.anchorMax = new Vector2(1f, 1f);
        shRect.pivot = new Vector2(0.5f, 1f);
        shRect.anchoredPosition = new Vector2(0f, -12f);
        shRect.sizeDelta = new Vector2(-28f, 30f);
        var shTmp = starHeaderObj.GetComponent<TextMeshProUGUI>();
        shTmp.text = "<b><color=#FDE68A>원정 달성도</color></b>";
        shTmp.fontSize = 20f;
        shTmp.alignment = TextAlignmentOptions.MidlineLeft;
        shTmp.raycastTarget = false;
        if (koreanFont != null) shTmp.font = koreanFont;

        // 진행도 바 트랙
        var trackObj = new GameObject("StarProgressTrack", typeof(RectTransform), typeof(Image), typeof(Outline));
        trackObj.transform.SetParent(leftCardObj.transform, false);
        var trRect = trackObj.GetComponent<RectTransform>();
        trRect.anchorMin = new Vector2(0f, 1f);
        trRect.anchorMax = new Vector2(1f, 1f);
        trRect.pivot = new Vector2(0.5f, 1f);
        trRect.anchoredPosition = new Vector2(0f, -48f);
        trRect.sizeDelta = new Vector2(-28f, 38f);
        var trImg = trackObj.GetComponent<Image>();
        trImg.color = new Color(0.04f, 0.03f, 0.03f, 0.98f);
        trImg.raycastTarget = false;
        var trOut = trackObj.GetComponent<Outline>();
        trOut.effectColor = new Color(0.65f, 0.48f, 0.24f, 0.9f);
        trOut.effectDistance = new Vector2(1.5f, -1.5f);

        var fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(trackObj.transform, false);
        var flRect = fillObj.GetComponent<RectTransform>();
        flRect.anchorMin = new Vector2(0f, 0f);
        flRect.anchorMax = new Vector2(0f, 1f);
        flRect.offsetMin = new Vector2(2f, 2f);
        flRect.offsetMax = new Vector2(-2f, -2f);
        _starRewardsFill = fillObj.GetComponent<Image>();
        _starRewardsFill.color = new Color(0.92f, 0.64f, 0.14f, 0.95f);
        _starRewardsFill.raycastTarget = false;

        var starCountObj = new GameObject("StarCountText", typeof(RectTransform), typeof(TextMeshProUGUI));
        starCountObj.transform.SetParent(trackObj.transform, false);
        var scRect = starCountObj.GetComponent<RectTransform>();
        scRect.anchorMin = Vector2.zero;
        scRect.anchorMax = Vector2.one;
        scRect.offsetMin = Vector2.zero;
        scRect.offsetMax = Vector2.zero;
        _starRewardsText = starCountObj.GetComponent<TextMeshProUGUI>();
        _starRewardsText.text = "<b>0 / 15</b>";
        _starRewardsText.fontSize = 21f;
        _starRewardsText.alignment = TextAlignmentOptions.Center;
        _starRewardsText.color = Color.white;
        _starRewardsText.raycastTarget = false;
        if (koreanFont != null) _starRewardsText.font = koreanFont;

        // ─────────────────────────────────────────────────────────────────────
        // 2. 중앙 하단: 단순화된 고대비 스테이지 브리핑 카드 (820 x 160)
        // ─────────────────────────────────────────────────────────────────────
        var centerCardObj = new GameObject("CenterStageInfoCard", typeof(RectTransform), typeof(Image));
        centerCardObj.transform.SetParent(parent, false);
        var ccRect = centerCardObj.GetComponent<RectTransform>();
        ccRect.anchorMin = new Vector2(0.5f, 0f);
        ccRect.anchorMax = new Vector2(0.5f, 0f);
        ccRect.pivot = new Vector2(0.5f, 0f);
        ccRect.anchoredPosition = new Vector2(0f, 24f);
        ccRect.sizeDelta = new Vector2(820f, 160f);

        var ccImg = centerCardObj.GetComponent<Image>();
        StyleHighContrastCard(centerCardObj, ccImg, new Color(0.07f, 0.06f, 0.05f, 0.97f), new Color(0.95f, 0.74f, 0.28f, 0.98f));

        // [상단 행] 상태 배지 필(좌) + 대형 스테이지 제목(우)
        var statusPillObj = new GameObject("StatusBadgePill", typeof(RectTransform), typeof(Image), typeof(Outline));
        statusPillObj.transform.SetParent(centerCardObj.transform, false);
        var spRect = statusPillObj.GetComponent<RectTransform>();
        spRect.anchorMin = new Vector2(0f, 1f);
        spRect.anchorMax = new Vector2(0f, 1f);
        spRect.pivot = new Vector2(0f, 1f);
        spRect.anchoredPosition = new Vector2(22f, -16f);
        spRect.sizeDelta = new Vector2(130f, 40f);
        _statusBadgeBg = statusPillObj.GetComponent<Image>();
        _statusBadgeBg.color = new Color(0.55f, 0.34f, 0.08f, 1f);
        _statusBadgeBg.raycastTarget = false;
        var spOut = statusPillObj.GetComponent<Outline>();
        spOut.effectColor = new Color(1.0f, 0.82f, 0.32f, 0.95f);
        spOut.effectDistance = new Vector2(1.5f, -1.5f);

        var statusTxtObj = new GameObject("Text_Status", typeof(RectTransform), typeof(TextMeshProUGUI));
        statusTxtObj.transform.SetParent(statusPillObj.transform, false);
        var stRect = statusTxtObj.GetComponent<RectTransform>();
        stRect.anchorMin = Vector2.zero;
        stRect.anchorMax = Vector2.one;
        stRect.offsetMin = Vector2.zero;
        stRect.offsetMax = Vector2.zero;
        _stageStatusText = statusTxtObj.GetComponent<TextMeshProUGUI>();
        _stageStatusText.text = "<b>도전 가능</b>";
        _stageStatusText.fontSize = 19.5f;
        _stageStatusText.alignment = TextAlignmentOptions.Center;
        _stageStatusText.color = new Color(1.0f, 0.96f, 0.82f);
        _stageStatusText.raycastTarget = false;
        if (koreanFont != null) _stageStatusText.font = koreanFont;

        // 스테이지 제목
        var titleObj = new GameObject("Text_StageTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(centerCardObj.transform, false);
        var ttRect = titleObj.GetComponent<RectTransform>();
        ttRect.anchorMin = new Vector2(0f, 1f);
        ttRect.anchorMax = new Vector2(1f, 1f);
        ttRect.pivot = new Vector2(0f, 1f);
        ttRect.offsetMin = new Vector2(166f, -58f);
        ttRect.offsetMax = new Vector2(-24f, -12f);
        _stageTitleText = titleObj.GetComponent<TextMeshProUGUI>();
        _stageTitleText.text = "<b>1층 : 잊혀진 회랑</b>";
        _stageTitleText.fontSize = 33f;
        _stageTitleText.alignment = TextAlignmentOptions.MidlineLeft;
        _stageTitleText.color = new Color(1.0f, 0.96f, 0.82f);
        _stageTitleText.enableWordWrapping = false;
        _stageTitleText.raycastTarget = false;
        if (koreanFont != null) _stageTitleText.font = koreanFont;

        // [중단 행] 핵심 스테이지 설명 (큼직하고 또렷한 1줄 텍스트)
        var descObj = new GameObject("Text_StageDesc", typeof(RectTransform), typeof(TextMeshProUGUI));
        descObj.transform.SetParent(centerCardObj.transform, false);
        var dcRect = descObj.GetComponent<RectTransform>();
        dcRect.anchorMin = new Vector2(0f, 0f);
        dcRect.anchorMax = new Vector2(1f, 1f);
        dcRect.offsetMin = new Vector2(24f, 54f);
        dcRect.offsetMax = new Vector2(-24f, -58f);
        _stageDescText = descObj.GetComponent<TextMeshProUGUI>();
        _stageDescText.text = "기본 점프와 슬라임 도약 카드로 고대 유적의 단차를 돌파하세요.";
        _stageDescText.fontSize = 21.5f;
        _stageDescText.alignment = TextAlignmentOptions.MidlineLeft;
        _stageDescText.color = new Color(0.96f, 0.91f, 0.80f);
        _stageDescText.enableWordWrapping = false;
        _stageDescText.overflowMode = TextOverflowModes.Ellipsis;
        _stageDescText.raycastTarget = false;
        if (koreanFont != null) _stageDescText.font = koreanFont;

        // [하단 행] 최고 기록 단일 인셋 바 (단순화)
        var bottomBarObj = new GameObject("BottomInfoStrip", typeof(RectTransform), typeof(Image));
        bottomBarObj.transform.SetParent(centerCardObj.transform, false);
        var bbRect = bottomBarObj.GetComponent<RectTransform>();
        bbRect.anchorMin = new Vector2(0f, 0f);
        bbRect.anchorMax = new Vector2(1f, 0f);
        bbRect.pivot = new Vector2(0.5f, 0f);
        bbRect.anchoredPosition = new Vector2(0f, 12f);
        bbRect.sizeDelta = new Vector2(-36f, 42f);
        var bbImg = bottomBarObj.GetComponent<Image>();
        bbImg.color = new Color(0.13f, 0.10f, 0.08f, 0.98f);
        bbImg.raycastTarget = false;

        var recObj = new GameObject("Text_StageRecord", typeof(RectTransform), typeof(TextMeshProUGUI));
        recObj.transform.SetParent(bottomBarObj.transform, false);
        var recRect = recObj.GetComponent<RectTransform>();
        recRect.anchorMin = Vector2.zero;
        recRect.anchorMax = Vector2.one;
        recRect.offsetMin = new Vector2(20f, 0f);
        recRect.offsetMax = new Vector2(-20f, 0f);
        _stageRecordText = recObj.GetComponent<TextMeshProUGUI>();
        _stageRecordText.text = "<b><color=#D9BF8C>내 최고 기록 :</color> <color=#B8AFA6>--:--.--</color></b>";
        _stageRecordText.fontSize = 20f;
        _stageRecordText.alignment = TextAlignmentOptions.Center;
        _stageRecordText.enableWordWrapping = false;
        _stageRecordText.raycastTarget = false;
        if (koreanFont != null) _stageRecordText.font = koreanFont;

        // ─────────────────────────────────────────────────────────────────────
        // 3. 우측 하단: 대형 고딕 던전 입장 버튼 (330 x 160)
        // ─────────────────────────────────────────────────────────────────────
        var playBtnObj = new GameObject("Btn_PLAY", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        playBtnObj.transform.SetParent(parent, false);
        var pbRect = playBtnObj.GetComponent<RectTransform>();
        pbRect.anchorMin = new Vector2(1f, 0f);
        pbRect.anchorMax = new Vector2(1f, 0f);
        pbRect.pivot = new Vector2(1f, 0f);
        pbRect.anchoredPosition = new Vector2(-36f, 24f);
        pbRect.sizeDelta = new Vector2(330f, 160f);

        _btnPlayImg = playBtnObj.GetComponent<Image>();
        if (btnMenuSprite != null)
        {
            _btnPlayImg.sprite = btnMenuSprite;
            _btnPlayImg.type = Image.Type.Sliced;
            _btnPlayImg.color = Color.white;
        }
        else
        {
            StyleHighContrastCard(playBtnObj, _btnPlayImg, new Color(0.24f, 0.16f, 0.08f, 0.98f), new Color(1.0f, 0.80f, 0.30f, 1f));
        }

        var playOutline = playBtnObj.GetComponent<Outline>() ?? playBtnObj.AddComponent<Outline>();
        playOutline.effectColor = new Color(1.0f, 0.82f, 0.32f, 0.95f);
        playOutline.effectDistance = new Vector2(2f, -2f);

        _btnPlay = playBtnObj.GetComponent<Button>();
        if (_btnPlay != null)
        {
            _btnPlay.transition = Selectable.Transition.None;
            var nav = _btnPlay.navigation;
            nav.mode = Navigation.Mode.None;
            _btnPlay.navigation = nav;
        }
        var pbDbtn = playBtnObj.GetComponent<HDungeonUIButton>();

        var pbtObj = new GameObject("Text_Main", typeof(RectTransform), typeof(TextMeshProUGUI));
        pbtObj.transform.SetParent(playBtnObj.transform, false);
        var pbtRect = pbtObj.GetComponent<RectTransform>();
        pbtRect.anchorMin = new Vector2(0f, 0.36f);
        pbtRect.anchorMax = new Vector2(1f, 0.90f);
        pbtRect.offsetMin = Vector2.zero;
        pbtRect.offsetMax = Vector2.zero;
        _btnPlayText = pbtObj.GetComponent<TextMeshProUGUI>();
        _btnPlayText.text = "<b><color=#FFF6D6>던전 입장</color></b>";
        _btnPlayText.fontSize = 42f;
        _btnPlayText.alignment = TextAlignmentOptions.Center;
        _btnPlayText.raycastTarget = false;
        if (koreanFont != null) _btnPlayText.font = koreanFont;

        var pbsObj = new GameObject("Text_Sub", typeof(RectTransform), typeof(TextMeshProUGUI));
        pbsObj.transform.SetParent(playBtnObj.transform, false);
        var pbsRect = pbsObj.GetComponent<RectTransform>();
        pbsRect.anchorMin = new Vector2(0f, 0.12f);
        pbsRect.anchorMax = new Vector2(1f, 0.40f);
        pbsRect.offsetMin = Vector2.zero;
        pbsRect.offsetMax = Vector2.zero;
        _btnPlaySubText = pbsObj.GetComponent<TextMeshProUGUI>();
        _btnPlaySubText.text = "<b><color=#FDE047>1층 입장</color></b>";
        _btnPlaySubText.fontSize = 19f;
        _btnPlaySubText.alignment = TextAlignmentOptions.Center;
        _btnPlaySubText.raycastTarget = false;
        if (koreanFont != null) _btnPlaySubText.font = koreanFont;

        _btnPlay.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            pbDbtn.AnimateClick(() => OnPlayButtonClicked(carousel.CurrentIndex));
        });
    }

    private void CreateToastContainer(Transform parent)
    {
        _toastRoot = new GameObject("ToastContainer", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        _toastRoot.transform.SetParent(parent, false);
        var tRect = _toastRoot.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0.5f, 0.52f);
        tRect.anchorMax = new Vector2(0.5f, 0.52f);
        tRect.pivot = new Vector2(0.5f, 0.5f);
        tRect.sizeDelta = new Vector2(760f, 84f);

        var tImg = _toastRoot.GetComponent<Image>();
        StyleHighContrastCard(_toastRoot, tImg, new Color(0.08f, 0.06f, 0.05f, 0.96f), new Color(0.95f, 0.74f, 0.28f, 0.98f));

        _toastCg = _toastRoot.GetComponent<CanvasGroup>();
        _toastCg.alpha = 0f;
        _toastCg.blocksRaycasts = false;

        var ttObj = new GameObject("ToastText", typeof(RectTransform), typeof(TextMeshProUGUI));
        ttObj.transform.SetParent(_toastRoot.transform, false);
        var ttRect = ttObj.GetComponent<RectTransform>();
        ttRect.anchorMin = Vector2.zero;
        ttRect.anchorMax = Vector2.one;
        ttRect.offsetMin = new Vector2(25f, 0f);
        ttRect.offsetMax = new Vector2(-25f, 0f);
        _toastText = ttObj.GetComponent<TextMeshProUGUI>();
        _toastText.fontSize = 23f;
        _toastText.alignment = TextAlignmentOptions.Center;
        _toastText.color = new Color(1.0f, 0.95f, 0.82f);
        _toastText.raycastTarget = false;
        if (koreanFont != null) _toastText.font = koreanFont;
    }

    public void ShowToast(string message)
    {
        if (_toastRoot == null || _toastCg == null || _toastText == null) return;
        _toastText.text = message;

        _toastRoot.transform.DOKill();
        _toastCg.DOKill();

        _toastRoot.transform.localScale = Vector3.one * 0.88f;
        _toastCg.alpha = 0f;

        _toastRoot.transform.DOScale(1.0f, 0.25f).SetEase(Ease.OutBack);
        _toastCg.DOFade(1.0f, 0.25f).OnComplete(() =>
        {
            _toastCg.DOFade(0f, 0.45f).SetDelay(2.2f);
        });
    }

    private void OnPlayButtonClicked(int currentIndex)
    {
        int unlockedStage = PlayerPrefs.GetInt("UnlockedStage", 1);

        if (currentIndex > unlockedStage)
        {
            ShowToast($"이전 층을 먼저 클리어해야 도전할 수 있습니다! (현재 도전 가능: {unlockedStage}층)");
            return;
        }

        StartStage(currentIndex);
    }

    private void OnCarouselStageChanged(int currentIndex)
    {
        RefreshCarouselUI(currentIndex);
    }

    private void RefreshCarouselUI(int currentIndex)
    {
        totalStages = 5;
        int unlockedStage = Mathf.Clamp(PlayerPrefs.GetInt("UnlockedStage", 1), 1, totalStages);

        // 1. 좌/우 화살표 활성/불투명도 갱신
        if (_arrowLeftCg != null)
        {
            _arrowLeftCg.alpha = (currentIndex <= 1) ? 0.28f : 1.0f;
            _arrowLeftCg.interactable = (currentIndex > 1);
        }
        if (_arrowRightCg != null)
        {
            _arrowRightCg.alpha = (currentIndex >= HDungeonStagePreviewCarousel.TotalCarouselSlots) ? 0.28f : 1.0f;
            _arrowRightCg.interactable = (currentIndex < HDungeonStagePreviewCarousel.TotalCarouselSlots);
        }

        // 2. 상단 1~5 스텝 내비게이션 바 갱신 (높은 명도 대비 유지)
        for (int i = 0; i < 5; i++)
        {
            int slotNum = i + 1;
            bool isSelected = (slotNum == currentIndex);
            var rec = slotNum <= totalStages ? HStageRecordStore.Get(slotNum) : null;
            int stars = slotNum <= totalStages ? HStageRecordStore.GetStars(slotNum) : 0;
            bool isCleared = slotNum <= totalStages && (slotNum < unlockedStage || rec != null);
            bool isUnlocked = slotNum <= unlockedStage;

            if (_stepNodeBgs[i] != null)
            {
                Color targetNodeColor;
                if (isSelected)
                    targetNodeColor = new Color(0.44f, 0.28f, 0.10f, 1f);
                else if (isCleared)
                    targetNodeColor = new Color(0.18f, 0.15f, 0.11f, 0.98f);
                else
                    targetNodeColor = new Color(0.11f, 0.09f, 0.08f, 0.96f);

                _stepNodeBgs[i].color = targetNodeColor;
                var dBtn = _stepNodeBgs[i].GetComponent<HDungeonUIButton>();
                if (dBtn != null) dBtn.SetNormalColor(targetNodeColor);

                _stepNodeBgs[i].transform.localScale = isSelected ? Vector3.one * 1.05f : Vector3.one;
            }

            if (_stepNodeOutlines[i] != null)
            {
                _stepNodeOutlines[i].effectColor = isSelected
                    ? new Color(1.0f, 0.85f, 0.32f, 1f)
                    : (isCleared ? new Color(0.76f, 0.58f, 0.28f, 0.90f) : new Color(0.45f, 0.36f, 0.28f, 0.80f));
            }

            if (_stepNodeLabels[i] != null)
            {
                _stepNodeLabels[i].color = isSelected
                    ? new Color(1.0f, 0.98f, 0.88f, 1f)
                    : (isUnlocked ? new Color(0.98f, 0.88f, 0.64f, 1f) : new Color(0.80f, 0.75f, 0.68f, 1f));
            }

            if (_stepNodeSubLabels[i] != null)
            {
                if (!isUnlocked)
                {
                    _stepNodeSubLabels[i].text = "<b><color=#B8AFA6>잠김</color></b>";
                }
                else if (isCleared)
                {
                    _stepNodeSubLabels[i].text = "<b><color=#86EFAC>완료</color></b>";
                }
                else
                {
                    _stepNodeSubLabels[i].text = "<b><color=#FDE047>도전 가능</color></b>";
                }
            }
        }

        // 3. 중앙 브리핑 카드: 스테이지 제목 및 핵심 설명 갱신
        if (_stageTitleText != null)
        {
            switch (currentIndex)
            {
                case 1: _stageTitleText.text = "<b>1층 : 잊혀진 회랑</b>  <size=20><color=#86EFAC>[입문]</color></size>"; break;
                case 2: _stageTitleText.text = "<b>2층 : 룬의 디딤돌</b>  <size=20><color=#FDE047>[초급]</color></size>"; break;
                case 3: _stageTitleText.text = "<b>3층 : 중력의 균열</b>  <size=20><color=#FDBA74>[중급]</color></size>"; break;
                case 4: _stageTitleText.text = "<b>4층 : 마왕의 결투장</b>  <size=20><color=#FCA5A5>[상급]</color></size>"; break;
                case 5: _stageTitleText.text = "<b><color=#FDE047>5층 : 마왕의 옥좌</color></b>  <size=20><color=#F87171>[최종장]</color></size>"; break;
            }
        }

        if (_stageDescText != null)
        {
            switch (currentIndex)
            {
                case 1: _stageDescText.text = "슬라임 도약과 고블린 가속, 슈퍼 바운스 카드로 유적의 단차를 돌파하세요."; break;
                case 2: _stageDescText.text = "공간 도약(텔레포트)과 대지 가교, 발판 거대화 카드로 용암 협곡을 돌파하세요."; break;
                case 3: _stageDescText.text = "공중 부유와 대지 가교, 슈퍼 바운스 카드로 심연의 균열을 극복하세요."; break;
                case 4: _stageDescText.text = "공간 도약과 투석기, 상승 기류 카드를 활용해 결투장의 정예 수호자를 제압하세요."; break;
                case 5: _stageDescText.text = "공중 부유와 상승 기류, 투석기 카드로 최후의 옥좌와 황금 포탈에 도달하세요!"; break;
            }
        }

        // 4. 상태 배지 필 갱신 (별 모양 없이 깔끔한 한글 텍스트 유지)
        var record = currentIndex <= totalStages ? HStageRecordStore.Get(currentIndex) : null;

        if (_stageStatusText != null && _statusBadgeBg != null)
        {
            bool isCleared = currentIndex < unlockedStage || record != null;
                bool isCurrent = currentIndex == unlockedStage;

                if (isCleared)
                {
                    _statusBadgeBg.color = new Color(0.08f, 0.42f, 0.26f, 1f);
                    _stageStatusText.text = "<b>완료</b>";
                    _stageStatusText.color = new Color(0.75f, 1.0f, 0.86f);
                }
                else if (isCurrent)
                {
                    _statusBadgeBg.color = new Color(0.62f, 0.36f, 0.08f, 1f);
                    _stageStatusText.text = "<b>도전 가능</b>";
                    _stageStatusText.color = new Color(1.0f, 0.96f, 0.80f);
                }
            else
            {
                _statusBadgeBg.color = new Color(0.22f, 0.20f, 0.18f, 1f);
                _stageStatusText.text = "<b>잠김</b>";
                _stageStatusText.color = new Color(0.82f, 0.78f, 0.74f);
            }
        }

        // 5. 하단 최고 기록 갱신 (제공 카드 등 지저분한 요소 제거, 내 최고 기록만 깔끔하게 중앙 정렬)
        if (_stageRecordText != null)
        {
            string myTimeStr = "<color=#B8AFA6>기록 없음</color>";
                if (record != null && record.bestTime > 0f)
                {
                    int m = Mathf.FloorToInt(record.bestTime / 60f);
                    float sec = record.bestTime % 60f;
                    myTimeStr = $"<color=#FBBF24>{m:00}:{sec:00.00}</color>";
                }

            _stageRecordText.text = $"<b><color=#D9BF8C>내 최고 기록 :</color> {myTimeStr}</b>";
        }

        if (_stageCardsInfoText != null)
        {
            _stageCardsInfoText.text = "";
        }

        // 6. 좌측 하단 원정 달성도 갱신 (항상 5개 스테이지 * 3 = 15 기준, 별 아이콘 제외)
        int totalCollectedStars = HStageRecordStore.GetTotalStars();
        int maxStars = 15;
        if (_starRewardsText != null) _starRewardsText.text = $"<b>{totalCollectedStars} / {maxStars}</b>";
        if (_starRewardsFill != null)
        {
            float fillRatio = Mathf.Clamp01((float)totalCollectedStars / maxStars);
            _starRewardsFill.rectTransform.anchorMax = new Vector2(fillRatio, 1f);
        }

        // 7. 우측 던전 입장 버튼 상태 갱신
        if (_btnPlayText != null)
        {
            if (currentIndex > unlockedStage)
            {
                _btnPlayText.text = "<b><size=34><color=#D6C7B2>잠김</color></size></b>";
                if (_btnPlaySubText != null) _btnPlaySubText.text = $"<b><color=#FCA5A5>{currentIndex - 1}층 클리어 필요</color></b>";
                if (_btnPlayImg != null) _btnPlayImg.color = new Color(0.60f, 0.56f, 0.52f, 1f);
            }
            else
            {
                _btnPlayText.text = "<b><size=42><color=#FFF6D6>던전 입장</color></size></b>";
                if (_btnPlaySubText != null) _btnPlaySubText.text = $"<b><color=#FDE047>{currentIndex}층 입장</color></b>";
                if (_btnPlayImg != null) _btnPlayImg.color = Color.white;
            }
        }
    }

    public void ShowTitle()
    {
        if (titlePanel == null || stageSelectPanel == null) BuildDungeonUI();
        if (_fullscreenBgImage != null && bgTitleSprite != null)
        {
            _fullscreenBgImage.sprite = bgTitleSprite;
        }

        HDungeonStagePreviewCarousel.Instance?.SetVisible(false);
        HDungeonTitle3DTorchRenderer.Instance?.SetVisible(true);

        ResetAllButtons(titlePanel);
        if (titlePanel != null)
        {
            var cg = titlePanel.GetComponent<CanvasGroup>();
            if (cg != null && !HDungeonStoryIntroCutscene.IsPlaying)
            {
                cg.alpha = 1f;
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }
            titlePanel.SetActive(true);
        }
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        if (rankingPanel != null) rankingPanel.SetActive(false);
    }

    public void ShowStageSelect()
    {
        if (titlePanel == null || stageSelectPanel == null) BuildDungeonUI();

        if (_fullscreenBgImage != null && bgStagesSprite != null)
        {
            _fullscreenBgImage.sprite = bgStagesSprite;
        }

        var carousel = HDungeonStagePreviewCarousel.Instance;
        if (carousel != null)
        {
            carousel.SetVisible(true);
            int unlocked = Mathf.Clamp(PlayerPrefs.GetInt("UnlockedStage", 1), 1, totalStages);
            carousel.SetIndexImmediate(unlocked);
            RefreshCarouselUI(unlocked);
        }
        HDungeonTitle3DTorchRenderer.Instance?.SetVisible(false);

        ResetAllButtons(stageSelectPanel);
        if (carousel != null && carousel.PreviewCamera != null)
        {
            carousel.PreviewCamera.Render();
        }
        if (titlePanel != null) titlePanel.SetActive(false);
        if (rankingPanel != null) rankingPanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(true);
    }

    public void ShowRanking()
    {
        if (titlePanel == null || stageSelectPanel == null || rankingPanel == null) BuildDungeonUI();
        if (_fullscreenBgImage != null && bgStagesSprite != null)
        {
            _fullscreenBgImage.sprite = bgStagesSprite;
        }

        HDungeonStagePreviewCarousel.Instance?.SetVisible(false);
        HDungeonTitle3DTorchRenderer.Instance?.SetVisible(true);

        ResetAllButtons(rankingPanel);
        if (titlePanel != null) titlePanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        rankingPanel.SetActive(true);
        _rankingPanelView.Open();
    }

    private void ResetAllButtons(GameObject panel)
    {
        if (panel == null) return;
        var buttons = panel.GetComponentsInChildren<Button>(true);
        foreach (var btn in buttons)
        {
            if (btn != null)
            {
                btn.transition = Selectable.Transition.None;
                var nav = btn.navigation;
                nav.mode = Navigation.Mode.None;
                btn.navigation = nav;
            }
        }
        var dButtons = panel.GetComponentsInChildren<HDungeonUIButton>(true);
        foreach (var b in dButtons)
        {
            if (b != null) b.ResetToRestState();
        }
    }

    public void RefreshStageSelectButtons()
    {
        var carousel = HDungeonStagePreviewCarousel.Instance;
        if (carousel != null)
        {
            int unlocked = Mathf.Clamp(PlayerPrefs.GetInt("UnlockedStage", 1), 1, totalStages);
            carousel.SetIndexImmediate(unlocked);
            RefreshCarouselUI(unlocked);
        }
        else
        {
            RefreshCarouselUI(1);
        }
    }

    public void StartStage(int stageIndex)
    {
        PlayerPrefs.SetInt("SelectedStage", stageIndex);
        PlayerPrefs.Save();

        HSceneLoadingOverlay.LoadScene("4_GameScene");
    }

    private void PlayButtonClickSound()
    {
        HSoundMng.PlayButtonClick();
    }
}

/// <summary>
/// 3D 디오라마 화면을 마우스 드래그 또는 모바일 터치 스와이프로 좌우 전환할 수 있게 해주는 핸들러
/// </summary>
public class HCarouselSwipeHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private Action _onSwipeLeft;
    private Action _onSwipeRight;
    private Vector2 _dragStartPos;
    private bool _swiped;

    public void Init(Action onSwipeLeft, Action onSwipeRight)
    {
        _onSwipeLeft = onSwipeLeft;
        _onSwipeRight = onSwipeRight;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        _dragStartPos = eventData.position;
        _swiped = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (_swiped) return;
        float deltaX = eventData.position.x - _dragStartPos.x;
        if (Mathf.Abs(deltaX) > 60f)
        {
            _swiped = true;
            if (deltaX < 0f) _onSwipeLeft?.Invoke();
            else _onSwipeRight?.Invoke();
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        _swiped = false;
    }
}
