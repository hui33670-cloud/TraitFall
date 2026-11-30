using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 모바일 및 터치 환경용 우하단 점프 / 상호작용(렛지 오르기) 통합 버튼.
/// 텍스트 없이 직관적인 황금 도약 아이콘과 다크 옵시디언 톤으로 단순하고 일관되게 렌더링됩니다.
/// </summary>
public class HMobileJumpButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [Header("[참조]")]
    public HPlatformerPlayer targetPlayer;
    public Image backgroundImage;
    public Image innerRingImage;
    public Image iconImage;
    public TextMeshProUGUI labelText;
    public float touchHitboxPadding = 24f;
    [HideInInspector] public bool isInputBlocked = false;

    public void ForceRelease()
    {
        if (_isPressed) ReleaseJump();
    }

    private bool _isPressed = false;
    private int _activePointerId = -999;
    private bool _wasLedgeMode = false;

    private void Start()
    {
        ResolvePlayer();
        EnsureJumpIcon();
        var hitImg = backgroundImage != null ? backgroundImage : GetComponent<Image>();
        if (hitImg != null && touchHitboxPadding > 0f)
            hitImg.raycastPadding = new Vector4(-touchHitboxPadding, -touchHitboxPadding, -touchHitboxPadding, -touchHitboxPadding);
        UpdateVisualState(force: true);
    }

    public void EnsureJumpIcon()
    {
        // 인스펙터에서 이미 아이콘과 배경이 세팅된 경우 크기·라벨·레이어를 건드리지 않고 유지
        if (iconImage != null && backgroundImage != null)
            return;

        // 1. 텍스트 완전 비활성화 (글씨 제거)
        if (labelText != null)
        {
            labelText.gameObject.SetActive(false);
        }

        Transform labelChild = transform.Find("Label_TMP");
        if (labelChild != null)
        {
            labelChild.gameObject.SetActive(false);
        }

        // 2. 중복/겹침 레이어 비활성화 (CenterFill 및 InnerRing 제거하여 원형 겹침 문제 완전 해결)
        Transform centerFill = transform.Find("CenterFill");
        if (centerFill != null)
        {
            centerFill.gameObject.SetActive(false);
        }

        if (innerRingImage != null)
        {
            innerRingImage.gameObject.SetActive(false);
        }
        Transform innerRingChild = transform.Find("InnerRing");
        if (innerRingChild != null)
        {
            innerRingChild.gameObject.SetActive(false);
        }

        // 3. 점프 아이콘 이미지 확보 및 설정
        if (iconImage == null)
        {
            Transform existingIcon = transform.Find("JumpIcon");
            if (existingIcon != null)
            {
                iconImage = existingIcon.GetComponent<Image>();
            }
            else
            {
                var iconObj = new GameObject("JumpIcon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(transform, false);
                iconImage = iconObj.GetComponent<Image>();
            }
        }

        if (iconImage != null)
        {
            var rt = iconImage.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(128f, 128f);

            var spr = Resources.Load<Sprite>("UI/icon_jump_action");
            if (spr != null)
            {
                iconImage.sprite = spr;
            }
            iconImage.color = Color.white;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            iconImage.transform.SetAsLastSibling();
        }

        // 4. 어두운 던전 톤 컨트롤 베이스 스프라이트 적용
        if (backgroundImage != null)
        {
            var baseSpr = Resources.Load<Sprite>("UI/btn_control_base");
            if (baseSpr != null) backgroundImage.sprite = baseSpr;
            backgroundImage.color = Color.white;
        }
    }

    private void ResolvePlayer()
    {
        if (targetPlayer == null)
            targetPlayer = HPlatformerPlayer.I != null ? HPlatformerPlayer.I : FindFirstObjectByType<HPlatformerPlayer>();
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

        // 인스펙터의 labelText 표시 상태를 그대로 유지합니다.

        if (iconImage != null)
        {
            iconImage.color = isLedgeMode ? new Color(1.0f, 0.88f, 0.35f, 1f) : Color.white;
        }

        if (!_isPressed)
        {
            if (backgroundImage != null)
                backgroundImage.color = isLedgeMode ? new Color(1.15f, 1.15f, 1.15f, 1f) : Color.white;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (isInputBlocked)
        {
            HStage1InteractiveTutorial.NotifyBlockedAction("jump");
            return;
        }
        if (_isPressed && _activePointerId != eventData.pointerId) return;

        if (HStage1InteractiveTutorial.TryConsumePausedJumpPress())
        {
            _isPressed = true;
            _activePointerId = eventData.pointerId;
            transform.localScale = Vector3.one * 0.92f;
            if (backgroundImage != null)
                backgroundImage.color = new Color(0.85f, 0.85f, 0.85f, 1f);
            if (iconImage != null)
                iconImage.rectTransform.localScale = Vector3.one * 0.92f;
            return;
        }

        _isPressed = true;
        _activePointerId = eventData.pointerId;
        transform.localScale = Vector3.one * 0.92f;

        if (backgroundImage != null)
            backgroundImage.color = new Color(0.85f, 0.85f, 0.85f, 1f);

        if (iconImage != null)
            iconImage.rectTransform.localScale = Vector3.one * 0.92f;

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
            ReleaseJump();
    }

    private void ReleaseJump()
    {
        _isPressed = false;
        _activePointerId = -999;
        transform.localScale = Vector3.one;

        if (backgroundImage != null)
            backgroundImage.color = Color.white;

        if (iconImage != null)
            iconImage.rectTransform.localScale = Vector3.one;

        ResolvePlayer();
        if (targetPlayer != null)
        {
            targetPlayer.OnMobileJumpUp();
        }
    }
}
