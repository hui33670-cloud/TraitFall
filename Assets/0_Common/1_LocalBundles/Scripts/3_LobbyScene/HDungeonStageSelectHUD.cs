using System;
using System.Collections;
using System.Collections.Generic;
using AirFishLab.ScrollingList;
using AirFishLab.ScrollingList.ContentManagement;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DG.Tweening;
#if UNITY_EDITOR
using UnityEditor;
#endif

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

    [Header("[UI 패널 프리팹 / 씬 오브젝트 (SafeAreaPanel 관리)]")]
    [Tooltip("SafeAreaPanel 아래에 프리팹으로 배치된 오브젝트가 있으면 자동으로 우선 연결하여 사용합니다.")]
    public GameObject titlePanel;
    public GameObject stageSelectPanel;
    public GameObject subStageSelectPanel;
    public GameObject rankingPanel;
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
    private RectTransform _starGaugeFillRect;
    private Image _starRewardsFill;
    private TextMeshProUGUI _starGaugeNumberText;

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

    // 중앙 잠금(개발중...) 텍스트 오버레이
    private GameObject _lockedMapOverlay;
    private TextMeshProUGUI _lockedMapOverlayText;

    // 세부 층 선택 CircularScrollingList
    private CircularScrollingList _subStageScrollList;
    private HDungeonSubStageListBank _subStageListBank;
    [SerializeField] private HDungeonSubStageListBox _subStageBoxPrefab;
    private bool _isSubStageScrollInitialized;
    private int _selectedChapter = HChapterContext.ChapterDungeon;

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

    private const int EndingUnlockCheatRequiredCycles = 20;
    private const string CheatUnlockVoiceCue = "Vo_Cheat_UnlockEnding";

    private int _rankingCheatCycleCount;
    private bool _isWaitingRankingClose;
    private GameObject _cheatEffectOverlay;
    private Coroutine _cheatEffectRoutine;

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
            int rankingChapter = PlayerPrefs.GetInt("OpenRankingChapter", HChapterContext.GetSelectedChapter());
            PlayerPrefs.DeleteKey("OpenRankingChapter");
            PlayerPrefs.Save();
            ShowRanking(rankingChapter);
        }
        else
        {
            ShowTitle();
        }

        HSoundMng.PlayBgmTrack(SoundClipNames.Bgm, fadeIn: 1.0f);
        PlayIntroCutsceneIfFirstTime();
    }

    private void Update()
    {
        CheckCheatKeys();
    }

    private float _lastCheatTime = -1f;
    private RectTransform _titleTextRect;
    private TextMeshProUGUI _titleTextTmp;

    private void CheckCheatKeys()
    {
        if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f1Key.wasPressedThisFrame)
        {
            TriggerClearRankingCheat();
        }
    }

    private void OnDestroy()
    {
        if (_titleTextRect != null) _titleTextRect.DOKill();
        if (_titleTextTmp != null) _titleTextTmp.DOKill();
        CleanupCheatEffectOverlay();
        var carousel = HDungeonStagePreviewCarousel.Instance;
        if (carousel != null) carousel.OnStageChanged -= OnCarouselStageChanged;
        if (_instance == this) _instance = null;
    }

    public void TriggerClearRankingCheat()
    {
        if (Time.unscaledTime - _lastCheatTime < 0.3f) return;
        _lastCheatTime = Time.unscaledTime;

        ResetRankingCheatProgress();
        HClearRecordBoard.ClearAllRankings();
        if (_rankingPanelView != null && rankingPanel != null && rankingPanel.activeSelf)
        {
            _rankingPanelView.Refresh();
        }
        ShowToast("<b><color=#FDE047>[치트]</color></b> 현재 랭킹 데이터가 모두 삭제되었습니다! (F1)");
        HSoundMng.PlayButtonClick();
        Debug.Log("[Cheat] F1 pressed: All rankings cleared.");
    }

    public void OnRankingButtonClicked()
    {
        _isWaitingRankingClose = true;
        ShowRanking();
    }

    public void OnRankingBackToTitleClicked()
    {
        bool completedCycle = _isWaitingRankingClose;
        _isWaitingRankingClose = false;
        ShowTitle();

        if (!completedCycle) return;

        _rankingCheatCycleCount++;
        if (_rankingCheatCycleCount >= EndingUnlockCheatRequiredCycles)
        {
            _rankingCheatCycleCount = 0;
            TriggerEndingUnlockCheat();
        }
    }

    public void OnSettingsButtonClicked()
    {
        ResetRankingCheatProgress();
        HDungeonSettingsModal.Open(isGameScene: false);
    }

    public void OnQuitButtonClicked()
    {
        ResetRankingCheatProgress();
        Application.Quit();
    }

    public void ResetRankingCheatProgress()
    {
        _rankingCheatCycleCount = 0;
        _isWaitingRankingClose = false;
    }

    public void TriggerEndingUnlockCheat()
    {
        PlayerPrefs.SetInt("DemonCastleEscaped", 1);
        PlayerPrefs.Save();

        HSoundMng.PlayEffectIfExists(SoundClipNames.StageClear);
        HSoundMng.PlayEffectIfExists(SoundClipNames.ExplosionMagic, 0.85f);
        HSoundMng.PlayVoice(CheatUnlockVoiceCue, 1.0f);

        PlayEndingUnlockCheatEffect();
        Debug.Log("[Cheat] Ranking 20-cycle cheat activated! Ending replay unlocked.");
    }

    private void PlayEndingUnlockCheatEffect()
    {
        CleanupCheatEffectOverlay();

        Transform host = UIMng.GetField(E_UIField.Front);
        if (host == null) host = _safeAreaContentTransform != null ? _safeAreaContentTransform : transform;

        _cheatEffectOverlay = new GameObject("EndingCheatCelebrationOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        _cheatEffectOverlay.transform.SetParent(host, false);
        _cheatEffectOverlay.transform.SetAsLastSibling();

        var overlayCanvas = _cheatEffectOverlay.GetComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = 10020;

        var overlayRect = _cheatEffectOverlay.GetComponent<RectTransform>();
        StretchFull(overlayRect);

        var overlayCg = _cheatEffectOverlay.GetComponent<CanvasGroup>();
        overlayCg.alpha = 1f;
        overlayCg.interactable = false;
        overlayCg.blocksRaycasts = false;

        // 1. 섬광 후 어두워지는 전체 화면 배경 (텍스트 대비 극대화)
        var dimObj = new GameObject("BackdropFlashDim", typeof(RectTransform), typeof(Image), typeof(HRenewFullScreenRect));
        dimObj.transform.SetParent(_cheatEffectOverlay.transform, false);
        StretchFull(dimObj.GetComponent<RectTransform>());
        var dimImg = dimObj.GetComponent<Image>();
        dimImg.color = new Color(1.0f, 0.94f, 0.68f, 0.58f);
        dimImg.raycastTarget = false;
        dimImg.DOColor(new Color(0.05f, 0.02f, 0.10f, 0.74f), 0.24f).SetEase(Ease.OutQuad).SetUpdate(true);

        // 2. 중앙 방사형 황금빛 후광 + 가로 플레어 + 충격파 버스트
        Texture2D glowTex = Resources.Load<Texture2D>("Materials/Lobby3D/T_Lobby_RadialGlow");
        if (glowTex != null)
        {
            var auraObj = new GameObject("RadialGlowAura", typeof(RectTransform), typeof(RawImage));
            auraObj.transform.SetParent(_cheatEffectOverlay.transform, false);
            var auraRect = auraObj.GetComponent<RectTransform>();
            auraRect.anchorMin = auraRect.anchorMax = new Vector2(0.5f, 0.5f);
            auraRect.pivot = new Vector2(0.5f, 0.5f);
            auraRect.anchoredPosition = new Vector2(0f, 44f);
            auraRect.sizeDelta = new Vector2(128f, 128f);
            auraRect.localScale = Vector3.one * 0.2f;
            var auraRaw = auraObj.GetComponent<RawImage>();
            auraRaw.texture = glowTex;
            auraRaw.color = new Color(1.0f, 0.62f, 0.14f, 0.58f);
            auraRaw.raycastTarget = false;
            auraRect.DOScale(11.5f, 0.45f).SetEase(Ease.OutExpo).SetUpdate(true);
            auraRect.DORotate(new Vector3(0f, 0f, 95f), 2.7f, RotateMode.FastBeyond360).SetEase(Ease.Linear).SetUpdate(true);

            var flareObj = new GameObject("HorizontalLightFlare", typeof(RectTransform), typeof(RawImage));
            flareObj.transform.SetParent(_cheatEffectOverlay.transform, false);
            var flareRect = flareObj.GetComponent<RectTransform>();
            flareRect.anchorMin = flareRect.anchorMax = new Vector2(0.5f, 0.5f);
            flareRect.pivot = new Vector2(0.5f, 0.5f);
            flareRect.anchoredPosition = new Vector2(0f, 44f);
            flareRect.sizeDelta = new Vector2(220f, 64f);
            flareRect.localScale = new Vector3(0.4f, 0.3f, 1f);
            var flareRaw = flareObj.GetComponent<RawImage>();
            flareRaw.texture = glowTex;
            flareRaw.color = new Color(0.95f, 0.48f, 0.14f, 0.52f);
            flareRaw.raycastTarget = false;
            flareRect.DOScale(new Vector3(9.2f, 3.6f, 1f), 0.32f).SetEase(Ease.OutExpo).SetUpdate(true);
            flareRaw.DOFade(0.28f, 0.55f).SetDelay(0.28f).SetUpdate(true);

            Color[] burstColors =
            {
                new Color(1.0f, 0.88f, 0.32f, 0.88f),
                new Color(0.45f, 0.85f, 1.0f, 0.75f)
            };
            for (int b = 0; b < burstColors.Length; b++)
            {
                var ringObj = new GameObject($"ShockwaveBurst_{b}", typeof(RectTransform), typeof(RawImage));
                ringObj.transform.SetParent(_cheatEffectOverlay.transform, false);
                var ringRect = ringObj.GetComponent<RectTransform>();
                ringRect.anchorMin = ringRect.anchorMax = new Vector2(0.5f, 0.5f);
                ringRect.pivot = new Vector2(0.5f, 0.5f);
                ringRect.anchoredPosition = new Vector2(0f, 44f);
                ringRect.sizeDelta = new Vector2(128f, 128f);
                ringRect.localScale = Vector3.one * 0.25f;
                var ringRaw = ringObj.GetComponent<RawImage>();
                ringRaw.texture = glowTex;
                ringRaw.color = burstColors[b];
                ringRaw.raycastTarget = false;
                float delay = b * 0.14f;
                ringRect.DOScale(15.5f, 0.80f).SetDelay(delay).SetEase(Ease.OutCubic).SetUpdate(true);
                ringRaw.DOFade(0f, 0.76f).SetDelay(delay + 0.06f).SetEase(Ease.InQuad).SetUpdate(true);
            }
        }

        // 3. 360도 방사형 별·스파클 폭발 파티클
        Sprite starSprite = Resources.Load<Sprite>("UI/Carousel/complete_VictoryStar");
        const int sparkCount = 18;
        Color[] sparkPalette =
        {
            new Color(1.0f, 0.90f, 0.28f, 1f),
            new Color(1.0f, 0.98f, 0.76f, 1f),
            new Color(0.52f, 0.90f, 1.0f, 1f)
        };
        for (int i = 0; i < sparkCount; i++)
        {
            var sparkObj = new GameObject($"CheatSpark_{i}", typeof(RectTransform), typeof(Image));
            sparkObj.transform.SetParent(_cheatEffectOverlay.transform, false);
            var sRect = sparkObj.GetComponent<RectTransform>();
            sRect.anchorMin = sRect.anchorMax = new Vector2(0.5f, 0.5f);
            sRect.pivot = new Vector2(0.5f, 0.5f);
            sRect.anchoredPosition = new Vector2(0f, 44f);
            float baseSize = UnityEngine.Random.Range(28f, 52f);
            sRect.sizeDelta = new Vector2(baseSize, baseSize);
            sRect.localScale = Vector3.one * 0.25f;

            var sImg = sparkObj.GetComponent<Image>();
            if (starSprite != null) sImg.sprite = starSprite;
            else sRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            sImg.preserveAspect = true;
            sImg.color = sparkPalette[i % sparkPalette.Length];
            sImg.raycastTarget = false;

            float angleRad = (i / (float)sparkCount) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.14f, 0.14f);
            float distX = UnityEngine.Random.Range(380f, 840f);
            float distY = UnityEngine.Random.Range(220f, 470f);
            Vector2 targetPos = new Vector2(Mathf.Cos(angleRad) * distX, 44f + Mathf.Sin(angleRad) * distY);
            float dur = UnityEngine.Random.Range(0.85f, 1.45f);

            sRect.DOAnchorPos(targetPos, dur).SetEase(Ease.OutCubic).SetUpdate(true);
            sRect.DOScale(1.1f, dur * 0.35f).SetEase(Ease.OutBack).SetUpdate(true);
            sRect.DORotate(new Vector3(0f, 0f, UnityEngine.Random.Range(240f, 540f)), dur, RotateMode.FastBeyond360).SetEase(Ease.OutQuad).SetUpdate(true);
            sImg.DOFade(0f, dur * 0.55f).SetDelay(dur * 0.45f).SetEase(Ease.InQuad).SetUpdate(true);
        }

        // 4. 초대형 "치트 발동!!" 텍스트 (선명한 짙은 그림자 레이어 + 밝은 금황색 메인 텍스트)
        var textGroupObj = new GameObject("CheatMainTextGroup", typeof(RectTransform));
        textGroupObj.transform.SetParent(_cheatEffectOverlay.transform, false);
        var textRect = textGroupObj.GetComponent<RectTransform>();
        textRect.anchorMin = textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.anchoredPosition = new Vector2(0f, 48f);
        textRect.sizeDelta = new Vector2(1820f, 340f);
        textRect.localScale = Vector3.one * 0.14f;

        CreateCheatHeadlineText(textGroupObj.transform, "CheatMainShadow", new Vector2(5f, -9f), new Color(0.11f, 0.03f, 0.16f, 0.94f));
        CreateCheatHeadlineText(textGroupObj.transform, "CheatMainText", Vector2.zero, new Color(1.0f, 0.93f, 0.36f, 1f));

        textRect.DOScale(1.16f, 0.22f).SetEase(Ease.OutBack).SetUpdate(true).OnComplete(() =>
        {
            if (textRect != null)
            {
                textRect.DOScale(1.0f, 0.16f).SetEase(Ease.OutQuad).SetUpdate(true);
            }
        });
        textRect.DOPunchAnchorPos(new Vector2(0f, 20f), 0.38f, 16, 0.85f).SetUpdate(true);

        // 5. 하단 해금 안내 서브 배너
        var subBannerObj = new GameObject("CheatSubBanner", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        subBannerObj.transform.SetParent(_cheatEffectOverlay.transform, false);
        var subRect = subBannerObj.GetComponent<RectTransform>();
        subRect.anchorMin = subRect.anchorMax = new Vector2(0.5f, 0.5f);
        subRect.pivot = new Vector2(0.5f, 0.5f);
        subRect.anchoredPosition = new Vector2(0f, -134f);
        subRect.sizeDelta = new Vector2(860f, 68f);

        var subBg = subBannerObj.GetComponent<Image>();
        if (panelStoneSprite != null)
        {
            subBg.sprite = panelStoneSprite;
            subBg.type = Image.Type.Sliced;
            subBg.pixelsPerUnitMultiplier = 1f;
        }
        subBg.color = new Color(0.11f, 0.07f, 0.19f, 0.92f);
        subBg.raycastTarget = false;
        var subOutline = subBannerObj.AddComponent<Outline>();
        subOutline.effectColor = new Color(1.0f, 0.82f, 0.26f, 0.95f);
        subOutline.effectDistance = new Vector2(2f, -2f);

        var subCg = subBannerObj.GetComponent<CanvasGroup>();
        subCg.alpha = 0f;
        subCg.interactable = false;
        subCg.blocksRaycasts = false;
        subCg.DOFade(1f, 0.26f).SetDelay(0.14f).SetEase(Ease.OutQuad).SetUpdate(true);

        var subTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        subTextObj.transform.SetParent(subBannerObj.transform, false);
        StretchFull(subTextObj.GetComponent<RectTransform>());
        var subTmp = subTextObj.GetComponent<TextMeshProUGUI>();
        if (koreanFont != null) subTmp.font = koreanFont;
        subTmp.text = "<b>엔딩 다시보기 잠금이 해제되었습니다!</b>";
        subTmp.fontSize = 32f;
        subTmp.alignment = TextAlignmentOptions.Center;
        subTmp.color = new Color(1.0f, 0.96f, 0.82f, 1f);
        subTmp.raycastTarget = false;

        // 6. 타이틀 패널 타격감 쉐이크
        if (titlePanel != null && titlePanel.TryGetComponent<RectTransform>(out var titleRect))
        {
            titleRect.DOKill();
            titleRect.DOPunchAnchorPos(new Vector2(14f, 10f), 0.42f, 20, 0.9f).SetUpdate(true);
        }

        _cheatEffectRoutine = StartCoroutine(EndingUnlockCheatRoutine(overlayCg));
    }

    private IEnumerator EndingUnlockCheatRoutine(CanvasGroup overlayCg)
    {
        yield return new WaitForSecondsRealtime(2.55f);

        if (overlayCg != null)
        {
            overlayCg.DOFade(0f, 0.45f).SetEase(Ease.InQuad).SetUpdate(true);
            yield return new WaitForSecondsRealtime(0.48f);
        }

        CleanupCheatEffectOverlay();
    }

    private void CleanupCheatEffectOverlay()
    {
        if (_cheatEffectRoutine != null)
        {
            StopCoroutine(_cheatEffectRoutine);
            _cheatEffectRoutine = null;
        }
        if (_cheatEffectOverlay != null)
        {
            _cheatEffectOverlay.transform.DOKill(true);
            foreach (var tr in _cheatEffectOverlay.GetComponentsInChildren<Transform>(true))
            {
                if (tr != null) tr.DOKill();
            }
            if (Application.isPlaying) Destroy(_cheatEffectOverlay);
            else DestroyImmediate(_cheatEffectOverlay);
            _cheatEffectOverlay = null;
        }
    }

    private void CreateCheatHeadlineText(Transform parent, string name, Vector2 offset, Color color)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>();
        StretchFull(rect);
        rect.anchoredPosition = offset;

        var tmp = obj.GetComponent<TextMeshProUGUI>();
        if (koreanFont != null) tmp.font = koreanFont;
        tmp.text = "치트 발동!!";
        tmp.fontSize = 180f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 8f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.color = color;
        tmp.raycastTarget = false;
    }

    private static void StretchFull(RectTransform rect)
    {
        if (rect == null) return;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void PlayIntroCutsceneIfFirstTime()
    {
        if (!HClearRecordBoard.HasNickName)
        {
            StartNewGameIntroAndNameFlow();
        }
    }

    public void OnGameStartButtonClicked()
    {
        ResetRankingCheatProgress();
        HSoundMng.PlayEffect(SoundClipNames.StartButton);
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

        // 인트로 컷신은 1스테이지 진입 시 재생하므로 로비 첫 진입/재시작 시에는 닉네임만 먼저 입력받습니다.
        HNicknameModal.Show(
            isRequired: true,
            onDone: () =>
            {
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
        if (bannerHeaderSprite == null) bannerHeaderSprite = HDungeonUITheme.HeaderSprite;
        if (btnMenuSprite == null) btnMenuSprite = HDungeonUITheme.RoundBtnSprite ?? HDungeonUITheme.ButtonSprite(HDungeonUITheme.ButtonStyle.Primary);
        if (btnBackSprite == null) btnBackSprite = HDungeonUITheme.RoundBtnSprite ?? HDungeonUITheme.RowBarSprite;
        if (btnClearedSprite == null) btnClearedSprite = HDungeonUITheme.RoundBtnSprite ?? HDungeonUITheme.RowBarSprite;
        if (btnActiveSprite == null) btnActiveSprite = HDungeonUITheme.RoundBtnSprite ?? HDungeonUITheme.HeaderSprite;
        if (btnLockedSprite == null) btnLockedSprite = HDungeonUITheme.RoundBtnSprite ?? HDungeonUITheme.PanelSprite;
        if (panelStoneSprite == null) panelStoneSprite = HDungeonUITheme.PanelSprite;
        if (sliderTrackSprite == null) sliderTrackSprite = HDungeonUITheme.TrackSprite;
        if (sliderFillSprite == null) sliderFillSprite = HDungeonUITheme.FillSprite;
        if (avatarGuideSprite == null) avatarGuideSprite = Resources.Load<Sprite>("UI/Character_Portrait_Guide");
        if (cardFrameSprite == null) cardFrameSprite = HDungeonUITheme.PanelSprite;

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

        // UIRoot 레이어별 프리팹 패널 바인딩
        //  - FixedField     : Panel_DungeonTitle (항상 떠 있는 타이틀 메뉴)
        //  - NormalField 0  : Panel_StageSelect / Panel_Ranking (타이틀 메뉴에서 여는 세부 UI)
        //  - NormalField 1  : Panel_SubStageSelect (스테이지 선택에서 여는 팝업 UI)
        // 구버전 씬 호환을 위해 지정 필드에 없으면 FrontField에서도 찾아 지정 필드로 옮깁니다.
        if (titlePanel == null) titlePanel = FindPanelInField("Panel_DungeonTitle", E_UIField.Fixed);
        if (stageSelectPanel == null) stageSelectPanel = FindPanelInField("Panel_StageSelect", E_UIField.Normal0);
        if (rankingPanel == null)
        {
            rankingPanel = FindPanelInField("Panel_Ranking", E_UIField.Normal0);
        }
        if (rankingPanel != null && _rankingPanelView == null)
        {
            _rankingPanelView = rankingPanel.GetComponent<HDungeonRankingPanel>();
        }
        if (subStageSelectPanel == null) subStageSelectPanel = FindPanelInField("Panel_SubStageSelect", E_UIField.Normal1);

        var oldStartBtn = GameObject.Find("GotoGameSceneBtn");
        if (oldStartBtn != null) oldStartBtn.SetActive(false);
        var oldExitBtn = GameObject.Find("ExitBtn");
        if (oldExitBtn != null) oldExitBtn.SetActive(false);

        // 1. 타이틀 화면 (기존 프리팹 패널이 없을 때만 생성)
        if (titlePanel == null)
            CreateTitlePanel();

        // 2. 3D 부유 섬 미니어처 캐러셀 스테이지 선택 화면 (기존 프리팹 패널이 없을 때만 생성)
        if (stageSelectPanel == null)
            CreateStageCarouselPanel();

        // 3. 랭킹 화면 (기존 프리팹 패널이 없을 때만 생성, 있으면 바인딩)
        if (rankingPanel == null || _rankingPanelView == null)
        {
            _rankingPanelView = HDungeonRankingPanel.Create(GetFieldOrContent(E_UIField.Normal0), koreanFont, headerFont, btnBackSprite, totalStages, OnRankingBackToTitleClicked);
            rankingPanel = _rankingPanelView.gameObject;
        }
        else
        {
            _rankingPanelView.InitializeFromPrefab(koreanFont, headerFont, totalStages, OnRankingBackToTitleClicked);
        }

        // 프리팹 패널들에 이벤트 바인딩 연결
        WirePrefabPanelEvents();
    }

    /// <summary>UIRoot 레이어 트랜스폼. 레이어가 없는 구버전 씬이면 기존 콘텐츠 부모(FrontField/SafeAreaPanel)를 반환합니다.</summary>
    private Transform GetFieldOrContent(E_UIField field)
    {
        var tr = UIMng.GetField(field);
        return tr != null ? tr : _safeAreaContentTransform;
    }

    /// <summary>
    /// 지정 레이어에서 패널(프리팹 인스턴스)을 찾고, 없으면 FrontField(구버전 배치 위치)에서 찾아 지정 레이어로 옮깁니다.
    /// </summary>
    private GameObject FindPanelInField(string panelName, E_UIField field)
    {
        var target = GetFieldOrContent(field);
        Transform found = null;
        if (target != null) found = target.Find(panelName);
        if (found == null)
        {
            var front = UIMng.GetField(E_UIField.Front);
            if (front != null) found = front.Find(panelName);
        }
        if (found == null && _safeAreaContentTransform != null) found = _safeAreaContentTransform.Find(panelName);

        if (found != null && target != null && found.parent != target)
            found.SetParent(target, false);
        return found != null ? found.gameObject : null;
    }

    /// <summary>
    /// SafeAreaPanel 하위에 프리팹으로 배치된 각 UI 패널들의 버튼 이벤트와 상태를 코드로 안전하게 연결합니다.
    /// </summary>
    private void WirePrefabPanelEvents()
    {
        // 1. 타이틀 패널 버튼 바인딩
        if (titlePanel != null)
        {
            var btnStart = titlePanel.transform.Find("TitleMenuButtons/Btn_던전 탐사 시작")?.GetComponent<Button>();
            if (btnStart != null)
            {
                btnStart.onClick.RemoveAllListeners();
                btnStart.onClick.AddListener(() => OnGameStartButtonClicked());
            }

            var btnSettings = titlePanel.transform.Find("TitleMenuButtons/Btn_설정")?.GetComponent<Button>();
            if (btnSettings != null)
            {
                btnSettings.onClick.RemoveAllListeners();
                btnSettings.onClick.AddListener(() => OnSettingsButtonClicked());
            }

            var btnQuit = titlePanel.transform.Find("TitleMenuButtons/Btn_게임 종료")?.GetComponent<Button>();
            if (btnQuit != null)
            {
                btnQuit.onClick.RemoveAllListeners();
                btnQuit.onClick.AddListener(() =>
                {
                    PlayButtonClickSound();
                    OnQuitButtonClicked();
                });
            }

            var btnRanking = titlePanel.transform.Find("TitleMenuButtons/Btn_랭킹")?.GetComponent<Button>();
            if (btnRanking != null)
            {
                btnRanking.onClick.RemoveAllListeners();
                btnRanking.onClick.AddListener(() => OnRankingButtonClicked());
            }

            var titleProfile = titlePanel.transform.Find("UserProfileBadge")?.GetComponent<Button>();
            if (titleProfile != null)
            {
                titleProfile.onClick.RemoveAllListeners();
                titleProfile.onClick.AddListener(() =>
                {
                    PlayButtonClickSound();
                    ShowNickNameResetConfirmPopup();
                });
            }

            var topSettings = titlePanel.transform.Find("Btn_TopSettings");
            if (topSettings != null) topSettings.gameObject.SetActive(false);

            var topRanking = titlePanel.transform.Find("Btn_TopRanking");
            if (topRanking != null) topRanking.gameObject.SetActive(false);
        }

        // 2. 스테이지 캐러셀 선택 패널 전체 필드 & 이벤트 바인딩
        if (stageSelectPanel != null)
        {
            EnsureStageSelectBackdropDim(stageSelectPanel.transform);
            var carousel = HDungeonStagePreviewCarousel.CreateOrGet();

            // A. DioramaRawImage & 스와이프 핸들러
            var rawObj = stageSelectPanel.transform.Find("DioramaRawImage");
            if (rawObj != null)
            {
                _dioramaRawImage = rawObj.GetComponent<RawImage>();
                if (_dioramaRawImage != null)
                {
                    if (_dioramaRawImage.GetComponent<HRenewFullScreenRect>() == null)
                        _dioramaRawImage.gameObject.AddComponent<HRenewFullScreenRect>();
                    if (carousel != null)
                    {
                        _dioramaRawImage.texture = carousel.GetRenderTexture();
                        _dioramaRawImage.color = Color.white;
                        _dioramaRawImage.raycastTarget = true;
                    }
                }

                var swipe = rawObj.GetComponent<HCarouselSwipeHandler>();
                if (swipe == null) swipe = rawObj.gameObject.AddComponent<HCarouselSwipeHandler>();
                if (carousel != null)
                {
                    swipe.Init(
                        onSwipeLeft: MoveNextChapter,
                        onSwipeRight: MovePrevChapter,
                        onClick: OnDioramaMapClicked
                    );
                }
            }

            // A-2. 중앙 잠김("개발중...") 오버레이 보장
            EnsureLockedMapOverlay(stageSelectPanel.transform);

            // B. 상단 네비게이션: 뒤로가기 & 프로필 뱃지
            var btnBack = stageSelectPanel.transform.Find("Btn_BackToTitle")?.GetComponent<Button>();
            if (btnBack != null)
            {
                btnBack.onClick.RemoveAllListeners();
                btnBack.onClick.AddListener(() =>
                {
                    PlayButtonClickSound();
                    ShowTitle();
                });
            }

            var stageProfile = stageSelectPanel.transform.Find("UserProfileBadge")?.GetComponent<Button>();
            if (stageProfile != null)
            {
                stageProfile.onClick.RemoveAllListeners();
                stageProfile.onClick.AddListener(() =>
                {
                    PlayButtonClickSound();
                    ShowNickNameResetConfirmPopup();
                });
            }

            // C. 상단 3대 테마(월드) 네비게이션 바 (WorldStep_1, WorldStep_2, WorldStep_3)
            for (int i = 0; i < 3; i++)
            {
                int slotIndex = i + 1;
                var nodeTr = stageSelectPanel.transform.Find($"WorldStepNavigationBar/WorldStep_{slotIndex}");
                if (nodeTr != null)
                {
                    _stepNodeBgs[i] = nodeTr.GetComponent<Image>();
                    _stepNodeOutlines[i] = nodeTr.GetComponent<Outline>();
                    _stepNodeLabels[i] = nodeTr.Find("Label")?.GetComponent<TextMeshProUGUI>();
                    _stepNodeSubLabels[i] = nodeTr.Find("SubStatus")?.GetComponent<TextMeshProUGUI>();

                    var nodeBtn = nodeTr.GetComponent<Button>();
                    if (nodeBtn != null)
                    {
                        nodeBtn.onClick.RemoveAllListeners();
                        nodeBtn.onClick.AddListener(() =>
                        {
                            if (carousel != null) carousel.SetIndex(slotIndex);
                        });
                    }
                }
            }

            // D. 좌/우 캐러셀 이동 화살표
            var prevTr = stageSelectPanel.transform.Find("Btn_PrevStage");
            if (prevTr != null)
            {
                _btnPrevStage = prevTr.GetComponent<Button>();
                _arrowLeftCg = prevTr.GetComponent<CanvasGroup>();
                if (_btnPrevStage != null)
                {
                    _btnPrevStage.onClick.RemoveAllListeners();
                    _btnPrevStage.onClick.AddListener(MovePrevChapter);
                }
            }

            var nextTr = stageSelectPanel.transform.Find("Btn_NextStage");
            if (nextTr != null)
            {
                _btnNextStage = nextTr.GetComponent<Button>();
                _arrowRightCg = nextTr.GetComponent<CanvasGroup>();
                if (_btnNextStage != null)
                {
                    _btnNextStage.onClick.RemoveAllListeners();
                    _btnNextStage.onClick.AddListener(MoveNextChapter);
                }
            }

            // E. 상단 맵 이름 헤더 통합 & 중복 탭/하단 카드·스크롤바 비활성 정리
            ConfigureStageSelectCleanLayout(stageSelectPanel.transform);

            // F. 하단 좌측 별 수집 정보 및 게이지 바
            var starPanel = stageSelectPanel.transform.Find("BottomLeftStarAndGuidePanel");
            if (starPanel != null)
            {
                _starRewardsText = starPanel.Find("TotalStarText")?.GetComponent<TextMeshProUGUI>();
                _starGaugeFillRect = starPanel.Find("StarGaugeTrack/StarGaugeFill")?.GetComponent<RectTransform>();
                _starGaugeNumberText = starPanel.Find("StarGaugeTrack/GaugeNumberText")?.GetComponent<TextMeshProUGUI>();
            }
            RefreshStarProgressUI();

            // G. 던전 입장 (PLAY) 버튼
            var playTr = stageSelectPanel.transform.Find("Btn_PLAY");
            if (playTr != null)
            {
                _btnPlay = playTr.GetComponent<Button>();
                _btnPlayImg = playTr.GetComponent<Image>();
                _btnPlayText = playTr.Find("Text_Main")?.GetComponent<TextMeshProUGUI>();
                _btnPlaySubText = playTr.Find("Text_Sub")?.GetComponent<TextMeshProUGUI>();

                var playDbtn = playTr.GetComponent<HDungeonUIButton>();
                if (_btnPlay != null)
                {
                    _btnPlay.onClick.RemoveAllListeners();
                    _btnPlay.onClick.AddListener(() =>
                    {
                        PlayButtonClickSound();
                        int currentIdx = carousel != null ? carousel.CurrentIndex : 1;
                        if (playDbtn != null) playDbtn.AnimateClick(() => OnPlayButtonClicked(currentIdx));
                        else OnPlayButtonClicked(currentIdx);
                    });
                }
            }

            // H. 토스트 컨테이너
            var toastTr = stageSelectPanel.transform.Find("ToastContainer");
            if (toastTr != null)
            {
                _toastRoot = toastTr.gameObject;
                _toastText = toastTr.Find("ToastText")?.GetComponent<TextMeshProUGUI>();
                _toastCg = toastTr.GetComponent<CanvasGroup>();
            }

            // I. 캐러셀 이벤트 등록 및 즉시 갱신
            if (carousel != null)
            {
                carousel.OnStageChanged -= OnCarouselStageChanged;
                carousel.OnStageChanged += OnCarouselStageChanged;
                RefreshCarouselUI(carousel.CurrentIndex);
            }
        }

        // 3. 서브 스테이지 패널 버튼 바인딩
        if (subStageSelectPanel != null)
        {
            var btnBackWorld = subStageSelectPanel.transform.Find("Btn_BackToWorldSelect")?.GetComponent<Button>();
            if (btnBackWorld != null)
            {
                btnBackWorld.onClick.RemoveAllListeners();
                btnBackWorld.onClick.AddListener(() => ShowStageSelect());
            }

            var subProfile = subStageSelectPanel.transform.Find("UserProfileBadge")?.GetComponent<Button>();
            if (subProfile != null)
            {
                subProfile.onClick.RemoveAllListeners();
                subProfile.onClick.AddListener(() =>
                {
                    PlayButtonClickSound();
                    ShowNickNameResetConfirmPopup();
                });
            }
        }
    }

    // =========================================================================
    // 1. 타이틀 화면 (Title Panel)
    // =========================================================================
    private void CreateTitlePanel()
    {
        titlePanel = new GameObject("Panel_DungeonTitle", typeof(RectTransform));
        titlePanel.transform.SetParent(GetFieldOrContent(E_UIField.Fixed), false);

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

        _titleTextRect = tTextRect;
        _titleTextTmp = tText;
        tTextRect.DOKill();
        tText.DOKill();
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
            dRect.anchoredPosition = new Vector2(0f, -64f);
            dRect.sizeDelta = new Vector2(480f, 54f);
            var dImg = divObj.GetComponent<Image>();
            dImg.sprite = bannerHeaderSprite;
            dImg.type = Image.Type.Sliced;
            dImg.pixelsPerUnitMultiplier = 1f;
            dImg.color = Color.white;
            dImg.raycastTarget = false;
        }

        var subTextObj = new GameObject("SubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        subTextObj.transform.SetParent(headerObj.transform, false);
        var subRect = subTextObj.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0.5f, 0.5f);
        subRect.anchorMax = new Vector2(0.5f, 0.5f);
        subRect.pivot = new Vector2(0.5f, 0.5f);
        subRect.anchoredPosition = new Vector2(0f, -62f);
        subRect.sizeDelta = new Vector2(460f, 44f);
        var subText = subTextObj.GetComponent<TextMeshProUGUI>();
        subText.raycastTarget = false;
        subText.text = "고대 룬의 심연 던전";
        subText.fontSize = 24f;
        subText.characterSpacing = 8f;
        subText.alignment = TextAlignmentOptions.Center;
        subText.color = new Color(1.0f, 0.96f, 0.84f, 1f);
        if (koreanFont != null) subText.font = koreanFont;

        var menuObj = new GameObject("TitleMenuButtons", typeof(RectTransform), typeof(VerticalLayoutGroup));
        menuObj.transform.SetParent(titlePanel.transform, false);
        var mRect = menuObj.GetComponent<RectTransform>();
        mRect.anchorMin = new Vector2(0.5f, 0.255f);
        mRect.anchorMax = new Vector2(0.5f, 0.255f);
        mRect.pivot = new Vector2(0.5f, 0.5f);
        mRect.sizeDelta = new Vector2(680f, 386f);

        var vLayout = menuObj.GetComponent<VerticalLayoutGroup>();
        vLayout.spacing = 14f;
        vLayout.childAlignment = TextAnchor.MiddleCenter;
        vLayout.childControlWidth = false;
        vLayout.childControlHeight = false;

        // 타이틀 메뉴 버튼 4종 크기/폰트 통일 (680 x 86, 폰트 36) — 게임 종료를 최하단에 배치
        CreateCleanMenuButton(menuObj.transform, "<b><size=36><color=#FFF4D0>던전 탐사 시작</color></size></b>", () => OnGameStartButtonClicked(), Color.white, 680f, 86f, 36f);
        CreateCleanMenuButton(menuObj.transform, "<b><size=36><color=#FFF4D0>설정</color></size></b>", () => OnSettingsButtonClicked(), Color.white, 680f, 86f, 36f);
        CreateCleanMenuButton(menuObj.transform, "<b><size=36><color=#FDE68A>랭킹</color></size></b>", () => OnRankingButtonClicked(), Color.white, 680f, 86f, 36f);
        CreateCleanMenuButton(menuObj.transform, "<b><size=36><color=#FFE4E4>게임 종료</color></size></b>", () => OnQuitButtonClicked(), new Color(1.0f, 0.86f, 0.86f, 1f), 680f, 86f, 36f);

        CreateTitleProfileBadge(titlePanel.transform);
        // CreateTitleProgressPanel removed from Title Screen per user feedback (progress only shown in Stage Select)
    }

    private void CreateTitleProfileBadge(Transform parent)
    {
        string currentNick = HClearRecordBoard.HasNickName ? HClearRecordBoard.NickName : "지휘관";

        // 모바일/안드로이드 터치에 최적화되도록 큼직하게 확대 (380 x 98)
        var badgeObj = new GameObject("UserProfileBadge", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        badgeObj.transform.SetParent(parent, false);
        var bRect = badgeObj.GetComponent<RectTransform>();
        bRect.anchorMin = new Vector2(0f, 1f);
        bRect.anchorMax = new Vector2(0f, 1f);
        bRect.pivot = new Vector2(0f, 1f);
        bRect.anchoredPosition = new Vector2(24f, -20f);
        bRect.sizeDelta = new Vector2(420f, 108f);

        var bImg = badgeObj.GetComponent<Image>();
        StyleHighContrastCard(badgeObj, bImg, new Color(0.08f, 0.06f, 0.05f, 0.95f), new Color(0.85f, 0.65f, 0.30f, 0.95f));

        var bBtn = badgeObj.GetComponent<Button>();
        bBtn.transition = Selectable.Transition.None;
        var bNav = bBtn.navigation;
        bNav.mode = Navigation.Mode.None;
        bBtn.navigation = bNav;

        var bdBtn = badgeObj.GetComponent<HDungeonUIButton>();
        if (bdBtn != null) bdBtn.SetNormalColor(bImg.color);
        bBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            bdBtn.AnimateClick(() => ShowNickNameResetConfirmPopup());
        });

        var pObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
        pObj.transform.SetParent(badgeObj.transform, false);
        var pRect = pObj.GetComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0f, 0.5f);
        pRect.anchorMax = new Vector2(0f, 0.5f);
        pRect.pivot = new Vector2(0f, 0.5f);
        pRect.anchoredPosition = new Vector2(16f, 0f);
        pRect.sizeDelta = new Vector2(86f, 86f);
        var pImg = pObj.GetComponent<Image>();
        if (avatarGuideSprite != null) pImg.sprite = avatarGuideSprite;
        pImg.preserveAspect = true;
        pImg.raycastTarget = false;

        var tObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(badgeObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0f, 0f);
        tRect.anchorMax = new Vector2(1f, 1f);
        tRect.offsetMin = new Vector2(116f, 8f);
        tRect.offsetMax = new Vector2(-16f, -8f);
        var tm = tObj.GetComponent<TextMeshProUGUI>();
        tm.text = BuildProfileBadgeText(currentNick);
        tm.lineSpacing = 4f;
        tm.alignment = TextAlignmentOptions.MidlineLeft;
        tm.raycastTarget = false;
        if (koreanFont != null) tm.font = koreanFont;
    }

    /// <summary>
    /// 플레이어 이름 클릭 시 "재설정 할까요?" 확인 팝업창을 띄우는 모달 UI.
    /// 확인 시 타이틀의 초기 닉네임 입력 화면으로 이동하며, 중복 체크 및 랭킹 자동 연동이 적용됩니다.
    /// </summary>
    private void ShowNickNameResetConfirmPopup()
    {
        ResetRankingCheatProgress();
        // MsgBoxField의 메시지 박스로 확인 (UIRoot에 MsgBox 프리팹이 없는 구버전 씬이면 아래 자체 모달로 대체)
        bool shown = UIMng.ShowConfirm(
            "지휘관 닉네임을 재설정 할까요?\n\n기존 클리어 기록과 랭킹은 새 이름으로 자동 이관됩니다.",
            () =>
            {
                if (titlePanel != null) titlePanel.SetActive(false);
                if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
                if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
                if (rankingPanel != null) rankingPanel.SetActive(false);
                HNicknameModal.Show(isRequired: false, onDone: () => ShowTitle());
            },
            confirmLabel: "재설정");
        if (shown) return;

        var existing = GameObject.Find("Modal_NickNameResetConfirm");
        if (existing != null)
        {
            if (Application.isPlaying) Destroy(existing);
            else DestroyImmediate(existing);
        }

        var canvasParent = _safeAreaContentTransform != null ? _safeAreaContentTransform : transform;
        var modalObj = new GameObject("Modal_NickNameResetConfirm", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        modalObj.transform.SetParent(canvasParent, false);
        var c = modalObj.GetComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = 9995;

        var mRect = modalObj.GetComponent<RectTransform>();
        mRect.anchorMin = Vector2.zero;
        mRect.anchorMax = Vector2.one;
        mRect.offsetMin = Vector2.zero;
        mRect.offsetMax = Vector2.zero;

        var dimObj = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dimObj.transform.SetParent(modalObj.transform, false);
        var dimRect = dimObj.GetComponent<RectTransform>();
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = Vector2.zero;
        dimRect.offsetMax = Vector2.zero;
        var dimImg = dimObj.GetComponent<Image>();
        dimImg.color = new Color(0f, 0f, 0f, 0.78f);
        if (dimObj.GetComponent<HRenewFullScreenRect>() == null)
            dimObj.AddComponent<HRenewFullScreenRect>();

        var winObj = new GameObject("Window", typeof(RectTransform), typeof(Image), typeof(Outline));
        winObj.transform.SetParent(modalObj.transform, false);
        var wRect = winObj.GetComponent<RectTransform>();
        wRect.anchorMin = new Vector2(0.5f, 0.5f);
        wRect.anchorMax = new Vector2(0.5f, 0.5f);
        wRect.pivot = new Vector2(0.5f, 0.5f);
        wRect.sizeDelta = new Vector2(620f, 360f);
        var wImg = winObj.GetComponent<Image>();
        wImg.color = new Color(0.10f, 0.08f, 0.07f, 0.98f);
        var wOut = winObj.GetComponent<Outline>();
        wOut.effectColor = new Color(0.95f, 0.74f, 0.28f, 1f);
        wOut.effectDistance = new Vector2(2f, -2f);

        var tObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(winObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0f, 1f);
        tRect.anchorMax = new Vector2(1f, 1f);
        tRect.pivot = new Vector2(0.5f, 1f);
        tRect.anchoredPosition = new Vector2(0f, -24f);
        tRect.sizeDelta = new Vector2(560f, 44f);
        var tTmp = tObj.GetComponent<TextMeshProUGUI>();
        tTmp.text = "<b><color=#FDE68A>지휘관 닉네임 설정</color></b>";
        tTmp.fontSize = 28f;
        tTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) tTmp.font = koreanFont;

        var msgObj = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
        msgObj.transform.SetParent(winObj.transform, false);
        var msgRect = msgObj.GetComponent<RectTransform>();
        msgRect.anchorMin = new Vector2(0.5f, 0.5f);
        msgRect.anchorMax = new Vector2(0.5f, 0.5f);
        msgRect.pivot = new Vector2(0.5f, 0.5f);
        msgRect.anchoredPosition = new Vector2(0f, 16f);
        msgRect.sizeDelta = new Vector2(540f, 120f);
        var msgTmp = msgObj.GetComponent<TextMeshProUGUI>();
        msgTmp.text = "<b><size=28><color=#FFF4D0>재설정 할까요?</color></size></b>\n\n<size=18><color=#D1C7B7>기존 클리어 타이머 및 랭킹 데이터는\n새로 변경하는 이름으로 즉시 자동 동기화됩니다.</color></size>";
        msgTmp.fontSize = 22f;
        msgTmp.lineSpacing = 6f;
        msgTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) msgTmp.font = koreanFont;

        // 취소 버튼
        var cancelBtnObj = new GameObject("Btn_Cancel", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        cancelBtnObj.transform.SetParent(winObj.transform, false);
        var cbRect = cancelBtnObj.GetComponent<RectTransform>();
        cbRect.anchorMin = new Vector2(0.5f, 0f);
        cbRect.anchorMax = new Vector2(0.5f, 0f);
        cbRect.pivot = new Vector2(1f, 0f);
        cbRect.anchoredPosition = new Vector2(-16f, 26f);
        cbRect.sizeDelta = new Vector2(210f, 64f);
        var cbImg = cancelBtnObj.GetComponent<Image>();
        cbImg.color = new Color(0.20f, 0.16f, 0.13f, 0.98f);
        var cbOut = cancelBtnObj.AddComponent<Outline>();
        cbOut.effectColor = new Color(0.60f, 0.48f, 0.32f, 0.9f);
        var cbBtn = cancelBtnObj.GetComponent<Button>();
        cbBtn.transition = Selectable.Transition.None;
        var cbNav = cbBtn.navigation;
        cbNav.mode = Navigation.Mode.None;
        cbBtn.navigation = cbNav;
        var cbdBtn = cancelBtnObj.GetComponent<HDungeonUIButton>();
        cbdBtn.SetNormalColor(cbImg.color);
        cbBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            cbdBtn.AnimateClick(() => Destroy(modalObj));
        });
        var cbtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        cbtObj.transform.SetParent(cancelBtnObj.transform, false);
        var cbtRect = cbtObj.GetComponent<RectTransform>();
        cbtRect.anchorMin = Vector2.zero;
        cbtRect.anchorMax = Vector2.one;
        cbtRect.offsetMin = Vector2.zero;
        cbtRect.offsetMax = Vector2.zero;
        var cbtTmp = cbtObj.GetComponent<TextMeshProUGUI>();
        cbtTmp.text = "<b><color=#E0D6C8>취소</color></b>";
        cbtTmp.fontSize = 24f;
        cbtTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) cbtTmp.font = koreanFont;

        // 재설정(확인) 버튼
        var okBtnObj = new GameObject("Btn_Confirm", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        okBtnObj.transform.SetParent(winObj.transform, false);
        var obRect = okBtnObj.GetComponent<RectTransform>();
        obRect.anchorMin = new Vector2(0.5f, 0f);
        obRect.anchorMax = new Vector2(0.5f, 0f);
        obRect.pivot = new Vector2(0f, 0f);
        obRect.anchoredPosition = new Vector2(16f, 26f);
        obRect.sizeDelta = new Vector2(240f, 64f);
        var obImg = okBtnObj.GetComponent<Image>();
        obImg.color = new Color(0.58f, 0.38f, 0.10f, 1f);
        var obOut = okBtnObj.AddComponent<Outline>();
        obOut.effectColor = new Color(1.0f, 0.85f, 0.32f, 1f);
        var obBtn = okBtnObj.GetComponent<Button>();
        obBtn.transition = Selectable.Transition.None;
        var obNav = obBtn.navigation;
        obNav.mode = Navigation.Mode.None;
        obBtn.navigation = obNav;
        var obdBtn = okBtnObj.GetComponent<HDungeonUIButton>();
        obdBtn.SetNormalColor(obImg.color);
        obBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            obdBtn.AnimateClick(() =>
            {
                if (modalObj != null)
                {
                    if (Application.isPlaying) Destroy(modalObj);
                    else DestroyImmediate(modalObj);
                }
                // 화면 겹침 방지: 기존 타이틀/스테이지 창을 완전히 비활성화한 뒤 단독 이름 입력 화면으로 전환
                if (titlePanel != null) titlePanel.SetActive(false);
                if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
                if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
                if (rankingPanel != null) rankingPanel.SetActive(false);

                HNicknameModal.Show(isRequired: false, onDone: () =>
                {
                    ShowTitle();
                });
            });
        });
        var obtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        obtObj.transform.SetParent(okBtnObj.transform, false);
        var obtRect = obtObj.GetComponent<RectTransform>();
        obtRect.anchorMin = Vector2.zero;
        obtRect.anchorMax = Vector2.one;
        obtRect.offsetMin = Vector2.zero;
        obtRect.offsetMax = Vector2.zero;
        var obtTmp = obtObj.GetComponent<TextMeshProUGUI>();
        obtTmp.text = "<b><color=#FFF4D0>재설정(확인)</color></b>";
        obtTmp.fontSize = 24f;
        obtTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) obtTmp.font = koreanFont;
    }

    /// <summary>
    /// 요구사항 2: 타이틀 화면에 1~5층 개별 진행도를 독립적으로 분리하여 표시하는 패널
    /// </summary>
    private void CreateTitleProgressPanel(Transform parent)
    {
        var panelObj = new GameObject("TitleProgressSection", typeof(RectTransform), typeof(Image), typeof(Outline));
        panelObj.transform.SetParent(parent, false);
        var pRect = panelObj.GetComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0.5f, 0.08f);
        pRect.anchorMax = new Vector2(0.5f, 0.08f);
        pRect.pivot = new Vector2(0.5f, 0.5f);
        pRect.sizeDelta = new Vector2(1320f, 108f);

        var pImg = panelObj.GetComponent<Image>();
        pImg.color = new Color(0.08f, 0.06f, 0.05f, 0.96f);
        var pOut = panelObj.GetComponent<Outline>();
        pOut.effectColor = new Color(0.85f, 0.65f, 0.30f, 0.95f);
        pOut.effectDistance = new Vector2(2f, -2f);

        var hObj = new GameObject("Header", typeof(RectTransform), typeof(TextMeshProUGUI));
        hObj.transform.SetParent(panelObj.transform, false);
        var hRect = hObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0f, 1f);
        hRect.anchorMax = new Vector2(1f, 1f);
        hRect.pivot = new Vector2(0.5f, 1f);
        hRect.anchoredPosition = new Vector2(0f, -8f);
        hRect.sizeDelta = new Vector2(1280f, 26f);
        int titleChapter = HChapterContext.GetSelectedChapter();
        string chapterTitle = HChapterContext.GetChapterTitle(titleChapter);
        var hTmp = hObj.GetComponent<TextMeshProUGUI>();
        hTmp.text = $"<b><color=#FDE68A>{chapterTitle} 층별 진행도</color></b> <size=16><color=#C8B89E>(각 스테이지별 독립 클리어 현황 & 타이머 기록)</color></size>";
        hTmp.fontSize = 18f;
        hTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) hTmp.font = koreanFont;

        int unlockedStage = HChapterContext.GetUnlockedStage(titleChapter);
        float chipWidth = 244f;
        float chipSpacing = 16f;
        float startX = -((chipWidth * 5f + chipSpacing * 4f) * 0.5f) + chipWidth * 0.5f;

        for (int i = 1; i <= 5; i++)
        {
            var chipObj = new GameObject($"StageChip_{i}", typeof(RectTransform), typeof(Image), typeof(Outline));
            chipObj.transform.SetParent(panelObj.transform, false);
            var cRect = chipObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0.5f, 0f);
            cRect.anchorMax = new Vector2(0.5f, 0f);
            cRect.pivot = new Vector2(0.5f, 0f);
            cRect.anchoredPosition = new Vector2(startX + (i - 1) * (chipWidth + chipSpacing), 12f);
            cRect.sizeDelta = new Vector2(chipWidth, 58f);

            var cImg = chipObj.GetComponent<Image>();
            var cOut = chipObj.GetComponent<Outline>();

            var rec = HStageRecordStore.Get(HChapterContext.ToStorageStageNumber(titleChapter, i));
            bool isCleared = i < unlockedStage || (rec != null && rec.bestTime > 0f);
            bool isUnlocked = i <= unlockedStage;

            if (isCleared)
            {
                cImg.color = new Color(0.12f, 0.28f, 0.16f, 0.98f);
                cOut.effectColor = new Color(0.35f, 0.85f, 0.45f, 0.95f);
            }
            else if (isUnlocked)
            {
                cImg.color = new Color(0.36f, 0.24f, 0.08f, 0.98f);
                cOut.effectColor = new Color(1.0f, 0.80f, 0.30f, 0.95f);
            }
            else
            {
                cImg.color = new Color(0.12f, 0.10f, 0.09f, 0.95f);
                cOut.effectColor = new Color(0.35f, 0.30f, 0.25f, 0.8f);
            }
            cOut.effectDistance = new Vector2(1.5f, -1.5f);

            var tObj2 = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tObj2.transform.SetParent(chipObj.transform, false);
            var tRect2 = tObj2.GetComponent<RectTransform>();
            tRect2.anchorMin = Vector2.zero;
            tRect2.anchorMax = Vector2.one;
            tRect2.offsetMin = new Vector2(6f, 2f);
            tRect2.offsetMax = new Vector2(-6f, -2f);
            var tTmp2 = tObj2.GetComponent<TextMeshProUGUI>();

            if (isCleared)
            {
                string timeStr = FormatTime(rec != null ? rec.bestTime : 0f);
                string stars = HStageRecordStore.ToRichText(rec != null ? rec.starMask : 0);
                tTmp2.text = $"<b><color=#86EFAC>{i}층 클리어</color> <size=13>{stars}</size></b>\n<b><size=17><color=#FDE68A>{timeStr}</color></size></b>";
            }
            else if (isUnlocked)
            {
                tTmp2.text = $"<b><color=#FDE047>{i}층 도전 가능</color></b>\n<size=14><color=#D1C7B7>미클리어 (--:--)</color></size>";
            }
            else
            {
                tTmp2.text = $"<b><color=#888078>{i}층 잠김</color></b>\n<size=13><color=#666058>{i - 1}층 클리어 필요</color></size>";
            }

            tTmp2.fontSize = 15f;
            tTmp2.alignment = TextAlignmentOptions.Center;
            tTmp2.lineSpacing = 2f;
            if (koreanFont != null) tTmp2.font = koreanFont;
        }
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
            if (!cleanName.Contains("던전 탐사 시작") && cleanName != "설정" && cleanName != "랭킹")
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
        stageSelectPanel.transform.SetParent(GetFieldOrContent(E_UIField.Normal0), false);

        var rect = stageSelectPanel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // 1) 3D 부유 섬 디오라마 캐러셀 생성
        var carousel = HDungeonStagePreviewCarousel.CreateOrGet();
        if (carousel != null) carousel.OnStageChanged = null;

        // 2) 3D 프리뷰 렌더 텍스처 RawImage
        var rawObj = new GameObject("DioramaRawImage", typeof(RectTransform), typeof(RawImage), typeof(HCarouselSwipeHandler), typeof(HRenewFullScreenRect));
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
            onSwipeLeft: MoveNextChapter,
            onSwipeRight: MovePrevChapter,
            onClick: OnDioramaMapClicked
        );

        // 2-2) 중앙 잠김("개발중...") 오버레이
        EnsureLockedMapOverlay(stageSelectPanel.transform);

        // 3) 상단 네비게이션 바 (좌: 프로필 카드 / 중: STAGE SELECT & 층별 탭 바 / 우: 랭킹·설정·타이틀)
        CreateTopNavigation(stageSelectPanel.transform, carousel);

        // 4) 좌/우 대형 고가시성 캐러셀 이동 버튼 (3D 섬 외곽 여백 X = ±675에 배치하여 겹침 완벽 방지)
        CreateCarouselArrows(stageSelectPanel.transform, carousel);

        // 5) 하단 3분할 고가시성 스테이지 브리핑 & 액션 바 (좌: 별 수집 & 가이드 / 중: 스테이지 브리핑 카드 / 우: 던전 입장)
        CreateBottomStageCommandBar(stageSelectPanel.transform, carousel);

        // 6) 토스트 메시지 컨테이너
        CreateToastContainer(stageSelectPanel.transform);

        // 6-2) 3D 던전 배경 위 미니어처 시인성을 높이는 다크 던전 비네트
        EnsureStageSelectBackdropDim(stageSelectPanel.transform);

        // 6-3) 상단 맵 이름 헤더 통합 & 중복 탭/하단 카드·스크롤바 비활성 정리
        ConfigureStageSelectCleanLayout(stageSelectPanel.transform);

        // 7) 캐러셀 이벤트 바인딩 및 즉시 갱신
        carousel.OnStageChanged -= OnCarouselStageChanged;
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
        // A. 좌측 상단: 지휘관 프로필 카드 (터치 시 재설정 확인 팝업 호출)
        CreateTitleProfileBadge(parent);

        // B. 중앙 상단: 테마(월드) 선택 타이틀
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
        stTitle.text = "챕터 선택";
        stTitle.fontSize = 46f;
        stTitle.fontStyle = FontStyles.Bold;
        stTitle.characterSpacing = 8f;
        stTitle.alignment = TextAlignmentOptions.Center;
        stTitle.color = new Color(1.0f, 0.95f, 0.78f);
        stTitle.raycastTarget = false;
        if (koreanFont != null) stTitle.font = koreanFont;

        var stShadow = stTitleObj.GetComponent<Shadow>();
        stShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
        stShadow.effectDistance = new Vector2(0f, -3f);

        // C. 상단 3대 테마(월드) 내비게이션 탭 바 (1: 던전, 2: 자연, 3: 바다)
        var stepBarObj = new GameObject("WorldStepNavigationBar", typeof(RectTransform), typeof(Image), typeof(Outline));
        stepBarObj.transform.SetParent(parent, false);
        var sbRect = stepBarObj.GetComponent<RectTransform>();
        sbRect.anchorMin = new Vector2(0.5f, 1f);
        sbRect.anchorMax = new Vector2(0.5f, 1f);
        sbRect.pivot = new Vector2(0.5f, 1f);
        sbRect.anchoredPosition = new Vector2(0f, -92f);
        sbRect.sizeDelta = new Vector2(1060f, 76f);

        var sbBg = stepBarObj.GetComponent<Image>();
        sbBg.color = new Color(0.06f, 0.05f, 0.04f, 0.94f);
        sbBg.raycastTarget = false;

        var sbOut = stepBarObj.GetComponent<Outline>();
        sbOut.effectColor = new Color(0.65f, 0.48f, 0.22f, 0.85f);
        sbOut.effectDistance = new Vector2(1.5f, -1.5f);

        string[] worldNames = { "1. 던전 : 마왕의 성탑", "2. 자연 : 신비의 고대숲", "3. 바다 : 심연의 침묵해" };
        float nodeWidth = 328f;
        float nodeSpacing = 18f;
        float totalW = 3 * nodeWidth + 2 * nodeSpacing;
        float startX = -totalW * 0.5f + nodeWidth * 0.5f;

        for (int i = 0; i < 3; i++)
        {
            int slotIndex = i + 1;
            var nodeObj = new GameObject($"WorldStep_{slotIndex}", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(HDungeonUIButton));
            nodeObj.transform.SetParent(stepBarObj.transform, false);
            var nRect = nodeObj.GetComponent<RectTransform>();
            nRect.anchorMin = new Vector2(0.5f, 0.5f);
            nRect.anchorMax = new Vector2(0.5f, 0.5f);
            nRect.pivot = new Vector2(0.5f, 0.5f);
            nRect.anchoredPosition = new Vector2(startX + i * (nodeWidth + nodeSpacing), 0f);
            nRect.sizeDelta = new Vector2(nodeWidth, 64f);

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
            lTmp.text = $"<b>{worldNames[i]}</b>";
            lTmp.fontSize = 22f;
            lTmp.alignment = TextAlignmentOptions.Center;
            lTmp.raycastTarget = false;
            if (koreanFont != null) lTmp.font = koreanFont;
            _stepNodeLabels[i] = lTmp;

            var subObj = new GameObject("SubStatus", typeof(RectTransform), typeof(TextMeshProUGUI));
            subObj.transform.SetParent(nodeObj.transform, false);
            var sRect = subObj.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0f, 0.06f);
            sRect.anchorMax = new Vector2(1f, 0.42f);
            sRect.offsetMin = Vector2.zero;
            sRect.offsetMax = Vector2.zero;
            var sTmp = subObj.GetComponent<TextMeshProUGUI>();
            sTmp.fontSize = 17f;
            sTmp.alignment = TextAlignmentOptions.Center;
            sTmp.raycastTarget = false;
            if (koreanFont != null) sTmp.font = koreanFont;
            _stepNodeSubLabels[i] = sTmp;
        }

        // D. 우측 상단 타이틀 복귀 버튼
        var backTitleObj = new GameObject("Btn_BackToTitle", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        backTitleObj.transform.SetParent(parent, false);
        var btRect = backTitleObj.GetComponent<RectTransform>();
        btRect.anchorMin = new Vector2(1f, 1f);
        btRect.anchorMax = new Vector2(1f, 1f);
        btRect.pivot = new Vector2(1f, 1f);
        btRect.anchoredPosition = new Vector2(-24f, -20f);
        btRect.sizeDelta = new Vector2(220f, 88f);

        var btImg = backTitleObj.GetComponent<Image>();
        StyleHighContrastButton(backTitleObj, btImg, new Color(0.14f, 0.11f, 0.08f, 0.96f), new Color(0.85f, 0.65f, 0.30f, 0.95f));

        var btdBtn = backTitleObj.GetComponent<HDungeonUIButton>();
        var btBtn = backTitleObj.GetComponent<Button>();
        btBtn.transition = Selectable.Transition.None;
        var btNav = btBtn.navigation;
        btNav.mode = Navigation.Mode.None;
        btBtn.navigation = btNav;
        if (btdBtn != null) btdBtn.SetNormalColor(btImg.color);
        btBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            btdBtn.AnimateClick(() => ShowTitle());
        });

        var btTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        btTextObj.transform.SetParent(backTitleObj.transform, false);
        var bttRect = btTextObj.GetComponent<RectTransform>();
        bttRect.anchorMin = Vector2.zero;
        bttRect.anchorMax = Vector2.one;
        bttRect.offsetMin = Vector2.zero;
        bttRect.offsetMax = Vector2.zero;
        var bttTmp = btTextObj.GetComponent<TextMeshProUGUI>();
        bttTmp.text = "<b><color=#FFF4D0>메인 화면</color></b>";
        bttTmp.fontSize = 30f;
        bttTmp.alignment = TextAlignmentOptions.Center;
        bttTmp.raycastTarget = false;
        if (koreanFont != null) bttTmp.font = koreanFont;
    }

    private void CreateCarouselArrows(Transform parent, HDungeonStagePreviewCarousel carousel)
    {
        // 3D 부유 섬과 절대 겹치지 않도록 좌/우 외곽 여백(X = ±680)에 큼직하고 선명하게 배치
        _btnPrevStage = CreateSingleArrowButton(parent, "Btn_PrevStage", new Vector2(-680f, 18f), "◀", "이전 층", MovePrevChapter, out _arrowLeftCg);
        _btnNextStage = CreateSingleArrowButton(parent, "Btn_NextStage", new Vector2(680f, 18f), "▶", "다음 층", MoveNextChapter, out _arrowRightCg);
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
        rect.sizeDelta = new Vector2(130f, 150f);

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
        tmp.fontSize = 58f;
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
        sTmp.fontSize = 21f;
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
        // 1. 좌측 하단: 원정 달성도 카드 (남은 별 개수 + 게이지 바만 표시)
        // ─────────────────────────────────────────────────────────────────────
        var leftCardObj = new GameObject("BottomLeftStarAndGuidePanel", typeof(RectTransform), typeof(Image));
        leftCardObj.transform.SetParent(parent, false);
        var lcRect = leftCardObj.GetComponent<RectTransform>();
        lcRect.anchorMin = new Vector2(0f, 0f);
        lcRect.anchorMax = new Vector2(0f, 0f);
        lcRect.pivot = new Vector2(0f, 0f);
        lcRect.anchoredPosition = new Vector2(24f, 24f);
        lcRect.sizeDelta = new Vector2(420f, 172f);

        var lcImg = leftCardObj.GetComponent<Image>();
        var panelStoneSprite = HDungeonUITheme.PanelSprite;
        if (panelStoneSprite != null)
        {
            lcImg.sprite = panelStoneSprite;
            lcImg.type = Image.Type.Sliced;
            lcImg.pixelsPerUnitMultiplier = 1.1f;
            lcImg.color = Color.white;
        }
        else
        {
            StyleHighContrastCard(leftCardObj, lcImg, new Color(0.08f, 0.06f, 0.05f, 0.96f), new Color(0.85f, 0.65f, 0.30f, 0.95f));
        }

        // 헤더 텍스트: "원정 달성도"
        var starHeaderObj = new GameObject("StarHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
        starHeaderObj.transform.SetParent(leftCardObj.transform, false);
        var shRect = starHeaderObj.GetComponent<RectTransform>();
        shRect.anchorMin = new Vector2(0f, 1f);
        shRect.anchorMax = new Vector2(1f, 1f);
        shRect.pivot = new Vector2(0.5f, 1f);
        shRect.anchoredPosition = new Vector2(0f, -14f);
        shRect.sizeDelta = new Vector2(-36f, 28f);
        var shTmp = starHeaderObj.GetComponent<TextMeshProUGUI>();
        shTmp.text = "<b><size=26><color=#FDE68A>던전 원정 달성도</color></size></b>";
        shTmp.alignment = TextAlignmentOptions.MidlineLeft;
        shTmp.raycastTarget = false;
        if (koreanFont != null) shTmp.font = koreanFont;

        int totalStars = HStageRecordStore.GetTotalStars();
        int maxStars = 15;
        int remainingStars = Mathf.Max(0, maxStars - totalStars);

        // 남은 별 표시 텍스트: "남은 별 : X개 (수집 Y / 15)"
        var totalStarObj = new GameObject("TotalStarText", typeof(RectTransform), typeof(TextMeshProUGUI));
        totalStarObj.transform.SetParent(leftCardObj.transform, false);
        var tsRect = totalStarObj.GetComponent<RectTransform>();
        tsRect.anchorMin = new Vector2(0f, 1f);
        tsRect.anchorMax = new Vector2(1f, 1f);
        tsRect.pivot = new Vector2(0.5f, 1f);
        tsRect.anchoredPosition = new Vector2(0f, -48f);
        tsRect.sizeDelta = new Vector2(-36f, 28f);
        _starRewardsText = totalStarObj.GetComponent<TextMeshProUGUI>();
        _starRewardsText.text = $"<b><size=24><color=#FFF4D0>남은 별 : <color=#FFB35C>{remainingStars}개</color></size></b>";
        _starRewardsText.alignment = TextAlignmentOptions.MidlineLeft;
        if (koreanFont != null) _starRewardsText.font = koreanFont;

        // 게이지 바 트랙 (Figma slider_dungeon_track 배경)
        var trackObj = new GameObject("StarGaugeTrack", typeof(RectTransform), typeof(Image));
        trackObj.transform.SetParent(leftCardObj.transform, false);
        var trRect = trackObj.GetComponent<RectTransform>();
        trRect.anchorMin = new Vector2(0.5f, 0f);
        trRect.anchorMax = new Vector2(0.5f, 0f);
        trRect.pivot = new Vector2(0.5f, 0f);
        trRect.anchoredPosition = new Vector2(0f, 22f);
        trRect.sizeDelta = new Vector2(360f, 28f);
        var trImg = trackObj.GetComponent<Image>();
        var trackSprite = HDungeonUITheme.TrackSprite;
        if (trackSprite != null)
        {
            trImg.sprite = trackSprite;
            trImg.type = Image.Type.Sliced;
            trImg.color = Color.white;
        }
        else
        {
            trImg.color = new Color(0.12f, 0.09f, 0.07f, 1f);
        }

        // 게이지 바 채움 (Figma slider_dungeon_fill)
        var fillObj = new GameObject("StarGaugeFill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(trackObj.transform, false);
        _starGaugeFillRect = fillObj.GetComponent<RectTransform>();
        _starGaugeFillRect.anchorMin = new Vector2(0f, 0f);
        _starGaugeFillRect.anchorMax = new Vector2(0f, 1f);
        _starGaugeFillRect.pivot = new Vector2(0f, 0.5f);
        _starGaugeFillRect.offsetMin = new Vector2(3f, 3f);
        _starGaugeFillRect.offsetMax = new Vector2(3f, -3f);
        float fillRatio = Mathf.Clamp01((float)totalStars / maxStars);
        _starGaugeFillRect.sizeDelta = new Vector2((360f - 6f) * fillRatio, 0f);
        var fillImg = fillObj.GetComponent<Image>();
        var fillSprite = HDungeonUITheme.FillSprite;
        if (fillSprite != null)
        {
            fillImg.sprite = fillSprite;
            fillImg.type = Image.Type.Sliced;
            fillImg.color = Color.white;
        }
        else
        {
            fillImg.color = new Color(0.95f, 0.65f, 0.20f, 1f);
        }

        // 게이지 바 중앙에 1/2 형식의 숫자만 표시
        var gaugeNumObj = new GameObject("GaugeNumberText", typeof(RectTransform), typeof(TextMeshProUGUI));
        gaugeNumObj.transform.SetParent(trackObj.transform, false);
        var gnRect = gaugeNumObj.GetComponent<RectTransform>();
        gnRect.anchorMin = Vector2.zero;
        gnRect.anchorMax = Vector2.one;
        gnRect.offsetMin = Vector2.zero;
        gnRect.offsetMax = Vector2.zero;
        _starGaugeNumberText = gaugeNumObj.GetComponent<TextMeshProUGUI>();
        _starGaugeNumberText.text = $"<b>{totalStars} / {maxStars}</b>";
        _starGaugeNumberText.fontSize = 20f;
        _starGaugeNumberText.alignment = TextAlignmentOptions.Center;
        _starGaugeNumberText.color = new Color(1.0f, 0.98f, 0.92f, 1f);
        _starGaugeNumberText.raycastTarget = false;
        if (koreanFont != null) _starGaugeNumberText.font = koreanFont;
        var numOutline = gaugeNumObj.AddComponent<Outline>();
        numOutline.effectColor = new Color(0.04f, 0.03f, 0.02f, 0.90f);
        numOutline.effectDistance = new Vector2(1.2f, -1.2f);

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
        ccRect.sizeDelta = new Vector2(880f, 172f);

        var ccImg = centerCardObj.GetComponent<Image>();
        StyleHighContrastCard(centerCardObj, ccImg, new Color(0.07f, 0.06f, 0.05f, 0.97f), new Color(0.95f, 0.74f, 0.28f, 0.98f));

        // [상단 행] 상태 배지 필 (중앙 상단)
        var statusPillObj = new GameObject("StatusBadgePill", typeof(RectTransform), typeof(Image), typeof(Outline));
        statusPillObj.transform.SetParent(centerCardObj.transform, false);
        var spRect = statusPillObj.GetComponent<RectTransform>();
        spRect.anchorMin = new Vector2(0.5f, 1f);
        spRect.anchorMax = new Vector2(0.5f, 1f);
        spRect.pivot = new Vector2(0.5f, 1f);
        spRect.anchoredPosition = new Vector2(0f, -18f);
        spRect.sizeDelta = new Vector2(140f, 38f);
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

        // 중앙 맵 이름만 크게 단독 표시 (하단 맵 설명 및 자잘한 글 완전 배제)
        var titleObj = new GameObject("Text_StageTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(centerCardObj.transform, false);
        var ttRect = titleObj.GetComponent<RectTransform>();
        ttRect.anchorMin = new Vector2(0f, 0f);
        ttRect.anchorMax = new Vector2(1f, 1f);
        ttRect.pivot = new Vector2(0.5f, 0.5f);
        ttRect.offsetMin = new Vector2(24f, 14f);
        ttRect.offsetMax = new Vector2(-24f, -54f);
        _stageTitleText = titleObj.GetComponent<TextMeshProUGUI>();
        _stageTitleText.text = "<b><size=52><color=#FFF4D0>마왕의 성탑</color></size></b>";
        _stageTitleText.fontSize = 52f;
        _stageTitleText.alignment = TextAlignmentOptions.Center;
        _stageTitleText.color = new Color(1.0f, 0.96f, 0.82f);
        _stageTitleText.fontStyle = FontStyles.Bold;
        _stageTitleText.enableWordWrapping = false;
        _stageTitleText.raycastTarget = false;
        if (koreanFont != null) _stageTitleText.font = koreanFont;

        _stageDescText = null;
        _stageRecordText = null;

        // ─────────────────────────────────────────────────────────────────────
        // 3. 우측 하단: 대형 고딕 던전 입장 버튼 (330 x 160)
        // ─────────────────────────────────────────────────────────────────────
        var playBtnObj = new GameObject("Btn_PLAY", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        playBtnObj.transform.SetParent(parent, false);
        var pbRect = playBtnObj.GetComponent<RectTransform>();
        pbRect.anchorMin = new Vector2(1f, 0f);
        pbRect.anchorMax = new Vector2(1f, 0f);
        pbRect.pivot = new Vector2(1f, 0f);
        pbRect.anchoredPosition = new Vector2(-24f, 24f);
        pbRect.sizeDelta = new Vector2(360f, 172f);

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
        _btnPlayText.fontSize = 48f;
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
        _btnPlaySubText.fontSize = 22f;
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

    public void ShowToast(string message, float holdSeconds = 0.7f)
    {
        if (_toastRoot == null || _toastCg == null || _toastText == null) return;

        // 토스트는 단순 팝업 → FrontField (세부/팝업 UI 위에 보이도록, 폴백 시 공유 SafeArea 루트)
        var front = UIMng.GetField(E_UIField.Front);
        Transform toastHost = front != null ? front : _safeAreaContentTransform;
        if (toastHost != null && _toastRoot.transform.parent != toastHost)
            _toastRoot.transform.SetParent(toastHost, false);
        _toastRoot.transform.SetAsLastSibling();
        _toastText.text = message;

        _toastRoot.transform.DOKill();
        _toastCg.DOKill();

        _toastRoot.transform.localScale = Vector3.one * 0.88f;
        _toastCg.alpha = 0f;

        float delay = Mathf.Max(0.15f, holdSeconds);
        _toastRoot.transform.DOScale(1.0f, 0.16f).SetEase(Ease.OutBack);
        _toastCg.DOFade(1.0f, 0.16f).OnComplete(() =>
        {
            _toastCg.DOFade(0f, 0.24f).SetDelay(delay);
        });
    }

    private void OnPlayButtonClicked(int currentIndex)
    {
        if (currentIndex == 1 || currentIndex == 2)
        {
            _selectedChapter = currentIndex;
            HChapterContext.SetSelectedChapter(_selectedChapter);
            ShowSubStageSelect();
        }
        else
        {
            ShowToast("아직 개발중입니다 기다려주세요!");
        }
    }

    private void OnCarouselStageChanged(int currentIndex)
    {
        RefreshCarouselUI(currentIndex);
    }

    private void RefreshCarouselUI(int currentIndex)
    {
        totalStages = 5;
        if (currentIndex == 1 || currentIndex == 2)
        {
            _selectedChapter = currentIndex;
        }

        // 1. 좌/우 화살표 활성/불투명도 갱신 (1: 던전, 2: 자연, 3: 바다)
        if (_arrowLeftCg != null)
        {
            _arrowLeftCg.alpha = 1.0f;
            _arrowLeftCg.interactable = true;
        }
        if (_arrowRightCg != null)
        {
            _arrowRightCg.alpha = 1.0f;
            _arrowRightCg.interactable = true;
        }

        // 2. 상단 3개 테마(월드) 내비게이션 바 갱신
        var stepSprite = HDungeonUITheme.RoundBtnSprite;
        for (int i = 0; i < 3; i++)
        {
            int slotNum = i + 1;
            bool isSelected = (slotNum == currentIndex);
            bool isPlayable = (slotNum == 1 || slotNum == 2);

            if (_stepNodeBgs[i] != null)
            {
                if (stepSprite != null)
                {
                    _stepNodeBgs[i].sprite = stepSprite;
                    _stepNodeBgs[i].type = Image.Type.Sliced;
                    _stepNodeBgs[i].pixelsPerUnitMultiplier = 1f;
                }
                Color targetNodeColor = stepSprite != null
                    ? (isSelected ? Color.white : (isPlayable ? new Color(0.82f, 0.78f, 0.86f, 0.92f) : new Color(0.58f, 0.55f, 0.62f, 0.85f)))
                    : (isSelected ? new Color(0.44f, 0.28f, 0.10f, 1f) : new Color(0.12f, 0.10f, 0.08f, 0.96f));
                _stepNodeBgs[i].color = targetNodeColor;
                var dBtn = _stepNodeBgs[i].GetComponent<HDungeonUIButton>();
                if (dBtn != null) dBtn.SetNormalColor(targetNodeColor);
            }

            if (_stepNodeOutlines[i] != null)
            {
                if (stepSprite != null)
                {
                    _stepNodeOutlines[i].enabled = false;
                }
                else
                {
                    _stepNodeOutlines[i].effectColor = isSelected
                        ? new Color(1.0f, 0.85f, 0.32f, 1f)
                        : (isPlayable ? new Color(0.70f, 0.55f, 0.25f, 0.85f) : new Color(0.40f, 0.35f, 0.28f, 0.70f));
                }
            }

            if (_stepNodeLabels[i] != null)
            {
                _stepNodeLabels[i].color = isSelected ? new Color(1f, 0.98f, 0.88f) : (isPlayable ? new Color(0.95f, 0.85f, 0.65f) : new Color(0.75f, 0.70f, 0.65f));
            }

            if (_stepNodeSubLabels[i] != null)
            {
                if (slotNum <= 2)
                {
                    _stepNodeSubLabels[i].text = "<b><color=#86EFAC>[입장 가능]</color></b>";
                }
                else
                {
                    _stepNodeSubLabels[i].text = "<b><color=#FDBA74>[개발중...]</color></b>";
                }
            }
        }

        // 3. 상단 맵 이름 헤더 갱신 (1: 마왕의 성탑, 2: 신비의 고대숲, 3: 심연의 침묵해 [잠김])
        if (_stageTitleText != null)
        {
            switch (currentIndex)
            {
                case 1: _stageTitleText.text = "<b><size=46><color=#FFF4D0>마왕의 성탑</color></size></b>"; break;
                case 2: _stageTitleText.text = "<b><size=46><color=#C8F7C5>신비의 고대숲</color></size></b>"; break;
                case 3: _stageTitleText.text = "<b><size=44><color=#B8BCC8>심연의 침묵해</color></size></b>  <size=24><color=#9498A6>[잠김]</color></size>"; break;
            }
        }

        // 4. 상태 배지 필 갱신 (5_Renew Card_UsesPill 통일)
        if (_stageStatusText != null && _statusBadgeBg != null)
        {
            var pill = HDungeonUITheme.PillSprite;
            if (pill != null)
            {
                _statusBadgeBg.sprite = pill;
                _statusBadgeBg.type = Image.Type.Sliced;
                _statusBadgeBg.pixelsPerUnitMultiplier = 1f;
                var pillOutline = _statusBadgeBg.GetComponent<Outline>();
                if (pillOutline != null) pillOutline.enabled = false;
            }

            if (currentIndex == 1 || currentIndex == 2)
            {
                _statusBadgeBg.color = pill != null ? Color.white : new Color(0.08f, 0.42f, 0.26f, 1f);
                _stageStatusText.text = "<b>탐험 가능</b>";
                _stageStatusText.color = pill != null ? new Color(0.235f, 0.086f, 0.118f, 1f) : new Color(0.75f, 1.0f, 0.86f);
            }
            else
            {
                _statusBadgeBg.color = pill != null ? new Color(0.68f, 0.62f, 0.66f, 0.90f) : new Color(0.55f, 0.32f, 0.10f, 1f);
                _stageStatusText.text = "<b>개발중...</b>";
                _stageStatusText.color = pill != null ? new Color(0.235f, 0.086f, 0.118f, 1f) : new Color(1.0f, 0.90f, 0.75f);
            }
        }

        // 6. 우측 입장 버튼 및 중앙 잠금("개발중...") 오버레이 상태 갱신 (1·2챕터 입장 가능)
        bool isPlayableChapter = (currentIndex == 1 || currentIndex == 2);
        if (_btnPlay == null && stageSelectPanel != null)
        {
            _btnPlay = stageSelectPanel.transform.Find("Btn_PLAY")?.GetComponent<Button>();
        }
        if (_btnPlay != null)
        {
            _btnPlay.gameObject.SetActive(isPlayableChapter);
        }
        if (_lockedMapOverlay == null && stageSelectPanel != null)
        {
            _lockedMapOverlay = stageSelectPanel.transform.Find("LockedMapOverlay")?.gameObject;
        }
        if (_lockedMapOverlay != null)
        {
            _lockedMapOverlay.SetActive(!isPlayableChapter);
        }

        if (_btnPlayText != null && isPlayableChapter)
        {
            _btnPlayText.text = currentIndex == 2
                ? "<b><size=40><color=#E8FFF0>고대숲 입장</color></size></b>"
                : "<b><size=40><color=#FFF6D6>던전 입장</color></size></b>";
            if (_btnPlaySubText != null) _btnPlaySubText.text = "<b><color=#FDE047>세부 층 선택</color></b>";
            if (_btnPlayImg != null) _btnPlayImg.color = Color.white;
        }
        RefreshStarProgressUI();
    }


    // =========================================================================
    // [2단계] 세부 스테이지 선택 화면 (1~5 스테이지 가로 배치 + 각 스테이지 클리어 타이머 표시)
    // =========================================================================
    private void CreateSubStageSelectPanel()
    {
        subStageSelectPanel = new GameObject("Panel_SubStageSelect", typeof(RectTransform));
        subStageSelectPanel.transform.SetParent(GetFieldOrContent(E_UIField.Normal1), false);
        var rect = subStageSelectPanel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // 반투명 고딕 흑석 배경
        var bgObj = new GameObject("BgOverlay", typeof(RectTransform), typeof(Image), typeof(HRenewFullScreenRect));
        bgObj.transform.SetParent(subStageSelectPanel.transform, false);
        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        var bgImg = bgObj.GetComponent<Image>();
        bgImg.color = new Color(0.02f, 0.015f, 0.045f, 0.58f);

        // 상단 우측: [< 테마 선택] 복귀 버튼 (Figma btn_back 9-슬라이스 적용)
        var backBtnObj = new GameObject("Btn_BackToWorldSelect", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        backBtnObj.transform.SetParent(subStageSelectPanel.transform, false);
        var bbRect = backBtnObj.GetComponent<RectTransform>();
        bbRect.anchorMin = new Vector2(1f, 1f);
        bbRect.anchorMax = new Vector2(1f, 1f);
        bbRect.pivot = new Vector2(1f, 1f);
        bbRect.anchoredPosition = new Vector2(-24f, -20f);
        bbRect.sizeDelta = new Vector2(260f, 88f);

        var bbImg = backBtnObj.GetComponent<Image>();
        var figmaBackSprite = HDungeonUITheme.RowBarSprite;
        if (figmaBackSprite != null)
        {
            bbImg.sprite = figmaBackSprite;
            bbImg.type = Image.Type.Sliced;
            bbImg.pixelsPerUnitMultiplier = 1.0f;
            bbImg.color = Color.white;
        }
        else
        {
            StyleHighContrastButton(backBtnObj, bbImg, new Color(0.14f, 0.11f, 0.08f, 0.96f), new Color(0.85f, 0.65f, 0.30f, 0.95f));
        }

        var bbdBtn = backBtnObj.GetComponent<HDungeonUIButton>();
        var bbBtn = backBtnObj.GetComponent<Button>();
        bbBtn.transition = Selectable.Transition.None;
        var bbNav = bbBtn.navigation;
        bbNav.mode = Navigation.Mode.None;
        bbBtn.navigation = bbNav;
        if (bbdBtn != null) bbdBtn.SetNormalColor(bbImg.color);
        bbBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            bbdBtn.AnimateClick(() => CloseSubStageSelect());
        });

        var bbtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        bbtObj.transform.SetParent(backBtnObj.transform, false);
        var bbtr = bbtObj.GetComponent<RectTransform>();
        bbtr.anchorMin = Vector2.zero;
        bbtr.anchorMax = Vector2.one;
        bbtr.offsetMin = Vector2.zero;
        bbtr.offsetMax = Vector2.zero;
        var bbtTmp = bbtObj.GetComponent<TextMeshProUGUI>();
        bbtTmp.text = "<b><color=#FFF4D0>< 챕터 선택</color></b>";
        bbtTmp.fontSize = 28f;
        bbtTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) bbtTmp.font = koreanFont;

        // 상단 중앙: Figma 고딕 헤더 플레이트 (panel_dungeon_header 9-슬라이스)
        var headerPlateObj = new GameObject("HeaderPlate", typeof(RectTransform), typeof(Image));
        headerPlateObj.transform.SetParent(subStageSelectPanel.transform, false);
        var hpr = headerPlateObj.GetComponent<RectTransform>();
        hpr.anchorMin = new Vector2(0.5f, 1f);
        hpr.anchorMax = new Vector2(0.5f, 1f);
        hpr.pivot = new Vector2(0.5f, 1f);
        hpr.anchoredPosition = new Vector2(0f, -22f);
        hpr.sizeDelta = new Vector2(820f, 100f);
        var hpImg = headerPlateObj.GetComponent<Image>();
        var headerPlateSprite = HDungeonUITheme.HeaderSprite;
        if (headerPlateSprite != null)
        {
            hpImg.sprite = headerPlateSprite;
            hpImg.type = Image.Type.Sliced;
            hpImg.pixelsPerUnitMultiplier = 1.0f;
            hpImg.color = Color.white;
        }

        var titleObj = new GameObject("HeaderTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(headerPlateObj.transform, false);
        var tr = titleObj.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = Vector2.zero;
        tr.offsetMax = Vector2.zero;
        var tTmp = titleObj.GetComponent<TextMeshProUGUI>();
        tTmp.text = "<b><size=38><color=#FFF4D0>던전 : 마왕의 성탑</color></size></b>\n<size=21><color=#D1C7B7>도전할 세부 층을 선택하세요</color></size>";
        tTmp.fontSize = 28f;
        tTmp.lineSpacing = 3f;
        tTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) tTmp.font = koreanFont;

        // 상단 좌측: 지휘관 프로필 배지
        CreateTitleProfileBadge(subStageSelectPanel.transform);

        // 중앙: Example/UIScroll 기반 CircularScrollingList 가로 무한 순환 5층 카드 뷰
        var scrollObj = new GameObject("SubStageCardsScrollView", typeof(RectTransform));
        scrollObj.transform.SetParent(subStageSelectPanel.transform, false);
        var srRect = scrollObj.GetComponent<RectTransform>();
        srRect.anchorMin = new Vector2(0f, 0.46f);
        srRect.anchorMax = new Vector2(1f, 0.46f);
        srRect.pivot = new Vector2(0.5f, 0.5f);
        srRect.anchoredPosition = new Vector2(0f, -10f);
        srRect.sizeDelta = new Vector2(0f, 740f);

        // 가로 순환 이동 버튼 (◀ / ▶)
        var prevBtnObj = new GameObject("Btn_ScrollLeft", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        prevBtnObj.transform.SetParent(subStageSelectPanel.transform, false);
        var pbr = prevBtnObj.GetComponent<RectTransform>();
        pbr.anchorMin = new Vector2(0f, 0.46f);
        pbr.anchorMax = new Vector2(0f, 0.46f);
        pbr.pivot = new Vector2(0f, 0.5f);
        pbr.anchoredPosition = new Vector2(16f, -10f);
        pbr.sizeDelta = new Vector2(64f, 120f);
        var pbImgSc = prevBtnObj.GetComponent<Image>();
        StyleHighContrastButton(prevBtnObj, pbImgSc, new Color(0.12f, 0.09f, 0.07f, 0.92f), new Color(0.95f, 0.74f, 0.28f, 0.95f));
        var pbBtnSc = prevBtnObj.GetComponent<Button>();
        pbBtnSc.transition = Selectable.Transition.None;
        var pbtScObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        pbtScObj.transform.SetParent(prevBtnObj.transform, false);
        var pbtrSc = pbtScObj.GetComponent<RectTransform>();
        pbtrSc.anchorMin = Vector2.zero;
        pbtrSc.anchorMax = Vector2.one;
        pbtrSc.offsetMin = pbtrSc.offsetMax = Vector2.zero;
        var pbtTmpSc = pbtScObj.GetComponent<TextMeshProUGUI>();
        pbtTmpSc.text = "<b><size=36><color=#FDE047>◀</color></size></b>";
        pbtTmpSc.alignment = TextAlignmentOptions.Center;
        pbtTmpSc.raycastTarget = false;
        if (koreanFont != null) pbtTmpSc.font = koreanFont;

        var nextBtnObj = new GameObject("Btn_ScrollRight", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        nextBtnObj.transform.SetParent(subStageSelectPanel.transform, false);
        var nbr = nextBtnObj.GetComponent<RectTransform>();
        nbr.anchorMin = new Vector2(1f, 0.46f);
        nbr.anchorMax = new Vector2(1f, 0.46f);
        nbr.pivot = new Vector2(1f, 0.5f);
        nbr.anchoredPosition = new Vector2(-16f, -10f);
        nbr.sizeDelta = new Vector2(64f, 120f);
        var nbImgSc = nextBtnObj.GetComponent<Image>();
        StyleHighContrastButton(nextBtnObj, nbImgSc, new Color(0.12f, 0.09f, 0.07f, 0.92f), new Color(0.95f, 0.74f, 0.28f, 0.95f));
        var nbBtnSc = nextBtnObj.GetComponent<Button>();
        nbBtnSc.transition = Selectable.Transition.None;
        var nbtScObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        nbtScObj.transform.SetParent(nextBtnObj.transform, false);
        var nbtrSc = nbtScObj.GetComponent<RectTransform>();
        nbtrSc.anchorMin = Vector2.zero;
        nbtrSc.anchorMax = Vector2.one;
        nbtrSc.offsetMin = nbtrSc.offsetMax = Vector2.zero;
        var nbtTmpSc = nbtScObj.GetComponent<TextMeshProUGUI>();
        nbtTmpSc.text = "<b><size=36><color=#FDE047>▶</color></size></b>";
        nbtTmpSc.alignment = TextAlignmentOptions.Center;
        nbtTmpSc.raycastTarget = false;
        if (koreanFont != null) nbtTmpSc.font = koreanFont;

        EnsureSubStageCircularScroll(subStageSelectPanel.transform, isEditorBake: false);
        WireSubStagePanelButtons();
        subStageSelectPanel.SetActive(false);
    }

    private const string SubStageCardPrefabPath = "Assets/0_Common/1_LocalBundles/Prefabs/UI/DungeonUI/PF_SubStageCard.prefab";

    /// <summary>
    /// 세부 층 선택(Panel_SubStageSelect)의 SubStageCardsScrollView를 CircularScrollingList 기반 무한 순환 리스트로 구성·갱신합니다.
    /// </summary>
    private void EnsureSubStageCircularScroll(Transform subPanel, bool isEditorBake)
    {
        if (subPanel == null) return;

        var scrollViewTr = subPanel.Find("SubStageCardsScrollView");
        if (scrollViewTr == null)
        {
            var svObj = new GameObject("SubStageCardsScrollView", typeof(RectTransform));
            svObj.transform.SetParent(subPanel, false);
            var svRect = svObj.GetComponent<RectTransform>();
            svRect.anchorMin = new Vector2(0f, 0.46f);
            svRect.anchorMax = new Vector2(1f, 0.46f);
            svRect.pivot = new Vector2(0.5f, 0.5f);
            svRect.anchoredPosition = new Vector2(0f, -10f);
            svRect.sizeDelta = new Vector2(0f, 740f);
            scrollViewTr = svObj.transform;
        }

        // 기존 직선 ScrollRect 제거
        if (scrollViewTr.TryGetComponent<ScrollRect>(out var legacyScrollRect))
        {
            legacyScrollRect.enabled = false;
            if (Application.isPlaying) Destroy(legacyScrollRect);
            else DestroyImmediate(legacyScrollRect);
        }

        var viewportTr = scrollViewTr.Find("Viewport");
        if (viewportTr == null)
        {
            var viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObj.transform.SetParent(scrollViewTr, false);
            viewportTr = viewportObj.transform;
        }
        var vpRect = viewportTr.GetComponent<RectTransform>();
        if (vpRect != null)
        {
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(104f, 0f);
            vpRect.offsetMax = new Vector2(-104f, 0f);
        }
        var vpMask = GetOrAddComponent<RectMask2D>(viewportTr.gameObject);
        vpMask.softness = new Vector2Int(24, 0);
        if (viewportTr.TryGetComponent<Image>(out var vpImg))
        {
            vpImg.color = Color.clear;
            vpImg.raycastTarget = false;
        }

        // 기존 Content(HorizontalLayoutGroup) 정리
        var legacyContentTr = viewportTr.Find("Content");
        if (legacyContentTr != null)
        {
            legacyContentTr.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(legacyContentTr.gameObject);
            else DestroyImmediate(legacyContentTr.gameObject);
        }

        var bankTr = scrollViewTr.Find("SubStageBank");
        if (bankTr == null)
        {
            var bankObj = new GameObject("SubStageBank", typeof(HDungeonSubStageListBank));
            bankObj.transform.SetParent(scrollViewTr, false);
            bankTr = bankObj.transform;
        }
        _subStageListBank = GetOrAddComponent<HDungeonSubStageListBank>(bankTr.gameObject);

        int unlockedStage = Application.isPlaying
            ? HChapterContext.GetUnlockedStage(_selectedChapter)
            : 1;
        _subStageListBank.RefreshStages(unlockedStage, _selectedChapter);

        var listTr = viewportTr.Find("SubStageScrollList");
        if (listTr == null)
        {
            var listObj = new GameObject("SubStageScrollList", typeof(RectTransform), typeof(Image), typeof(CircularScrollingList));
            listObj.transform.SetParent(viewportTr, false);
            listTr = listObj.transform;
        }

        var listRect = listTr.GetComponent<RectTransform>();
        listRect.anchorMin = new Vector2(0.5f, 0.5f);
        listRect.anchorMax = new Vector2(0.5f, 0.5f);
        listRect.pivot = new Vector2(0.5f, 0.5f);
        listRect.anchoredPosition = Vector2.zero;
        listRect.sizeDelta = new Vector2(1860f, 740f);

        var listHitImg = GetOrAddComponent<Image>(listTr.gameObject);
        listHitImg.color = new Color(0f, 0f, 0f, 0.01f);
        listHitImg.raycastTarget = true;

        _subStageScrollList = GetOrAddComponent<CircularScrollingList>(listTr.gameObject);
        EnsureCircularListSerializedDefaults(_subStageScrollList);

        if (!Application.isPlaying)
        {
            _isSubStageScrollInitialized = false;
        }

        var cardPrefab = ResolveOrCreateSubStageCardPrefab(scrollViewTr);
        if (cardPrefab == null) return;

        bool needsInit = !_isSubStageScrollInitialized || !_subStageScrollList.IsInitialized;
        if (needsInit)
        {
            ConfigureSubStageScrollList(_subStageScrollList, _subStageListBank, listRect, cardPrefab);
        }

#if UNITY_EDITOR
        if (!Application.isPlaying && isEditorBake)
        {
            Canvas.ForceUpdateCanvases();
            _subStageScrollList.GenerateBoxesAndArrange();
            EditorUtility.SetDirty(_subStageScrollList);

            int contentCount = _subStageListBank.GetContentCount();
            for (int i = 0; i < listTr.childCount; i++)
            {
                var box = listTr.GetChild(i).GetComponent<HDungeonSubStageListBox>();
                if (box == null) continue;
                box.ApplyFont(koreanFont);
                int offset = 2 - i;
                box.SetContentID(offset);
                bool hasContent = offset >= 0 && offset < contentCount;
                box.gameObject.SetActive(hasContent);
                if (hasContent)
                    box.ApplyPreviewState(_subStageListBank.GetListContent(offset), -offset * 0.4f);
                EditorUtility.SetDirty(box);
            }

            BringScrollArrowsToFront(subPanel);
            RefreshSubStageScrollArrowVisibility();
            return;
        }
#endif

        if (Application.isPlaying)
        {
            if (needsInit)
            {
                Canvas.ForceUpdateCanvases();
                _subStageScrollList.Initialize();
                _subStageScrollList.ListSetting.OnFocusingBoxChanged.RemoveListener(OnSubStageFocusingBoxChanged);
                _subStageScrollList.ListSetting.OnFocusingBoxChanged.AddListener(OnSubStageFocusingBoxChanged);
                _subStageScrollList.ListSetting.OnMovementEnd.RemoveListener(RefreshSubStageScrollArrowVisibility);
                _subStageScrollList.ListSetting.OnMovementEnd.AddListener(RefreshSubStageScrollArrowVisibility);
                _isSubStageScrollInitialized = _subStageScrollList.IsInitialized;
            }
            else
            {
                _subStageScrollList.EndMovement();
                _subStageScrollList.Refresh(0);
            }

            foreach (var box in _subStageScrollList.ListBoxes)
            {
                if (box is HDungeonSubStageListBox stageBox)
                {
                    stageBox.ApplyFont(koreanFont);
                    stageBox.BindActionHandlers(StartStage, OnLockedSubStageCardClicked);
                }
            }
        }

        BringScrollArrowsToFront(subPanel);
        RefreshSubStageScrollArrowVisibility();
    }

    private void OnSubStageFocusingBoxChanged(AirFishLab.ScrollingList.ListBox prev, AirFishLab.ScrollingList.ListBox current)
    {
        RefreshSubStageScrollArrowVisibility();
    }

    private void RefreshSubStageScrollArrowVisibility()
    {
        if (subStageSelectPanel == null) return;
        var root = subStageSelectPanel.transform;
        var leftTr = root.Find("Btn_ScrollLeft");
        var rightTr = root.Find("Btn_ScrollRight");
        int focusedId = 0;
        int count = _subStageListBank != null ? _subStageListBank.GetContentCount() : 5;
        if (_subStageScrollList != null && _isSubStageScrollInitialized && _subStageScrollList.GetFocusingBox() != null)
        {
            focusedId = _subStageScrollList.GetFocusingContentID();
        }
        if (leftTr != null) leftTr.gameObject.SetActive(focusedId > 0);
        if (rightTr != null) rightTr.gameObject.SetActive(focusedId < count - 1);
    }

    private static void BringScrollArrowsToFront(Transform subPanel)
    {
        subPanel.Find("Btn_ScrollLeft")?.SetAsLastSibling();
        subPanel.Find("Btn_ScrollRight")?.SetAsLastSibling();
    }

    private void OnLockedSubStageCardClicked(HDungeonSubStageListBox box)
    {
        PlayButtonClickSound();
        int reqStage = box != null ? Mathf.Max(1, box.StageNumber - 1) : 1;
        ShowToast($"이전 층({reqStage}층)을 먼저 클리어해야 도전할 수 있습니다!");
    }

    private void MoveSubStagePrev()
    {
        HSoundMng.PlayEffect(SoundClipNames.StageSwitch);
        _subStageScrollList?.MoveOneUnitUp();
    }

    private void MoveSubStageNext()
    {
        HSoundMng.PlayEffect(SoundClipNames.StageSwitch);
        _subStageScrollList?.MoveOneUnitDown();
    }

    private static void ConfigureSubStageScrollList(
        CircularScrollingList list,
        HDungeonSubStageListBank bank,
        RectTransform listRect,
        HDungeonSubStageListBox boxPrefab)
    {
        list.SetListBank(bank);

        var boxSetting = list.BoxSetting;
        boxSetting.SetBoxRootTransform(listRect);
        boxSetting.SetBoxPrefab(boxPrefab);
        boxSetting.SetNumOfBoxes(5);

        var listSetting = list.ListSetting;
        listSetting.SetListType(CircularScrollingList.ListType.Linear);
        listSetting.SetDirection(CircularScrollingList.Direction.Horizontal);
        listSetting.SetControlMode(CircularScrollingList.ControlMode.Everything);
        listSetting.SetFocusingPosition(CircularScrollingList.FocusingPosition.Center);
        listSetting.SetReverseContentOrder(true);
        listSetting.SetAlignAtFocusingPosition(true);
        listSetting.SetReverseScrollingDirection(false);
        listSetting.SetInitFocusingContentID(0);
        listSetting.SetFocusSelectedBox(false);
        listSetting.SetBoxDensity(0.78f);
        listSetting.SetBoxPositionCurve(AnimationCurve.Constant(-1f, 1f, 0f));
        listSetting.SetBoxScaleCurve(new AnimationCurve(
            new Keyframe(-1f, 0.88f, 0f, 0f),
            new Keyframe(-0.4f, 0.93f, 0f, 0f),
            new Keyframe(0f, 1.03f, 0f, 0f),
            new Keyframe(0.4f, 0.93f, 0f, 0f),
            new Keyframe(1f, 0.88f, 0f, 0f)));
    }

    private static void EnsureCircularListSerializedDefaults(CircularScrollingList list)
    {
        if (list == null) return;
        if (list.BoxSetting == null || list.ListSetting == null)
        {
            JsonUtility.FromJsonOverwrite("{}", list);
        }

        var ls = list.ListSetting;
        if (ls == null) return;

        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var listSettingType = typeof(ListSetting);
        EnsureFieldInstance<ListBoxSelectedEvent>(listSettingType, ls, "_onBoxSelected", flags);
        EnsureFieldInstance<ListTwoBoxesEvent>(listSettingType, ls, "_onFocusingBoxChanged", flags);
        EnsureFieldInstance<UnityEngine.Events.UnityEvent>(listSettingType, ls, "_onMovementEnd", flags);

        var initOnStartField = listSettingType.GetField("_initializeOnStart", flags);
        if (initOnStartField != null)
            initOnStartField.SetValue(ls, false);
    }

    private static void EnsureFieldInstance<T>(
        Type ownerType,
        object target,
        string fieldName,
        System.Reflection.BindingFlags flags) where T : new()
    {
        var field = ownerType.GetField(fieldName, flags);
        if (field != null && field.GetValue(target) == null)
        {
            field.SetValue(target, new T());
        }
    }

    private HDungeonSubStageListBox ResolveOrCreateSubStageCardPrefab(Transform scrollViewTr)
    {
        if (_subStageBoxPrefab != null) return _subStageBoxPrefab;

        if (_subStageScrollList != null &&
            _subStageScrollList.BoxSetting != null &&
            _subStageScrollList.BoxSetting.BoxPrefab is HDungeonSubStageListBox existingPrefab)
        {
            _subStageBoxPrefab = existingPrefab;
            return _subStageBoxPrefab;
        }

#if UNITY_EDITOR
        var loadedPrefab = AssetDatabase.LoadAssetAtPath<HDungeonSubStageListBox>(SubStageCardPrefabPath);
        if (loadedPrefab == null || loadedPrefab.transform.Find("LockedCenterText") != null)
        {
            var tempGo = new GameObject("PF_SubStageCard");
            var createdBox = BuildSubStageCardHierarchy(tempGo, koreanFont);
            string dir = System.IO.Path.GetDirectoryName(SubStageCardPrefabPath)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(dir) && !AssetDatabase.IsValidFolder(dir))
            {
                System.IO.Directory.CreateDirectory(dir);
                AssetDatabase.Refresh();
            }
            var savedGo = PrefabUtility.SaveAsPrefabAsset(tempGo, SubStageCardPrefabPath);
            DestroyImmediate(tempGo);
            loadedPrefab = savedGo != null ? savedGo.GetComponent<HDungeonSubStageListBox>() : createdBox;
        }
        if (loadedPrefab != null)
        {
            _subStageBoxPrefab = loadedPrefab;
            EditorUtility.SetDirty(this);
            return _subStageBoxPrefab;
        }
#endif

        var templateTr = scrollViewTr.Find("Template_SubStageCard");
        if (templateTr == null)
        {
            var templateObj = new GameObject("Template_SubStageCard");
            templateObj.transform.SetParent(scrollViewTr, false);
            BuildSubStageCardHierarchy(templateObj, koreanFont);
            templateObj.SetActive(false);
            templateTr = templateObj.transform;
        }
        _subStageBoxPrefab = templateTr.GetComponent<HDungeonSubStageListBox>();
        return _subStageBoxPrefab;
    }

    private static T GetOrAddComponent<T>(GameObject obj) where T : Component
    {
        var comp = obj.GetComponent<T>();
        if (comp == null) comp = obj.AddComponent<T>();
        return comp;
    }

    private static HDungeonSubStageListBox BuildSubStageCardHierarchy(GameObject cardObj, TMP_FontAsset fontAsset)
    {
        var cardRect = GetOrAddComponent<RectTransform>(cardObj);
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(580f, 710f);

        var cardBg = GetOrAddComponent<Image>(cardObj);
        cardBg.raycastTarget = true;
        var cardCg = GetOrAddComponent<CanvasGroup>(cardObj);
        cardCg.alpha = 1f;
        var listBox = GetOrAddComponent<HDungeonSubStageListBox>(cardObj);

        // [상단] Figma 고딕 헤더 바
        var topObj = new GameObject("TopBadge", typeof(RectTransform), typeof(Image));
        topObj.transform.SetParent(cardObj.transform, false);
        var topRect = topObj.GetComponent<RectTransform>();
        topRect.anchorMin = new Vector2(0.5f, 1f);
        topRect.anchorMax = new Vector2(0.5f, 1f);
        topRect.pivot = new Vector2(0.5f, 1f);
        topRect.anchoredPosition = new Vector2(0f, -16f);
        topRect.sizeDelta = new Vector2(520f, 84f);
        var topImg = topObj.GetComponent<Image>();
        topImg.raycastTarget = false;

        var topTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        topTextObj.transform.SetParent(topObj.transform, false);
        var ttRect = topTextObj.GetComponent<RectTransform>();
        ttRect.anchorMin = Vector2.zero;
        ttRect.anchorMax = Vector2.one;
        ttRect.offsetMin = Vector2.zero;
        ttRect.offsetMax = Vector2.zero;
        var topTmp = topTextObj.GetComponent<TextMeshProUGUI>();
        topTmp.raycastTarget = false;
        if (fontAsset != null) topTmp.font = fontAsset;

        // [중앙 기믹 설명 액자]
        var artFrameObj = new GameObject("ArtFrame", typeof(RectTransform), typeof(Image));
        artFrameObj.transform.SetParent(cardObj.transform, false);
        var afRect = artFrameObj.GetComponent<RectTransform>();
        afRect.anchorMin = new Vector2(0.5f, 1f);
        afRect.anchorMax = new Vector2(0.5f, 1f);
        afRect.pivot = new Vector2(0.5f, 1f);
        afRect.anchoredPosition = new Vector2(0f, -112f);
        afRect.sizeDelta = new Vector2(520f, 185f);
        var afImg = artFrameObj.GetComponent<Image>();
        afImg.raycastTarget = false;

        var medObj = new GameObject("R_FloorMedallion", typeof(RectTransform), typeof(Image));
        medObj.transform.SetParent(artFrameObj.transform, false);
        var medRect = medObj.GetComponent<RectTransform>();
        medRect.anchorMin = new Vector2(0.5f, 1f);
        medRect.anchorMax = new Vector2(0.5f, 1f);
        medRect.pivot = new Vector2(0.5f, 1f);
        medRect.anchoredPosition = new Vector2(0f, -8f);
        medRect.sizeDelta = new Vector2(54f, 54f);
        var medImg = medObj.GetComponent<Image>();
        if (HDungeonUITheme.MedallionSprite != null) medImg.sprite = HDungeonUITheme.MedallionSprite;
        medImg.preserveAspect = true;
        medImg.raycastTarget = false;

        var floorTxtObj = new GameObject("FloorLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        floorTxtObj.transform.SetParent(medObj.transform, false);
        var flRect = floorTxtObj.GetComponent<RectTransform>();
        flRect.anchorMin = Vector2.zero;
        flRect.anchorMax = Vector2.one;
        flRect.offsetMin = Vector2.zero;
        flRect.offsetMax = Vector2.zero;
        var flTmp = floorTxtObj.GetComponent<TextMeshProUGUI>();
        flTmp.raycastTarget = false;
        if (fontAsset != null) flTmp.font = fontAsset;

        var artDescObj = new GameObject("Desc", typeof(RectTransform), typeof(TextMeshProUGUI));
        artDescObj.transform.SetParent(artFrameObj.transform, false);
        var adRect = artDescObj.GetComponent<RectTransform>();
        adRect.anchorMin = Vector2.zero;
        adRect.anchorMax = Vector2.one;
        adRect.offsetMin = new Vector2(20f, 8f);
        adRect.offsetMax = new Vector2(-20f, HDungeonUITheme.MedallionSprite != null ? -64f : -12f);
        var descTmp = artDescObj.GetComponent<TextMeshProUGUI>();
        descTmp.raycastTarget = false;
        if (fontAsset != null) descTmp.font = fontAsset;

        // [별 3개 표시]
        var starObj = new GameObject("Stars", typeof(RectTransform), typeof(TextMeshProUGUI));
        starObj.transform.SetParent(cardObj.transform, false);
        var sr = starObj.GetComponent<RectTransform>();
        sr.anchorMin = new Vector2(0.5f, 1f);
        sr.anchorMax = new Vector2(0.5f, 1f);
        sr.pivot = new Vector2(0.5f, 1f);
        sr.anchoredPosition = new Vector2(0f, -316f);
        sr.sizeDelta = new Vector2(520f, 50f);
        var starsTmp = starObj.GetComponent<TextMeshProUGUI>();
        starsTmp.raycastTarget = false;
        if (fontAsset != null) starsTmp.font = fontAsset;

        // [클리어 타이머 표시 박스]
        var timerBoxObj = new GameObject("TimerBox", typeof(RectTransform), typeof(Image));
        timerBoxObj.transform.SetParent(cardObj.transform, false);
        var tbRect = timerBoxObj.GetComponent<RectTransform>();
        tbRect.anchorMin = new Vector2(0.5f, 1f);
        tbRect.anchorMax = new Vector2(0.5f, 1f);
        tbRect.pivot = new Vector2(0.5f, 1f);
        tbRect.anchoredPosition = new Vector2(0f, -380f);
        tbRect.sizeDelta = new Vector2(520f, 120f);
        var tbImg = timerBoxObj.GetComponent<Image>();
        tbImg.raycastTarget = false;

        var timerTextObj = new GameObject("TimerText", typeof(RectTransform), typeof(TextMeshProUGUI));
        timerTextObj.transform.SetParent(timerBoxObj.transform, false);
        var ttRect2 = timerTextObj.GetComponent<RectTransform>();
        ttRect2.anchorMin = Vector2.zero;
        ttRect2.anchorMax = Vector2.one;
        ttRect2.offsetMin = new Vector2(16f, 8f);
        ttRect2.offsetMax = new Vector2(-16f, -8f);
        var timerTmp = timerTextObj.GetComponent<TextMeshProUGUI>();
        timerTmp.raycastTarget = false;
        if (fontAsset != null) timerTmp.font = fontAsset;

        // [하단 도전하기 / 잠금 버튼]
        var playBtnObj = new GameObject("Btn_EnterStage", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        playBtnObj.transform.SetParent(cardObj.transform, false);
        var pbRect = playBtnObj.GetComponent<RectTransform>();
        pbRect.anchorMin = new Vector2(0.5f, 0f);
        pbRect.anchorMax = new Vector2(0.5f, 0f);
        pbRect.pivot = new Vector2(0.5f, 0f);
        pbRect.anchoredPosition = new Vector2(0f, 28f);
        pbRect.sizeDelta = new Vector2(520f, 100f);
        var pbImg = playBtnObj.GetComponent<Image>();
        var pBtn = playBtnObj.GetComponent<Button>();
        var pHdBtn = playBtnObj.GetComponent<HDungeonUIButton>();

        var pbTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        pbTextObj.transform.SetParent(playBtnObj.transform, false);
        var pbtRect = pbTextObj.GetComponent<RectTransform>();
        pbtRect.anchorMin = Vector2.zero;
        pbtRect.anchorMax = Vector2.one;
        pbtRect.offsetMin = Vector2.zero;
        pbtRect.offsetMax = Vector2.zero;
        var pbTmp = pbTextObj.GetComponent<TextMeshProUGUI>();
        pbTmp.raycastTarget = false;
        if (fontAsset != null) pbTmp.font = fontAsset;

        listBox.BindUIReferences(
            cardBg, cardCg,
            topImg, topTmp,
            artFrameObj, afImg, medImg, flTmp, descTmp,
            starsTmp,
            timerBoxObj, tbImg, timerTmp,
            pBtn, pbImg, pHdBtn, pbTmp);

        return listBox;
    }

#if UNITY_EDITOR
    /// <summary>에디터에서 3D 타이틀 던전·캐러셀·UI 패널 및 세부 카드를 씬/프리팹 저장용으로 사전 베이크합니다.</summary>
    public void BakeLobbySceneAndUI()
    {
        totalStages = 5;
        EnsureAssets();
        FindOrCreateCanvas();
        EnsureFullscreenBackground();

        var torchRenderer = HDungeonTitle3DTorchRenderer.AttachOrGet(_fullscreenBgTransform);
        torchRenderer?.RebuildAndBake(_fullscreenBgTransform);

        if (titlePanel == null) titlePanel = FindPanelInField("Panel_DungeonTitle", E_UIField.Fixed);
        if (stageSelectPanel == null) stageSelectPanel = FindPanelInField("Panel_StageSelect", E_UIField.Normal0);
        if (subStageSelectPanel == null) subStageSelectPanel = FindPanelInField("Panel_SubStageSelect", E_UIField.Normal1);
        if (rankingPanel == null) rankingPanel = FindPanelInField("Panel_Ranking", E_UIField.Normal0);
        if (rankingPanel != null && _rankingPanelView == null)
            _rankingPanelView = rankingPanel.GetComponent<HDungeonRankingPanel>();

        var carousel = HDungeonStagePreviewCarousel.CreateOrGet();
        carousel?.RebuildAndBake();

        if (stageSelectPanel != null)
        {
            EnsureStageSelectBackdropDim(stageSelectPanel.transform);
            EnsureLockedMapOverlay(stageSelectPanel.transform);
            ConfigureStageSelectCleanLayout(stageSelectPanel.transform);
            var rawImg = stageSelectPanel.transform.Find("DioramaRawImage")?.GetComponent<RawImage>();
            if (rawImg != null && carousel != null)
            {
                rawImg.texture = carousel.GetRenderTexture();
                rawImg.color = Color.white;
            }
            var playTr = stageSelectPanel.transform.Find("Btn_PLAY");
            _btnPlay = playTr?.GetComponent<Button>();
            _btnPlayImg = playTr?.GetComponent<Image>();
            _btnPlayText = playTr?.Find("Text_Main")?.GetComponent<TextMeshProUGUI>();
            _btnPlaySubText = playTr?.Find("Text_Sub")?.GetComponent<TextMeshProUGUI>();
            RefreshCarouselUI(1);
        }

        if (subStageSelectPanel != null)
        {
            var bgOverlayImg = subStageSelectPanel.transform.Find("BgOverlay")?.GetComponent<Image>();
            if (bgOverlayImg != null)
                bgOverlayImg.color = new Color(0.02f, 0.015f, 0.045f, 0.58f);
            EnsureSubStageCircularScroll(subStageSelectPanel.transform, isEditorBake: true);
        }

        RefreshProfileBadges();
        carousel?.SetVisible(false);
        torchRenderer?.SetVisible(true);

        if (_fullscreenBgImage != null) _fullscreenBgImage.enabled = false;
        if (titlePanel != null) titlePanel.SetActive(true);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
        if (rankingPanel != null) rankingPanel.SetActive(false);
    }
#endif

    /// <summary>세부 스테이지 패널(프리팹 셸)의 뒤로가기/좌우 순환 스크롤 버튼 이벤트를 연결합니다.</summary>
    private void WireSubStagePanelButtons()
    {
        if (subStageSelectPanel == null) return;
        var root = subStageSelectPanel.transform;

        var back = root.Find("Btn_BackToWorldSelect");
        if (back != null)
        {
            var btn = back.GetComponent<Button>();
            var dBtn = back.GetComponent<HDungeonUIButton>();
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                PlayButtonClickSound();
                if (dBtn != null) dBtn.AnimateClick(() => CloseSubStageSelect());
                else CloseSubStageSelect();
            });
        }

        void WireCircularArrow(string name, Action onMove)
        {
            var tr = root.Find(name);
            if (tr == null) return;
            var btn = tr.GetComponent<Button>();
            var dBtn = tr.GetComponent<HDungeonUIButton>();
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                if (dBtn != null) dBtn.AnimateClick(() => onMove());
                else onMove();
            });
        }
        WireCircularArrow("Btn_ScrollLeft", MoveSubStagePrev);
        WireCircularArrow("Btn_ScrollRight", MoveSubStageNext);
        BringScrollArrowsToFront(root);
    }

    public void ShowSubStageSelect()
    {
        if (subStageSelectPanel == null)
            subStageSelectPanel = FindPanelInField("Panel_SubStageSelect", E_UIField.Normal1);
        if (subStageSelectPanel == null)
            CreateSubStageSelectPanel();

        RefreshProfileBadges();
        if (titlePanel != null) titlePanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        if (rankingPanel != null) rankingPanel.SetActive(false);

        if (_fullscreenBgImage != null)
        {
            _fullscreenBgImage.enabled = false;
        }
        HDungeonStagePreviewCarousel.Instance?.SetVisible(false);
        (HDungeonTitle3DTorchRenderer.Instance ?? HDungeonTitle3DTorchRenderer.AttachOrGet(_fullscreenBgTransform))?.SetVisible(true);

        var bgOverlayImg = subStageSelectPanel.transform.Find("BgOverlay")?.GetComponent<Image>();
        if (bgOverlayImg != null)
        {
            bgOverlayImg.color = new Color(0.02f, 0.015f, 0.045f, 0.58f);
            if (bgOverlayImg.GetComponent<HRenewFullScreenRect>() == null)
                bgOverlayImg.gameObject.AddComponent<HRenewFullScreenRect>();
        }

        ResetAllButtons(subStageSelectPanel);
        UpdateSubStageHeaderForChapter();
        subStageSelectPanel.SetActive(true);
        subStageSelectPanel.transform.SetAsLastSibling();

        EnsureSubStageCircularScroll(subStageSelectPanel.transform, isEditorBake: false);
        WireSubStagePanelButtons();
        RefreshSubStageScrollArrowVisibility();
    }

    private void UpdateSubStageHeaderForChapter()
    {
        if (subStageSelectPanel == null) return;
        var headerText = subStageSelectPanel.transform.Find("HeaderPlate/HeaderTitle")?.GetComponent<TextMeshProUGUI>();
        if (headerText == null) return;

        headerText.text = _selectedChapter == HChapterContext.ChapterForest
            ? "<b><size=38><color=#C8F7C5>자연 : 신비의 고대숲</color></size></b>\n<size=21><color=#B7DEC2>도전할 세부 층을 선택하세요</color></size>"
            : "<b><size=38><color=#FFF4D0>던전 : 마왕의 성탑</color></size></b>\n<size=21><color=#D1C7B7>도전할 세부 층을 선택하세요</color></size>";
    }

    public void CloseSubStageSelect()
    {
        if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
        ShowStageSelect();
    }

    private static void EnsureStageSelectBackdropDim(Transform stagePanel)
    {
        if (stagePanel == null) return;
        var existing = stagePanel.Find("StageSelectBackdropDim");
        Image img;
        if (existing == null)
        {
            var obj = new GameObject("StageSelectBackdropDim", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(stagePanel, false);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            img = obj.GetComponent<Image>();
            existing = obj.transform;
        }
        else
        {
            img = existing.GetComponent<Image>();
        }
        if (img != null)
        {
            img.color = new Color(0.03f, 0.025f, 0.055f, 0.96f);
            img.raycastTarget = false;
        }
        if (existing.GetComponent<HRenewFullScreenRect>() == null)
            existing.gameObject.AddComponent<HRenewFullScreenRect>();
        existing.SetAsFirstSibling();
    }

    private void MovePrevChapter()
    {
        HDungeonStagePreviewCarousel.Instance?.PrevStage();
    }

    private void MoveNextChapter()
    {
        HDungeonStagePreviewCarousel.Instance?.NextStage();
    }

    private void OnDioramaMapClicked(PointerEventData eventData)
    {
        var carousel = HDungeonStagePreviewCarousel.Instance;
        int currentIndex = carousel != null ? carousel.CurrentIndex : 1;
        if (currentIndex == 1 || currentIndex == 2) return;

        RectTransform dioramaRect = _dioramaRawImage != null
            ? _dioramaRawImage.rectTransform
            : stageSelectPanel?.transform.Find("DioramaRawImage") as RectTransform;
        Camera uiCam = eventData != null ? eventData.pressEventCamera : null;
        if (carousel == null || dioramaRect == null || eventData == null ||
            !carousel.IsScreenPointOnCurrentMap(eventData.position, dioramaRect, uiCam))
        {
            return;
        }

        PlayButtonClickSound();
        ShowToast("아직 개발중입니다 기다려주세요!");
    }

    private void EnsureLockedMapOverlay(Transform stagePanel)
    {
        if (stagePanel == null) return;

        var overlayTr = stagePanel.Find("LockedMapOverlay");
        if (overlayTr == null)
        {
            var overlayObj = new GameObject("LockedMapOverlay", typeof(RectTransform));
            overlayObj.transform.SetParent(stagePanel, false);
            overlayTr = overlayObj.transform;

            var rect = overlayObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 24f);
            rect.sizeDelta = new Vector2(420f, 110f);

            var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(Outline), typeof(Shadow));
            txtObj.transform.SetParent(overlayTr, false);
            var tRect = txtObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = Vector2.zero;
            tRect.offsetMax = Vector2.zero;

            var tmp = txtObj.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b>개발중...</b>";
            tmp.fontSize = 54f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1.0f, 0.94f, 0.78f, 1f);
            tmp.raycastTarget = false;
            if (koreanFont != null) tmp.font = koreanFont;

            var tOut = txtObj.GetComponent<Outline>();
            tOut.effectColor = new Color(0.02f, 0.02f, 0.04f, 0.96f);
            tOut.effectDistance = new Vector2(2.5f, -2.5f);

            var tShadow = txtObj.GetComponent<Shadow>();
            tShadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            tShadow.effectDistance = new Vector2(0f, -4f);
        }

        // 기존 프리팹에 남아 있는 배경 판·테두리 컴포넌트는 모두 꺼서 '개발중...' 글자만 표시
        if (overlayTr.TryGetComponent<Image>(out var overlayBg))
        {
            overlayBg.enabled = false;
            overlayBg.raycastTarget = false;
        }
        if (overlayTr.TryGetComponent<Outline>(out var overlayOutline))
            overlayOutline.enabled = false;
        if (overlayTr.TryGetComponent<Shadow>(out var overlayShadow))
            overlayShadow.enabled = false;

        var overlayRect = overlayTr.GetComponent<RectTransform>();
        if (overlayRect != null) overlayRect.sizeDelta = new Vector2(420f, 110f);

        _lockedMapOverlay = overlayTr.gameObject;
        _lockedMapOverlayText = overlayTr.Find("Text")?.GetComponent<TextMeshProUGUI>();
        if (_lockedMapOverlayText != null)
        {
            _lockedMapOverlayText.text = "<b>개발중...</b>";
            _lockedMapOverlayText.fontSize = 54f;
            _lockedMapOverlayText.color = new Color(1.0f, 0.94f, 0.78f, 1f);
            _lockedMapOverlayText.raycastTarget = false;
            if (koreanFont != null) _lockedMapOverlayText.font = koreanFont;

            var txtOut = _lockedMapOverlayText.GetComponent<Outline>() ?? _lockedMapOverlayText.gameObject.AddComponent<Outline>();
            txtOut.enabled = true;
            txtOut.effectColor = new Color(0.02f, 0.02f, 0.04f, 0.96f);
            txtOut.effectDistance = new Vector2(2.5f, -2.5f);

            var txtShd = _lockedMapOverlayText.GetComponent<Shadow>() ?? _lockedMapOverlayText.gameObject.AddComponent<Shadow>();
            txtShd.enabled = true;
            txtShd.effectColor = new Color(0f, 0f, 0f, 0.95f);
            txtShd.effectDistance = new Vector2(0f, -4f);
        }

        var dioramaTr = stagePanel.Find("DioramaRawImage");
        if (dioramaTr != null)
        {
            overlayTr.SetSiblingIndex(dioramaTr.GetSiblingIndex() + 1);
        }
    }

    /// <summary>
    /// 스테이지 선택 상단 '테마(월드) 선택' 위치를 맵 이름 헤더 플레이트로 전환하고,
    /// 상단 3개 탭 바 및 하단 중복 이름 카드를 숨겨 중앙 3D 모형이 가려지지 않게 정리합니다.
    /// </summary>
    private void ConfigureStageSelectCleanLayout(Transform stagePanel)
    {
        if (stagePanel == null) return;

        var topHeader = stagePanel.Find("TopCenterHeader") as RectTransform;
        if (topHeader != null)
        {
            topHeader.anchorMin = new Vector2(0.5f, 1f);
            topHeader.anchorMax = new Vector2(0.5f, 1f);
            topHeader.pivot = new Vector2(0.5f, 1f);
            topHeader.anchoredPosition = new Vector2(0f, -22f);
            topHeader.sizeDelta = new Vector2(680f, 96f);

            var headerPlateSprite = HDungeonUITheme.HeaderSprite;
            var headerImg = topHeader.GetComponent<Image>() ?? topHeader.gameObject.AddComponent<Image>();
            if (headerPlateSprite != null)
            {
                headerImg.sprite = headerPlateSprite;
                headerImg.type = Image.Type.Sliced;
                headerImg.pixelsPerUnitMultiplier = 1.0f;
                headerImg.color = Color.white;
            }
            else
            {
                headerImg.color = new Color(0.08f, 0.06f, 0.05f, 0.92f);
            }
            headerImg.raycastTarget = false;

            var titleTr = topHeader.Find("StageSelectTitle") as RectTransform;
            if (titleTr != null)
            {
                titleTr.anchorMin = Vector2.zero;
                titleTr.anchorMax = Vector2.one;
                titleTr.offsetMin = new Vector2(24f, 6f);
                titleTr.offsetMax = new Vector2(-24f, -6f);

                var tmp = titleTr.GetComponent<TextMeshProUGUI>();
                if (tmp != null)
                {
                    _stageTitleText = tmp;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.fontSize = 46f;
                    tmp.characterSpacing = 1.5f;
                    tmp.enableWordWrapping = false;
                    tmp.raycastTarget = false;
                    if (koreanFont != null) tmp.font = koreanFont;
                }
            }
        }

        var stepBar = stagePanel.Find("WorldStepNavigationBar");
        if (stepBar != null) stepBar.gameObject.SetActive(false);

        var centerCard = stagePanel.Find("CenterStageInfoCard");
        if (centerCard != null) centerCard.gameObject.SetActive(false);

        var chapterScrollBar = stagePanel.Find("ChapterScrollBar");
        if (chapterScrollBar != null) chapterScrollBar.gameObject.SetActive(false);

        _statusBadgeBg = null;
        _stageStatusText = null;
        _stageDescText = null;
        _stageRecordText = null;
    }

    private static string BuildProfileBadgeText(string nick)
    {
        return $"<b><size=22><color=#FDE68A>수습기사</color> <color=#A8977E>[이름 변경]</color></size></b>\n<b><size=32><color=#FFFFFF>{nick}</color></size></b>";
    }

    /// <summary>프리팹으로 저장된 패널의 프로필 배지 닉네임을 현재 닉네임으로 갱신합니다 (프리팹에 저장된 이름이 그대로 보이지 않도록).</summary>
    private void RefreshProfileBadges()
    {
        string nick = HClearRecordBoard.HasNickName ? HClearRecordBoard.NickName : "지휘관";
        foreach (var panel in new[] { titlePanel, stageSelectPanel, subStageSelectPanel })
        {
            if (panel == null) continue;
            var text = panel.transform.Find("UserProfileBadge/Text")?.GetComponent<TextMeshProUGUI>();
            if (text != null) text.text = BuildProfileBadgeText(nick);
        }
    }

    public void ShowTitle()
    {
        _isWaitingRankingClose = false;
        if (titlePanel == null || stageSelectPanel == null) BuildDungeonUI();
        RefreshProfileBadges();
        HSoundMng.PlayBgmTrack(SoundClipNames.Bgm, fadeIn: 0.5f);
        if (_fullscreenBgImage != null)
        {
            _fullscreenBgImage.enabled = false;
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
        if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
        if (rankingPanel != null) rankingPanel.SetActive(false);
        if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
    }

    public void ShowStageSelect()
    {
        ResetRankingCheatProgress();
        if (titlePanel == null || stageSelectPanel == null) BuildDungeonUI();
        RefreshProfileBadges();
        RefreshStarProgressUI();

        if (_fullscreenBgImage != null)
        {
            _fullscreenBgImage.enabled = false;
        }
        EnsureStageSelectBackdropDim(stageSelectPanel?.transform);
        EnsureLockedMapOverlay(stageSelectPanel?.transform);
        ConfigureStageSelectCleanLayout(stageSelectPanel?.transform);

        (HDungeonTitle3DTorchRenderer.Instance ?? HDungeonTitle3DTorchRenderer.AttachOrGet(_fullscreenBgTransform))?.SetVisible(false);

        var carousel = HDungeonStagePreviewCarousel.Instance ?? HDungeonStagePreviewCarousel.CreateOrGet();
        if (carousel != null)
        {
            if (_dioramaRawImage == null && stageSelectPanel != null)
                _dioramaRawImage = stageSelectPanel.transform.Find("DioramaRawImage")?.GetComponent<RawImage>();
            if (_dioramaRawImage != null)
            {
                _dioramaRawImage.texture = carousel.GetRenderTexture();
                _dioramaRawImage.color = Color.white;
            }
            carousel.SetVisible(true);
            int targetTheme = HChapterContext.GetSelectedChapter();
            _selectedChapter = targetTheme;
            carousel.SetIndexImmediate(targetTheme);
            RefreshCarouselUI(targetTheme);
        }

        ResetAllButtons(stageSelectPanel);
        if (titlePanel != null) titlePanel.SetActive(false);
        if (rankingPanel != null) rankingPanel.SetActive(false);
        if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(true);
    }

    public void ShowRanking()
    {
        ShowRankingInternal(null);
    }

    public void ShowRanking(int chapter)
    {
        ShowRankingInternal(chapter);
    }

    private void ShowRankingInternal(int? chapter)
    {
        if (titlePanel == null || stageSelectPanel == null || rankingPanel == null) BuildDungeonUI();
        if (_fullscreenBgImage != null)
        {
            _fullscreenBgImage.enabled = false;
        }

        HDungeonStagePreviewCarousel.Instance?.SetVisible(false);
        HDungeonTitle3DTorchRenderer.Instance?.SetVisible(true);

        ResetAllButtons(rankingPanel);
        if (titlePanel != null) titlePanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
        rankingPanel.SetActive(true);
        if (chapter.HasValue)
            _rankingPanelView.Open(chapter.Value);
        else
            _rankingPanelView.Open();
        if (HSoundMng.I != null) HSoundMng.PlayEffect(SoundClipNames.Open);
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

    public void RefreshStarProgressUI()
    {
        var carousel = HDungeonStagePreviewCarousel.Instance;
        int activeChapter = (carousel != null && carousel.CurrentIndex == 2)
            ? HChapterContext.ChapterForest
            : HChapterContext.ChapterDungeon;
        int totalStars = HStageRecordStore.GetTotalStars(activeChapter);
        const int maxStars = 15;
        int remainingStars = Mathf.Max(0, maxStars - totalStars);
        float fillRatio = Mathf.Clamp01((float)totalStars / maxStars);

        if (_starRewardsText != null)
            _starRewardsText.text = $"<b><size=24><color=#FFF4D0>남은 별 : <color=#FFB35C>{remainingStars}개</color></size></b>";

        if (_starGaugeFillRect != null)
        {
            float trackWidth = 360f;
            var trackRect = _starGaugeFillRect.parent as RectTransform;
            if (trackRect != null && trackRect.rect.width > 10f)
                trackWidth = trackRect.rect.width;
            _starGaugeFillRect.sizeDelta = new Vector2(Mathf.Max(0f, trackWidth - 6f) * fillRatio, 0f);
            _starGaugeFillRect.gameObject.SetActive(totalStars > 0);
        }

        if (_starGaugeNumberText != null)
            _starGaugeNumberText.text = $"<b>{totalStars} / {maxStars}</b>";
    }

    public static bool IsCurrentlyOnTitleScreenOnly()
    {
        return _instance != null && _instance.IsOnTitleScreenOnly();
    }

    public bool IsOnTitleScreenOnly()
    {
        if (titlePanel == null || !titlePanel.activeInHierarchy) return false;
        if (stageSelectPanel != null && stageSelectPanel.activeInHierarchy) return false;
        if (subStageSelectPanel != null && subStageSelectPanel.activeInHierarchy) return false;
        if (rankingPanel != null && rankingPanel.activeInHierarchy) return false;
        if (HDungeonStoryIntroCutscene.IsPlaying) return false;
        if (HDungeonSettingsModal.IsOpen || HNicknameModal.IsOpen) return false;
        if (HRenewSettingsModal.IsOpen || HRenewTutorialGuide.IsOpen) return false;
        if (UIMng.IsMsgBoxOpen || UIMng.IsPopupOpen) return false;
        return true;
    }

    public void RefreshStageSelectButtons()
    {
        var carousel = HDungeonStagePreviewCarousel.Instance;
        if (carousel != null)
        {
            int targetTheme = Mathf.Clamp(carousel.CurrentIndex, 1, 3);
            carousel.SetIndexImmediate(targetTheme);
            RefreshCarouselUI(targetTheme);
        }
        else
        {
            RefreshCarouselUI(1);
        }
        RefreshStarProgressUI();
    }

    public static string FormatTime(float time)
    {
        if (time <= 0.01f) return "--:--";
        int minutes = Mathf.FloorToInt(time / 60f);
        float seconds = time % 60f;
        return string.Format("{0:00}:{1:00.00}", minutes, seconds);
    }

    public void StartStage(int stageIndex)
    {
        HSoundMng.PlayEffect(SoundClipNames.StartButton);
        HChapterContext.SetSelectedChapter(_selectedChapter);
        HChapterContext.SetSelectedLocalStage(_selectedChapter, stageIndex);
        PlayerPrefs.Save();

        HSceneLoadingOverlay.LoadScene(HRenewSceneNames.GetGameSceneName(_selectedChapter));
    }

    private void PlayButtonClickSound()
    {
        HSoundMng.PlayButtonClick();
    }
}

/// <summary>
/// 3D 디오라마 화면을 마우스 드래그 또는 모바일 터치 스와이프로 좌우 전환하고 탭 클릭을 감지하는 핸들러
/// </summary>
public class HCarouselSwipeHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    private Action _onSwipeLeft;
    private Action _onSwipeRight;
    private Action<PointerEventData> _onClick;
    private Vector2 _dragStartPos;
    private bool _swiped;
    private float _lastDragEndTime = -10f;

    public void Init(Action onSwipeLeft, Action onSwipeRight, Action<PointerEventData> onClick = null)
    {
        _onSwipeLeft = onSwipeLeft;
        _onSwipeRight = onSwipeRight;
        _onClick = onClick;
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
        _lastDragEndTime = Time.unscaledTime;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.dragging || Time.unscaledTime - _lastDragEndTime < 0.08f) return;
        if (Vector2.Distance(eventData.pressPosition, eventData.position) > 15f) return;
        _onClick?.Invoke(eventData);
    }
}