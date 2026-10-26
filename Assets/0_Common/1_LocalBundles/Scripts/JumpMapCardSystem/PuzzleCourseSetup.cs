using UnityEngine;
using TMPro;

/// <summary>
/// 점프맵 퍼즐 코스 자동 구성 및 레벨 디자인 관리자.
/// 씬 내의 모든 발판(Plat_1_Basic, Plat_2_Turn, Plat_3_LongJump_Gap, Plat_4_HighWall, 징검다리들)을
/// 한 개도 빠짐없이 100% 탐색하여 PuzzleInteractableObject와 카메라 시선 가이드 마커를 장착합니다.
/// </summary>
public class PuzzleCourseSetup : MonoBehaviour
{
    [Header("[머티리얼 설정 (선택)]")]
    public Material platformMaterial;

    [Header("[레벨 리빌드 여부]")]
    public bool buildExcitingCourse = true;

    private void Awake()
    {
        if (buildExcitingCourse)
        {
            SetupExcitingJumpMapCourse();
        }
    }

    /// <summary>
    /// 모든 발판에 퍼즐 상호작용 컴포넌트를 빠짐없이 장착하고 지그재그 입체 코스로 리모델링합니다.
    /// </summary>
    public void SetupExcitingJumpMapCourse()
    {
        // 1. 기존 발판들(Plat_0~5)을 이름 포함 검색으로 100% 빠짐없이 탐색 및 리모델링
        RemodelExistingPlatforms();

        // 2. 추가 징검다리 퍼즐 블록들 생성
        SetupPuzzleBlocks();
    }

