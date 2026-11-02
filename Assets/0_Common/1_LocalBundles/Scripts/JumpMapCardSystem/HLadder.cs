using UnityEngine;

/// <summary>
/// 기둥(HPillar) 옆면에 붙는 사다리.
/// - 사다리 로컬 +Z가 "바깥쪽(올라타는 쪽)"이며, 오브젝트 원점은 사다리 바닥 중앙(기둥 옆면 위)입니다.
/// - 가까운 기둥을 자동으로 찾아 옆면에 밀착시키고, 사다리 끝을 기둥 윗면 높이에 맞춥니다.
/// - 바닥에서 기둥 쪽(안쪽)으로 이동 입력을 주면 타고 올라가고, 기둥 위 가장자리에서 바깥쪽으로 이동 입력을 주면 타고 내려갑니다.
/// - 오르내리는 동안에는 이동 입력의 앞/뒤(W/S)로 상승/하강, 스페이스로 뛰어내립니다.
/// </summary>
public class HLadder : HStageObject
{
    [Header("[사다리]")]
    [Tooltip("사다리 길이(바닥→꼭대기). 기둥이 가까이 있으면 기둥 윗면 높이에 맞춰 자동 조정됩니다.")]
    public float height = 5f;
    public float width = 0.9f;
    public float climbSpeed = 3.2f;
    [Tooltip("이 반경 안의 기둥을 자동으로 찾아 옆면에 밀착")]
    public float pillarSnapRadius = 3.5f;

    [Header("[모델]")]
    [Tooltip("사다리 모델(ladder.fbx). 비워두면 코드로 만든 기본 사다리를 사용")]
    public GameObject railModel;

    private const float PlayerStandOffset = 0.55f;
    private static readonly Color WoodColor = new Color(0.45f, 0.3f, 0.18f, 1f);

    private float _nextMountTime;

    /// <summary>사다리 바깥쪽(올라타는 쪽) 방향.</summary>
    public Vector3 Normal => new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
    /// <summary>사다리 폭 방향(좌우).</summary>
    public Vector3 Right => new Vector3(transform.right.x, 0f, transform.right.z).normalized;
    public float BottomFootY => transform.position.y;
    public float TopFootY => transform.position.y + height;

    private void Awake()
    {
        SnapToPillar();
        BuildVisuals();

        var bottomZone = gameObject.AddComponent<BoxCollider>();
        bottomZone.isTrigger = true;
        bottomZone.size = new Vector3(width + 0.8f, 1.8f, 1.6f);
        bottomZone.center = new Vector3(0f, 0.9f, 0.8f);

        // 사다리 중간 어디서든 닿으면 그 높이에서 바로 붙을 수 있도록 전 구간을 덮는 감지 영역
        var bodyZone = gameObject.AddComponent<BoxCollider>();
        bodyZone.isTrigger = true;
        bodyZone.size = new Vector3(width + 0.8f, height, 1.5f);
        bodyZone.center = new Vector3(0f, height * 0.5f, 0.75f);

        var topZone = gameObject.AddComponent<BoxCollider>();
        topZone.isTrigger = true;
        topZone.size = new Vector3(width + 0.4f, 1.8f, 1.4f);
        topZone.center = new Vector3(0f, height + 0.9f, -0.8f);
    }

    private void SnapToPillar()
    {
        var pillar = HPillar.FindNearest(transform.position, pillarSnapRadius);
        if (pillar == null) return;

        // 기둥 중심에서 사다리 쪽으로 가장 가까운 면(4방향 중)에 밀착
        Vector3 toLadder = transform.position - pillar.transform.position;
        toLadder.y = 0f;
        Vector3 face = Mathf.Abs(toLadder.x) > Mathf.Abs(toLadder.z)
            ? new Vector3(Mathf.Sign(toLadder.x), 0f, 0f)
            : new Vector3(0f, 0f, Mathf.Sign(toLadder.z));

        Vector3 p = pillar.transform.position + face * (pillar.width * 0.5f);
        transform.position = new Vector3(p.x, transform.position.y, p.z);
        transform.rotation = Quaternion.LookRotation(face, Vector3.up);
        height = Mathf.Max(1f, pillar.TopY - transform.position.y);
    }

    private void Start()
    {
        BuildVisuals();
    }

    public override void ResetObject()
    {
        BuildVisuals();
    }

    private void BuildVisuals()
    {
        if (transform.Find("LadderModel") != null || transform.Find("Rail") != null) return;
        float railLength = height + 0.9f;
        if (TryBuildModelVisuals(railLength)) return;

        for (int side = -1; side <= 1; side += 2)
        {
            var rail = CreatePart(PrimitiveType.Cube, "Rail", transform, new Vector3(side * width * 0.5f, railLength * 0.5f, 0.12f), new Vector3(0.09f, railLength, 0.09f), false);
            Paint(rail, WoodColor, Color.black);
        }

        for (float y = 0.4f; y < height + 0.7f; y += 0.45f)
        {
            var rung = CreatePart(PrimitiveType.Cube, "Rung", transform, new Vector3(0f, y, 0.12f), new Vector3(width, 0.06f, 0.06f), false);
            Paint(rung, WoodColor * 0.85f, Color.black);
        }
    }

