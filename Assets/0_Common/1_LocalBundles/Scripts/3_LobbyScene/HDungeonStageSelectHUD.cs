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
/// 참조 디자인(media_1793882301373_8fa98d6b.jpg)을 완벽히 재현:
/// - 중앙 3D 부유 섬 디오라마 프리뷰 (스테이지별 발판/기믹 구조 시각화)
/// - 좌우 부유 섬 및 좌우 원형 스왑 화살표 버튼 (& 드래그 스와이프 지원)
/// - 플레이 가능한 스테이지를 5개로 제한, 6번 슬롯은 '제작 예정..' (공사 크레인/렌치 안내판)
/// - 5스테이지 클리어 시 '마왕성을 탈출했어!' 최종 엔딩 연계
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
    public Sprite frameCardSprite;

    // 캐러셀 전용 캐주얼 글로시 스프라이트
    private Sprite _skyBgSprite;
    private Sprite _ribbonBlueSprite;
    private Sprite _btnPlaySprite;
    private Sprite _btnYellowSprite;
    private Sprite _btnRoundBlueSprite;
    private Sprite _arrowLeftSprite;
    private Sprite _arrowRightSprite;
    private Sprite _starFilledSprite;
    private Sprite _starEmptySprite;
    private Sprite _giftPurpleSprite;
    private Sprite _badgeClearedSprite;
    private Sprite _badgeReadySprite;
    private Sprite _badgeLockedSprite;

    [System.NonSerialized] public GameObject titlePanel;
    [System.NonSerialized] public GameObject stageSelectPanel;
    [System.NonSerialized] public GameObject rankingPanel;
    private HDungeonRankingPanel _rankingPanelView;

    [Header("[상태]")]
    public int totalStages = 5; // 5개 스테이지로 고정

    private Transform _safeAreaContentTransform;
    private Transform _fullscreenBgTransform;
    private Image _fullscreenBgImage;
    private HDungeonAtmosphereVFX _atmosphereVFX;

    // 캐러셀 UI 컴포넌트
    private RawImage _dioramaRawImage;
    private TextMeshProUGUI _ribbonText;
    private Image[] _starImages = new Image[3];
    private TextMeshProUGUI _stageIndexBadgeText;
    private TextMeshProUGUI _stageTitleText;
    private TextMeshProUGUI _stageDescText;
    private GameObject _islandStatusBadge;
    private TextMeshProUGUI _islandStatusText;
    private Image _islandStatusIcon;

    private Button _btnPrevStage;
    private Button _btnNextStage;
    private CanvasGroup _arrowLeftCg;
    private CanvasGroup _arrowRightCg;

    private Button _btnPlay;
    private TextMeshProUGUI _btnPlayText;
    private TextMeshProUGUI _starRewardsText;
    private Image _starRewardsFill;

    private GameObject _toastRoot;
    private TextMeshProUGUI _toastText;
    private CanvasGroup _toastCg;

    private void Awake()
    {
        Instance = this;
        totalStages = 5; // 5개 스테이지로 강제 설정 (씬 인스펙터 직렬화 값 덮어쓰기)

        // 기존 저장 데이터 중 5층 초과 해금치 보정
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
        BuildDungeonUI();

        // 5층 엔딩 후 명예의 전당 바로가기 플래그 체크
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

        // 첫 실행 시 오프닝 스토리 재생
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
            cg.DOKill();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }

        HDungeonStoryIntroCutscene.ShowCutscene(() =>
        {
            HNicknameModal.Show(true, () =>
            {
                if (titlePanel != null)
                {
                    var cg = titlePanel.GetComponent<CanvasGroup>();
                    if (cg == null) cg = titlePanel.AddComponent<CanvasGroup>();
                    cg.DOKill();
                    cg.alpha = 1f;
                    cg.interactable = true;
                    cg.blocksRaycasts = true;
                }
                ShowStageSelect();
            });
        });
    }

    public void EnsureAssets()
    {
        if (koreanFont == null || koreanFont.name.Contains("Maplestory"))
        {
            koreanFont = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        }

        if (headerFont == null)
        {
            headerFont = Resources.Load<TMP_FontAsset>("Fonts/Oswald_Bold_SDF");
        }

        if (bgTitleSprite == null) bgTitleSprite = Resources.Load<Sprite>("UI/bg_dungeon_title");
        if (bgStagesSprite == null) bgStagesSprite = Resources.Load<Sprite>("UI/bg_dungeon_stages");
        if (bannerHeaderSprite == null) bannerHeaderSprite = Resources.Load<Sprite>("UI/banner_dungeon_header");
        if (btnMenuSprite == null) btnMenuSprite = Resources.Load<Sprite>("UI/btn_title_menu");
        if (btnBackSprite == null) btnBackSprite = Resources.Load<Sprite>("UI/btn_back");
        if (btnClearedSprite == null) btnClearedSprite = Resources.Load<Sprite>("UI/btn_stage_cleared");
        if (btnActiveSprite == null) btnActiveSprite = Resources.Load<Sprite>("UI/btn_stage_active");
        if (btnLockedSprite == null) btnLockedSprite = Resources.Load<Sprite>("UI/btn_stage_locked");
        if (frameCardSprite == null) frameCardSprite = Resources.Load<Sprite>("UI/frame_dungeon_card");

        // 캐러셀 UI 스프라이트 로드
        _skyBgSprite = Resources.Load<Sprite>("UI/Carousel/bg_carousel_sky");
        _ribbonBlueSprite = Resources.Load<Sprite>("UI/Carousel/tittleRibbon_Blue");
        _btnPlaySprite = Resources.Load<Sprite>("UI/Carousel/button_Play");
        _btnYellowSprite = Resources.Load<Sprite>("UI/Carousel/button_1_Yellow");
        _btnRoundBlueSprite = Resources.Load<Sprite>("UI/Carousel/button_5_Blue");
        _arrowLeftSprite = Resources.Load<Sprite>("UI/Carousel/iconRounded_ArrowLeft");
        _arrowRightSprite = Resources.Load<Sprite>("UI/Carousel/iconRounded_ArrowRight");
        _starFilledSprite = Resources.Load<Sprite>("UI/Carousel/complete_VictoryStar");
        _starEmptySprite = Resources.Load<Sprite>("UI/Carousel/complete_VictoryStarEmpty");
        _giftPurpleSprite = Resources.Load<Sprite>("UI/Carousel/gift_Purple");
        _badgeClearedSprite = Resources.Load<Sprite>("UI/Carousel/level_Complete");
        _badgeReadySprite = Resources.Load<Sprite>("UI/Carousel/level_Ready");
        _badgeLockedSprite = Resources.Load<Sprite>("UI/Carousel/level_Lock");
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
        if (_fullscreenBgTransform == null) FindOrCreateCanvas();
        if (_fullscreenBgTransform == null) return;

        var bgObj = _fullscreenBgTransform.Find("DungeonFullscreenBG");
        if (bgObj == null)
        {
            var go = new GameObject("DungeonFullscreenBG", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_fullscreenBgTransform, false);
            go.transform.SetAsFirstSibling();
            bgObj = go.transform;
        }

        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = new Vector2(-30f, -30f);
        bgRect.offsetMax = new Vector2(30f, 30f);

        _fullscreenBgImage = bgObj.GetComponent<Image>();
        _fullscreenBgImage.raycastTarget = false;
        _fullscreenBgImage.type = Image.Type.Simple;
        _fullscreenBgImage.sprite = bgTitleSprite;
        _fullscreenBgImage.color = Color.white;

        bgObj.DOKill();
        bgObj.localScale = Vector3.one;
        bgObj.DOScale(1.032f, 7.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);

        if (_fullscreenBgTransform.GetComponent<HDungeonAtmosphereVFX>() == null)
        {
            _atmosphereVFX = _fullscreenBgTransform.gameObject.AddComponent<HDungeonAtmosphereVFX>();
        }
    }

    public void BuildDungeonUI()
    {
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

        // 2. [신규] 3D 맵 구조 캐러셀 스테이지 선택 화면 (참조 이미지 스타일)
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
        subText.text = "THE RUNIC DUNGEON ABYSS";
        subText.fontSize = 24f;
        subText.characterSpacing = 12f;
        subText.alignment = TextAlignmentOptions.Center;
        subText.color = new Color(0.85f, 0.75f, 0.55f, 0.95f);
        if (headerFont != null) subText.font = headerFont;

        var menuPanel = new GameObject("MenuContainer", typeof(RectTransform), typeof(VerticalLayoutGroup));
        menuPanel.transform.SetParent(titlePanel.transform, false);
        var mpRect = menuPanel.GetComponent<RectTransform>();
        mpRect.anchorMin = new Vector2(0.5f, 0.29f);
        mpRect.anchorMax = new Vector2(0.5f, 0.29f);
        mpRect.pivot = new Vector2(0.5f, 0.5f);
        mpRect.sizeDelta = new Vector2(700f, 350f);

        var layout = menuPanel.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;

        CreateCleanMenuButton(menuPanel.transform, "<b><color=#FFF4D0>게임 시작</color></b>", () =>
        {
            OnGameStartButtonClicked();
        }, Color.white, width: 660f, height: 76f, fontSize: 28f);

        CreateCleanMenuButton(menuPanel.transform, "<b><color=#FDE68A>조작 가이드</color></b>", () =>
        {
            HDungeonGuideDialogue.ShowTutorialPopup();
        }, new Color(1.0f, 0.92f, 0.65f, 1f), width: 660f, height: 72f, fontSize: 25f);

        CreateCleanMenuButton(menuPanel.transform, "<b><color=#F5C98A>환경 설정</color></b>", () =>
        {
            HDungeonSettingsModal.Open(isGameScene: false);
        }, new Color(0.96f, 0.79f, 0.54f, 1f), width: 660f, height: 72f, fontSize: 25f);

        CreateCleanMenuButton(menuPanel.transform, "<b><color=#C9B8A0>게임 종료</color></b>", () =>
        {
            if (LobbyScene.I != null) LobbyScene.I.ExitBtn();
            else
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }, new Color(0.79f, 0.72f, 0.63f, 1f), width: 660f, height: 72f, fontSize: 25f);

        CreateTitleTopButtons(titlePanel.transform);
    }

    private void CreateTitleTopButtons(Transform parent)
    {
        var btnObj = new GameObject("Btn_TitleSettings", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        btnObj.transform.SetParent(parent, false);
        var rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-40f, -36f);
        rect.sizeDelta = new Vector2(150f, 72f);

        var img = btnObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(img, HDungeonUITheme.ButtonStyle.Secondary, 1.4f);

        var dBtn = btnObj.GetComponent<HDungeonUIButton>();
        var btn = btnObj.GetComponent<Button>();
        btn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            dBtn.AnimateClick(() => HDungeonSettingsModal.Open(isGameScene: false));
        });

        var textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(btnObj.transform, false);
        var tRect = textObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;
        var tmp = textObj.GetComponent<TextMeshProUGUI>();
        tmp.text = "<b><color=#FAE6B3>설정</color></b>";
        tmp.fontSize = 24f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        if (koreanFont != null) tmp.font = koreanFont;

        var rkObj = new GameObject("Btn_TitleRanking", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        rkObj.transform.SetParent(parent, false);
        var rkRect = rkObj.GetComponent<RectTransform>();
        rkRect.anchorMin = new Vector2(1f, 1f);
        rkRect.anchorMax = new Vector2(1f, 1f);
        rkRect.pivot = new Vector2(1f, 1f);
        rkRect.anchoredPosition = new Vector2(-215f, -36f);
        rkRect.sizeDelta = new Vector2(165f, 72f);

        var rkImg = rkObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(rkImg, HDungeonUITheme.ButtonStyle.Secondary, 1.4f);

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
        rkTmp.text = "<b><color=#FBBF24>★ 랭킹</color></b>";
        rkTmp.fontSize = 24f;
        rkTmp.alignment = TextAlignmentOptions.Center;
        rkTmp.raycastTarget = false;
        if (koreanFont != null) rkTmp.font = koreanFont;
    }

    private GameObject CreateCleanMenuButton(Transform parent, string richText, UnityEngine.Events.UnityAction onClick, Color textColor, float width = 720f, float height = 90f, float fontSize = 26f)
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
            img.color = Color.white;
            img.type = Image.Type.Sliced;
        }
        else
        {
            img.color = new Color(0.11f, 0.12f, 0.16f, 1f);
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
    // 2. [신규] 3D 맵 구조 캐러셀 스테이지 선택 패널 (참조 이미지 스타일)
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

        // 2) 3D 프리뷰 렌더 텍스처를 표시하는 RawImage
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
        _dioramaRawImage.raycastTarget = true; // 스와이프 드래그 감지용

        var swipeHandler = rawObj.GetComponent<HCarouselSwipeHandler>();
        swipeHandler.OnSwipeLeft = () => carousel.NextStage();
        swipeHandler.OnSwipeRight = () => carousel.PrevStage();
        swipeHandler.OnClickLeftThird = () => carousel.PrevStage();
        swipeHandler.OnClickRightThird = () => carousel.NextStage();

        // 3) 상단 헤더 섹션: 프로필 / 3별 & 리본 배너 / 우측 액션 버튼
        CreateCarouselTopHeader(stageSelectPanel.transform);

        // 4) 좌/우 대형 원형 화살표 버튼 (<, >)
        CreateCarouselArrowButtons(stageSelectPanel.transform, carousel);

        // 5) 중앙 하단 스테이지 정보 카드 (번호, 타이틀, 설명, 섬 위 상태 배지)
        CreateCarouselCenterStageInfo(stageSelectPanel.transform);

        // 6) 하단 바: 별 보상 상자 (좌측) & 대형 PLAY 버튼 (우측)
        CreateCarouselBottomBar(stageSelectPanel.transform, carousel);

        // 7) 토스트 알림 컨테이너
        CreateToastContainer(stageSelectPanel.transform);

        // UI 요소들이 모두 생성된 후 이벤트 연결
        carousel.OnStageChanged = OnCarouselStageChanged;

        stageSelectPanel.SetActive(false);
    }

    private void CreateCarouselTopHeader(Transform parent)
    {
        // 1. 좌측 프로필 (수습기사 [닉네임])
        var profileObj = new GameObject("TopProfileContainer", typeof(RectTransform));
        profileObj.transform.SetParent(parent, false);
        var prRect = profileObj.GetComponent<RectTransform>();
        prRect.anchorMin = new Vector2(0f, 1f);
        prRect.anchorMax = new Vector2(0f, 1f);
        prRect.pivot = new Vector2(0f, 1f);
        prRect.anchoredPosition = new Vector2(30f, -25f);
        prRect.sizeDelta = new Vector2(340f, 95f);

        // 프로필 원형 아바타
        var avatarObj = new GameObject("AvatarCircle", typeof(RectTransform), typeof(Image));
        avatarObj.transform.SetParent(profileObj.transform, false);
        var avRect = avatarObj.GetComponent<RectTransform>();
        avRect.anchorMin = new Vector2(0f, 0.5f);
        avRect.anchorMax = new Vector2(0f, 0.5f);
        avRect.pivot = new Vector2(0f, 0.5f);
        avRect.anchoredPosition = new Vector2(10f, 0f);
        avRect.sizeDelta = new Vector2(80f, 80f);
        var avImg = avatarObj.GetComponent<Image>();
        var avatarSprite = Resources.Load<Sprite>("UI/Character_Portrait_Guide");
        if (avatarSprite != null) avImg.sprite = avatarSprite;
        avImg.preserveAspect = true;

        // 지휘관 닉네임 & 칭호 텍스트
        string nick = HClearRecordBoard.HasNickName ? HClearRecordBoard.NickName : "지휘관";
        var nameObj = new GameObject("Text_ProfileName", typeof(RectTransform), typeof(TextMeshProUGUI));
        nameObj.transform.SetParent(profileObj.transform, false);
        var nmRect = nameObj.GetComponent<RectTransform>();
        nmRect.anchorMin = new Vector2(0f, 0.5f);
        nmRect.anchorMax = new Vector2(1f, 1f);
        nmRect.offsetMin = new Vector2(100f, 0f);
        nmRect.offsetMax = Vector2.zero;
        var nmText = nameObj.GetComponent<TextMeshProUGUI>();
        nmText.text = $"<b>Lv. 수습기사</b>\n<size=21><color=#FFE082>{nick}</color></size>";
        nmText.fontSize = 20f;
        nmText.lineSpacing = 6f;
        nmText.color = Color.white;
        if (koreanFont != null) nmText.font = koreanFont;

        // 2. 중앙 상단 3개 황금별 & 리본 배너 (참조 이미지 일치)
        var topCenterObj = new GameObject("TopCenterBanner", typeof(RectTransform));
        topCenterObj.transform.SetParent(parent, false);
        var tcRect = topCenterObj.GetComponent<RectTransform>();
        tcRect.anchorMin = new Vector2(0.5f, 1f);
        tcRect.anchorMax = new Vector2(0.5f, 1f);
        tcRect.pivot = new Vector2(0.5f, 1f);
        tcRect.anchoredPosition = new Vector2(0f, -20f);
        tcRect.sizeDelta = new Vector2(500f, 120f);

        // 상단 3개 승리 별
        var starsRow = new GameObject("StarsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        starsRow.transform.SetParent(topCenterObj.transform, false);
        var srRect = starsRow.GetComponent<RectTransform>();
        srRect.anchorMin = new Vector2(0.5f, 1f);
        srRect.anchorMax = new Vector2(0.5f, 1f);
        srRect.pivot = new Vector2(0.5f, 1f);
        srRect.anchoredPosition = new Vector2(0f, 0f);
        srRect.sizeDelta = new Vector2(240f, 60f);

        var srLayout = starsRow.GetComponent<HorizontalLayoutGroup>();
        srLayout.spacing = 15f;
        srLayout.childAlignment = TextAnchor.MiddleCenter;
        srLayout.childControlWidth = false;
        srLayout.childControlHeight = false;

        for (int i = 0; i < 3; i++)
        {
            var sObj = new GameObject($"Star_{i}", typeof(RectTransform), typeof(Image));
            sObj.transform.SetParent(starsRow.transform, false);
            var sRect = sObj.GetComponent<RectTransform>();
            sRect.sizeDelta = (i == 1) ? new Vector2(62f, 62f) : new Vector2(50f, 50f); // 가운데 별 살짝 큼

            var sImg = sObj.GetComponent<Image>();
            sImg.sprite = _starFilledSprite;
            sImg.preserveAspect = true;
            _starImages[i] = sImg;
        }

        // 블루 리본 배너
        var ribbonObj = new GameObject("RibbonBanner", typeof(RectTransform), typeof(Image));
        ribbonObj.transform.SetParent(topCenterObj.transform, false);
        var rbRect = ribbonObj.GetComponent<RectTransform>();
        rbRect.anchorMin = new Vector2(0.5f, 0f);
        rbRect.anchorMax = new Vector2(0.5f, 0f);
        rbRect.pivot = new Vector2(0.5f, 0f);
        rbRect.anchoredPosition = new Vector2(0f, -8f);
        rbRect.sizeDelta = new Vector2(440f, 85f);

        var rbImg = ribbonObj.GetComponent<Image>();
        if (_ribbonBlueSprite != null)
        {
            rbImg.sprite = _ribbonBlueSprite;
            rbImg.preserveAspect = true;
        }
        else
        {
            rbImg.color = new Color(0.20f, 0.52f, 0.95f, 1f);
        }

        var rtObj = new GameObject("RibbonText", typeof(RectTransform), typeof(TextMeshProUGUI));
        rtObj.transform.SetParent(ribbonObj.transform, false);
        var rtRect = rtObj.GetComponent<RectTransform>();
        rtRect.anchorMin = Vector2.zero;
        rtRect.anchorMax = Vector2.one;
        rtRect.offsetMin = new Vector2(25f, 12f);
        rtRect.offsetMax = new Vector2(-25f, -6f);
        _ribbonText = rtObj.GetComponent<TextMeshProUGUI>();
        _ribbonText.text = "<b><color=#FFF4D0>FINAL RESULTS</color></b>";
        _ribbonText.fontSize = 25f;
        _ribbonText.fontStyle = FontStyles.Bold;
        _ribbonText.alignment = TextAlignmentOptions.Center;
        if (headerFont != null) _ribbonText.font = headerFont;

        // 3. 우측 액션 버튼들 (뒤로가기 / 설정 / 랭킹)
        var rightBtnsObj = new GameObject("TopRightButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rightBtnsObj.transform.SetParent(parent, false);
        var rbGroupRect = rightBtnsObj.GetComponent<RectTransform>();
        rbGroupRect.anchorMin = new Vector2(1f, 1f);
        rbGroupRect.anchorMax = new Vector2(1f, 1f);
        rbGroupRect.pivot = new Vector2(1f, 1f);
        rbGroupRect.anchoredPosition = new Vector2(-30f, -25f);
        rbGroupRect.sizeDelta = new Vector2(440f, 60f);

        var rbGroupLayout = rightBtnsObj.GetComponent<HorizontalLayoutGroup>();
        rbGroupLayout.spacing = 15f;
        rbGroupLayout.childAlignment = TextAnchor.MiddleRight;
        rbGroupLayout.childControlWidth = false;
        rbGroupLayout.childControlHeight = false;

        CreateCarouselCircleButton(rightBtnsObj.transform, "★ 랭킹", 125f, () => ShowRanking());
        CreateCarouselCircleButton(rightBtnsObj.transform, "설정", 115f, () => HDungeonSettingsModal.Open(isGameScene: false));
        CreateCarouselCircleButton(rightBtnsObj.transform, "← 타이틀", 135f, () => ShowTitle());
    }

    private void CreateCarouselCircleButton(Transform parent, string label, float width, Action onClick)
    {
        var btnObj = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        btnObj.transform.SetParent(parent, false);
        var rect = btnObj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(width, 54f);

        var img = btnObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(img, HDungeonUITheme.ButtonStyle.Secondary, 1.2f);

        var btn = btnObj.GetComponent<Button>();
        var dBtn = btnObj.GetComponent<HDungeonUIButton>();
        btn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            dBtn.AnimateClick(onClick);
        });

        var tObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(btnObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;
        var tm = tObj.GetComponent<TextMeshProUGUI>();
        tm.text = $"<b>{label}</b>";
        tm.fontSize = 20f;
        tm.alignment = TextAlignmentOptions.Center;
        tm.color = new Color(0.98f, 0.90f, 0.70f);
        tm.raycastTarget = false;
        if (koreanFont != null) tm.font = koreanFont;
    }

    private void CreateCarouselArrowButtons(Transform parent, HDungeonStagePreviewCarousel carousel)
    {
        // 1. 좌측 화살표 버튼 (<)
        var leftObj = new GameObject("Btn_PrevStage", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup), typeof(HDungeonUIButton));
        leftObj.transform.SetParent(parent, false);
        var lRect = leftObj.GetComponent<RectTransform>();
        lRect.anchorMin = new Vector2(0f, 0.5f);
        lRect.anchorMax = new Vector2(0f, 0.5f);
        lRect.pivot = new Vector2(0f, 0.5f);
        lRect.anchoredPosition = new Vector2(50f, -20f);
        lRect.sizeDelta = new Vector2(105f, 105f);

        var lImg = leftObj.GetComponent<Image>();
        if (_btnRoundBlueSprite != null)
        {
            lImg.sprite = _btnRoundBlueSprite;
            lImg.color = Color.white;
        }
        else
        {
            lImg.color = new Color(0.12f, 0.45f, 0.95f, 1f);
        }

        // 화살표 아이콘 자식 오브젝트
        var lIconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        lIconObj.transform.SetParent(leftObj.transform, false);
        var liRect = lIconObj.GetComponent<RectTransform>();
        liRect.anchorMin = new Vector2(0.5f, 0.5f);
        liRect.anchorMax = new Vector2(0.5f, 0.5f);
        liRect.pivot = new Vector2(0.5f, 0.5f);
        liRect.anchoredPosition = new Vector2(-2f, 0f);
        liRect.sizeDelta = new Vector2(52f, 52f);
        var liImg = lIconObj.GetComponent<Image>();
        liImg.sprite = _arrowLeftSprite;
        liImg.preserveAspect = true;
        liImg.raycastTarget = false;

        _btnPrevStage = leftObj.GetComponent<Button>();
        _arrowLeftCg = leftObj.GetComponent<CanvasGroup>();
        var lDbtn = leftObj.GetComponent<HDungeonUIButton>();

        _btnPrevStage.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            lDbtn.AnimateClick(() => carousel.PrevStage());
        });

        // 2. 우측 화살표 버튼 (>)
        var rightObj = new GameObject("Btn_NextStage", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup), typeof(HDungeonUIButton));
        rightObj.transform.SetParent(parent, false);
        var rRect = rightObj.GetComponent<RectTransform>();
        rRect.anchorMin = new Vector2(1f, 0.5f);
        rRect.anchorMax = new Vector2(1f, 0.5f);
        rRect.pivot = new Vector2(1f, 0.5f);
        rRect.anchoredPosition = new Vector2(-50f, -20f);
        rRect.sizeDelta = new Vector2(105f, 105f);

        var rImg = rightObj.GetComponent<Image>();
        if (_btnRoundBlueSprite != null)
        {
            rImg.sprite = _btnRoundBlueSprite;
            rImg.color = Color.white;
        }
        else
        {
            rImg.color = new Color(0.12f, 0.45f, 0.95f, 1f);
        }

        // 화살표 아이콘 자식 오브젝트
        var rIconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        rIconObj.transform.SetParent(rightObj.transform, false);
        var riRect = rIconObj.GetComponent<RectTransform>();
        riRect.anchorMin = new Vector2(0.5f, 0.5f);
        riRect.anchorMax = new Vector2(0.5f, 0.5f);
        riRect.pivot = new Vector2(0.5f, 0.5f);
        riRect.anchoredPosition = new Vector2(2f, 0f);
        riRect.sizeDelta = new Vector2(52f, 52f);
        var riImg = rIconObj.GetComponent<Image>();
        riImg.sprite = _arrowRightSprite;
        riImg.preserveAspect = true;
        riImg.raycastTarget = false;

        _btnNextStage = rightObj.GetComponent<Button>();
        _arrowRightCg = rightObj.GetComponent<CanvasGroup>();
        var rDbtn = rightObj.GetComponent<HDungeonUIButton>();

        _btnNextStage.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            rDbtn.AnimateClick(() => carousel.NextStage());
        });
    }

    private void CreateCarouselCenterStageInfo(Transform parent)
    {
        // 1. 섬 위에 바로 뜨는 상태 배지 (✔ 클리어 / ⏱ 제작중 / 도전 가능 / 🔒 잠김)
        _islandStatusBadge = new GameObject("IslandStatusBadge", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
        _islandStatusBadge.transform.SetParent(parent, false);
        var ibRect = _islandStatusBadge.GetComponent<RectTransform>();
        ibRect.anchorMin = new Vector2(0.5f, 0.44f);
        ibRect.anchorMax = new Vector2(0.5f, 0.44f);
        ibRect.pivot = new Vector2(0.5f, 0.5f);
        ibRect.sizeDelta = new Vector2(210f, 52f);

        var ibImg = _islandStatusBadge.GetComponent<Image>();
        ibImg.color = new Color(0.08f, 0.08f, 0.12f, 0.90f);
        var ibOutline = _islandStatusBadge.AddComponent<Outline>();
        ibOutline.effectColor = new Color(0.96f, 0.82f, 0.32f, 0.9f);
        ibOutline.effectDistance = new Vector2(2f, -2f);

        var ibLayout = _islandStatusBadge.GetComponent<HorizontalLayoutGroup>();
        ibLayout.spacing = 8f;
        ibLayout.childAlignment = TextAnchor.MiddleCenter;
        ibLayout.childControlWidth = false;
        ibLayout.childControlHeight = false;

        // 배지 아이콘
        var iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(_islandStatusBadge.transform, false);
        var icRect = iconObj.GetComponent<RectTransform>();
        icRect.sizeDelta = new Vector2(32f, 32f);
        _islandStatusIcon = iconObj.GetComponent<Image>();
        _islandStatusIcon.preserveAspect = true;

        // 배지 텍스트
        var ibtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        ibtObj.transform.SetParent(_islandStatusBadge.transform, false);
        var ibtRect = ibtObj.GetComponent<RectTransform>();
        ibtRect.sizeDelta = new Vector2(130f, 36f);
        _islandStatusText = ibtObj.GetComponent<TextMeshProUGUI>();
        _islandStatusText.text = "<b>클리어</b>";
        _islandStatusText.fontSize = 20f;
        _islandStatusText.alignment = TextAlignmentOptions.Center;
        _islandStatusText.color = Color.white;
        if (koreanFont != null) _islandStatusText.font = koreanFont;

        // 2. 섬 하단 스테이지 번호 캡슐 알약: "1 / 5"
        var badgeObj = new GameObject("StageIndexBadge", typeof(RectTransform), typeof(Image));
        badgeObj.transform.SetParent(parent, false);
        var bRect = badgeObj.GetComponent<RectTransform>();
        bRect.anchorMin = new Vector2(0.5f, 0.285f);
        bRect.anchorMax = new Vector2(0.5f, 0.285f);
        bRect.pivot = new Vector2(0.5f, 0.5f);
        bRect.sizeDelta = new Vector2(230f, 44f);

        var bImg = badgeObj.GetComponent<Image>();
        bImg.color = new Color(0.12f, 0.42f, 0.88f, 1f);
        var bOutline = badgeObj.AddComponent<Outline>();
        bOutline.effectColor = new Color(0.85f, 0.92f, 1.0f, 0.9f);
        bOutline.effectDistance = new Vector2(2f, -2f);

        var bTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        bTextObj.transform.SetParent(badgeObj.transform, false);
        var btRect = bTextObj.GetComponent<RectTransform>();
        btRect.anchorMin = Vector2.zero;
        btRect.anchorMax = Vector2.one;
        btRect.offsetMin = Vector2.zero;
        btRect.offsetMax = Vector2.zero;
        _stageIndexBadgeText = bTextObj.GetComponent<TextMeshProUGUI>();
        _stageIndexBadgeText.text = "<b>★ 1 / 5 ★</b>";
        _stageIndexBadgeText.fontSize = 22f;
        _stageIndexBadgeText.fontStyle = FontStyles.Bold;
        _stageIndexBadgeText.alignment = TextAlignmentOptions.Center;
        _stageIndexBadgeText.color = Color.white;
        if (headerFont != null) _stageIndexBadgeText.font = headerFont;

        // 3. 섬 하단 스테이지 메인 타이틀 배너 (블루 그라디언트 + 골드 텍스트)
        var titleBannerObj = new GameObject("StageTitleBanner", typeof(RectTransform), typeof(Image));
        titleBannerObj.transform.SetParent(parent, false);
        var tbRect = titleBannerObj.GetComponent<RectTransform>();
        tbRect.anchorMin = new Vector2(0.5f, 0.215f);
        tbRect.anchorMax = new Vector2(0.5f, 0.215f);
        tbRect.pivot = new Vector2(0.5f, 0.5f);
        tbRect.sizeDelta = new Vector2(620f, 62f);

        var tbImg = titleBannerObj.GetComponent<Image>();
        tbImg.color = new Color(0.08f, 0.16f, 0.32f, 0.95f);
        var tbOutline = titleBannerObj.AddComponent<Outline>();
        tbOutline.effectColor = new Color(0.25f, 0.65f, 1.0f, 1f);
        tbOutline.effectDistance = new Vector2(2f, -2f);

        var stTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        stTextObj.transform.SetParent(titleBannerObj.transform, false);
        var stRect = stTextObj.GetComponent<RectTransform>();
        stRect.anchorMin = Vector2.zero;
        stRect.anchorMax = Vector2.one;
        stRect.offsetMin = Vector2.zero;
        stRect.offsetMax = Vector2.zero;
        _stageTitleText = stTextObj.GetComponent<TextMeshProUGUI>();
        _stageTitleText.text = "<b><color=#FFF4D0>1층: 잊혀진 회랑</color></b>";
        _stageTitleText.fontSize = 28f;
        _stageTitleText.fontStyle = FontStyles.Bold;
        _stageTitleText.characterSpacing = 2f;
        _stageTitleText.alignment = TextAlignmentOptions.Center;
        _stageTitleText.color = new Color(1.0f, 0.95f, 0.82f);
        if (koreanFont != null) _stageTitleText.font = koreanFont;

        // 4. 서브 설명문 텍스트
        var descObj = new GameObject("StageDescText", typeof(RectTransform), typeof(TextMeshProUGUI));
        descObj.transform.SetParent(parent, false);
        var dcRect = descObj.GetComponent<RectTransform>();
        dcRect.anchorMin = new Vector2(0.5f, 0.155f);
        dcRect.anchorMax = new Vector2(0.5f, 0.155f);
        dcRect.pivot = new Vector2(0.5f, 0.5f);
        dcRect.sizeDelta = new Vector2(900f, 32f);
        _stageDescText = descObj.GetComponent<TextMeshProUGUI>();
        _stageDescText.text = "Jump, Conveyor, SuperBounce 패시브 카드를 활용해 골 지점에 도달하세요!";
        _stageDescText.fontSize = 17f;
        _stageDescText.alignment = TextAlignmentOptions.Center;
        _stageDescText.color = new Color(0.92f, 0.94f, 0.98f, 0.90f);
        if (koreanFont != null) _stageDescText.font = koreanFont;
    }

    private void CreateCarouselBottomBar(Transform parent, HDungeonStagePreviewCarousel carousel)
    {
        // 1. 좌측 하단 STAR REWARDS 카드
        var starCardObj = new GameObject("StarRewardsCard", typeof(RectTransform), typeof(Image));
        starCardObj.transform.SetParent(parent, false);
        var scRect = starCardObj.GetComponent<RectTransform>();
        scRect.anchorMin = new Vector2(0f, 0f);
        scRect.anchorMax = new Vector2(0f, 0f);
        scRect.pivot = new Vector2(0f, 0f);
        scRect.anchoredPosition = new Vector2(50f, 35f);
        scRect.sizeDelta = new Vector2(360f, 100f);

        var scImg = starCardObj.GetComponent<Image>();
        scImg.color = new Color(0.08f, 0.14f, 0.28f, 0.93f);
        var scOutline = starCardObj.AddComponent<Outline>();
        scOutline.effectColor = new Color(0.35f, 0.65f, 1.0f, 0.9f);
        scOutline.effectDistance = new Vector2(2f, -2f);

        // 보라색 선물상자 아이콘
        var chestObj = new GameObject("PurpleChestIcon", typeof(RectTransform), typeof(Image));
        chestObj.transform.SetParent(starCardObj.transform, false);
        var chRect = chestObj.GetComponent<RectTransform>();
        chRect.anchorMin = new Vector2(0f, 0.5f);
        chRect.anchorMax = new Vector2(0f, 0.5f);
        chRect.pivot = new Vector2(0f, 0.5f);
        chRect.anchoredPosition = new Vector2(15f, 0f);
        chRect.sizeDelta = new Vector2(85f, 85f);
        var chImg = chestObj.GetComponent<Image>();
        if (_giftPurpleSprite != null) chImg.sprite = _giftPurpleSprite;
        chImg.preserveAspect = true;
        chestObj.transform.DOScale(1.08f, 1.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);

        // 텍스트 라벨
        var sctObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        sctObj.transform.SetParent(starCardObj.transform, false);
        var sctRect = sctObj.GetComponent<RectTransform>();
        sctRect.anchorMin = new Vector2(0f, 0.55f);
        sctRect.anchorMax = new Vector2(1f, 1f);
        sctRect.offsetMin = new Vector2(110f, 0f);
        sctRect.offsetMax = new Vector2(-15f, -8f);
        var sct = sctObj.GetComponent<TextMeshProUGUI>();
        sct.text = "<b><color=#FBBF24>★ STAR REWARDS</color></b>";
        sct.fontSize = 19f;
        sct.alignment = TextAlignmentOptions.Left;
        if (koreanFont != null) sct.font = koreanFont;

        // 진행도 바 배경
        var barBgObj = new GameObject("BarBg", typeof(RectTransform), typeof(Image));
        barBgObj.transform.SetParent(starCardObj.transform, false);
        var bbRect = barBgObj.GetComponent<RectTransform>();
        bbRect.anchorMin = new Vector2(0f, 0.15f);
        bbRect.anchorMax = new Vector2(1f, 0.45f);
        bbRect.offsetMin = new Vector2(110f, 0f);
        bbRect.offsetMax = new Vector2(-20f, 0f);
        var bbImg = barBgObj.GetComponent<Image>();
        bbImg.color = new Color(0.04f, 0.06f, 0.12f, 1f);

        // 진행도 바 채우기
        var barFillObj = new GameObject("BarFill", typeof(RectTransform), typeof(Image));
        barFillObj.transform.SetParent(barBgObj.transform, false);
        var bfRect = barFillObj.GetComponent<RectTransform>();
        bfRect.anchorMin = Vector2.zero;
        bfRect.anchorMax = new Vector2(0.5f, 1f);
        bfRect.offsetMin = Vector2.zero;
        bfRect.offsetMax = Vector2.zero;
        _starRewardsFill = barFillObj.GetComponent<Image>();
        _starRewardsFill.color = new Color(1.0f, 0.75f, 0.15f, 1f);

        // 진행도 텍스트 (예: "6 / 15")
        var progTextObj = new GameObject("ProgText", typeof(RectTransform), typeof(TextMeshProUGUI));
        progTextObj.transform.SetParent(barBgObj.transform, false);
        var pgtRect = progTextObj.GetComponent<RectTransform>();
        pgtRect.anchorMin = Vector2.zero;
        pgtRect.anchorMax = Vector2.one;
        pgtRect.offsetMin = Vector2.zero;
        pgtRect.offsetMax = Vector2.zero;
        _starRewardsText = progTextObj.GetComponent<TextMeshProUGUI>();
        _starRewardsText.text = "<b>6 / 15</b>";
        _starRewardsText.fontSize = 16f;
        _starRewardsText.alignment = TextAlignmentOptions.Center;
        _starRewardsText.color = Color.white;
        if (headerFont != null) _starRewardsText.font = headerFont;

        // 2. 우측 하단 대형 주시 PLAY 버튼 (참조 이미지 노란색 PLAY 버튼 일치)
        var playBtnObj = new GameObject("Btn_PLAY", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        playBtnObj.transform.SetParent(parent, false);
        var pbRect = playBtnObj.GetComponent<RectTransform>();
        pbRect.anchorMin = new Vector2(1f, 0f);
        pbRect.anchorMax = new Vector2(1f, 0f);
        pbRect.pivot = new Vector2(1f, 0f);
        pbRect.anchoredPosition = new Vector2(-50f, 30f);
        pbRect.sizeDelta = new Vector2(330f, 115f);

        var pbImg = playBtnObj.GetComponent<Image>();
        if (_btnYellowSprite != null)
        {
            pbImg.sprite = _btnYellowSprite;
            pbImg.type = Image.Type.Sliced;
            pbImg.color = Color.white;
        }
        else if (_btnPlaySprite != null)
        {
            pbImg.sprite = _btnPlaySprite;
            pbImg.preserveAspect = true;
        }
        else
        {
            pbImg.color = new Color(1.0f, 0.65f, 0.05f, 1f);
        }

        _btnPlay = playBtnObj.GetComponent<Button>();
        var pbDbtn = playBtnObj.GetComponent<HDungeonUIButton>();

        var pbtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        pbtObj.transform.SetParent(playBtnObj.transform, false);
        var pbtRect = pbtObj.GetComponent<RectTransform>();
        pbtRect.anchorMin = Vector2.zero;
        pbtRect.anchorMax = Vector2.one;
        pbtRect.offsetMin = new Vector2(0f, 4f);
        pbtRect.offsetMax = new Vector2(0f, -4f);
        _btnPlayText = pbtObj.GetComponent<TextMeshProUGUI>();
        _btnPlayText.text = "<b><size=54>PLAY</size></b>\n<size=22><color=#6B3A00>기력 -10</color></size>";
        _btnPlayText.alignment = TextAlignmentOptions.Center;
        _btnPlayText.color = Color.white;
        _btnPlayText.raycastTarget = false;
        if (headerFont != null) _btnPlayText.font = headerFont;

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
        tRect.anchorMin = new Vector2(0.5f, 0.50f);
        tRect.anchorMax = new Vector2(0.5f, 0.50f);
        tRect.pivot = new Vector2(0.5f, 0.5f);
        tRect.sizeDelta = new Vector2(720f, 85f);

        var tImg = _toastRoot.GetComponent<Image>();
        tImg.color = new Color(0.08f, 0.08f, 0.12f, 0.95f);
        var tOutline = _toastRoot.AddComponent<Outline>();
        tOutline.effectColor = new Color(0.96f, 0.80f, 0.30f, 1f);
        tOutline.effectDistance = new Vector2(2f, -2f);

        _toastCg = _toastRoot.GetComponent<CanvasGroup>();
        _toastCg.alpha = 0f;
        _toastCg.blocksRaycasts = false;

        var ttObj = new GameObject("ToastText", typeof(RectTransform), typeof(TextMeshProUGUI));
        ttObj.transform.SetParent(_toastRoot.transform, false);
        var ttRect = ttObj.GetComponent<RectTransform>();
        ttRect.anchorMin = Vector2.zero;
        ttRect.anchorMax = Vector2.one;
        ttRect.offsetMin = new Vector2(20f, 0f);
        ttRect.offsetMax = new Vector2(-20f, 0f);
        _toastText = ttObj.GetComponent<TextMeshProUGUI>();
        _toastText.fontSize = 22f;
        _toastText.alignment = TextAlignmentOptions.Center;
        _toastText.color = new Color(1.0f, 0.94f, 0.82f);
        if (koreanFont != null) _toastText.font = koreanFont;
    }

    public void ShowToast(string message)
    {
        if (_toastRoot == null || _toastCg == null || _toastText == null) return;
        _toastText.text = message;

        _toastRoot.transform.DOKill();
        _toastCg.DOKill();

        _toastRoot.transform.localScale = Vector3.one * 0.85f;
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

        if (currentIndex == 6)
        {
            // 6번 슬롯: 제작 예정..
            ShowToast("마왕성 탈출 이후의 새로운 모험은 제작 예정입니다! 5층 엔딩을 달성해보세요.");
            return;
        }

        if (currentIndex > unlockedStage)
        {
            // 아직 잠긴 스테이지
            ShowToast($"이전 층을 먼저 클리어해야 도전할 수 있습니다! (현재 도전 가능: {unlockedStage}층)");
            return;
        }

        // 도전 가능한 스테이지 시작
        StartStage(currentIndex);
    }

    private void OnCarouselStageChanged(int currentIndex)
    {
        RefreshCarouselUI(currentIndex);
    }

    private void RefreshCarouselUI(int currentIndex)
    {
        int unlockedStage = PlayerPrefs.GetInt("UnlockedStage", 1);

        // 1. 화살표 활성/불투명도 갱신
        if (_arrowLeftCg != null) _arrowLeftCg.alpha = (currentIndex <= 1) ? 0.4f : 1.0f;
        if (_arrowRightCg != null) _arrowRightCg.alpha = (currentIndex >= HDungeonStagePreviewCarousel.TotalCarouselSlots) ? 0.4f : 1.0f;

        // 2. 리본 텍스트 및 별 3개 표시
        if (currentIndex <= totalStages)
        {
            if (_ribbonText != null) _ribbonText.text = $"<b><color=#FFF4D0>STAGE [ {currentIndex} / {totalStages} ]</color></b>";

            int stars = HStageRecordStore.GetStars(currentIndex);
            for (int i = 0; i < 3; i++)
            {
                if (_starImages[i] != null)
                {
                    _starImages[i].gameObject.SetActive(true);
                    _starImages[i].sprite = (i < stars) ? _starFilledSprite : _starEmptySprite;
                }
            }
        }
        else
        {
            // 6번 슬롯: 제작 예정..
            if (_ribbonText != null) _ribbonText.text = "<b><color=#FFF4D0>COMING SOON</color></b>";
            for (int i = 0; i < 3; i++)
            {
                if (_starImages[i] != null) _starImages[i].gameObject.SetActive(false);
            }
        }

        // 3. 중앙 캡슐 배지 & 스테이지 타이틀/설명
        if (_stageIndexBadgeText != null)
        {
            switch (currentIndex)
            {
                case 1: _stageIndexBadgeText.text = "<b>★ 1 / 5 ★</b>"; break;
                case 2: _stageIndexBadgeText.text = "<b>★ 2 / 5 ★</b>"; break;
                case 3: _stageIndexBadgeText.text = "<b>★ 3 / 5 ★</b>"; break;
                case 4: _stageIndexBadgeText.text = "<b>★ 4 / 5 ★</b>"; break;
                case 5: _stageIndexBadgeText.text = "<b>★ 5 / 5 ★ [최종장]</b>"; break;
                case 6: _stageIndexBadgeText.text = "<b>★ 6+ / 제작 예정 ★</b>"; break;
            }
        }

        if (_stageTitleText != null)
        {
            switch (currentIndex)
            {
                case 1: _stageTitleText.text = "<b><color=#FFF4D0>1층: 잊혀진 회랑</color></b>"; break;
                case 2: _stageTitleText.text = "<b><color=#FFF4D0>2층: 룬의 디딤돌</color></b>"; break;
                case 3: _stageTitleText.text = "<b><color=#FFF4D0>3층: 부유하는 첨탑</color></b>"; break;
                case 4: _stageTitleText.text = "<b><color=#FFF4D0>4층: 중력의 균열</color></b>"; break;
                case 5: _stageTitleText.text = "<b><color=#FDE047>5층: 마왕의 옥좌 (탈출구)</color></b>"; break;
                case 6: _stageTitleText.text = "<b><color=#E0DCD4>신규 모험: 제작 예정..</color></b>"; break;
            }
        }

        if (_stageDescText != null)
        {
            switch (currentIndex)
            {
                case 1: _stageDescText.text = "기본 점프와 슈퍼 바운스를 활용하여 초심자의 고대 유적을 돌파하세요."; break;
                case 2: _stageDescText.text = "타오르는 용암 심연 위로 떠오르는 룬 발판을 밟고 신속하게 도약하세요."; break;
                case 3: _stageDescText.text = "상공의 거센 바람과 상승 기류를 타고 천공의 첨탑 정상으로 날아오르세요."; break;
                case 4: _stageDescText.text = "회전하는 기계 톱니와 가속 컨베이어 벨트를 뚫고 기계 미궁을 탈출하세요."; break;
                case 5: _stageDescText.text = "마왕성의 요새 성벽을 돌파하고 눈부신 황금빛 탈출구로 마왕성을 탈출하세요!"; break;
                case 6: _stageDescText.text = "마왕성을 탈출한 이후의 새로운 모험 구역은 현재 제작 예정입니다!"; break;
            }
        }

        // 4. 섬 위 상태 배지 (클리어 / 도전 가능 / 잠김 / 제작중)
        if (_islandStatusBadge != null)
        {
            _islandStatusBadge.SetActive(true);
            if (currentIndex == 6)
            {
                if (_islandStatusText != null)
                {
                    _islandStatusText.text = "<b>제작중</b>";
                    _islandStatusText.color = new Color(0.96f, 0.78f, 0.25f);
                }
                if (_badgeReadySprite != null && _islandStatusIcon != null) _islandStatusIcon.sprite = _badgeReadySprite;
            }
            else
            {
                var record = HStageRecordStore.Get(currentIndex);
                bool isCleared = currentIndex < unlockedStage || record != null;
                bool isCurrent = currentIndex == unlockedStage;

                if (isCleared)
                {
                    if (_islandStatusText != null)
                    {
                        _islandStatusText.text = "<b>클리어</b>";
                        _islandStatusText.color = new Color(0.65f, 0.95f, 0.70f);
                    }
                    if (_badgeClearedSprite != null && _islandStatusIcon != null) _islandStatusIcon.sprite = _badgeClearedSprite;
                }
                else if (isCurrent)
                {
                    if (_islandStatusText != null)
                    {
                        _islandStatusText.text = "<b>도전 가능</b>";
                        _islandStatusText.color = new Color(1.0f, 0.85f, 0.35f);
                    }
                    if (_badgeReadySprite != null && _islandStatusIcon != null) _islandStatusIcon.sprite = _badgeReadySprite;
                }
                else
                {
                    if (_islandStatusText != null)
                    {
                        _islandStatusText.text = "<b>잠김</b>";
                        _islandStatusText.color = new Color(0.70f, 0.68f, 0.65f);
                    }
                    if (_badgeLockedSprite != null && _islandStatusIcon != null) _islandStatusIcon.sprite = _badgeLockedSprite;
                }
            }
        }

        // 5. 하단 Star Rewards 수집 진행도 갱신
        int totalCollectedStars = HStageRecordStore.GetTotalStars();
        int maxStars = totalStages * 3; // 15개
        if (_starRewardsText != null) _starRewardsText.text = $"<b>{totalCollectedStars} / {maxStars}</b>";
        if (_starRewardsFill != null)
        {
            float fillRatio = Mathf.Clamp01((float)totalCollectedStars / maxStars);
            _starRewardsFill.rectTransform.anchorMax = new Vector2(fillRatio, 1f);
        }

        // 6. PLAY 버튼 상태 텍스트 갱신
        if (_btnPlayText != null)
        {
            if (currentIndex == 6)
            {
                _btnPlayText.text = "<b><size=38>제작 예정</size></b>";
            }
            else if (currentIndex > unlockedStage)
            {
                _btnPlayText.text = "<b><size=44>잠김</size></b>";
            }
            else
            {
                _btnPlayText.text = "<b><size=54>PLAY</size></b>\n<size=22><color=#6B3A00>기력 -10</color></size>";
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

        // 캐러셀 배경은 화사한 스카이 블루 배경 적용
        if (_fullscreenBgImage != null && _skyBgSprite != null)
        {
            _fullscreenBgImage.sprite = _skyBgSprite;
        }

        var carousel = HDungeonStagePreviewCarousel.Instance;
        if (carousel != null)
        {
            carousel.SetVisible(true);
            int unlocked = Mathf.Clamp(PlayerPrefs.GetInt("UnlockedStage", 1), 1, totalStages);
            carousel.SetIndexImmediate(unlocked);
            RefreshCarouselUI(unlocked);
        }

        ResetAllButtons(stageSelectPanel);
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

        ResetAllButtons(rankingPanel);
        if (titlePanel != null) titlePanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        rankingPanel.SetActive(true);
        _rankingPanelView.Open();
    }

    private void ResetAllButtons(GameObject panel)
    {
        if (panel == null) return;
        var dButtons = panel.GetComponentsInChildren<HDungeonUIButton>(true);
        foreach (var b in dButtons)
        {
            if (b != null) b.ResetToRestState();
        }
    }

    public void RefreshStageSelectButtons()
    {
        if (HDungeonStagePreviewCarousel.Instance != null)
        {
            RefreshCarouselUI(HDungeonStagePreviewCarousel.Instance.CurrentIndex);
        }
    }

    public void StartStage(int stageNumber)
    {
        PlayerPrefs.SetInt("SelectedStage", stageNumber);
        PlayerPrefs.Save();

        HDungeonStagePreviewCarousel.Instance?.SetVisible(false);
        HSceneLoadingOverlay.LoadScene("4_GameScene");
    }

    private void PlayButtonClickSound()
    {
        HSoundMng.PlayButtonClick();
    }
}

/// <summary>
/// 캐러셀 디오라마 화면에서 모바일 스와이프 드래그 제스처 및 좌우 1/3 터치를 감지하여 스테이지를 스왑합니다.
/// </summary>
public class HCarouselSwipeHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    public Action OnSwipeLeft;
    public Action OnSwipeRight;
    public Action OnClickLeftThird;
    public Action OnClickRightThird;

    private Vector2 _dragStartPos;
    private bool _isDragging = false;

    public void OnBeginDrag(PointerEventData eventData)
    {
        _dragStartPos = eventData.position;
        _isDragging = true;
    }

    public void OnDrag(PointerEventData eventData)
    {
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!_isDragging) return;
        _isDragging = false;

        float deltaX = eventData.position.x - _dragStartPos.x;
        if (Mathf.Abs(deltaX) > 45f)
        {
            if (deltaX < 0) OnSwipeLeft?.Invoke();  // 오른쪽으로 밀기 -> 다음 스테이지
            else OnSwipeRight?.Invoke();           // 왼쪽으로 밀기 -> 이전 스테이지
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (_isDragging) return;

        float normX = eventData.position.x / Screen.width;
        // 좌측 25% 클릭 -> 이전 스테이지
        if (normX < 0.25f)
        {
            OnClickLeftThird?.Invoke();
        }
        // 우측 25% 클릭 -> 다음 스테이지
        else if (normX > 0.75f)
        {
            OnClickRightThird?.Invoke();
        }
    }
}
