using System.Collections;
using System.Text.RegularExpressions;
using DG.Tweening;
using TMPro;
using UnityEngine;

/// <summary>
/// 리뉴얼 스테이지 시작 배너. PF_R_StageBanner 프리팹 루트에 붙이고 UIRoot의 FrontField에 둡니다.
///
/// 기존 HStageStatusHUD의 StageCenterBanner를 대체합니다.
/// HRenewStageHUD.OnStageBegan(스테이지 시작·재시작)을 받아 화면 가운데에 스테이지 번호·이름·안내 문구를 잠깐 띄웁니다.
/// 안내 문구는 스테이지 데이터의 부제이며, 영어가 섞여 있으면 기본 안내 문구로 대신합니다(기존과 같은 규칙).
/// 표시 요소는 모두 인스펙터에서 연결하고, TMP 리치텍스트는 쓰지 않습니다.
/// </summary>
public class HRenewStageBanner : MonoBehaviour
{
    private const string DefaultSubtitle = "특성 카드를 발판에 부여하여 골 지점에 도달하세요!";
    private const string StageLabelPrefix = "스테이지 ";
    private const float StartScale = 0.92f;
    private const float FadeInDuration = 0.25f;
    private const float ScaleInDuration = 0.28f;
    private const float FadeOutDuration = 0.35f;

    private static readonly Regex EnglishRegex = new Regex("[a-zA-Z]");

    [SerializeField] private RectTransform _bannerRect;
    [SerializeField] private CanvasGroup _bannerCanvasGroup;
    [SerializeField] private TextMeshProUGUI _stageLabelText;
    [SerializeField] private TextMeshProUGUI _titleText;
    [SerializeField] private TextMeshProUGUI _subtitleText;
    [SerializeField] private float _holdDuration = 1.8f;

    private WaitForSeconds _holdWait;
    private WaitForSeconds _fadeOutWait;
    private Coroutine _showRoutine;

    private void Awake()
    {
        _holdWait = new WaitForSeconds(_holdDuration);
        _fadeOutWait = new WaitForSeconds(FadeOutDuration);
        HideImmediately();
    }

    private void OnEnable()
    {
        HRenewStageHUD.OnStageBegan += HandleStageBegan;
    }

    private void OnDisable()
    {
        HRenewStageHUD.OnStageBegan -= HandleStageBegan;
    }

    private void Update()
    {
        if (_showRoutine != null && _bannerRect != null && _bannerRect.gameObject.activeSelf && ShouldDeferBanner())
        {
            StopCoroutine(_showRoutine);
            _showRoutine = null;
            HideImmediately();
        }
    }

    private void OnDestroy()
    {
        if (_bannerRect != null) _bannerRect.DOKill();
        if (_bannerCanvasGroup != null) _bannerCanvasGroup.DOKill();
    }

    private void HandleStageBegan(int stageNumber, JumpMapStageData stageData)
    {
        if (stageNumber == 1)
        {
            HideImmediately();
            return;
        }
        string title = stageData != null ? stageData.stageName : StageLabelPrefix + stageNumber;
        string subtitle = stageData != null ? stageData.stageSubtitle : string.Empty;
        Show(stageNumber, title, subtitle);
    }

    /// <summary>배너를 띄웁니다. 표시 중이면 처음부터 다시 띄웁니다.</summary>
    public void Show(int stageNumber, string title, string subtitle)
    {
        if (_stageLabelText != null) _stageLabelText.text = StageLabelPrefix + stageNumber;
        if (_titleText != null) _titleText.text = title;
        if (_subtitleText != null)
        {
            bool isUsable = !string.IsNullOrEmpty(subtitle) && !EnglishRegex.IsMatch(subtitle);
            _subtitleText.text = isUsable ? subtitle : DefaultSubtitle;
        }

        if (_showRoutine != null) StopCoroutine(_showRoutine);
        _showRoutine = StartCoroutine(ShowRoutine());
    }

    private static bool ShouldDeferBanner()
    {
        return HRenewSettingsModal.IsOpen
            || HDungeonSettingsModal.IsOpen
            || UIMng.IsMsgBoxOpen
            || HSceneLoadingOverlay.IsLoadingActive;
    }

    private IEnumerator ShowRoutine()
    {
        while (ShouldDeferBanner())
        {
            yield return null;
        }

        _bannerRect.gameObject.SetActive(true);
        _bannerRect.DOKill();
        _bannerCanvasGroup.DOKill();
        _bannerCanvasGroup.alpha = 0f;
        _bannerRect.localScale = new Vector3(StartScale, StartScale, 1f);
        _bannerCanvasGroup.DOFade(1f, FadeInDuration).SetEase(Ease.OutQuad);
        _bannerRect.DOScale(1f, ScaleInDuration).SetEase(Ease.OutBack);

        yield return _holdWait;

        _bannerCanvasGroup.DOFade(0f, FadeOutDuration).SetEase(Ease.InQuad);
        yield return _fadeOutWait;

        _bannerRect.gameObject.SetActive(false);
        _showRoutine = null;
    }

    private void HideImmediately()
    {
        if (_bannerRect != null) _bannerRect.DOKill();
        if (_bannerCanvasGroup != null)
        {
            _bannerCanvasGroup.DOKill();
            _bannerCanvasGroup.alpha = 0f;
            _bannerCanvasGroup.blocksRaycasts = false;
        }
        if (_bannerRect != null) _bannerRect.gameObject.SetActive(false);
    }
}
