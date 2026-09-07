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

    void Start()
    {
        _radius = backRect.rect.width * 0.5f;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _isTouching = true;
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            backRect, eventData.position, eventData.pressEventCamera, out Vector2 localPoint);

        Vector2 clampedPosition = Vector2.ClampMagnitude(localPoint / _radius, 1f);

        _moveVector = clampedPosition;
        stickRect.anchoredPosition = clampedPosition * _radius;

        onMove.Invoke(clampedPosition * magnitudeMultiplier);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _isTouching = false;
        _moveVector = Vector3.zero;
        stickRect.anchoredPosition = Vector2.zero;

        onMove.Invoke(Vector2.zero);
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
}