using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// FigCraft 디자인 시스템(Screen_Loading)을 기반으로 구현된 AAA급 고품질 비동기 로딩 화면 오버레이입니다.
/// 중앙 피처 카드, 골드 룬 엠블럼, 캡슐형 TIP 박스, 헤드 스파크가 포함된 정밀 프로그레스 바를 제공합니다.
/// </summary>
public class HSceneLoadingOverlay : MonoBehaviour
{
    private static HSceneLoadingOverlay _instance;
    public static HSceneLoadingOverlay Instance
    {
        get
        {
            if (_instance == null)
            {
                var existing = FindFirstObjectByType<HSceneLoadingOverlay>();
                if (existing != null)
                {
                    _instance = existing;
                }
                else
                {
                    var go = new GameObject("[HSceneLoadingOverlay]");
                    _instance = go.AddComponent<HSceneLoadingOverlay>();
                    DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
    }

    [Header("[폰트 설정]")]
    public TMP_FontAsset fontAsset;

    private Canvas _canvas;
    private CanvasGroup _canvasGroup;
    private Image _progressBarFill;
    private RectTransform _progressBarTrackRect;
    private RectTransform _sparkRect;
    private TextMeshProUGUI _actionText;
    private TextMeshProUGUI _percentText;
    private TextMeshProUGUI _tipContentText;
    private RectTransform _runeSpinnerRect;
    private bool _isLoading;

    private readonly string[] _gameplayTips = new string[]
    {
        "슬라임 발판은 탄성이 높아 점프 높이가 대폭 증가합니다. 높은 고지대를 오를 때 활용하세요.",
        "고블린 발판의 화살표 방향을 확인하여 강력한 전방 가속 이동을 활용하세요.",
        "사다리에 접촉하면 W/S(상하) 키로 균형을 잡으며 안정적으로 오르내릴 수 있습니다.",
        "화면 하단의 특성 카드를 목표 발판에 드래그하여 까다로운 지형을 극복하세요.",
        "붉은 가시 발판과 화염 함정에 접촉하면 즉시 이전 체크포인트로 리스폰됩니다.",
        "마우스 우클릭 드래그로 쿼터뷰 카메라 각도를 자유롭게 회전할 수 있습니다.",
        "진행이 꼬였을 때는 우상단 버튼 또는 R 키를 눌러 즉시 다시 도전할 수 있습니다.",
        "ESC 키를 누르면 언제든지 로비/타이틀로 복귀할 수 있습니다."
    };

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);

        EnsureKoreanFont();
        BuildLoadingUI();
    }

    public static void LoadScene(string sceneName, string customTip = null)
    {
        Instance.StartLoading(sceneName, customTip);
    }

    public void StartLoading(string sceneName, string customTip = null)
    {
        if (_isLoading) return;
        StartCoroutine(LoadSceneRoutine(sceneName, customTip));
    }

    public void EnsureKoreanFont()
    {
        if (fontAsset == null || fontAsset.name.Contains("Maplestory"))
        {
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (fontAsset == null)
            {
                fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
            }
        }
    }

    private void BuildLoadingUI()
    {
        // 1. Root Canvas
        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 9999;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();

        _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        _canvasGroup.alpha = 0f;
        _canvasGroup.blocksRaycasts = false;
        _canvas.enabled = false;

        // 2. Background Base Image
        GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(transform, false);
        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        var bgImg = bgObj.GetComponent<Image>();
        var bgSprite = Resources.Load<Sprite>("UI/bg_dungeon_title") ?? Resources.Load<Sprite>("T_DungeonStone");
        if (bgSprite != null)
        {
            bgImg.sprite = bgSprite;
            bgImg.color = new Color(0.10f, 0.12f, 0.16f, 1f);
        }
        else
        {
            bgImg.color = new Color(0.06f, 0.08f, 0.12f, 1f);
        }

        // Vignette Dark Gradient Overlay (#070A12DE)
        GameObject vigObj = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
        vigObj.transform.SetParent(bgObj.transform, false);
        var vigRect = vigObj.GetComponent<RectTransform>();
        vigRect.anchorMin = Vector2.zero;
        vigRect.anchorMax = Vector2.one;
        vigRect.offsetMin = Vector2.zero;
        vigRect.offsetMax = Vector2.zero;
        var vigImg = vigObj.GetComponent<Image>();
        vigImg.color = new Color(0.03f, 0.04f, 0.07f, 0.88f);

        // Ambient Torch Glow in Center
        GameObject glowObj = new GameObject("TorchGlow", typeof(RectTransform), typeof(Image));
        glowObj.transform.SetParent(bgObj.transform, false);
        var gRect = glowObj.GetComponent<RectTransform>();
        gRect.anchorMin = new Vector2(0.5f, 0.5f);
        gRect.anchorMax = new Vector2(0.5f, 0.5f);
        gRect.pivot = new Vector2(0.5f, 0.5f);
        gRect.anchoredPosition = new Vector2(0f, 60f);
        gRect.sizeDelta = new Vector2(850f, 550f);
        var gImg = glowObj.GetComponent<Image>();
        var torchSprite = Resources.Load<Sprite>("T_TorchGlow");
        if (torchSprite != null) { gImg.sprite = torchSprite; gImg.color = new Color(1.0f, 0.60f, 0.18f, 0.16f); }
        else { gImg.color = new Color(1.0f, 0.60f, 0.18f, 0.05f); }

        // 3. FigCraft Center Feature Card (id 249: Center_Card)
        GameObject centerCardObj = new GameObject("Center_Card", typeof(RectTransform), typeof(Image));
        centerCardObj.transform.SetParent(transform, false);
        var ccRect = centerCardObj.GetComponent<RectTransform>();
        ccRect.anchorMin = new Vector2(0.5f, 0.5f);
        ccRect.anchorMax = new Vector2(0.5f, 0.5f);
        ccRect.pivot = new Vector2(0.5f, 0.5f);
        ccRect.anchoredPosition = new Vector2(0f, 75f);
        ccRect.sizeDelta = new Vector2(580f, 270f);
        var ccImg = centerCardObj.GetComponent<Image>();
        ccImg.color = new Color(0.06f, 0.09f, 0.14f, 0.95f);

        // Center Card Outer Gold/Bronze Border
        var borderObj = new GameObject("Border", typeof(RectTransform), typeof(Image));
        borderObj.transform.SetParent(centerCardObj.transform, false);
        var bRect = borderObj.GetComponent<RectTransform>();
        bRect.anchorMin = Vector2.zero;
        bRect.anchorMax = Vector2.one;
        bRect.offsetMin = new Vector2(-1.5f, -1.5f);
        bRect.offsetMax = new Vector2(1.5f, 1.5f);
        var bImg = borderObj.GetComponent<Image>();
        bImg.color = new Color(0.96f, 0.62f, 0.04f, 0.38f);
        borderObj.transform.SetAsFirstSibling();

        // Top Accent Line
        var accentObj = new GameObject("Top_Accent", typeof(RectTransform), typeof(Image));
        accentObj.transform.SetParent(centerCardObj.transform, false);
        var aRect = accentObj.GetComponent<RectTransform>();
        aRect.anchorMin = new Vector2(0.08f, 1f);
        aRect.anchorMax = new Vector2(0.92f, 1f);
        aRect.pivot = new Vector2(0.5f, 1f);
        aRect.anchoredPosition = Vector2.zero;
        aRect.sizeDelta = new Vector2(0f, 3.5f);
        var aImg = accentObj.GetComponent<Image>();
        aImg.color = new Color(0.96f, 0.65f, 0.12f, 0.95f);

        // Rotating Rune Circle & Emblem
        GameObject runeCircleObj = new GameObject("Rune_Circle", typeof(RectTransform), typeof(Image));
        runeCircleObj.transform.SetParent(centerCardObj.transform, false);
        var rcRect = runeCircleObj.GetComponent<RectTransform>();
        rcRect.anchorMin = new Vector2(0.5f, 0.77f);
        rcRect.anchorMax = new Vector2(0.5f, 0.77f);
        rcRect.pivot = new Vector2(0.5f, 0.5f);
        rcRect.sizeDelta = new Vector2(56f, 56f);
        var rcImg = runeCircleObj.GetComponent<Image>();
        rcImg.color = new Color(0.10f, 0.14f, 0.22f, 1f);

        // Rotating Diamond Rune inside
        GameObject runeSpinnerObj = new GameObject("Spinner_Rune", typeof(RectTransform), typeof(Image));
        runeSpinnerObj.transform.SetParent(runeCircleObj.transform, false);
        _runeSpinnerRect = runeSpinnerObj.GetComponent<RectTransform>();
        _runeSpinnerRect.anchorMin = new Vector2(0.5f, 0.5f);
        _runeSpinnerRect.anchorMax = new Vector2(0.5f, 0.5f);
        _runeSpinnerRect.pivot = new Vector2(0.5f, 0.5f);
        _runeSpinnerRect.sizeDelta = new Vector2(30f, 30f);
        var rsImg = runeSpinnerObj.GetComponent<Image>();
        var jumpIcon = Resources.Load<Sprite>("UI/icon_jump_action") ?? Resources.Load<Sprite>("UI/btn_control_knob");
        if (jumpIcon != null) rsImg.sprite = jumpIcon;
        rsImg.color = new Color(1.0f, 0.83f, 0.16f, 0.95f);

        // Main Title (TRAIT FALL)
        GameObject titleObj = new GameObject("Title_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(centerCardObj.transform, false);
        var tRect = titleObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0f, 0.38f);
        tRect.anchorMax = new Vector2(1f, 0.62f);
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;
        var tText = titleObj.GetComponent<TextMeshProUGUI>();
        tText.text = "<b><color=#FFD32A>TRAIT</color> <color=#F8FAFC>FALL</color></b>";
        tText.fontSize = 42f;
        tText.characterSpacing = 3f;
        tText.alignment = TextAlignmentOptions.Center;
        if (fontAsset != null) tText.font = fontAsset;

        // Subtitle (지하 미궁 탈출기)
        GameObject subObj = new GameObject("Subtitle_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        subObj.transform.SetParent(centerCardObj.transform, false);
        var sRect = subObj.GetComponent<RectTransform>();
        sRect.anchorMin = new Vector2(0f, 0.22f);
        sRect.anchorMax = new Vector2(1f, 0.36f);
        sRect.offsetMin = Vector2.zero;
        sRect.offsetMax = Vector2.zero;
        var sText = subObj.GetComponent<TextMeshProUGUI>();
        sText.text = "지 하   미 궁   탈 출 기";
        sText.fontSize = 15f;
        sText.characterSpacing = 4f;
        sText.alignment = TextAlignmentOptions.Center;
        sText.color = new Color(0.80f, 0.84f, 0.88f, 0.9f);
        if (fontAsset != null) sText.font = fontAsset;

        // Status Badge Capsule (ENTERING DUNGEON)
        GameObject badgeObj = new GameObject("Status_Badge", typeof(RectTransform), typeof(Image));
        badgeObj.transform.SetParent(centerCardObj.transform, false);
        var bdRect = badgeObj.GetComponent<RectTransform>();
        bdRect.anchorMin = new Vector2(0.5f, 0.11f);
        bdRect.anchorMax = new Vector2(0.5f, 0.11f);
        bdRect.pivot = new Vector2(0.5f, 0.5f);
        bdRect.sizeDelta = new Vector2(170f, 26f);
        var bdImg = badgeObj.GetComponent<Image>();
        bdImg.color = new Color(0.12f, 0.16f, 0.23f, 1f);

        GameObject badgeTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        badgeTextObj.transform.SetParent(badgeObj.transform, false);
        var btRect = badgeTextObj.GetComponent<RectTransform>();
        btRect.anchorMin = Vector2.zero;
        btRect.anchorMax = Vector2.one;
        btRect.offsetMin = Vector2.zero;
        btRect.offsetMax = Vector2.zero;
        var bt = badgeTextObj.GetComponent<TextMeshProUGUI>();
        bt.text = "ENTERING DUNGEON";
        bt.fontSize = 10.5f;
        bt.fontStyle = FontStyles.Bold;
        bt.characterSpacing = 1.5f;
        bt.alignment = TextAlignmentOptions.Center;
        bt.color = new Color(0.96f, 0.62f, 0.04f, 1f);
        if (fontAsset != null) bt.font = fontAsset;

        // 4. FigCraft Tip Container Panel (id 256: Tip_Container)
        GameObject tipContainerObj = new GameObject("Tip_Container", typeof(RectTransform), typeof(Image));
        tipContainerObj.transform.SetParent(transform, false);
        var tcRect = tipContainerObj.GetComponent<RectTransform>();
        tcRect.anchorMin = new Vector2(0.5f, 0f);
        tcRect.anchorMax = new Vector2(0.5f, 0f);
        tcRect.pivot = new Vector2(0.5f, 0f);
        tcRect.anchoredPosition = new Vector2(0f, 175f);
        tcRect.sizeDelta = new Vector2(960f, 64f);
        var tcImg = tipContainerObj.GetComponent<Image>();
        tcImg.color = new Color(0.07f, 0.10f, 0.15f, 0.95f);

        // Tip Container Border (#253348)
        var tcBorder = new GameObject("Border", typeof(RectTransform), typeof(Image));
        tcBorder.transform.SetParent(tipContainerObj.transform, false);
        var tcbRect = tcBorder.GetComponent<RectTransform>();
        tcbRect.anchorMin = Vector2.zero;
        tcbRect.anchorMax = Vector2.one;
        tcbRect.offsetMin = new Vector2(-1f, -1f);
        tcbRect.offsetMax = new Vector2(1f, 1f);
        var tcbImg = tcBorder.GetComponent<Image>();
        tcbImg.color = new Color(0.15f, 0.20f, 0.28f, 0.8f);
        tcBorder.transform.SetAsFirstSibling();

        // Tip Tag Badge ([TIP])
        GameObject tipTagObj = new GameObject("Tip_Tag", typeof(RectTransform), typeof(Image));
        tipTagObj.transform.SetParent(tipContainerObj.transform, false);
        var ttRect = tipTagObj.GetComponent<RectTransform>();
        ttRect.anchorMin = new Vector2(0f, 0.5f);
        ttRect.anchorMax = new Vector2(0f, 0.5f);
        ttRect.pivot = new Vector2(0f, 0.5f);
        ttRect.anchoredPosition = new Vector2(18f, 0f);
        ttRect.sizeDelta = new Vector2(62f, 28f);
        var ttImg = tipTagObj.GetComponent<Image>();
        ttImg.color = new Color(0.96f, 0.62f, 0.04f, 0.18f);

        GameObject tipTagTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tipTagTextObj.transform.SetParent(tipTagObj.transform, false);
        var tttRect = tipTagTextObj.GetComponent<RectTransform>();
        tttRect.anchorMin = Vector2.zero;
        tttRect.anchorMax = Vector2.one;
        tttRect.offsetMin = Vector2.zero;
        tttRect.offsetMax = Vector2.zero;
        var ttt = tipTagTextObj.GetComponent<TextMeshProUGUI>();
        ttt.text = "TIP";
        ttt.fontSize = 12f;
        ttt.fontStyle = FontStyles.Bold;
        ttt.alignment = TextAlignmentOptions.Center;
        ttt.color = new Color(0.96f, 0.62f, 0.04f, 1f);
        if (fontAsset != null) ttt.font = fontAsset;

        // Tip Content Text
        GameObject tipContentObj = new GameObject("Tip_Content", typeof(RectTransform), typeof(TextMeshProUGUI));
        tipContentObj.transform.SetParent(tipContainerObj.transform, false);
        var tcoRect = tipContentObj.GetComponent<RectTransform>();
        tcoRect.anchorMin = new Vector2(0f, 0f);
        tcoRect.anchorMax = new Vector2(1f, 1f);
        tcoRect.offsetMin = new Vector2(92f, 0f);
        tcoRect.offsetMax = new Vector2(-18f, 0f);
        _tipContentText = tipContentObj.GetComponent<TextMeshProUGUI>();
        _tipContentText.fontSize = 14f;
        _tipContentText.alignment = TextAlignmentOptions.MidlineLeft;
        _tipContentText.color = new Color(0.88f, 0.91f, 0.94f, 0.95f);
        if (fontAsset != null) _tipContentText.font = fontAsset;

        // 5. FigCraft Progress Section (id 260: Progress_Section)
        GameObject progSectionObj = new GameObject("Progress_Section", typeof(RectTransform));
        progSectionObj.transform.SetParent(transform, false);
        var psRect = progSectionObj.GetComponent<RectTransform>();
        psRect.anchorMin = new Vector2(0.5f, 0f);
        psRect.anchorMax = new Vector2(0.5f, 0f);
        psRect.pivot = new Vector2(0.5f, 0f);
        psRect.anchoredPosition = new Vector2(0f, 75f);
        psRect.sizeDelta = new Vector2(960f, 75f);

        // Action Label ("미궁으로 진입 중...")
        GameObject actionTextObj = new GameObject("Loading_Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        actionTextObj.transform.SetParent(progSectionObj.transform, false);
        var actRect = actionTextObj.GetComponent<RectTransform>();
        actRect.anchorMin = new Vector2(0f, 1f);
        actRect.anchorMax = new Vector2(0.5f, 1f);
        actRect.pivot = new Vector2(0f, 1f);
        actRect.anchoredPosition = new Vector2(0f, 0f);
        actRect.sizeDelta = new Vector2(400f, 24f);
        _actionText = actionTextObj.GetComponent<TextMeshProUGUI>();
        _actionText.text = "미궁으로 진입 중...";
        _actionText.fontSize = 15f;
        _actionText.color = new Color(0.60f, 0.65f, 0.72f, 0.95f);
        if (fontAsset != null) _actionText.font = fontAsset;

        // Percent Label ("78%")
        GameObject percentTextObj = new GameObject("Percent_Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        percentTextObj.transform.SetParent(progSectionObj.transform, false);
        var pctRect = percentTextObj.GetComponent<RectTransform>();
        pctRect.anchorMin = new Vector2(0.5f, 1f);
        pctRect.anchorMax = new Vector2(1f, 1f);
        pctRect.pivot = new Vector2(1f, 1f);
        pctRect.anchoredPosition = new Vector2(0f, 0f);
        pctRect.sizeDelta = new Vector2(400f, 24f);
        _percentText = percentTextObj.GetComponent<TextMeshProUGUI>();
        _percentText.text = "0%";
        _percentText.fontSize = 16f;
        _percentText.fontStyle = FontStyles.Bold;
        _percentText.alignment = TextAlignmentOptions.Right;
        _percentText.color = new Color(1.0f, 0.83f, 0.16f, 1f);
        if (fontAsset != null) _percentText.font = fontAsset;

        // Bar Track (#0E131E)
        GameObject barTrackObj = new GameObject("Bar_Track", typeof(RectTransform), typeof(Image));
        barTrackObj.transform.SetParent(progSectionObj.transform, false);
        _progressBarTrackRect = barTrackObj.GetComponent<RectTransform>();
        _progressBarTrackRect.anchorMin = new Vector2(0f, 0f);
        _progressBarTrackRect.anchorMax = new Vector2(1f, 0f);
        _progressBarTrackRect.pivot = new Vector2(0.5f, 0f);
        _progressBarTrackRect.anchoredPosition = new Vector2(0f, 15f);
        _progressBarTrackRect.sizeDelta = new Vector2(0f, 16f);
        var btImg = barTrackObj.GetComponent<Image>();
        btImg.color = new Color(0.05f, 0.08f, 0.12f, 1f);

        // Track Border
        var trackBorder = new GameObject("Border", typeof(RectTransform), typeof(Image));
        trackBorder.transform.SetParent(barTrackObj.transform, false);
        var tbRect = trackBorder.GetComponent<RectTransform>();
        tbRect.anchorMin = Vector2.zero;
        tbRect.anchorMax = Vector2.one;
        tbRect.offsetMin = new Vector2(-1.5f, -1.5f);
        tbRect.offsetMax = new Vector2(1.5f, 1.5f);
        var tbImg = trackBorder.GetComponent<Image>();
        tbImg.color = new Color(0.14f, 0.19f, 0.27f, 0.8f);
        trackBorder.transform.SetAsFirstSibling();

        // Bar Fill (#FFD32A)
        GameObject fillObj = new GameObject("Bar_Fill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(barTrackObj.transform, false);
        var fRect = fillObj.GetComponent<RectTransform>();
        fRect.anchorMin = Vector2.zero;
        fRect.anchorMax = Vector2.one;
        fRect.offsetMin = Vector2.zero;
        fRect.offsetMax = Vector2.zero;
        _progressBarFill = fillObj.GetComponent<Image>();
        _progressBarFill.color = new Color(1.0f, 0.83f, 0.16f, 1f);
        _progressBarFill.type = Image.Type.Filled;
        _progressBarFill.fillMethod = Image.FillMethod.Horizontal;
        _progressBarFill.fillOrigin = 0;
        _progressBarFill.fillAmount = 0f;

        // Bar Head Spark (Glowing jewel on the progress head)
        GameObject sparkObj = new GameObject("Bar_Spark", typeof(RectTransform), typeof(Image));
        sparkObj.transform.SetParent(barTrackObj.transform, false);
        _sparkRect = sparkObj.GetComponent<RectTransform>();
        _sparkRect.anchorMin = new Vector2(0f, 0.5f);
        _sparkRect.anchorMax = new Vector2(0f, 0.5f);
        _sparkRect.pivot = new Vector2(0.5f, 0.5f);
        _sparkRect.anchoredPosition = Vector2.zero;
        _sparkRect.sizeDelta = new Vector2(18f, 18f);
        var spkImg = sparkObj.GetComponent<Image>();
        spkImg.color = new Color(1.0f, 0.97f, 0.76f, 1f);

        // 6. Footer Text
        GameObject footerObj = new GameObject("Footer_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        footerObj.transform.SetParent(transform, false);
        var ftRect = footerObj.GetComponent<RectTransform>();
        ftRect.anchorMin = new Vector2(0.5f, 0f);
        ftRect.anchorMax = new Vector2(0.5f, 0f);
        ftRect.pivot = new Vector2(0.5f, 0f);
        ftRect.anchoredPosition = new Vector2(0f, 22f);
        ftRect.sizeDelta = new Vector2(600f, 20f);
        var ft = footerObj.GetComponent<TextMeshProUGUI>();
        ft.text = "TRAITFALL v1.0.4  •  DUNGEON CHALLENGE";
        ft.fontSize = 11.5f;
        ft.characterSpacing = 2f;
        ft.alignment = TextAlignmentOptions.Center;
        ft.color = new Color(0.39f, 0.45f, 0.55f, 0.85f);
        if (fontAsset != null) ft.font = fontAsset;
    }

    private void PickRandomTip(string customTip)
    {
        if (_tipContentText == null) return;

        if (!string.IsNullOrEmpty(customTip))
        {
            _tipContentText.text = customTip;
            return;
        }

        if (_gameplayTips != null && _gameplayTips.Length > 0)
        {
            int randIndex = Random.Range(0, _gameplayTips.Length);
            _tipContentText.text = _gameplayTips[randIndex];
        }
    }

    private void UpdateProgress(float visualProgress, string actionTitle)
    {
        if (_progressBarFill != null)
            _progressBarFill.fillAmount = visualProgress;

        if (_progressBarTrackRect != null && _sparkRect != null)
        {
            float trackWidth = _progressBarTrackRect.rect.width;
            float sparkX = trackWidth * visualProgress;
            _sparkRect.anchoredPosition = new Vector2(sparkX, 0f);
            _sparkRect.gameObject.SetActive(visualProgress > 0.01f && visualProgress < 0.99f);
        }

        if (_percentText != null)
        {
            int pct = Mathf.RoundToInt(visualProgress * 100f);
            _percentText.text = $"{pct}%";
        }

        if (_actionText != null)
        {
            _actionText.text = actionTitle;
        }
    }

    private IEnumerator LoadSceneRoutine(string sceneName, string customTip)
    {
        _isLoading = true;
        EnsureKoreanFont();

        if (_canvas != null) _canvas.enabled = true;
        if (_canvasGroup != null)
        {
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.alpha = 0f;
        }

        string actionTitle = sceneName.Contains("Lobby") || sceneName.Contains("Login") ? "타이틀로 이동 중..." : "미궁으로 진입 중...";
        PickRandomTip(customTip);
        UpdateProgress(0f, actionTitle);

        // 1. Fade In (0.24초)
        float elapsed = 0f;
        float inDuration = 0.24f;
        while (elapsed < inDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / inDuration);
            if (_canvasGroup != null) _canvasGroup.alpha = Mathf.SmoothStep(0f, 1f, t);
            UpdateRuneSpinner();
            yield return null;
        }
        if (_canvasGroup != null) _canvasGroup.alpha = 1f;

        // 2. Async Load
        AsyncOperation async = SceneManager.LoadSceneAsync(sceneName);
        if (async == null)
        {
            Debug.LogError($"[HSceneLoadingOverlay] Failed to load scene '{sceneName}'");
            yield break;
        }

        async.allowSceneActivation = false;

        float visualProgress = 0f;
        float minTimer = 0f;
        float minDuration = 0.65f; // 프리미엄 로딩 경험을 위한 최적 노출 시간

        while (!async.isDone)
        {
            minTimer += Time.unscaledDeltaTime;

            float targetProgress = Mathf.Clamp01(async.progress / 0.9f);
            visualProgress = Mathf.MoveTowards(visualProgress, targetProgress, Time.unscaledDeltaTime * 1.5f);

            UpdateProgress(visualProgress, actionTitle);
            UpdateRuneSpinner();

            if (async.progress >= 0.9f && visualProgress >= 0.99f && minTimer >= minDuration)
            {
                visualProgress = 1f;
                UpdateProgress(1f, "도착 완료!");
                async.allowSceneActivation = true;
            }

            yield return null;
        }

        yield return null;

        // 3. Fade Out (0.35초)
        elapsed = 0f;
        float outDuration = 0.35f;
        while (elapsed < outDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / outDuration);
            if (_canvasGroup != null) _canvasGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
            UpdateRuneSpinner();
            yield return null;
        }

        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
        }

        if (_canvas != null) _canvas.enabled = false;
        _isLoading = false;
    }

    private void UpdateRuneSpinner()
    {
        if (_runeSpinnerRect != null)
        {
            _runeSpinnerRect.Rotate(0f, 0f, -220f * Time.unscaledDeltaTime);
        }
    }
}
