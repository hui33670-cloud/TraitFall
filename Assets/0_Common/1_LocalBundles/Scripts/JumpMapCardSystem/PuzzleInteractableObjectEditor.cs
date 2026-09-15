#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// PuzzleInteractableObject 발판 전용 커스텀 인스펙터.
/// 인스펙터에서 발판의 크기(Scale)와 위치를 원클릭으로 쉽게 조절하고,
/// 씬 뷰에서 이동 경로(moveOffset), 부유 높이(floatHeight), 추진 방향(conveyorDirection)을 시각 기즈모로 확인합니다.
/// </summary>
[CustomEditor(typeof(PuzzleInteractableObject))]
public class PuzzleInteractableObjectEditor : Editor
{
    public override void OnInspectorGUI()
    {
        PuzzleInteractableObject platform = (PuzzleInteractableObject)target;

        EditorGUILayout.Space(4);
        DrawSizeQuickControlSection(platform);

        EditorGUILayout.Space(6);
        DrawQuickExtrudeSection(platform);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("기본 속성 및 설정", EditorStyles.boldLabel);

        // 기본 인스펙터 항목 표시
        DrawDefaultInspector();
    }

    private void DrawSizeQuickControlSection(PuzzleInteractableObject platform)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.LabelField("📐 발판 크기(Scale) 빠른 조절", EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();
        Vector3 currentScale = platform.transform.localScale;

        float sx = EditorGUILayout.Slider("가로 너비 (X)", currentScale.x, 0.5f, 15.0f);
        float sy = EditorGUILayout.Slider("높이/두께 (Y)", currentScale.y, 0.2f, 10.0f);
        float sz = EditorGUILayout.Slider("세로 길이 (Z)", currentScale.z, 0.5f, 15.0f);

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(platform.transform, "Resize Platform");
            platform.transform.localScale = new Vector3(sx, sy, sz);
        }

        EditorGUILayout.Space(2);
        EditorGUILayout.LabelField("크기 프리셋 원클릭 적용:", EditorStyles.miniBoldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("징검다리 (2x0.6x2)")) SetScale(platform, new Vector3(2.0f, 0.6f, 2.0f));
        if (GUILayout.Button("표준 발판 (4x0.8x2.8)")) SetScale(platform, new Vector3(4.0f, 0.8f, 2.8f));
        if (GUILayout.Button("외나무다리 (1.5x0.6x6.5)")) SetScale(platform, new Vector3(1.5f, 0.6f, 6.5f));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("착지 광장 (6x1x6)")) SetScale(platform, new Vector3(6.0f, 1.0f, 6.0f));
        if (GUILayout.Button("석탑 기둥 (3.2x5.5x3.2)")) SetScale(platform, new Vector3(3.2f, 5.5f, 3.2f));
        if (GUILayout.Button("납작 디딤판 (3x0.3x3)")) SetScale(platform, new Vector3(3.0f, 0.3f, 3.0f));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private void DrawQuickExtrudeSection(PuzzleInteractableObject platform)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.LabelField("⏩ 다음 발판 연속 복제 (Quick Extrude)", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("+X 전방 복제 (+4.5m)"))
        {
            DuplicatePlatform(platform, new Vector3(platform.transform.localScale.x + 1.5f, 0.5f, 0f));
        }
        if (GUILayout.Button("+Z 전방 복제 (+4.5m)"))
        {
            DuplicatePlatform(platform, new Vector3(0f, 0.5f, platform.transform.localScale.z + 1.5f));
        }
        if (GUILayout.Button("+Y 계단 복제 (+1.2m)"))
        {
            DuplicatePlatform(platform, new Vector3(platform.transform.localScale.x + 1.0f, 1.2f, 0f));
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private void SetScale(PuzzleInteractableObject platform, Vector3 newScale)
    {
        Undo.RecordObject(platform.transform, "Set Platform Scale Preset");
        platform.transform.localScale = newScale;
    }

    private void DuplicatePlatform(PuzzleInteractableObject source, Vector3 offset)
    {
        GameObject clone = Instantiate(source.gameObject, source.transform.parent);
        clone.name = source.gameObject.name + "_Next";
        clone.transform.position = source.transform.position + offset;
        clone.transform.localScale = source.transform.localScale;
        clone.transform.rotation = source.transform.rotation;

        var puzzle = clone.GetComponent<PuzzleInteractableObject>();
        if (puzzle != null)
        {
            puzzle.startWithTrait = false;
        }

        Undo.RegisterCreatedObjectUndo(clone, "Duplicate Platform");
        Selection.activeGameObject = clone;
    }

    private void OnSceneGUI()
    {
        PuzzleInteractableObject platform = (PuzzleInteractableObject)target;
        if (platform == null) return;

        Vector3 pos = platform.transform.position;

        // 1. 이동 경로 (Move Offset) 시각화
        if (platform.moveOffset.sqrMagnitude > 0.1f)
        {
            Handles.color = new Color(0.2f, 0.7f, 1.0f, 0.9f);
            Handles.DrawDottedLine(pos, pos + platform.moveOffset, 4f);
            Handles.SphereHandleCap(0, pos + platform.moveOffset, Quaternion.identity, 0.35f, EventType.Repaint);
            Handles.Label(pos + platform.moveOffset + Vector3.up * 0.4f, "이동 목표", EditorStyles.boldLabel);
        }

        // 2. 부유 높이 (Float Height) 시각화
        if (platform.floatHeight > 0.5f)
        {
            Handles.color = new Color(0.8f, 0.3f, 1.0f, 0.8f);
            Vector3 topPos = pos + Vector3.up * platform.floatHeight;
            Handles.DrawDottedLine(pos, topPos, 3f);
            Handles.SphereHandleCap(0, topPos, Quaternion.identity, 0.35f, EventType.Repaint);
            Handles.Label(topPos + Vector3.up * 0.4f, $"부유: +{platform.floatHeight:F1}m", EditorStyles.boldLabel);
        }

        // 3. 컨베이어 추진 방향 시각화
        if (platform.conveyorDirection.sqrMagnitude > 0.1f)
        {
            Handles.color = new Color(0.1f, 1.0f, 0.8f, 0.9f);
            Vector3 arrowEnd = pos + platform.conveyorDirection.normalized * 2.5f;
            Handles.DrawLine(pos, arrowEnd);
            Handles.ConeHandleCap(0, arrowEnd, Quaternion.LookRotation(platform.conveyorDirection.normalized), 0.6f, EventType.Repaint);
        }
    }
}
#endif
