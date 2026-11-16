#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 2~5층 코스 재구성기 (데이터 기반).
/// Assets/Editor/JumpMapStageLayouts.json 의 경로 순서대로 [Stage_N_Platforms] 아래 코스를 다시 만듭니다.
/// - 자식 순서 = 코스 순서 (카드의 "다음 발판" 탐색 ResolveNextCourseSteppingStone 이 형제 순서를 사용)
/// - 시작/골 발판, 바닥 가시(S{n}_SpikeFloor), 장식(Stage_N_Decorations), 시작/골 표식은 유지
/// - 허브(아레나)에만 순찰 몹 3마리(X축 왕복), 체크포인트는 몹이 없는 휴식 발판에 배치
/// 메뉴: Tools/TraitFall/Rebuild Stages 2-5  (1층은 건드리지 않습니다)
/// </summary>
public static class JumpMapStageBuilder
{
    private const string ScenePath = "Assets/Scenes/4_GameScene.unity";
    private const string LayoutPath = "Assets/Editor/JumpMapStageLayouts.json";
    private const string PlatformPrefabDir = "Assets/0_Common/1_LocalBundles/Prefabs/PuzzlePlatforms/";
    private const string HazardPrefabDir = "Assets/0_Common/1_LocalBundles/Prefabs/Hazards/";
    private const string SawbladePrefabPath = "Assets/Gridness Studios/Elementary Dungeon Pack Lite/Prefabs/Sawblade.prefab";
    private const string BrickPlatformMaterialPath = "Assets/Resources/Materials/M_DungeonBrickPlatform.mat";
    private const string FireAdditiveMaterialPath = "Assets/Resources/Materials/M_TrapFireAdditive.mat";
    private const float MobScale = 1.0f;

#pragma warning disable 0649 // JsonUtility 가 채우는 데이터 필드
    [System.Serializable]
    private class LayoutItem
    {
        public string kind;
        public string name;
        public float[] center;
        public float[] size;
        public float[] move;
        public float speed;
        public int mobs;
        public float mobLane;
        public float mobRange;
        public bool checkpoint;
        public string gateCard;
        public float height;
        public float width;
        public string dir;
        public float[] patrolAxis;
        public float patrolDistance;
        public float spinSpeed;
    }

    [System.Serializable]
    private class LayoutStage
    {
        public int stageNumber;
        public float parTime;
        public List<LayoutItem> items = new List<LayoutItem>();
        public List<LayoutItem> extras = new List<LayoutItem>();
    }

    [System.Serializable]
    private class LayoutFile
    {
        public List<LayoutStage> stages = new List<LayoutStage>();
    }
#pragma warning restore 0649

    [MenuItem("Tools/TraitFall/Rebuild Stages 2-5")]
    public static void RebuildFromMenu()
    {
        if (!EditorUtility.DisplayDialog("2~5층 코스 재구성",
            "4_GameScene 의 [Stage_2~5_Platforms] 코스를 JumpMapStageLayouts.json 기준으로 다시 만들고 저장합니다.\n(1층, 시작/골 발판, 장식은 유지)\n계속할까요?", "재구성", "취소"))
            return;
        Debug.Log(Rebuild());
    }

    /// <summary>레이아웃 JSON으로 2~5층을 재구성하고 4_GameScene만 저장합니다. 결과 리포트를 반환합니다.</summary>
    public static string Rebuild()
    {
        var report = new StringBuilder();
        if (!File.Exists(LayoutPath))
            return "[JumpMapStageBuilder] 레이아웃 파일이 없습니다: " + LayoutPath;

        var layout = JsonUtility.FromJson<LayoutFile>(File.ReadAllText(LayoutPath));
        if (layout == null || layout.stages == null || layout.stages.Count == 0)
            return "[JumpMapStageBuilder] 레이아웃이 비어 있습니다.";

        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = false;
        if (!scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            openedHere = true;
        }

        try
        {
            foreach (var stage in layout.stages)
            {
                if (stage.stageNumber <= 1) continue; // 1층은 절대 수정하지 않음
                report.AppendLine(BuildStage(scene, stage));
            }

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            report.Insert(0, saved ? "[JumpMapStageBuilder] 2~5층 재구성 완료 및 4_GameScene 저장\n" : "[JumpMapStageBuilder] 재구성했지만 저장에 실패했습니다.\n");
        }
        finally
        {
            if (openedHere && SceneManager.sceneCount > 1)
                EditorSceneManager.CloseScene(scene, true);
        }
        return report.ToString();
    }

