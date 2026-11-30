using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using DG.Tweening;

/// <summary>
/// 던전 테마 UI 버튼의 터치/클릭 인터랙션 및 애니메이션 관리자.
/// 안드로이드/모바일 환경에 맞춰 마우스 오버 시 색상 변색(흰색 전환)을 원천 차단하고
/// 오직 스케일 피드백 및 테마 고유 색상만을 유지하도록 관리합니다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class HDungeonUIButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private RectTransform _rect;
    private Image _image;
    private Vector3 _originalScale = Vector3.one;
    private Color _normalColor = Color.white;
    private bool _isPressed = false;
    private bool _hasCustomNormalColor = false;
    private Vector2 _pointerDownPos;
    private bool _wasDragRelease = false;

    public bool WasDragRelease => _wasDragRelease;

    private void Awake()
    {
        _rect = GetComponent<RectTransform>();
        _image = GetComponent<Image>();
        _originalScale = Vector3.one;
        if (_image != null)
        {
            if (_hasCustomNormalColor) _image.color = _normalColor;
            else _normalColor = _image.color;
        }

        DisableButtonTransitions();
    }

    private void DisableButtonTransitions()
    {
        var btn = GetComponent<Button>();
        if (btn != null)
        {
            btn.transition = Selectable.Transition.None;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
        }
    }

    /// <summary>
    /// 외부에서 버튼의 기본 테마 색상을 변경할 때 등록하여 리셋 시 흰색으로 되돌아가지 않도록 보장합니다.
    /// </summary>
    public void SetNormalColor(Color color)
    {
        _hasCustomNormalColor = true;
        _normalColor = color;
        if (_image == null) _image = GetComponent<Image>();
        if (_image != null)
        {
            _image.DOKill();
            _image.color = color;
        }
        DisableButtonTransitions();
    }

    private void OnEnable()
    {
        ResetToRestState();
    }

    private void OnDisable()
    {
        ResetToRestState();
    }

    /// <summary>
    /// 강제로 버튼을 원래 크기(1.0)와 정상 색상으로 즉시 복구하고 실행 중인 트윈을 정리합니다.
    /// </summary>
    public void ResetToRestState()
    {
        _isPressed = false;
        _wasDragRelease = false;
        if (_rect != null)
        {
            _rect.DOKill();
            _rect.localScale = _originalScale;
        }
        if (_image != null)
        {
            _image.DOKill();
            _image.color = _normalColor;
        }
        DisableButtonTransitions();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _isPressed = true;
        _wasDragRelease = false;
        if (eventData != null) _pointerDownPos = eventData.position;
        if (_rect != null)
        {
            _rect.DOKill();
            _rect.DOScale(_originalScale * 0.96f, 0.08f).SetEase(Ease.OutQuad);
        }
        // 모바일/안드로이드 환경: 호버/터치 시 흰색으로 변색되지 않고 테마 고유 색상 유지
        if (_image != null)
        {
            _image.color = _normalColor;
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _isPressed = false;
        _wasDragRelease = eventData != null && (eventData.dragging || Vector2.Distance(_pointerDownPos, eventData.position) > 15f);
        RestoreRestState();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _isPressed = false;
        RestoreRestState();
    }

    private void RestoreRestState()
    {
        if (_rect != null)
        {
            _rect.DOKill();
            _rect.DOScale(_originalScale, 0.10f).SetEase(Ease.OutQuad);
        }
        if (_image != null)
        {
            _image.DOKill();
            _image.color = _normalColor;
        }
        DisableButtonTransitions();
    }

    /// <summary>
    /// 버튼 클릭 시 안전하고 탄력 있는 펀치 애니메이션을 실행합니다.
    /// 펀치 종료 후 무조건 _originalScale로 복귀하도록 완벽히 보장합니다.
    /// </summary>
    public void AnimateClick(System.Action onClickAction)
    {
        if (_rect != null)
        {
            _rect.DOKill();
            _rect.localScale = _originalScale;
            _rect.DOPunchScale(new Vector3(0.04f, -0.04f, 0f), 0.18f, 7, 1f)
                 .OnComplete(() =>
                 {
                     if (_rect != null) _rect.localScale = _originalScale;
                 });
        }
        if (_image != null)
        {
            _image.color = _normalColor;
        }

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        onClickAction?.Invoke();
    }
}
