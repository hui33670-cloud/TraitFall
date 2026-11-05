using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// 5스테이지 클리어 시 재생되는 최종 엔딩 컷씬 및 '마왕성 탈출 성공' 기념 화면 관리자.
/// 토마스(수습기사)와의 감동적인 탈출 대화, 골든 컨페티 연출, 최종 결과 요약 및 명예의 전당 연동을 제공합니다.
/// </summary>
public class HDungeonEndingCutscene : MonoBehaviour
{
    private static HDungeonEndingCutscene _instance;

    [Header("[폰트 에셋]")]
    public TMP_FontAsset koreanFont;
    public TMP_FontAsset headerFont;

    private Canvas _canvas;
    private GameObject _modalRoot;
    private CanvasGroup _canvasGroup;

    private Action _onTitle;
    private Action _onReplay;
    private Action _onRanking;

    private HStageClearResult _clearResult;
    private HClearRankResult _rankResult;

    public static void ShowEnding(HStageClearResult clearResult, HClearRankResult rankResult, Action onTitle, Action onReplay, Action onRanking)
    {
        if (_instance == null)
        {
            var go = new GameObject("HDungeonEndingCutscene");
            _instance = go.AddComponent<HDungeonEndingCutscene>();
            DontDestroyOnLoad(go);
        }

        _instance._clearResult = clearResult;
        _instance._rankResult = rankResult;
        _instance._onTitle = onTitle;
        _instance._onReplay = onReplay;
        _instance._onRanking = onRanking;

        _instance.EnsureAssets();
        _instance.StartEndingSequence();
    }

    private void EnsureAssets()
    {
        if (koreanFont == null || koreanFont.name.Contains("Maplestory"))
        {
            koreanFont = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        }
        if (headerFont == null)
        {
            headerFont = Resources.Load<TMP_FontAsset>("Fonts/Oswald_Bold_SDF");
        }
    }

    private void StartEndingSequence()
    {
        EnsureAssets();
        BuildEndingUI();
        StartCoroutine(EndingDialogueRoutine());
    }

