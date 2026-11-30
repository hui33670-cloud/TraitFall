using UnityEngine;

/// <summary>
/// 구버전 빙판 발판 호환 컴포넌트.
/// 던전 테마와 어울리지 않는 하늘색 단색 블록 대신 표준 던전 석재 벽돌(M_DungeonBrickPlatform)로 렌더링하여
/// 통일감 있는 던전 석재 비주얼을 유지합니다.
/// </summary>
public class HIcePlatform : HStageObject
{
    [Header("[발판 크기 설정]")]
    public Vector3 size = new Vector3(4f, 0.8f, 2.8f);
    [Range(0.05f, 1f)] public float iceGrip = 1.0f;

    private static Material _cachedBrickMat;

    private void Awake()
    {
        // 3~5층 구 빙판 발판도 1층과 동일하게 카드 설치 대상으로 취급합니다.
        if (GetComponent<PuzzleInteractableObject>() == null)
        {
            var pio = gameObject.AddComponent<PuzzleInteractableObject>();
            pio.startWithTrait = false;
            pio.normalColor = Color.white;
        }

        BuildStoneVisual();
    }

    public void BuildStoneVisual()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var ch = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(ch);
            else DestroyImmediate(ch);
        }

        var slab = CreatePart(PrimitiveType.Cube, "StoneSlab", transform, Vector3.zero, size, false);
        if (_cachedBrickMat == null)
        {
            _cachedBrickMat = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
#if UNITY_EDITOR
            if (_cachedBrickMat == null)
                _cachedBrickMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/M_DungeonBrickPlatform.mat");
#endif
        }

        if (_cachedBrickMat != null)
        {
            slab.sharedMaterial = _cachedBrickMat;
            slab.SetPropertyBlock(null);
        }
        else
        {
            Paint(slab, Color.white, Color.black);
        }

        if (TryGetComponent<PuzzleInteractableObject>(out var puzzle))
        {
            puzzle.RefreshRendererCache(slab);
        }
    }
}
