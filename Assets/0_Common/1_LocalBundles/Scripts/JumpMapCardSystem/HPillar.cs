using UnityEngine;

/// <summary>
/// 석조 기둥. 윗면이 걸어 다닐 수 있는 발판이 되고, 옆면에 HLadder(사다리)를 붙여 오르내릴 수 있습니다.
/// 오브젝트 원점은 기둥 "윗면 중앙"이며 기둥 몸통은 그 아래로 height만큼 뻗습니다
/// (다른 발판처럼 윗면 높이를 기준으로 배치하기 쉽게 하기 위함).
/// </summary>
public class HPillar : HStageObject
{
    [Header("[기둥 크기]")]
    [Tooltip("기둥 가로/세로 폭(m). 사다리에서 올라섰을 때 서 있을 수 있도록 2.5 이상 권장")]
    public float width = 3f;
    [Tooltip("윗면에서 아래로 뻗는 기둥 길이(m)")]
    public float height = 26f;

    [Header("[모델]")]
    [Tooltip("기둥 모델(ladder.fbx 안의 pillar 메시). 비워두면 코드로 만든 기본 기둥을 사용")]
    public GameObject shaftModel;
    [Tooltip("제2챕터 고대숲 전용 고목·이끼 토템 외형 사용 여부")]
    public bool useForestTheme = false;

    private static readonly Color StoneColor = new Color(0.42f, 0.38f, 0.34f, 1f);
    private static readonly Color BandColor = new Color(0.3f, 0.27f, 0.24f, 1f);
    private static readonly Color TopColor = new Color(0.55f, 0.5f, 0.44f, 1f);

    public float TopY => transform.position.y;

    /// <summary>기둥 윗면을 얇은 발판으로 본 영역(검증기 등 편집 모드에서도 계산 가능).</summary>
    public Bounds GetTopBounds()
    {
        return new Bounds(transform.position + Vector3.down * 0.2f, new Vector3(width, 0.4f, width));
    }

    private void Awake()
    {
        EnsureMaterials();
        if (useForestTheme)
        {
            BuildForestTotemShaft();
        }
        else if (!TryBuildModelShaft())
        {
            var shaft = CreatePart(PrimitiveType.Cube, "Shaft", transform, new Vector3(0f, -height * 0.5f, 0f), new Vector3(width, height, width), false);
            Paint(shaft, StoneColor, Color.black);

            // 몸통을 따라 일정 간격으로 두른 띠 장식 (돌을 쌓은 듯한 질감)
            for (float y = -1.4f; y > -height + 0.5f; y -= 2.6f)
            {
                var band = CreatePart(PrimitiveType.Cube, "Band", transform, new Vector3(0f, y, 0f), new Vector3(width + 0.14f, 0.22f, width + 0.14f), false);
                Paint(band, BandColor, Color.black);
            }
        }

        CreateAbilityPad();

        var body = gameObject.AddComponent<BoxCollider>();
        body.size = new Vector3(width, height, width);
        body.center = new Vector3(0f, -height * 0.5f, 0f);
    }

    private void BuildForestTotemShaft()
    {
        Material barkMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_BarkWarm") ?? solidMaterial;
        Material mossMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_FoliageDeep") ?? solidMaterial;

        var coreTrunk = CreatePart(PrimitiveType.Cylinder, "ForestTrunkCore", transform, new Vector3(0f, -height * 0.5f, 0f), new Vector3(width * 0.88f, height * 0.5f, width * 0.88f), false);
        if (barkMat != null) coreTrunk.sharedMaterial = barkMat;

        for (int i = 0; i < 6; i++)
        {
            float ang = i * Mathf.PI / 3f;
            float rx = Mathf.Cos(ang) * width * 0.36f;
            float rz = Mathf.Sin(ang) * width * 0.36f;
            var rib = CreatePart(PrimitiveType.Cylinder, $"BarkRib_{i}", transform, new Vector3(rx, -height * 0.5f, rz), new Vector3(width * 0.26f, height * 0.495f, width * 0.26f), false);
            if (barkMat != null) rib.sharedMaterial = barkMat;
        }

        for (float y = -1.8f; y > -height + 0.8f; y -= 3.2f)
        {
            var mossCollar = CreatePart(PrimitiveType.Cylinder, "MossVineCollar", transform, new Vector3(0f, y, 0f), new Vector3(width * 1.02f, 0.18f, width * 1.02f), false);
            if (mossMat != null) mossCollar.sharedMaterial = mossMat;
        }
    }

