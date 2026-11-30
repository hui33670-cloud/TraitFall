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

    [Header("[모바일 조작 보정]")]
    [Range(0f, 0.35f)] public float deadZone = 0.14f;
    [Range(1f, 2.5f)] public float responseExponent = 1.35f;
    [Range(0.6f, 1f)] public float fullSpeedThreshold = 0.85f;
    [Range(0f, 1f)] public float directionSnapStrength = 0.35f;
    public float touchHitboxPadding = 28f;

    [Header("[범위 밖 클릭 따라오기]")]
    [Tooltip("조이스틱 원형 범위 밖을 클릭했을 때 일정 범위 내로 받침이 따라오는지 여부")]
    public bool enableClickFollow = true;
    [Tooltip("원래 위치에서 받침 중심이 최대 이동할 수 있는 반경(px)")]
    public float maxFollowRange = 160f;
    [Tooltip("기본 조이스틱 주변 추가 터치 인식 여유 반경(px)")]
    public float touchZoneReach = 240f;
    [Tooltip("손을 뗀 후 원래 위치로 복귀하는 속도(px/s)")]
    public float followReturnSpeed = 1600f;

    [HideInInspector] public bool isInputBlocked = false;
    public float RawInputMagnitude { get; private set; }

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
    private Vector2 _homeAnchoredPos;
    private Vector2 _homeLocalInParent;
    private bool _hasCachedHome = false;
    private bool _isReturningHome = false;
    private RectTransform _touchAreaRect;

    private class TouchAreaProxy : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private HJoyStick _owner;

        public void Initialize(HJoyStick owner) => _owner = owner;
        public void OnPointerDown(PointerEventData eventData) => _owner?.OnPointerDown(eventData);
        public void OnDrag(PointerEventData eventData) => _owner?.OnDrag(eventData);
        public void OnPointerUp(PointerEventData eventData) => _owner?.OnPointerUp(eventData);
    }

    void Start()
    {
        EnsureDungeonJoystickStyle();
        var baseImg = GetComponent<UnityEngine.UI.Image>();
        if (baseImg != null && touchHitboxPadding > 0f)
            baseImg.raycastPadding = new Vector4(-touchHitboxPadding, -touchHitboxPadding, -touchHitboxPadding, -touchHitboxPadding);
        if (backRect == null) backRect = GetComponent<RectTransform>();
        EnsureHomeCached();
        UpdateRadius();
        EnsureTouchArea();
        ResolvePlayerInputs();
    }

    private void Update()
    {
        if (!_isTouching && _isReturningHome && backRect != null && _hasCachedHome)
        {
            backRect.anchoredPosition = Vector2.MoveTowards(
                backRect.anchoredPosition,
                _homeAnchoredPos,
                followReturnSpeed * Time.unscaledDeltaTime);

            if ((backRect.anchoredPosition - _homeAnchoredPos).sqrMagnitude <= 0.25f)
            {
                backRect.anchoredPosition = _homeAnchoredPos;
                _isReturningHome = false;
            }
        }
    }

    private void EnsureHomeCached()
    {
        if (_hasCachedHome) return;
        if (backRect == null) backRect = GetComponent<RectTransform>();
        if (backRect == null) return;

        _homeAnchoredPos = backRect.anchoredPosition;
        _homeLocalInParent = backRect.localPosition;
        _hasCachedHome = true;
    }

    private bool TryGetHomeInContainer(RectTransform parentRect, out RectTransform containerRect, out Vector2 homeInContainer)
    {
        containerRect = parentRect != null ? parentRect.parent as RectTransform : null;
        if (containerRect != null && containerRect.rect.width > 100f && containerRect.rect.height > 100f)
        {
            homeInContainer = containerRect.InverseTransformPoint(parentRect.TransformPoint(_homeLocalInParent));
            return true;
        }
        homeInContainer = Vector2.zero;
        return false;
    }

    private void EnsureTouchArea()
    {
        if (!enableClickFollow || backRect == null) return;
        RectTransform parentRect = backRect.parent as RectTransform;
        if (parentRect == null || parentRect.GetComponentInParent<Canvas>() == null) return;
        if (_touchAreaRect != null) return;

        var touchGo = new GameObject("JoystickTouchArea", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(TouchAreaProxy));
        _touchAreaRect = touchGo.GetComponent<RectTransform>();
        _touchAreaRect.SetParent(parentRect, false);
        _touchAreaRect.SetAsFirstSibling();
        _touchAreaRect.anchorMin = new Vector2(0.5f, 0.5f);
        _touchAreaRect.anchorMax = new Vector2(0.5f, 0.5f);
        _touchAreaRect.pivot = new Vector2(0.5f, 0.5f);

        float leftReach = touchZoneReach;
        float rightReach = Mathf.Min(touchZoneReach, maxFollowRange + _radius * 0.55f);
        float bottomReach = touchZoneReach;
        float topReach = touchZoneReach + 40f;

        if (TryGetHomeInContainer(parentRect, out RectTransform containerRect, out Vector2 homeInContainer))
        {
            Rect cr = containerRect.rect;
            leftReach = Mathf.Clamp(homeInContainer.x - cr.xMin - 8f, _radius, touchZoneReach);
            bottomReach = Mathf.Clamp(homeInContainer.y - cr.yMin - 8f, _radius, touchZoneReach);
            float cardSafeRightX = cr.xMin + cr.width * 0.24f;
            rightReach = Mathf.Clamp(cardSafeRightX - homeInContainer.x, _radius, touchZoneReach);
            topReach = Mathf.Clamp(cr.yMax - homeInContainer.y - 40f, _radius, touchZoneReach + 50f);
        }

        _touchAreaRect.anchoredPosition = new Vector2((rightReach - leftReach) * 0.5f, (topReach - bottomReach) * 0.5f);
        _touchAreaRect.sizeDelta = new Vector2(leftReach + rightReach, bottomReach + topReach);

        var touchImg = touchGo.GetComponent<UnityEngine.UI.Image>();
        touchImg.color = Color.clear;
        touchImg.raycastTarget = true;

        var proxy = touchGo.GetComponent<TouchAreaProxy>();
        proxy.Initialize(this);
    }

    private Vector2 ClampFollowOffset(Vector2 deltaFromHome, RectTransform parentRect)
    {
        Vector2 clamped = Vector2.ClampMagnitude(deltaFromHome, Mathf.Max(0f, maxFollowRange));
        if (TryGetHomeInContainer(parentRect, out RectTransform containerRect, out Vector2 homeInContainer))
        {
            Rect cr = containerRect.rect;
            float minX = (cr.xMin + _radius + 8f) - homeInContainer.x;
            float maxX = Mathf.Max(minX, (cr.xMin + cr.width * 0.27f - _radius) - homeInContainer.x);
            float minY = (cr.yMin + _radius + 8f) - homeInContainer.y;
            float maxY = Mathf.Max(minY, (cr.yMax - _radius - 8f) - homeInContainer.y);

            clamped.x = Mathf.Clamp(clamped.x, minX, maxX);
            clamped.y = Mathf.Clamp(clamped.y, minY, maxY);
            clamped = Vector2.ClampMagnitude(clamped, Mathf.Max(0f, maxFollowRange));
        }
        return clamped;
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
            _cachedPlayerInputs = HPlatformerPlayer.I != null
                ? HPlatformerPlayer.I.GetComponent<HPlayerInputs>()
                : FindFirstObjectByType<HPlayerInputs>();
    }

    public void ForceRelease()
    {
        if (_isTouching)
            ResetStick(immediateHome: true);
        else if (_hasCachedHome && backRect != null)
        {
            _isReturningHome = false;
            backRect.anchoredPosition = _homeAnchoredPos;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (isInputBlocked)
        {
            HStage1InteractiveTutorial.NotifyBlockedAction("move");
            return;
        }
        if (_isTouching && _activePointerId != eventData.pointerId) return;

        EnsureHomeCached();
        UpdateRadius();
        _isReturningHome = false;

        RectTransform parentRect = backRect != null ? backRect.parent as RectTransform : null;
        if (enableClickFollow && parentRect != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, eventData.position, eventData.pressEventCamera, out Vector2 pointerInParent))
        {
            Vector2 deltaFromHome = pointerInParent - _homeLocalInParent;
            if (deltaFromHome.magnitude > _radius)
                backRect.anchoredPosition = _homeAnchoredPos + ClampFollowOffset(deltaFromHome, parentRect);
            else
                backRect.anchoredPosition = _homeAnchoredPos;
        }

        _isTouching = true;
        _activePointerId = eventData.pointerId;
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (isInputBlocked)
        {
            if (_isTouching) ResetStick();
            return;
        }
        if (!_isTouching || eventData.pointerId != _activePointerId) return;
        if (backRect == null) backRect = GetComponent<RectTransform>();
        UpdateRadius();

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            backRect, eventData.position, eventData.pressEventCamera, out Vector2 localPoint);

        Vector2 clampedPosition = Vector2.ClampMagnitude(localPoint / Mathf.Max(_radius, 1f), 1f);
        RawInputMagnitude = clampedPosition.magnitude;

        if (stickRect != null)
            stickRect.anchoredPosition = clampedPosition * _radius;

        Vector2 effectiveMove = ApplyStickAssist(clampedPosition);
        _moveVector = effectiveMove;

        Vector2 finalMove = effectiveMove * magnitudeMultiplier;
        onMove?.Invoke(finalMove);

        // 인스펙터 이벤트가 비어있거나 끊어졌을 때에도 플레이어가 100% 이동하도록 안전 보장
        ResolvePlayerInputs();
        if (_cachedPlayerInputs != null)
            _cachedPlayerInputs.MoveInput(finalMove);
    }

    private Vector2 ApplyStickAssist(Vector2 rawInput)
    {
        float rawMag = rawInput.magnitude;
        if (rawMag <= deadZone)
            return Vector2.zero;

        float denom = Mathf.Max(0.05f, fullSpeedThreshold - deadZone);
        float t = Mathf.Clamp01((rawMag - deadZone) / denom);
        float curvedMag = Mathf.Pow(t, responseExponent);

        float angle = Mathf.Atan2(rawInput.y, rawInput.x);
        const float sector = Mathf.PI * 0.25f;
        float nearest = Mathf.Round(angle / sector) * sector;
        float delta = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, nearest * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        const float snapHalfWindow = 16f * Mathf.Deg2Rad;

        if (directionSnapStrength > 0f && Mathf.Abs(delta) < snapHalfWindow)
        {
            float weight = (1f - Mathf.Abs(delta) / snapHalfWindow) * directionSnapStrength;
            angle += delta * weight;
        }

        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * curvedMag;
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
            ResetStick(immediateHome: true);
        }
        else if (_hasCachedHome && backRect != null)
        {
            _isReturningHome = false;
            backRect.anchoredPosition = _homeAnchoredPos;
        }
    }

    private void ResetStick(bool immediateHome = false)
    {
        _isTouching = false;
        _activePointerId = -999;
        _moveVector = Vector3.zero;
        RawInputMagnitude = 0f;
        if (stickRect != null)
            stickRect.anchoredPosition = Vector2.zero;

        if (_hasCachedHome && backRect != null)
        {
            if (immediateHome || followReturnSpeed <= 0f)
            {
                _isReturningHome = false;
                backRect.anchoredPosition = _homeAnchoredPos;
            }
            else
            {
                _isReturningHome = (backRect.anchoredPosition - _homeAnchoredPos).sqrMagnitude > 0.25f;
            }
        }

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
