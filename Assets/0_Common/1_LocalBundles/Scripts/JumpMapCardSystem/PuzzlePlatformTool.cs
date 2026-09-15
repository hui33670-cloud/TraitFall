#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 점프맵 퍼즐 발판(오브젝트)을 원하는 위치와 크기로 자유롭게 배치할 수 있는 에디터 전용 툴.
/// - 팔레트에서 8종의 블록 프리팹(기본 발판, 징검다리, 외나무다리, 광장, 석탑, 부유섬, 원형 디딤돌, 외줄 정밀 발판) 선택 배치
///   (이 중 최초 6종은 "6종 프리팹 일괄 생성" 버튼으로 재생성 가능 — 전부 Cube 기반이라 원형 디딤돌은 대상에서 제외)
/// - 가로(X), 높이/두께(Y), 세로(Z) 크기를 자유롭게 슬라이더 및 프리셋으로 조절
/// - 씬 뷰 마우스 클릭 배치(Shift + Click), 카메라 전방 스폰, 선택 발판 기준 연속 배치(Extrude) 지원
/// - Undo 완벽 지원 및 [CustomPuzzlePlatforms] 자동 그룹화
/// </summary>
public class PuzzlePlatformToolWindow : EditorWindow
{
    private const string PREFAB_DIR = "Assets/0_Common/1_LocalBundles/Prefabs/PuzzlePlatforms";
    private const string MATERIAL_PATH = "Assets/0_Common/1_LocalBundles/Materials/MT_JumpPlatform.mat";

    public enum PlatformPresetType
    {
        BasicPlatform,      // 표준 직사각형 발판 (4.0 x 0.8 x 2.8)
        StepStone,          // 정사각형 징검다리 (2.0 x 0.6 x 2.0)
        LongBridge,         // 좁고 긴 외나무다리 (1.5 x 0.6 x 6.5)
        WidePlaza,          // 넓은 착지 광장 (6.0 x 1.0 x 6.0)
        PillarTower,        // 높은 공중 석탑 기둥 (3.2 x 5.5 x 3.2)
        FloatingIsland,     // 공중 부유섬 디딤돌 (3.0 x 0.6 x 3.0)
        RoundStone,         // 원형 디딤돌 (2.6 x 0.5 x 2.6, Cylinder)
        NarrowBeam          // 외줄 정밀 발판 (0.9 x 0.5 x 7.0)
    }

    [Header("[선택된 프리셋]")]
    private PlatformPresetType _selectedPreset = PlatformPresetType.BasicPlatform;

    [Header("[블록 크기 커스터마이징]")]
    private Vector3 _customScale = new Vector3(4.0f, 0.8f, 2.8f);

    [Header("[배치 모드]")]
    private bool _clickToPlaceMode = false;
    private float _gridSnap = 0.5f;

    [Header("[연속 배치(Extrude) 간격]")]
    private Vector3 _extrudeOffset = new Vector3(4.5f, 0.5f, 0f);

    [Header("[새 발판 기본 특성 설정]")]
    private Vector3 _defaultMoveOffset = new Vector3(3.5f, 0f, 0f);
    private float _defaultFloatHeight = 4.0f;
    private float _defaultRotateSpeed = 40.0f;
    private float _defaultBounceForce = 15.0f;
    private Vector3 _defaultTeleportOffset = new Vector3(4.5f, 1.5f, 0f);
    private Vector3 _defaultConveyorDirection = new Vector3(1f, 0f, 0f);

    private Vector2 _scrollPos;
    private GameObject _previewInstance;

    [MenuItem("Tools/점프맵 발판 배치 툴 (JumpMap Platform Tool)")]
    public static void OpenWindow()
    {
        var win = GetWindow<PuzzlePlatformToolWindow>("발판 배치 툴");
        win.minSize = new Vector2(380, 560);
        win.Show();
    }