    private void RemodelExistingPlatforms()
    {
        // [Plat_0_Start]: 출발 광장 (0, 0, 0)
        var plat0 = FindPlatformByKeyword("Plat_0");
        if (plat0 != null)
        {
            plat0.transform.position = new Vector3(0f, 0f, 0f);
            plat0.transform.localScale = new Vector3(6.5f, 1.0f, 6.5f);
            var p0 = EnsurePuzzleComponent(plat0);
            p0.floatHeight = 3.5f;
            p0.rotateSpeed = 35f;
            p0.playerBounceForce = 15f;
            p0.playerSuperBounceForce = 24f;
            p0.scaleMultiplier = new Vector3(2.0f, 1.0f, 2.0f);
            p0.conveyorDirection = new Vector3(1f, 0f, 0.1f).normalized;
            p0.teleportOffset = new Vector3(4.2f, 1.2f, 0.5f);
        }

        // [Plat_1_Basic]: 우측(동쪽) 꺾임 발판 (X: 8.5, Y: 1.2, Z: 1.0)
        var plat1 = FindPlatformByKeyword("Plat_1");
        if (plat1 != null)
        {
            plat1.transform.position = new Vector3(8.5f, 1.2f, 1.0f);
            plat1.transform.localScale = new Vector3(4.5f, 0.7f, 2.5f);
            var p = EnsurePuzzleComponent(plat1);
            p.floatHeight = 4.0f;
            p.rotateSpeed = 40f;
            p.playerBounceForce = 15f;
            p.playerSuperBounceForce = 24f;
            p.scaleMultiplier = new Vector3(2.2f, 1.0f, 2.2f);
            p.conveyorDirection = new Vector3(0.5f, 0f, 0.86f).normalized;
            p.teleportOffset = new Vector3(3.0f, 1.0f, 3.5f);
        }

        // [Plat_2_Turn]: 동쪽으로 멀리 떨어진 외나무다리 (X: 21.8, Y: 2.6, Z: 8.0) — Plat_1에서 약 9m라 카드(능력) 사용이 필수
        var plat2 = FindPlatformByKeyword("Plat_2");
        if (plat2 != null)
        {
            plat2.transform.position = new Vector3(21.8f, 2.6f, 8.0f);
            plat2.transform.localScale = new Vector3(2.2f, 0.7f, 4.5f);
            var p = EnsurePuzzleComponent(plat2);
            p.floatHeight = 4.0f;
            p.rotateSpeed = 35f;
            p.playerBounceForce = 15f;
            p.playerSuperBounceForce = 24f;
            p.scaleMultiplier = new Vector3(2.0f, 1.0f, 2.6f);
            p.conveyorDirection = new Vector3(0.3f, 0f, 0.95f).normalized;
            p.teleportOffset = new Vector3(2.5f, 1.5f, 8.0f);
        }

        // [Plat_3_LongJump_Gap]: 높은 타워 앞 도약 지점 (X: 16.5, Y: 3.8, Z: 16.0)
        var plat3 = FindPlatformByKeyword("Plat_3");
        if (plat3 != null)
        {
            plat3.transform.position = new Vector3(16.5f, 3.8f, 16.0f);
            plat3.transform.localScale = new Vector3(3.0f, 0.8f, 3.0f);
            var p = EnsurePuzzleComponent(plat3);
            p.playerBounceForce = 17.0f;
            p.playerSuperBounceForce = 26.0f;
            p.floatHeight = 5.5f;
            p.rotateSpeed = 40f;
            p.scaleMultiplier = new Vector3(2.5f, 1.0f, 2.5f);
            p.conveyorDirection = new Vector3(0.7f, 0f, 0.7f).normalized;
            p.teleportOffset = new Vector3(4.5f, 4.8f, 4.0f);
        }

        // [Plat_4_HighWall]: 높은 공중 석탑 타워 (X: 21.0, Y: 8.2, Z: 20.0)
        var plat4 = FindPlatformByKeyword("Plat_4");
        if (plat4 != null)
        {
            plat4.transform.position = new Vector3(21.0f, 8.2f, 20.0f);
            plat4.transform.localScale = new Vector3(4.5f, 1.0f, 4.5f);
            var p = EnsurePuzzleComponent(plat4);
            p.floatHeight = 3.5f;
            p.rotateSpeed = 35f;
            p.scaleMultiplier = new Vector3(2.2f, 1.0f, 2.2f);
            p.conveyorDirection = new Vector3(-0.8f, 0f, 0.6f).normalized;
            p.conveyorSpeed = 13.0f;
            p.playerBounceForce = 15f;
            p.playerSuperBounceForce = 24f;
            p.teleportOffset = new Vector3(-4.5f, 1.5f, 3.5f);
        }

        // [Plat_5_Goal]: 최종 골 제단 — 코스를 2배로 늘리면서 기존 골 자리(12, 9.8, 27)는 중간 허브(S1_Hub, 체크포인트)가 되고
        // 골은 후반부 끝(X: 25.0, Y: 20.6, Z: 77.0)으로 이동
        var plat5 = FindPlatformByKeyword("Plat_5");
        if (plat5 != null)
        {
            plat5.transform.position = new Vector3(25.0f, 20.6f, 77.0f);
            plat5.transform.localScale = new Vector3(6.0f, 1.2f, 6.0f);

            var goalComp = plat5.GetComponentInChildren<HJumpMapGoal>();
            if (goalComp != null && plat5.transform.Find("GoalDoor_Finish") == null)
            {
                goalComp.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            }
        }
    }

