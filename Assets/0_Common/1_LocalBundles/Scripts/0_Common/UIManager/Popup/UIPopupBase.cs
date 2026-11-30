using System;
using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using kgsh.localization;

/// <summary>
/// FrontField 팝업의 공통 셸. CanvasGroup·등장/소멸 애니메이션·닫기 라우팅을 담당한다.
/// 변형별 내용 바인딩은 서브클래스가 Apply()로 구현한다.
/// UIMng이 타입당 1개 캐시 인스턴스를 SetActive(true) 후 Show()를 호출하고,
/// 닫을 때 PlayExitAnimation()의 콜백에서 SetActive(false)로 되돌린다(파괴하지 않음).
/// </summary>
public abstract class UIPopupBase : MonoBehaviour
{
    [SerializeField] protected CanvasGroup _canvasGroup;
    [SerializeField] private float _enterDuration = 0.25f;
    [SerializeField] private float _exitDuration = 0.2f;

    /// <summary>이 뷰가 처리하는 요청 타입. UIMng이 request.GetType()으로 캐시를 찾는다.</summary>
    public abstract Type RequestType { get; }

    protected UIPopupRequest Request { get; private set; }

    /// <summary>
    /// true면 열 때 HDungeonUITheme이 코드로 스프라이트·색을 덮어쓴다(기존 팝업).
    /// [리뉴얼] 프리팹에서 모양을 정한 팝업은 false로 재정의해 정렬(캔버스)만 맞춘다.
    /// </summary>
    protected virtual bool UsesLegacyTheme => true;

    protected virtual void Awake()
    {
        if (_canvasGroup == null)
            _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null)
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    /// <summary>UIMng이 캐시 인스턴스를 활성화한 직후 호출한다.</summary>
    public void Show(UIPopupRequest request)
    {
        Request = request;
        Apply(request);
        if (UsesLegacyTheme) HDungeonUITheme.ApplyToPopup(transform);
        else HDungeonUITheme.EnsurePopupSorting(transform);
        // 씬 전체 캔버스 강제 갱신 대신 현재 팝업 레이아웃만 즉시 재계산
        if (transform is RectTransform popupRect)
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(popupRect);
        StartCoroutine(EnterNextFrame());
    }

    IEnumerator EnterNextFrame()
    {
        //!< 레이아웃/TMP 리빌드를 화면이 안 바뀌는 프레임(alpha 0)에 끝내고 다음 프레임부터 애니메이션.
        _canvasGroup.alpha = 0f;
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = true;
        transform.localScale = Vector3.one * 0.85f;

        yield return null;

        PlayEnterAnimation();
    }

    /// <summary>변형별 내용 바인딩. 매 호출마다 이전 상태를 완전히 초기화해야 한다(캐시 재사용 대비).</summary>
    protected abstract void Apply(UIPopupRequest request);

    /// <summary>버튼/확인에서 호출 — 활성 팝업을 닫는다.</summary>
    protected void RequestClose() => UIMng.CloseActivePopup();

    void PlayEnterAnimation()
    {
        transform.DOKill();
        _canvasGroup.DOKill();

        transform.DOScale(1f, _enterDuration).SetEase(Ease.OutBack).SetUpdate(true);
        _canvasGroup.DOFade(1f, _enterDuration).SetUpdate(true).OnComplete(() => _canvasGroup.interactable = true);
    }

    /// <summary>소멸 애니메이션을 재생하고 끝나면 onComplete를 호출한다(UIMng이 SetActive(false)를 여기서).</summary>
    public void PlayExitAnimation(Action onComplete)
    {
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;

        transform.DOKill();
        _canvasGroup.DOKill();

        transform.DOScale(0.85f, _exitDuration).SetEase(Ease.InBack).SetUpdate(true);
        _canvasGroup.DOFade(0f, _exitDuration).SetUpdate(true).OnComplete(() => onComplete?.Invoke());
    }

    // ── 서브클래스 공용 헬퍼 ─────────────────────────────────────────

    /// <summary>key가 있고 localized가 있으면 지역화 문자열, 아니면 plain을 text에 넣는다.</summary>
    protected static void SetLocalizedText(TextMeshProUGUI text, TextLocalizer localized,
        string key, string plain)
    {
        if (!string.IsNullOrEmpty(key) && localized != null)
        {
            localized.SetKey(key);
        }
        else if (text != null)
        {
            string value = plain ?? string.Empty;
            text.text = text.richText ? value : UIMsgBox.StripRichTextTags(value);
        }
    }

    /// <summary>타이틀 + 요약 + 버튼바 렌더링(UIPopupResult / UIPopupReward 공용).</summary>
    protected void ApplyResultCore(PopupResultRequest r,
        TextMeshProUGUI title, TextLocalizer titleLocalized,
        TextMeshProUGUI summary, TextLocalizer summaryLocalized,
        UIPopupButtonBar buttonBar)
    {
        SetLocalizedText(title, titleLocalized, r.titleKey, r.title);
        SetLocalizedText(summary, summaryLocalized, r.summaryKey, r.summary);
        buttonBar.Setup(r.buttons, OnPopupButtonClicked);
    }

    /// <summary>버튼바에서 버튼이 눌렸을 때 — 콜백 실행 후 팝업을 닫는다.</summary>
    protected void OnPopupButtonClicked(PopupButton button)
    {
        button.onClick?.Invoke();
        RequestClose();
    }
}
