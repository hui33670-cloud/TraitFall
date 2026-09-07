using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using kgsh.localization;

/// <summary>
/// MsgBox 버튼 하나(Ok/Cancel/Apply/Custom 공용). UIMsgBox가 요청 버튼 개수만큼 동적으로 생성한다
/// (KeyBindingPanel이 행을 동적 생성하는 것과 같은 방식).
/// </summary>
public class UIMsgBoxBtnGroup : MonoBehaviour
{
    [SerializeField] private Button _button;
    [SerializeField] private TextMeshProUGUI _labelText;

    /// <summary>labelText와 같은 오브젝트에 붙는 로컬라이즈 컴포넌트(선택 — 로컬라이즈 안 쓰는 프로토타입 버튼이면 비워도 됨).</summary>
    [SerializeField] private TextLocalizer _labelLocalized;

    public void Setup(MsgBoxButtonData data, Action<MsgBoxButtonData> onClick)
    {
        if (!string.IsNullOrEmpty(data.labelKey) && _labelLocalized != null)
        {
            _labelLocalized.SetKey(data.labelKey);
        }
        else if (_labelText != null)
        {
            _labelText.text = data.label;
        }

        _button.onClick.RemoveAllListeners();
        _button.onClick.AddListener(() => onClick(data));
    }
}
