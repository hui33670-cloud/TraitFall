using KGSHLib;
using UnityEngine;

/// <summary>
/// 순찰. 웨이포인트를 왕복하다가 침입자를 보면 경계를 켭니다.
/// </summary>
public class PatrolState : StateRoot
{
    /// <summary>순찰 색을 맞추고 지금 위치를 복귀 지점으로 저장합니다.</summary>
    public override void Enter(params object[] oParams)
    {
        var guard = SingleStateGuardExample.I;
        if (guard == null)
            return;

        guard.RememberPatrolPoint();
        guard.ApplyPatrolLook();
    }

    /// <summary>발견하면 경계로 바꾸고, 아니면 웨이포인트를 왕복합니다.</summary>
    public override void Execute()
    {
        var guard = SingleStateGuardExample.I;
        if (guard == null)
            return;

        if (guard.IsTargetInDetectRange())
        {
            guard.ChangeState(SingleStateGuardExample.AlertStateName);
            return;
        }

        var waypoint = guard.GetCurrentWaypoint();
        if (waypoint == null)
            return;

        bool arrived = guard.MoveTowards(waypoint.position, guard.patrolSpeed);
        if (arrived)
        {
            guard.RememberPatrolPoint();
            guard.AdvanceWaypoint();
        }
    }

    /// <summary>떠날 때 위치를 복귀 지점으로 다시 저장합니다.</summary>
    public override void Exit()
    {
        var guard = SingleStateGuardExample.I;
        if (guard != null)
            guard.RememberPatrolPoint();
    }
}
