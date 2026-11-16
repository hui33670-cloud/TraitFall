using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 리뉴얼 조이스틱 스킨 유지. HJoyStick과 같은 오브젝트(JoyStickImg)에 붙입니다.
///
/// HJoyStick.Start()가 받침/손잡이 스프라이트·색을 Resources의 옛 값으로 덮어쓰고 손잡이 크기를 110으로 고정합니다.
/// 기존 스크립트는 수정하지 않고, 이 컴포넌트가 씬(인스펙터)에서 설정한 값을 Awake에 기억했다가
/// HJoyStick.Start() 뒤(DefaultExecutionOrder)에 그대로 되돌립니다. 모양은 인스펙터에서 바꾸면 됩니다.
/// </summary>
[DefaultExecutionOrder(100)]
public class HRenewJoystickSkin : MonoBehaviour
{
    [SerializeField] private Image _baseImage;
    [SerializeField] private Image _knobImage;

    private Sprite _baseSprite;
    private Color _baseColor;
    private Sprite _knobSprite;
    private Color _knobColor;
    private Vector2 _knobSize;

    private void Awake()
    {
        if (_baseImage != null)
        {
            _baseSprite = _baseImage.sprite;
            _baseColor = _baseImage.color;
        }

        if (_knobImage != null)
        {
            _knobSprite = _knobImage.sprite;
            _knobColor = _knobImage.color;
            _knobSize = _knobImage.rectTransform.sizeDelta;
        }
    }

    private void Start()
    {
        RestoreSkin();
    }

    /// <summary>Awake에 기억한 인스펙터 값(스프라이트·색·손잡이 크기)으로 되돌립니다.</summary>
    public void RestoreSkin()
    {
        if (_baseImage != null)
        {
            _baseImage.sprite = _baseSprite;
            _baseImage.color = _baseColor;
        }

        if (_knobImage != null)
        {
            _knobImage.sprite = _knobSprite;
            _knobImage.color = _knobColor;
            _knobImage.rectTransform.sizeDelta = _knobSize;
        }
    }
}
