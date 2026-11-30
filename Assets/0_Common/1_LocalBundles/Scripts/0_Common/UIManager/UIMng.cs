using System;
using System.Collections.Generic;
using UnityEngine;
using kgsh;

/// <summary>
/// UI 레이어 매니저(TableMng와 같은 이유로 MonoBehaviour 싱글톤이 아닌 static class — Canvas가
/// 씬마다 개별 배치되므로 씬 GameObject 라이프사이클과 무관한 전역 로직만 여기 둔다).
/// Canvas 계층(UI_ 프리팹)은 씬마다 배치되고, 각 씬의 UIRoot.Awake()가 Bind()로
/// 레이어 트랜스폼·프리팹을 등록한다. 씬이 바뀌면 UIRoot.OnDestroy() → Unbind()로 정리된다.
/// <para>레이어 우선순위(위→아래): MsgBox(큐, SafeArea 밖 전체화면, 버튼으로만 닫힘 — Cancel 입력을 삼킴) &gt;
/// Popup &gt; NormalField(인덱스별 1개, 높은 인덱스 우선) &gt; Fixed(항상 켜짐, Cancel로 안 닫힘)</para>
/// <para>Popup(메시지/선택/결과/결과+보상 변형)은 별도 레이어가 아니라 FrontField(NormalField 2) 자리에
/// 렌더링된다 — 인게임 결과창/단순 메시지용 관례 슬롯이라 SafeArea 안쪽에 뜬다. MsgBox와 달리
/// 풀링하지 않고 타입당 1개 인스턴스를 씬 로드 시 워밍업해 캐시한다.</para>
/// </summary>
/// <summary>
/// UIRoot 레이어. Fixed=항상 떠 있는 고정 UI / Normal0=고정 UI에서 여는 세부 UI /
/// Normal1=세부 UI에서 여는 팝업 UI / Front=단순 팝업(FrontField) / MsgBox=메시지 박스.
/// </summary>
public enum E_UIField
{
    Fixed,
    Normal0,
    Normal1,
    Front,
    MsgBox,
}

public static class UIMng
{
    /// <summary>팝업이 렌더링되는 NormalField 인덱스 — FrontField(결과창/단순 메시지용 관례 슬롯).</summary>
    const int PopupFieldIndex = 2;

    static Transform _fixedField;
    static Transform[] _normalFields = Array.Empty<Transform>();
    static Transform _msgBoxField;

    //!< 닫힌 MsgBox는 Destroy하지 않고 Pooling에 비활성 상태로 보관했다가 다음 요청 때 재사용한다.
    static Pooling<UIMsgBox> _msgBoxPool;

    //!< 팝업은 풀링하지 않는다(모달·1개씩). 타입당 1개 인스턴스를 씬 로드 시 비활성으로 만들어 캐시.
    static readonly Dictionary<Type, UIPopupBase> _popupCache = new Dictionary<Type, UIPopupBase>();

    static readonly Queue<MsgBoxRequest> _msgBoxQueue = new Queue<MsgBoxRequest>();
    static readonly Queue<UIPopupRequest> _popupQueue = new Queue<UIPopupRequest>();

    static UIMsgBox _activeMsgBox;
    static UIPopupBase _activePopup;
    static UIPopupRequest _activePopupRequest;
    static GameObject[] _fieldInstances = Array.Empty<GameObject>();

    /// <summary>씬의 UIRoot가 Awake에서 호출. 레이어 트랜스폼/프리팹을 등록하고 이전 씬의 큐 상태를 비운다.</summary>
    public static void Bind(Transform fixedField, Transform[] normalFields, Transform msgBoxField,
        UIMsgBox msgBoxPrefab, UIPopupBase[] popupPrefabs)
    {
        _fixedField = fixedField;
        _normalFields = normalFields ?? Array.Empty<Transform>();
        _msgBoxField = msgBoxField;

        _fieldInstances = new GameObject[_normalFields.Length];

        _msgBoxQueue.Clear();
        _popupQueue.Clear();
        _activeMsgBox = null;
        _activePopup = null;
        _activePopupRequest = null;

        //!< 씬마다 새 풀을 만든다 — 이전 풀에 담긴 인스턴스는 이전 씬 소속이라 재사용할 수 없다.
        _msgBoxPool = msgBoxPrefab != null ? new Pooling<UIMsgBox>(msgBoxPrefab, _msgBoxField) : null;

        _popupCache.Clear();
        if (popupPrefabs != null && IsValidField(PopupFieldIndex))
        {
            var popupParent = _normalFields[PopupFieldIndex];
            foreach (var prefab in popupPrefabs)
            {
                if (prefab == null)
                    continue;

                var instance = UnityEngine.Object.Instantiate(prefab, popupParent);
                WarmUpPopup(instance);
                _popupCache[prefab.RequestType] = instance;
            }
        }
    }

