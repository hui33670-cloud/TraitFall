using KGSHLib;
using UnityEngine;

/// <summary>
/// 경계. 잠깐 멈춰 침입자를 본 뒤 추적하거나 복귀합니다.
/// </summary>
public class AlertState : StateRoot
{
    private float _elapsed;

    /// <summary>타이머를 리셋하고 경계 색으로 바꿉니다.</summary>
    public override void Enter(params object[] oParams)
    {
        _elapsed = 0f;
        var guard = SingleStateGuardExample.I;
        if (guard == null)
            return;

        guard.ApplyAlertLook();
    }

    /// <summary>침입자를 보다가, 시간이 끝나면 추적 또는 복귀로 바꿉니다.</summary>
    public override void Execute()
    {
        var guard = SingleStateGuardExample.I;
        if (guard == null)
            return;

        if (guard.HasTarget())
            guard.FaceTowards(guard.targetTransform.position);

        _elapsed += Time.deltaTime;
        if (_elapsed < guard.alertSeconds)
            return;

        if (guard.IsTargetInChaseRange())
            guard.ChangeState(SingleStateGuardExample.ChaseStateName);
        else
            guard.ChangeState(SingleStateGuardExample.ReturnStateName);
    }

    /// <summary>경계에서 나갈 때 추가로 할 일은 없습니다.</summary>
    public override void Exit()
    {
    }
}
