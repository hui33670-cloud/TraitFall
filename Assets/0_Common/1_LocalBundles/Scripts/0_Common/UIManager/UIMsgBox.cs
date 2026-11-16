using System.Collections.Generic;
using System.Text.RegularExpressions;
using DG.Tweening;
using TMPro;
using UnityEngine;
using kgsh.localization;

/// <summary>
/// 확인 대화상자(MsgBox) 뷰. 진행도 초기화, 타이틀 나가기, 경고 등 중요 확인 메시지를 띄웁니다.
///
/// [리뉴얼] 모양(스프라이트·크기·글꼴·색)은 프리팹(UI_MsgBox)에서 정합니다. 코드는 문구와 헤더 색만 바꿉니다.
/// 모든 참조는 인스펙터에서 연결하고, TMP 리치텍스트는 쓰지 않습니다.
/// </summary>
public class UIMsgBox : MonoBehaviour
{
    private const string ResetHeaderLabel = "경고 · 진행도 초기화";
    private const string ExitHeaderLabel = "던전 탐사 종료";
    private const string DefaultHeaderLabel = "확인 안내";

    private static readonly Regex RichTextTagRegex = new Regex(
        @"</?(?:b|i|u|s|size|color|alpha|mark|align|voffset|cspace|line-height|line-indent|indent|pos|space|font|font-weight|material|sprite|link|noparse|nobr|page|lowercase|uppercase|smallcaps|allcaps|sub|sup|style|gradient|rotate|width|margin|br)\b(?:[\s=/][^>]*)?>|<#[0-9a-fA-F]{3,8}>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>TMP 리치텍스트 명령어 태그(&lt;b&gt;, &lt;size=...&gt;, &lt;color=...&gt; 등)를 제거합니다.</summary>
    public static string StripRichTextTags(string input)
    {
        if (string.IsNullOrEmpty(input) || input.IndexOf('<') < 0)
            return input;

        return RichTextTagRegex.Replace(input, string.Empty);
    }

    [Header("[기본 참조]")]
    [SerializeField] private RectTransform _dialogPanel;
    [SerializeField] private TextMeshProUGUI _headerTitle;
    [SerializeField] private TextMeshProUGUI _messageText;
    [SerializeField] private TextLocalizer _messageLocalized;
    [SerializeField] private Transform _buttonRoot;
    [SerializeField] private UIMsgBoxBtnGroup _buttonPrefab;
    [SerializeField] private CanvasGroup _canvasGroup;

    [Header("[헤더 색]")]
    [SerializeField] private Color _headerColor = new Color32(255, 246, 220, 255);
    [SerializeField] private Color _warningHeaderColor = new Color32(255, 168, 158, 255);

    [Header("[애니메이션]")]
    [SerializeField] private float _enterDuration = 0.28f;
    [SerializeField] private float _exitDuration = 0.18f;

    private readonly List<UIMsgBoxBtnGroup> _spawnedButtons = new List<UIMsgBoxBtnGroup>();

    public void Setup(MsgBoxRequest request)
    {
        ApplyHeader(request.message);
        SetMessage(request.messageKey, request.message);

        foreach (var button in _spawnedButtons)
        {
            if (button != null)
                Destroy(button.gameObject);
        }
        _spawnedButtons.Clear();

        if (_buttonRoot != null && _buttonPrefab != null)
        {
            foreach (var buttonData in request.buttons)
            {
                var view = Instantiate(_buttonPrefab, _buttonRoot);
                view.Setup(buttonData, OnButtonClicked);
                _spawnedButtons.Add(view);
            }
        }

        PlayEnterAnimation();
    }

    private void ApplyHeader(string message)
    {
        if (_headerTitle == null) return;

        string plainMsg = StripRichTextTags(message) ?? string.Empty;
        bool isReset = plainMsg.Contains("초기화") || plainMsg.Contains("다시 시작");
        bool isExit = plainMsg.Contains("나가") || plainMsg.Contains("탈출");

        string headerText = isReset ? ResetHeaderLabel : (isExit ? ExitHeaderLabel : DefaultHeaderLabel);
        _headerTitle.text = StripRichTextTags(headerText);

        _headerTitle.color = isReset ? _warningHeaderColor : _headerColor;
    }

    private void SetMessage(string key, string plain)
    {
        if (!string.IsNullOrEmpty(key) && _messageLocalized != null)
        {
            _messageLocalized.SetKey(key);
        }
        else if (_messageText != null)
        {
            _messageText.text = StripRichTextTags(plain) ?? string.Empty;
        }
    }

    private void OnButtonClicked(MsgBoxButtonData buttonData)
    {
        buttonData.onClick?.Invoke();
        UIMng.CloseActiveMsgBox();
    }

    private void PlayEnterAnimation()
    {
        transform.DOKill();
        if (_dialogPanel != null) _dialogPanel.DOKill();
        if (_canvasGroup != null) _canvasGroup.DOKill();

        if (_canvasGroup != null)
        {
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.alpha = 0f;
            _canvasGroup.DOFade(1f, _enterDuration).SetUpdate(true).OnComplete(() => _canvasGroup.interactable = true);
        }

        if (_dialogPanel != null)
        {
            _dialogPanel.localScale = Vector3.one * 0.85f;
            _dialogPanel.DOScale(1f, _enterDuration).SetEase(Ease.OutBack).SetUpdate(true);
        }
    }

    public void PlayExitAnimation(System.Action onComplete)
    {
        if (_canvasGroup != null)
        {
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.DOKill();
            _canvasGroup.DOFade(0f, _exitDuration).SetUpdate(true);
        }

        if (_dialogPanel != null)
        {
            _dialogPanel.DOKill();
            _dialogPanel.DOScale(0.85f, _exitDuration).SetEase(Ease.InBack).SetUpdate(true);
        }

        DOVirtual.DelayedCall(_exitDuration, () =>
        {
            if (_canvasGroup != null) _canvasGroup.blocksRaycasts = true;
            onComplete?.Invoke();
        }).SetUpdate(true);
    }
}