    /// <summary>FBX 모델의 사다리 메시를 사다리 길이/폭에 맞춰 붙입니다. 모델이 없으면 false.</summary>
    private bool TryBuildModelVisuals(float railLength)
    {
        if (railModel == null) return false;

        MeshFilter source = null;
        foreach (var mf in railModel.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != null && mf.name.StartsWith("Ladder")) { source = mf; break; }
        }
        if (source == null) return false;

        Bounds b = source.sharedMesh.bounds;
        var go = new GameObject("LadderModel");
        go.transform.SetParent(transform, false);
        // FBX 원본과 같은 회전(길이 방향 = 월드 Y). 회전 전 로컬축: x = 폭, y = 두께, z = 길이
        go.transform.localRotation = Quaternion.Euler(90f, 180f, 0f);
        go.transform.localScale = new Vector3(width / b.size.x, 2f, railLength / b.size.z);
        go.transform.localPosition = new Vector3(0f, railLength * 0.5f, 0.12f);

        go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        var rend = go.AddComponent<MeshRenderer>();
        var srcRend = source.GetComponent<MeshRenderer>();
        if (srcRend != null) rend.sharedMaterials = srcRend.sharedMaterials;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return true;
    }

    /// <summary>월드 위치가 사다리 중심선에서 좌우로 얼마나 벗어났는지(사다리 폭 안으로 제한).</summary>
    public float GetLateral(Vector3 worldPosition)
    {
        float limit = MaxLateral;
        return Mathf.Clamp(Vector3.Dot(worldPosition - transform.position, Right), -limit, limit);
    }

    public float MaxLateral => Mathf.Max(0.05f, width * 0.5f - 0.1f);

    /// <summary>사다리를 타는 플레이어 발 위치(중심선 기준, 사다리 바깥쪽으로 살짝 띄움).</summary>
    public Vector3 GetRailPoint(float footY, float lateral = 0f)
    {
        Vector3 p = transform.position + Normal * PlayerStandOffset + Right * lateral;
        p.y = footY;
        return p;
    }

    /// <summary>꼭대기에서 기둥 윗면으로 올라선 위치(발 기준).</summary>
    public Vector3 GetTopExitPoint()
    {
        Vector3 p = transform.position - Normal * 0.9f;
        p.y = TopFootY;
        return p;
    }

    /// <summary>바닥에서 내려선 위치(발 기준).</summary>
    public Vector3 GetBottomExitPoint()
    {
        Vector3 p = transform.position + Normal * 1.4f;
        p.y = BottomFootY;
        return p;
    }

    /// <summary>플레이어가 사다리에서 내린 직후 곧바로 다시 붙지 않도록 잠깐 탑승을 막습니다.</summary>
    public void NotifyPlayerLeft()
    {
        _nextMountTime = Time.time + 0.5f;
    }

    private void OnTriggerStay(Collider other)
    {
        if (Time.time < _nextMountTime) return;
        if (!TryGetPlayer(other, out var player) || player.IsLadderClimbing) return;

        Vector3 move = player.GetInputMoveDirection();
        move.y = 0f;
        bool hasInput = move.sqrMagnitude >= 0.3f;
        if (hasInput) move.Normalize();
        else move = Vector3.zero;

        float footY = player.GetFootPosition().y;
        // 사다리 면(기둥 옆면)에서 바깥쪽으로 얼마나 떨어져 있는지 — 내려선 직후 위치에서 곧바로 다시 타지 않도록 거리 조건 사용
        float along = Vector3.Dot(player.transform.position - transform.position, Normal);
        bool towardLadder = Vector3.Dot(move, -Normal) > 0.35f;

        // 위쪽 승차: 기둥 윗면 가장자리에서 바깥쪽(사다리 쪽)으로 이동 입력
        if (footY > TopFootY - 0.7f)
        {
            if (along > -1.25f && Vector3.Dot(move, Normal) > 0.35f)
                player.EnterLadder(this, TopFootY - 0.5f);
            return;
        }

        // 아래/중간 승차: 사다리에 닿은 높이 그대로, 사다리 쪽 입력이 있거나 공중에서 닿으면 바로 붙어 거기서부터 오름
        if (along < 1.6f && (towardLadder || !player.IsGrounded))
        {
            player.EnterLadder(this, Mathf.Max(footY, BottomFootY));
        }
    }
}
