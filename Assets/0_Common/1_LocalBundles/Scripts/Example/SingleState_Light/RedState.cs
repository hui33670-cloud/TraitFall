using KGSHLib;
using UnityEngine;

/// <summary>
/// 빨간 불. 밝게 켠 뒤 시간이 끝나면 초록으로 바꿉니다.
/// </summary>
public class RedState : StateRoot
{
    [Header("[불]")]
    [Space(10f)]
    public Renderer lightRenderer;
    public float waitSeconds = 2f;
    public Color onColor = new Color(1f, 0.15f, 0.12f, 1f);
    public Color offColor = new Color(0.22f, 0.06f, 0.06f, 1f);

    private float _elapsed;

    /// <summary>빨간 불을 밝히고 타이머를 리셋합니다.</summary>
    public override void Enter(params object[] oParams)
    {
        _elapsed = 0f;
        ApplyColor(onColor);
    }

    /// <summary>기다리다가 초록 불로 바꿉니다.</summary>
    public override void Execute()
    {
        _elapsed += Time.deltaTime;
        if (_elapsed < waitSeconds)
            return;

        if (SingleStateLightExample.I != null)
            SingleStateLightExample.I.ChangeState(SingleStateLightExample.GreenStateName);
    }

    /// <summary>빨간 불을 어둡게 합니다.</summary>
    public override void Exit()
    {
        ApplyColor(offColor);
    }

    /// <summary>이 구의 색만 바꿉니다.</summary>
    void ApplyColor(Color color)
    {
        if (lightRenderer == null)
            return;

        var block = new MaterialPropertyBlock();
        lightRenderer.GetPropertyBlock(block);
        var shared = lightRenderer.sharedMaterial;
        if (shared != null && shared.HasProperty("_Color"))
            block.SetColor("_Color", color);
        if (shared != null && shared.HasProperty("_BaseColor"))
            block.SetColor("_BaseColor", color);
        lightRenderer.SetPropertyBlock(block);
    }
}