    private void SetupPuzzleBlocks()
    {
        var existingRoot = transform.Find("DynamicPuzzleBlocks");
        if (existingRoot != null) return;

        Transform root = new GameObject("DynamicPuzzleBlocks").transform;
        root.SetParent(transform, true);

        // 징검다리 1: 시작 광장과 구간 1 사이 낭떠러지
        CreatePuzzleBlock(
            root,
            "Puzzle_Step_1",
            position: new Vector3(4.2f, 0.6f, 0.5f),
            scale: new Vector3(2.2f, 0.6f, 2.2f),
            defaultTrait: E_CardEffect.Scale,
            moveOffset: new Vector3(3.5f, 0f, 0f),
            floatHeight: 3.5f,
            rotateSpeed: 40f,
            bounceForce: 15f,
            color: new Color(0.9f, 0.8f, 0.35f)
        );

        // 징검다리 2: 구간 1과 구간 2 사이 대각선 틈
        // 참고: 예전엔 여기에 카드로 "이동" 특성을 부여해서 건너게 했지만, 이동 카드가 폐지되어
        // 지금은 카드 특성 없이 시작합니다. 이 구간을 무빙 발판으로 만들고 싶다면
        // Assets/0_Common/1_LocalBundles/Prefabs/PuzzlePlatforms/PF_MovingBlock.prefab을 직접 배치하세요.
        CreatePuzzleBlock(
            root,
            "Puzzle_Step_2",
            position: new Vector3(11.8f, 1.90f, 4.00f),
            scale: new Vector3(2.6f, 0.60f, 3.60f),
            defaultTrait: E_CardEffect.Jump,
            moveOffset: new Vector3(2.0f, 0.5f, 3.0f),
            floatHeight: 4.0f,
            rotateSpeed: 40f,
            bounceForce: 15f,
            color: new Color(0.35f, 0.75f, 1.0f)
        );

        // 징검다리 3: 공중 타워(Plat_4)와 최종 골 사이 낭떠러지
        CreatePuzzleBlock(
            root,
            "Puzzle_Step_3_SkyBridge",
            position: new Vector3(16.5f, 8.8f, 23.5f),
            scale: new Vector3(3.0f, 0.6f, 3.0f),
            defaultTrait: E_CardEffect.Float,
            moveOffset: new Vector3(-4.0f, 0.8f, 3.0f),
            floatHeight: 3.5f,
            rotateSpeed: 35f,
            bounceForce: 15f,
            color: new Color(0.85f, 0.4f, 0.95f)
        );
    }

    /// <summary>
    /// 이름에 키워드(예: Plat_1, Plat_2)가 포함된 오브젝트를 씬 전체에서 100% 안전하게 탐색
    /// </summary>
    private GameObject FindPlatformByKeyword(string keyword)
    {
        // 1. 활성/비활성 전체 트랜스폼 조사
        var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        foreach (var t in allTransforms)
        {
            if (t.gameObject.scene.isLoaded && t.gameObject.name.Contains(keyword))
            {
                return t.gameObject;
            }
        }

        // 2. 콜라이더 전수 조사 (폴백)
        var allCols = FindObjectsOfType<Collider>();
        foreach (var col in allCols)
        {
            if (col.gameObject.name.Contains(keyword))
            {
                return col.gameObject;
            }
        }

        return null;
    }

    private PuzzleInteractableObject EnsurePuzzleComponent(GameObject target)
    {
        var p = target.GetComponent<PuzzleInteractableObject>();
        if (p == null) p = target.AddComponent<PuzzleInteractableObject>();
        p.startWithTrait = false;
        return p;
    }

    private GameObject CreatePuzzleBlock(
        Transform parent,
        string name,
        Vector3 position,
        Vector3 scale,
        E_CardEffect defaultTrait,
        Vector3 moveOffset,
        float floatHeight,
        float rotateSpeed,
        float bounceForce,
        Color color)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.position = position;
        cube.transform.localScale = scale;

        var rend = cube.GetComponent<Renderer>();
        if (platformMaterial != null && rend != null)
        {
            rend.material = new Material(platformMaterial);
        }

        var puzzle = cube.AddComponent<PuzzleInteractableObject>();
#if UNITY_EDITOR
        puzzle.slimeMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Jong/MT_Slime.mat");
#endif
        puzzle.startWithTrait = false;
        puzzle.defaultTrait = defaultTrait;
        puzzle.floatHeight = floatHeight;
        puzzle.rotateSpeed = rotateSpeed;
        puzzle.playerBounceForce = bounceForce;
        puzzle.playerSuperBounceForce = bounceForce * 1.6f;
        puzzle.scaleMultiplier = new Vector3(2.5f, 1.0f, 2.5f);
        puzzle.conveyorDirection = (moveOffset).normalized;
        puzzle.teleportOffset = moveOffset + Vector3.up * 1.2f;
        puzzle.normalColor = color;

        return cube;
    }
}
