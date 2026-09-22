using UnityEngine;

/// <summary>
/// 점프맵 고정 장애물(가시 등) 트리거 컴포넌트.
/// 카드 특성과 무관하게 플레이어가 닿으면 즉시 마지막 안전 지점으로 리스폰시킵니다.
/// </summary>
public class HJumpMapHazard : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        TryTriggerHazard(other.gameObject);
    }

    private void OnTriggerStay(Collider other)
    {
        TryTriggerHazard(other.gameObject);
    }

    private void TryTriggerHazard(GameObject hitObj)
    {
        var player = hitObj.GetComponent<HPlatformerPlayer>();
        if (player == null)
        {
            player = hitObj.GetComponentInParent<HPlatformerPlayer>();
        }

        if (player == null) return;

        Debug.Log("<color=red>[함정 발동]</color> 플레이어가 장애물에 닿아 리스폰됩니다.");
        player.Respawn();
    }
}
