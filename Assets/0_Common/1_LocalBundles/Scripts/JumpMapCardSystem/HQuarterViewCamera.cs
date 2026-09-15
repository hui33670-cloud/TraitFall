using UnityEngine;

/// <summary>
/// 쿼터뷰(Isometric / Quarter-view) 카메라 컨트롤러.
/// 대각선 45도 시점에서 플레이어를 부드럽게 추적하며,
/// 카메라 뷰 기준의 이동 평면 벡터(FlatForward, FlatRight)를 제공합니다.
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

    private Vector3 _currentVelocity = Vector3.zero;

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
