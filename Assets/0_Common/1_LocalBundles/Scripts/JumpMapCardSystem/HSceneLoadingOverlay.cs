using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 씬 전환 시 부드러운 페이드 인/아웃, 다크 판타지 비주얼, 프로그레스 바,
/// 그리고 유용한 던전 공략 팁을 제공하는 전역 비동기 로딩 화면 오버레이입니다.
/// DontDestroyOnLoad로 유지되며 HSceneLoadingOverlay.LoadScene("씬이름")으로 간편하게 호출할 수 있습니다.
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
    private TextMeshProUGUI _progressText;
    private TextMeshProUGUI _tipText;
    private RectTransform _spinnerRect;
    private bool _isLoading;

    private readonly string[] _gameplayTips = new string[]
    {
        "<b><color=#4ADE80>슬라임 발판</color></b>은 고탄성을 지녀 점프 높이가 대폭 증가합니다. 높은 고지대를 오를 때 활용하세요.",
        "<b><color=#F97316>고블린 발판</color></b>은 발판 위 화살표 방향으로 강력한 이동 가속을 부여합니다.",
        "<b><color=#38BDF8>사다리 등반</color></b>: 사다리에 접촉하면 W/S 키로 균형을 잡으며 안정적으로 오르내릴 수 있습니다.",
        "<b><color=#FCD34D>카드 특성 부여</color></b>: 화면 하단의 특성 카드를 목표 발판에 드래그하여 장애물을 공략하세요.",
        "<b><color=#EF4444>위험 지대</color></b>: 붉은 가시 발판과 화염 함정에 접촉하면 즉시 시작 지점으로 리스폰됩니다.",
        "<b><color=#A78BFA>시점 제어</color></b>: 마우스 우클릭 드래그로 쿼터뷰 카메라 각도를 자유롭게 회전할 수 있습니다.",
        "<b><color=#FBBF24>빠른 재도전</color></b>: 진행이 꼬였을 때는 우상단 버튼 또는 <b>R 키</b>를 눌러 즉시 다시 도전할 수 있습니다.",
        "<b><color=#EC4899>타이틀 나가기</color></b>: <b>ESC 키</b>를 누르면 언제든지 로비/타이틀로 나갈 수 있습니다."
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

    /// <summary>
    /// 전역 어디서나 비동기 씬 로딩을 시작할 수 있는 정적 호출 메서드입니다.
    /// </summary>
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

        // 2. Background Panel (Dark Fantasy / Dungeon Stone)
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
            bgImg.color = new Color(0.12f, 0.13f, 0.16f, 1f);
        }
        else
        {
            bgImg.color = new Color(0.07f, 0.08f, 0.10f, 1f);
        }

        // Vignette Overlay (Gives depth and focus to center)
        GameObject vigObj = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
        vigObj.transform.SetParent(bgObj.transform, false);
        var vigRect = vigObj.GetComponent<RectTransform>();
        vigRect.anchorMin = Vector2.zero;
        vigRect.anchorMax = Vector2.one;
        vigRect.offsetMin = Vector2.zero;
        vigRect.offsetMax = Vector2.zero;
        var vigImg = vigObj.GetComponent<Image>();
        vigImg.color = new Color(0.02f, 0.02f, 0.04f, 0.65f);

        // Soft Torch Glow
        GameObject glowObj = new GameObject("TorchGlow", typeof(RectTransform), typeof(Image));
        glowObj.transform.SetParent(bgObj.transform, false);
        var gRect = glowObj.GetComponent<RectTransform>();
        gRect.anchorMin = new Vector2(0.5f, 0.5f);
        gRect.anchorMax = new Vector2(0.5f, 0.5f);
        gRect.pivot = new Vector2(0.5f, 0.5f);
        gRect.anchoredPosition = new Vector2(0f, 50f);
        gRect.sizeDelta = new Vector2(900f, 600f);
        var gImg = glowObj.GetComponent<Image>();
        var torchSprite = Resources.Load<Sprite>("T_TorchGlow");
        if (torchSprite != null)
        {
            gImg.sprite = torchSprite;
            gImg.color = new Color(1.0f, 0.55f, 0.15f, 0.18f);
        }
        else
        {
            gImg.color = new Color(1.0f, 0.55f, 0.15f, 0.06f);
        }

        // 3. Center Title & Spinner Section
        GameObject centerContainer = new GameObject("CenterContainer", typeof(RectTransform));
        centerContainer.transform.SetParent(transform, false);
        var ccRect = centerContainer.GetComponent<RectTransform>();
        ccRect.anchorMin = new Vector2(0.5f, 0.5f);
        ccRect.anchorMax = new Vector2(0.5f, 0.5f);
        ccRect.pivot = new Vector2(0.5f, 0.5f);
        ccRect.anchoredPosition = new Vector2(0f, 60f);
        ccRect.sizeDelta = new Vector2(800f, 300f);

        // Animated Spinner / Rune
        GameObject spinnerObj = new GameObject("RuneSpinner", typeof(RectTransform), typeof(Image));
        spinnerObj.transform.SetParent(centerContainer.transform, false);
        _spinnerRect = spinnerObj.GetComponent<RectTransform>();
        _spinnerRect.anchorMin = new Vector2(0.5f, 0.72f);
        _spinnerRect.anchorMax = new Vector2(0.5f, 0.72f);
        _spinnerRect.pivot = new Vector2(0.5f, 0.5f);
        _spinnerRect.sizeDelta = new Vector2(84f, 84f);
        var spImg = spinnerObj.GetComponent<Image>();
        var runeSprite = Resources.Load<Sprite>("UI/icon_jump_action") ?? Resources.Load<Sprite>("UI/btn_control_knob");
        if (runeSprite != null)
        {
            spImg.sprite = runeSprite;
            spImg.color = new Color(1.0f, 0.82f, 0.35f, 0.95f);
        }
        else
        {
            spImg.color = new Color(1.0f, 0.75f, 0.25f, 0.85f);
        }

        // Game Logo / Title
        GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(centerContainer.transform, false);
        var tRect = titleObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0f, 0.28f);
        tRect.anchorMax = new Vector2(1f, 0.58f);
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;
        var tText = titleObj.GetComponent<TextMeshProUGUI>();
        tText.text = "<b><color=#F59E0B>TRAIT</color><color=#F8FAFC>FALL</color></b>";
        tText.fontSize = 58f;
        tText.characterSpacing = 4f;
        tText.alignment = TextAlignmentOptions.Center;
        if (fontAsset != null) tText.font = fontAsset;

        // Subtitle
        GameObject subObj = new GameObject("SubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        subObj.transform.SetParent(centerContainer.transform, false);
        var subRect = subObj.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0f, 0.05f);
        subRect.anchorMax = new Vector2(1f, 0.28f);
        subRect.offsetMin = Vector2.zero;
        subRect.offsetMax = Vector2.zero;
        var sText = subObj.GetComponent<TextMeshProUGUI>();
        sText.text = "지 하   미 궁   탈 출 기";
        sText.fontSize = 17f;
        sText.characterSpacing = 3f;
        sText.alignment = TextAlignmentOptions.Center;
        sText.color = new Color(0.80f, 0.72f, 0.60f, 0.85f);
        if (fontAsset != null) sText.font = fontAsset;

        // 4. Bottom Loading Bar & Tip Section
        GameObject bottomContainer = new GameObject("BottomContainer", typeof(RectTransform));
        bottomContainer.transform.SetParent(transform, false);
        var bcRect = bottomContainer.GetComponent<RectTransform>();
        bcRect.anchorMin = new Vector2(0.5f, 0f);
        bcRect.anchorMax = new Vector2(0.5f, 0f);
        bcRect.pivot = new Vector2(0.5f, 0f);
        bcRect.anchoredPosition = new Vector2(0f, 60f);
        bcRect.sizeDelta = new Vector2(960f, 160f);

        // Progress Bar Frame
        GameObject barBgObj = new GameObject("ProgressBarBG", typeof(RectTransform), typeof(Image));
        barBgObj.transform.SetParent(bottomContainer.transform, false);
        var barBgRect = barBgObj.GetComponent<RectTransform>();
        barBgRect.anchorMin = new Vector2(0.5f, 0.65f);
        barBgRect.anchorMax = new Vector2(0.5f, 0.65f);
        barBgRect.pivot = new Vector2(0.5f, 0.5f);
        barBgRect.sizeDelta = new Vector2(880f, 22f);
        var barBgImg = barBgObj.GetComponent<Image>();
        barBgImg.color = new Color(0.10f, 0.11f, 0.15f, 0.95f);

        // Border Frame for Bar
        GameObject barBorderObj = new GameObject("Border", typeof(RectTransform), typeof(Image));
        barBorderObj.transform.SetParent(barBgObj.transform, false);
        var bbRect = barBorderObj.GetComponent<RectTransform>();
        bbRect.anchorMin = Vector2.zero;
        bbRect.anchorMax = Vector2.one;
        bbRect.offsetMin = new Vector2(-2f, -2f);
        bbRect.offsetMax = new Vector2(2f, 2f);
        var bbImg = barBorderObj.GetComponent<Image>();
        bbImg.color = new Color(0.65f, 0.50f, 0.30f, 0.75f);
        barBorderObj.transform.SetAsFirstSibling();

        // Progress Fill
        GameObject fillObj = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(barBgObj.transform, false);
        var fRect = fillObj.GetComponent<RectTransform>();
        fRect.anchorMin = Vector2.zero;
        fRect.anchorMax = Vector2.one;
        fRect.offsetMin = new Vector2(2f, 2f);
        fRect.offsetMax = new Vector2(-2f, -2f);
        _progressBarFill = fillObj.GetComponent<Image>();
        _progressBarFill.color = new Color(0.98f, 0.68f, 0.22f, 1f);
        _progressBarFill.type = Image.Type.Filled;
        _progressBarFill.fillMethod = Image.FillMethod.Horizontal;
        _progressBarFill.fillOrigin = 0;
        _progressBarFill.fillAmount = 0f;

        // Progress Text ("로딩 중... 45%")
        GameObject progTextObj = new GameObject("ProgressText", typeof(RectTransform), typeof(TextMeshProUGUI));
        progTextObj.transform.SetParent(bottomContainer.transform, false);
        var ptRect = progTextObj.GetComponent<RectTransform>();
        ptRect.anchorMin = new Vector2(0.5f, 0.85f);
        ptRect.anchorMax = new Vector2(0.5f, 0.85f);
        ptRect.pivot = new Vector2(0.5f, 0.5f);
        ptRect.sizeDelta = new Vector2(500f, 32f);
        _progressText = progTextObj.GetComponent<TextMeshProUGUI>();
        _progressText.text = "미궁으로 진입 중... 0%";
        _progressText.fontSize = 17f;
        _progressText.fontStyle = FontStyles.Bold;
        _progressText.alignment = TextAlignmentOptions.Center;
        _progressText.color = new Color(1.0f, 0.90f, 0.65f, 0.95f);
        if (fontAsset != null) _progressText.font = fontAsset;

        // Tip Panel Container
        GameObject tipContainer = new GameObject("TipContainer", typeof(RectTransform));
        tipContainer.transform.SetParent(bottomContainer.transform, false);
        var tcRect = tipContainer.GetComponent<RectTransform>();
        tcRect.anchorMin = new Vector2(0.5f, 0.20f);
        tcRect.anchorMax = new Vector2(0.5f, 0.20f);
        tcRect.pivot = new Vector2(0.5f, 0.5f);
        tcRect.sizeDelta = new Vector2(920f, 44f);

        GameObject tipTextObj = new GameObject("TipText", typeof(RectTransform), typeof(TextMeshProUGUI));
        tipTextObj.transform.SetParent(tipContainer.transform, false);
        var ttRect = tipTextObj.GetComponent<RectTransform>();
        ttRect.anchorMin = Vector2.zero;
        ttRect.anchorMax = Vector2.one;
        ttRect.offsetMin = Vector2.zero;
        ttRect.offsetMax = Vector2.zero;
        _tipText = tipTextObj.GetComponent<TextMeshProUGUI>();
        _tipText.fontSize = 15f;
        _tipText.alignment = TextAlignmentOptions.Center;
        _tipText.color = new Color(0.88f, 0.82f, 0.72f, 0.90f);
        if (fontAsset != null) _tipText.font = fontAsset;
    }

    private void PickRandomTip(string customTip)
    {
        if (!string.IsNullOrEmpty(customTip))
        {
            _tipText.text = $"<b><color=#F59E0B>[안내]</color></b> {customTip}";
            return;
        }

        if (_tipText != null && _gameplayTips != null && _gameplayTips.Length > 0)
        {
            int randIndex = Random.Range(0, _gameplayTips.Length);
            _tipText.text = $"<b><color=#F59E0B>[TIP]</color></b> {_gameplayTips[randIndex]}";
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

        PickRandomTip(customTip);
        if (_progressBarFill != null) _progressBarFill.fillAmount = 0f;
        if (_progressText != null) _progressText.text = "미궁으로 진입 중... 0%";

        // 1. 부드러운 페이드 인 (0.22초)
        float elapsed = 0f;
        float inDuration = 0.22f;
        while (elapsed < inDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / inDuration);
            if (_canvasGroup != null) _canvasGroup.alpha = Mathf.SmoothStep(0f, 1f, t);
            UpdateSpinner();
            yield return null;
        }
        if (_canvasGroup != null) _canvasGroup.alpha = 1f;

        // 2. 비동기 씬 로딩 시작
        AsyncOperation async = SceneManager.LoadSceneAsync(sceneName);
        if (async == null)
        {
            Debug.LogError($"[HSceneLoadingOverlay] Failed to load scene '{sceneName}'");
            yield break;
        }

        async.allowSceneActivation = false;

        float visualProgress = 0f;
        float minTimer = 0f;
        float minDuration = 0.55f; // 너무 순식간에 깜빡이지 않도록 최소 연출 시간 확보

        while (!async.isDone)
        {
            minTimer += Time.unscaledDeltaTime;

            // async.progress는 0.0 ~ 0.9까지 채워지며, 0.9는 로딩 완료 대기 상태
            float targetProgress = Mathf.Clamp01(async.progress / 0.9f);
            visualProgress = Mathf.MoveTowards(visualProgress, targetProgress, Time.unscaledDeltaTime * 1.6f);

            if (_progressBarFill != null) _progressBarFill.fillAmount = visualProgress;
            if (_progressText != null)
            {
                int percent = Mathf.RoundToInt(visualProgress * 100f);
                string sceneAction = sceneName.Contains("Lobby") || sceneName.Contains("Login") ? "타이틀로 이동 중..." : "미궁 진입 중...";
                _progressText.text = $"{sceneAction} {percent}%";
            }

            UpdateSpinner();

            // 백그라운드 로딩이 끝나고, 진행바가 100%에 도달했으며 최소 노출 시간을 충족했을 때 씬 활성화
            if (async.progress >= 0.9f && visualProgress >= 0.99f && minTimer >= minDuration)
            {
                visualProgress = 1f;
                if (_progressBarFill != null) _progressBarFill.fillAmount = 1f;
                if (_progressText != null) _progressText.text = "완료!";
                async.allowSceneActivation = true;
            }

            yield return null;
        }

        // 새 씬이 로드된 후 1프레임 대기
        yield return null;

        // 3. 부드러운 페이드 아웃 (0.32초)
        elapsed = 0f;
        float outDuration = 0.32f;
        while (elapsed < outDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / outDuration);
            if (_canvasGroup != null) _canvasGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
            UpdateSpinner();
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

    private void UpdateSpinner()
    {
        if (_spinnerRect != null)
        {
            _spinnerRect.Rotate(0f, 0f, -180f * Time.unscaledDeltaTime);
        }
    }
}