    private static string BuildStage(Scene scene, LayoutStage stage)
    {
        int n = stage.stageNumber;
        Transform root = FindRoot(scene, $"[Stage_{n}_Platforms]");
        if (root == null) return $"  [실패] [Stage_{n}_Platforms] 를 찾지 못했습니다.";

        Transform start = root.Find($"Stage_{n}_Plat_Start");
        Transform goal = root.Find($"Stage_{n}_Plat_Goal");
        Transform deco = root.Find($"Stage_{n}_Decorations");
        Transform spikeFloor = root.Find($"S{n}_SpikeFloor");
        Transform startMarker = root.Find($"Marker_Stage{n}_Start");
        Transform goalMarker = root.Find($"Marker_Stage{n}_Goal");
        if (start == null || goal == null) return $"  [실패] {n}층 시작/골 발판이 없습니다.";

        var keep = new HashSet<Transform> { start, goal, deco, spikeFloor, startMarker, goalMarker };

        // 1) 기존 코스(발판·허브·몹·체크포인트·사다리 등) 제거
        var toDelete = new List<GameObject>();
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (!keep.Contains(child)) toDelete.Add(child.gameObject);
        }
        foreach (var go in toDelete) Object.DestroyImmediate(go);

        // 2) 형제 순서: 장식(0) → 시작 → [코스 순서대로] → 골 → 표식/가시/몹/사다리
        int order = 0;
        if (deco != null) deco.SetSiblingIndex(order++);
        start.SetSiblingIndex(order++);

        int platformCount = 0, mobCount = 0, checkpointCount = 0;
        var afterGoal = new List<Transform>();
        foreach (var item in stage.items)
        {
            GameObject go = CreatePlatform(scene, root, item);
            if (go == null) continue;
            go.transform.SetSiblingIndex(order++);
            platformCount++;

            if (item.kind == "pillar") continue;
            float top = item.center[1] + item.size[1] * 0.5f;
            Vector3 c = ToVector(item.center);

            if (item.checkpoint)
            {
                var marker = Instantiate(scene, root, PlatformPrefabDir + "PF_StageMarker_Checkpoint.prefab");
                marker.name = checkpointCount == 0 ? $"Marker_Stage{n}_Checkpoint" : $"Marker_Stage{n}_Checkpoint_{checkpointCount + 1}";
                marker.transform.position = new Vector3(c.x, top, c.z);
                afterGoal.Add(marker.transform);
                checkpointCount++;
            }

            for (int m = 0; m < item.mobs; m++)
            {
                var mob = Instantiate(scene, root, HazardPrefabDir + "PF_Mob_Patrol.prefab");
                mob.name = item.mobs == 1 ? $"{item.name}_Mob_X" : $"{item.name}_Mob{m + 1}_X";
                float lane = item.mobs == 1 ? 0f : (m - (item.mobs - 1) * 0.5f) * item.mobLane;
                mob.transform.SetPositionAndRotation(new Vector3(c.x, top + 0.05f, c.z + lane), Quaternion.identity);
                mob.transform.localScale = Vector3.one * MobScale;
                var patrol = mob.GetComponent<HPatrolMob>();
                if (patrol != null)
                {
                    patrol.patrolRange = item.mobRange;
                    patrol.patrolSpeed = item.speed > 0f ? item.speed : 1.5f;
                    patrol.timeOffset = m * (2f * Mathf.PI * Mathf.Max(0.5f, item.mobRange) / patrol.patrolSpeed) / 3f;
                    patrol.contactRadius = 0.65f;
                    patrol.stompBounce = 13.0f;
                    EditorUtility.SetDirty(patrol);
                }
                afterGoal.Add(mob.transform);
                mobCount++;
            }
        }

