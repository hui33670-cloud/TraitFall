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

    /// <summary>카드 드래프트 팝업이 활성화되어 있는지 여부 (플레이어 입력/낙하 동결용)</summary>
    public static bool IsDraftActive { get; private set; } = false;

    private readonly List<UIChoiceCard> _spawnedCards = new List<UIChoiceCard>();
    private readonly HashSet<UIChoiceCard> _selectedCards = new HashSet<UIChoiceCard>();
    private PopupCardDraftRequest _currentDraftRequest;

    // 맵 둘러보기 관련 상태 및 UI
    private Transform _mainPanel;
    private Button _mapViewButton;
    private GameObject _mapViewOverlay;
    private bool _isViewingMap = false;
    private TMP_FontAsset _currentFontToUse;

    private void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return;

        if (_isViewingMap)
        {
            // 맵 둘러보기 중 ESC, Space, 또는 V 키로 복귀
            if (kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.vKey.wasPressedThisFrame)
            {
                ExitMapViewMode();
            }
        }
        else
        {
            // 카드 선택 중 V 키로 맵 둘러보기 진입
            if (kb.vKey.wasPressedThisFrame)
            {
                EnterMapViewMode();
            }
        }
    }

    protected override void Apply(UIPopupRequest request)
    {
        IsDraftActive = true;
        _currentDraftRequest = (PopupCardDraftRequest)request;

        // 메인 다이얼로그 패널 화면 중앙 정렬 보장
        _mainPanel = transform.Find("Panel");
        if (_mainPanel != null)
        {
            var pRect = _mainPanel.GetComponent<RectTransform>();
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

        _currentFontToUse = _currentDraftRequest.fontAsset != null ? _currentDraftRequest.fontAsset : _customFont;
        if (_currentFontToUse == null)
        {
            _currentFontToUse = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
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

            if (_currentFontToUse != null)
            {
                foreach (var tmp in cardObj.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    tmp.font = _currentFontToUse;
                }
            }

            _spawnedCards.Add(cardObj);
        }

        if (_currentFontToUse != null)
        {
            if (_titleText != null) _titleText.font = _currentFontToUse;
            if (_guideText != null) _guideText.font = _currentFontToUse;
            if (_countText != null) _countText.font = _currentFontToUse;
            if (_confirmLabelText != null) _confirmLabelText.font = _currentFontToUse;
        }

        SetupMapViewButton();
        UpdateSelectionUI();

        _confirmButton.onClick.RemoveAllListeners();
        _confirmButton.onClick.AddListener(OnConfirmClicked);
    }

    /// <summary>
    /// 카드 선택 패널에 '맵 둘러보기' 버튼을 생성하고 배치합니다.
    /// </summary>
    private void SetupMapViewButton()
    {
        if (_confirmButton == null) return;

        if (_mapViewButton == null)
        {
            var confirmRect = _confirmButton.GetComponent<RectTransform>();
            Vector2 origPos = confirmRect.anchoredPosition;
            float btnWidth = confirmRect.sizeDelta.x;
            if (btnWidth < 100f) btnWidth = 180f;

            // 확인 버튼과 맵 둘러보기 버튼이 나란히 배치되도록 위치 조정
            confirmRect.anchoredPosition = new Vector2(btnWidth * 0.55f, origPos.y);

            GameObject mapBtnObj = Instantiate(_confirmButton.gameObject, _confirmButton.transform.parent);
            mapBtnObj.name = "Btn_MapView";
            var mapBtnRect = mapBtnObj.GetComponent<RectTransform>();
            mapBtnRect.anchoredPosition = new Vector2(-btnWidth * 0.55f, origPos.y);

            _mapViewButton = mapBtnObj.GetComponent<Button>();
            var btnImg = mapBtnObj.GetComponent<Image>();
            if (btnImg != null)
            {
                btnImg.color = new Color(0.12f, 0.45f, 0.85f, 1.0f); // 세련된 블루/시안 색상
            }

            var label = mapBtnObj.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null)
            {
                label.text = "[맵 둘러보기 (V)]";
                if (_currentFontToUse != null) label.font = _currentFontToUse;
            }
        }

        _mapViewButton.interactable = true;
        _mapViewButton.onClick.RemoveAllListeners();
        _mapViewButton.onClick.AddListener(EnterMapViewMode);
    }

    /// <summary>
    /// 자유 맵 둘러보기 모드로 진입합니다.
    /// 카드 선택 패널과 어두운 딤(Dim) 배경을 모두 숨겨 3D 월드를 100% 밝고 선명하게 표시하며,
    /// 카메라를 자유 비행 모드로 전환합니다.
    /// </summary>
    public void EnterMapViewMode()
    {
        if (_isViewingMap) return;
        _isViewingMap = true;

        CreateOrShowMapViewOverlay();

        // 팝업 하위의 모든 요소(어두운 딤 배경 'Dim', 메인 다이얼로그 'Panel' 등)를 숨겨 화면 어두움을 완전히 제거!
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (_mapViewOverlay != null && child == _mapViewOverlay.transform) continue;
            child.gameObject.SetActive(false);
        }

        // 혹시 루트에 Image(딤 배경) 컴포넌트가 붙어있다면 비활성화
        var rootImg = GetComponent<Image>();
        if (rootImg != null) rootImg.enabled = false;

        _mapViewOverlay.SetActive(true);

        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.EnterFreeMapViewMode();
        }

        Debug.Log("<color=cyan>[맵 둘러보기]</color> 자유 관전 모드 시작 (어두운 딤 제거 및 조작 동결 완료)");
    }

    /// <summary>
    /// 자유 맵 둘러보기 모드를 종료하고 카드 선택 팝업으로 복귀합니다.
    /// 선택했던 카드 상태는 100% 보존됩니다.
    /// </summary>
    public void ExitMapViewMode()
    {
        if (!_isViewingMap) return;
        _isViewingMap = false;

        if (_mapViewOverlay != null)
            _mapViewOverlay.SetActive(false);

        // 팝업 하위의 모든 요소(Dim, Panel 등) 다시 활성화
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (_mapViewOverlay != null && child == _mapViewOverlay.transform) continue;
            child.gameObject.SetActive(true);
        }

        var rootImg = GetComponent<Image>();
        if (rootImg != null) rootImg.enabled = true;

        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.ExitFreeMapViewMode();
        }

        UpdateSelectionUI();
        Debug.Log("<color=cyan>[맵 둘러보기 종료]</color> 카드 패 선택 화면으로 복귀했습니다.");
    }

    /// <summary>
    /// 맵 둘러보기 화면 상단에 떠 있는 조작 안내 바와 복귀 버튼 생성
    /// </summary>
    private void CreateOrShowMapViewOverlay()
    {
        if (_mapViewOverlay == null)
        {
            _mapViewOverlay = new GameObject("MapViewOverlay", typeof(RectTransform));
            _mapViewOverlay.transform.SetParent(transform, false);

            var overlayRect = _mapViewOverlay.GetComponent<RectTransform>();
            overlayRect.anchorMin = new Vector2(0.5f, 1f);
            overlayRect.anchorMax = new Vector2(0.5f, 1f);
            overlayRect.pivot = new Vector2(0.5f, 1f);
            overlayRect.anchoredPosition = new Vector2(0f, -25f);
            overlayRect.sizeDelta = new Vector2(880f, 75f);

            // 반투명 다크 배경 패널
            var bgImg = _mapViewOverlay.AddComponent<Image>();
            bgImg.color = new Color(0.08f, 0.10f, 0.16f, 0.92f);

            // 조작 가이드 텍스트
            var textObj = new GameObject("GuideText", typeof(RectTransform));
            textObj.transform.SetParent(_mapViewOverlay.transform, false);
            var textRect = textObj.GetComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0f, 0f);
            textRect.anchorMax = new Vector2(0.72f, 1f);
            textRect.offsetMin = new Vector2(20f, 6f);
            textRect.offsetMax = new Vector2(0f, -6f);

            var guideTmp = textObj.AddComponent<TextMeshProUGUI>();
            guideTmp.alignment = TextAlignmentOptions.MidlineLeft;
            guideTmp.text = "<b><size=115%><color=#38BDF8>[맵 둘러보기 모드]</color></size></b>\n<size=82%><color=#CBD5E1>W, A, S, D: 수평 이동 | Q, E: 높이 조절 | Shift: 가속 | 우클릭: 회전 | 휠: 줌</color></size>";
            if (_currentFontToUse != null) guideTmp.font = _currentFontToUse;

            // 카드 선택으로 돌아가기 버튼
            var returnBtnObj = new GameObject("Btn_ReturnToDraft", typeof(RectTransform), typeof(Image), typeof(Button));
            returnBtnObj.transform.SetParent(_mapViewOverlay.transform, false);
            var returnRect = returnBtnObj.GetComponent<RectTransform>();
            returnRect.anchorMin = new Vector2(0.74f, 0.15f);
            returnRect.anchorMax = new Vector2(0.98f, 0.85f);
            returnRect.offsetMin = Vector2.zero;
            returnRect.offsetMax = Vector2.zero;

            var returnImg = returnBtnObj.GetComponent<Image>();
            returnImg.color = new Color(0.85f, 0.25f, 0.25f, 1.0f); // 선명한 레드/코랄

            var btnTextObj = new GameObject("Text", typeof(RectTransform));
            btnTextObj.transform.SetParent(returnBtnObj.transform, false);
            var btnTextRect = btnTextObj.GetComponent<RectTransform>();
            btnTextRect.anchorMin = Vector2.zero;
            btnTextRect.anchorMax = Vector2.one;
            btnTextRect.offsetMin = Vector2.zero;
            btnTextRect.offsetMax = Vector2.zero;

            var returnTmp = btnTextObj.AddComponent<TextMeshProUGUI>();
            returnTmp.alignment = TextAlignmentOptions.Center;
            returnTmp.text = "<b>카드 선택 복귀 (ESC)</b>";
            returnTmp.fontSize = 15f;
            returnTmp.color = Color.white;
            if (_currentFontToUse != null) returnTmp.font = _currentFontToUse;

            var returnBtn = returnBtnObj.GetComponent<Button>();
            returnBtn.onClick.AddListener(ExitMapViewMode);
        }

        _mapViewOverlay.SetActive(true);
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

        IsDraftActive = false;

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

    private void OnDisable()
    {
        IsDraftActive = false;
        if (_isViewingMap)
        {
            ExitMapViewMode();
        }
    }

    private void OnDestroy()
    {
        IsDraftActive = false;
        if (_isViewingMap && HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.ExitFreeMapViewMode();
            _isViewingMap = false;
        }
    }
}

