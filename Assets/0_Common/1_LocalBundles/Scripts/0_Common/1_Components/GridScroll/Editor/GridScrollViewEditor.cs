using UnityEditor;
using UnityEngine;

/// <summary>
/// GridScrollView의 커스텀 인스펙터. CircularScrollingList의 "Generate Boxes and Arrange" /
/// "Show the Boxes" 버튼과 같은 기능을 제공한다 — 셀 프리팹/열(행) 개수/크기를 바꿀 때마다
/// Play 하지 않고도 에디터에서 바로 배치를 미리 볼 수 있다.
/// </summary>
[CustomEditor(typeof(GridScrollView))]
public class GridScrollViewEditor : Editor
{
    bool _toGenerate;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        DrawPropertyField("_bank");
        DrawPropertyField("_cellPrefab");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Layout", EditorStyles.boldLabel);
        var directionProperty = DrawPropertyField("_direction");
        bool isVertical = directionProperty.enumValueIndex == (int)GridScrollView.Direction.Vertical;
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("_crossAxisCount"),
            new GUIContent(isVertical ? "Columns" : "Rows",
                "스크롤 방향과 수직인 축(교차축)에 고정으로 배치할 셀 개수."));
        DrawPropertyField("_cellSize");
        DrawPropertyField("_spacing");
        DrawPropertyField("_bufferCount");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Movement", EditorStyles.boldLabel);
        DrawPropertyField("_damping");
        DrawPropertyField("_wheelStepsPerNotch");

        EditorGUILayout.Space();
        _toGenerate = GUILayout.Button(
            new GUIContent(
                "Generate Cells and Arrange",
                "지정된 셀 프리팹/열(행) 개수/크기 설정대로 풀을 다시 만들고 배치를 미리 본다. "
                + "Bank의 실제 콘텐츠는 Play 중에만 채워지므로 배치(칸 개수/위치)만 미리 보인다."));

        DrawCellsFoldout();

        serializedObject.ApplyModifiedProperties();

        if (_toGenerate)
        {
            var gridScrollView = target as GridScrollView;
            if (gridScrollView != null)
                gridScrollView.GenerateAndArrangeCells();
        }
    }

    SerializedProperty DrawPropertyField(string path)
    {
        var property = serializedObject.FindProperty(path);
        EditorGUILayout.PropertyField(property);
        return property;
    }

    void DrawCellsFoldout()
    {
        const string showText = "Show the Cells";
        const string hideText = "Hide the Cells";

        var cellsProperty = serializedObject.FindProperty("_cells");
        bool toShow = cellsProperty.isExpanded;
        if (GUILayout.Button(toShow ? hideText : showText))
            cellsProperty.isExpanded = !toShow;

        if (cellsProperty.isExpanded)
            EditorGUILayout.PropertyField(cellsProperty, true);
    }
}
