using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 모바일 및 터치 환경용 우하단 점프 / 상호작용(렛지 오르기) 통합 버튼.
/// 짧게 누르면 숏점프, 길게 누르면 하이점프가 발동하며,
/// 기어오를 수 있는 턱(Ledge) 근처에서는 자동으로 [▲ 오르기] 상호작용 모드로 전환됩니다.
/// </summary>
public class HMobileJumpButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [Header("[참조]")]
    public HPlatformerPlayer targetPlayer;
    public Image backgroundImage;
    public Image innerRingImage;
    public TextMeshProUGUI labelText;

    private bool _isPressed = false;
    private int _activePointerId = -999;
    private bool _wasLedgeMode = false;

    private static readonly Color NormalBgColor = new Color(0.10f, 0.16f, 0.26f, 0.78f);
    private static readonly Color PressedBgColor = new Color(0.18f, 0.36f, 0.58f, 0.92f);
    private static readonly Color InteractBgColor = new Color(0.08f, 0.34f, 0.44f, 0.88f);

    private static readonly Color NormalRingColor = new Color(0.38f, 0.78f, 1.0f, 0.85f);
    private static readonly Color InteractRingColor = new Color(1.0f, 0.88f, 0.22f, 0.95f);

    private void Start()
    {
        ResolvePlayer();
        UpdateVisualState(force: true);
    }

    private void ResolvePlayer()
    {
        if (targetPlayer == null)
            targetPlayer = FindFirstObjectByType<HPlatformerPlayer>();
    }

    private void Update()
    {
        ResolvePlayer();
        UpdateVisualState(force: false);
    }

    private void UpdateVisualState(bool force)
    {
        bool isLedgeMode = targetPlayer != null && targetPlayer.HasLedgeTarget;
        if (!force && isLedgeMode == _wasLedgeMode) return;
        _wasLedgeMode = isLedgeMode;

        if (labelText != null)
        {
            if (isLedgeMode)
            {
                labelText.text = "<size=68%><color=#FFEE00>▲ INTERACT</color></size>\n<b>오르기</b>";
            }
            else
            {
                labelText.text = "<size=62%><color=#90CDF4>JUMP / 오르기</color></size>\n<b>점프</b>";
            }
        }

        if (!_isPressed)
        {
            if (backgroundImage != null)
                backgroundImage.color = isLedgeMode ? InteractBgColor : NormalBgColor;
            if (innerRingImage != null)
                innerRingImage.color = isLedgeMode ? InteractRingColor : NormalRingColor;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (_isPressed && _activePointerId != eventData.pointerId) return;

        _isPressed = true;
        _activePointerId = eventData.pointerId;
        transform.localScale = Vector3.one * 0.92f;

        if (backgroundImage != null)
            backgroundImage.color = PressedBgColor;

        ResolvePlayer();
        if (targetPlayer != null)
        {
            targetPlayer.OnMobileJumpDown();
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!_isPressed || eventData.pointerId != _activePointerId) return;
        ReleaseJump();
    }

    private void OnDisable()
    {
        if (_isPressed)
        {
            ReleaseJump();
        }
    }

    private void ReleaseJump()
    {
        _isPressed = false;
        _activePointerId = -999;
        transform.localScale = Vector3.one;

        bool isLedgeMode = targetPlayer != null && targetPlayer.HasLedgeTarget;
        if (backgroundImage != null)
            backgroundImage.color = isLedgeMode ? InteractBgColor : NormalBgColor;
        if (innerRingImage != null)
            innerRingImage.color = isLedgeMode ? InteractRingColor : NormalRingColor;

        ResolvePlayer();
        if (targetPlayer != null)
        {
            targetPlayer.OnMobileJumpUp();
        }
    }
}