        goal.SetSiblingIndex(order++);
        if (goalMarker != null) goalMarker.SetSiblingIndex(order++);
        if (startMarker != null) startMarker.SetSiblingIndex(order++);
        if (spikeFloor != null) spikeFloor.SetSiblingIndex(order++);

        foreach (var extra in stage.extras)
        {
            if (extra.kind == "ladder")
            {
                var ladder = Instantiate(scene, root, PlatformPrefabDir + "PF_Ladder.prefab");
                ladder.name = extra.name;
                ladder.transform.SetPositionAndRotation(ToVector(extra.center), Quaternion.Euler(0f, LadderYaw(extra.dir), 0f));
                var hl = ladder.GetComponent<HLadder>();
                if (hl != null) { hl.height = extra.height; EditorUtility.SetDirty(hl); }
                afterGoal.Add(ladder.transform);
            }
            else if (extra.kind == "spikeStrip")
            {
                var spike = Instantiate(scene, root, HazardPrefabDir + "PF_Hazard_SpikeStrip.prefab");
                spike.name = extra.name;
                spike.transform.SetPositionAndRotation(ToVector(extra.center), Quaternion.identity);
                var hazard = spike.GetComponent<HSpikeHazard>();
                if (hazard != null)
                {
                    hazard.size = new Vector2(extra.width > 0f ? extra.width : 3.6f, extra.height > 0f ? extra.height : 1.2f);
                    hazard.BuildSpikes();
                    EditorUtility.SetDirty(hazard);
                }
                afterGoal.Add(spike.transform);
            }
            else if (extra.kind == "sawblade")
            {
                var saw = Instantiate(scene, root, SawbladePrefabPath);
                if (saw != null)
                {
                    saw.name = extra.name;
                    Vector3 axis = (extra.patrolAxis != null && extra.patrolAxis.Length == 3)
                        ? ToVector(extra.patrolAxis)
                        : Vector3.right;
                    axis.y = 0f;
                    if (axis.sqrMagnitude < 0.0001f) axis = Vector3.right;
                    axis.Normalize();
                    float yawDeg = Mathf.Atan2(-axis.z, axis.x) * Mathf.Rad2Deg;
                    saw.transform.SetPositionAndRotation(ToVector(extra.center), Quaternion.Euler(0f, yawDeg, 0f));
                    if (extra.size != null && extra.size.Length == 3)
                    {
                        saw.transform.localScale = ToVector(extra.size);
                    }

                    foreach (var mc in saw.GetComponentsInChildren<MeshCollider>(true))
                    {
                        Object.DestroyImmediate(mc);
                    }

                    var triggerCol = saw.GetComponent<SphereCollider>();
                    if (triggerCol == null) triggerCol = saw.AddComponent<SphereCollider>();
                    triggerCol.isTrigger = true;
                    triggerCol.radius = 0.48f;

                    var trap = saw.GetComponent<HDungeonSawbladeTrap>();
                    if (trap == null) trap = saw.AddComponent<HDungeonSawbladeTrap>();
                    trap.spinSpeed = extra.spinSpeed > 0f ? extra.spinSpeed : 480f;
                    trap.spinAxis = new Vector3(0f, 0f, 1f);
                    trap.patrolAxis = axis;
                    trap.patrolDistance = extra.patrolDistance;
                    trap.enablePatrol = extra.patrolDistance > 0.05f;
                    trap.patrolSpeed = extra.speed > 0f ? extra.speed : 2.0f;
                    trap.solidMaterial = AssetDatabase.LoadAssetAtPath<Material>(BrickPlatformMaterialPath);
                    trap.beamMaterial = AssetDatabase.LoadAssetAtPath<Material>(FireAdditiveMaterialPath);
                    EditorUtility.SetDirty(trap);

                    afterGoal.Add(saw.transform);
                }
            }
        }
        foreach (var t in afterGoal) t.SetSiblingIndex(order++);