    private void BuildEndingUI()
    {
        if (_modalRoot != null)
        {
            Destroy(_modalRoot);
        }

        var canvasObj = new GameObject("EndingCutscene_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        _canvas = canvasObj.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 9999;

        var scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        _modalRoot = new GameObject("EndingModalRoot", typeof(RectTransform), typeof(CanvasGroup));
        _modalRoot.transform.SetParent(canvasObj.transform, false);
        var mrRect = _modalRoot.GetComponent<RectTransform>();
        mrRect.anchorMin = Vector2.zero;
        mrRect.anchorMax = Vector2.one;
        mrRect.offsetMin = Vector2.zero;
        mrRect.offsetMax = Vector2.zero;

        _canvasGroup = _modalRoot.GetComponent<CanvasGroup>();
        _canvasGroup.alpha = 0f;

        // 1. 배경: 마왕성을 벗어난 따스한 황금빛 햇살 그라디언트
        var bgObj = new GameObject("EndingBG", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(_modalRoot.transform, false);
        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = new Vector2(-50, -50);
        bgRect.offsetMax = new Vector2(50, 50);

        var bgImg = bgObj.GetComponent<Image>();
        var skySprite = Resources.Load<Sprite>("UI/Carousel/bg_carousel_sky");
        if (skySprite != null)
        {
            bgImg.sprite = skySprite;
            bgImg.color = new Color(1.0f, 0.96f, 0.90f, 1f);
        }
        else
        {
            bgImg.color = new Color(0.12f, 0.08f, 0.04f, 0.96f);
        }

        // 2. 황금빛 림/햇살 오버레이
        var sunGlowObj = new GameObject("SunGlowOverlay", typeof(RectTransform), typeof(Image));
        sunGlowObj.transform.SetParent(_modalRoot.transform, false);
        var sgRect = sunGlowObj.GetComponent<RectTransform>();
        sgRect.anchorMin = Vector2.zero;
        sgRect.anchorMax = Vector2.one;
        var sgImg = sunGlowObj.GetComponent<Image>();
        sgImg.color = new Color(1.0f, 0.85f, 0.45f, 0.22f);
        sgImg.raycastTarget = false;
        sunGlowObj.transform.DOScale(1.04f, 3.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
    }

    private IEnumerator EndingDialogueRoutine()
    {
        _canvasGroup.DOFade(1f, 0.8f).SetUpdate(true);
        yield return new WaitForSecondsRealtime(0.5f);

        // 승리 팡파르 / 효과음 재생
        HSoundMng.PlayEffectIfExists("StageClear");

        string nick = HClearRecordBoard.HasNickName ? HClearRecordBoard.NickName : "지휘관";

        // 다이얼로그 박스 생성
        var diagBox = new GameObject("DialogueBox", typeof(RectTransform), typeof(Image));
        diagBox.transform.SetParent(_modalRoot.transform, false);
        var dbRect = diagBox.GetComponent<RectTransform>();
        dbRect.anchorMin = new Vector2(0.5f, 0.28f);
        dbRect.anchorMax = new Vector2(0.5f, 0.28f);
        dbRect.pivot = new Vector2(0.5f, 0.5f);
        dbRect.sizeDelta = new Vector2(1100f, 260f);

        var dbImg = diagBox.GetComponent<Image>();
        dbImg.color = new Color(0.08f, 0.06f, 0.12f, 0.93f);
        var dbOutline = diagBox.AddComponent<Outline>();
        dbOutline.effectColor = new Color(0.98f, 0.80f, 0.30f, 0.9f);
        dbOutline.effectDistance = new Vector2(3f, -3f);

        // 토마스 초상화
        var portraitObj = new GameObject("ThomasPortrait", typeof(RectTransform), typeof(Image));
        portraitObj.transform.SetParent(diagBox.transform, false);
        var ptRect = portraitObj.GetComponent<RectTransform>();
        ptRect.anchorMin = new Vector2(0f, 0.5f);
        ptRect.anchorMax = new Vector2(0f, 0.5f);
        ptRect.pivot = new Vector2(0f, 0.5f);
        ptRect.anchoredPosition = new Vector2(25f, 0f);
        ptRect.sizeDelta = new Vector2(200f, 200f);

        var ptImg = portraitObj.GetComponent<Image>();
        var portraitSprite = Resources.Load<Sprite>("UI/Character_Portrait_Guide");
        if (portraitSprite == null) portraitSprite = Resources.Load<Sprite>("UI/Character_Portrait_Surprised");
        if (portraitSprite != null) ptImg.sprite = portraitSprite;
        ptImg.preserveAspect = true;

        // 화자 이름
        var speakerObj = new GameObject("SpeakerName", typeof(RectTransform), typeof(TextMeshProUGUI));
        speakerObj.transform.SetParent(diagBox.transform, false);
        var spRect = speakerObj.GetComponent<RectTransform>();
        spRect.anchorMin = new Vector2(0f, 1f);
        spRect.anchorMax = new Vector2(0f, 1f);
        spRect.pivot = new Vector2(0f, 1f);
        spRect.anchoredPosition = new Vector2(245f, -20f);
        spRect.sizeDelta = new Vector2(400f, 40f);
        var spText = speakerObj.GetComponent<TextMeshProUGUI>();
        spText.text = "<b><color=#FBBF24>수습기사 토마스</color></b>";
        spText.fontSize = 28f;
        if (koreanFont != null) spText.font = koreanFont;

        // 대화 내용 텍스트
        var msgObj = new GameObject("DialogueContent", typeof(RectTransform), typeof(TextMeshProUGUI));
        msgObj.transform.SetParent(diagBox.transform, false);
        var mcRect = msgObj.GetComponent<RectTransform>();
        mcRect.anchorMin = new Vector2(0f, 0f);
        mcRect.anchorMax = new Vector2(1f, 1f);
        mcRect.offsetMin = new Vector2(245f, 30f);
        mcRect.offsetMax = new Vector2(-40f, -65f);
        var mcText = msgObj.GetComponent<TextMeshProUGUI>();
        mcText.fontSize = 24f;
        mcText.lineSpacing = 12f;
        mcText.color = new Color(0.96f, 0.94f, 0.90f);
        if (koreanFont != null) mcText.font = koreanFont;

        // 대화 1: 탈출 환호 ("마왕성을 탈출했어!")
        mcText.text = $"<b>\"{nick} 지휘관님!! 해냈어요!!\n우리가... 우리가 드디어 <color=#FBBF24>마왕성을 탈출했어요!!</color>\"</b>";
        diagBox.transform.localScale = Vector3.one * 0.9f;
        diagBox.transform.DOScale(1.0f, 0.35f).SetEase(Ease.OutBack).SetUpdate(true);
        yield return new WaitForSecondsRealtime(2.8f);

        // 대화 2: 아침 햇살과 감격
        mcText.text = "<b>\"저기 좀 보세요! 성벽 너머로 눈부신 아침 햇살이 비치고 있어요!\n그 지옥 같았던 나락과 함정들을 전부 뚫고 나오다니, 정말 꿈만 같아요!\"</b>";
        diagBox.transform.DOPunchScale(Vector3.one * 0.05f, 0.3f).SetUpdate(true);
        yield return new WaitForSecondsRealtime(3.2f);

        // 대화 3: 지휘관을 향한 감사
        mcText.text = $"<b>\"{nick}님의 뛰어난 전략과 카리스마가 없었다면 전 벌써 차가운 심연에 떨어졌을 거예요...\n수습기사였던 절 믿고 이끌어주셔서 진심으로 감사합니다!\"</b>";
        diagBox.transform.DOPunchScale(Vector3.one * 0.05f, 0.3f).SetUpdate(true);
        yield return new WaitForSecondsRealtime(3.0f);

        // 다이얼로그 페이드아웃 후 최종 엔딩 결과 화면 오픈
        diagBox.transform.DOScale(0.8f, 0.35f).SetEase(Ease.InBack).SetUpdate(true);
        yield return new WaitForSecondsRealtime(0.4f);
        Destroy(diagBox);

        ShowGrandEndingResults();
    }

    private void ShowGrandEndingResults()
    {
        string nick = HClearRecordBoard.HasNickName ? HClearRecordBoard.NickName : "지휘관";

        var panelObj = new GameObject("EndingResultPanel", typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(_modalRoot.transform, false);
        var pRect = panelObj.GetComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0.5f, 0.5f);
        pRect.anchorMax = new Vector2(0.5f, 0.5f);
        pRect.pivot = new Vector2(0.5f, 0.5f);
        pRect.sizeDelta = new Vector2(1150f, 750f);

        var pImg = panelObj.GetComponent<Image>();
        pImg.color = new Color(0.05f, 0.04f, 0.07f, 0.95f);
        var pOutline = panelObj.AddComponent<Outline>();
        pOutline.effectColor = new Color(0.98f, 0.82f, 0.32f, 1f);
        pOutline.effectDistance = new Vector2(3f, -3f);

        // 1. 메인 헤더 리본 배너 (Casual Glossy 스타일)
        var ribbonObj = new GameObject("EndingRibbon", typeof(RectTransform), typeof(Image));
        ribbonObj.transform.SetParent(panelObj.transform, false);
        var rRect = ribbonObj.GetComponent<RectTransform>();
        rRect.anchorMin = new Vector2(0.5f, 1f);
        rRect.anchorMax = new Vector2(0.5f, 1f);
        rRect.pivot = new Vector2(0.5f, 0.5f);
        rRect.anchoredPosition = new Vector2(0f, 15f);
        rRect.sizeDelta = new Vector2(760f, 140f);

        var rImg = ribbonObj.GetComponent<Image>();
        var ribbonSprite = Resources.Load<Sprite>("UI/Carousel/tittleRibbon_Blue");
        if (ribbonSprite != null)
        {
            rImg.sprite = ribbonSprite;
            rImg.color = Color.white;
        }
        else
        {
            rImg.color = new Color(0.18f, 0.45f, 0.88f, 1f);
        }

        // 리본 텍스트: "마왕성 탈출 성공!"
        var rTextObj = new GameObject("RibbonText", typeof(RectTransform), typeof(TextMeshProUGUI));
        rTextObj.transform.SetParent(ribbonObj.transform, false);
        var rtRect = rTextObj.GetComponent<RectTransform>();
        rtRect.anchorMin = Vector2.zero;
        rtRect.anchorMax = Vector2.one;
        rtRect.offsetMin = new Vector2(40f, 25f);
        rtRect.offsetMax = new Vector2(-40f, -10f);
        var rt = rTextObj.GetComponent<TextMeshProUGUI>();
        rt.text = "<b><color=#FFF4D0>★ 마왕성 탈출 성공! ★</color></b>";
        rt.fontSize = 42f;
        rt.fontStyle = FontStyles.Bold;
        rt.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) rt.font = koreanFont;

        // 2. 핵심 명대사 서브타이틀: "마왕성을 탈출했어!"
        var subQuoteObj = new GameObject("SubQuote", typeof(RectTransform), typeof(TextMeshProUGUI));
        subQuoteObj.transform.SetParent(panelObj.transform, false);
        var sqRect = subQuoteObj.GetComponent<RectTransform>();
        sqRect.anchorMin = new Vector2(0.5f, 0.80f);
        sqRect.anchorMax = new Vector2(0.5f, 0.80f);
        sqRect.pivot = new Vector2(0.5f, 0.5f);
        sqRect.sizeDelta = new Vector2(900f, 50f);
        var sqText = subQuoteObj.GetComponent<TextMeshProUGUI>();
        sqText.text = "<b><size=38><color=#FBBF24>\"우리가 마왕성을 탈출했어!\"</color></size></b>";
        sqText.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) sqText.font = koreanFont;

        // 3. 황금 트로피 컵 아이콘
        var cupObj = new GameObject("VictoryCup", typeof(RectTransform), typeof(Image));
        cupObj.transform.SetParent(panelObj.transform, false);
        var cRect = cupObj.GetComponent<RectTransform>();
        cRect.anchorMin = new Vector2(0.5f, 0.65f);
        cRect.anchorMax = new Vector2(0.5f, 0.65f);
        cRect.pivot = new Vector2(0.5f, 0.5f);
        cRect.sizeDelta = new Vector2(120f, 120f);
        var cImg = cupObj.GetComponent<Image>();
        var cupSprite = Resources.Load<Sprite>("UI/Carousel/complete_VictoryCup");
        if (cupSprite != null)
        {
            cImg.sprite = cupSprite;
            cImg.preserveAspect = true;
        }
        else
        {
            cImg.color = new Color(1.0f, 0.85f, 0.25f);
        }
        cupObj.transform.DOScale(1.08f, 1.2f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);

        // 4. 탈출 기록 요약 카드
        var statsObj = new GameObject("StatsContainer", typeof(RectTransform), typeof(VerticalLayoutGroup));
        statsObj.transform.SetParent(panelObj.transform, false);
        var stRect = statsObj.GetComponent<RectTransform>();
        stRect.anchorMin = new Vector2(0.5f, 0.38f);
        stRect.anchorMax = new Vector2(0.5f, 0.38f);
        stRect.pivot = new Vector2(0.5f, 0.5f);
        stRect.sizeDelta = new Vector2(800f, 170f);

        var stLayout = statsObj.GetComponent<VerticalLayoutGroup>();
        stLayout.spacing = 8f;
        stLayout.childAlignment = TextAnchor.MiddleCenter;
        stLayout.childControlWidth = true;
        stLayout.childControlHeight = true;

        float clearSec = _clearResult.clearTime > 0 ? _clearResult.clearTime : 0f;
        string timeStr = $"{Mathf.FloorToInt(clearSec / 60):00}:{clearSec % 60:00.0}";
        int totalStars = HStageRecordStore.GetTotalStars();

        CreateStatRow(statsObj.transform, "원정대 지휘관", $"<color=#FDE68A>{nick}</color>");
        CreateStatRow(statsObj.transform, "최종 5층 탈출 시간", $"<color=#6EE7B7>{timeStr}</color>");
        CreateStatRow(statsObj.transform, "수습기사 사망 횟수", $"<color=#F87171>{_clearResult.deaths}회</color>");
        CreateStatRow(statsObj.transform, "던전 제패 달성률", $"<color=#FBBF24>5 / 5 스테이지 완파 (★ {totalStars} / 15)</color>");

        // 5. 버튼 3종: 명예의 전당 / 타이틀로 돌아가기 / 5층 다시하기
        var btnBar = new GameObject("ButtonBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        btnBar.transform.SetParent(panelObj.transform, false);
        var bbRect = btnBar.GetComponent<RectTransform>();
        bbRect.anchorMin = new Vector2(0.5f, 0.12f);
        bbRect.anchorMax = new Vector2(0.5f, 0.12f);
        bbRect.pivot = new Vector2(0.5f, 0.5f);
        bbRect.sizeDelta = new Vector2(980f, 75f);

        var bbLayout = btnBar.GetComponent<HorizontalLayoutGroup>();
        bbLayout.spacing = 25f;
        bbLayout.childAlignment = TextAnchor.MiddleCenter;
        bbLayout.childControlWidth = false;
        bbLayout.childControlHeight = false;

        // 1) ★ 명예의 전당 (랭킹)
        CreateEndingButton(btnBar.transform, "<b>★ 명예의 전당</b>", new Color(0.95f, 0.65f, 0.15f), 290f, () =>
        {
            CloseEnding();
            _onRanking?.Invoke();
        });

        // 2) 타이틀로 이동
        CreateEndingButton(btnBar.transform, "<b>타이틀로 이동</b>", new Color(0.25f, 0.55f, 0.90f), 290f, () =>
        {
            CloseEnding();
            _onTitle?.Invoke();
        });

        // 3) 5층 다시 플레이
        CreateEndingButton(btnBar.transform, "<b>5층 다시하기</b>", new Color(0.35f, 0.38f, 0.45f), 290f, () =>
        {
            CloseEnding();
            _onReplay?.Invoke();
        });

        // 패널 등장 연출
        panelObj.transform.localScale = Vector3.one * 0.85f;
        panelObj.transform.DOScale(1.0f, 0.45f).SetEase(Ease.OutBack).SetUpdate(true);
    }

    private void CreateStatRow(Transform parent, string title, string val)
    {
        var rowObj = new GameObject("Row", typeof(RectTransform), typeof(TextMeshProUGUI));
        rowObj.transform.SetParent(parent, false);
        var txt = rowObj.GetComponent<TextMeshProUGUI>();
        txt.text = $"<color=#A8A29E>{title} :</color>   <b>{val}</b>";
        txt.fontSize = 22f;
        txt.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) txt.font = koreanFont;
    }

    private void CreateEndingButton(Transform parent, string label, Color bgColor, float width, Action onClick)
    {
        var btnObj = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        btnObj.transform.SetParent(parent, false);
        var rect = btnObj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(width, 68f);

        var img = btnObj.GetComponent<Image>();
        var yellowBtnSprite = Resources.Load<Sprite>("UI/Carousel/button_1_Yellow");
        if (yellowBtnSprite != null)
        {
            img.sprite = yellowBtnSprite;
            img.color = bgColor;
            img.type = Image.Type.Sliced;
        }
        else
        {
            img.color = bgColor;
        }

        var btn = btnObj.GetComponent<Button>();
        var dBtn = btnObj.GetComponent<HDungeonUIButton>();
        btn.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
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
        tm.text = label;
        tm.fontSize = 24f;
        tm.alignment = TextAlignmentOptions.Center;
        tm.color = Color.white;
        tm.raycastTarget = false;
        if (koreanFont != null) tm.font = koreanFont;
    }

    private void CloseEnding()
    {
        if (_modalRoot != null)
        {
            Destroy(_modalRoot);
            _modalRoot = null;
        }
        if (_canvas != null)
        {
            Destroy(_canvas.gameObject);
            _canvas = null;
        }
    }
}
