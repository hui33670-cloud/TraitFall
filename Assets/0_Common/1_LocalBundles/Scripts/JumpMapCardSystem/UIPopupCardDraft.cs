using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 5장의 후보 카드 중 3장을 선택하는 드래프트 팝업.
/// UI_PopupChoice 프리팹 구조를 기반으로 다중 선택(Multi-select) 및 확정 기능을 제공합니다.
/// </summary>
public class UIPopupCardDraft : UIPopupBase
{
    [Header("[텍스트]")]
    [SerializeField] private TextMeshProUGUI _titleText;
    [SerializeField] private TextMeshProUGUI _guideText;
    [SerializeField] private TextMeshProUGUI _countText;

    [Header("[카드 컨테이너]")]
    [SerializeField] private Transform _cardRoot;
    [SerializeField] private UIChoiceCard _cardPrefab;

    [Header("[하단 버튼]")]
    [SerializeField] private Button _confirmButton;
    [SerializeField] private TextMeshProUGUI _confirmLabelText;

    [Header("[폰트 직접 할당 (선택)]")]
    [SerializeField] private TMP_FontAsset _customFont;

    public override Type RequestType => typeof(PopupCardDraftRequest);

    private readonly List<UIChoiceCard> _spawnedCards = new List<UIChoiceCard>();
    private readonly HashSet<UIChoiceCard> _selectedCards = new HashSet<UIChoiceCard>();
    private PopupCardDraftRequest _currentDraftRequest;

    protected override void Apply(UIPopupRequest request)
    {
        _currentDraftRequest = (PopupCardDraftRequest)request;

        // 메인 다이얼로그 패널 화면 중앙 정렬 보장
        Transform panel = transform.Find("Panel");
        if (panel != null)
        {
            var pRect = panel.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0.5f, 0.5f);
            pRect.anchorMax = new Vector2(0.5f, 0.5f);
            pRect.pivot = new Vector2(0.5f, 0.5f);
            pRect.anchoredPosition = Vector2.zero;
        }

        if (_titleText != null)
            _titleText.text = _currentDraftRequest.title ?? "카드 패 선택";

        if (_guideText != null)
            _guideText.text = _currentDraftRequest.guideText ?? "점프맵에서 사용할 카드 3장을 선택하세요";

        if (_confirmLabelText != null)
            _confirmLabelText.text = !string.IsNullOrEmpty(_currentDraftRequest.confirmLabel) ? _currentDraftRequest.confirmLabel : "선택 완료";

        // 기존 생성된 카드 정리
        foreach (var card in _spawnedCards)
        {
            if (card != null)
                Destroy(card.gameObject);
        }
        _spawnedCards.Clear();
        _selectedCards.Clear();

        TMP_FontAsset fontToUse = _currentDraftRequest.fontAsset != null ? _currentDraftRequest.fontAsset : _customFont;
        if (fontToUse == null)
        {
            fontToUse = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        }

        // 후보 카드 생성
        foreach (var cardData in _currentDraftRequest.candidateCards)
        {
            var choiceOption = new ChoiceOption(
                cardData.cardName,
                cardData.description,
                cardData.icon,
                cardData.rarity,
                payload: cardData
            );

            var cardObj = Instantiate(_cardPrefab, _cardRoot);
            cardObj.Setup(choiceOption, OnCardClicked);

            if (fontToUse != null)
            {
                foreach (var tmp in cardObj.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    tmp.font = fontToUse;
                }
            }

            _spawnedCards.Add(cardObj);
        }

        if (fontToUse != null)
        {
            if (_titleText != null) _titleText.font = fontToUse;
            if (_guideText != null) _guideText.font = fontToUse;
            if (_countText != null) _countText.font = fontToUse;
            if (_confirmLabelText != null) _confirmLabelText.font = fontToUse;
        }

        UpdateSelectionUI();

        _confirmButton.onClick.RemoveAllListeners();
        _confirmButton.onClick.AddListener(OnConfirmClicked);
    }

    private void OnCardClicked(UIChoiceCard clickedCard)
    {
        if (_selectedCards.Contains(clickedCard))
        {
            // 이미 선택된 카드 -> 선택 해제
            _selectedCards.Remove(clickedCard);
            clickedCard.SetSelected(false);
        }
        else
        {
            // 신규 선택 -> 정원 체크
            if (_selectedCards.Count < _currentDraftRequest.requiredPickCount)
            {
                _selectedCards.Add(clickedCard);
                clickedCard.SetSelected(true);
            }
        }

        UpdateSelectionUI();
    }

    private void UpdateSelectionUI()
    {
        int currentCount = _selectedCards.Count;
        int maxCount = _currentDraftRequest != null ? _currentDraftRequest.requiredPickCount : 3;

        if (_countText != null)
        {
            _countText.text = $"선택 현황: <color={(currentCount == maxCount ? "#2EE58B" : "#FFCC00")}>{currentCount}</color> / {maxCount}";
        }

        if (_confirmButton != null)
        {
            _confirmButton.interactable = (currentCount == maxCount);
        }
    }

    private void OnConfirmClicked()
    {
        if (_currentDraftRequest == null) return;
        if (_selectedCards.Count != _currentDraftRequest.requiredPickCount) return;

        List<CardData> resultList = new List<CardData>();
        foreach (var card in _selectedCards)
        {
            if (card.Option != null && card.Option.payload is CardData data)
            {
                resultList.Add(data);
            }
        }

        _currentDraftRequest.onDraftComplete?.Invoke(resultList);
        RequestClose();
    }
}
