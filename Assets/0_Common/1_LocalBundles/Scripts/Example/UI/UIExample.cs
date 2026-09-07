using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UIRoot / UIMng 사용법 예제. 씬(Assets/Scenes/Example/UI.unity)의 버튼들에 연결되어
/// NormalField, MsgBox(2버튼/3버튼), Popup(메시지/선택/결과/결과+보상)을 각각 띄우는 방법을 보여준다.
/// 다른 Example 스크립트들과 마찬가지로 DebugMng 등 본편 매니저에 의존하지 않고
/// Debug.Log만 사용한다(1_LogoScene을 거치지 않고 이 씬만 재생해도 동작).
/// 문자열은 로컬라이제이션 없이 하드코딩했다 — 실제 게임 코드에서는
/// MsgBoxRequest.messageKey / PopupButton.labelKey 등으로 "Localize" 테이블을 사용한다.
/// </summary>
public class UIExample : MonoBehaviour
{
    [Header("1. Inventory -> NormalField 0")]
    [SerializeField] private Button _inventoryButton;
    [SerializeField] private GameObject _inventoryPrefab;

    [Header("2. MsgBox (2버튼 / 3버튼)")]
    [SerializeField] private Button _msgBox2ButtonsButton;
    [SerializeField] private Button _msgBox3ButtonsButton;

    [Header("3. Popup (메시지 / 선택 / 결과 / 결과+보상)")]
    [SerializeField] private Button _popupMessageButton;
    [SerializeField] private Button _popupChoiceButton;
    [SerializeField] private Button _popupResultButton;
    [SerializeField] private Button _popupRewardButton;

    [Header("4. 보상창 더미 스프라이트")]
    [SerializeField] private Sprite[] _dummyRewardIcons;

    void Awake()
    {
        if (_inventoryButton != null)
            _inventoryButton.onClick.AddListener(OnClickInventory);

        if (_msgBox2ButtonsButton != null)
            _msgBox2ButtonsButton.onClick.AddListener(OnClickMsgBox2Buttons);

        if (_msgBox3ButtonsButton != null)
            _msgBox3ButtonsButton.onClick.AddListener(OnClickMsgBox3Buttons);

        if (_popupMessageButton != null)
            _popupMessageButton.onClick.AddListener(OnClickPopupMessage);
        if (_popupChoiceButton != null)
            _popupChoiceButton.onClick.AddListener(OnClickPopupChoice);
        if (_popupResultButton != null)
            _popupResultButton.onClick.AddListener(OnClickPopupResult);
        if (_popupRewardButton != null)
            _popupRewardButton.onClick.AddListener(OnClickPopupReward);
    }

    /// <summary>
    /// NormalField 0에 인벤토리 프리팹을 등록/출력한다. 이미 다른 프리팹이 떠 있으면
    /// UIMng.ShowField 내부에서 먼저 CloseField(0)로 정리한 뒤 새로 Instantiate한다.
    /// 닫기는 인벤토리 프리팹의 InventoryExamplePanel(닫기 버튼)이나 ESC/뒤로가기(HandleCancel)로 한다.
    /// </summary>
    void OnClickInventory()
    {
        if (_inventoryPrefab == null)
        {
            Debug.LogError("[UIExample] inventoryPrefab이 비어있습니다.");
            return;
        }

        UIMng.ShowField(0, _inventoryPrefab);
        Debug.Log("[UIExample] Inventory -> UIMng.ShowField(0, inventoryPrefab)");
    }

    /// <summary>MsgBox 2버튼(확인/취소) 예제. 등장/소멸 애니메이션은 UIMsgBox가 DOTween으로 재생한다.</summary>
    void OnClickMsgBox2Buttons()
    {
        var request = new MsgBoxRequest
        {
            message = "메시지박스 2버튼 테스트입니다.",
        };
        request.buttons.Add(new MsgBoxButtonData(MsgBoxButtonType.Ok, label: "확인",
            onClick: () => Debug.Log("[UIExample] MsgBox(2버튼) 확인 클릭")));
        request.buttons.Add(new MsgBoxButtonData(MsgBoxButtonType.Cancel, label: "취소",
            onClick: () => Debug.Log("[UIExample] MsgBox(2버튼) 취소 클릭")));

        UIMng.ShowMsgBox(request);
    }

