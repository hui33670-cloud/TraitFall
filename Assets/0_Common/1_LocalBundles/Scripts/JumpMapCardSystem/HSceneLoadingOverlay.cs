using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 품격 있는 다크 판타지 테마의 비동기 로딩 화면 오버레이입니다.
/// 좌측 영웅 기사와 우측 던전 수호자(골렘 보스)의 웅장한 대치 구도와 정돈된 슬림 프로그레스 바를 제공합니다.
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
                    if (Application.isPlaying) DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
    }

    [Header("[폰트 설정]")]
    public TMP_FontAsset fontAsset;
    public TMP_FontAsset headerFont;

    private Canvas _canvas;
    private CanvasGroup _canvasGroup;
    private RectTransform _progressBarFillRect;
    private TextMeshProUGUI _loadingText;
    private TextMeshProUGUI _tipText;
    private RectTransform _leftCharRect;
    private RectTransform _rightCharRect;
    private RectTransform _runnerRect;
    private Image _runnerImage;
    private Sprite[] _runnerFrames;
    private bool _isLoading;
    public bool IsLoading => _isLoading;
    public static bool IsLoadingActive => _instance != null && _instance._isLoading;

    private static readonly string[] DungeonTips = new string[]
    {
        "불 발판은 매우 뜨겁습니다. 밟으면 즉사하니 카드로 상태를 바꾸거나 피해 가세요!",
        "빙판길에서는 브레이크가 안 듣습니다. 미끄러지기 전에 타이밍을 맞춰 점프하세요.",
        "점프 카드를 바닥에 쓰면 높이 솟구칩니다. 천장에 부딪히지 않게 조심하세요.",
        "움직이는 블록에는 '감속' 특성을 부여해 천천히 다가오게 만들 수 있습니다.",
        "특성 카드는 터치 드래그로 원하는 발판 위에 올려놓아야 효과가 발동합니다.",
        "사다리에 가까이 접근하면 자동으로 붙잡고 오르내릴 수 있습니다.",
        "낙하 시 가장 최근에 안전하게 통과한 체크포인트에서 부활합니다.",
        "던전의 목표 지점은 황금빛으로 빛나는 결계문입니다. 침착하게 경로를 찾아보세요."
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

        EnsureFonts();
        BuildDungeonLoadingUI();
    }

    private void Update()
    {
        if (!_isLoading) return;

        // 양측 일러스트의 품격 있고 고요한 미세 호흡 (과도한 상하 흔들림 완전 배제)
        float t = Time.unscaledTime;
        float pulse = 1f + Mathf.Sin(t * 1.5f) * 0.006f;

        if (_leftCharRect != null)
        {
            _leftCharRect.localScale = new Vector3(pulse, pulse, 1f);
        }
        if (_rightCharRect != null)
        {
            _rightCharRect.localScale = new Vector3(pulse, pulse, 1f);
        }

        if (_runnerImage != null && _runnerFrames != null && _runnerFrames.Length > 0)
        {
            int frameIndex = Mathf.FloorToInt(t * 10f) % _runnerFrames.Length;
            if (_runnerFrames[frameIndex] != null)
            {
                _runnerImage.sprite = _runnerFrames[frameIndex];
            }
            if (_runnerRect != null)
            {
                _runnerRect.anchoredPosition = new Vector2(0f, -2f + Mathf.Abs(Mathf.Sin(t * 20f)) * 2f);
            }
        }
    }

    private void EnsureRunnerFrames()
    {
        if (_runnerFrames != null && _runnerFrames.Length == 4 && _runnerFrames[0] != null)
        {
            return;
        }

        _runnerFrames = new Sprite[4];
        for (int i = 0; i < 4; i++)
        {
            _runnerFrames[i] = Resources.Load<Sprite>($"UI/LoadingRunner/Loading_Runner_{i}");
        }
    }

    public static void LoadScene(string sceneName, string customTip = null)
    {
        Instance.StartLoading(sceneName, customTip);
    }

    public static void RunWithBriefLoading(System.Action onReload, string customTip = null, float holdDuration = 0.65f, string statusPrefix = "스테이지를 다시 준비하는 중...")
    {
        Instance.StartBriefLoading(onReload, customTip, holdDuration, statusPrefix);
    }

    public void StartLoading(string sceneName, string customTip = null)
    {
        if (_isLoading) return;
        StartCoroutine(LoadSceneRoutine(sceneName, customTip));
    }

    public void StartBriefLoading(System.Action onReload, string customTip = null, float holdDuration = 0.65f, string statusPrefix = "스테이지를 다시 준비하는 중...")
    {
        if (_isLoading) return;
        StartCoroutine(BriefLoadingRoutine(onReload, customTip, holdDuration, statusPrefix));
    }

    public void EnsureFonts()
    {
        if (fontAsset == null || fontAsset.name.Contains("Maplestory"))
        {
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (fontAsset == null)
            {
                fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
            }
        }

        if (headerFont == null)
        {
            headerFont = Resources.Load<TMP_FontAsset>("Fonts/Oswald_Bold_SDF");
            if (headerFont == null)
            {
                headerFont = fontAsset;
            }
        }
    }

    public void BuildDungeonLoadingUI()
    {
        EnsureFonts();

        // 기존 자식 정리
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var c = transform.GetChild(i);
            if (Application.isPlaying) Destroy(c.gameObject);
            else DestroyImmediate(c.gameObject);
        }

        // 1. Root Canvas
        _canvas = GetComponent<Canvas>();
        if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 9999;

        var scaler = GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        if (GetComponent<GraphicRaycaster>() == null)
            gameObject.AddComponent<GraphicRaycaster>();

        _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        _canvasGroup.alpha = 0f;
        _canvasGroup.blocksRaycasts = false;
        _canvas.enabled = false;

        // 2. 심연의 순수 블랙 배경 (#000000)
        GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(transform, false);
        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        var bgImg = bgObj.GetComponent<Image>();
        bgImg.color = Color.black;
        bgImg.raycastTarget = false;

        // 비네트 오버레이
        var vigSprite = Resources.Load<Sprite>("UI/tex_vignette_overlay");
        if (vigSprite != null)
        {
            GameObject vigObj = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
            vigObj.transform.SetParent(transform, false);
            var vigRect = vigObj.GetComponent<RectTransform>();
            vigRect.anchorMin = Vector2.zero;
            vigRect.anchorMax = Vector2.one;
            vigRect.offsetMin = Vector2.zero;
            vigRect.offsetMax = Vector2.zero;

            var vImg = vigObj.GetComponent<Image>();
            vImg.sprite = vigSprite;
            vImg.color = new Color(0f, 0f, 0f, 0.82f);
            vImg.raycastTarget = false;
        }

        // 노치 침범 방지용 SafeArea 컨테이너 (배경과 비네트는 전체 화면 유지, 일러스트/로딩바만 안전 영역 배치)
        GameObject safeObj = new GameObject("SafeAreaPanel", typeof(RectTransform), typeof(Crystal.SafeArea));
        safeObj.transform.SetParent(transform, false);
        var safeRect = safeObj.GetComponent<RectTransform>();
        safeRect.anchorMin = Vector2.zero;
        safeRect.anchorMax = Vector2.one;
        safeRect.offsetMin = Vector2.zero;
        safeRect.offsetMax = Vector2.zero;

        // 3. 좌측 영웅 기사 일러스트 (Hero Knight)
        _leftCharRect = CreateHeroIllustration(
            parent: safeObj.transform,
            name: "HeroKnight_Left",
            spritePath: "UI/Loading_Hero_Knight",
            isLeft: true,
            anchoredPos: new Vector2(30f, 0f),
            size: new Vector2(560f, 850f));

        // 4. 우측 던전 수호자 보스 일러스트 (Dungeon Guardian)
        _rightCharRect = CreateHeroIllustration(
            parent: safeObj.transform,
            name: "DungeonGuardian_Right",
            spritePath: "UI/Loading_Dungeon_Guardian",
            isLeft: false,
            anchoredPos: new Vector2(-30f, 0f),
            size: new Vector2(560f, 850f));

        // 5. 상단 헤더 타이틀 (은은하고 정갈한 던전 타이틀)
        CreateTopHeader(safeObj.transform);

        // 6. 하단 중앙 로딩 정보 HUD (팁, 슬림 프로그레스 바, 퍼센트)
        CreateBottomLoadingHUD(safeObj.transform);
    }

    private RectTransform CreateHeroIllustration(Transform parent, string name, string spritePath, bool isLeft, Vector2 anchoredPos, Vector2 size)
    {
        GameObject root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(parent, false);

        var rRect = root.GetComponent<RectTransform>();
        rRect.anchorMin = isLeft ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
        rRect.anchorMax = isLeft ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
        rRect.pivot = isLeft ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
        rRect.anchoredPosition = anchoredPos;
        rRect.sizeDelta = size;

        GameObject imgObj = new GameObject("Illustration", typeof(RectTransform), typeof(Image));
        imgObj.transform.SetParent(root.transform, false);
        var iRect = imgObj.GetComponent<RectTransform>();
        iRect.anchorMin = Vector2.zero;
        iRect.anchorMax = Vector2.one;
        iRect.offsetMin = Vector2.zero;
        iRect.offsetMax = Vector2.zero;

        var img = imgObj.GetComponent<Image>();
        var spr = Resources.Load<Sprite>(spritePath);
        if (spr != null) img.sprite = spr;
        img.preserveAspect = true;
        img.color = new Color(0.96f, 0.96f, 0.98f, 0.95f);
        img.raycastTarget = false;

        return rRect;
    }

    private void CreateTopHeader(Transform parent)
    {
        GameObject headerObj = new GameObject("HeaderGroup", typeof(RectTransform));
        headerObj.transform.SetParent(parent, false);
        var hRect = headerObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.5f, 1f);
        hRect.anchorMax = new Vector2(0.5f, 1f);
        hRect.pivot = new Vector2(0.5f, 1f);
        hRect.anchoredPosition = new Vector2(0f, -42f);
        hRect.sizeDelta = new Vector2(500f, 65f);

        // 타이틀
        GameObject titleObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(headerObj.transform, false);
        var tRect = titleObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0.5f, 1f);
        tRect.anchorMax = new Vector2(0.5f, 1f);
        tRect.pivot = new Vector2(0.5f, 1f);
        tRect.anchoredPosition = Vector2.zero;
        tRect.sizeDelta = new Vector2(500f, 36f);

        var tText = titleObj.GetComponent<TextMeshProUGUI>();
        tText.raycastTarget = false;
        tText.text = "<b><color=#F2F4F8>TRAIT FALL</color></b>";
        tText.fontSize = 28f;
        tText.characterSpacing = 10f;
        tText.alignment = TextAlignmentOptions.Center;
        if (headerFont != null) tText.font = headerFont;

        // 서브타이틀
        GameObject subObj = new GameObject("Subtitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        subObj.transform.SetParent(headerObj.transform, false);
        var sRect = subObj.GetComponent<RectTransform>();
        sRect.anchorMin = new Vector2(0.5f, 0f);
        sRect.anchorMax = new Vector2(0.5f, 0f);
        sRect.pivot = new Vector2(0.5f, 0f);
        sRect.anchoredPosition = new Vector2(0f, 4f);
        sRect.sizeDelta = new Vector2(500f, 20f);

        var sText = subObj.GetComponent<TextMeshProUGUI>();
        sText.raycastTarget = false;
        sText.text = "<color=#7E8594>THE RUNIC DUNGEON ABYSS</color>";
        sText.fontSize = 12f;
        sText.characterSpacing = 6f;
        sText.alignment = TextAlignmentOptions.Center;
        if (headerFont != null) sText.font = headerFont;
    }

    private void CreateBottomLoadingHUD(Transform parent)
    {
        GameObject hudObj = new GameObject("LoadingHUD", typeof(RectTransform));
        hudObj.transform.SetParent(parent, false);
        var hRect = hudObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.5f, 0f);
        hRect.anchorMax = new Vector2(0.5f, 0f);
        hRect.pivot = new Vector2(0.5f, 0f);
        hRect.anchoredPosition = new Vector2(0f, 42f);
        hRect.sizeDelta = new Vector2(720f, 148f);

        // 1. 던전 생존 팁 카드 (다크 옵시디언 카드)
        GameObject tipCardObj = new GameObject("TipCard", typeof(RectTransform), typeof(Image));
        tipCardObj.transform.SetParent(hudObj.transform, false);
        var tcRect = tipCardObj.GetComponent<RectTransform>();
        tcRect.anchorMin = new Vector2(0.5f, 1f);
        tcRect.anchorMax = new Vector2(0.5f, 1f);
        tcRect.pivot = new Vector2(0.5f, 1f);
        tcRect.anchoredPosition = new Vector2(0f, 0f);
        tcRect.sizeDelta = new Vector2(700f, 46f);

        var tcImg = tipCardObj.GetComponent<Image>();
        tcImg.sprite = null;
        tcImg.color = new Color(0.05f, 0.05f, 0.07f, 0.94f);
        tcImg.raycastTarget = false;
        var tcOutline = tipCardObj.AddComponent<Outline>();
        tcOutline.effectColor = new Color(0.20f, 0.22f, 0.27f, 0.80f);
        tcOutline.effectDistance = new Vector2(1f, -1f);

        // 팁 텍스트
        GameObject tipTextObj = new GameObject("TipText", typeof(RectTransform), typeof(TextMeshProUGUI));
        tipTextObj.transform.SetParent(tipCardObj.transform, false);
        var ttRect = tipTextObj.GetComponent<RectTransform>();
        ttRect.anchorMin = Vector2.zero;
        ttRect.anchorMax = Vector2.one;
        ttRect.offsetMin = new Vector2(16f, 0f);
        ttRect.offsetMax = new Vector2(-16f, 0f);

        _tipText = tipTextObj.GetComponent<TextMeshProUGUI>();
        _tipText.raycastTarget = false;
        _tipText.text = "<b><color=#94A3B8>TIP</color></b>   <color=#D8DEE9>불 발판은 매우 뜨겁습니다. 밟으면 즉사하니 피해 가세요!</color>";
        _tipText.fontSize = 14f;
        _tipText.characterSpacing = 0.5f;
        _tipText.alignment = TextAlignmentOptions.Center;
        if (fontAsset != null) _tipText.font = fontAsset;

        // 2. 프로그레스 바 트랙 (다크 슬레이트 트랙 + 스틸 실버 필 + 달리는 픽셀 용사)
        GameObject trackObj = new GameObject("ProgressBarTrack", typeof(RectTransform), typeof(Image));
        trackObj.transform.SetParent(hudObj.transform, false);
        var trRect = trackObj.GetComponent<RectTransform>();
        trRect.anchorMin = new Vector2(0.5f, 0f);
        trRect.anchorMax = new Vector2(0.5f, 0f);
        trRect.pivot = new Vector2(0.5f, 0f);
        trRect.anchoredPosition = new Vector2(0f, 28f);
        trRect.sizeDelta = new Vector2(700f, 8f);

        var trImg = trackObj.GetComponent<Image>();
        trImg.color = new Color(0.09f, 0.09f, 0.12f, 1f);
        trImg.raycastTarget = false;
        var trOutline = trackObj.AddComponent<Outline>();
        trOutline.effectColor = new Color(0.22f, 0.24f, 0.30f, 0.85f);
        trOutline.effectDistance = new Vector2(1f, -1f);

        // 프로그레스 바 필 (anchorMax.x 비례 채우기 방식으로 스프라이트 없이 100% 안정적 동작)
        GameObject fillObj = new GameObject("ProgressBarFill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(trackObj.transform, false);
        _progressBarFillRect = fillObj.GetComponent<RectTransform>();
        _progressBarFillRect.anchorMin = Vector2.zero;
        _progressBarFillRect.anchorMax = new Vector2(0f, 1f);
        _progressBarFillRect.offsetMin = Vector2.zero;
        _progressBarFillRect.offsetMax = Vector2.zero;

        var fillImg = fillObj.GetComponent<Image>();
        fillImg.color = new Color(0.76f, 0.82f, 0.92f, 1f);
        fillImg.raycastTarget = false;

        // 프로그레스 바 위에서 달리는 픽셀 용사
        EnsureRunnerFrames();
        GameObject runnerObj = new GameObject("ProgressBarRunner", typeof(RectTransform), typeof(Image));
        runnerObj.transform.SetParent(trackObj.transform, false);
        _runnerRect = runnerObj.GetComponent<RectTransform>();
        _runnerRect.anchorMin = new Vector2(0f, 1f);
        _runnerRect.anchorMax = new Vector2(0f, 1f);
        _runnerRect.pivot = new Vector2(0.5f, 0f);
        _runnerRect.anchoredPosition = new Vector2(0f, -2f);
        _runnerRect.sizeDelta = new Vector2(56f, 56f);

        _runnerImage = runnerObj.GetComponent<Image>();
        _runnerImage.raycastTarget = false;
        _runnerImage.preserveAspect = true;
        if (_runnerFrames != null && _runnerFrames.Length > 0 && _runnerFrames[0] != null)
        {
            _runnerImage.sprite = _runnerFrames[0];
        }
        _runnerImage.enabled = _runnerImage.sprite != null;

        // 3. 로딩 상태 및 퍼센트 텍스트
        GameObject loadTextObj = new GameObject("LoadingStatusText", typeof(RectTransform), typeof(TextMeshProUGUI));
        loadTextObj.transform.SetParent(hudObj.transform, false);
        var ltRect = loadTextObj.GetComponent<RectTransform>();
        ltRect.anchorMin = new Vector2(0.5f, 0f);
        ltRect.anchorMax = new Vector2(0.5f, 0f);
        ltRect.pivot = new Vector2(0.5f, 0f);
        ltRect.anchoredPosition = new Vector2(0f, 2f);
        ltRect.sizeDelta = new Vector2(700f, 20f);

        _loadingText = loadTextObj.GetComponent<TextMeshProUGUI>();
        _loadingText.raycastTarget = false;
        _loadingText.text = "던전으로 진입하는 중... 0%";
        _loadingText.fontSize = 13f;
        _loadingText.characterSpacing = 1f;
        _loadingText.alignment = TextAlignmentOptions.Center;
        _loadingText.color = new Color(0.62f, 0.65f, 0.72f, 1f);
        if (fontAsset != null) _loadingText.font = fontAsset;
    }

    public void UpdateProgress(float visualProgress, string statusPrefix = "던전으로 진입하는 중...")
    {
        float clamped = Mathf.Clamp01(visualProgress);
        if (_progressBarFillRect != null)
        {
            _progressBarFillRect.anchorMax = new Vector2(clamped, 1f);
        }

        if (_runnerRect != null)
        {
            _runnerRect.anchorMin = new Vector2(clamped, 1f);
            _runnerRect.anchorMax = new Vector2(clamped, 1f);
        }

        if (_loadingText != null)
        {
            int pct = Mathf.RoundToInt(clamped * 100f);
            _loadingText.text = $"{statusPrefix} {pct}%";
        }
    }

    private void BeginOverlay(string customTip, string statusPrefix)
    {
        _isLoading = true;
        EnsureFonts();

        if (_tipText != null)
        {
            if (!string.IsNullOrEmpty(customTip))
            {
                _tipText.text = $"<b><color=#94A3B8>TIP</color></b>   <color=#D8DEE9>{customTip}</color>";
            }
            else
            {
                int tipIndex = Random.Range(0, DungeonTips.Length);
                _tipText.text = $"<b><color=#94A3B8>TIP</color></b>   <color=#D8DEE9>{DungeonTips[tipIndex]}</color>";
            }
        }

        if (_canvas != null) _canvas.enabled = true;
        if (_canvasGroup != null)
        {
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.alpha = 0f;
        }

        UpdateProgress(0f, statusPrefix);
    }

    private IEnumerator FadeCanvasAlpha(float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            if (_canvasGroup != null) _canvasGroup.alpha = to;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (_canvasGroup != null) _canvasGroup.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        if (_canvasGroup != null) _canvasGroup.alpha = to;
    }

    private void EndOverlay()
    {
        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
        }

        if (_canvas != null) _canvas.enabled = false;
        _isLoading = false;
    }

    private IEnumerator BriefLoadingRoutine(System.Action onReload, string customTip, float holdDuration, string statusPrefix)
    {
        BeginOverlay(customTip, statusPrefix);

        float prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        try
        {
            yield return FadeCanvasAlpha(0f, 1f, 0.18f);

            float waitTime = Mathf.Max(0.25f, holdDuration);
            float elapsed = 0f;
            while (elapsed < waitTime)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / waitTime);
                UpdateProgress(t * 0.88f, statusPrefix);
                yield return null;
            }

            Time.timeScale = 1f;
            onReload?.Invoke();

            UpdateProgress(1f, statusPrefix);
            yield return null;
            yield return null;

            yield return FadeCanvasAlpha(1f, 0f, 0.22f);
        }
        finally
        {
            if (Time.timeScale == 0f)
            {
                Time.timeScale = prevTimeScale > 0f ? prevTimeScale : 1f;
            }
            EndOverlay();
        }
    }

    private IEnumerator LoadSceneRoutine(string sceneName, string customTip = null)
    {
        BeginOverlay(customTip, "던전으로 진입하는 중...");

        // 1. 페이드 인 (0.25초)
        yield return FadeCanvasAlpha(0f, 1f, 0.25f);

        // [메모리 최적화]: 이전 씬 잔여 캐시 정리
        CardData.ClearCache();
        PuzzleInteractableObject.ClearMaterialCache();
        PuzzleInteractableObject.AllPlatforms.RemoveAll(p => p == null);

        // 2. 비동기 씬 로드
        AsyncOperation async = SceneManager.LoadSceneAsync(sceneName);
        if (async == null)
        {
            Debug.LogError($"[HSceneLoadingOverlay] Failed to load scene '{sceneName}'");
            EndOverlay();
            yield break;
        }

        async.allowSceneActivation = false;

        float visualProgress = 0f;
        float minTimer = 0f;
        float minDuration = 1.1f;

        while (!async.isDone)
        {
            minTimer += Time.unscaledDeltaTime;

            float targetProgress = Mathf.Clamp01(async.progress / 0.9f);
            visualProgress = Mathf.MoveTowards(visualProgress, targetProgress, Time.unscaledDeltaTime * 1.5f);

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

        // [메모리 최적화]: 새 씬 활성화 후 잔여 가비지 정리
        yield return Resources.UnloadUnusedAssets();
        System.GC.Collect();

        // 3. 페이드 아웃 (0.3초) — 화면이 열리기 시작하면 새 씬 UI 입력(모바일 점프 등)을 막지 않도록 즉시 통과시킵니다.
        if (_canvasGroup != null)
        {
            _canvasGroup.blocksRaycasts = false;
        }
        yield return FadeCanvasAlpha(1f, 0f, 0.30f);
        EndOverlay();
    }
}
