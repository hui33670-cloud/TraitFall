using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;

public class HJoyStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [System.Serializable]
    public class MoveEvent : UnityEvent<Vector2> { }

    /// <summary>
    /// 조이스틱 배경 RectTransform
    /// </summary>
    public RectTransform backRect = null;

    /// <summary>
    /// 조이스틱 스틱 RectTransform
    /// </summary>
    public RectTransform stickRect = null;

    /// <summary>
    /// 출력 벡터에 곱하는 배율
    /// </summary>
    public float magnitudeMultiplier = 1f;

    /// <summary>
    /// 이동 입력 출력 이벤트 (HPlayerInputs.MoveInput 등에 연결해서 사용)
    /// </summary>
    public MoveEvent onMove;

    private float _radius = 0f;

    /// <summary>
    /// 방향 벡터 (정규화됨, 크기 0~1)
    /// </summary>
    [SerializeField] private Vector3 _moveVector = Vector3.zero;

    /// <summary>
    /// 터치 중 여부
    /// </summary>
    private bool _isTouching = false;
    private int _activePointerId = -999;
    private HPlayerInputs _cachedPlayerInputs;

    void Start()
    {
        EnsureDungeonJoystickStyle();
        if (backRect == null) backRect = GetComponent<RectTransform>();
        UpdateRadius();
        ResolvePlayerInputs();
    }

    private void UpdateRadius()
    {
        if (backRect != null && backRect.rect.width > 1f)
            _radius = backRect.rect.width * 0.5f;
        else if (_radius <= 1f)
            _radius = 120f;
    }

    private void ResolvePlayerInputs()
    {
        if (_cachedPlayerInputs == null)
            _cachedPlayerInputs = FindFirstObjectByType<HPlayerInputs>();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (_isTouching && _activePointerId != eventData.pointerId) return;

        _isTouching = true;
        _activePointerId = eventData.pointerId;
        UpdateRadius();
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!_isTouching || eventData.pointerId != _activePointerId) return;
        if (backRect == null) backRect = GetComponent<RectTransform>();
        UpdateRadius();

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            backRect, eventData.position, eventData.pressEventCamera, out Vector2 localPoint);

        Vector2 clampedPosition = Vector2.ClampMagnitude(localPoint / Mathf.Max(_radius, 1f), 1f);

        _moveVector = clampedPosition;
        if (stickRect != null)
            stickRect.anchoredPosition = clampedPosition * _radius;

        Vector2 finalMove = clampedPosition * magnitudeMultiplier;
        onMove?.Invoke(finalMove);

        // 인스펙터 이벤트가 비어있거나 끊어졌을 때에도 플레이어가 100% 이동하도록 안전 보장
        ResolvePlayerInputs();
        if (_cachedPlayerInputs != null)
            _cachedPlayerInputs.MoveInput(finalMove);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!_isTouching || eventData.pointerId != _activePointerId) return;
        ResetStick();
    }

    private void OnDisable()
    {
        if (_isTouching)
        {
            ResetStick();
        }
    }

    private void ResetStick()
    {
        _isTouching = false;
        _activePointerId = -999;
        _moveVector = Vector3.zero;
        if (stickRect != null)
            stickRect.anchoredPosition = Vector2.zero;

        onMove?.Invoke(Vector2.zero);
        ResolvePlayerInputs();
        if (_cachedPlayerInputs != null)
            _cachedPlayerInputs.MoveInput(Vector2.zero);
    }

    /// <summary>
    /// 터치 유무
    /// </summary>
    public bool GetTouch()
    {
        return _isTouching;
    }

    /// <summary>
    /// 조이스틱 방향으로 회전값(Z축, degree) 구하기
    /// </summary>
    public float UpdateLookAtZRot()
    {
        if (_isTouching)
        {
            var angle = Mathf.Atan2(_moveVector.y, _moveVector.x) * Mathf.Rad2Deg;
            return Quaternion.AngleAxis(angle, Vector3.forward).eulerAngles.z;
        }

        return 0f;
    }

    private void EnsureDungeonJoystickStyle()
    {
        var baseImg = GetComponent<UnityEngine.UI.Image>();
        if (baseImg != null && baseImg.sprite == null)
        {
            var baseSpr = Resources.Load<Sprite>("UI/btn_control_base");
            if (baseSpr != null) baseImg.sprite = baseSpr;
            baseImg.color = new Color(1f, 1f, 1f, 0.82f);
        }

        if (stickRect != null)
        {
            var knobImg = stickRect.GetComponent<UnityEngine.UI.Image>();
            if (knobImg != null && knobImg.sprite == null)
            {
                var knobSpr = Resources.Load<Sprite>("UI/btn_control_knob");
                if (knobSpr != null) knobImg.sprite = knobSpr;
                knobImg.color = Color.white;
            }
            // 인스펙터의 조이스틱 노브 크기 유지
        }
    }

}
