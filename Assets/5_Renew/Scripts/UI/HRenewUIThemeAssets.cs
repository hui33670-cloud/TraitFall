using UnityEngine;

/// <summary>
/// 5_Renew UI/HUD 스프라이트들을 타이틀/공통 UI 테마에서도 참조할 수 있도록 묶은 ScriptableObject입니다.
/// </summary>
[CreateAssetMenu(fileName = "RenewUIThemeAssets", menuName = "TraitFall/Renew UI Theme Assets")]
public class HRenewUIThemeAssets : ScriptableObject
{
    public const string ResourcePath = "RenewUIThemeAssets";

    [Header("Panels & Ribbons")]
    public Sprite panelBase;
    public Sprite questRibbon;
    public Sprite questRowBar;
    public Sprite btnRoundBlank;
    public Sprite divider;

    [Header("Progress & Sliders")]
    public Sprite barTrack;
    public Sprite barFill;
    public Sprite joystickKnob;

    [Header("Stars & Cards")]
    public Sprite starGold;
    public Sprite starSilver;
    public Sprite usesPill;
    public Sprite cardMedallion;
    public Sprite cardHoverGlow;

    private static HRenewUIThemeAssets _cached;
    private static bool _searched;

    public static HRenewUIThemeAssets Load()
    {
        if (!_searched || _cached == null)
        {
            _cached = Resources.Load<HRenewUIThemeAssets>(ResourcePath);
            _searched = true;
        }
        return _cached;
    }
}