    private void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGUI;
        EnsurePrefabDirectory();
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        _clickToPlaceMode = false;
        DestroyPreview();
    }

    private void OnGUI()
    {
        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

        EditorGUILayout.Space(6);
        DrawHeaderBanner();

        EditorGUILayout.Space(8);
        DrawPrefabPaletteSection();

        EditorGUILayout.Space(8);
        DrawScaleCustomizerSection();

        EditorGUILayout.Space(8);
        DrawTraitDefaultsSection();

        EditorGUILayout.Space(8);
        DrawPlacementActionSection();

        EditorGUILayout.Space(8);
        DrawSelectedObjectHelperSection();

        EditorGUILayout.EndScrollView();
    }

    private void DrawHeaderBanner()
    {
        var boxStyle = new GUIStyle(EditorStyles.helpBox);
        boxStyle.padding = new RectOffset(12, 12, 8, 8);
        EditorGUILayout.BeginVertical(boxStyle);

        var titleStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 14,
            normal = { textColor = new Color(0.2f, 0.75f, 1.0f) }
        };
        EditorGUILayout.LabelField("🎮 점프맵 퍼즐 발판 배치 & 커스터마이징 툴", titleStyle);
        EditorGUILayout.LabelField("원하는 형태와 크기의 발판을 씬에 직관적으로 배치하고 특성을 설정합니다.", EditorStyles.miniLabel);

        EditorGUILayout.EndVertical();
    }

    private void DrawPrefabPaletteSection()
    {
        EditorGUILayout.LabelField("1. 발판 유형(프리셋) 선택", EditorStyles.boldLabel);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        var names = new[]
        {
            "표준 발판 (Basic)",
            "징검다리 (StepStone)",
            "외나무다리 (LongBridge)",
            "착지 광장 (WidePlaza)",
            "석탑 기둥 (PillarTower)",
            "공중 부유섬 (FloatingIsland)",
            "원형 디딤돌 (RoundStone)",
            "외줄 정밀 발판 (NarrowBeam)"
        };

        int selectedIndex = (int)_selectedPreset;
        int newIndex = GUILayout.SelectionGrid(selectedIndex, names, 2, GUILayout.Height(100));
        if (newIndex != selectedIndex)
        {
            _selectedPreset = (PlatformPresetType)newIndex;
            ApplyPresetDefaultScale(_selectedPreset);
        }

        EditorGUILayout.Space(4);
        if (GUILayout.Button("📦 6종 프리팹 에셋 일괄 생성 / 갱신", GUILayout.Height(26)))
        {
            GenerateAllPlatformPrefabs();
        }

        EditorGUILayout.EndVertical();
    }

    private void ApplyPresetDefaultScale(PlatformPresetType preset)
    {
        switch (preset)
        {
            case PlatformPresetType.BasicPlatform:
                _customScale = new Vector3(4.0f, 0.8f, 2.8f);
                _defaultMoveOffset = new Vector3(3.5f, 0f, 0f);
                _defaultFloatHeight = 4.0f;
                break;
            case PlatformPresetType.StepStone:
                _customScale = new Vector3(2.0f, 0.6f, 2.0f);
                _defaultMoveOffset = new Vector3(2.5f, 0f, 2.0f);
                _defaultFloatHeight = 3.5f;
                break;
            case PlatformPresetType.LongBridge:
                _customScale = new Vector3(1.5f, 0.6f, 6.5f);
                _defaultMoveOffset = new Vector3(0f, 0f, 4.0f);
                _defaultFloatHeight = 3.5f;
                break;
            case PlatformPresetType.WidePlaza:
                _customScale = new Vector3(6.0f, 1.0f, 6.0f);
                _defaultMoveOffset = new Vector3(4.0f, 0f, 0f);
                _defaultFloatHeight = 4.0f;
                break;
            case PlatformPresetType.PillarTower:
                _customScale = new Vector3(3.2f, 5.5f, 3.2f);
                _defaultMoveOffset = new Vector3(3.0f, 1.0f, 3.0f);
                _defaultFloatHeight = 5.5f;
                break;
            case PlatformPresetType.FloatingIsland:
                _customScale = new Vector3(3.0f, 0.6f, 3.0f);
                _defaultMoveOffset = new Vector3(-3.5f, 0.5f, 2.5f);
                _defaultFloatHeight = 4.5f;
                break;
            case PlatformPresetType.RoundStone:
                _customScale = new Vector3(2.6f, 0.5f, 2.6f);
                _defaultMoveOffset = new Vector3(2.6f, 0f, 0f);
                _defaultFloatHeight = 3.5f;
                break;
            case PlatformPresetType.NarrowBeam:
                _customScale = new Vector3(0.9f, 0.5f, 7.0f);
                _defaultMoveOffset = new Vector3(0f, 0f, 4.0f);
                _defaultFloatHeight = 4.0f;
                break;
        }
    }

    private void DrawScaleCustomizerSection()
    {
        EditorGUILayout.LabelField("2. 블록 크기(Scale) 자유 조절", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        _customScale.x = EditorGUILayout.Slider("가로 너비 (Scale X)", _customScale.x, 0.5f, 15.0f);
        _customScale.y = EditorGUILayout.Slider("높이 / 두께 (Scale Y)", _customScale.y, 0.2f, 10.0f);
        _customScale.z = EditorGUILayout.Slider("세로 길이 (Scale Z)", _customScale.z, 0.5f, 15.0f);

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("원클릭 크기 프리셋:", EditorStyles.miniBoldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("작은 징검다리\n(1.8 x 0.5 x 1.8)", GUILayout.Height(36))) _customScale = new Vector3(1.8f, 0.5f, 1.8f);
        if (GUILayout.Button("표준 발판\n(4.0 x 0.8 x 2.8)", GUILayout.Height(36))) _customScale = new Vector3(4.0f, 0.8f, 2.8f);
        if (GUILayout.Button("긴 다리\n(1.5 x 0.6 x 7.0)", GUILayout.Height(36))) _customScale = new Vector3(1.5f, 0.6f, 7.0f);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("넓은 광장\n(6.5 x 1.0 x 6.5)", GUILayout.Height(36))) _customScale = new Vector3(6.5f, 1.0f, 6.5f);
        if (GUILayout.Button("높은 석탑 기둥\n(3.2 x 6.0 x 3.2)", GUILayout.Height(36))) _customScale = new Vector3(3.2f, 6.0f, 3.2f);
        if (GUILayout.Button("납작 디딤판\n(2.5 x 0.3 x 2.5)", GUILayout.Height(36))) _customScale = new Vector3(2.5f, 0.3f, 2.5f);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private void DrawTraitDefaultsSection()
    {
        EditorGUILayout.LabelField("3. 발판 기본 특성(Trait) 설정 (선택)", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        _defaultMoveOffset = EditorGUILayout.Vector3Field("이동 경로 (Move Offset)", _defaultMoveOffset);
        _defaultFloatHeight = EditorGUILayout.FloatField("부유 높이 (Float Height)", _defaultFloatHeight);
        _defaultBounceForce = EditorGUILayout.FloatField("점프 반발력 (Bounce Force)", _defaultBounceForce);
        _defaultRotateSpeed = EditorGUILayout.FloatField("회전 속도 (Rotate Speed)", _defaultRotateSpeed);
        _defaultTeleportOffset = EditorGUILayout.Vector3Field("워프 위치 (Teleport Offset)", _defaultTeleportOffset);

        EditorGUILayout.EndVertical();
    }

    private void DrawPlacementActionSection()
    {
        EditorGUILayout.LabelField("4. 발판 배치 액션", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        // 씬 뷰 클릭 배치 모드 토글
        GUI.backgroundColor = _clickToPlaceMode ? new Color(0.4f, 1.0f, 0.4f) : Color.white;
        string clickBtnText = _clickToPlaceMode
            ? "🟢 [클릭 배치 모드 활성화 중] SceneView에서 Shift + 클릭하여 배치 (ESC로 종료)"
            : "🎯 씬 뷰 마우스 클릭 배치 모드 켜기 (Click to Place)";

        if (GUILayout.Button(clickBtnText, GUILayout.Height(38)))
        {
            _clickToPlaceMode = !_clickToPlaceMode;
            SceneView.RepaintAll();
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        _gridSnap = EditorGUILayout.FloatField("그리드 스냅(m)", _gridSnap);
        if (_gridSnap < 0.1f) _gridSnap = 0.1f;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);
        if (GUILayout.Button("📷 현재 씬 뷰 카메라 앞에 스폰", GUILayout.Height(30)))
        {
            SpawnInFrontOfSceneCamera();
        }

        EditorGUILayout.Space(4);
        _extrudeOffset = EditorGUILayout.Vector3Field("연속 배치 오프셋 (Extrude)", _extrudeOffset);
        if (GUILayout.Button("⏩ 선택한 발판 기준으로 다음 발판 연속 스폰", GUILayout.Height(30)))
        {
            ExtrudeFromSelectedPlatform();
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawSelectedObjectHelperSection()
    {
        var selected = Selection.activeGameObject;
        var puzzle = selected != null ? selected.GetComponent<PuzzleInteractableObject>() : null;

        if (puzzle != null)
        {
            EditorGUILayout.LabelField("5. 현재 선택된 발판 실시간 편집", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.LabelField($"선택된 오브젝트: {selected.name}", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            Vector3 currentScale = selected.transform.localScale;
            currentScale = EditorGUILayout.Vector3Field("크기 (Scale)", currentScale);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(selected.transform, "Change Platform Scale");
                selected.transform.localScale = currentScale;
            }

            EditorGUI.BeginChangeCheck();
            Vector3 currentPos = selected.transform.position;
            currentPos = EditorGUILayout.Vector3Field("위치 (Position)", currentPos);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(selected.transform, "Change Platform Position");
                selected.transform.position = currentPos;
            }

            if (GUILayout.Button("🎨 현재 툴의 Scale 수치를 이 발판에 적용", GUILayout.Height(24)))
            {
                Undo.RecordObject(selected.transform, "Apply Tool Scale");
                selected.transform.localScale = _customScale;
            }

            EditorGUILayout.EndVertical();
        }
    }

    private void OnSceneGUI(SceneView sceneView)
    {
        if (!_clickToPlaceMode) return;

        Event e = Event.current;

        // ESC 누르면 배치 모드 종료
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
        {
            _clickToPlaceMode = false;
            e.Use();
            Repaint();
            sceneView.Repaint();
            return;
        }

        // 마우스 레이캐스트로 배치 지점 계산
        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        Vector3 targetPoint;

        if (Physics.Raycast(ray, out RaycastHit hit, 500f))
        {
            targetPoint = hit.point;
        }
        else
        {
            // 허공일 경우 Y=0 평면 또는 이전 높이 평면과 교차
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            if (groundPlane.Raycast(ray, out float enter))
            {
                targetPoint = ray.GetPoint(enter);
            }
            else
            {
                targetPoint = ray.GetPoint(20f);
            }
        }

        // 그리드 스냅
        if (_gridSnap > 0.05f)
        {
            targetPoint.x = Mathf.Round(targetPoint.x / _gridSnap) * _gridSnap;
            targetPoint.z = Mathf.Round(targetPoint.z / _gridSnap) * _gridSnap;
        }

        // 발판 윗면/바닥 정렬
        Vector3 previewCenter = targetPoint + Vector3.up * (_customScale.y * 0.5f);

        // 씬 뷰 프리뷰 가이드 박스 렌더링
        Handles.color = new Color(1.0f, 0.9f, 0.2f, 0.8f);
        Handles.DrawWireCube(previewCenter, _customScale);
        Handles.color = new Color(1.0f, 0.9f, 0.2f, 0.15f);
        Handles.CubeHandleCap(0, previewCenter, Quaternion.identity, 1.0f, EventType.Repaint);

        // 안내 레이블
        Handles.Label(previewCenter + Vector3.up * (_customScale.y * 0.5f + 0.6f),
            $"[Shift + Click] 발판 배치 ({_customScale.x:F1}x{_customScale.y:F1}x{_customScale.z:F1})",
            EditorStyles.boldLabel);

        // Shift + 마우스 좌클릭 시 발판 배치
        if (e.type == EventType.MouseDown && e.button == 0 && e.shift)
        {
            SpawnPlatformAt(previewCenter, _customScale);
            e.Use();
        }

        sceneView.Repaint();
    }

    public GameObject SpawnPlatformAt(Vector3 worldPosition, Vector3 scale)
    {
        string prefabName = GetPrefabNameForPreset(_selectedPreset);
        string prefabPath = $"{PREFAB_DIR}/{prefabName}.prefab";

        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        GameObject instance;

        if (prefabAsset != null)
        {
            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset);
        }
        else
        {
            instance = CreatePlatformPrimitive(prefabName);
        }

        instance.transform.position = worldPosition;
        instance.transform.localScale = scale;

        // [CustomPuzzlePlatforms] 부모에 자동 그룹화
        Transform parentGroup = GetOrCreateParentGroup();
        instance.transform.SetParent(parentGroup, true);

        // 특성 파라미터 적용
        var puzzle = instance.GetComponent<PuzzleInteractableObject>();
        if (puzzle != null)
        {
            puzzle.moveOffset = _defaultMoveOffset;
            puzzle.floatHeight = _defaultFloatHeight;
            puzzle.rotateSpeed = _defaultRotateSpeed;
            puzzle.playerBounceForce = _defaultBounceForce;
            puzzle.playerSuperBounceForce = _defaultBounceForce * 1.6f;
            puzzle.teleportOffset = _defaultTeleportOffset;
            puzzle.conveyorDirection = _defaultConveyorDirection;
            puzzle.scaleMultiplier = new Vector3(2.5f, 1.0f, 2.5f);
        }

        Undo.RegisterCreatedObjectUndo(instance, "Place JumpMap Platform");
        Selection.activeGameObject = instance;

        Debug.Log($"<color=#66FF66>[발판 배치 완료]</color> '{instance.name}' (크기: {scale.x} x {scale.y} x {scale.z}) at {worldPosition}");
        return instance;
    }

    private void SpawnInFrontOfSceneCamera()
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null) return;

        Camera cam = view.camera;
        Vector3 spawnPos = cam.transform.position + cam.transform.forward * 8.0f;
        spawnPos.y = Mathf.Max(0.5f, spawnPos.y);

        SpawnPlatformAt(spawnPos, _customScale);
    }

    private void ExtrudeFromSelectedPlatform()
    {
        var selected = Selection.activeGameObject;
        Vector3 basePos = Vector3.zero;
        Vector3 baseScale = _customScale;

        if (selected != null)
        {
            basePos = selected.transform.position;
            baseScale = selected.transform.localScale;
        }
        else
        {
            EditorUtility.DisplayDialog("안내", "연속 배치할 기준 발판을 먼저 씬에서 선택해 주세요.", "확인");
            return;
        }

        Vector3 nextPos = basePos + _extrudeOffset;
        SpawnPlatformAt(nextPos, _customScale);
    }

    private static Transform GetOrCreateParentGroup()
    {
        var groupObj = GameObject.Find("[CustomPuzzlePlatforms]");
        if (groupObj == null)
        {
            groupObj = new GameObject("[CustomPuzzlePlatforms]");
            Undo.RegisterCreatedObjectUndo(groupObj, "Create Platform Group");
        }
        return groupObj.transform;
    }

    private static string GetPrefabNameForPreset(PlatformPresetType preset)
    {
        switch (preset)
        {
            case PlatformPresetType.BasicPlatform: return "PF_Platform_Basic";
            case PlatformPresetType.StepStone: return "PF_Platform_StepStone";
            case PlatformPresetType.LongBridge: return "PF_Platform_LongBridge";
            case PlatformPresetType.WidePlaza: return "PF_Platform_WidePlaza";
            case PlatformPresetType.PillarTower: return "PF_Platform_PillarTower";
            case PlatformPresetType.FloatingIsland: return "PF_Platform_FloatingIsland";
            case PlatformPresetType.RoundStone: return "PF_Platform_RoundStone";
            case PlatformPresetType.NarrowBeam: return "PF_Platform_NarrowBeam";
            default: return "PF_Platform_Basic";
        }
    }

    public static void EnsurePrefabDirectory()
    {
        if (!Directory.Exists(PREFAB_DIR))
        {
            Directory.CreateDirectory(PREFAB_DIR);
            AssetDatabase.Refresh();
        }
    }

    /// <summary>
    /// 6종 발판 프리팹을 에셋 폴더에 일괄 생성합니다.
    /// </summary>
    [MenuItem("Tools/점프맵 발판 6종 프리팹 일괄 생성")]
    public static void GenerateAllPlatformPrefabs()
    {
        EnsurePrefabDirectory();

        Material platformMat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);

        CreateAndSavePrefab("PF_Platform_Basic", new Vector3(4.0f, 0.8f, 2.8f), new Color(0.9f, 0.9f, 0.95f), platformMat);
        CreateAndSavePrefab("PF_Platform_StepStone", new Vector3(2.0f, 0.6f, 2.0f), new Color(0.95f, 0.85f, 0.4f), platformMat);
        CreateAndSavePrefab("PF_Platform_LongBridge", new Vector3(1.5f, 0.6f, 6.5f), new Color(0.4f, 0.75f, 1.0f), platformMat);
        CreateAndSavePrefab("PF_Platform_WidePlaza", new Vector3(6.0f, 1.0f, 6.0f), new Color(0.85f, 0.85f, 0.9f), platformMat);
        CreateAndSavePrefab("PF_Platform_PillarTower", new Vector3(3.2f, 5.5f, 3.2f), new Color(0.6f, 0.6f, 0.7f), platformMat);
        CreateAndSavePrefab("PF_Platform_FloatingIsland", new Vector3(3.0f, 0.6f, 3.0f), new Color(0.85f, 0.45f, 0.95f), platformMat);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("완료", "6종의 점프맵 퍼즐 발판 프리팹이 성공적으로 생성되었습니다!\n경로: " + PREFAB_DIR, "확인");
    }

    private static void CreateAndSavePrefab(string name, Vector3 scale, Color color, Material mat)
    {
        GameObject tempObj = CreatePlatformPrimitive(name);
        tempObj.transform.localScale = scale;

        var rend = tempObj.GetComponent<Renderer>();
        if (rend != null && mat != null)
        {
            rend.sharedMaterial = mat;
        }

        var puzzle = tempObj.GetComponent<PuzzleInteractableObject>();
        if (puzzle != null)
        {
            puzzle.normalColor = color;
            puzzle.scaleMultiplier = new Vector3(2.5f, 1.0f, 2.5f);
            puzzle.floatHeight = 4.0f;
            puzzle.playerBounceForce = 15.0f;
            puzzle.playerSuperBounceForce = 24.0f;
            puzzle.rotateSpeed = 40.0f;
        }

        string savePath = $"{PREFAB_DIR}/{name}.prefab";
        PrefabUtility.SaveAsPrefabAsset(tempObj, savePath);
        DestroyImmediate(tempObj);

        Debug.Log($"[Prefab Created] {savePath}");
    }

    private static GameObject CreatePlatformPrimitive(string name)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;

        var puzzle = cube.AddComponent<PuzzleInteractableObject>();
        puzzle.startWithTrait = false;

        return cube;
    }

    private void DestroyPreview()
    {
        if (_previewInstance != null)
        {
            DestroyImmediate(_previewInstance);
            _previewInstance = null;
        }
    }
}
#endif
