using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// PopupButton 목록을 UI_PopupButton 인스턴스로 렌더링한다.
/// 버튼이 필요한 팝업 변형(결과/보상)이 공용으로 쓴다.
/// </summary>
public class UIPopupButtonBar : MonoBehaviour
{
    [SerializeField] private Transform _root;
    [SerializeField] private UIPopupButton _buttonPrefab;

    readonly List<UIPopupButton> _spawned = new List<UIPopupButton>();

    public void Setup(IReadOnlyList<PopupButton> buttons, Action<PopupButton> onClicked)
    {
        foreach (var spawned in _spawned)
        {
            if (spawned != null)
                Destroy(spawned.gameObject);
        }
        _spawned.Clear();

        if (buttons == null)
            return;

        var parent = _root != null ? _root : transform;
        foreach (var data in buttons)
        {
            var view = Instantiate(_buttonPrefab, parent);
            view.Setup(data, onClicked);
            _spawned.Add(view);
        }
    }
}
