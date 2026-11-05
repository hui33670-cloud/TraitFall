using UnityEngine;

/// <summary>
/// 던전 회전 톱날 함정 컴포넌트.
/// 톱날을 고속 회전시키며, 설정 시 레일을 따라 왕복 순찰 이동합니다.
/// 플레이어와 접촉 시 치명상을 입히고 가시 사망 연출을 유발합니다.
/// </summary>
public class HDungeonSawbladeTrap : HStageObject
{
    [Header("[회전 속도]")]
    public float spinSpeed = 480f; // deg/sec
    public Vector3 spinAxis = new Vector3(0f, 0f, 1f);

    [Header("[선택적 순찰 이동]")]
    public bool enablePatrol = false;
    public Vector3 patrolAxis = Vector3.right;
    public float patrolDistance = 1.5f;
    public float patrolSpeed = 2.0f;

    private Vector3 _startPos;
    private Transform _bladeVisual;

    private void Awake()
    {
        _startPos = transform.position;
        _bladeVisual = transform.Find("BladeVisual") ?? transform;
    }

    private void Update()
    {
        // 1. 톱날 자체 회전
        if (_bladeVisual != null)
        {
            _bladeVisual.Rotate(spinAxis * (spinSpeed * Time.deltaTime), Space.Self);
        }

        // 2. 레일 왕복 이동
        if (enablePatrol && patrolDistance > 0.05f)
        {
            float offset = Mathf.Sin(Time.time * patrolSpeed) * patrolDistance;
            transform.position = _startPos + patrolAxis.normalized * offset;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        CheckHit(other.gameObject);
    }

    private void OnTriggerStay(Collider other)
    {
        CheckHit(other.gameObject);
    }

    private void CheckHit(GameObject hitObj)
    {
        var player = hitObj.GetComponent<HPlatformerPlayer>();
        if (player == null) player = hitObj.GetComponentInParent<HPlatformerPlayer>();

        if (player != null && !player.IsDying)
        {
            player.Die(HPlatformerPlayer.EDeathCause.Spike, "회전 톱날에 베였습니다", transform.position);
        }
    }

    public override void ResetObject()
    {
        base.ResetObject();
        transform.position = _startPos;
    }
}
