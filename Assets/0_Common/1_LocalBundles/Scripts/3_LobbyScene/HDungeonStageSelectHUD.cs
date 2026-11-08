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
/// Figma 다크 고딕 던전 테마(HDungeonUITheme)와 100% 일치하도록 구현:
/// - 배경: 어두운 석벽과 활활 타오르는 횃불 (bg_dungeon_stages.png) + 불씨/안개 VFX
/// - 중앙: 각 층별 고유 상징 기믹을 압축한 고품질 3D 부유 섬 미니어처 디오라마
/// - UI 에셋: Figma 던전 에셋 (panel_dungeon_stone, banner_dungeon_header, btn_title_menu, btn_back, btn_stage_*)
/// - 사이즈 통일: 다른 화면과 위화감 없도록 큼직하고 시원한 UI 스케일 적용 (1080p 최적화)
/// - 플레이 가능한 스테이지 5개, 6번 슬롯은 '신규 모험: 제작 예정..'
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
    public Sprite panelStoneSprite;
    public Sprite sliderTrackSprite;
    public Sprite sliderFillSprite;
    public Sprite avatarGuideSprite;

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
    private TextMeshProUGUI _stageTitleText;
    private TextMeshProUGUI _stageRecordText;
    private TextMeshProUGUI _stageDescText;
    private Image _stageStatusTabletImg;
    private TextMeshProUGUI _stageStatusText;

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
        totalStages = 5;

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

        // stray child background overlays 제거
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
        subText.text = "THE RUNIC DUNGEON ABYSS";
        subText.fontSize = 24f;
        subText.characterSpacing = 12f;
        subText.alignment = TextAlignmentOptions.Center;
        subText.color = new Color(0.85f, 0.75f, 0.55f, 0.95f);
        if (headerFont != null) subText.font = headerFont;

        // 중앙 메뉴 버튼 4개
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

        // 우측 상단 수습기사 프로필 뱃지
        CreateTitleProfileBadge(titlePanel.transform);

        // 우측 상단 바로가기 버튼들 (설정, 랭킹)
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
        bRect.anchoredPosition = new Vector2(35f, -32f);
        bRect.sizeDelta = new Vector2(320f, 82f);

        var bImg = badgeObj.GetComponent<Image>();
        HDungeonUITheme.StylePanel(bImg, 1.2f);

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

        // 초상화
        var pObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
        pObj.transform.SetParent(badgeObj.transform, false);
        var pRect = pObj.GetComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0f, 0.5f);
        pRect.anchorMax = new Vector2(0f, 0.5f);
        pRect.pivot = new Vector2(0f, 0.5f);
        pRect.anchoredPosition = new Vector2(10f, 0f);
        pRect.sizeDelta = new Vector2(62f, 62f);
        var pImg = pObj.GetComponent<Image>();
        if (avatarGuideSprite != null) pImg.sprite = avatarGuideSprite;
        pImg.preserveAspect = true;

        // 이름 텍스트
        var tObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(badgeObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0f, 0f);
        tRect.anchorMax = new Vector2(1f, 1f);
        tRect.offsetMin = new Vector2(80f, 6f);
        tRect.offsetMax = new Vector2(-10f, -6f);
        var tm = tObj.GetComponent<TextMeshProUGUI>();
        tm.text = $"<b><size=18><color=#D9BF8C>수습기사</color></size></b>\n<b><size=22><color=#FAE6B3>{currentNick}</color></size></b>";
        tm.lineSpacing = 4f;
        tm.raycastTarget = false;
        if (koreanFont != null) tm.font = koreanFont;
    }

    private void CreateTitleTopButtons(Transform parent)
    {
        // 1. 설정 버튼
        var stObj = new GameObject("Btn_TopSettings", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        stObj.transform.SetParent(parent, false);
        var stRect = stObj.GetComponent<RectTransform>();
        stRect.anchorMin = new Vector2(1f, 1f);
        stRect.anchorMax = new Vector2(1f, 1f);
        stRect.pivot = new Vector2(1f, 1f);
        stRect.anchoredPosition = new Vector2(-35f, -36f);
        stRect.sizeDelta = new Vector2(165f, 72f);

        var stImg = stObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(stImg, HDungeonUITheme.ButtonStyle.Secondary, 1.4f);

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
        stTmp.text = "<b><color=#FAE6B3>설정</color></b>";
        stTmp.fontSize = 24f;
        stTmp.alignment = TextAlignmentOptions.Center;
        stTmp.raycastTarget = false;
        if (koreanFont != null) stTmp.font = koreanFont;

        // 2. 랭킹 버튼
        var rkObj = new GameObject("Btn_TopRanking", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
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
        rkTmp.text = "<b><color=#FAE6B3>★ 랭킹</color></b>";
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
    // 2. 3D 부유 섬 미니어처 캐러셀 스테이지 선택 패널 (Figma 고딕 던전 테마)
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
        _dioramaRawImage.raycastTarget = true;

        var swipeHandler = rawObj.GetComponent<HCarouselSwipeHandler>();
        swipeHandler.OnSwipeLeft = () => carousel.NextStage();
        swipeHandler.OnSwipeRight = () => carousel.PrevStage();
        swipeHandler.OnClickLeftThird = () => carousel.PrevStage();
        swipeHandler.OnClickRightThird = () => carousel.NextStage();

        // 3) 상단 헤더: 수습기사 프로필 / 대형 STAGE SELECT 배너 / 우측 액션 버튼
        CreateCarouselTopHeader(stageSelectPanel.transform);

        // 4) 좌/우 대형 고딕 스톤 화살표 버튼 (◀, ▶)
        CreateCarouselArrowButtons(stageSelectPanel.transform, carousel);

        // 5) 중앙 하단 대형 스테이지 정보 카드 (석판 패널, 번호, 타이틀, 상태 배지, 설명)
        CreateCarouselCenterStageInfo(stageSelectPanel.transform);

        // 6) 하단 바: 원정 제패 진행도 (좌측) & 대형 던전 입장 버튼 (우측)
        CreateCarouselBottomBar(stageSelectPanel.transform, carousel);

        // 7) 토스트 알림 컨테이너
        CreateToastContainer(stageSelectPanel.transform);

        carousel.OnStageChanged = OnCarouselStageChanged;
        stageSelectPanel.SetActive(false);
    }

    private void CreateCarouselTopHeader(Transform parent)
    {
        // 1. 좌측 프로필 (수습기사 [닉네임]) - 시원한 크기의 석판 패널
        string nick = HClearRecordBoard.HasNickName ? HClearRecordBoard.NickName : "지휘관";
        var profileObj = new GameObject("TopProfileContainer", typeof(RectTransform), typeof(Image));
        profileObj.transform.SetParent(parent, false);
        var prRect = profileObj.GetComponent<RectTransform>();
        prRect.anchorMin = new Vector2(0f, 1f);
        prRect.anchorMax = new Vector2(0f, 1f);
        prRect.pivot = new Vector2(0f, 1f);
        prRect.anchoredPosition = new Vector2(40f, -25f);
        prRect.sizeDelta = new Vector2(350f, 92f);

        var prImg = profileObj.GetComponent<Image>();
        HDungeonUITheme.StylePanel(prImg, 1.2f);

        // 프로필 아바타
        var avatarObj = new GameObject("AvatarPortrait", typeof(RectTransform), typeof(Image));
        avatarObj.transform.SetParent(profileObj.transform, false);
        var avRect = avatarObj.GetComponent<RectTransform>();
        avRect.anchorMin = new Vector2(0f, 0.5f);
        avRect.anchorMax = new Vector2(0f, 0.5f);
        avRect.pivot = new Vector2(0f, 0.5f);
        avRect.anchoredPosition = new Vector2(12f, 0f);
        avRect.sizeDelta = new Vector2(68f, 68f);
        var avImg = avatarObj.GetComponent<Image>();
        if (avatarGuideSprite != null) avImg.sprite = avatarGuideSprite;
        avImg.preserveAspect = true;

        // 지휘관 닉네임 & 칭호 텍스트
        var nameObj = new GameObject("Text_ProfileName", typeof(RectTransform), typeof(TextMeshProUGUI));
        nameObj.transform.SetParent(profileObj.transform, false);
        var nmRect = nameObj.GetComponent<RectTransform>();
        nmRect.anchorMin = new Vector2(0f, 0f);
        nmRect.anchorMax = new Vector2(1f, 1f);
        nmRect.offsetMin = new Vector2(90f, 8f);
        nmRect.offsetMax = new Vector2(-12f, -8f);
        var nmText = nameObj.GetComponent<TextMeshProUGUI>();
        nmText.text = $"<b><size=19><color=#D9BF8C>수습기사</color></size></b>\n<b><size=24><color=#FAE6B3>{nick}</color></size></b>";
        nmText.lineSpacing = 4f;
        nmText.raycastTarget = false;
        if (koreanFont != null) nmText.font = koreanFont;

        // 2. 중앙 상단 던전 헤더 (대형 STAGE SELECT + 황금 디바이더)
        var topCenterObj = new GameObject("TopCenterHeader", typeof(RectTransform));
        topCenterObj.transform.SetParent(parent, false);
        var tcRect = topCenterObj.GetComponent<RectTransform>();
        tcRect.anchorMin = new Vector2(0.5f, 1f);
        tcRect.anchorMax = new Vector2(0.5f, 1f);
        tcRect.pivot = new Vector2(0.5f, 1f);
        tcRect.anchoredPosition = new Vector2(0f, -16f);
        tcRect.sizeDelta = new Vector2(750f, 115f);

        var titleTextObj = new GameObject("HeaderTitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleTextObj.transform.SetParent(topCenterObj.transform, false);
        var ttRect = titleTextObj.GetComponent<RectTransform>();
        ttRect.anchorMin = new Vector2(0.5f, 1f);
        ttRect.anchorMax = new Vector2(0.5f, 1f);
        ttRect.pivot = new Vector2(0.5f, 1f);
        ttRect.anchoredPosition = new Vector2(0f, 0f);
        ttRect.sizeDelta = new Vector2(750f, 54f);
        var tt = titleTextObj.GetComponent<TextMeshProUGUI>();
        tt.text = "<b>STAGE SELECT</b>";
        tt.fontSize = 50f;
        tt.characterSpacing = 8f;
        tt.alignment = TextAlignmentOptions.Center;
        tt.color = new Color(0.98f, 0.90f, 0.70f);
        if (headerFont != null) tt.font = headerFont;

        if (bannerHeaderSprite != null)
        {
            var divObj = new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
            divObj.transform.SetParent(topCenterObj.transform, false);
            var dRect = divObj.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0.5f, 1f);
            dRect.anchorMax = new Vector2(0.5f, 1f);
            dRect.pivot = new Vector2(0.5f, 1f);
            dRect.anchoredPosition = new Vector2(0f, -50f);
            dRect.sizeDelta = new Vector2(620f, 44f);
            var dImg = divObj.GetComponent<Image>();
            dImg.sprite = bannerHeaderSprite;
            dImg.preserveAspect = true;
            dImg.color = Color.white;
            dImg.raycastTarget = false;
        }

        var subTextObj = new GameObject("HeaderSubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        subTextObj.transform.SetParent(topCenterObj.transform, false);
        var stRect = subTextObj.GetComponent<RectTransform>();
        stRect.anchorMin = new Vector2(0.5f, 1f);
        stRect.anchorMax = new Vector2(0.5f, 1f);
        stRect.pivot = new Vector2(0.5f, 1f);
        stRect.anchoredPosition = new Vector2(0f, -88f);
        stRect.sizeDelta = new Vector2(750f, 30f);
        var st = subTextObj.GetComponent<TextMeshProUGUI>();
        st.text = "마왕성 탈출을 위한 5개의 시련";
        st.fontSize = 20f;
        st.characterSpacing = 3f;
        st.alignment = TextAlignmentOptions.Center;
        st.color = new Color(0.88f, 0.78f, 0.58f, 0.95f);
        if (koreanFont != null) st.font = koreanFont;

        // 3. 우측 액션 버튼들 (랭킹 / 설정 / 타이틀) - 큼직한 고딕 버튼
        var rightBtnsObj = new GameObject("TopRightButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rightBtnsObj.transform.SetParent(parent, false);
        var rbGroupRect = rightBtnsObj.GetComponent<RectTransform>();
        rbGroupRect.anchorMin = new Vector2(1f, 1f);
        rbGroupRect.anchorMax = new Vector2(1f, 1f);
        rbGroupRect.pivot = new Vector2(1f, 1f);
        rbGroupRect.anchoredPosition = new Vector2(-40f, -25f);
        rbGroupRect.sizeDelta = new Vector2(490f, 68f);

        var rbGroupLayout = rightBtnsObj.GetComponent<HorizontalLayoutGroup>();
        rbGroupLayout.spacing = 15f;
        rbGroupLayout.childAlignment = TextAnchor.MiddleRight;
        rbGroupLayout.childControlWidth = false;
        rbGroupLayout.childControlHeight = false;

        CreateCarouselSecondaryButton(rightBtnsObj.transform, "★ 랭킹", 150f, () => ShowRanking());
        CreateCarouselSecondaryButton(rightBtnsObj.transform, "설정", 140f, () => HDungeonSettingsModal.Open(isGameScene: false));
        CreateCarouselSecondaryButton(rightBtnsObj.transform, "← 타이틀", 160f, () => ShowTitle());
    }

    private void CreateCarouselSecondaryButton(Transform parent, string label, float width, Action onClick)
    {
        var btnObj = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        btnObj.transform.SetParent(parent, false);
        var rect = btnObj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(width, 64f);

        var img = btnObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(img, HDungeonUITheme.ButtonStyle.Secondary, 1.3f);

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
        tm.fontSize = 23f;
        tm.alignment = TextAlignmentOptions.Center;
        tm.color = new Color(0.98f, 0.90f, 0.70f);
        tm.raycastTarget = false;
        if (koreanFont != null) tm.font = koreanFont;
    }

    private void CreateCarouselArrowButtons(Transform parent, HDungeonStagePreviewCarousel carousel)
    {
        // 1. 좌측 대형 스톤 화살표 버튼 (◀) - 중앙 섬 바로 좌측에 균형있게 배치
        var leftObj = new GameObject("Btn_PrevStage", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup), typeof(HDungeonUIButton));
        leftObj.transform.SetParent(parent, false);
        var lRect = leftObj.GetComponent<RectTransform>();
        lRect.anchorMin = new Vector2(0.5f, 0.5f);
        lRect.anchorMax = new Vector2(0.5f, 0.5f);
        lRect.pivot = new Vector2(0.5f, 0.5f);
        lRect.anchoredPosition = new Vector2(-540f, 15f);
        lRect.sizeDelta = new Vector2(96f, 96f);

        var lImg = leftObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(lImg, HDungeonUITheme.ButtonStyle.Secondary, 1.2f);

        var lTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        lTextObj.transform.SetParent(leftObj.transform, false);
        var ltRect = lTextObj.GetComponent<RectTransform>();
        ltRect.anchorMin = Vector2.zero;
        ltRect.anchorMax = Vector2.one;
        ltRect.offsetMin = Vector2.zero;
        ltRect.offsetMax = Vector2.zero;
        var lt = lTextObj.GetComponent<TextMeshProUGUI>();
        lt.text = "<b><size=50><color=#FAE6B3>◀</color></size></b>";
        lt.alignment = TextAlignmentOptions.Center;
        lt.raycastTarget = false;
        if (koreanFont != null) lt.font = koreanFont;

        _btnPrevStage = leftObj.GetComponent<Button>();
        _arrowLeftCg = leftObj.GetComponent<CanvasGroup>();
        var lDbtn = leftObj.GetComponent<HDungeonUIButton>();

        _btnPrevStage.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            lDbtn.AnimateClick(() => carousel.PrevStage());
        });

        // 2. 우측 대형 스톤 화살표 버튼 (▶) - 중앙 섬 바로 우측에 균형있게 배치
        var rightObj = new GameObject("Btn_NextStage", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup), typeof(HDungeonUIButton));
        rightObj.transform.SetParent(parent, false);
        var rRect = rightObj.GetComponent<RectTransform>();
        rRect.anchorMin = new Vector2(0.5f, 0.5f);
        rRect.anchorMax = new Vector2(0.5f, 0.5f);
        rRect.pivot = new Vector2(0.5f, 0.5f);
        rRect.anchoredPosition = new Vector2(540f, 15f);
        rRect.sizeDelta = new Vector2(96f, 96f);

        var rImg = rightObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(rImg, HDungeonUITheme.ButtonStyle.Secondary, 1.2f);

        var rTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        rTextObj.transform.SetParent(rightObj.transform, false);
        var rtRect = rTextObj.GetComponent<RectTransform>();
        rtRect.anchorMin = Vector2.zero;
        rtRect.anchorMax = Vector2.one;
        rtRect.offsetMin = Vector2.zero;
        rtRect.offsetMax = Vector2.zero;
        var rt = rTextObj.GetComponent<TextMeshProUGUI>();
        rt.text = "<b><size=50><color=#FAE6B3>▶</color></size></b>";
        rt.alignment = TextAlignmentOptions.Center;
        rt.raycastTarget = false;
        if (koreanFont != null) rt.font = koreanFont;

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
        // 중앙 하단 대형 메인 석판 패널 (panel_dungeon_stone, 1020 x 170)
        var cardObj = new GameObject("CenterStageInfoCard", typeof(RectTransform), typeof(Image));
        cardObj.transform.SetParent(parent, false);
        var cRect = cardObj.GetComponent<RectTransform>();
        cRect.anchorMin = new Vector2(0.5f, 0f);
        cRect.anchorMax = new Vector2(0.5f, 0f);
        cRect.pivot = new Vector2(0.5f, 0f);
        cRect.anchoredPosition = new Vector2(0f, 155f);
        cRect.sizeDelta = new Vector2(1000f, 170f);

        var cImg = cardObj.GetComponent<Image>();
        HDungeonUITheme.StylePanel(cImg, 1.0f);

        // 1. 좌측 상태 아치형 태블릿 (btn_stage_cleared, btn_stage_active, btn_stage_locked)
        var tabletObj = new GameObject("StatusTablet", typeof(RectTransform), typeof(Image));
        tabletObj.transform.SetParent(cardObj.transform, false);
        var tRect = tabletObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0f, 0.5f);
        tRect.anchorMax = new Vector2(0f, 0.5f);
        tRect.pivot = new Vector2(0f, 0.5f);
        tRect.anchoredPosition = new Vector2(30f, 0f);
        tRect.sizeDelta = new Vector2(110f, 130f);
        _stageStatusTabletImg = tabletObj.GetComponent<Image>();
        _stageStatusTabletImg.sprite = btnActiveSprite;
        _stageStatusTabletImg.preserveAspect = true;

        var statusTextObj = new GameObject("Text_Status", typeof(RectTransform), typeof(TextMeshProUGUI));
        statusTextObj.transform.SetParent(tabletObj.transform, false);
        var stRect = statusTextObj.GetComponent<RectTransform>();
        stRect.anchorMin = new Vector2(0.5f, 0f);
        stRect.anchorMax = new Vector2(0.5f, 0f);
        stRect.pivot = new Vector2(0.5f, 0f);
        stRect.anchoredPosition = new Vector2(0f, 12f);
        stRect.sizeDelta = new Vector2(110f, 28f);
        _stageStatusText = statusTextObj.GetComponent<TextMeshProUGUI>();
        _stageStatusText.text = "<b>도전 가능</b>";
        _stageStatusText.fontSize = 18f;
        _stageStatusText.alignment = TextAlignmentOptions.Center;
        _stageStatusText.color = new Color(1.0f, 0.90f, 0.65f);
        _stageStatusText.raycastTarget = false;
        if (koreanFont != null) _stageStatusText.font = koreanFont;

        // 2. 우측 텍스트 영역 (타이틀, 기록, 설명)
        var infoAreaObj = new GameObject("InfoTextArea", typeof(RectTransform));
        infoAreaObj.transform.SetParent(cardObj.transform, false);
        var iaRect = infoAreaObj.GetComponent<RectTransform>();
        iaRect.anchorMin = new Vector2(0f, 0f);
        iaRect.anchorMax = new Vector2(1f, 1f);
        iaRect.offsetMin = new Vector2(160f, 16f);
        iaRect.offsetMax = new Vector2(-30f, -16f);

        // 스테이지 타이틀
        var titleObj = new GameObject("Text_StageTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(infoAreaObj.transform, false);
        var ttRect = titleObj.GetComponent<RectTransform>();
        ttRect.anchorMin = new Vector2(0f, 1f);
        ttRect.anchorMax = new Vector2(1f, 1f);
        ttRect.pivot = new Vector2(0f, 1f);
        ttRect.anchoredPosition = new Vector2(0f, 0f);
        ttRect.sizeDelta = new Vector2(0f, 44f);
        _stageTitleText = titleObj.GetComponent<TextMeshProUGUI>();
        _stageTitleText.text = "<b><size=34><color=#FAE6B3>1층: 잊혀진 회랑</color></size></b>";
        _stageTitleText.characterSpacing = 2f;
        _stageTitleText.color = new Color(0.98f, 0.90f, 0.70f);
        _stageTitleText.raycastTarget = false;
        if (headerFont != null) _stageTitleText.font = headerFont;

        // 기록 / 별점
        var recObj = new GameObject("Text_StageRecord", typeof(RectTransform), typeof(TextMeshProUGUI));
        recObj.transform.SetParent(infoAreaObj.transform, false);
        var recRect = recObj.GetComponent<RectTransform>();
        recRect.anchorMin = new Vector2(0f, 1f);
        recRect.anchorMax = new Vector2(1f, 1f);
        recRect.pivot = new Vector2(0f, 1f);
        recRect.anchoredPosition = new Vector2(0f, -44f);
        recRect.sizeDelta = new Vector2(0f, 32f);
        _stageRecordText = recObj.GetComponent<TextMeshProUGUI>();
        _stageRecordText.text = "최고 기록: <color=#FFB35C>--:--.--</color>   <color=#FBBF24>★ ★ ★</color>";
        _stageRecordText.fontSize = 22f;
        _stageRecordText.color = new Color(0.88f, 0.78f, 0.58f);
        _stageRecordText.raycastTarget = false;
        if (koreanFont != null) _stageRecordText.font = koreanFont;

        // 서브 설명
        var descObj = new GameObject("Text_StageDesc", typeof(RectTransform), typeof(TextMeshProUGUI));
        descObj.transform.SetParent(infoAreaObj.transform, false);
        var dcRect = descObj.GetComponent<RectTransform>();
        dcRect.anchorMin = new Vector2(0f, 0f);
        dcRect.anchorMax = new Vector2(1f, 0f);
        dcRect.pivot = new Vector2(0f, 0f);
        dcRect.anchoredPosition = new Vector2(0f, 0f);
        dcRect.sizeDelta = new Vector2(0f, 44f);
        _stageDescText = descObj.GetComponent<TextMeshProUGUI>();
        _stageDescText.text = "기본 점프와 슈퍼 바운스를 활용하여 초심자의 고대 유적을 돌파하세요.";
        _stageDescText.fontSize = 18f;
        _stageDescText.lineSpacing = 4f;
        _stageDescText.color = new Color(0.82f, 0.76f, 0.68f);
        _stageDescText.raycastTarget = false;
        if (koreanFont != null) _stageDescText.font = koreanFont;
    }

    private void CreateCarouselBottomBar(Transform parent, HDungeonStagePreviewCarousel carousel)
    {
        // 1. 좌측 하단 대형 원정 제패 진행도 카드 (panel_dungeon_stone, 440 x 115)
        var starCardObj = new GameObject("StarRewardsCard", typeof(RectTransform), typeof(Image));
        starCardObj.transform.SetParent(parent, false);
        var scRect = starCardObj.GetComponent<RectTransform>();
        scRect.anchorMin = new Vector2(0f, 0f);
        scRect.anchorMax = new Vector2(0f, 0f);
        scRect.pivot = new Vector2(0f, 0f);
        scRect.anchoredPosition = new Vector2(55f, 25f);
        scRect.sizeDelta = new Vector2(440f, 115f);

        var scImg = starCardObj.GetComponent<Image>();
        HDungeonUITheme.StylePanel(scImg, 1.1f);

        // 라벨
        var sctObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        sctObj.transform.SetParent(starCardObj.transform, false);
        var sctRect = sctObj.GetComponent<RectTransform>();
        sctRect.anchorMin = new Vector2(0f, 0.55f);
        sctRect.anchorMax = new Vector2(1f, 1f);
        sctRect.offsetMin = new Vector2(25f, 0f);
        sctRect.offsetMax = new Vector2(-25f, -8f);
        var sct = sctObj.GetComponent<TextMeshProUGUI>();
        sct.text = "<b><color=#FAE6B3>★ 원정 제패 진행도</color></b>";
        sct.fontSize = 22f;
        sct.alignment = TextAlignmentOptions.Left;
        sct.raycastTarget = false;
        if (koreanFont != null) sct.font = koreanFont;

        // 진행도 슬라이더 트랙
        var barBgObj = new GameObject("BarBg", typeof(RectTransform), typeof(Image));
        barBgObj.transform.SetParent(starCardObj.transform, false);
        var bbRect = barBgObj.GetComponent<RectTransform>();
        bbRect.anchorMin = new Vector2(0f, 0.12f);
        bbRect.anchorMax = new Vector2(1f, 0.48f);
        bbRect.offsetMin = new Vector2(25f, 0f);
        bbRect.offsetMax = new Vector2(-25f, 0f);
        var bbImg = barBgObj.GetComponent<Image>();
        if (sliderTrackSprite != null)
        {
            bbImg.sprite = sliderTrackSprite;
            bbImg.type = Image.Type.Sliced;
            bbImg.color = Color.white;
        }
        else
        {
            bbImg.color = new Color(0.10f, 0.08f, 0.06f, 1f);
        }

        // 진행도 바 채우기
        var barFillObj = new GameObject("BarFill", typeof(RectTransform), typeof(Image));
        barFillObj.transform.SetParent(barBgObj.transform, false);
        var bfRect = barFillObj.GetComponent<RectTransform>();
        bfRect.anchorMin = Vector2.zero;
        bfRect.anchorMax = new Vector2(0.5f, 1f);
        bfRect.offsetMin = Vector2.zero;
        bfRect.offsetMax = Vector2.zero;
        _starRewardsFill = barFillObj.GetComponent<Image>();
        if (sliderFillSprite != null)
        {
            _starRewardsFill.sprite = sliderFillSprite;
            _starRewardsFill.type = Image.Type.Sliced;
            _starRewardsFill.color = Color.white;
        }
        else
        {
            _starRewardsFill.color = new Color(1.0f, 0.60f, 0.24f, 1f);
        }

        // 진행도 텍스트 (예: "6 / 15 ★")
        var progTextObj = new GameObject("ProgText", typeof(RectTransform), typeof(TextMeshProUGUI));
        progTextObj.transform.SetParent(barBgObj.transform, false);
        var pgtRect = progTextObj.GetComponent<RectTransform>();
        pgtRect.anchorMin = Vector2.zero;
        pgtRect.anchorMax = Vector2.one;
        pgtRect.offsetMin = Vector2.zero;
        pgtRect.offsetMax = Vector2.zero;
        _starRewardsText = progTextObj.GetComponent<TextMeshProUGUI>();
        _starRewardsText.text = "<b>6 / 15 ★</b>";
        _starRewardsText.fontSize = 18f;
        _starRewardsText.alignment = TextAlignmentOptions.Center;
        _starRewardsText.color = Color.white;
        _starRewardsText.raycastTarget = false;
        if (headerFont != null) _starRewardsText.font = headerFont;

        // 2. 우측 하단 대형 고딕 던전 입장 버튼 (btn_title_menu, 440 x 115)
        var playBtnObj = new GameObject("Btn_PLAY", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        playBtnObj.transform.SetParent(parent, false);
        var pbRect = playBtnObj.GetComponent<RectTransform>();
        pbRect.anchorMin = new Vector2(1f, 0f);
        pbRect.anchorMax = new Vector2(1f, 0f);
        pbRect.pivot = new Vector2(1f, 0f);
        pbRect.anchoredPosition = new Vector2(-55f, 25f);
        pbRect.sizeDelta = new Vector2(440f, 115f);

        var pbImg = playBtnObj.GetComponent<Image>();
        if (btnMenuSprite != null)
        {
            pbImg.sprite = btnMenuSprite;
            pbImg.type = Image.Type.Sliced;
            pbImg.color = Color.white;
        }
        else
        {
            HDungeonUITheme.StyleButton(pbImg, HDungeonUITheme.ButtonStyle.Primary);
        }

        _btnPlay = playBtnObj.GetComponent<Button>();
        var pbDbtn = playBtnObj.GetComponent<HDungeonUIButton>();

        var pbtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        pbtObj.transform.SetParent(playBtnObj.transform, false);
        var pbtRect = pbtObj.GetComponent<RectTransform>();
        pbtRect.anchorMin = Vector2.zero;
        pbtRect.anchorMax = Vector2.one;
        pbtRect.offsetMin = new Vector2(0f, 6f);
        pbtRect.offsetMax = new Vector2(0f, -6f);
        _btnPlayText = pbtObj.GetComponent<TextMeshProUGUI>();
        _btnPlayText.text = "<b><size=44><color=#FFF2B2>던전 입장</color></size></b>";
        _btnPlayText.alignment = TextAlignmentOptions.Center;
        _btnPlayText.raycastTarget = false;
        if (koreanFont != null) _btnPlayText.font = koreanFont;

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
        tRect.anchorMin = new Vector2(0.5f, 0.48f);
        tRect.anchorMax = new Vector2(0.5f, 0.48f);
        tRect.pivot = new Vector2(0.5f, 0.5f);
        tRect.sizeDelta = new Vector2(740f, 85f);

        var tImg = _toastRoot.GetComponent<Image>();
        HDungeonUITheme.StylePanel(tImg, 1.2f);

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
        _toastText.fontSize = 22f;
        _toastText.alignment = TextAlignmentOptions.Center;
        _toastText.color = new Color(1.0f, 0.94f, 0.82f);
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

        if (currentIndex == 6)
        {
            ShowToast("마왕성 탈출 이후의 새로운 모험은 제작 예정입니다! 5층 엔딩을 달성해보세요.");
            return;
        }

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
        int unlockedStage = PlayerPrefs.GetInt("UnlockedStage", 1);

        // 1. 화살표 활성/불투명도 갱신
        if (_arrowLeftCg != null) _arrowLeftCg.alpha = (currentIndex <= 1) ? 0.35f : 1.0f;
        if (_arrowRightCg != null) _arrowRightCg.alpha = (currentIndex >= HDungeonStagePreviewCarousel.TotalCarouselSlots) ? 0.35f : 1.0f;

        // 2. 스테이지 타이틀 & 설명 갱신
        if (_stageTitleText != null)
        {
            switch (currentIndex)
            {
                case 1: _stageTitleText.text = "<b><size=34><color=#FAE6B3>1층: 잊혀진 회랑</color></size></b>   <size=24><color=#FBBF24>[ 1 / 5 ]</color></size>"; break;
                case 2: _stageTitleText.text = "<b><size=34><color=#FAE6B3>2층: 룬의 디딤돌</color></size></b>   <size=24><color=#FBBF24>[ 2 / 5 ]</color></size>"; break;
                case 3: _stageTitleText.text = "<b><size=34><color=#FAE6B3>3층: 중력의 균열</color></size></b>   <size=24><color=#FBBF24>[ 3 / 5 ]</color></size>"; break;
                case 4: _stageTitleText.text = "<b><size=34><color=#FAE6B3>4층: 마왕의 결투장</color></size></b>   <size=24><color=#FBBF24>[ 4 / 5 ]</color></size>"; break;
                case 5: _stageTitleText.text = "<b><size=34><color=#FDE047>5층: 마왕의 옥좌 (탈출구)</color></size></b>   <size=24><color=#FDE047>[ 5 / 5 ★최종장]</color></size>"; break;
                case 6: _stageTitleText.text = "<b><size=34><color=#D9BF8C>신규 모험: 제작 예정..</color></size></b>   <size=24><color=#9CA3AF>[ 6+ ]</color></size>"; break;
            }
        }

        if (_stageDescText != null)
        {
            switch (currentIndex)
            {
                case 1: _stageDescText.text = "기본 점프와 슈퍼 바운스를 활용하여 정밀 도약으로 고대 유적을 돌파하세요."; break;
                case 2: _stageDescText.text = "타오르는 용암 위 좁아진 룬 발판과 순찰 가디언을 피해 신속하게 돌파하세요."; break;
                case 3: _stageDescText.text = "빙판 미끄럼과 가시 함정, 공중 단차를 카드로 극복하며 심연 균열을 넘어가세요."; break;
                case 4: _stageDescText.text = "결투장의 정예 가디언들과 연속 화염 함정을 뚫고 최상층 관문으로 전진하세요."; break;
                case 5: _stageDescText.text = "거대한 3단 복합 첨탑을 정복하고 옥좌 너머의 황금빛 탈출구로 마왕성을 탈출하세요!"; break;
                case 6: _stageDescText.text = "마왕성을 탈출한 이후의 새로운 모험 구역은 현재 제작 예정입니다!"; break;
            }
        }

        // 3. 기록 및 별점 표시
        if (_stageRecordText != null)
        {
            if (currentIndex == 6)
            {
                _stageRecordText.text = "상태: <color=#FBBF24>제작 중</color> (마왕성 탈출 이후 구역)";
            }
            else if (currentIndex > unlockedStage)
            {
                _stageRecordText.text = "상태: <color=#9CA3AF>봉인됨</color> (이전 층을 클리어하세요)";
            }
            else
            {
                var record = HStageRecordStore.Get(currentIndex);
                int stars = HStageRecordStore.GetStars(currentIndex);
                string starString = "";
                for (int s = 0; s < 3; s++)
                {
                    starString += (s < stars) ? "<color=#FBBF24>★</color> " : "<color=#4B453E>★</color> ";
                }

                if (record != null && record.bestTime > 0f)
                {
                    int m = Mathf.FloorToInt(record.bestTime / 60f);
                    float sec = record.bestTime % 60f;
                    _stageRecordText.text = $"최고 기록: <color=#FFB35C>{m:00}:{sec:00.00}</color>   {starString}";
                }
                else
                {
                    _stageRecordText.text = $"최고 기록: <color=#A8977E>--:--.--</color>   {starString}";
                }
            }
        }

        // 4. 좌측 상태 아치 태블릿 갱신
        if (_stageStatusTabletImg != null)
        {
            if (currentIndex == 6)
            {
                _stageStatusTabletImg.sprite = btnLockedSprite;
                if (_stageStatusText != null)
                {
                    _stageStatusText.text = "<b>제작중</b>";
                    _stageStatusText.color = new Color(0.96f, 0.78f, 0.25f);
                }
            }
            else
            {
                var record = HStageRecordStore.Get(currentIndex);
                bool isCleared = currentIndex < unlockedStage || record != null;
                bool isCurrent = currentIndex == unlockedStage;

                if (isCleared)
                {
                    _stageStatusTabletImg.sprite = btnClearedSprite;
                    if (_stageStatusText != null)
                    {
                        _stageStatusText.text = "<b>클리어</b>";
                        _stageStatusText.color = new Color(0.65f, 0.95f, 0.70f);
                    }
                }
                else if (isCurrent)
                {
                    _stageStatusTabletImg.sprite = btnActiveSprite;
                    if (_stageStatusText != null)
                    {
                        _stageStatusText.text = "<b>도전 가능</b>";
                        _stageStatusText.color = new Color(1.0f, 0.85f, 0.35f);
                    }
                }
                else
                {
                    _stageStatusTabletImg.sprite = btnLockedSprite;
                    if (_stageStatusText != null)
                    {
                        _stageStatusText.text = "<b>잠김</b>";
                        _stageStatusText.color = new Color(0.70f, 0.68f, 0.65f);
                    }
                }
            }
        }

        // 5. 하단 원정 진행도 수집량 갱신
        int totalCollectedStars = HStageRecordStore.GetTotalStars();
        int maxStars = totalStages * 3; // 15개
        if (_starRewardsText != null) _starRewardsText.text = $"<b>{totalCollectedStars} / {maxStars} ★</b>";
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
                _btnPlayText.text = "<b><size=34><color=#A8977E>제작 예정..</color></size></b>";
            }
            else if (currentIndex > unlockedStage)
            {
                _btnPlayText.text = "<b><size=38><color=#9CA3AF>봉인됨 (잠김)</color></size></b>";
            }
            else
            {
                _btnPlayText.text = "<b><size=44><color=#FFF2B2>던전 입장</color></size></b>";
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

        // 캐러셀 배경: Figma 다크 고딕 석벽 및 횃불 배경 적용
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
        HDungeonTitle3DTorchRenderer.Instance?.SetVisible(false);
        HSceneLoadingOverlay.LoadScene("4_GameScene");
    }

    private void PlayButtonClickSound()
    {
        HSoundMng.PlayButtonClick();
    }
}

/// <summary>
/// 캐러셀 디오라마 화면에서 모바일 스와이프 드래그 제스처 및 좌우 1/4 터치를 감지하여 스테이지를 스왑합니다.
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
            if (deltaX < 0) OnSwipeLeft?.Invoke();
            else OnSwipeRight?.Invoke();
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (_isDragging) return;

        float normX = eventData.position.x / Screen.width;
        if (normX < 0.25f)
        {
            OnClickLeftThird?.Invoke();
        }
        else if (normX > 0.75f)
        {
            OnClickRightThird?.Invoke();
        }
    }
}
