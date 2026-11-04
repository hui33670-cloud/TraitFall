using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 게임 타이틀 진입 전 스토리를 영화처럼 흥미진진하게 풀어주는 오프닝 시네마틱 컷씬.
/// 중앙에 텍스트만 가득 차 있던 기존 UI를 완전히 탈피하여,
/// 상단~중앙에는 에피소드별 역동적인 비주얼 컷씬 무대(왕실 서고의 금서, 심연 추락, 던전 미궁, 특성 카드 각성)가 펼쳐지고
/// 하단에는 와이드스크린 시네마틱 나레이션 자막 바가 배치되어 몰입감 넘치는 연출을 제공합니다.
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

    // 비주얼 무대 요소 (상단~중앙 75% 영역)
    private RectTransform _visualStageContainer;
    private GameObject _act1Stage;
    private GameObject _act2Stage;
    private GameObject _act3Stage;
    private GameObject _act4Stage;

    private List<RectTransform> _speedLines = new List<RectTransform>();
    private RectTransform _act2FallingHero;
    private RectTransform _act1Grimoire;
    private RectTransform _act3Platform;
    private GameObject _act4CardsContainer;

    // 하단 시네마틱 나레이션 자막 바 (하단 25% 영역)
    private RectTransform _bottomNarrationBar;
    private TextMeshProUGUI _narrationSpeakerTag;
    private TextMeshProUGUI _narrationEpisodeTag;
    private TextMeshProUGUI _narrationSubtitleText;
    private TextMeshProUGUI _pageDotsText;
    private Button _nextButton;
    private TextMeshProUGUI _nextBtnText;
    private Button _skipButton;

    // 캐릭터 스프라이트 캐시
    private Sprite _spriteGuide;
    private Sprite _spriteSurprised;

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
    }

    private static readonly StorySlide[] Slides = new StorySlide[]
    {
        // 1막: 왕실 서고 & 고대 마법서
        new StorySlide
        {
            actNumber = 1,
            episodeTag = "EPISODE 01",
            episodeTitle = "어느 날... 평화롭던 왕실 서고",
            speaker = "수습 기사 토마스",
            fullText = "어느 화창한 날, 왕실 서고의 먼지를 털어내던 수습 기사 토마스는 어두운 구석에서\n" +
                       "기이한 보랏빛 룬 문자로 봉인된 <b><color=#FDE047>[고대 마법서]</color></b> 한 권을 발견했다.\n\n" +
                       "\"우와... 이건 뭐지? '절대로 건드리지 마시오. 차원 너머의 지휘관과 영혼을 잇는 금서'라고 적혀있긴 한데... 살짝만 열어볼까?\"",
            triggerShake = false,
            soundCue = SoundClipNames.Open
        },
        // 2막: 심연의 균열과 대추락 (TRAIT FALL!)
        new StorySlide
        {
            actNumber = 2,
            episodeTag = "EPISODE 02",
            episodeTitle = "심연의 균열과 추락 (TRAIT FALL)",
            speaker = "수습 기사 토마스",
            fullText = "호기심을 이기지 못하고 낡은 봉인 끈을 건드린 바로 그 찰나— <b><color=#F87171>쿠구구궁——!!</color></b>\n" +
                       "눈이 멀 것 같은 마력의 폭풍과 함께 발밑의 대지가 통째로 무너져 내렸다!\n\n" +
                       "끝이 보이지 않는 심연의 던전 속으로 곤두박질치는 토마스!\n" +
                       "<b><color=#EF4444><size=115%>\"으아아아악—!! 살려줘어어어—!!\"</size></color></b>",
            triggerShake = true,
            soundCue = null
        },
        // 3막: 고대 트레이트 던전의 미궁
        new StorySlide
        {
            actNumber = 3,
            episodeTag = "EPISODE 03",
            episodeTitle = "고대 트레이트 던전의 미궁",
            speaker = "수습 기사 토마스",
            fullText = "<b><color=#FBBF24>쿵——!!</color></b> 다행히 엉덩방아를 찧으며 기적적으로 살아남았지만...\n" +
                       "눈앞에 펼쳐진 것은 끝없는 심연 위에 아슬아슬하게 부유하는 발판들과 함정들의 미궁이었다.\n\n" +
                       "\"여, 여기가 어디지...? 지상으로 돌아가는 길은 저 아득히 높은 탑 꼭대기뿐인데,\n" +
                       "발판 사이가 너무 멀어서 아직 미숙한 내 점프 실력으론 도저히 닿을 수 없어...! 혼자 힘으론 탈출할 수 없다고...!\"",
            triggerShake = false,
            soundCue = null
        },
        // 4막: 차원 링크의 연결과 특성 카드의 각성
        new StorySlide
        {
            actNumber = 4,
            episodeTag = "EPISODE 04",
            episodeTitle = "차원 링크의 연결과 특성(Trait) 카드",
            speaker = "수습 기사 토마스",
            fullText = "바로 그때! 함께 빨려 들어온 마법서에서 찬란한 빛의 영혼 고리가 뿜어져 나왔다!\n" +
                       "<b><color=#38BDF8>따뜻한 마력의 링크</color></b>가 토마스의 몸을 감싸며, 차원 너머의 <b>{PLAYER} 님</b>과 영혼이 연결된 것이다!\n\n" +
                       "<b><color=#FDE047><size=110%>\"어라...? 내 몸에 신비로운 힘이 감돌고 있어...! 차원 너머의 {PLAYER} 님이 절 조종해주고 계셔...!\"</size></color></b>\n" +
                       "공명하는 특성 카드의 기적과 {PLAYER} 님의 영리한 지휘 아래, 수습 기사 토마스의 위대한 던전 탈출 대도약이 지금 시작된다!",
            triggerShake = false,
            soundCue = null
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

        if (_spriteGuide == null)
            _spriteGuide = Resources.Load<Sprite>("UI/Character_Portrait_Guide");
        if (_spriteSurprised == null)
            _spriteSurprised = Resources.Load<Sprite>("UI/Character_Portrait_Surprised");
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
        if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        _canvasGroup.alpha = 0f;
        _canvasGroup.blocksRaycasts = false;
        _canvas.enabled = false;

        // 2. 전체화면 딥 다크 배경 패널 (화면 어디를 눌러도 다음 대사/슬라이드 넘김 지원)
        var bgObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        bgObj.transform.SetParent(transform, false);
        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        var bgImg = bgObj.GetComponent<Image>();
        bgImg.color = new Color(0.02f, 0.025f, 0.04f, 1f);

        var backdropBtn = bgObj.GetComponent<Button>();
        backdropBtn.transition = Selectable.Transition.None;
        backdropBtn.onClick.AddListener(OnNextButtonClicked);

        // 3. 상/하단 시네마틱 레터박스 트림 (전체 화면)
        BuildLetterboxTrim(bgObj.transform);

        // 노치/펀치홀 및 하단 홈 바에 UI가 가려지지 않도록 SafeArea 컨테이너 구성
        var safeObj = new GameObject("SafeAreaPanel", typeof(RectTransform), typeof(Crystal.SafeArea));
        safeObj.transform.SetParent(bgObj.transform, false);
        var safeRect = safeObj.GetComponent<RectTransform>();
        safeRect.anchorMin = Vector2.zero;
        safeRect.anchorMax = Vector2.one;
        safeRect.offsetMin = Vector2.zero;
        safeRect.offsetMax = Vector2.zero;

        // 4. 비주얼 컷씬 무대 컨테이너 (SafeArea 내부 상단~중앙 75% 영역)
        BuildVisualStage(safeObj.transform);

        // 5. 하단 시네마틱 나레이션 자막 바 (SafeArea 내부 하단 영역)
        BuildBottomNarrationBar(safeObj.transform);

        // 6. 상단 우측 건너뛰기 버튼 (SafeArea 내부 우상단)
        BuildSkipButton(safeObj.transform);

        // 비주얼 무대 및 자막 장식 요소들의 raycastTarget을 일괄 비활성화하여
        // 화면 어디를 터치/클릭해도 Backdrop 전체 터치가 막힘없이 먹히도록 보장
        if (_visualStageContainer != null)
        {
            foreach (var img in _visualStageContainer.GetComponentsInChildren<Image>(true))
                img.raycastTarget = false;
            foreach (var tmp in _visualStageContainer.GetComponentsInChildren<TextMeshProUGUI>(true))
                tmp.raycastTarget = false;
        }

        if (_bottomNarrationBar != null)
        {
            if (_narrationSpeakerTag != null) _narrationSpeakerTag.raycastTarget = false;
            if (_pageDotsText != null) _pageDotsText.raycastTarget = false;
            if (_narrationSubtitleText != null) _narrationSubtitleText.raycastTarget = false;
        }
    }

    private void BuildLetterboxTrim(Transform parent)
    {
        // 상단 바 (50px)
        var topObj = new GameObject("TopLetterbox", typeof(RectTransform), typeof(Image));
        topObj.transform.SetParent(parent, false);
        var topRect = topObj.GetComponent<RectTransform>();
        topRect.anchorMin = new Vector2(0f, 1f);
        topRect.anchorMax = new Vector2(1f, 1f);
        topRect.pivot = new Vector2(0.5f, 1f);
        topRect.sizeDelta = new Vector2(0f, 50f);
        topObj.GetComponent<Image>().color = new Color(0.01f, 0.015f, 0.02f, 1f);

        // 상단 골드 라인
        var topLine = new GameObject("TrimLine", typeof(RectTransform), typeof(Image));
        topLine.transform.SetParent(topObj.transform, false);
        var tlRect = topLine.GetComponent<RectTransform>();
        tlRect.anchorMin = new Vector2(0f, 0f);
        tlRect.anchorMax = new Vector2(1f, 0f);
        tlRect.sizeDelta = new Vector2(0f, 2.5f);
        topLine.GetComponent<Image>().color = new Color(0.85f, 0.65f, 0.25f, 0.75f);
    }

    // =========================================================================
    // 비주얼 무대 구축 (각 막별 생생한 비주얼 연출)
    // =========================================================================
    private void BuildVisualStage(Transform parent)
    {
        var stageObj = new GameObject("VisualStageContainer", typeof(RectTransform));
        stageObj.transform.SetParent(parent, false);
        _visualStageContainer = stageObj.GetComponent<RectTransform>();
        _visualStageContainer.anchorMin = new Vector2(0f, 0.22f);
        _visualStageContainer.anchorMax = new Vector2(1f, 0.95f);
        _visualStageContainer.offsetMin = Vector2.zero;
        _visualStageContainer.offsetMax = Vector2.zero;

        // 1막 무대: 왕실 서고 & 고대 마법서
        BuildAct1Stage(_visualStageContainer);

        // 2막 무대: 심연 균열 & 대추락 (속도선 + 추락하는 주인공)
        BuildAct2Stage(_visualStageContainer);

        // 3막 무대: 고대 트레이트 던전의 부유 발판
        BuildAct3Stage(_visualStageContainer);

        // 4막 무대: 찬란한 특성 카드의 각성 & 대도약
        BuildAct4Stage(_visualStageContainer);
    }

    private void BuildAct1Stage(Transform parent)
    {
        _act1Stage = new GameObject("Act1_Stage", typeof(RectTransform));
        _act1Stage.transform.SetParent(parent, false);
        var rect = _act1Stage.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // 서고 배경 은은한 엠비언트
        var amb = new GameObject("LibraryAmbient", typeof(RectTransform), typeof(Image));
        amb.transform.SetParent(_act1Stage.transform, false);
        var ambRect = amb.GetComponent<RectTransform>();
        ambRect.anchorMin = Vector2.zero;
        ambRect.anchorMax = Vector2.one;
        ambRect.offsetMin = Vector2.zero;
        ambRect.offsetMax = Vector2.zero;
        amb.GetComponent<Image>().color = new Color(0.05f, 0.07f, 0.14f, 0.85f);

        // 에피소드 배너 타이틀
        CreateStageSceneHeader(_act1Stage.transform, "<b><color=#FDE047>ACT 01</color>  ·  왕실 서고의 금서 발견</b>");

        // 좌측: 수습 기사 토마스 (호기심 어린 표정)
        var heroObj = new GameObject("Hero_Knight", typeof(RectTransform), typeof(Image));
        heroObj.transform.SetParent(_act1Stage.transform, false);
        var hRect = heroObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.28f, 0.05f);
        hRect.anchorMax = new Vector2(0.28f, 0.05f);
        hRect.pivot = new Vector2(0.5f, 0f);
        hRect.sizeDelta = new Vector2(400f, 520f);
        var heroImg = heroObj.GetComponent<Image>();
        heroImg.sprite = _spriteGuide;
        heroImg.preserveAspect = true;

        // 우측: 허공에 부유하며 빛나는 고대 마법서
        var bookContainer = new GameObject("FloatingGrimoire", typeof(RectTransform));
        bookContainer.transform.SetParent(_act1Stage.transform, false);
        _act1Grimoire = bookContainer.GetComponent<RectTransform>();
        _act1Grimoire.anchorMin = new Vector2(0.68f, 0.50f);
        _act1Grimoire.anchorMax = new Vector2(0.68f, 0.50f);
        _act1Grimoire.pivot = new Vector2(0.5f, 0.5f);
        _act1Grimoire.sizeDelta = new Vector2(280f, 340f);

        // 마법서 뒤편 보랏빛 아우라 광륜
        var auraObj = new GameObject("AuraGlow", typeof(RectTransform), typeof(Image));
        auraObj.transform.SetParent(bookContainer.transform, false);
        var auraRect = auraObj.GetComponent<RectTransform>();
        auraRect.anchorMin = new Vector2(0.5f, 0.5f);
        auraRect.anchorMax = new Vector2(0.5f, 0.5f);
        auraRect.pivot = new Vector2(0.5f, 0.5f);
        auraRect.sizeDelta = new Vector2(380f, 380f);
        var auraImg = auraObj.GetComponent<Image>();
        var glowSpr = Resources.Load<Sprite>("UI/card_selected_glow");
        if (glowSpr != null) auraImg.sprite = glowSpr;
        auraImg.color = new Color(0.70f, 0.35f, 0.95f, 0.65f);
        auraObj.transform.DOScale(1.15f, 1.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);

        // 마법서 본체
        var bookObj = new GameObject("BookCover", typeof(RectTransform), typeof(Image));
        bookObj.transform.SetParent(bookContainer.transform, false);
        var bRect = bookObj.GetComponent<RectTransform>();
        bRect.anchorMin = Vector2.zero;
        bRect.anchorMax = Vector2.one;
        bRect.offsetMin = Vector2.zero;
        bRect.offsetMax = Vector2.zero;
        var bImg = bookObj.GetComponent<Image>();
        var frameSpr = Resources.Load<Sprite>("UI/btn_title_menu");
        if (frameSpr != null) { bImg.sprite = frameSpr; bImg.type = Image.Type.Sliced; }
        bImg.color = new Color(0.18f, 0.10f, 0.28f, 0.98f);

        // 마법서 금빛 봉인 각인 텍스트
        var sealText = new GameObject("SealText", typeof(RectTransform), typeof(TextMeshProUGUI));
        sealText.transform.SetParent(bookObj.transform, false);
        var stRect = sealText.GetComponent<RectTransform>();
        stRect.anchorMin = Vector2.zero;
        stRect.anchorMax = Vector2.one;
        stRect.offsetMin = Vector2.zero;
        stRect.offsetMax = Vector2.zero;
        var st = sealText.GetComponent<TextMeshProUGUI>();
        st.font = fontAsset;
        st.alignment = TextAlignmentOptions.Center;
        st.text = "<size=140%><color=#FBBF24>◆ 封 印 ◆</color></size>\n\n<b><color=#E9D5FF>ANCIENT\nGRIMOIRE</color></b>\n\n<size=75%><color=#F59E0B>[고대 마법서]</color></size>";

        // 마법서 호흡 부유
        _act1Grimoire.DOAnchorPosY(_act1Grimoire.anchoredPosition.y + 14f, 2.0f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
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

        // 붉은 심연 균열 엠비언트
        var amb = new GameObject("AbyssAmbient", typeof(RectTransform), typeof(Image));
        amb.transform.SetParent(_act2Stage.transform, false);
        var ambRect = amb.GetComponent<RectTransform>();
        ambRect.anchorMin = Vector2.zero;
        ambRect.anchorMax = Vector2.one;
        ambRect.offsetMin = Vector2.zero;
        ambRect.offsetMax = Vector2.zero;
        amb.GetComponent<Image>().color = new Color(0.14f, 0.03f, 0.06f, 0.92f);

        CreateStageSceneHeader(_act2Stage.transform, "<b><color=#F87171>ACT 02</color>  ·  심연의 균열과 대추락 (TRAIT FALL!)</b>");

        // 상승하는 속도선 (추락 속도감 극대화)
        float[] xPositions = new float[] { -600f, -400f, -200f, 0f, 200f, 400f, 600f };
        for (int i = 0; i < xPositions.Length; i++)
        {
            var lineObj = new GameObject($"SpeedLine_{i}", typeof(RectTransform), typeof(Image));
            lineObj.transform.SetParent(_act2Stage.transform, false);
            var lRect = lineObj.GetComponent<RectTransform>();
            lRect.anchorMin = new Vector2(0.5f, 0.5f);
            lRect.anchorMax = new Vector2(0.5f, 0.5f);
            lRect.pivot = new Vector2(0.5f, 0.5f);
            lRect.anchoredPosition = new Vector2(xPositions[i], UnityEngine.Random.Range(-200f, 200f));
            lRect.sizeDelta = new Vector2(UnityEngine.Random.Range(3f, 7f), UnityEngine.Random.Range(200f, 400f));
            var lImg = lineObj.GetComponent<Image>();
            lImg.color = new Color(1f, 0.45f, 0.45f, 0.45f);
            _speedLines.Add(lRect);
        }

        // 중앙: 허공에서 당황하며 추락하는 토마스
        var heroObj = new GameObject("FallingHero", typeof(RectTransform), typeof(Image));
        heroObj.transform.SetParent(_act2Stage.transform, false);
        _act2FallingHero = heroObj.GetComponent<RectTransform>();
        _act2FallingHero.anchorMin = new Vector2(0.5f, 0.48f);
        _act2FallingHero.anchorMax = new Vector2(0.5f, 0.48f);
        _act2FallingHero.pivot = new Vector2(0.5f, 0.5f);
        _act2FallingHero.sizeDelta = new Vector2(420f, 540f);
        _act2FallingHero.localRotation = Quaternion.Euler(0f, 0f, -14f);

        var heroImg = heroObj.GetComponent<Image>();
        heroImg.sprite = _spriteSurprised;
        heroImg.preserveAspect = true;

        // 허우적거리는 추락 요동 트윈
        _act2FallingHero.DORotate(new Vector3(0f, 0f, 15f), 0.35f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        _act2FallingHero.DOAnchorPosY(_act2FallingHero.anchoredPosition.y + 25f, 0.4f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);

        // 충격 텍스트
        var fallText = new GameObject("FallImpactText", typeof(RectTransform), typeof(TextMeshProUGUI));
        fallText.transform.SetParent(_act2Stage.transform, false);
        var ftRect = fallText.GetComponent<RectTransform>();
        ftRect.anchorMin = new Vector2(0.5f, 0.82f);
        ftRect.anchorMax = new Vector2(0.5f, 0.82f);
        ftRect.pivot = new Vector2(0.5f, 0.5f);
        ftRect.sizeDelta = new Vector2(800f, 70f);
        var ft = fallText.GetComponent<TextMeshProUGUI>();
        ft.font = fontAsset;
        ft.alignment = TextAlignmentOptions.Center;
        ft.text = "<b><color=#EF4444><size=150%>TRAIT FALL!</size></color></b>  <size=85%><color=#FCA5A5>심연으로의 추락</color></size>";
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

        // 던전 배경 일러스트
        var bg = new GameObject("DungeonBg", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(_act3Stage.transform, false);
        var bgRect = bg.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        var bgImg = bg.GetComponent<Image>();
        var stageSpr = Resources.Load<Sprite>("UI/bg_dungeon_stages");
        if (stageSpr != null) bgImg.sprite = stageSpr;
        bgImg.color = new Color(0.25f, 0.30f, 0.42f, 0.65f);

        CreateStageSceneHeader(_act3Stage.transform, "<b><color=#38BDF8>ACT 03</color>  ·  고대 트레이트 던전의 미궁</b>");

        // 중앙: 심연 위에 떠 있는 고대 부유 발판
        var platObj = new GameObject("FloatingPlatform", typeof(RectTransform), typeof(Image));
        platObj.transform.SetParent(_act3Stage.transform, false);
        _act3Platform = platObj.GetComponent<RectTransform>();
        _act3Platform.anchorMin = new Vector2(0.5f, 0.16f);
        _act3Platform.anchorMax = new Vector2(0.5f, 0.16f);
        _act3Platform.pivot = new Vector2(0.5f, 0f);
        _act3Platform.sizeDelta = new Vector2(560f, 65f);

        var platImg = platObj.GetComponent<Image>();
        var frameSpr = Resources.Load<Sprite>("UI/btn_title_menu");
        if (frameSpr != null) { platImg.sprite = frameSpr; platImg.type = Image.Type.Sliced; }
        platImg.color = new Color(0.14f, 0.18f, 0.28f, 0.98f);

        // 발판 상단 네온 라인
        var neonLine = new GameObject("NeonGlow", typeof(RectTransform), typeof(Image));
        neonLine.transform.SetParent(platObj.transform, false);
        var nlRect = neonLine.GetComponent<RectTransform>();
        nlRect.anchorMin = new Vector2(0f, 1f);
        nlRect.anchorMax = new Vector2(1f, 1f);
        nlRect.pivot = new Vector2(0.5f, 1f);
        nlRect.sizeDelta = new Vector2(0f, 4f);
        neonLine.GetComponent<Image>().color = new Color(0.22f, 0.74f, 0.97f, 1f);

        // 발판 위 당당하게 착지해 탑을 올려다보는 토마스
        var heroObj = new GameObject("StandingHero", typeof(RectTransform), typeof(Image));
        heroObj.transform.SetParent(platObj.transform, false);
        var hRect = heroObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.5f, 1f);
        hRect.anchorMax = new Vector2(0.5f, 1f);
        hRect.pivot = new Vector2(0.5f, 0f);
        hRect.anchoredPosition = new Vector2(0f, -5f);
        hRect.sizeDelta = new Vector2(360f, 480f);

        var heroImg = heroObj.GetComponent<Image>();
        heroImg.sprite = _spriteGuide;
        heroImg.preserveAspect = true;

        // 발판 부유 모션
        _act3Platform.DOAnchorPosY(_act3Platform.anchoredPosition.y + 12f, 2.2f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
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

        // 황금빛 신비로운 오라 엠비언트
        var amb = new GameObject("MagicAmbient", typeof(RectTransform), typeof(Image));
        amb.transform.SetParent(_act4Stage.transform, false);
        var ambRect = amb.GetComponent<RectTransform>();
        ambRect.anchorMin = Vector2.zero;
        ambRect.anchorMax = Vector2.one;
        ambRect.offsetMin = Vector2.zero;
        ambRect.offsetMax = Vector2.zero;
        amb.GetComponent<Image>().color = new Color(0.08f, 0.12f, 0.22f, 0.90f);

        CreateStageSceneHeader(_act4Stage.transform, "<b><color=#4ADE80>ACT 04</color>  ·  특성(Trait) 카드의 각성과 대도약</b>");

        // 좌측: 손을 뻗으며 결의를 다지는 토마스
        var heroObj = new GameObject("ResolvedHero", typeof(RectTransform), typeof(Image));
        heroObj.transform.SetParent(_act4Stage.transform, false);
        var hRect = heroObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.25f, 0.05f);
        hRect.anchorMax = new Vector2(0.25f, 0.05f);
        hRect.pivot = new Vector2(0.5f, 0f);
        hRect.sizeDelta = new Vector2(380f, 510f);
        var heroImg = heroObj.GetComponent<Image>();
        heroImg.sprite = _spriteGuide;
        heroImg.preserveAspect = true;

        // 중앙: 찬란히 빛나며 부유하는 3대 핵심 특성 카드 팬
        _act4CardsContainer = new GameObject("MagicalCardsFan", typeof(RectTransform));
        _act4CardsContainer.transform.SetParent(_act4Stage.transform, false);
        var cfRect = _act4CardsContainer.GetComponent<RectTransform>();
        cfRect.anchorMin = new Vector2(0.66f, 0.48f);
        cfRect.anchorMax = new Vector2(0.66f, 0.48f);
        cfRect.pivot = new Vector2(0.5f, 0.5f);
        cfRect.sizeDelta = new Vector2(560f, 260f);

        (string cardId, string label, Color glowColor)[] cardDefs = new (string, string, Color)[]
        {
            ("Jump", "슬라임 도약", new Color(0.35f, 0.92f, 0.55f, 1f)),
            ("Scale", "골렘 거대화", new Color(0.98f, 0.82f, 0.25f, 1f)),
            ("Updraft", "하피 상승기류", new Color(0.40f, 0.78f, 1f, 1f))
        };

        float[] xOffsets = new float[] { -170f, 0f, 170f };
        float[] rotations = new float[] { -8f, 0f, 8f };

        for (int i = 0; i < cardDefs.Length; i++)
        {
            var def = cardDefs[i];
            var cardGo = new GameObject($"Card_{def.cardId}", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(_act4CardsContainer.transform, false);
            var cRect = cardGo.GetComponent<RectTransform>();
            cRect.sizeDelta = new Vector2(150f, 185f);
            cRect.anchoredPosition = new Vector2(xOffsets[i], 0f);
            cRect.localRotation = Quaternion.Euler(0f, 0f, rotations[i]);

            var cardBg = cardGo.GetComponent<Image>();
            HDungeonUITheme.StylePanel(cardBg, 1.8f);

            // 카드 아이콘
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(cardGo.transform, false);
            var iRect = iconGo.GetComponent<RectTransform>();
            iRect.anchorMin = new Vector2(0.5f, 0.60f);
            iRect.anchorMax = new Vector2(0.5f, 0.60f);
            iRect.pivot = new Vector2(0.5f, 0.5f);
            iRect.sizeDelta = new Vector2(90f, 90f);

            var iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = CardData.LoadCardIcon(def.cardId);
            iconImg.preserveAspect = true;

            // 카드 이름 라벨
            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(cardGo.transform, false);
            var lRect = labelGo.GetComponent<RectTransform>();
            lRect.anchorMin = new Vector2(0f, 0f);
            lRect.anchorMax = new Vector2(1f, 0.28f);
            lRect.offsetMin = Vector2.zero;
            lRect.offsetMax = Vector2.zero;

            var lText = labelGo.GetComponent<TextMeshProUGUI>();
            lText.font = fontAsset;
            lText.fontSize = 17f;
            lText.fontStyle = FontStyles.Bold;
            lText.alignment = TextAlignmentOptions.Center;
            lText.color = def.glowColor;
            lText.text = def.label;

            float delay = i * 0.2f;
            cRect.DOAnchorPosY(10f, 1.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetDelay(delay);
        }
    }

    private void CreateStageSceneHeader(Transform parent, string titleHtml)
    {
        var hObj = new GameObject("SceneHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
        hObj.transform.SetParent(parent, false);
        var hRect = hObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.5f, 0.95f);
        hRect.anchorMax = new Vector2(0.5f, 0.95f);
        hRect.pivot = new Vector2(0.5f, 1f);
        hRect.sizeDelta = new Vector2(900f, 45f);

        var tm = hObj.GetComponent<TextMeshProUGUI>();
        tm.font = fontAsset;
        tm.fontSize = 24f;
        tm.fontStyle = FontStyles.Bold;
        tm.alignment = TextAlignmentOptions.Center;
        tm.color = new Color(1f, 0.96f, 0.88f, 1f);
        tm.text = titleHtml;
    }

    // =========================================================================
    // 하단 시네마틱 나레이션 자막 바 (고급스러운 영화 자막 스타일)
    // =========================================================================
    private void BuildBottomNarrationBar(Transform parent)
    {
        var barObj = new GameObject("BottomNarrationBar", typeof(RectTransform), typeof(Image));
        barObj.transform.SetParent(parent, false);
        _bottomNarrationBar = barObj.GetComponent<RectTransform>();
        _bottomNarrationBar.anchorMin = new Vector2(0f, 0f);
        _bottomNarrationBar.anchorMax = new Vector2(1f, 0f);
        _bottomNarrationBar.pivot = new Vector2(0.5f, 0f);
        _bottomNarrationBar.offsetMin = new Vector2(44f, 18f);
        _bottomNarrationBar.offsetMax = new Vector2(-44f, 214f);

        var barImg = barObj.GetComponent<Image>();
        HDungeonUITheme.StylePanel(barImg, 1.2f);

        // 상단 헤더: 화자 & 에피소드 태그
        var headerObj = new GameObject("HeaderTag", typeof(RectTransform), typeof(TextMeshProUGUI));
        headerObj.transform.SetParent(barObj.transform, false);
        var hRect = headerObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0f, 1f);
        hRect.anchorMax = new Vector2(1f, 1f);
        hRect.pivot = new Vector2(0f, 1f);
        hRect.anchoredPosition = new Vector2(40f, -14f);
        hRect.sizeDelta = new Vector2(1000f, 28f);

        _narrationSpeakerTag = headerObj.GetComponent<TextMeshProUGUI>();
        _narrationSpeakerTag.font = fontAsset;
        _narrationSpeakerTag.fontSize = 17f;
        _narrationSpeakerTag.fontStyle = FontStyles.Bold;
        _narrationSpeakerTag.text = "<b><color=#FFB35C>◆ NARRATION</color></b>  <color=#D9BF8C>|  수습 기사 토마스</color>";

        // 페이지 도트 인디케이터
        var dotsObj = new GameObject("PageDots", typeof(RectTransform), typeof(TextMeshProUGUI));
        dotsObj.transform.SetParent(barObj.transform, false);
        var dRect = dotsObj.GetComponent<RectTransform>();
        dRect.anchorMin = new Vector2(1f, 1f);
        dRect.anchorMax = new Vector2(1f, 1f);
        dRect.pivot = new Vector2(1f, 1f);
        dRect.anchoredPosition = new Vector2(-40f, -14f);
        dRect.sizeDelta = new Vector2(300f, 28f);

        _pageDotsText = dotsObj.GetComponent<TextMeshProUGUI>();
        _pageDotsText.font = fontAsset;
        _pageDotsText.fontSize = 17f;
        _pageDotsText.alignment = TextAlignmentOptions.Right;
        _pageDotsText.color = new Color(0.85f, 0.72f, 0.35f, 0.9f);
        _pageDotsText.text = "● ○ ○ ○  [1 / 4]";

        // 나레이션 본문 자막 (중앙 배치)
        var textObj = new GameObject("NarrationSubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(barObj.transform, false);
        var tRect = textObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = new Vector2(45f, 20f);
        tRect.offsetMax = new Vector2(-260f, -44f);

        _narrationSubtitleText = textObj.GetComponent<TextMeshProUGUI>();
        _narrationSubtitleText.font = fontAsset;
        _narrationSubtitleText.fontSize = 22f;
        _narrationSubtitleText.enableAutoSizing = true;
        _narrationSubtitleText.fontSizeMax = 22f;
        _narrationSubtitleText.fontSizeMin = 17f;
        _narrationSubtitleText.lineSpacing = 9f;
        _narrationSubtitleText.alignment = TextAlignmentOptions.TopLeft;
        _narrationSubtitleText.color = HDungeonUITheme.TextBody;
        _narrationSubtitleText.richText = true;
        _narrationSubtitleText.text = "";

        // 우측 하단: 다음 버튼 (딸깍 햅틱 클릭 사운드 포함)
        var nextBtnObj = new GameObject("Btn_Next", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        nextBtnObj.transform.SetParent(barObj.transform, false);
        var nbRect = nextBtnObj.GetComponent<RectTransform>();
        nbRect.anchorMin = new Vector2(1f, 0f);
        nbRect.anchorMax = new Vector2(1f, 0f);
        nbRect.pivot = new Vector2(1f, 0f);
        nbRect.anchoredPosition = new Vector2(-32f, 22f);
        nbRect.sizeDelta = new Vector2(210f, 58f);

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
        _nextBtnText.color = new Color(1f, 0.96f, 0.82f, 1f);
        _nextBtnText.text = "다음 ▶";

        // 전체 화면 터치 시에도 다음 진행 지원 (자막 바 전체 클릭 가능)
        var fullTouchBtn = barObj.AddComponent<Button>();
        fullTouchBtn.transition = Selectable.Transition.None;
        fullTouchBtn.onClick.AddListener(OnNextButtonClicked);
    }

    private void BuildSkipButton(Transform parent)
    {
        var skipBtnObj = new GameObject("Btn_Skip", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        skipBtnObj.transform.SetParent(parent, false);
        var sbRect = skipBtnObj.GetComponent<RectTransform>();
        sbRect.anchorMin = new Vector2(1f, 1f);
        sbRect.anchorMax = new Vector2(1f, 1f);
        sbRect.pivot = new Vector2(1f, 1f);
        sbRect.anchoredPosition = new Vector2(-28f, -22f);
        sbRect.sizeDelta = new Vector2(160f, 50f);

        var sbImg = skipBtnObj.GetComponent<Image>();
        _skipButton = skipBtnObj.GetComponent<Button>();
        HDungeonUITheme.StyleButton(sbImg, HDungeonUITheme.ButtonStyle.Secondary, 1.4f);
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
        sText.alignment = TextAlignmentOptions.Center;
        sText.color = HDungeonUITheme.Gold;
        sText.text = "<b>건너뛰기 ▶▶</b>";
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

        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            nextPressed = true;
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
            _canvasGroup.DOFade(1f, 0.5f);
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

        // 2. 하단 나레이션 헤더 및 자막 갱신
        if (_narrationSpeakerTag != null)
        {
            _narrationSpeakerTag.text = $"<b><color=#FFB35C>◆ NARRATION</color></b>  <color=#D9BF8C>|  {slide.speaker}  ·  {slide.episodeTitle}</color>";
        }

        if (_nextBtnText != null)
        {
            if (index == Slides.Length - 1)
            {
                _nextBtnText.text = HClearRecordBoard.HasNickName ? "<b><color=#FFF4D0>던전 진입!</color></b>" : "<b><color=#FFF4D0>지휘관 등록  ></color></b>";
            }
            else
            {
                _nextBtnText.text = "<b><color=#FFF4D0>다음  ></color></b>";
            }
        }

        UpdatePageDots(index);

        // 3. 2막 심연 추락 시 강렬한 화면 셰이크 연출
        if (slide.triggerShake && _visualStageContainer != null)
        {
            _visualStageContainer.DOKill();
            _visualStageContainer.DOShakePosition(1.0f, strength: new Vector3(25f, 25f, 0f), vibrato: 24, randomness: 90, snapping: false, fadeOut: true);
        }

        // 4. 사운드 큐 (어울리지 않는 소리는 배제하고 적절한 큐만 재생)
        if (HSoundMng.I != null && !string.IsNullOrEmpty(slide.soundCue))
        {
            HSoundMng.PlayEffect(slide.soundCue);
        }

        // 5. 하단 나레이션 자막 타자기 효과 시작 (등록된 지휘관 닉네임 자동 반영)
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
        float charDelay = 0.016f;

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

        // 텍스트가 아직 타이핑 중이면 즉시 전체 노출
        if (_isTyping)
        {
            if (_typewriterRoutine != null) StopCoroutine(_typewriterRoutine);
            if (_narrationSubtitleText != null)
                _narrationSubtitleText.maxVisibleCharacters = int.MaxValue;
            _isTyping = false;
            return;
        }

        // 다음 슬라이드로 진행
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
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < Slides.Length; i++)
        {
            if (i == currentIndex)
                sb.Append("<color=#FBBF24>●</color> ");
            else
                sb.Append("<color=#5A4A38>○</color> ");
        }
        sb.Append($"  <color=#A8977E>[{currentIndex + 1} / {Slides.Length}]</color>");
        _pageDotsText.text = sb.ToString();
    }

    private void FinishCutscene()
    {
        if (!_isPlaying) return;
        _isPlaying = false;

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
