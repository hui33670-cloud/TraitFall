#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 점프맵 스테이지 정적 검증기 (Play 없이 실행).
/// - 스테이지별 발판 간 거리/높이가 플레이어 점프 성능 안에 드는지(카드 없이 / 카드 필요) 분류
/// - 시작 → 골 경로 존재 여부와, 경로에 필요한 "카드 필요 구간" 수가 지급 패시브(3장) 이내인지
/// - 시작/골/체크포인트 표식(HStageMarker) 배치와 체크포인트 리스폰 동작
/// 메뉴: Tools/점프맵 스테이지 검증   |   배치모드: -executeMethod JumpMapStageValidator.RunBatch
/// </summary>
public static class JumpMapStageValidator
{
    private const string ScenePath = "Assets/Scenes/4_GameScene.unity";
    private const string ForestScenePath = "Assets/Scenes/4_ForestGameScene.unity";
    private const int PassiveCount = 3;
    private const int MinCardEdges = 3;

    private class PlatformInfo
    {
        public string name;
        public Bounds bounds;
        public PuzzleInteractableObject puzzle;
        public HPillar pillar;
        public float Top => bounds.max.y;
    }

    private enum E_EdgeType
    {
        Free,
        Hard,
        Card,
        Impossible
    }

    [MenuItem("Tools/점프맵 스테이지 검증")]
    public static void RunFromMenu()
    {
        var active = EditorSceneManager.GetActiveScene();
        if (active.path != ScenePath)
        {
            EditorUtility.DisplayDialog("점프맵 스테이지 검증", "4_GameScene을 연 상태에서 실행해주세요.", "확인");
            return;
        }
        if (active.isDirty)
        {
            EditorUtility.DisplayDialog("점프맵 스테이지 검증", "검증 중 런타임 코스 구성을 적용했다가 되돌리므로, 씬을 먼저 저장한 뒤 실행해주세요.", "확인");
            return;
        }

        bool isOk = Run();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorUtility.DisplayDialog("점프맵 스테이지 검증", isOk ? "모든 검증 통과 (자세한 내용은 Console)" : "실패 항목이 있습니다 (Console 확인)", "확인");
    }

