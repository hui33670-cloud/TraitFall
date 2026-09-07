using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using kgsh.localization;

/// <summary>
/// KeyBindingRow 프리팹의 필드 참조. KeyBindingPanel이 Instantiate해서 채운다.
/// 방향 라벨의 로컬라이제이션은 directionLabel에 붙은 TextLocalizer가 처리한다.
/// </summary>
public class KeyBindingRowView : MonoBehaviour
{
    [SerializeField] private TextLocalizer _directionLabel;
    [SerializeField] private Button _rebindButton;
    [SerializeField] private TextMeshProUGUI _keyLabel;

    /// <summary>
    /// key가 비어있으면(합성 바인딩의 방향 파트가 아닌 단일 바인딩) 라벨을 비워둔다.
    /// </summary>
    public void SetLabelKey(string key)
    {
        if (string.IsNullOrEmpty(key))
            return;

        _directionLabel.SetKey(key);
    }

    /// <summary>리바인딩 버튼 클릭 콜백을 연결한다.</summary>
    public void BindRebind(UnityAction onClick)
    {
        _rebindButton.onClick.AddListener(onClick);
    }

    /// <summary>현재 키 이름(또는 "키를 누르세요..." 같은 상태 문구)을 표시한다.</summary>
    public void SetKeyText(string text)
    {
        _keyLabel.text = text;
    }
}