    /// <summary>MsgBox 3버튼(확인/취소/재시도) 예제 — 버튼 개수는 MsgBoxRequest.buttons에 몇 개든 담을 수 있다.</summary>
    void OnClickMsgBox3Buttons()
    {
        var request = new MsgBoxRequest
        {
            message = "메시지박스 3버튼 테스트입니다.",
        };
        request.buttons.Add(new MsgBoxButtonData(MsgBoxButtonType.Ok, label: "확인",
            onClick: () => Debug.Log("[UIExample] MsgBox(3버튼) 확인 클릭")));
        request.buttons.Add(new MsgBoxButtonData(MsgBoxButtonType.Custom, label: "재시도",
            onClick: () => Debug.Log("[UIExample] MsgBox(3버튼) 재시도 클릭")));
        request.buttons.Add(new MsgBoxButtonData(MsgBoxButtonType.Cancel, label: "취소",
            onClick: () => Debug.Log("[UIExample] MsgBox(3버튼) 취소 클릭")));

        UIMng.ShowMsgBox(request);
    }

    /// <summary>메시지출력 팝업 — 메시지 + 확인 버튼 1개. FrontField(NormalField 2) 자리에 렌더링된다.</summary>
    void OnClickPopupMessage()
    {
        UIMng.ShowPopup(new PopupMessageRequest
        {
            message = "팝업 메시지 테스트입니다.",
            confirmLabel = "확인",
            onConfirm = () => Debug.Log("[UIExample] Popup 메시지출력 확인 클릭"),
        });
    }

    /// <summary>선택창 팝업 — 로그라이크식 특성 카드 3장 중 하나 선택 → 확인. 건너뛰기/다시뽑기 버튼 포함.</summary>
    void OnClickPopupChoice()
    {
        var request = new PopupChoiceRequest { title = "특성을 선택하세요" };
        request.options.Add(new ChoiceOption("공격력 +15%", "기본 공격 피해가 증가합니다.", DummyIcon(0), ChoiceRarity.Common));
        request.options.Add(new ChoiceOption("이동속도 +20%", "더 빠르게 움직입니다.", DummyIcon(1), ChoiceRarity.Rare));
        request.options.Add(new ChoiceOption("처치 시 체력 회복", "적을 처치하면 체력을 5 회복합니다.", DummyIcon(2), ChoiceRarity.Epic));
        request.onSelect = opt => Debug.Log("[UIExample] Popup 선택창 - 선택: " + opt.title);
        request.onSkip = () => Debug.Log("[UIExample] Popup 선택창 - 건너뛰기");
        request.onReroll = () =>
        {
            Debug.Log("[UIExample] Popup 선택창 - 다시뽑기");
            OnClickPopupChoice();
        };
        UIMng.ShowPopup(request);
    }

    /// <summary>결과창 팝업 — 타이틀 + 요약 + 버튼들.</summary>
    void OnClickPopupResult()
    {
        var request = new PopupResultRequest
        {
            title = "스테이지 클리어",
            summary = "클리어 시간 01:23\n획득 점수 4,500",
        };
        request.buttons.Add(new PopupButton("다시하기", () => Debug.Log("[UIExample] Popup 결과창 - 다시하기")));
        request.buttons.Add(new PopupButton("다음", () => Debug.Log("[UIExample] Popup 결과창 - 다음")));
        UIMng.ShowPopup(request);
    }

    /// <summary>결과+보상창 팝업 — 결과창 + 보상 아이템 목록(더미 스프라이트). 수령은 명시적(cancelable=false).</summary>
    void OnClickPopupReward()
    {
        var request = new PopupRewardRequest
        {
            title = "스테이지 클리어",
            summary = "보상을 수령하세요",
            cancelable = false,
        };
        request.rewards.Add(new RewardItem { icon = DummyIcon(0), name = "골드", count = 500 });
        request.rewards.Add(new RewardItem { icon = DummyIcon(1), name = "포션", count = 3 });
        request.rewards.Add(new RewardItem { icon = DummyIcon(2), name = "열쇠", count = 1 });
        request.buttons.Add(new PopupButton("수령", () => Debug.Log("[UIExample] Popup 보상창 - 수령")));
        UIMng.ShowPopup(request);
    }

    Sprite DummyIcon(int index)
    {
        if (_dummyRewardIcons == null || _dummyRewardIcons.Length == 0)
            return null;
        return _dummyRewardIcons[index % _dummyRewardIcons.Length];
    }
}