    //!< 최초 역직렬화·레이아웃·TMP 생성을 씬 로드 시점에 치르고 비활성으로 되돌린다(첫 표시 히칭 방지).
    static void WarmUpPopup(UIPopupBase instance)
    {
        var canvasGroup = instance.GetComponent<CanvasGroup>();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
        }
        Canvas.ForceUpdateCanvases();
        instance.gameObject.SetActive(false);
    }

    /// <summary>런타임에 생성된 팝업 인스턴스를 캐시에 등록합니다.</summary>
    public static void RegisterPopupInstance(UIPopupBase instance)
    {
        if (instance == null) return;
        WarmUpPopup(instance);
        _popupCache[instance.RequestType] = instance;
    }


    /// <summary>씬 전환(UIRoot.OnDestroy) 시 호출. 파괴된 트랜스폼/프리팹 참조를 끊는다.</summary>
    public static void Unbind()
    {
        _fixedField = null;
        _normalFields = Array.Empty<Transform>();
        _msgBoxField = null;
        _fieldInstances = Array.Empty<GameObject>();

        _msgBoxQueue.Clear();
        _popupQueue.Clear();
        _activeMsgBox = null;
        _activePopup = null;
        _activePopupRequest = null;
        //!< 풀에 담긴 인스턴스는 씬 소속 트랜스폼의 자식이라 씬 언로드 시 함께 파괴된다.
        _msgBoxPool = null;
        //!< 캐시 인스턴스도 FrontField 자식이라 씬과 함께 파괴된다. 참조만 버린다.
        _popupCache.Clear();
    }

    // =========================================================================
    // MsgBox
    // =========================================================================

    public static void ShowMsgBox(MsgBoxRequest request)
    {
        if (request == null)
            return;

        _msgBoxQueue.Enqueue(request);
        TryShowNextMsgBox();
    }

    public static void CloseActiveMsgBox()
    {
        if (_activeMsgBox == null)
            return;

        //!< 먼저 참조를 비워서 애니메이션 도중 중복 Close 호출(HandleCancel 연타 등)을 막는다.
        var closingView = _activeMsgBox;
        var closingPool = _msgBoxPool;
        _activeMsgBox = null;

        //!< 실제 Pooling.Release()는 소멸 애니메이션이 끝난 뒤(콜백)에 수행한다.
        closingView.PlayExitAnimation(() =>
        {
            closingPool.Release(closingView);

            if (!TryShowNextMsgBox())
                TryShowNextPopup();
        });
    }

    static bool TryShowNextMsgBox()
    {
        if (_activeMsgBox != null || _msgBoxQueue.Count == 0 || _msgBoxPool == null)
            return false;

        var request = _msgBoxQueue.Dequeue();
        _activeMsgBox = _msgBoxPool.Get();
        _activeMsgBox.Setup(request);
        return true;
    }

    // =========================================================================
    // Popup (메시지 / 선택 / 결과 / 결과+보상 — FrontField 슬롯, 타입당 1개 캐시)
    // =========================================================================

    public static void ShowPopup(UIPopupRequest request)
    {
        if (request == null)
            return;

        _popupQueue.Enqueue(request);
        TryShowNextPopup();
    }

    public static void CloseActivePopup()
    {
        if (_activePopup == null)
            return;

        //!< 참조를 먼저 비워 애니메이션 도중 중복 Close(HandleCancel 연타 등)를 막는다.
        var closingView = _activePopup;
        var closingRequest = _activePopupRequest;
        _activePopup = null;
        _activePopupRequest = null;

        closingView.PlayExitAnimation(() =>
        {
            closingView.gameObject.SetActive(false);
            closingRequest.onClosed?.Invoke();
            TryShowNextPopup();
        });
    }

    static bool TryShowNextPopup()
    {
        if (_activeMsgBox != null || _activePopup != null)
            return false;
        if (!IsValidField(PopupFieldIndex))
            return false;

        while (_popupQueue.Count > 0)
        {
            var request = _popupQueue.Dequeue();
            if (!_popupCache.TryGetValue(request.GetType(), out var view) || view == null)
            {
                Debug.LogWarning($"[UIMng] 등록되지 않은 팝업 요청 타입: {request.GetType().Name} — UIRoot에 프리팹을 연결하세요.");
                continue;
            }

            _activePopup = view;
            _activePopupRequest = request;
            view.gameObject.SetActive(true);
            view.Show(request);
            return true;
        }

        return false;
    }

    // =========================================================================
    // NormalField
    // =========================================================================

    public static GameObject ShowField(int fieldIndex, GameObject prefab)
    {
        if (!IsValidField(fieldIndex) || prefab == null)
            return null;

        CloseField(fieldIndex);

        var instance = UnityEngine.Object.Instantiate(prefab, _normalFields[fieldIndex]);
        _fieldInstances[fieldIndex] = instance;
        return instance;
    }

    public static void CloseField(int fieldIndex)
    {
        if (!IsValidField(fieldIndex) || _fieldInstances[fieldIndex] == null)
            return;

        UnityEngine.Object.Destroy(_fieldInstances[fieldIndex]);
        _fieldInstances[fieldIndex] = null;
    }

    static bool IsValidField(int fieldIndex) => fieldIndex >= 0 && fieldIndex < _fieldInstances.Length;

    // =========================================================================
    // 레이어 트랜스폼 조회 (씬에 상시 배치하는 프리팹 패널을 올바른 필드에 붙일 때 사용)
    // =========================================================================

    /// <summary>
    /// 레이어 트랜스폼을 반환한다. UIRoot.Awake(Bind) 이전에 호출돼도 동작하도록,
    /// 바인딩 전이면 씬의 UIRoot 하위 경로(SafeAreaPanel/FixedField 등)로 직접 찾는다.
    /// 찾은 필드가 비활성이면 활성화한다(FixedField는 항상 켜져 있어야 함).
    /// </summary>
    public static Transform GetField(E_UIField field)
    {
        Transform result = null;
        switch (field)
        {
            case E_UIField.Fixed: result = _fixedField; break;
            case E_UIField.Normal0: result = _normalFields.Length > 0 ? _normalFields[0] : null; break;
            case E_UIField.Normal1: result = _normalFields.Length > 1 ? _normalFields[1] : null; break;
            case E_UIField.Front: result = _normalFields.Length > PopupFieldIndex ? _normalFields[PopupFieldIndex] : null; break;
            case E_UIField.MsgBox: result = _msgBoxField; break;
        }

        if (result == null)
        {
            var root = UnityEngine.Object.FindFirstObjectByType<UIRoot>(FindObjectsInactive.Include);
            if (root != null)
            {
                switch (field)
                {
                    case E_UIField.Fixed: result = root.transform.Find("SafeAreaPanel/FixedField"); break;
                    case E_UIField.Normal0: result = root.transform.Find("SafeAreaPanel/NormalField 0"); break;
                    case E_UIField.Normal1: result = root.transform.Find("SafeAreaPanel/NormalField 1"); break;
                    case E_UIField.Front: result = root.transform.Find("SafeAreaPanel/FrontField"); break;
                    case E_UIField.MsgBox: result = root.transform.Find("MsgBoxField"); break;
                }
            }
        }

        if (result != null && !result.gameObject.activeSelf)
            result.gameObject.SetActive(true);
        return result;
    }

    /// <summary>메시지 박스가 떠 있는지. 떠 있는 동안 다른 UI의 ESC/뒤로가기 처리는 무시해야 한다.</summary>
    public static bool IsMsgBoxOpen => _activeMsgBox != null;

    /// <summary>공용 팝업이 떠 있는지.</summary>
    public static bool IsPopupOpen => _activePopup != null;

    /// <summary>MsgBox를 띄울 수 있는 상태인지(UIRoot 바인딩 + MsgBox 프리팹 연결).</summary>
    public static bool CanShowMsgBox => _msgBoxPool != null;

    /// <summary>
    /// [확인]/[취소] 2버튼 확인용 MsgBox. 되돌릴 수 없는 동작(진행도 초기화, 타이틀로 나가기 등) 전에 사용한다.
    /// MsgBox를 띄울 수 없는 상태면 false를 반환한다(호출부가 대체 처리).
    /// </summary>
    public static bool ShowConfirm(string message, Action onConfirm, string confirmLabel = "확인", string cancelLabel = "취소", Action onCancel = null)
    {
        if (!CanShowMsgBox)
            return false;

        var request = new MsgBoxRequest { message = message };
        request.buttons.Add(new MsgBoxButtonData(MsgBoxButtonType.Cancel, label: cancelLabel, onClick: onCancel));
        request.buttons.Add(new MsgBoxButtonData(MsgBoxButtonType.Ok, label: confirmLabel, onClick: onConfirm));
        ShowMsgBox(request);
        return true;
    }

    // =========================================================================
    // Cancel (PC ESC / 모바일 뒤로가기)
    // =========================================================================

    public static void HandleCancel()
    {
        //!< MsgBox는 Ok/Cancel/Apply 등 버튼으로 명시적으로 선택해야 하는 대화상자라
        //!< ESC/뒤로가기로는 닫히지 않는다 — 떠 있는 동안은 Cancel 입력 자체를 삼키고
        //!< 그 아래 레이어(Popup/NormalField)도 건드리지 않는다.
        if (_activeMsgBox != null)
            return;

        if (_activePopup != null)
        {
            //!< cancelable == false면 Cancel 입력을 삼키고 아래 레이어도 건드리지 않는다(MsgBox와 동일 정책).
            if (_activePopupRequest != null && _activePopupRequest.cancelable)
                CloseActivePopup();
            return;
        }

        for (int i = _fieldInstances.Length - 1; i >= 0; i--)
        {
            if (_fieldInstances[i] != null)
            {
                CloseField(i);
                return;
            }
        }
    }
}
