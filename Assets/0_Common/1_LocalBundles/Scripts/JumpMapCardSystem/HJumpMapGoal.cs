using UnityEngine;

/// <summary>
/// 점프맵 완주 골(Goal) 트리거 컴포넌트.
/// 플레이어가 최종 골 영역에 실제로 도달했을 때만 클리어 처리를 요청합니다.
/// </summary>
public class HJumpMapGoal : MonoBehaviour
{
    [Header("[골 상태]")]
    [SerializeField] private bool _isCleared = false;
    [SerializeField] private ParticleSystem _clearParticle;

    [Header("[거리 판정 보정]")]
    [Tooltip("골 중심점으로부터 플레이어가 이 반경(미터) 이내로 들어와야 클리어로 인정")]
    public float triggerRadius = 4.2f;

    private void OnTriggerEnter(Collider other)
    {
        TryTriggerGoal(other.gameObject);
    }

    private void OnTriggerStay(Collider other)
    {
        TryTriggerGoal(other.gameObject);
    }

    private static bool _anyGoalClearedInStage = false;
    private static float _lastResetTime = -10f;

    private void TryTriggerGoal(GameObject hitObj)
    {
        if (_isCleared || _anyGoalClearedInStage) return;

        // 스테이지 전환 직후 0.5초 동안은 이전 골 잔여 물리 충돌 무시
        if (Time.unscaledTime - _lastResetTime < 0.5f) return;

        // 게임이 시작되지 않았으면 무시
        if (HGameInstance.I != null && !HGameInstance.I.isGameStarted) return;

        // 플레이어 컴포넌트 탐색
        var player = hitObj.GetComponent<HPlatformerPlayer>();
        if (player == null)
        {
            player = hitObj.GetComponentInParent<HPlatformerPlayer>();
        }

        if (player != null || hitObj.CompareTag("Player") || hitObj.name.Contains("Player"))
        {
            Vector3 playerPos = player != null ? player.transform.position : hitObj.transform.position;
            float dist = Vector3.Distance(transform.position, playerPos);

            // 골 발판 중심 반경 이내에 실제로 플레이어가 들어왔을 때만 클리어!
            if (dist <= triggerRadius)
            {
                _isCleared = true;
                _anyGoalClearedInStage = true;

                if (_clearParticle != null)
                    _clearParticle.Play();

                Debug.Log($"<color=green>[점프맵 완주!]</color> 플레이어가 골 지점에 도달했습니다! (거리: {dist:F2}m)");

                if (GameScene.I != null)
                {
                    GameScene.I.OnStageClear();
                }
            }
        }
    }

    public void ResetGoal()
    {
        _isCleared = false;
        _anyGoalClearedInStage = false;
        _lastResetTime = Time.unscaledTime;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        // 씬 뷰에서 오브젝트를 직접 선택했을 때만 골 판정 반경 표시 (평상시 및 게임 뷰에서는 미표시)
        Gizmos.color = _isCleared ? Color.green : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, triggerRadius);
    }
#endif
}
