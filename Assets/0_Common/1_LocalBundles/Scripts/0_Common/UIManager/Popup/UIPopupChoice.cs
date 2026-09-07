using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using kgsh.localization;

/// <summary>
/// 로그라이크식 카드/특성 선택 팝업. 여러 UIChoiceCard 중 하나를 고르고 하단 확인 버튼으로 확정한다.
/// UI_PopupChoice.prefab에 붙는다.
/// </summary>
public class UIPopupChoice : UIPopupBase
{
    [SerializeField] private TextMeshProUGUI _titleText;
    [SerializeField] private TextLocalizer _titleLocalized;

    [SerializeField] private Transform _cardRoot;
    [SerializeField] private UIChoiceCard _cardPrefab;

    [SerializeField] private Button _confirmButton;
    [SerializeField] private TextMeshProUGUI _confirmLabelText;
    [SerializeField] private TextLocalizer _confirmLabelLocalized;

    [SerializeField] private Button _skipButton;
    [SerializeField] private Button _rerollButton;

    public override Type RequestType => typeof(PopupChoiceRequest);

    readonly List<UIChoiceCard> _cards = new List<UIChoiceCard>();
    UIChoiceCard _selected;

    protected override void Apply(UIPopupRequest request)
    {
        var r = (PopupChoiceRequest)request;

        SetLocalizedText(_titleText, _titleLocalized, r.titleKey, r.title);

        string confirmPlain = !string.IsNullOrEmpty(r.confirmLabel) ? r.confirmLabel : "확인";
        SetLocalizedText(_confirmLabelText, _confirmLabelLocalized, r.confirmLabelKey, confirmPlain);

        // 카드 재생성
        foreach (var card in _cards)
        {
            if (card != null)
                Destroy(card.gameObject);
        }
        _cards.Clear();
        _selected = null;

        foreach (var option in r.options)
        {
            var card = Instantiate(_cardPrefab, _cardRoot);
            card.Setup(option, OnCardClicked);
            _cards.Add(card);
        }

        _confirmButton.onClick.RemoveAllListeners();
        _confirmButton.onClick.AddListener(() =>
        {
            if (_selected == null)
                return;
            r.onSelect?.Invoke(_selected.Option);
            RequestClose();
        });
        _confirmButton.interactable = false;

        SetupOptionalButton(_skipButton, r.onSkip);
        SetupOptionalButton(_rerollButton, r.onReroll);
    }

    void OnCardClicked(UIChoiceCard card)
    {
        if (_selected == card)
            return;

        if (_selected != null)
            _selected.SetSelected(false);

        _selected = card;
        _selected.SetSelected(true);
        _confirmButton.interactable = true;
    }

    void SetupOptionalButton(Button button, Action callback)
    {
        if (button == null)
            return;

        bool has = callback != null;
        button.gameObject.SetActive(has);
        if (!has)
            return;

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            callback.Invoke();
            RequestClose();
        });
    }
}