    public static void RunBatch()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        bool isOk = Run();
        EditorApplication.Exit(isOk ? 0 : 1);
    }

    [MenuItem("Tools/TraitFall/Validate Forest Stages")]
    public static void RunForestFromMenu()
    {
        var active = EditorSceneManager.GetActiveScene();
        if (active.path != ForestScenePath)
        {
            EditorUtility.DisplayDialog("숲 챕터 스테이지 검증", "4_ForestGameScene을 연 상태에서 실행해주세요.", "확인");
            return;
        }
        bool isOk = RunForest();
        EditorUtility.DisplayDialog("숲 챕터 스테이지 검증", isOk ? "숲 5개 스테이지 모두 통과 (Console 확인)" : "실패 항목이 있습니다 (Console 확인)", "확인");
    }

    public static void RunForestBatch()
    {
        EditorSceneManager.OpenScene(ForestScenePath, OpenSceneMode.Single);
        bool isOk = RunForest();
        EditorApplication.Exit(isOk ? 0 : 1);
    }

    public static bool RunForest()
    {
        var report = new StringBuilder();
        bool isOk = true;
        Physics.SyncTransforms();

        var player = Object.FindFirstObjectByType<HPlatformerPlayer>();
        float jumpHeight = player != null ? player.jumpHeight : 2.4f;
        float gravity = player != null ? Mathf.Abs(player.gravity) : 22f;
        float moveSpeed = player != null ? player.moveSpeed : 8.5f;
        report.AppendLine($"[숲 챕터 검증] 점프높이 {jumpHeight:F2}m / 중력 {gravity:F1} / 이속 {moveSpeed:F1}");

        var db = AssetDatabase.LoadAssetAtPath<JumpMapStageDatabase>(JumpMapStageDatabase.ASSET_PATH);
        if (db != null) db.LoadFromJson();
        if (db == null || db.stages == null)
        {
            Debug.LogError("[숲 검증 실패] JumpMapStageDatabase를 읽을 수 없습니다.");
            return false;
        }

        var rootObjects = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        var originalActive = new Dictionary<GameObject, bool>();
        foreach (var r in rootObjects)
        {
            if (r != null && IsCoursePlatformRoot(r.name)) originalActive[r] = r.activeSelf;
        }

        try
        {
            for (int i = 0; i < db.stages.Count; i++)
            {
                var stage = db.stages[i];
                if (HChapterContext.GetChapterFromStorageStage(stage.stageNumber) != 2) continue;

                int localStage = HChapterContext.ToLocalStageNumber(stage.stageNumber);
                ActivateCourseRootsOnly(rootObjects, localStage);
                PuzzleInteractableObject.InvalidateStageCaches();
                Physics.SyncTransforms();

                var stageGoals = Object.FindObjectsByType<HJumpMapGoal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                var stageMarkers = Object.FindObjectsByType<HStageMarker>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                var stageHazards = Object.FindObjectsByType<HStageObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                var stageLadders = Object.FindObjectsByType<HLadder>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                var stagePlatforms = CollectPlatforms(stageGoals);

                report.AppendLine($"=== 숲 {stage.stageNumber} ({stage.stageName}, {stage.stageGroupName}) ===");
                if (stageGoals.Length != 1) { report.AppendLine("  [실패] 골 개수 != 1"); isOk = false; continue; }

                var startPlat = FindBelow(stagePlatforms, stage.spawnPosition);
                var goalPlat = FindBelow(stagePlatforms, stageGoals[0].transform.position);
                if (startPlat == null || goalPlat == null) { report.AppendLine("  [실패] 시작/골 발판 누락"); isOk = false; continue; }

                var ladderPairs = new List<KeyValuePair<PlatformInfo, PlatformInfo>>();
                isOk &= CollectLadderPairs(report, stagePlatforms, stageLadders, ladderPairs);
                isOk &= CheckRoute(report, stagePlatforms, startPlat, goalPlat, jumpHeight, gravity, moveSpeed, ladderPairs);
                isOk &= CheckMarkers(report, stageMarkers, stage.spawnPosition, stageGoals[0].transform.position);
                isOk &= CheckCardRestriction(report, stagePlatforms, startPlat, goalPlat, stageMarkers, stageHazards);
                isOk &= CheckInsideWalls(report, localStage, stagePlatforms, stageGoals);
                isOk &= CheckCheckpointMobClearance(report, stageMarkers, stageHazards);
                isOk &= CheckCourseTargetsAndOverlaps(report, stagePlatforms, goalPlat);
            }
        }
        finally
        {
            foreach (var kv in originalActive)
            {
                if (kv.Key != null) kv.Key.SetActive(kv.Value);
            }
            PuzzleInteractableObject.InvalidateStageCaches();
            Physics.SyncTransforms();
        }

        report.Insert(0, isOk ? "<color=green>[숲 챕터 스테이지 검증 통과]</color>\n" : "<color=red>[숲 챕터 스테이지 검증 실패]</color>\n");
        Debug.Log(report.ToString());
        return isOk;
    }

    private static bool Run()
    {
        var report = new StringBuilder();
        bool isOk = true;

        Physics.SyncTransforms();

        // 런타임에 PuzzleCourseSetup이 스테이지 1 발판 위치를 코드로 덮어쓰므로, 같은 상태로 만든 뒤 검증
        var setupObj = new GameObject("__StageValidatorSetup");
        var setup = setupObj.AddComponent<PuzzleCourseSetup>();
        setup.SetupExcitingJumpMapCourse();
        Physics.SyncTransforms();

        var player = Object.FindFirstObjectByType<HPlatformerPlayer>();
        float jumpHeight = player != null ? player.jumpHeight : 2.4f;
        float gravity = player != null ? Mathf.Abs(player.gravity) : 22f;
        float moveSpeed = player != null ? player.moveSpeed : 8.5f;
        report.AppendLine($"[플레이어 성능] 점프높이 {jumpHeight:F2}m / 중력 {gravity:F1} / 이동속도 {moveSpeed:F1} / 평지 최대 도약거리 {MaxReach(0f, jumpHeight, gravity, moveSpeed):F1}m");

        var db = AssetDatabase.LoadAssetAtPath<JumpMapStageDatabase>(JumpMapStageDatabase.ASSET_PATH);
        if (db != null) db.LoadFromJson(); // 런타임과 동일하게 JSON(JumpMapStageData.json)을 우선 반영 (메모리 상에서만)
        if (db == null || db.stages == null || db.stages.Count == 0)
        {
            report.AppendLine("[실패] 스테이지 데이터베이스를 읽을 수 없습니다.");
            Object.DestroyImmediate(setupObj);
            Debug.Log(report.ToString());
            return false;
        }

        // 모든 스테이지가 단일 던전([Stage_1_DungeonMap], X=0)에서 코스 루트만 켜고 끄므로,
        // 검증 시에도 코스 루트의 원래 활성 상태를 저장해 두고 각 코스별로 단독 활성화하여 검증합니다.
        var rootObjects = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        var originalActive = new Dictionary<GameObject, bool>();
        foreach (var r in rootObjects)
        {
            if (r == null) continue;
            if (IsCoursePlatformRoot(r.name) || r.name.EndsWith("_DungeonMap]"))
            {
                originalActive[r] = r.activeSelf;
            }
        }

        var allCheckpoints = new List<HStageMarker>();
        var seenGroups = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

        try
        {
            for (int stageIdx = 0; stageIdx < db.stages.Count; stageIdx++)
            {
                var stage = db.stages[stageIdx];
                if (HChapterContext.GetChapterFromStorageStage(stage.stageNumber) != 1) continue;
                string groupKey = !string.IsNullOrEmpty(stage.stageGroupName)
                    ? stage.stageGroupName.Trim()
                    : $"X:{stage.spawnPosition.x:F2},Z:{stage.spawnPosition.z:F2}";
                if (!seenGroups.Add(groupKey)) continue;

                int courseNumber = stageIdx + 1;
                ActivateCourseRootsOnly(rootObjects, courseNumber);
                if (courseNumber == 1)
                {
                    setup.SetupExcitingJumpMapCourse();
                }
                PuzzleInteractableObject.InvalidateStageCaches();
                Physics.SyncTransforms();

                var stageGoals = FilterNotInDungeonMap(Object.FindObjectsByType<HJumpMapGoal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
                var stageMarkers = FilterNotInDungeonMap(Object.FindObjectsByType<HStageMarker>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
                var stageHazards = FilterNotInDungeonMap(Object.FindObjectsByType<HStageObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
                var stageLadders = FilterNotInDungeonMap(Object.FindObjectsByType<HLadder>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
                var stagePlatforms = CollectPlatforms(stageGoals);

                foreach (var m in stageMarkers)
                {
                    if (m != null && m.markerType == E_StageMarkerType.Checkpoint)
                        allCheckpoints.Add(m);
                }

                report.AppendLine($"=== {stage.stageName} ({groupKey}, 스폰 {stage.spawnPosition}) ===");
                report.AppendLine($"  발판 {stagePlatforms.Count}개 / 골 {stageGoals.Length}개 / 표식 {stageMarkers.Length}개");
                if (stageGoals.Length != 1) { report.AppendLine("  [실패] 스테이지당 골은 정확히 1개여야 합니다."); isOk = false; continue; }

                var startPlat = FindBelow(stagePlatforms, stage.spawnPosition);
                var goalPlat = FindBelow(stagePlatforms, stageGoals[0].transform.position);
                if (startPlat == null || goalPlat == null) { report.AppendLine("  [실패] 시작 또는 골 발판을 찾지 못했습니다."); isOk = false; continue; }

                var ladderPairs = new List<KeyValuePair<PlatformInfo, PlatformInfo>>();
                isOk &= CollectLadderPairs(report, stagePlatforms, stageLadders, ladderPairs);
                isOk &= CheckRoute(report, stagePlatforms, startPlat, goalPlat, jumpHeight, gravity, moveSpeed, ladderPairs);
                isOk &= CheckMarkers(report, stageMarkers, stage.spawnPosition, stageGoals[0].transform.position);
                isOk &= CheckCardRestriction(report, stagePlatforms, startPlat, goalPlat, stageMarkers, stageHazards);
                isOk &= CheckHazards(report, stageHazards);
                isOk &= CheckInsideWalls(report, courseNumber, stagePlatforms, stageGoals);
                isOk &= CheckCheckpointMobClearance(report, stageMarkers, stageHazards);
                isOk &= CheckCourseTargetsAndOverlaps(report, stagePlatforms, goalPlat);
            }
        }
        finally
        {
            foreach (var kv in originalActive)
            {
                if (kv.Key != null) kv.Key.SetActive(kv.Value);
            }
            Physics.SyncTransforms();
        }

        isOk &= CheckCheckpointRespawn(report, allCheckpoints.ToArray());
        isOk &= CheckParTimes(report, db);

        Object.DestroyImmediate(setupObj);
        report.Insert(0, isOk ? "<color=green>[점프맵 스테이지 검증 통과]</color>\n" : "<color=red>[점프맵 스테이지 검증 실패]</color>\n");
        Debug.Log(report.ToString());
        return isOk;
    }

    private static bool IsCoursePlatformRoot(string rootName)
    {
        if (string.IsNullOrEmpty(rootName)) return false;
        return string.Equals(rootName, "Environment", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(rootName, "[CustomPuzzlePlatforms]", System.StringComparison.OrdinalIgnoreCase)
            || (rootName.StartsWith("[Stage_") && rootName.EndsWith("_Platforms]"));
    }

    private static void ActivateCourseRootsOnly(GameObject[] rootObjects, int courseNumber)
    {
        string expectedStagePlatforms = $"[Stage_{courseNumber}_Platforms]";
        string expectedDungeonMap = $"[Stage_{courseNumber}_DungeonMap]";
        bool hasCourseDungeonMap = false;
        foreach (var r in rootObjects)
        {
            if (r != null && string.Equals(r.name, expectedDungeonMap, System.StringComparison.OrdinalIgnoreCase))
            {
                hasCourseDungeonMap = true;
                break;
            }
        }

        foreach (var r in rootObjects)
        {
            if (r == null) continue;
            if (r.name.EndsWith("_DungeonMap]"))
            {
                bool shouldBeActive = hasCourseDungeonMap
                    ? string.Equals(r.name, expectedDungeonMap, System.StringComparison.OrdinalIgnoreCase)
                    : string.Equals(r.name, "[Stage_1_DungeonMap]", System.StringComparison.OrdinalIgnoreCase);
                r.SetActive(shouldBeActive);
                continue;
            }
            if (!IsCoursePlatformRoot(r.name)) continue;

            bool isCourseOne = courseNumber == 1 &&
                (string.Equals(r.name, "Environment", System.StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(r.name, "[CustomPuzzlePlatforms]", System.StringComparison.OrdinalIgnoreCase));
            bool isTargetStageRoot = string.Equals(r.name, expectedStagePlatforms, System.StringComparison.OrdinalIgnoreCase);
            r.SetActive(isCourseOne || isTargetStageRoot);
        }
    }

    private static T[] FilterNotInDungeonMap<T>(T[] items) where T : Component
    {
        var list = new List<T>(items.Length);
        foreach (var item in items)
        {
            if (item == null) continue;
            bool inDungeonMap = false;
            Transform cur = item.transform;
            while (cur != null)
            {
                if (cur.name.EndsWith("_DungeonMap]")) { inDungeonMap = true; break; }
                cur = cur.parent;
            }
            if (!inDungeonMap) list.Add(item);
        }
        return list.ToArray();
    }

    private static List<PlatformInfo> CollectPlatforms(HJumpMapGoal[] goals)
    {
        var result = new List<PlatformInfo>();
        var added = new HashSet<Collider>();

        foreach (var puzzle in Object.FindObjectsByType<PuzzleInteractableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var col = puzzle.GetComponent<Collider>();
            if (col != null && added.Add(col))
                result.Add(new PlatformInfo { name = puzzle.name, bounds = col.bounds, puzzle = puzzle });
        }

        // 빙판/불 발판은 PuzzleInteractableObject는 아니지만 코스를 이루는 발판 — 루트의 BoxCollider를 발판으로 포함
        foreach (var ice in Object.FindObjectsByType<HIcePlatform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var col = ice.GetComponent<Collider>();
            if (col != null && added.Add(col)) result.Add(new PlatformInfo { name = ice.name, bounds = col.bounds });
        }
        foreach (var fire in Object.FindObjectsByType<HFirePlatform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var col = fire.GetComponent<Collider>();
            if (col != null && added.Add(col)) result.Add(new PlatformInfo { name = fire.name, bounds = col.bounds });
        }

        // 기둥 윗면도 발판으로 포함 (사다리로 오르내림)
        foreach (var pillar in Object.FindObjectsByType<HPillar>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            result.Add(new PlatformInfo { name = pillar.name, bounds = pillar.GetTopBounds(), pillar = pillar });

        // 골 발판(Plat_5_Goal 등)은 카드 대상이 아니라 PuzzleInteractableObject가 없을 수 있어 별도로 포함
        foreach (var goal in goals)
        {
            var col = goal.transform.parent != null ? goal.transform.parent.GetComponent<Collider>() : null;
            if (col != null && added.Add(col))
                result.Add(new PlatformInfo { name = col.name, bounds = col.bounds });
        }

        return result;
    }

    private static int NearestStageIndex(JumpMapStageDatabase db, Vector3 position)
    {
        int best = 0;
        float bestDx = float.MaxValue;
        for (int i = 0; i < db.stages.Count; i++)
        {
            float dx = Mathf.Abs(db.stages[i].spawnPosition.x - position.x);
            if (dx < bestDx) { bestDx = dx; best = i; }
        }
        return best;
    }

    private static PlatformInfo FindBelow(List<PlatformInfo> platforms, Vector3 point)
    {
        PlatformInfo best = null;
        float bestDist = float.MaxValue;
        foreach (var p in platforms)
        {
            Vector3 flat = new Vector3(point.x, p.bounds.center.y, point.z);
            float dist = p.bounds.SqrDistance(flat);
            if (dist < bestDist && p.Top <= point.y + 3f)
            {
                bestDist = dist;
                best = p;
            }
        }
        return best;
    }

    private static float MaxReach(float rise, float jumpHeight, float gravity, float moveSpeed)
    {
        if (rise > jumpHeight) return 0f;
        float v0 = Mathf.Sqrt(2f * gravity * jumpHeight);
        float t = (v0 + Mathf.Sqrt(Mathf.Max(0f, v0 * v0 - 2f * gravity * rise))) / gravity;
        return moveSpeed * t;
    }

    private static float HorizontalGap(Bounds a, Bounds b)
    {
        float dx = Mathf.Max(0f, Mathf.Abs(a.center.x - b.center.x) - (a.extents.x + b.extents.x));
        float dz = Mathf.Max(0f, Mathf.Abs(a.center.z - b.center.z) - (a.extents.z + b.extents.z));
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static E_EdgeType Classify(PlatformInfo from, PlatformInfo to, float jumpHeight, float gravity, float moveSpeed)
    {
        float gap = HorizontalGap(from.bounds, to.bounds);
        float rise = to.Top - from.Top;
        float reach = MaxReach(Mathf.Max(rise, 0f), jumpHeight, gravity, moveSpeed);

        if (rise <= 1.8f && gap <= Mathf.Min(0.8f * reach, 6.0f)) return E_EdgeType.Free;
        if (rise <= jumpHeight && gap <= 0.95f * reach) return E_EdgeType.Hard;
        if (gap <= 13f && rise <= 8f) return E_EdgeType.Card;
        return E_EdgeType.Impossible;
    }

    private static bool CheckRoute(StringBuilder report, List<PlatformInfo> platforms, PlatformInfo start, PlatformInfo goal, float jumpHeight, float gravity, float moveSpeed, List<KeyValuePair<PlatformInfo, PlatformInfo>> ladderPairs)
    {
        int n = platforms.Count;
        int startIndex = platforms.IndexOf(start);
        int goalIndex = platforms.IndexOf(goal);

        // 다익스트라: Free/Hard 구간은 비용 0, 카드 필요 구간은 비용 1 → 골까지 필요한 최소 카드 사용 횟수
        var cost = new int[n];
        var previous = new int[n];
        for (int i = 0; i < n; i++) { cost[i] = int.MaxValue; previous[i] = -1; }
        cost[startIndex] = 0;

        var queue = new List<int> { startIndex };
        while (queue.Count > 0)
        {
            int best = 0;
            for (int i = 1; i < queue.Count; i++)
                if (cost[queue[i]] < cost[queue[best]]) best = i;
            int cur = queue[best];
            queue.RemoveAt(best);

            for (int next = 0; next < n; next++)
            {
                if (next == cur) continue;
                var type = IsLadderPair(ladderPairs, platforms[cur], platforms[next]) ? E_EdgeType.Free : Classify(platforms[cur], platforms[next], jumpHeight, gravity, moveSpeed);
                if (type == E_EdgeType.Impossible) continue;
                // 출발 발판에 능력을 쓸 수 없으면(시작/끝/체크포인트/함정 발판) 카드 구간으로 쓸 수 없음
                if (type == E_EdgeType.Card && !CanUseAbilityFrom(platforms[cur])) continue;
                int add = type == E_EdgeType.Card ? 1 : 0;
                if (cost[cur] + add < cost[next])
                {
                    cost[next] = cost[cur] + add;
                    previous[next] = cur;
                    queue.Add(next);
                }
            }
        }

        if (cost[goalIndex] == int.MaxValue)
        {
            report.AppendLine("  [실패] 시작에서 골까지 도달 가능한 경로가 없습니다.");
            return false;
        }

        var path = new List<int>();
        for (int at = goalIndex; at != -1; at = previous[at]) path.Insert(0, at);

        bool isOk = true;
        int cardEdges = 0;
        float routeLength = 0f;
        for (int i = 1; i < path.Count; i++)
            routeLength += Vector3.Distance(platforms[path[i - 1]].bounds.center, platforms[path[i]].bounds.center);
        for (int i = 1; i < path.Count; i++)
        {
            var a = platforms[path[i - 1]];
            var b = platforms[path[i]];
            var type = IsLadderPair(ladderPairs, a, b) ? E_EdgeType.Free : Classify(a, b, jumpHeight, gravity, moveSpeed);
            if (IsLadderPair(ladderPairs, a, b)) report.AppendLine($"    {a.name} -> {b.name}  [Ladder] 높이차 {b.Top - a.Top:+0.0;-0.0}m");
            else
            if (type == E_EdgeType.Card)
            {
                cardEdges++;
                // 카드 구간의 출발 발판이 시작/끝/체크포인트/함정 발판이면 능력을 쓸 수 없어 막히므로 실패 처리
                if (!CanUseAbilityFrom(a))
                {
                    report.AppendLine($"  [실패] 카드 구간 '{a.name} -> {b.name}'의 출발 발판에 능력을 쓸 수 없습니다(제한된 발판) — 사이에 일반 발판이 필요합니다.");
                    isOk = false;
                }
            }
            if (!IsLadderPair(ladderPairs, a, b))
                report.AppendLine($"    {a.name} -> {b.name}  간격 {HorizontalGap(a.bounds, b.bounds):F1}m / 높이차 {b.Top - a.Top:+0.0;-0.0}m  [{type}]");
        }

        // 지급된 능력 3개 중 최소 2개는 반드시 써야 클리어되도록(카드 필요 구간 2개 이상)
        if (cardEdges < MinCardEdges)
        {
            report.AppendLine($"  [실패] 카드가 필요한 구간이 {cardEdges}개뿐입니다 — 최소 {MinCardEdges}개(능력 3개 중 2개 이상 사용)가 필요합니다.");
            isOk = false;
        }
        else if (cardEdges > PassiveCount)
        {
            report.AppendLine($"  [실패] 카드가 필요한 구간이 {cardEdges}개로 지급 패시브({PassiveCount}장)보다 많습니다.");
            isOk = false;
        }
        else
        {
            report.AppendLine($"  [통과] 경로 발판 {path.Count}개, 카드 필요 구간 {cardEdges}개 (지급 {PassiveCount}장)");
        }
        report.AppendLine($"  [정보] 경로 길이 {routeLength:F0}m → 권장 기준 시간(parTime) {SuggestParTime(routeLength, cardEdges, moveSpeed):F0}초");
        return isOk;
    }

    /// <summary>
    /// 별 3(기준 시간) 권장값: 평균 이동 속도를 최고 속도의 절반으로 보고, 카드 사용 3초/장과 여유 8초를 더한 뒤 1.4배 여유를 두고 5초 단위로 올림.
    /// 최초 기준값일 뿐이며 실제 플레이 기록을 보고 JumpMapStageData.json의 parTime에서 조정합니다.
    /// </summary>
    private static float SuggestParTime(float routeLength, int cardEdges, float moveSpeed)
    {
        float seconds = (routeLength / (moveSpeed * 0.5f) + cardEdges * 3f + 8f) * 1.4f;
        return Mathf.Ceil(seconds / 5f) * 5f;
    }

    /// <summary>모든 층에 기준 시간(parTime)이 지정돼 있는지 — 없으면 세 번째 별을 얻을 수 없음.</summary>
    private static bool CheckParTimes(StringBuilder report, JumpMapStageDatabase db)
    {
        bool isOk = true;
        foreach (var stage in db.stages)
        {
            if (stage.parTime > 0f) continue;
            report.AppendLine($"[실패] {stage.stageName}: parTime(기준 시간)이 지정되지 않았습니다.");
            isOk = false;
        }
        if (isOk) report.AppendLine($"[통과] 기준 시간(parTime) — 전체 {db.stages.Count}개 층 지정됨");
        return isOk;
    }

    /// <summary>이 발판 위에서(또는 이 발판에) 능력을 쓸 수 있는지 — 기둥은 윗판(AbilityPad)이 카드를 받으므로 가능.</summary>
    private static bool CanUseAbilityFrom(PlatformInfo p)
    {
        if (p.pillar != null) return true;
        // 가라앉는 블록은 카드를 받지 않고, 무빙 블록은 감속 카드만 받으므로 카드 구간의 출발점이 될 수 없음
        if (p.puzzle is HSinkingBlock || p.puzzle is HMovingBlock) return false;
        return p.puzzle != null && !p.puzzle.IsAbilityRestricted;
    }

    private static bool IsLadderPair(List<KeyValuePair<PlatformInfo, PlatformInfo>> pairs, PlatformInfo a, PlatformInfo b)
    {
        foreach (var pair in pairs)
        {
            if ((pair.Key == a && pair.Value == b) || (pair.Key == b && pair.Value == a)) return true;
        }
        return false;
    }

    // 사다리마다 [바닥에서 올라타는 발판 ↔ 기둥 윗면] 연결을 찾음. 못 찾으면 사다리가 허공에 놓인 것이므로 실패
    private static bool CollectLadderPairs(StringBuilder report, List<PlatformInfo> platforms, HLadder[] ladders, List<KeyValuePair<PlatformInfo, PlatformInfo>> pairs)
    {
        bool isOk = true;
        foreach (var ladder in ladders)
        {
            Vector3 basePoint = ladder.transform.position + ladder.Normal * 0.8f;
            Vector3 topPoint = ladder.transform.position - ladder.Normal * 1.0f;

            PlatformInfo bottom = null, top = null;
            foreach (var p in platforms)
            {
                if (p.pillar == null && Mathf.Abs(p.Top - ladder.BottomFootY) <= 0.7f && p.bounds.SqrDistance(new Vector3(basePoint.x, p.bounds.center.y, basePoint.z)) <= 1.2f * 1.2f)
                    bottom = p;
                if (p.pillar != null && Mathf.Abs(p.Top - ladder.TopFootY) <= 0.5f && p.bounds.SqrDistance(new Vector3(topPoint.x, p.bounds.center.y, topPoint.z)) <= 0.3f * 0.3f)
                    top = p;
            }

            if (bottom == null || top == null)
            {
                report.AppendLine($"  [실패] 사다리 '{ladder.name}'의 {(bottom == null ? "바닥 발판" : "기둥 윗면")}을 찾지 못했습니다(허공에 놓였거나 높이가 안 맞음).");
                isOk = false;
                continue;
            }
            if (top.pillar.width < 2.4f)
            {
                report.AppendLine($"  [실패] 기둥 '{top.name}'의 폭({top.pillar.width:F1}m)이 좁아 사다리 꼭대기에서 올라설 공간이 부족합니다.");
                isOk = false;
            }
            pairs.Add(new KeyValuePair<PlatformInfo, PlatformInfo>(bottom, top));
            report.AppendLine($"  [통과] 사다리 '{ladder.name}': {bottom.name} ↔ {top.name} (높이 {ladder.height:F1}m)");
        }
        return isOk;
    }

    private static bool CheckMarkers(StringBuilder report, HStageMarker[] stageMarkers, Vector3 spawn, Vector3 goalPosition)
    {
        bool isOk = true;
        int startCount = 0, goalCount = 0, checkpointCount = 0;

        foreach (var m in stageMarkers)
        {
            if (m.solidMaterial == null || m.beamMaterial == null)
            {
                report.AppendLine($"  [실패] 표식 '{m.name}'에 머티리얼이 연결되지 않았습니다.");
                isOk = false;
            }

            switch (m.markerType)
            {
                case E_StageMarkerType.Start:
                    startCount++;
                    isOk &= CheckNear(report, m, spawn, "시작 표식이 스폰 지점과 멀리 떨어져 있습니다.");
                    break;
                case E_StageMarkerType.Goal:
                    goalCount++;
                    isOk &= CheckNear(report, m, goalPosition, "골 표식이 골 지점과 멀리 떨어져 있습니다.");
                    break;
                default:
                    checkpointCount++;
                    break;
            }
        }

        if (startCount != 1 || goalCount != 1 || checkpointCount < 1)
        {
            report.AppendLine($"  [실패] 표식 개수 이상 — 시작 {startCount}(1 필요) / 골 {goalCount}(1 필요) / 체크포인트 {checkpointCount}(1 이상 필요)");
            isOk = false;
        }
        else
        {
            report.AppendLine($"  [통과] 표식 — 시작 {startCount} / 골 {goalCount} / 체크포인트 {checkpointCount}");
        }
        return isOk;
    }

    private static bool CheckCardRestriction(StringBuilder report, List<PlatformInfo> stagePlatforms, PlatformInfo start, PlatformInfo goal, HStageMarker[] stageMarkers, HStageObject[] stageHazards)
    {
        var card = CardData.CreateCard(E_CardEffect.Jump);
        bool isOk = true;

        foreach (var endpoint in new[] { start, goal })
        {
            if (endpoint.puzzle == null) continue; // 카드 대상 컴포넌트가 없는 발판은 애초에 카드를 받을 수 없음
            if (endpoint.puzzle.CanAcceptCard(card))
            {
                report.AppendLine($"  [실패] 시작/끝 지점 발판 '{endpoint.name}'에 카드를 적용할 수 있습니다.");
                isOk = false;
            }
        }

        // 체크포인트 발판 / 움직이는·가라앉는 블록은 일반 카드 적용 불가, 화염·빙판·가시 함정 발판은 적용 가능
        int restrictedExtra = 0;
        int trapAllowedCount = 0;
        foreach (var p in stagePlatforms)
        {
            if (p.puzzle == null) continue;
            bool hasCheckpoint = false;
            foreach (var m in stageMarkers)
            {
                if (m.markerType != E_StageMarkerType.Checkpoint) continue;
                if (!IsOnPlatformTop(m.transform.position, p.bounds, 0.5f)) continue;
                hasCheckpoint = true;
                restrictedExtra++;
                if (p.puzzle.CanAcceptCard(card))
                {
                    report.AppendLine($"  [실패] 체크포인트 발판 '{p.name}'에 카드를 적용할 수 있습니다.");
                    isOk = false;
                }
            }

            if (p.puzzle is HMovingBlock || p.puzzle is HSinkingBlock)
            {
                restrictedExtra++;
                if (p.puzzle.CanAcceptCard(card))
                {
                    report.AppendLine($"  [실패] 움직이는/가라앉는 블록 '{p.name}'에 일반 카드를 적용할 수 있습니다.");
                    isOk = false;
                }
                continue;
            }

            if (hasCheckpoint || p == start || p == goal) continue;

            foreach (var h in stageHazards)
            {
                bool isTrap = (h is HSpikeHazard sp && !(sp.hasBaseSlab && sp.size.x >= 30f)) || h is HFirePlatform || h is HIcePlatform;
                if (!isTrap) continue;
                bool isSameOrOnTop = h.gameObject == p.puzzle.gameObject || IsOnPlatformTop(h.transform.position, p.bounds, 1.0f);
                if (!isSameOrOnTop) continue;
                trapAllowedCount++;
                if (!p.puzzle.CanAcceptCard(card) && !p.puzzle.IsAbilityRestricted)
                {
                    report.AppendLine($"  [실패] 함정('{h.name}') 발판 '{p.name}'에 카드를 적용할 수 없습니다.");
                    isOk = false;
                }
            }
        }
        report.AppendLine($"  [정보] 체크포인트/무빙 제한 확인 {restrictedExtra}건, 함정 발판 허용 확인 {trapAllowedCount}건");

        PlatformInfo normal = stagePlatforms.Find(p => p != start && p != goal && p.puzzle != null && p.puzzle.GetType() == typeof(PuzzleInteractableObject) && !p.puzzle.IsAbilityRestricted);
        if (normal == null || !normal.puzzle.CanAcceptCard(card))
        {
            report.AppendLine("  [실패] 일반 발판에도 카드를 적용할 수 없습니다(시작/끝 제한이 과도하게 적용됨).");
            isOk = false;
        }

        if (isOk) report.AppendLine($"  [통과] 시작/끝 지점은 카드 적용 불가, 일반 발판('{normal.name}')은 적용 가능");
        return isOk;
    }

    /// <summary>스테이지 발판과 골(문·기둥 포함)이 바깥 성벽 안쪽에 완전히 들어와 있는지 — 벽에 끼거나 맵 밖에 놓이는 것을 막습니다.</summary>
    private static bool CheckInsideWalls(StringBuilder report, int stageNumber, List<PlatformInfo> stagePlatforms, HJumpMapGoal[] stageGoals)
    {
        var root = GameObject.Find($"[Stage_{stageNumber}_DungeonMap]")
            ?? GameObject.Find("[Stage_1_DungeonMap]")
            ?? GameObject.Find($"[Stage_{stageNumber}_ForestMap]")
            ?? GameObject.Find("[Forest_Environment]");
        if (root == null) { report.AppendLine("  [정보] 던전/숲 경계 루트를 찾지 못해 벽 안쪽 검사를 건너뜁니다."); return true; }

        float north = float.MaxValue, south = float.MinValue, east = float.MaxValue, west = float.MinValue;
        foreach (var c in root.GetComponentsInChildren<Collider>(true))
        {
            Bounds b = c.bounds;
            if (c.name.StartsWith("Wall_North")) north = Mathf.Min(north, b.min.z);
            else if (c.name.StartsWith("Wall_South")) south = Mathf.Max(south, b.max.z);
            else if (c.name.StartsWith("Wall_East")) east = Mathf.Min(east, b.min.x);
            else if (c.name.StartsWith("Wall_West")) west = Mathf.Max(west, b.max.x);
        }
        if (north == float.MaxValue || east == float.MaxValue) { report.AppendLine("  [정보] 성벽 충돌체를 찾지 못해 벽 안쪽 검사를 건너뜁니다."); return true; }

        const float margin = 0.2f;
        bool isOk = true;
        void Verify(string label, Bounds b)
        {
            bool inside = b.max.z <= north - margin && b.max.x <= east - margin
                && (south == float.MinValue || b.min.z >= south + margin) && (west == float.MinValue || b.min.x >= west + margin);
            if (!inside)
            {
                report.AppendLine($"  [실패] '{label}'이(가) 성벽 밖이거나 벽에 걸쳐 있습니다 (x {b.min.x:F1}~{b.max.x:F1}, z {b.min.z:F1}~{b.max.z:F1} / 성벽 안쪽 z ≤ {north:F1}, x ≤ {east:F1}).");
                isOk = false;
            }
        }

        foreach (var p in stagePlatforms) Verify(p.name, p.bounds);
        foreach (var g in stageGoals)
        {
            // 골 발판 전체(문/기둥/깃발 포함)
            Transform top = g.transform.parent != null ? g.transform.parent : g.transform;
            Bounds all = new Bounds(top.position, Vector3.zero);
            foreach (var c in top.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) all.Encapsulate(c.bounds);
            foreach (var r in top.GetComponentsInChildren<MeshRenderer>(true)) if (r.bounds.size.sqrMagnitude > 0.0001f) all.Encapsulate(r.bounds);
            Verify(top.name + "(문/기둥 포함)", all);
        }

        if (isOk) report.AppendLine("  [통과] 모든 발판과 골이 성벽 안쪽에 있습니다.");
        return isOk;
    }

    private static bool IsOnPlatformTop(Vector3 p, Bounds b, float yTolerance)
    {
        return Mathf.Abs(p.y - b.max.y) <= yTolerance && p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z;
    }

    private static bool CheckHazards(StringBuilder report, HStageObject[] stageHazards)
    {
        bool isOk = true;
        int spikeFloors = 0, ice = 0, fire = 0, mobs = 0, strips = 0, sawblades = 0, spores = 0, snaps = 0, winds = 0;

        foreach (var h in stageHazards)
        {
            if (h is HDungeonSawbladeTrap)
            {
                sawblades++;
                continue;
            }
            if (h.solidMaterial == null || h.beamMaterial == null)
            {
                report.AppendLine($"  [실패] 함정/몹 '{h.name}'에 머티리얼이 연결되지 않았습니다.");
                isOk = false;
            }

            if (h is HSpikeHazard spike)
            {
                if (spike.hasBaseSlab && spike.size.x >= 30f && spike.size.y >= 30f) spikeFloors++; else strips++;
            }
            else if (h is HIcePlatform) ice++;
            else if (h is HFirePlatform f)
            {
                fire++;
                if (f.warningSeconds < 0.5f)
                {
                    report.AppendLine($"  [실패] 불 발판 '{h.name}'의 예고 시간이 너무 짧습니다({f.warningSeconds:F1}s < 0.5s) — 예고 없는 즉사는 불공정.");
                    isOk = false;
                }
            }
            else if (h is HForestSporeVent sv)
            {
                spores++;
                if (sv.warningSeconds < 0.5f)
                {
                    report.AppendLine($"  [실패] 독포자 간헐천 '{h.name}'의 예고 시간이 너무 짧습니다({sv.warningSeconds:F2}s < 0.5s).");
                    isOk = false;
                }
            }
            else if (h is HForestSnapTrap st)
            {
                snaps++;
                if (st.warningSeconds < 0.5f)
                {
                    report.AppendLine($"  [실패] 식충식물 덫 '{h.name}'의 예고 시간이 너무 짧습니다({st.warningSeconds:F2}s < 0.5s).");
                    isOk = false;
                }
            }
            else if (h is HForestWindGust wg)
            {
                winds++;
                if (wg.warningSeconds < 0.5f)
                {
                    report.AppendLine($"  [실패] 돌풍 토템 '{h.name}'의 예고 시간이 너무 짧습니다({wg.warningSeconds:F2}s < 0.5s).");
                    isOk = false;
                }
            }
            else if (h is HPatrolMob) mobs++;
        }

        if (spikeFloors != 1)
        {
            report.AppendLine($"  [실패] 스테이지 바닥 가시(낙하 구간)가 정확히 1개여야 합니다 (실제 {spikeFloors}개).");
            isOk = false;
        }
        else
        {
            report.AppendLine($"  [통과] 함정/몹 — 바닥 가시 1 / 가시 발판 {strips} / 빙판 {ice} / 불 발판 {fire} / 톱날 {sawblades} / 독포자 {spores} / 식충식물 {snaps} / 돌풍 {winds} / 몹 {mobs}");
        }
        return isOk;
    }

    private static bool CheckNear(StringBuilder report, HStageMarker marker, Vector3 target, string message)
    {
        float flat = Vector2.Distance(new Vector2(marker.transform.position.x, marker.transform.position.z), new Vector2(target.x, target.z));
        if (flat <= 3.5f) return true;
        report.AppendLine($"  [실패] {message} (표식 '{marker.name}', 수평 {flat:F1}m)");
        return false;
    }

    /// <summary>
    /// 체크포인트 리스폰 지점이 순찰 몹의 왕복 경로(월드 X축, 원점 ± patrolRange)와 겹치면 부활 즉시 사망합니다.
    /// 몹 접촉 반경 + 플레이어 반경(0.5) + 여유(0.2)보다 가까운 경우 실패로 처리합니다.
    /// </summary>
    private static bool CheckCheckpointMobClearance(StringBuilder report, HStageMarker[] markers, HStageObject[] stageHazards)
    {
        const float PlayerRadius = 0.5f;
        const float Margin = 0.2f;
        var mobs = new List<HPatrolMob>();
        foreach (var h in stageHazards)
        {
            if (h is HPatrolMob mob) mobs.Add(mob);
        }
        bool isOk = true;
        int checkedCount = 0;

        foreach (var m in markers)
        {
            if (m.markerType != E_StageMarkerType.Checkpoint) continue;
            checkedCount++;
            Vector3 cp = m.transform.position;

            foreach (var mob in mobs)
            {
                Vector3 o = mob.transform.position;
                if (Mathf.Abs(o.y - cp.y) > 1.5f) continue; // 다른 층/발판 높이

                Vector3 s = mob.transform.lossyScale;
                float reach = mob.contactRadius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                float range = Mathf.Max(0.5f, mob.patrolRange);
                float dx = Mathf.Max(0f, Mathf.Abs(cp.x - o.x) - range);
                float dz = cp.z - o.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                float need = reach + PlayerRadius + Margin;
                if (dist < need)
                {
                    report.AppendLine($"  [실패] 체크포인트 '{m.name}'가 몹 '{mob.name}' 순찰 경로와 너무 가깝습니다 (거리 {dist:F2}m < 필요 {need:F2}m) — 리스폰 즉시 사망합니다.");
                    isOk = false;
                }
            }
        }

        if (isOk) report.AppendLine($"  [통과] 체크포인트-몹 간격 — 체크포인트 {checkedCount}개 모두 순찰 경로와 겹치지 않음");
        return isOk;
    }

    /// <summary>발판 간 물리 겹침 여부와 각 발판의 다음 코스 타겟(ResolveNextCourseSteppingStone)이 유효한 발판/기둥/골인지 검사합니다.</summary>
    private static bool CheckCourseTargetsAndOverlaps(StringBuilder report, List<PlatformInfo> stagePlatforms, PlatformInfo goalPlat)
    {
        bool isOk = true;

        for (int a = 0; a < stagePlatforms.Count; a++)
        {
            PlatformInfo pa = stagePlatforms[a];
            if (pa.pillar != null) continue;
            Bounds ba = pa.bounds;
            for (int b = a + 1; b < stagePlatforms.Count; b++)
            {
                PlatformInfo pb = stagePlatforms[b];
                if (pb.pillar != null) continue;
                Bounds bb = pb.bounds;
                float ox = Mathf.Min(ba.max.x, bb.max.x) - Mathf.Max(ba.min.x, bb.min.x);
                float oy = Mathf.Min(ba.max.y, bb.max.y) - Mathf.Max(ba.min.y, bb.min.y);
                float oz = Mathf.Min(ba.max.z, bb.max.z) - Mathf.Max(ba.min.z, bb.min.z);
                if (ox > 0.08f && oy > 0.08f && oz > 0.08f)
                {
                    report.AppendLine($"  [실패] 발판 '{pa.name}'과 '{pb.name}'이(가) 물리적으로 겹쳐 있습니다 ({ox:F2}x{oy:F2}x{oz:F2}m).");
                    isOk = false;
                }
            }
        }

        foreach (var p in stagePlatforms)
        {
            if (p.puzzle == null || p == goalPlat) continue;
            Transform nextTr = p.puzzle.ResolveNextCourseSteppingStone();
            if (nextTr == null)
            {
                report.AppendLine($"  [실패] '{p.name}' 다음 코스 타겟(ResolveNextCourseSteppingStone)이 null입니다.");
                isOk = false;
                continue;
            }
            bool isPlatformTarget = nextTr.GetComponent<PuzzleInteractableObject>() != null
                || nextTr.GetComponent<HPillar>() != null
                || nextTr.GetComponent<HFirePlatform>() != null
                || nextTr.GetComponent<HIcePlatform>() != null
                || nextTr.GetComponentInChildren<HJumpMapGoal>() != null;
            if (!isPlatformTarget && nextTr.GetComponent<HStageObject>() != null)
            {
                report.AppendLine($"  [실패] '{p.name}' 다음 타겟이 비발판 함정/오브젝트('{nextTr.name}')로 잘못 잡혔습니다.");
                isOk = false;
            }
        }

        return isOk;
    }

    private static bool CheckCheckpointRespawn(StringBuilder report, HStageMarker[] markers)
    {
        HStageMarker checkpoint = null;
        foreach (var m in markers)
        {
            if (m.markerType == E_StageMarkerType.Checkpoint) { checkpoint = m; break; }
        }
        if (checkpoint == null)
        {
            report.AppendLine("[실패] 체크포인트 표식이 하나도 없어 리스폰 동작을 검증할 수 없습니다.");
            return false;
        }

        var go = new GameObject("__ValidatorPlayer");
        var player = go.AddComponent<HPlatformerPlayer>();
        player.spawnPosition = new Vector3(0f, 1f, 0f);

        bool isOk = true;

        player.Respawn();
        float toSpawn = Vector2.Distance(new Vector2(go.transform.position.x, go.transform.position.z), Vector2.zero);
        if (toSpawn > 0.5f) { report.AppendLine($"[실패] 체크포인트 미등록 상태의 리스폰이 스폰 지점이 아닙니다 (오차 {toSpawn:F1}m)."); isOk = false; }

        Vector3 cpPos = checkpoint.transform.position + Vector3.up * 0.1f;
        player.SetStageCheckpoint(cpPos);
        player.Respawn();
        float toCheckpoint = Vector2.Distance(new Vector2(go.transform.position.x, go.transform.position.z), new Vector2(cpPos.x, cpPos.z));
        if (toCheckpoint > 0.5f) { report.AppendLine($"[실패] 체크포인트 등록 후 리스폰이 체크포인트가 아닙니다 (오차 {toCheckpoint:F1}m)."); isOk = false; }
        if (go.transform.position.y < cpPos.y) { report.AppendLine("[실패] 체크포인트 리스폰 높이가 발판 아래입니다."); isOk = false; }

        player.ResetToInitialSpawn();
        player.Respawn();
        toSpawn = Vector2.Distance(new Vector2(go.transform.position.x, go.transform.position.z), Vector2.zero);
        if (toSpawn > 0.5f) { report.AppendLine($"[실패] 스테이지 재시작(ResetToInitialSpawn) 후에도 체크포인트가 남아있습니다 (오차 {toSpawn:F1}m)."); isOk = false; }

        Object.DestroyImmediate(go);
        if (isOk) report.AppendLine("[통과] 체크포인트 리스폰 — 미등록 시 스폰 / 등록 후 체크포인트 / 재시작 후 초기화");
        return isOk;
    }
}
#endif
