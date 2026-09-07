using UnityEngine;
using kgsh.localization;

/// <summary>
/// KeyBindingHeader 프리팹의 필드 참조. KeyBindingPanel이 Instantiate해서 채운다.
/// 헤더 라벨의 로컬라이제이션은 headerLabel에 붙은 TextLocalizer가 처리한다.
/// </summary>
public class KeyBindingHeaderView : MonoBehaviour
{
    [SerializeField] private TextLocalizer _headerLabel;

    public void SetLabelKey(string key)
    {
        _headerLabel.SetKey(key);
    }
}
