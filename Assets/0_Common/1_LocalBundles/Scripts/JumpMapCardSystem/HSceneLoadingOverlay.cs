using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 정갈하고 군더더기 없는 미니멀 비동기 로딩 화면 오버레이입니다.
/// 거추장스러운 장식이나 복잡한 박스들을 모두 배제하고,
/// 깊이감 있는 배경과 슬림한 프로그레스 바, 간결한 타이틀 및 퍼센트만으로 깔끔하게 표현합니다.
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
    private TextMeshProUGUI _loadingText;
    private bool _isLoading;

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
        BuildMinimalLoadingUI();
    }

    public static void LoadScene(string sceneName, string customTip = null)
    {
        Instance.StartLoading(sceneName);
    }

    public void StartLoading(string sceneName)
    {
        if (_isLoading) return;
        StartCoroutine(LoadSceneRoutine(sceneName));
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

    private void BuildMinimalLoadingUI()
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

        // 2. Pure, Clean Deep Dark Background (#0A0D14)
        GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(transform, false);
        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        var bgImg = bgObj.GetComponent<Image>();
        bgImg.color = new Color(0.04f, 0.05f, 0.08f, 1f);

        // 3. Center Minimalist Container (정갈한 중앙 그룹)
        GameObject centerObj = new GameObject("Center_MinimalGroup", typeof(RectTransform));
        centerObj.transform.SetParent(transform, false);
        var cRect = centerObj.GetComponent<RectTransform>();
        cRect.anchorMin = new Vector2(0.5f, 0.5f);
        cRect.anchorMax = new Vector2(0.5f, 0.5f);
        cRect.pivot = new Vector2(0.5f, 0.5f);
        cRect.anchoredPosition = new Vector2(0f, 0f);
        cRect.sizeDelta = new Vector2(400f, 120f);

        // Minimal Title ("TRAITFALL")
        GameObject titleObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(centerObj.transform, false);
        var tRect = titleObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0.5f, 1f);
        tRect.anchorMax = new Vector2(0.5f, 1f);
        tRect.pivot = new Vector2(0.5f, 1f);
        tRect.anchoredPosition = new Vector2(0f, 0f);
        tRect.sizeDelta = new Vector2(400f, 44f);

        var tText = titleObj.GetComponent<TextMeshProUGUI>();
        tText.text = "<b>TRAITFALL</b>";
        tText.fontSize = 32f;
        tText.characterSpacing = 6f;
        tText.alignment = TextAlignmentOptions.Center;
        tText.color = new Color(0.90f, 0.93f, 0.96f, 0.90f);
        if (fontAsset != null) tText.font = fontAsset;

        // Slim Progress Bar Track (두께 3.5px의 얇고 섬세한 바)
        GameObject trackObj = new GameObject("Bar_Track", typeof(RectTransform), typeof(Image));
        trackObj.transform.SetParent(centerObj.transform, false);
        var trackRect = trackObj.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0.5f, 0.42f);
        trackRect.anchorMax = new Vector2(0.5f, 0.42f);
        trackRect.pivot = new Vector2(0.5f, 0.5f);
        trackRect.anchoredPosition = Vector2.zero;
        trackRect.sizeDelta = new Vector2(300f, 3.5f);

        var trackImg = trackObj.GetComponent<Image>();
        trackImg.color = new Color(0.12f, 0.15f, 0.22f, 1f);

        // Slim Progress Bar Fill (골드 앰버)
        GameObject fillObj = new GameObject("Bar_Fill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(trackObj.transform, false);
        var fRect = fillObj.GetComponent<RectTransform>();
        fRect.anchorMin = Vector2.zero;
        fRect.anchorMax = Vector2.one;
        fRect.offsetMin = Vector2.zero;
        fRect.offsetMax = Vector2.zero;

        _progressBarFill = fillObj.GetComponent<Image>();
        _progressBarFill.color = new Color(0.96f, 0.65f, 0.15f, 1f);
        _progressBarFill.type = Image.Type.Filled;
        _progressBarFill.fillMethod = Image.FillMethod.Horizontal;
        _progressBarFill.fillOrigin = 0;
        _progressBarFill.fillAmount = 0f;

        // Simple Loading Text ("로딩 중... 70%")
        GameObject textObj = new GameObject("Loading_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(centerObj.transform, false);
        var txtRect = textObj.GetComponent<RectTransform>();
        txtRect.anchorMin = new Vector2(0.5f, 0f);
        txtRect.anchorMax = new Vector2(0.5f, 0f);
        txtRect.pivot = new Vector2(0.5f, 0f);
        txtRect.anchoredPosition = new Vector2(0f, 0f);
        txtRect.sizeDelta = new Vector2(400f, 26f);

        _loadingText = textObj.GetComponent<TextMeshProUGUI>();
        _loadingText.text = "로딩 중... 0%";
        _loadingText.fontSize = 13.5f;
        _loadingText.alignment = TextAlignmentOptions.Center;
        _loadingText.color = new Color(0.55f, 0.60f, 0.68f, 0.85f);
        if (fontAsset != null) _loadingText.font = fontAsset;
    }

    private void UpdateProgress(float visualProgress)
    {
        if (_progressBarFill != null)
            _progressBarFill.fillAmount = visualProgress;

        if (_loadingText != null)
        {
            int pct = Mathf.RoundToInt(visualProgress * 100f);
            _loadingText.text = $"로딩 중... {pct}%";
        }
    }

    private IEnumerator LoadSceneRoutine(string sceneName)
    {
        _isLoading = true;
        EnsureKoreanFont();

        if (_canvas != null) _canvas.enabled = true;
        if (_canvasGroup != null)
        {
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.alpha = 0f;
        }

        UpdateProgress(0f);

        // 1. 부드러운 페이드 인 (0.2초)
        float elapsed = 0f;
        float inDuration = 0.20f;
        while (elapsed < inDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / inDuration);
            if (_canvasGroup != null) _canvasGroup.alpha = Mathf.SmoothStep(0f, 1f, t);
            yield return null;
        }
        if (_canvasGroup != null) _canvasGroup.alpha = 1f;

        // 2. 비동기 씬 로드
        AsyncOperation async = SceneManager.LoadSceneAsync(sceneName);
        if (async == null)
        {
            Debug.LogError($"[HSceneLoadingOverlay] Failed to load scene '{sceneName}'");
            yield break;
        }

        async.allowSceneActivation = false;

        float visualProgress = 0f;
        float minTimer = 0f;
        float minDuration = 0.45f; // 과도하지 않은 간결한 최소 시간

        while (!async.isDone)
        {
            minTimer += Time.unscaledDeltaTime;

            float targetProgress = Mathf.Clamp01(async.progress / 0.9f);
            visualProgress = Mathf.MoveTowards(visualProgress, targetProgress, Time.unscaledDeltaTime * 1.8f);

            UpdateProgress(visualProgress);

            if (async.progress >= 0.9f && visualProgress >= 0.99f && minTimer >= minDuration)
            {
                visualProgress = 1f;
                UpdateProgress(1f);
                async.allowSceneActivation = true;
            }

            yield return null;
        }

        yield return null;

        // 3. 부드러운 페이드 아웃 (0.25초)
        elapsed = 0f;
        float outDuration = 0.25f;
        while (elapsed < outDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / outDuration);
            if (_canvasGroup != null) _canvasGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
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
}
