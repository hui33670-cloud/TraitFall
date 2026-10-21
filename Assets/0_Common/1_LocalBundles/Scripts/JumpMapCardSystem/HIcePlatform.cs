using UnityEngine;

/// <summary>
/// 빙판 발판. 위에 서 있는 동안 플레이어의 지면 가속/감속(그립)이 크게 줄어 미끄러집니다.
/// 오브젝트 원점은 발판 중앙이며, 걸어다닐 수 있는 BoxCollider는 프리팹에 있습니다(크기는 size와 맞춰 둠).
/// </summary>
public class HIcePlatform : HStageObject
{
    [Header("[빙판 설정]")]
    public Vector3 size = new Vector3(4f, 0.8f, 2.8f);
    [Tooltip("지면 그립 배율 (1 = 일반 바닥, 작을수록 더 미끄러움)")]
    [Range(0.05f, 1f)] public float iceGrip = 0.35f;

    private void Awake()
    {
        var slab = CreatePart(PrimitiveType.Cube, "IceSlab", transform, Vector3.zero, size, false);
        Paint(slab, new Color(0.55f, 0.82f, 0.95f, 1f), new Color(0.08f, 0.2f, 0.3f, 1f));

        var sheen = CreatePart(PrimitiveType.Cube, "IceSheen", transform, new Vector3(0f, size.y * 0.5f + 0.02f, 0f), new Vector3(size.x * 0.96f, 0.04f, size.z * 0.96f), true);
        Paint(sheen, new Color(0.85f, 0.97f, 1f, 0.45f), new Color(0.3f, 0.5f, 0.6f, 1f));

        // 윗면 바로 위를 덮는 감지용 트리거 (서 있는 동안 그립 적용)
        var trigger = gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(size.x, 0.7f, size.z);
        trigger.center = new Vector3(0f, size.y * 0.5f + 0.3f, 0f);
    }

    private void OnTriggerStay(Collider other)
    {
        if (TryGetPlayer(other, out var player))
            player.SetSurfaceGrip(iceGrip);
    }
}
