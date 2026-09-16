using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 쿼터뷰(Isometric / Quarter-view) 카메라 컨트롤러.
/// 대각선 45도 시점에서 플레이어를 부드럽게 추적하며,
/// 카드 드래프트 시 맵 전체를 자유롭게 둘러볼 수 있는 자유 관전 모드(FreeMapView)를 제공합니다.
/// </summary>
public class HQuarterViewCamera : MonoBehaviour
{
    public static HQuarterViewCamera I { get; private set; }

    [Header("[추적 대상]")]
    public Transform targetTransform;

    [Header("[쿼터뷰 각도 설정]")]
    [Tooltip("상하 각도 (Pitch, 기본 35~45도)")]
    public float pitchAngle = 40.0f;
    [Tooltip("좌우 대각선 각도 (Yaw, 기본 45도 쿼터뷰)")]
    public float yawAngle = 45.0f;

    [Header("[거리 및 높이]")]
    public float distance = 18.0f;
    public float heightOffset = 1.0f;

    [Header("[추적 스무딩]")]
    public float followSpeed = 0.15f;

    [Header("[자유 맵 둘러보기 모드]")]
    public bool isFreeMapViewMode = false;
    public float freeMoveSpeed = 18.0f;
    public float freeZoomSpeed = 10.0f;
    public float freeRotateSpeed = 2.5f;

    private Vector3 _currentVelocity = Vector3.zero;
    private Vector3 _freeFocusPoint;
    private float _savedDistance;
    private float _savedPitch;
    private float _savedYaw;

    /// <summary>카메라 시점의 수평(XZ 평면) 전방 벡터</summary>
    public Vector3 FlatForward { get; private set; } = Vector3.forward;

    /// <summary>카메라 시점의 수평(XZ 평면) 우측 벡터</summary>
    public Vector3 FlatRight { get; private set; } = Vector3.right;

    private void Awake()
    {
        I = this;
        UpdateCameraVectors();
    }

    private void Start()
    {
        if (targetTransform == null)
        {
            var player = GameObject.Find("HPlayer");
            if (player != null)
                targetTransform = player.transform;
        }

        SnapToTarget();
    }

    private void LateUpdate()
    {
        if (isFreeMapViewMode)
        {
            HandleFreeMapViewUpdate();
            return;
        }

        if (targetTransform == null) return;

        UpdateCameraVectors();

        // 쿼터뷰 회전각 계산
        Quaternion targetRotation = Quaternion.Euler(pitchAngle, yawAngle, 0f);
        transform.rotation = targetRotation;

        // 플레이어 중심 목표 위치
        Vector3 focusPoint = targetTransform.position + Vector3.up * heightOffset;
        Vector3 desiredPosition = focusPoint - (transform.forward * distance);

        // 부드러운 위치 추적
        transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref _currentVelocity, followSpeed);
    }

    public void SnapToTarget()
    {
        if (targetTransform == null) return;

        UpdateCameraVectors();
        Quaternion targetRotation = Quaternion.Euler(pitchAngle, yawAngle, 0f);
        transform.rotation = targetRotation;

        Vector3 focusPoint = targetTransform.position + Vector3.up * heightOffset;
        transform.position = focusPoint - (transform.forward * distance);
    }

    public void EnterFreeMapViewMode()
    {
        isFreeMapViewMode = true;
        _savedDistance = distance;
        _savedPitch = pitchAngle;
        _savedYaw = yawAngle;

        if (targetTransform != null)
            _freeFocusPoint = targetTransform.position + Vector3.up * heightOffset;
        else
            _freeFocusPoint = new Vector3(10f, 2f, 12f);

        // 플레이어 캐릭터 이동/조작/낙하 완전 동결
        var player = targetTransform != null ? targetTransform.GetComponent<HPlatformerPlayer>() : null;
        if (player == null) player = FindObjectOfType<HPlatformerPlayer>();
        if (player != null)
        {
            player.SetFreeze(true);
        }
    }

    public void ExitFreeMapViewMode()
    {
        isFreeMapViewMode = false;
        distance = _savedDistance;
        pitchAngle = _savedPitch;
        yawAngle = _savedYaw;

        // 플레이어 동결 해제
        var player = targetTransform != null ? targetTransform.GetComponent<HPlatformerPlayer>() : null;
        if (player == null) player = FindObjectOfType<HPlatformerPlayer>();
        if (player != null)
        {
            player.SetFreeze(false);
        }

        SnapToTarget();
    }

    private void HandleFreeMapViewUpdate()
    {
        UpdateCameraVectors();

        // 1. 키보드 이동 입력 (W, A, S, D / 방향키, Q, E로 높이 조절)
        var kb = Keyboard.current;
        if (kb != null)
        {
            float h = 0f;
            float v = 0f;
            float elevation = 0f;

            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
            if (kb.eKey.isPressed || kb.pageUpKey.isPressed) elevation += 1f;
            if (kb.qKey.isPressed || kb.pageDownKey.isPressed) elevation -= 1f;

            float speed = freeMoveSpeed * (kb.leftShiftKey.isPressed ? 2.2f : 1.0f);
            Vector3 moveDelta = (FlatForward * v + FlatRight * h + Vector3.up * elevation) * (speed * Time.unscaledDeltaTime);
            _freeFocusPoint += moveDelta;
        }

        // 2. 마우스 입력 (우클릭 드래그로 회전, 휠 스크롤로 줌)
        var mouse = Mouse.current;
        if (mouse != null)
        {
            if (mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yawAngle += delta.x * freeRotateSpeed * 0.1f;
                pitchAngle = Mathf.Clamp(pitchAngle - delta.y * freeRotateSpeed * 0.1f, 10f, 85f);
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * freeZoomSpeed * 0.5f, 5f, 65f);
            }
        }

        // 3. 카메라 트랜스폼 반영
        Quaternion targetRotation = Quaternion.Euler(pitchAngle, yawAngle, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.unscaledDeltaTime * 15f);

        Vector3 desiredPosition = _freeFocusPoint - (transform.forward * distance);
        transform.position = Vector3.Lerp(transform.position, desiredPosition, Time.unscaledDeltaTime * 12f);
    }

    private void UpdateCameraVectors()
    {
        Vector3 fwd = Quaternion.Euler(0f, yawAngle, 0f) * Vector3.forward;
        Vector3 rgt = Quaternion.Euler(0f, yawAngle, 0f) * Vector3.right;

        fwd.y = 0f;
        rgt.y = 0f;

        FlatForward = fwd.normalized;
        FlatRight = rgt.normalized;
    }
}
