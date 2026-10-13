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
        var shaft = CreatePart(PrimitiveType.Cube, "Shaft", transform, new Vector3(0f, -height * 0.5f, 0f), new Vector3(width, height, width), false);
        Paint(shaft, StoneColor, Color.black);

        CreateAbilityPad();

        // 몸통을 따라 일정 간격으로 두른 띠 장식 (돌을 쌓은 듯한 질감)
        for (float y = -1.4f; y > -height + 0.5f; y -= 2.6f)
        {
            var band = CreatePart(PrimitiveType.Cube, "Band", transform, new Vector3(0f, y, 0f), new Vector3(width + 0.14f, 0.22f, width + 0.14f), false);
            Paint(band, BandColor, Color.black);
        }

        var body = gameObject.AddComponent<BoxCollider>();
        body.size = new Vector3(width, height, width);
        body.center = new Vector3(0f, -height * 0.5f, 0f);
    }

    /// <summary>
    /// 기둥 윗면의 덮개 판. 카드 능력은 이 판에 부여됩니다(바운스/확장/회전/부유 등이 기둥 몸통이나 사다리를 망가뜨리지 않도록
    /// 몸통은 그대로 두고 윗판만 변하는 구조). 윗면이 몸통보다 2cm 높아 서 있는 발판 판정이 항상 이 판으로 잡힙니다.
    /// </summary>
    public PuzzleInteractableObject AbilityPad { get; private set; }

    private void CreateAbilityPad()
    {
        // 콜라이더를 남겨 두어야 하므로 CreatePart(콜라이더 제거)를 쓰지 않고 직접 생성
        GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cap.name = "Cap";
        cap.transform.SetParent(transform, false);
        cap.transform.localPosition = new Vector3(0f, -0.18f, 0f);
        cap.transform.localScale = new Vector3(width + 0.3f, 0.4f, width + 0.3f);

        var rend = cap.GetComponent<Renderer>();
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        if (solidMaterial != null) rend.sharedMaterial = solidMaterial;
        Paint(rend, TopColor, Color.black);

        AbilityPad = cap.AddComponent<PuzzleInteractableObject>();
        AbilityPad.startWithTrait = false;
        AbilityPad.normalColor = TopColor;
    }

    /// <summary>주어진 위치에서 수평으로 가장 가까운 기둥을 반환합니다(없으면 null).</summary>
    public static HPillar FindNearest(Vector3 position, float maxHorizontalDistance)
    {
        HPillar best = null;
        float bestDist = maxHorizontalDistance;
        foreach (var pillar in FindObjectsByType<HPillar>(FindObjectsInactive.Include, FindObjectsSortMode.None))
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