    /// <summary>FBX 모델의 기둥 메시를 폭/높이에 맞춰 윗면 아래로 늘어뜨립니다. 모델이 없으면 false.</summary>
    private bool TryBuildModelShaft()
    {
        if (shaftModel == null) return false;

        MeshFilter source = null;
        foreach (var mf in shaftModel.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != null && mf.name.StartsWith("pillar")) { source = mf; break; }
        }
        if (source == null) return false;

        Bounds b = source.sharedMesh.bounds; // 원본: 밑면 y=0, 윗면 y=b.max.y, 폭 b.size.x
        var go = new GameObject("Shaft");
        go.transform.SetParent(transform, false);
        go.transform.localScale = new Vector3(width / b.size.x, height / b.size.y, width / b.size.z);
        go.transform.localPosition = new Vector3(0f, -height - b.min.y * go.transform.localScale.y, 0f);

        go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        var rend = go.AddComponent<MeshRenderer>();
        var srcRend = source.GetComponent<MeshRenderer>();
        if (srcRend != null) rend.sharedMaterials = srcRend.sharedMaterials;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return true;
    }

    /// <summary>
    /// 기둥 윗면의 덮개 판. 카드 능력은 이 판에 부여됩니다(바운스/확장/회전/부유 등이 기둥 몸통이나 사다리를 망가뜨리지 않도록
    /// 몸통은 그대로 두고 윗판만 변하는 구조). 윗면이 몸통보다 2cm 높아 서 있는 발판 판정이 항상 이 판으로 잡힙니다.
    /// </summary>
    public PuzzleInteractableObject AbilityPad { get; private set; }

    private void EnsureMaterials()
    {
        if (solidMaterial == null || solidMaterial.name == "MT_StageMarker")
        {
            var brickMat = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
            if (brickMat == null)
            {
#if UNITY_EDITOR
                brickMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/M_DungeonBrickPlatform.mat");
                if (brickMat == null)
                    brickMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/MT_JumpPlatform.mat");
#endif
            }
            if (brickMat != null) solidMaterial = brickMat;
        }
    }

    private void CreateAbilityPad()
    {
        EnsureMaterials();
        // 콜라이더를 남겨 두어야 하므로 CreatePart(콜라이더 제거)를 쓰지 않고 직접 생성
        GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cap.name = "Cap";
        cap.transform.SetParent(transform, false);
        cap.transform.localPosition = new Vector3(0f, -0.04f, 0f);
        cap.transform.localScale = new Vector3(width, 0.12f, width);

        var rend = cap.GetComponent<Renderer>();
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        if (solidMaterial != null) rend.sharedMaterial = solidMaterial;

        AbilityPad = cap.AddComponent<PuzzleInteractableObject>();
        AbilityPad.startWithTrait = false;
        AbilityPad.normalColor = Color.white;
    }

    /// <summary>주어진 위치에서 수평으로 가장 가까운 기둥을 반환합니다(없으면 null).</summary>
    public static HPillar FindNearest(Vector3 position, float maxHorizontalDistance)
    {
        HPillar best = null;
        float bestDist = maxHorizontalDistance;
        foreach (var pillar in FindObjectsByType<HPillar>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Vector3 d = pillar.transform.position - position;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist <= bestDist)
            {
                bestDist = dist;
                best = pillar;
            }
        }
        return best;
    }
}
