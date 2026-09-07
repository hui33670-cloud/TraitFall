using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using kgsh.localization;

/// <summary>
/// MsgBox 프리팹에 붙는 뷰. UIMng.TryShowNextMsgBox()가 Instantiate 직후 Setup()을 호출해서
/// 메시지·버튼(Ok/Cancel/Apply/Custom 조합, 몇 개든)을 구성한다.
/// 등장/소멸 애니메이션은 DOTween으로 재생하며, 소멸 애니메이션이 끝난 뒤에야
/// UIMng이 실제 Pooling.Release()를 호출한다(PlayExitAnimation의 onComplete 콜백).
/// </summary>
public class UIMsgBox : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _messageText;

    /// <summary>messageText와 같은 오브젝트에 붙는 로컬라이즈 컴포넌트(선택).</summary>
    [SerializeField] private TextLocalizer _messageLocalized;

    [SerializeField] private Transform _buttonRoot;
    [SerializeField] private UIMsgBoxBtnGroup _buttonPrefab;

    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private float _enterDuration = 0.25f;
    [SerializeField] private float _exitDuration = 0.2f;

    readonly List<UIMsgBoxBtnGroup> _spawnedButtons = new List<UIMsgBoxBtnGroup>();

    void Awake()
    {
        if (_canvasGroup == null)
            _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null)
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    public void Setup(MsgBoxRequest request)
    {
        SetMessage(request.messageKey, request.message);

        foreach (var button in _spawnedButtons)
        {
            if (button != null)
                Destroy(button.gameObject);
        }
        _spawnedButtons.Clear();

        foreach (var buttonData in request.buttons)
        {
            var view = Instantiate(_buttonPrefab, _buttonRoot);
            view.Setup(buttonData, OnButtonClicked);
            _spawnedButtons.Add(view);
        }

        PlayEnterAnimation();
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
        //!< 콜백을 먼저 실행하고 그 다음 닫는다 — 콜백에서 새 MsgBox/PopupMsg를 다시 띄우는 경우에도 순서가 꼬이지 않는다.
        buttonData.onClick?.Invoke();
        UIMng.CloseActiveMsgBox();
    }

    void PlayEnterAnimation()
    {
        transform.DOKill();
        _canvasGroup.DOKill();

        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = true;
        transform.localScale = Vector3.one * 0.85f;
        _canvasGroup.alpha = 0f;

        transform.DOScale(1f, _enterDuration).SetEase(Ease.OutBack);
        _canvasGroup.DOFade(1f, _enterDuration).OnComplete(() => _canvasGroup.interactable = true);
    }

    /// <summary>소멸 애니메이션을 재생하고, 끝나면 onComplete를 호출한다(UIMng이 실제 Release를 여기서 수행).</summary>
    public void PlayExitAnimation(System.Action onComplete)
    {
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;

        transform.DOKill();
        _canvasGroup.DOKill();

        transform.DOScale(0.85f, _exitDuration).SetEase(Ease.InBack);
        _canvasGroup.DOFade(0f, _exitDuration).OnComplete(() =>
        {
            _canvasGroup.blocksRaycasts = true;
            onComplete?.Invoke();
        });
    }
}