        return $"  {n}층: 발판 {platformCount}개, 몹 {mobCount}마리, 체크포인트 {checkpointCount}개, 부가요소(사다리/가시) {stage.extras.Count}개, 권장 기준 시간 {stage.parTime}초";
    }

    private static GameObject CreatePlatform(Scene scene, Transform root, LayoutItem item)
    {
        string prefab;
        switch (item.kind)
        {
            case "basic": prefab = PlatformPrefabDir + "PF_Platform_Basic.prefab"; break;
            case "rest": prefab = PlatformPrefabDir + "PF_Platform_Basic.prefab"; break;
            case "stone": prefab = PlatformPrefabDir + "PF_Platform_StepStone.prefab"; break;
            case "round": prefab = PlatformPrefabDir + "PF_Platform_RoundStone.prefab"; break;
            case "island": prefab = PlatformPrefabDir + "PF_Platform_FloatingIsland.prefab"; break;
            case "plaza": prefab = PlatformPrefabDir + "PF_Platform_WidePlaza.prefab"; break;
            case "beam": prefab = PlatformPrefabDir + "PF_Platform_NarrowBeam.prefab"; break;
            case "moving": prefab = PlatformPrefabDir + "PF_MovingBlock.prefab"; break;
            case "sinking": prefab = PlatformPrefabDir + "PF_SinkingBlock.prefab"; break;
            case "pillar": prefab = PlatformPrefabDir + "PF_Pillar.prefab"; break;
            case "fire": prefab = HazardPrefabDir + "PF_Hazard_FirePlatform.prefab"; break;
            case "ice": prefab = HazardPrefabDir + "PF_Hazard_IcePlatform.prefab"; break;
            default:
                Debug.LogWarning($"[JumpMapStageBuilder] 알 수 없는 발판 종류 '{item.kind}' ({item.name})");
                return null;
        }

        var go = Instantiate(scene, root, prefab);
        if (go == null) return null;
        go.name = item.name;
        go.transform.SetPositionAndRotation(ToVector(item.center), Quaternion.identity);

        if (item.kind == "pillar")
        {
            var pillar = go.GetComponent<HPillar>();
            if (pillar != null)
            {
                pillar.width = item.width > 0f ? item.width : 3f;
                pillar.height = item.height > 0f ? item.height : 26f;
                EditorUtility.SetDirty(pillar);
            }
            return go;
        }

        // 불/빙판 발판은 프리팹 기본 크기(4 x 0.8 x 2.8)를 그대로 사용
        if (item.kind != "fire" && item.kind != "ice" && item.size != null && item.size.Length == 3)
            go.transform.localScale = ToVector(item.size);

        if (item.kind != "fire" && item.kind != "ice")
        {
            var brickMat = AssetDatabase.LoadAssetAtPath<Material>(BrickPlatformMaterialPath);
            var mr = go.GetComponent<MeshRenderer>();
            if (brickMat != null && mr != null)
            {
                mr.sharedMaterial = brickMat;
                EditorUtility.SetDirty(mr);
            }
        }

        if (item.kind == "moving")
        {
            var mover = go.GetComponent<HMovingBlock>();
            if (mover != null)
            {
                if (item.move != null && item.move.Length == 3) mover.moveOffset = ToVector(item.move);
                if (item.speed > 0f) mover.moveSpeed = item.speed;
                EditorUtility.SetDirty(mover);
            }
        }
        return go;
    }

    private static GameObject Instantiate(Scene scene, Transform root, string prefabPath)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogError("[JumpMapStageBuilder] 프리팹을 찾지 못했습니다: " + prefabPath);
            return null;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.transform.SetParent(root, true);
        return go;
    }

    /// <summary>사다리의 forward(=Normal)는 아래 발판 쪽을 향해야 합니다 (검증기: 발판 = 사다리 + Normal*0.8).</summary>
    private static float LadderYaw(string dir)
    {
        switch (dir)
        {
            case "+z": return 180f;
            case "-z": return 0f;
            case "+x": return -90f;
            case "-x": return 90f;
            default: return 0f;
        }
    }

    private static Transform FindRoot(Scene scene, string name)
    {
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == name) return go.transform;
        return null;
    }

    private static Vector3 ToVector(float[] v) => new Vector3(v[0], v[1], v[2]);
}
#endif
