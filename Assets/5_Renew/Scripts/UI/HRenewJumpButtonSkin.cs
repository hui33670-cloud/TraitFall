using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 리뉴얼 점프 버튼 스킨 유지. HJumpInteractBtn(HMobileJumpButton)과 같은 오브젝트에 붙입니다.
///
/// HMobileJumpButton.Start()가 배경 스프라이트를 Resources의 옛 이미지로 덮어쓰기 때문에,
/// 기존 스크립트는 수정하지 않고 이 컴포넌트가 씬(인스펙터)에서 설정한 스프라이트를 Awake에 기억했다가
/// HMobileJumpButton.Start() 뒤(DefaultExecutionOrder)에 되돌립니다. 모양은 인스펙터에서 바꾸면 됩니다.
/// 누름 색 변화는 HMobileJumpButton이 그대로 처리하고,
/// 새 이미지에는 아이콘이 포함돼 있어 매달리기 가능 표시(아이콘 금색)는 버튼 맥동으로 대신 보여줍니다.
/// </summary>
[DefaultExecutionOrder(100)]
public class HRenewJumpButtonSkin : MonoBehaviour
{
    private const float PulseSpeed = 7f;

    [SerializeField] private HMobileJumpButton _jumpButton;
    [Tooltip("버튼 이미지가 표시되는 Image (HMobileJumpButton의 backgroundImage와 같은 것)")]
    [SerializeField] private Image _backgroundImage;
    [Tooltip("새 이미지와 겹치는 옛 레이어(아이콘, 링 등) — 시작 시 끔")]
    [SerializeField] private GameObject[] _hiddenObjects;

    [Header("매달리기 가능 표시")]
    [SerializeField] private RectTransform _pulseRect;
    [SerializeField] private float _pulseScale = 0.06f;

    private Sprite _backgroundSprite;
    private bool _isPulsing;

    private void Awake()
    {
        if (_backgroundImage != null) _backgroundSprite = _backgroundImage.sprite;
    }

    private void Start()
    {
        RestoreSkin();
    }

    private void Update()
    {
        if (_pulseRect == null || _jumpButton == null) return;

        var player = _jumpButton.targetPlayer;
        bool isLedgeMode = player != null && player.HasLedgeTarget;
        if (isLedgeMode)
        {
            float scale = 1f + (Mathf.Sin(Time.unscaledTime * PulseSpeed) * 0.5f + 0.5f) * _pulseScale;
            _pulseRect.localScale = new Vector3(scale, scale, 1f);
            _isPulsing = true;
        }
        else if (_isPulsing)
        {
            _pulseRect.localScale = Vector3.one;
            _isPulsing = false;
        }
    }

    /// <summary>Awake에 기억한 인스펙터 스프라이트로 되돌리고 겹치는 옛 레이어를 끕니다.</summary>
    public void RestoreSkin()
    {
        if (_backgroundImage != null && _backgroundSprite != null)
            _backgroundImage.sprite = _backgroundSprite;

        if (_hiddenObjects == null) return;
        for (int i = 0; i < _hiddenObjects.Length; i++)
        {
            if (_hiddenObjects[i] != null) _hiddenObjects[i].SetActive(false);
        }
    }
}
