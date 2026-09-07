using KGSHLib;

/// <summary>
/// 추적. 침입자를 따라가다가 시야 밖으로 나가면 복귀합니다.
/// </summary>
public class ChaseState : StateRoot
{
    /// <summary>추적 색과 더 큰 시야 원을 맞춥니다.</summary>
    public override void Enter(params object[] oParams)
    {
        var guard = SingleStateGuardExample.I;
        if (guard == null)
            return;

        guard.ApplyChaseLook();
    }

    /// <summary>원 안에 있으면 따라가고, 벗어나면 복귀합니다.</summary>
    public override void Execute()
    {
        var guard = SingleStateGuardExample.I;
        if (guard == null)
            return;

        if (!guard.IsTargetInChaseRange())
        {
            guard.ChangeState(SingleStateGuardExample.ReturnStateName);
            return;
        }

        guard.MoveTowards(guard.targetTransform.position, guard.chaseSpeed);
    }

    /// <summary>추적에서 나갈 때 추가로 할 일은 없습니다.</summary>
    public override void Exit()
    {
    }
}
