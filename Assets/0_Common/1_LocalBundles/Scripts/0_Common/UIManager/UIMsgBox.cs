using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using kgsh.localization;

/// <summary>
/// Figma 던전 테마 확인 대화상자(MsgBox) 뷰.
/// 진행도 초기화, 타이틀 나가기, 경고 등 중요 확인 메시지를 Figma 석조 프레임과 청동 배너로 렌더링합니다.
/// </summary>
public class UIMsgBox : MonoBehaviour
{
    [Header("[기본 참조]")]
    [SerializeField] private Image _dimOverlay;
    [SerializeField] private RectTransform _dialogPanel;
    [SerializeField] private Image _panelImage;
    [SerializeField] private Image _headerPlate;
    [SerializeField] private TextMeshProUGUI _headerTitle;
    [SerializeField] private TextMeshProUGUI _messageText;
    [SerializeField] private TextLocalizer _messageLocalized;
    [SerializeField] private Transform _buttonRoot;
    [SerializeField] private UIMsgBoxBtnGroup _buttonPrefab;
    [SerializeField] private CanvasGroup _canvasGroup;

    [Header("[애니메이션]")]
    [SerializeField] private float _enterDuration = 0.28f;
    [SerializeField] private float _exitDuration = 0.18f;

    private readonly List<UIMsgBoxBtnGroup> _spawnedButtons = new List<UIMsgBoxBtnGroup>();

    void Awake()
    {
        EnsureHierarchy();
    }

    private void EnsureHierarchy()
    {
        if (_canvasGroup == null)
            _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null)
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();

        if (_dimOverlay == null)
            _dimOverlay = GetComponent<Image>();

        if (_dialogPanel == null)
        {
            var p = transform.Find("DialogPanel");
            if (p != null) _dialogPanel = p.GetComponent<RectTransform>();
        }

        if (_dialogPanel != null && _panelImage == null)
        {
            _panelImage = _dialogPanel.GetComponent<Image>();
        }

        if (_dialogPanel != null)
        {
            // 헤더 바 탐색 또는 동적 생성
            var headerTrans = _dialogPanel.Find("HeaderPlate");
            if (headerTrans == null)
            {
                var hGo = new GameObject("HeaderPlate", typeof(RectTransform), typeof(Image));
                hGo.transform.SetParent(_dialogPanel, false);
                var hRt = hGo.GetComponent<RectTransform>();
                hRt.anchorMin = new Vector2(0.5f, 1f);
                hRt.anchorMax = new Vector2(0.5f, 1f);
                hRt.pivot = new Vector2(0.5f, 0.5f);
                hRt.anchoredPosition = new Vector2(0f, -14f);
                hRt.sizeDelta = new Vector2(340f, 50f);
                _headerPlate = hGo.GetComponent<Image>();

                var tGo = new GameObject("HeaderTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
                tGo.transform.SetParent(hGo.transform, false);
                var tRt = tGo.GetComponent<RectTransform>();
                tRt.anchorMin = Vector2.zero;
                tRt.anchorMax = Vector2.one;
                tRt.offsetMin = new Vector2(16f, 0f);
                tRt.offsetMax = new Vector2(-16f, 0f);
                _headerTitle = tGo.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                _headerPlate = headerTrans.GetComponent<Image>();
                _headerTitle = headerTrans.GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }

        if (_messageText == null && _dialogPanel != null)
        {
            var m = _dialogPanel.Find("Message");
            if (m != null) _messageText = m.GetComponent<TextMeshProUGUI>();
        }

        if (_buttonRoot == null && _dialogPanel != null)
        {
            var b = _dialogPanel.Find("ButtonRoot");
            if (b != null) _buttonRoot = b;
        }
    }

    public void Setup(MsgBoxRequest request)
    {
        EnsureHierarchy();
        ApplyFigmaTheme(request);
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

    private void ApplyFigmaTheme(MsgBoxRequest request)
    {
        // 1. 전체 화면 딤 오버레이 (깊은 암흑 안개 비네트)
        if (_dimOverlay != null)
        {
            HDungeonUITheme.StyleDim(_dimOverlay);
        }

        // 2. 모달 석조 메인 패널 (Figma panel_dungeon_stone 9-슬라이스)
        if (_dialogPanel != null)
        {
            _dialogPanel.sizeDelta = new Vector2(620f, 350f);
            if (_panelImage != null)
            {
                HDungeonUITheme.StylePanel(_panelImage, 1.25f);
            }
        }

        // 3. 헤더 플레이트 (Figma panel_dungeon_header 9-슬라이스)
        string plainMsg = request.message ?? "";
        bool isReset = plainMsg.Contains("초기화") || plainMsg.Contains("다시 시작");
        bool isExit = plainMsg.Contains("나가") || plainMsg.Contains("탈출");

        if (_headerPlate != null)
        {
            HDungeonUITheme.StyleHeader(_headerPlate, 1.35f);
        }

        if (_headerTitle != null)
        {
            var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (font != null) _headerTitle.font = font;

            _headerTitle.fontStyle = FontStyles.Bold;
            _headerTitle.fontSize = 22f;
            _headerTitle.alignment = TextAlignmentOptions.Center;

            if (isReset)
            {
                _headerTitle.text = "<b><color=#FFA89E>경고 · 진행도 초기화</color></b>";
            }
            else if (isExit)
            {
                _headerTitle.text = "<b><color=#FAE6B3>던전 탐사 종료</color></b>";
            }
            else
            {
                _headerTitle.text = "<b><color=#FAE6B3>확인 안내</color></b>";
            }
        }

        // 4. 메시지 본문 스타일링
        if (_messageText != null)
        {
            var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (font != null) _messageText.font = font;

            _messageText.fontSize = 22f;
            _messageText.lineSpacing = 18f;
            _messageText.color = HDungeonUITheme.TextBody;
            _messageText.alignment = TextAlignmentOptions.Center;

            var mRt = _messageText.rectTransform;
            if (mRt != null)
            {
                mRt.anchorMin = new Vector2(0f, 0f);
                mRt.anchorMax = new Vector2(1f, 1f);
                mRt.offsetMin = new Vector2(36f, 86f);
                mRt.offsetMax = new Vector2(-36f, -60f);
            }
        }

        // 5. 버튼 루트 레이아웃
        if (_buttonRoot is RectTransform bRt)
        {
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(1f, 0f);
            bRt.pivot = new Vector2(0.5f, 0f);
            bRt.anchoredPosition = new Vector2(0f, 26f);
            bRt.sizeDelta = new Vector2(0f, 60f);

            var hlg = _buttonRoot.GetComponent<HorizontalLayoutGroup>();
            if (hlg == null) hlg = _buttonRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
        }
    }

    void SetMessage(string key, string plain)
    {
        if (!string.IsNullOrEmpty(key) && _messageLocalized != null)
        {
            _messageLocalized.SetKey(key);
        }
        else if (_messageText != null)
        {
            _messageText.text = plain;
        }
    }

    void OnButtonClicked(MsgBoxButtonData buttonData)
    {
        buttonData.onClick?.Invoke();
        UIMng.CloseActiveMsgBox();
    }

    void PlayEnterAnimation()
    {
        EnsureHierarchy();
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
        EnsureHierarchy();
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
