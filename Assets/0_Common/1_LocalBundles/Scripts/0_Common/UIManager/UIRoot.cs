using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 씬의 UI_ 오브젝트(Canvas 바로 아래, UI_ 프리팹의 루트)에 붙는 바인더.
/// UI_ 아래에 SafeArea 적용을 받는 SafeAreaPanel(Fixed/NormalField 0~2)과, SafeArea 밖에서
/// 전체화면으로 뜨는 MsgBoxField가 형제로 존재한다.
/// Awake에서 레이어 트랜스폼·프리팹을 UIMng에 등록하고, InputSystem_Actions의 UI/Cancel 액션
/// (PC ESC·모바일 뒤로가기 공용)을 구독해서 UIMng.HandleCancel()로 전달한다.
/// </summary>
public class UIRoot : MonoBehaviour
{
    [SerializeField] private Transform _fixedField;

    /// <summary>NormalField 슬롯들. 개수는 인스펙터에서 자유롭게 늘리거나 줄일 수 있다(현재 3개: 0~2).
    /// 인덱스 2(하이어라키상 이름은 "FrontField")는 관례상 Popup(결과창/단순 메시지)이 렌더링되는 자리다.</summary>
    [SerializeField] private Transform[] _normalFields;

    /// <summary>SafeAreaPanel 밖(형제 노드)에 있는 전체화면 MsgBox 컨테이너 — 노치까지 덮는 딤 배경용.</summary>
    [SerializeField] private Transform _msgBoxField;

    [SerializeField] private UIMsgBox _msgBoxPrefab;

    /// <summary>FrontField 팝업 변형 프리팹. UIMng이 타입당 1개 인스턴스를 캐시한다(null 허용).</summary>
    [SerializeField] private UIPopupMessage _messagePopupPrefab;
    [SerializeField] private UIPopupChoice _choicePopupPrefab;
    [SerializeField] private UIPopupResult _resultPopupPrefab;
    [SerializeField] private UIPopupReward _rewardPopupPrefab;
    [SerializeField] private UIPopupCardDraft _cardDraftPopupPrefab;

    /// <summary>InputSystem_Actions.inputactions 에셋 참조. UI/Cancel 액션을 여기서 찾아 구독한다
    /// (개별 액션 서브에셋 대신 에셋 전체를 참조 — EventSystem의 Input System UI Input Module도 같은 에셋을 쓴다).</summary>
    [SerializeField] private InputActionAsset _actionsAsset;

    InputAction _cancelAction;

    void Awake()
    {
        UIMng.Bind(_fixedField, _normalFields, _msgBoxField, _msgBoxPrefab,
            new UIPopupBase[] { _messagePopupPrefab, _choicePopupPrefab, _resultPopupPrefab, _rewardPopupPrefab, _cardDraftPopupPrefab });

        if (_actionsAsset != null)
            _cancelAction = _actionsAsset.FindActionMap("UI")?.FindAction("Cancel");
    }

    void OnEnable()
    {
        if (_cancelAction == null)
            return;

        _cancelAction.Enable();
        _cancelAction.performed += OnCancelPerformed;
    }

    void OnDisable()
    {
        if (_cancelAction == null)
            return;

        _cancelAction.performed -= OnCancelPerformed;
        //!< EventSystem의 Input System UI Input Module도 같은 액션(UI/Cancel)을 쓰므로 여기서 Disable하지 않는다.
    }

    void OnDestroy()
    {
        UIMng.Unbind();
    }

    void OnCancelPerformed(InputAction.CallbackContext ctx)
    {
        UIMng.HandleCancel();
    }
}
