using KGSHLib;

/// <summary>
/// 복귀. 마지막 순찰 지점으로 돌아가고, 다시 발견되면 경계를 켭니다.
/// </summary>
public class ReturnState : StateRoot
{
    /// <summary>복귀 색을 맞춥니다.</summary>
    public override void Enter(params object[] oParams)
    {
        var guard = SingleStateGuardExample.I;
        if (guard == null)
            return;

        guard.ApplyReturnLook();
    }

    /// <summary>다시 발견되면 경계, 순찰 지점에 도착하면 순찰로 바꿉니다.</summary>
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

        bool arrived = guard.MoveTowards(guard.lastPatrolPoint, guard.returnSpeed);
        if (arrived)
            guard.ChangeState(SingleStateGuardExample.PatrolStateName);
    }

    /// <summary>복귀에서 나갈 때 추가로 할 일은 없습니다.</summary>
    public override void Exit()
    {
    }
}
