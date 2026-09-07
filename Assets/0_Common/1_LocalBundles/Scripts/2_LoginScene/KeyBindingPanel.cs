using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 키바인딩 설정 패널. KeyBindingMng.PlayerControls의 "Player" 액션맵을 순회해서
/// 액션별로(Move/Attack 등) 리바인딩 행을 런타임에 생성합니다.
/// 액션이나 키가 추가돼도 씬/인스펙터를 다시 손댈 필요가 없습니다.
/// </summary>
public class KeyBindingPanel : MonoBehaviour
{
    class BindingRow
    {
        public InputAction action;
        public int bindingIndex;
        public KeyBindingRowView view;
    }

    /// <summary>
    /// 행(헤더/버튼)이 생성될 부모. Content(VerticalLayoutGroup + ContentSizeFitter) 할당.
    /// </summary>
    [SerializeField] private RectTransform _contentRoot;

    [SerializeField] private TextMeshProUGUI _errorText;

    /// <summary>
    /// 리바인딩 행 프리팹(KeyBindingRowView). Assets/0_Common/1_LocalBundles/Prefabs/Keybinding/KeyBindingRow.prefab.
    /// </summary>
    [SerializeField] private KeyBindingRowView _rowPrefab;

    /// <summary>
    /// 액션 헤더 프리팹(KeyBindingHeaderView). Assets/0_Common/1_LocalBundles/Prefabs/Keybinding/KeyBindingHeader.prefab.
    /// </summary>
    [SerializeField] private KeyBindingHeaderView _headerPrefab;

    const string HeaderKeyPrefix = "key_binding_header_";
    const string RowKeyPrefix = "key_binding_";

    static readonly string[] NonRebindableDevicePrefixes = { "<Gamepad>", "<Joystick>", "<XRController>", "<Touchscreen>" };

    readonly List<BindingRow> _rows = new List<BindingRow>();

    InputActionRebindingExtensions.RebindingOperation _activeRebind;

    void Awake()
    {
        BuildRows();
    }

    void OnEnable()
    {
        RefreshLabels();
        if (_errorText != null)
            _errorText.gameObject.SetActive(false);
    }

    public void Close()
    {
        _activeRebind?.Cancel();
    }

    /// <summary>
    /// Player 액션맵의 모든 액션을 순회하며 헤더 + 리바인딩 행을 생성합니다.
    /// 게임패드/조이스틱/XR/터치 바인딩은 리바인딩 대상이 아니므로 건너뜁니다.
    /// </summary>
    void BuildRows()
    {
        var actionMap = KeyBindingMng.I.PlayerControls.FindActionMap("Player");
        foreach (var action in actionMap.actions)
        {
            CreateHeader(HeaderKeyPrefix + action.name.ToLowerInvariant());

            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                var binding = bindings[i];
                if (binding.isComposite)
                    continue;
                if (IsNonRebindableDevice(binding.effectivePath))
                    continue;

                //!< 합성 바인딩의 방향 파트(Up/Down/Left/Right)만 라벨 키를 붙인다. 단일 바인딩은 헤더만으로 충분.
                var labelKey = binding.isPartOfComposite && !string.IsNullOrEmpty(binding.name)
                    ? RowKeyPrefix + binding.name.ToLowerInvariant()
                    : null;

                CreateRow(action, i, labelKey);
            }
        }
    }

    bool IsNonRebindableDevice(string path)
    {
        foreach (var prefix in NonRebindableDevicePrefixes)
        {
            if (path.StartsWith(prefix))
                return true;
        }
        return false;
    }

    void CreateHeader(string labelKey)
    {
        var view = Instantiate(_headerPrefab, _contentRoot);
        view.SetLabelKey(labelKey);
    }

    void CreateRow(InputAction action, int bindingIndex, string labelKey)
    {
        var view = Instantiate(_rowPrefab, _contentRoot);
        view.SetLabelKey(labelKey);

        var row = new BindingRow { action = action, bindingIndex = bindingIndex, view = view };
        _rows.Add(row);
        view.BindRebind(() => StartRebind(row));
    }

    void RefreshLabels()
    {
        foreach (var row in _rows)
        {
            row.view.SetKeyText(InputControlPath.ToHumanReadableString(
                row.action.bindings[row.bindingIndex].effectivePath,
                InputControlPath.HumanReadableStringOptions.OmitDevice));
        }
    }

    void StartRebind(BindingRow row)
    {
        row.view.SetKeyText("키를 누르세요...");

        // 활성화된 액션은 리바인딩할 수 없으므로(InputSystem 제약), 리바인딩 동안 잠시 비활성화한다.
        bool wasEnabled = row.action.enabled;
        if (wasEnabled)
            row.action.Disable();

        _activeRebind = row.action.PerformInteractiveRebinding(row.bindingIndex)
            .WithControlsExcluding("Mouse")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnCancel(op =>
            {
                _activeRebind = null;
                if (wasEnabled)
                    row.action.Enable();
                RefreshLabels();
            })
            .OnComplete(op =>
            {
                _activeRebind = null;

                var newPath = row.action.bindings[row.bindingIndex].effectivePath;
                row.action.RemoveBindingOverride(row.bindingIndex);

                if (!KeyBindingMng.I.TryRebind(row.action, row.bindingIndex, newPath, out var error))
                    ShowError(error);

                if (wasEnabled)
                    row.action.Enable();

                RefreshLabels();
            })
            .Start();
    }

    void ShowError(string message)
    {
        _errorText.text = message;
        _errorText.gameObject.SetActive(true);
        CancelInvoke(nameof(HideError));
        Invoke(nameof(HideError), 2f);
    }

    void HideError()
    {
        _errorText.gameObject.SetActive(false);
    }
}
