#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [점프맵 전용 레벨 디자인 & 발판 배치 툴]
/// 스테이지를 빠르고 직관적으로 제작/확장할 수 있는 올인원 에디터 툴.
/// 
/// 핵심 기능:
/// 1. 스테이지 분리 관리 & 원클릭 스타터 템플릿 (Start Plaza + Goal Altar + 자동 골 트리거)
/// 2. 방향키 기반 스마트 연속 빌드 (Smart Extrude: 직진, 계단 상승/하강, 좌/우 꺾임, 카드 필수 롱점프 구간 등)
/// 3. 두 발판 사이 징검다리 자동 균등 채우기 (Bridge Auto Fill)
/// 4. 점프 도달 거리 & 카드 필수 구간 실시간 3D 가이드 (초록/노랑/빨강 점선 분석기)
/// 5. 씬 뷰 전용 플로팅 퀵 조작 HUD (씬 뷰만 보며 마우스 클릭으로 고속 맵 제작)
/// 6. 8종 발판 프리셋 & 퀵 특성 카드 지정 & Undo 100% 지원
/// </summary>
public class PuzzlePlatformToolWindow : EditorWindow
{
    private const string PREFAB_DIR = "Assets/0_Common/1_LocalBundles/Prefabs/PuzzlePlatforms";
    private const string MATERIAL_PATH = "Assets/0_Common/1_LocalBundles/Materials/MT_JumpPlatform.mat";
    private const string PLATFORM_PRESETS_JSON_PATH = "Assets/Resources/PlatformPresets.json";

    [Serializable]
    public class PlatformPresetsDataWrapper
    {
        public List<PlatformPresetItemJson> presets = new List<PlatformPresetItemJson>();
        public PlatformToolSettingsJson toolSettings = new PlatformToolSettingsJson();
    }

    [Serializable]
    public class PlatformPresetItemJson
    {
        public string presetType;
        public string displayName;
        public Vector3 scale = new Vector3(4f, 0.8f, 2.8f);
        public Color color = Color.white;
        public float defaultFloatHeight = 4.0f;
    }

    [Serializable]
    public class PlatformToolSettingsJson
    {
        public float stepForwardDistance = 3.4f;
        public float stepClimbHeight = 1.2f;
        public float stepDescendHeight = 1.4f;
        public float puzzleGapDistance = 6.2f;
        public float puzzleCliffHeight = 4.2f;
        public int bridgeFillCount = 3;
        public float bridgeArcHeight = 0.5f;
        public float gridSnap = 0.5f;
        public bool showJumpDistanceGuide = true;
        public bool showSceneViewHUD = true;
        public float defaultBounceForce = 15.0f;
        public float defaultRotateSpeed = 40.0f;
        public Vector3 defaultTeleportOffset = new Vector3(4.5f, 1.5f, 0f);
    }

    public enum PlatformPresetType
    {
        BasicPlatform,      // 표준 직사각형 발판 (4.0 x 0.8 x 2.8)
        StepStone,          // 정사각형 징검다리 (2.0 x 0.6 x 2.0)
        LongBridge,         // 좁고 긴 외나무다리 (1.5 x 0.6 x 6.5)
        WidePlaza,          // 넓은 착지 광장 (6.5 x 1.0 x 6.5)
        PillarTower,        // 높은 공중 석탑 기둥 (3.2 x 5.5 x 3.2)
        FloatingIsland,     // 공중 부유섬 디딤돌 (3.0 x 0.6 x 3.0)
        RoundStone,         // 원형 디딤돌 (2.6 x 0.5 x 2.6)
        NarrowBeam          // 외줄 정밀 발판 (0.9 x 0.5 x 7.0)
    }

    [Header("[스테이지 관리]")]
    private int _currentStage = 1;
    private JumpMapStageDatabase _stageDatabase;

    private static readonly (E_CardEffect effect, string name)[] SelectablePassives = new[]
    {
        (E_CardEffect.Jump, "점프 (기본 바운스 도약)"),
        (E_CardEffect.Conveyor, "부스터 (전방 강력 가속 밀기)"),
        (E_CardEffect.SuperBounce, "슈퍼 바운스 (초고도 로켓 점프)"),
        (E_CardEffect.Teleport, "워프 포탈 (다음 발판 공간이동)"),
        (E_CardEffect.Bridge, "도미노 브릿지 (디딤돌 3개 생성)"),
        (E_CardEffect.Scale, "확장 (2.5배 거대화 발판)"),
        (E_CardEffect.Float, "부유 (공중 부양 엘리베이터)"),
        (E_CardEffect.Catapult, "대각 발사대 (45도 포물선 사출)"),
        (E_CardEffect.Updraft, "상승 기류 (체공 및 부드러운 활공)"),
        (E_CardEffect.VineZip, "덩굴 매달리기 (블럭 사이 스윙)"),
        (E_CardEffect.SporeFloat, "포자 계단 (공중 버섯 발판 3개 생성)"),
        (E_CardEffect.PurifyWind, "정화 순풍 (함정 정화+순풍 버프)"),
        (E_CardEffect.AmberShield, "호박 돌진방패 (1회 방어+민첩 버프)")
    };

    private void EnsureStageDatabase()
    {
        if (_stageDatabase == null)
        {
            _stageDatabase = JumpMapStageDatabase.LoadOrCreateDatabase();
        }
    }

    [Header("[선택된 프리셋]")]
    private PlatformPresetType _selectedPreset = PlatformPresetType.BasicPlatform;

    [Header("[블록 크기 커스터마이징]")]
    private Vector3 _customScale = new Vector3(4.0f, 0.8f, 2.8f);
    private Color _platformColor = new Color(0.9f, 0.9f, 0.95f);

    [Header("[스마트 연속 빌드 파라미터]")]
    private float _stepForwardDistance = 3.4f;
    private float _stepClimbHeight = 1.2f;
    private float _stepDescendHeight = 1.4f;
    private float _puzzleGapDistance = 6.2f;
    private float _puzzleCliffHeight = 4.2f;

    [Header("[두 발판 사이 징검다리 채우기]")]
    private int _bridgeFillCount = 3;
    private float _bridgeArcHeight = 0.5f;

    [Header("[씬 뷰 마우스 배치]")]
    private bool _clickToPlaceMode = false;
    private float _gridSnap = 0.5f;
    private bool _showSceneViewHUD = true;
    private bool _showJumpDistanceGuide = true;

    [Header("[연속 배치(Extrude) 간격]")]
    private Vector3 _extrudeOffset = new Vector3(4.5f, 0.5f, 0f);

    [Header("[새 발판 기본 특성 설정]")]
    private float _defaultFloatHeight = 4.0f;
    private float _defaultRotateSpeed = 40.0f;
    private float _defaultBounceForce = 15.0f;
    private Vector3 _defaultTeleportOffset = new Vector3(4.5f, 1.5f, 0f);
    private Vector3 _defaultConveyorDirection = new Vector3(1f, 0f, 0f);

    private Vector2 _scrollPos;

    [MenuItem("Tools/점프맵 스테이지 & 발판 배치 툴")]
    public static void OpenWindow()
    {
        var win = GetWindow<PuzzlePlatformToolWindow>("발판 배치 툴");
        win.minSize = new Vector2(400, 680);
        win.Show();
    }

    private PlatformPresetsDataWrapper _loadedPresetsData = null;

    private void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGUI;
        EnsurePrefabDirectory();
        EnsureStageDatabase();
        LoadPresetsFromJson();
    }

    private void LoadPresetsFromJson()
    {
        try
        {
            var textAsset = Resources.Load<TextAsset>("PlatformPresets");
            string json = textAsset != null ? textAsset.text : null;
            if (string.IsNullOrEmpty(json) && File.Exists(PLATFORM_PRESETS_JSON_PATH))
            {
                json = File.ReadAllText(PLATFORM_PRESETS_JSON_PATH);
            }

            if (!string.IsNullOrEmpty(json))
            {
                _loadedPresetsData = JsonUtility.FromJson<PlatformPresetsDataWrapper>(json);
                if (_loadedPresetsData != null && _loadedPresetsData.toolSettings != null)
                {
                    var s = _loadedPresetsData.toolSettings;
                    _stepForwardDistance = s.stepForwardDistance;
                    _stepClimbHeight = s.stepClimbHeight;
                    _stepDescendHeight = s.stepDescendHeight;
                    _puzzleGapDistance = s.puzzleGapDistance;
                    _puzzleCliffHeight = s.puzzleCliffHeight;
                    _bridgeFillCount = s.bridgeFillCount;
                    _bridgeArcHeight = s.bridgeArcHeight;
                    _gridSnap = s.gridSnap;
                    _showJumpDistanceGuide = s.showJumpDistanceGuide;
                    _showSceneViewHUD = s.showSceneViewHUD;
                    _defaultBounceForce = s.defaultBounceForce;
                    _defaultRotateSpeed = s.defaultRotateSpeed;
                    _defaultTeleportOffset = s.defaultTeleportOffset;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[PuzzlePlatformTool] 프리셋 JSON 로드 실패: {ex.Message}");
        }
    }

    private void SavePresetsToJson()
    {
        try
        {
            if (_loadedPresetsData == null)
            {
                _loadedPresetsData = new PlatformPresetsDataWrapper();
            }

            if (_loadedPresetsData.presets == null)
            {
                _loadedPresetsData.presets = new List<PlatformPresetItemJson>();
            }

            var curItem = _loadedPresetsData.presets.Find(item => item.presetType == _selectedPreset.ToString());
            if (curItem != null)
            {
                curItem.scale = _customScale;
                curItem.color = _platformColor;
                curItem.defaultFloatHeight = _defaultFloatHeight;
            }
            else
            {
                _loadedPresetsData.presets.Add(new PlatformPresetItemJson
                {
                    presetType = _selectedPreset.ToString(),
                    displayName = _selectedPreset.ToString(),
                    scale = _customScale,
                    color = _platformColor,
                    defaultFloatHeight = _defaultFloatHeight
                });
            }

            _loadedPresetsData.toolSettings = new PlatformToolSettingsJson
            {
                stepForwardDistance = _stepForwardDistance,
                stepClimbHeight = _stepClimbHeight,
                stepDescendHeight = _stepDescendHeight,
                puzzleGapDistance = _puzzleGapDistance,
                puzzleCliffHeight = _puzzleCliffHeight,
                bridgeFillCount = _bridgeFillCount,
                bridgeArcHeight = _bridgeArcHeight,
                gridSnap = _gridSnap,
                showJumpDistanceGuide = _showJumpDistanceGuide,
                showSceneViewHUD = _showSceneViewHUD,
                defaultBounceForce = _defaultBounceForce,
                defaultRotateSpeed = _defaultRotateSpeed,
                defaultTeleportOffset = _defaultTeleportOffset
            };

            string json = JsonUtility.ToJson(_loadedPresetsData, true);
            string dir = Path.GetDirectoryName(PLATFORM_PRESETS_JSON_PATH);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(PLATFORM_PRESETS_JSON_PATH, json);
            AssetDatabase.Refresh();
            ShowNotification(new GUIContent("프리셋 JSON 저장 완료!"));
        }
        catch (Exception ex)
        {
            Debug.LogError($"[PuzzlePlatformTool] 프리셋 JSON 저장 실패: {ex.Message}");
        }
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        _clickToPlaceMode = false;
    }

    private void OnGUI()
    {
        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

        EditorGUILayout.Space(6);
        DrawHeaderBanner();

        EditorGUILayout.Space(6);
        DrawStageManagerSection();

        EditorGUILayout.Space(6);
        DrawSmartExtrudeSection();

        EditorGUILayout.Space(6);
        DrawBridgeFillSection();

        EditorGUILayout.Space(6);
        DrawPrefabPaletteSection();

        EditorGUILayout.Space(6);
        DrawScaleCustomizerSection();

        EditorGUILayout.Space(6);
        DrawPlacementActionSection();

        EditorGUILayout.Space(6);
        DrawQuickTraitAssignSection();

        EditorGUILayout.Space(12);
        EditorGUILayout.EndScrollView();
    }

    // =========================================================================
    // 1. 헤더 배너
    // =========================================================================
    private void DrawHeaderBanner()
    {
        var boxStyle = new GUIStyle(EditorStyles.helpBox) { padding = new RectOffset(12, 12, 8, 8) };
        EditorGUILayout.BeginVertical(boxStyle);

        var titleStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 15,
            normal = { textColor = new Color(0.15f, 0.75f, 1.0f) }
        };
        EditorGUILayout.LabelField("점프맵 스테이지 제작 & 발판 배치 툴", titleStyle);
        EditorGUILayout.LabelField("방향키 원클릭 연속 빌드, 점프 거리 분석기, 스테이지 템플릿으로 맵을 빠르게 제작하세요.", EditorStyles.miniLabel);

        EditorGUILayout.EndVertical();
    }

    // =========================================================================
    // 2. 스테이지 관리 & 스타터 템플릿
    // =========================================================================
    private void DrawStageManagerSection()
    {
        EnsureStageDatabase();

        EditorGUILayout.LabelField("1. 스테이지 생성 & 관리 & 3종 패시브 선택", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        if (_stageDatabase == null || _stageDatabase.stages == null || _stageDatabase.stages.Count == 0)
        {
            if (GUILayout.Button("스테이지 데이터베이스 기본 생성", GUILayout.Height(30)))
            {
                _stageDatabase = JumpMapStageDatabase.LoadOrCreateDatabase();
                _stageDatabase.PopulateDefaultStages();
                EditorUtility.SetDirty(_stageDatabase);
                AssetDatabase.SaveAssets();
            }
            EditorGUILayout.EndVertical();
            return;
        }

        // --- 상단: 스테이지 선택 툴바 & 새 스테이지 생성 버튼 ---
        EditorGUILayout.BeginHorizontal();
        string[] stageTitles = new string[_stageDatabase.stages.Count];
        int currentIndex = 0;
        for (int i = 0; i < _stageDatabase.stages.Count; i++)
        {
            stageTitles[i] = $"{_stageDatabase.stages[i].stageNumber}. {_stageDatabase.stages[i].stageName}";
            if (_stageDatabase.stages[i].stageNumber == _currentStage)
                currentIndex = i;
        }

        int newIndex = EditorGUILayout.Popup("선택 스테이지:", currentIndex, stageTitles, GUILayout.Height(24));
        if (newIndex >= 0 && newIndex < _stageDatabase.stages.Count)
        {
            _currentStage = _stageDatabase.stages[newIndex].stageNumber;
        }

        GUI.backgroundColor = new Color(0.35f, 0.95f, 0.45f);
        if (GUILayout.Button("+ 새 스테이지 생성", GUILayout.Width(130), GUILayout.Height(24)))
        {
            CreateNewStage();
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);

        // --- 현재 선택된 스테이지 상세 설정 ---
        JumpMapStageData stage = _stageDatabase.GetStageByNumber(_currentStage);
        if (stage == null)
        {
            stage = _stageDatabase.stages[0];
            _currentStage = stage.stageNumber;
        }

        // 스테이지 기본 정보 (명칭, 안내 문구)
        stage.stageName = EditorGUILayout.TextField("스테이지 이름", stage.stageName);
        stage.stageSubtitle = EditorGUILayout.TextField("안내 문구(부제)", stage.stageSubtitle);

        EditorGUILayout.Space(4);

        // 스테이지 진입 시 자동 지급할 3종 패시브 선택 섹션
        var passiveBox = new GUIStyle(EditorStyles.helpBox) { padding = new RectOffset(8, 8, 6, 6) };
        EditorGUILayout.BeginVertical(passiveBox);
        EditorGUILayout.LabelField("★ 스테이지 진입 시 자동 지급할 패시브 3종 선택", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("이 스테이지 진입 시 드래프트 팝업 없이 즉시 아래 3종의 특성이 카드 슬롯에 장착됩니다.", EditorStyles.miniLabel);
        EditorGUILayout.Space(2);

        DrawPassiveDropdown("패시브 1", ref stage.passive1);
        DrawPassiveDropdown("패시브 2", ref stage.passive2);
        DrawPassiveDropdown("패시브 3", ref stage.passive3);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(4);

        // 시작 스폰 위치
        EditorGUILayout.BeginVertical(passiveBox);
        EditorGUILayout.LabelField("시작 스폰 위치 (Spawn Position)", EditorStyles.boldLabel);
        stage.spawnPosition = EditorGUILayout.Vector3Field("스폰 좌표", stage.spawnPosition);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("현재 플레이어 위치로 등록"))
        {
            var p = FindObjectOfType<HPlatformerPlayer>();
            if (p != null)
            {
                stage.spawnPosition = p.transform.position;
                EditorUtility.SetDirty(_stageDatabase);
                ShowNotification(new GUIContent($"스폰 좌표 등록 완료: {stage.spawnPosition}"));
            }
            else
            {
                EditorUtility.DisplayDialog("안내", "씬에서 HPlatformerPlayer를 찾을 수 없습니다.", "확인");
            }
        }
        if (GUILayout.Button("시작 광장 위치로 등록"))
        {
            var group = GameObject.Find(GetStageGroupName(_currentStage));
            Transform startObj = null;
            if (group != null)
            {
                for (int i = 0; i < group.transform.childCount; i++)
                {
                    if (group.transform.GetChild(i).name.Contains("Start"))
                    {
                        startObj = group.transform.GetChild(i);
                        break;
                    }
                }
            }

            if (startObj != null)
            {
                stage.spawnPosition = startObj.position + Vector3.up * 1.0f;
                EditorUtility.SetDirty(_stageDatabase);
                ShowNotification(new GUIContent($"스폰 좌표 등록 완료: {stage.spawnPosition}"));
            }
            else
            {
                EditorUtility.DisplayDialog("안내", $"스테이지 {_currentStage}의 시작 광장 발판을 찾을 수 없습니다.", "확인");
            }
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(4);

        // 씬 내 발판 그룹 상태 & 씬 조작 버튼들
        string currentGroupName = GetStageGroupName(_currentStage);
        var existingGroup = GameObject.Find(currentGroupName);
        if (existingGroup != null)
        {
            int childCount = existingGroup.transform.childCount;
            EditorGUILayout.LabelField($"씬 그룹: '{currentGroupName}' (발판 {childCount}개)", EditorStyles.miniBoldLabel);
        }
        else
        {
            EditorGUILayout.LabelField($"씬 그룹: '{currentGroupName}' (씬에 미배치)", EditorStyles.miniLabel);
        }

        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(0.4f, 0.85f, 1.0f);
        if (GUILayout.Button("스타터 템플릿(시작+골) 생성", GUILayout.Height(28)))
        {
            CreateStageStarterTemplate(_currentStage, stage.spawnPosition - Vector3.up * 1.0f);
        }
        GUI.backgroundColor = Color.white;

        if (GUILayout.Button("시작 위치로 포커스", GUILayout.Height(28)))
        {
            FocusStageStart(_currentStage);
        }
        if (GUILayout.Button("골 제단으로 포커스", GUILayout.Height(28)))
        {
            FocusStageGoal(_currentStage);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button($"스테이지 {_currentStage} 발판 전체 선택"))
        {
            SelectStagePlatforms(_currentStage);
        }

        if (_stageDatabase.stages.Count > 1)
        {
            GUI.backgroundColor = new Color(1.0f, 0.45f, 0.45f);
            if (GUILayout.Button($"스테이지 {_currentStage} 삭제", GUILayout.Width(130)))
            {
                if (EditorUtility.DisplayDialog("스테이지 삭제 확인",
                    $"정말로 '스테이지 {_currentStage}'({stage.stageName})을(를) 삭제하시겠습니까?\n씬의 발판 그룹({currentGroupName})도 함께 삭제됩니다.",
                    "삭제", "취소"))
                {
                    DeleteStage(_currentStage);
                }
            }
            GUI.backgroundColor = Color.white;
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(2);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("스테이지 JSON 다시 읽기 (Reload)", GUILayout.Height(24)))
        {
            if (_stageDatabase != null)
            {
                _stageDatabase.LoadFromJson();
                ShowNotification(new GUIContent("스테이지 JSON 로드 완료!"));
            }
        }
        if (GUILayout.Button("스테이지 JSON 파일로 저장 (Save)", GUILayout.Height(24)))
        {
            if (_stageDatabase != null)
            {
                _stageDatabase.SaveToJson();
                ShowNotification(new GUIContent("스테이지 JSON 저장 완료!"));
            }
        }
        EditorGUILayout.EndHorizontal();

        if (GUI.changed)
        {
            EditorUtility.SetDirty(_stageDatabase);
            _stageDatabase.SaveToJson();
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawPassiveDropdown(string label, ref E_CardEffect currentEffect)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(label, GUILayout.Width(65));

        string[] displayNames = new string[SelectablePassives.Length];
        int currentIndex = 0;
        for (int i = 0; i < SelectablePassives.Length; i++)
        {
            displayNames[i] = SelectablePassives[i].name;
            if (SelectablePassives[i].effect == currentEffect)
            {
                currentIndex = i;
            }
        }

        int newIndex = EditorGUILayout.Popup(currentIndex, displayNames);
        if (newIndex >= 0 && newIndex < SelectablePassives.Length)
        {
            currentEffect = SelectablePassives[newIndex].effect;
        }
        EditorGUILayout.EndHorizontal();
    }

    private void CreateNewStage()
    {
        EnsureStageDatabase();

        int newStageNum = _stageDatabase.stages.Count + 1;
        // 서로 겹치지 않게 X축으로 70m씩 이격 배치
        Vector3 newStartPos = new Vector3((newStageNum - 1) * 70f, 0f, 0f);

        var newStage = _stageDatabase.AddNewStage(newStartPos + Vector3.up * 1f);
        CreateStageStarterTemplate(newStage.stageNumber, newStartPos);

        _currentStage = newStage.stageNumber;
        EditorUtility.SetDirty(_stageDatabase);
        AssetDatabase.SaveAssets();

        ShowNotification(new GUIContent($"새 스테이지 {newStage.stageNumber} 생성 완료!"));
        Debug.Log($"<color=lime>[새 스테이지 생성]</color> 스테이지 {newStage.stageNumber} ({newStage.stageName})가 생성되었습니다.");
    }

    private void DeleteStage(int stageNumber)
    {
        EnsureStageDatabase();

        string groupName = GetStageGroupName(stageNumber);
        var groupObj = GameObject.Find(groupName);
        if (groupObj != null)
        {
            Undo.DestroyObjectImmediate(groupObj);
        }

        _stageDatabase.RemoveStage(stageNumber);
        _currentStage = Mathf.Clamp(stageNumber > _stageDatabase.stages.Count ? _stageDatabase.stages.Count : stageNumber, 1, _stageDatabase.stages.Count);

        EditorUtility.SetDirty(_stageDatabase);
        AssetDatabase.SaveAssets();

        ShowNotification(new GUIContent($"스테이지 {stageNumber} 삭제 완료"));
    }

    // =========================================================================
    // 3. 스마트 방향키 연속 빌드 (Smart Extrude)
    // =========================================================================
    private void DrawSmartExtrudeSection()
    {
        EditorGUILayout.LabelField("2. 스마트 방향키 연속 빌드 (Smart Extrude)", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        var selected = Selection.activeGameObject;
        var selectedPuzzle = selected != null ? selected.GetComponent<PuzzleInteractableObject>() : null;

        if (selected == null || selectedPuzzle == null)
        {
            EditorGUILayout.HelpBox("[안내] 씬에서 기준이 될 발판을 먼저 클릭해 선택하세요!\n선택한 발판 기준으로 원하는 방향 버튼을 누르면 다음 발판이 즉시 딱딱 붙습니다.", MessageType.Info);
        }
        else
        {
            EditorGUILayout.LabelField($"기준 발판: <color=yellow>{selected.name}</color> (위치: {selected.transform.position})", new GUIStyle(EditorStyles.miniBoldLabel) { richText = true });
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("원하는 진행 방향을 누르면 다음 발판이 자동 배치됩니다:", EditorStyles.miniBoldLabel);

        // 평지 직진 및 좌/우 꺾임
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("[좌앞] 대각 좌도약\n(3.8m)", GUILayout.Height(38))) ExtrudePlatform(new Vector3(-2.6f, 0f, 2.6f));
        GUI.backgroundColor = new Color(0.4f, 0.95f, 0.4f);
        if (GUILayout.Button("[앞] 전방 직진 도약\n(안전 점프: 3.4m)", GUILayout.Height(38))) ExtrudePlatform(new Vector3(0f, 0f, _stepForwardDistance));
        GUI.backgroundColor = Color.white;
        if (GUILayout.Button("[우앞] 대각 우도약\n(3.8m)", GUILayout.Height(38))) ExtrudePlatform(new Vector3(2.6f, 0f, 2.6f));
        EditorGUILayout.EndHorizontal();

        // 좌회전 / 복제 / 우회전
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("[좌] 90도 좌회전\n(X -3.5m)", GUILayout.Height(36))) ExtrudePlatform(new Vector3(-_stepForwardDistance, 0f, 0f));
        GUI.backgroundColor = new Color(0.85f, 0.85f, 1.0f);
        if (GUILayout.Button("[복제] 제자리 복제\n(Duplicate)", GUILayout.Height(36))) DuplicateSelectedPlatform();
        GUI.backgroundColor = Color.white;
        if (GUILayout.Button("[우] 90도 우회전\n(X +3.5m)", GUILayout.Height(36))) ExtrudePlatform(new Vector3(_stepForwardDistance, 0f, 0f));
        EditorGUILayout.EndHorizontal();

        // 계단형 상승 / 하강
        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(0.6f, 0.85f, 1.0f);
        if (GUILayout.Button($"[상승] 계단식 상승 (+{_stepClimbHeight:F1}m)\n(전방 3.2m)", GUILayout.Height(36))) ExtrudePlatform(new Vector3(0f, _stepClimbHeight, 3.2f));
        if (GUILayout.Button($"[하강] 계단식 하강 (-{_stepDescendHeight:F1}m)\n(전방 3.4m)", GUILayout.Height(36))) ExtrudePlatform(new Vector3(0f, -_stepDescendHeight, 3.4f));
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();

        // 카드 필수 퍼즐 구간 (롱점프 / 높은 절벽)
        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(1.0f, 0.6f, 0.6f);
        if (GUILayout.Button($"[카드 필수] 롱점프 구간 ({_puzzleGapDistance:F1}m)\n(부스터 / 브릿지 / 포탈용)", GUILayout.Height(38)))
        {
            ExtrudePlatform(new Vector3(0f, 0.4f, _puzzleGapDistance));
        }
        if (GUILayout.Button($"[카드 필수] 높은 절벽 (+{_puzzleCliffHeight:F1}m)\n(슈퍼바운스 / 부유용)", GUILayout.Height(38)))
        {
            ExtrudePlatform(new Vector3(0f, _puzzleCliffHeight, 2.8f));
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    // =========================================================================
    // 4. 두 발판 사이 징검다리 채우기 (Bridge Fill)
    // =========================================================================
    private void DrawBridgeFillSection()
    {
        EditorGUILayout.LabelField("3. 두 발판 사이 징검다리 자동 채우기 (Bridge Fill)", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        var selections = Selection.gameObjects;
        bool canFill = (selections != null && selections.Length == 2);

        if (!canFill)
        {
            EditorGUILayout.LabelField("[안내] 씬에서 두 개의 발판을 Ctrl/Shift 클릭으로 선택하면\n그 사이에 징검다리를 균등하게 자동 연결합니다.", EditorStyles.miniLabel);
        }
        else
        {
            EditorGUILayout.LabelField($"선택된 발판: '{selections[0].name}' ↔ '{selections[1].name}'", EditorStyles.miniBoldLabel);
            float dist = Vector3.Distance(selections[0].transform.position, selections[1].transform.position);
            EditorGUILayout.LabelField($"직선 거리: {dist:F2}m", EditorStyles.miniLabel);
        }

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("디딤돌 개수:", GUILayout.Width(80));
        _bridgeFillCount = EditorGUILayout.IntSlider(_bridgeFillCount, 1, 8);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("포물선 높이(Arc):", GUILayout.Width(110));
        _bridgeArcHeight = EditorGUILayout.Slider(_bridgeArcHeight, 0f, 3.0f);
        EditorGUILayout.EndHorizontal();

        GUI.enabled = canFill;
        GUI.backgroundColor = new Color(0.95f, 0.85f, 0.35f);
        if (GUILayout.Button($"두 발판 사이에 징검다리 {_bridgeFillCount}개 균등 생성", GUILayout.Height(32)))
        {
            FillSteppingStonesBetween(selections[0], selections[1], _bridgeFillCount, _bridgeArcHeight);
        }
        GUI.backgroundColor = Color.white;
        GUI.enabled = true;

        EditorGUILayout.EndVertical();
    }

    // =========================================================================
    // 5. 발판 프리셋 & 팔레트
    // =========================================================================
    private void DrawPrefabPaletteSection()
    {
        EditorGUILayout.LabelField("4. 발판 프리셋(Preset) 선택", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        var names = new[]
        {
            "표준 발판\n(4.0x0.8x2.8)",
            "정사각 징검다리\n(2.0x0.6x2.0)",
            "외나무다리\n(1.5x0.6x6.5)",
            "착지 광장\n(6.5x1.0x6.5)",
            "석탑 기둥\n(3.2x5.5x3.2)",
            "공중 부유섬\n(3.0x0.6x3.0)",
            "원형 디딤돌\n(2.6x0.5x2.6)",
            "외줄 정밀발판\n(0.9x0.5x7.0)"
        };

        int selectedIndex = (int)_selectedPreset;
        int newIndex = GUILayout.SelectionGrid(selectedIndex, names, 2, GUILayout.Height(120));
        if (newIndex != selectedIndex)
        {
            _selectedPreset = (PlatformPresetType)newIndex;
            ApplyPresetDefaultScale(_selectedPreset);
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("프리셋 JSON 다시 읽기", GUILayout.Height(24)))
        {
            LoadPresetsFromJson();
            ApplyPresetDefaultScale(_selectedPreset);
            ShowNotification(new GUIContent("프리셋 JSON 로드 완료"));
        }
        if (GUILayout.Button("현재 설정을 프리셋 JSON으로 저장", GUILayout.Height(24)))
        {
            SavePresetsToJson();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(2);
        if (GUILayout.Button("8종 발판 프리팹 에셋 일괄 생성 / 갱신", GUILayout.Height(26)))
        {
            GenerateAllPlatformPrefabs();
        }

        EditorGUILayout.EndVertical();
    }

    private void ApplyPresetDefaultScale(PlatformPresetType preset)
    {
        if (_loadedPresetsData != null && _loadedPresetsData.presets != null)
        {
            var found = _loadedPresetsData.presets.Find(p => p.presetType == preset.ToString());
            if (found != null)
            {
                _customScale = found.scale;
                _platformColor = found.color;
                _defaultFloatHeight = found.defaultFloatHeight;
                return;
            }
        }

        switch (preset)
        {
            case PlatformPresetType.BasicPlatform:
                _customScale = new Vector3(4.0f, 0.8f, 2.8f);
                _platformColor = new Color(0.9f, 0.9f, 0.95f);
                _defaultFloatHeight = 4.0f;
                break;
            case PlatformPresetType.StepStone:
                _customScale = new Vector3(2.0f, 0.6f, 2.0f);
                _platformColor = new Color(0.95f, 0.85f, 0.4f);
                _defaultFloatHeight = 3.5f;
                break;
            case PlatformPresetType.LongBridge:
                _customScale = new Vector3(1.5f, 0.6f, 6.5f);
                _platformColor = new Color(0.4f, 0.75f, 1.0f);
                _defaultFloatHeight = 3.5f;
                break;
            case PlatformPresetType.WidePlaza:
                _customScale = new Vector3(6.5f, 1.0f, 6.5f);
                _platformColor = new Color(0.85f, 0.85f, 0.9f);
                _defaultFloatHeight = 4.0f;
                break;
            case PlatformPresetType.PillarTower:
                _customScale = new Vector3(3.2f, 5.5f, 3.2f);
                _platformColor = new Color(0.6f, 0.6f, 0.7f);
                _defaultFloatHeight = 5.5f;
                break;
            case PlatformPresetType.FloatingIsland:
                _customScale = new Vector3(3.0f, 0.6f, 3.0f);
                _platformColor = new Color(0.85f, 0.45f, 0.95f);
                _defaultFloatHeight = 4.5f;
                break;
            case PlatformPresetType.RoundStone:
                _customScale = new Vector3(2.6f, 0.5f, 2.6f);
                _platformColor = new Color(0.5f, 0.9f, 0.7f);
                _defaultFloatHeight = 3.5f;
                break;
            case PlatformPresetType.NarrowBeam:
                _customScale = new Vector3(0.9f, 0.5f, 7.0f);
                _platformColor = new Color(0.95f, 0.6f, 0.4f);
                _defaultFloatHeight = 4.0f;
                break;
        }
    }

    // =========================================================================
    // 6. 블록 크기 및 색상 자유 조절
    // =========================================================================
    private void DrawScaleCustomizerSection()
    {
        EditorGUILayout.LabelField("5. 크기(Scale) 및 색상 미세 조절", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        _customScale.x = EditorGUILayout.Slider("가로 너비 (Scale X)", _customScale.x, 0.5f, 16.0f);
        _customScale.y = EditorGUILayout.Slider("높이 / 두께 (Scale Y)", _customScale.y, 0.2f, 12.0f);
        _customScale.z = EditorGUILayout.Slider("세로 길이 (Scale Z)", _customScale.z, 0.5f, 16.0f);
        _platformColor = EditorGUILayout.ColorField("발판 색상", _platformColor);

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

        var selected = Selection.activeGameObject;
        if (selected != null && selected.GetComponent<PuzzleInteractableObject>() != null)
        {
            EditorGUILayout.Space(4);
            if (GUILayout.Button("현재 툴의 크기 & 색상을 선택한 발판에 즉시 적용", GUILayout.Height(26)))
            {
                Undo.RecordObject(selected.transform, "Apply Tool Scale");
                selected.transform.localScale = _customScale;
                var p = selected.GetComponent<PuzzleInteractableObject>();
                if (p != null)
                {
                    Undo.RecordObject(p, "Apply Tool Color");
                    p.normalColor = _platformColor;
                    p.ResetPlatformVisual();
                }
            }
        }

        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// 새로 생성되는 발판의 기본 특성값(부유 높이/반발력/회전 속도/워프 오프셋) 설정 섹션.
    /// 현재는 OnGUI에 배선되지 않은 상태이며, 배선 시 기존 번호(1~7)와 겹치지 않게 번호를 재조정해야 합니다.
    /// </summary>
    private void DrawTraitDefaultsSection()
    {
        EditorGUILayout.LabelField("6. 발판 기본 특성(Trait) 설정 (선택)", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        _defaultFloatHeight = EditorGUILayout.FloatField("부유 높이 (Float Height)", _defaultFloatHeight);
        _defaultBounceForce = EditorGUILayout.FloatField("점프 반발력 (Bounce Force)", _defaultBounceForce);
        _defaultRotateSpeed = EditorGUILayout.FloatField("회전 속도 (Rotate Speed)", _defaultRotateSpeed);
        _defaultTeleportOffset = EditorGUILayout.Vector3Field("워프 위치 (Teleport Offset)", _defaultTeleportOffset);

        EditorGUILayout.EndVertical();
    }

    // =========================================================================
    // 6. 씬 뷰 마우스 배치 & 도우미 설정
    // =========================================================================
    private void DrawPlacementActionSection()
    {
        EditorGUILayout.LabelField("6. 씬 뷰 옵션 & 클릭 배치", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        // 클릭 배치 토글
        GUI.backgroundColor = _clickToPlaceMode ? new Color(0.4f, 1.0f, 0.4f) : Color.white;
        string clickBtnText = _clickToPlaceMode
            ? "[ON] 클릭 배치 모드 활성화 중 (Shift + 마우스 좌클릭 시 배치, ESC: 해제)"
            : "[OFF] 씬 뷰 마우스 클릭 배치 모드 켜기 (Shift + Click)";

        if (GUILayout.Button(clickBtnText, GUILayout.Height(34)))
        {
            _clickToPlaceMode = !_clickToPlaceMode;
            SceneView.RepaintAll();
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.BeginHorizontal();
        _gridSnap = EditorGUILayout.FloatField("그리드 스냅(m):", _gridSnap);
        if (_gridSnap < 0.1f) _gridSnap = 0.1f;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(2);
        _showJumpDistanceGuide = EditorGUILayout.Toggle("점프 거리 분석선(초록/노랑/빨강) 표시", _showJumpDistanceGuide);
        _showSceneViewHUD = EditorGUILayout.Toggle("씬 뷰 인라인 플로팅 퀵 버튼(HUD) 표시", _showSceneViewHUD);

        EditorGUILayout.Space(2);
        if (GUILayout.Button("게임 뷰 기즈모 라인(캔버스/콜라이더) 숨기기", GUILayout.Height(24)))
        {
            GameViewGizmoHelper.DisableGameViewGizmos();
        }

        EditorGUILayout.Space(4);
        if (GUILayout.Button("현재 씬 뷰 카메라 정면에 발판 스폰", GUILayout.Height(28)))
        {
            SpawnInFrontOfSceneCamera();
        }

        EditorGUILayout.EndVertical();
    }

    // =========================================================================
    // 8. 퀵 특성(Trait) 프리셋 지정
    // =========================================================================
    private void DrawQuickTraitAssignSection()
    {
        var selected = Selection.activeGameObject;
        var puzzle = selected != null ? selected.GetComponent<PuzzleInteractableObject>() : null;

        if (puzzle != null)
        {
            EditorGUILayout.LabelField("7. 선택된 발판에 퀵 기본 특성(Trait) 부여", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.LabelField($"대상 발판: <color=cyan>{selected.name}</color>", new GUIStyle(EditorStyles.miniBoldLabel) { richText = true });

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("일반(None)")) AssignQuickTrait(puzzle, default, false);
            if (GUILayout.Button("점프(Jump)")) AssignQuickTrait(puzzle, E_CardEffect.Jump, true);
            if (GUILayout.Button("이동(Move)")) AssignQuickTrait(puzzle, E_CardEffect.Move, true);
            if (GUILayout.Button("부유(Float)")) AssignQuickTrait(puzzle, E_CardEffect.Float, true);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("부스터(Conveyor)")) AssignQuickTrait(puzzle, E_CardEffect.Conveyor, true);
            if (GUILayout.Button("워프(Teleport)")) AssignQuickTrait(puzzle, E_CardEffect.Teleport, true);
            if (GUILayout.Button("슈퍼바운스")) AssignQuickTrait(puzzle, E_CardEffect.SuperBounce, true);
            if (GUILayout.Button("발사대(Catapult)")) AssignQuickTrait(puzzle, E_CardEffect.Catapult, true);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }
    }

    private void AssignQuickTrait(PuzzleInteractableObject puzzle, E_CardEffect trait, bool enableStartTrait)
    {
        Undo.RecordObject(puzzle, "Assign Quick Trait");
        puzzle.startWithTrait = enableStartTrait;
        puzzle.defaultTrait = trait;
        Debug.Log($"<color=cyan>[특성 지정 완료]</color> '{puzzle.gameObject.name}' -> {trait} (시작 시 자동 활성: {enableStartTrait})");
    }

    // =========================================================================
    // 씬 뷰 GUI (실시간 거리 분석기 & 플로팅 퀵 버튼 & 클릭 배치)
    // =========================================================================
    private void OnSceneGUI(SceneView sceneView)
    {
        Event e = Event.current;
        var selected = Selection.activeGameObject;
        var selectedPuzzle = selected != null ? selected.GetComponent<PuzzleInteractableObject>() : null;

        // 1. 점프 거리 실시간 분석기 (선택 발판과 주변 발판 간의 3D 연결선)
        if (_showJumpDistanceGuide && selected != null && selectedPuzzle != null)
        {
            DrawJumpDistanceAnalyzer(selected);
        }

        // 2. 씬 뷰 인라인 플로팅 퀵 조작 HUD
        if (_showSceneViewHUD && selected != null && selectedPuzzle != null)
        {
            DrawSceneViewQuickHUD(sceneView, selected);
        }

        // 3. Shift + 클릭 마우스 배치 모드
        if (_clickToPlaceMode)
        {
            HandleClickToPlaceMode(sceneView, e);
        }
    }

    /// <summary>
    /// 선택 발판과 주변 발판 간의 도약 거리를 계산하여 초록/노랑/빨강 점선과 라벨로 실시간 표시
    /// </summary>
    private void DrawJumpDistanceAnalyzer(GameObject selected)
    {
        Vector3 myPos = selected.transform.position;
        var allPlatforms = FindObjectsByType<PuzzleInteractableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        GameObject nearestNeighbor = null;
        float nearestDist = float.MaxValue;

        foreach (var plat in allPlatforms)
        {
            if (plat.gameObject == selected) continue;
            float d = Vector3.Distance(myPos, plat.transform.position);
            if (d < nearestDist && d <= 14.0f)
            {
                nearestDist = d;
                nearestNeighbor = plat.gameObject;
            }
        }

        if (nearestNeighbor != null)
        {
            Vector3 targetPos = nearestNeighbor.transform.position;
            Vector3 horizDiff = new Vector3(targetPos.x - myPos.x, 0f, targetPos.z - myPos.z);
            float horizDist = horizDiff.magnitude;
            float dy = targetPos.y - myPos.y;

            Color lineColor;
            string statusText;

            if (horizDist <= 3.2f && dy <= 1.5f && dy >= -2.5f)
            {
                // 초록: 안전 도약
                lineColor = new Color(0.2f, 1.0f, 0.3f, 0.9f);
                statusText = $"[안전 도약] ({horizDist:F1}m, 높이 {dy:F1}m)";
            }
            else if (horizDist <= 4.2f && dy <= 2.2f && dy >= -3.5f)
            {
                // 노란색: 컨트롤 도약
                lineColor = new Color(1.0f, 0.9f, 0.2f, 0.9f);
                statusText = $"[컨트롤 도약] ({horizDist:F1}m, 높이 {dy:F1}m)";
            }
            else
            {
                // 빨간색: 퍼즐 카드 필수 구간!
                lineColor = new Color(1.0f, 0.3f, 0.3f, 0.95f);
                statusText = $"[카드 필수 구간] ({horizDist:F1}m, 높이 {dy:F1}m)\n(부스터 / 브릿지 / 슈퍼바운스 / 워프 권장)";
            }

            Handles.color = lineColor;
            Handles.DrawDottedLine(myPos + Vector3.up * 0.5f, targetPos + Vector3.up * 0.5f, 4.0f);

            GUIStyle labelStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                normal = { textColor = lineColor },
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter
            };

            Vector3 midPoint = (myPos + targetPos) * 0.5f + Vector3.up * 0.9f;
            Handles.Label(midPoint, statusText, labelStyle);
        }
    }

    /// <summary>
    /// 씬 뷰 화면 좌상단에 뜨는 직관적인 플로팅 퀵 빌드 HUD
    /// </summary>
    private void DrawSceneViewQuickHUD(SceneView sceneView, GameObject selected)
    {
        Handles.BeginGUI();

        Rect hudRect = new Rect(14, 28, 260, 160);
        GUI.Box(hudRect, GUIContent.none, EditorStyles.helpBox);

        GUILayout.BeginArea(new Rect(20, 32, 248, 150));

        var titleStyle = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = new Color(0.2f, 0.8f, 1.0f) }, fontSize = 11 };
        GUILayout.Label($"[퀵 빌더] (선택: {selected.name})", titleStyle);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("앞(3.4m)", GUILayout.Height(24))) ExtrudePlatform(new Vector3(0f, 0f, _stepForwardDistance));
        if (GUILayout.Button("위(+1.2m)", GUILayout.Height(24))) ExtrudePlatform(new Vector3(0f, _stepClimbHeight, 3.2f));
        if (GUILayout.Button("아래(-1.4m)", GUILayout.Height(24))) ExtrudePlatform(new Vector3(0f, -_stepDescendHeight, 3.4f));
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("좌(90°)", GUILayout.Height(24))) ExtrudePlatform(new Vector3(-_stepForwardDistance, 0f, 0f));
        if (GUILayout.Button("우(90°)", GUILayout.Height(24))) ExtrudePlatform(new Vector3(_stepForwardDistance, 0f, 0f));
        if (GUILayout.Button("카드갭", GUILayout.Height(24))) ExtrudePlatform(new Vector3(0f, 0.4f, _puzzleGapDistance));
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("복제", GUILayout.Height(22))) DuplicateSelectedPlatform();
        GUI.backgroundColor = new Color(1.0f, 0.5f, 0.5f);
        if (GUILayout.Button("삭제", GUILayout.Height(22)))
        {
            Undo.DestroyObjectImmediate(selected);
        }
        GUI.backgroundColor = Color.white;
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
        Handles.EndGUI();
    }

    /// <summary>
    /// Shift + 마우스 좌클릭 시 실시간 프리뷰 및 지면 스냅 배치
    /// </summary>
    private void HandleClickToPlaceMode(SceneView sceneView, Event e)
    {
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
        {
            _clickToPlaceMode = false;
            e.Use();
            Repaint();
            sceneView.Repaint();
            return;
        }

        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        Vector3 targetPoint;

        if (Physics.Raycast(ray, out RaycastHit hit, 500f))
        {
            targetPoint = hit.point;
        }
        else
        {
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            if (groundPlane.Raycast(ray, out float enter)) targetPoint = ray.GetPoint(enter);
            else targetPoint = ray.GetPoint(20f);
        }

        if (_gridSnap > 0.05f)
        {
            targetPoint.x = Mathf.Round(targetPoint.x / _gridSnap) * _gridSnap;
            targetPoint.z = Mathf.Round(targetPoint.z / _gridSnap) * _gridSnap;
        }

        Vector3 previewCenter = targetPoint + Vector3.up * (_customScale.y * 0.5f);

        Handles.color = new Color(1.0f, 0.9f, 0.2f, 0.8f);
        Handles.DrawWireCube(previewCenter, _customScale);
        Handles.color = new Color(1.0f, 0.9f, 0.2f, 0.15f);
        Handles.CubeHandleCap(0, previewCenter, Quaternion.identity, 1.0f, EventType.Repaint);

        Handles.Label(previewCenter + Vector3.up * (_customScale.y * 0.5f + 0.6f),
            $"[Shift + Click] 발판 배치 ({_customScale.x:F1}x{_customScale.y:F1}x{_customScale.z:F1})",
            EditorStyles.boldLabel);

        if (e.type == EventType.MouseDown && e.button == 0 && e.shift)
        {
            SpawnPlatformAt(previewCenter, _customScale, _selectedPreset, _platformColor);
            e.Use();
        }

        sceneView.Repaint();
    }

    // =========================================================================
    // 9. 핵심 스폰 및 연속 빌드 로직
    // =========================================================================

    public GameObject SpawnPlatformAt(Vector3 worldPosition, Vector3 scale, PlatformPresetType preset, Color color)
    {
        string prefabName = GetPrefabNameForPreset(preset);
        string prefabPath = $"{PREFAB_DIR}/{prefabName}.prefab";

        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        GameObject instance;

        if (prefabAsset != null)
        {
            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset);
        }
        else
        {
            instance = CreatePlatformPrimitive(prefabName, preset);
        }

        instance.transform.position = worldPosition;
        instance.transform.localScale = scale;

        // 현재 스테이지 그룹에 소속시킴
        Transform stageGroup = GetOrCreateStageGroup(_currentStage);
        instance.transform.SetParent(stageGroup, true);

        var puzzle = instance.GetComponent<PuzzleInteractableObject>();
        if (puzzle != null)
        {
            puzzle.normalColor = color;
            puzzle.floatHeight = _defaultFloatHeight;
            puzzle.rotateSpeed = _defaultRotateSpeed;
            puzzle.playerBounceForce = _defaultBounceForce;
            puzzle.playerSuperBounceForce = _defaultBounceForce * 1.6f;
            puzzle.teleportOffset = _defaultTeleportOffset;
            puzzle.conveyorDirection = _defaultConveyorDirection;
            puzzle.scaleMultiplier = new Vector3(2.5f, 1.0f, 2.5f);
            puzzle.ResetPlatformVisual();
        }

        Undo.RegisterCreatedObjectUndo(instance, "Place JumpMap Platform");
        Selection.activeGameObject = instance;

        Debug.Log($"<color=#66FF66>[발판 배치 완료]</color> '{instance.name}' (스테이지: {_currentStage}, 크기: {scale.x:F1}x{scale.y:F1}x{scale.z:F1}) at {worldPosition}");
        return instance;
    }

    private void ExtrudePlatform(Vector3 offset)
    {
        var selected = Selection.activeGameObject;
        Vector3 basePos;

        if (selected != null)
        {
            basePos = selected.transform.position;
        }
        else
        {
            // 선택된 발판이 없으면 현재 스테이지 시작 광장 또는 원점 기준
            var stageGroup = GetOrCreateStageGroup(_currentStage);
            basePos = stageGroup.childCount > 0 ? stageGroup.GetChild(stageGroup.childCount - 1).position : Vector3.zero;
        }

        Vector3 nextPos = basePos + offset;
        SpawnPlatformAt(nextPos, _customScale, _selectedPreset, _platformColor);
    }

    private void DuplicateSelectedPlatform()
    {
        var selected = Selection.activeGameObject;
        if (selected == null) return;

        GameObject copy = Instantiate(selected);
        copy.name = selected.name + "_Copy";
        copy.transform.position = selected.transform.position + new Vector3(0.5f, 0f, 0.5f);
        copy.transform.localScale = selected.transform.localScale;
        copy.transform.SetParent(selected.transform.parent, true);

        Undo.RegisterCreatedObjectUndo(copy, "Duplicate Platform");
        Selection.activeGameObject = copy;
    }

    private void FillSteppingStonesBetween(GameObject p1, GameObject p2, int count, float arcHeight)
    {
        if (p1 == null || p2 == null || count <= 0) return;

        Vector3 start = p1.transform.position;
        Vector3 end = p2.transform.position;
        Transform parentGroup = p1.transform.parent != null ? p1.transform.parent : GetOrCreateStageGroup(_currentStage);

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Fill Stepping Stones");

        for (int i = 1; i <= count; i++)
        {
            float t = (float)i / (count + 1);
            Vector3 pos = Vector3.Lerp(start, end, t);
            pos.y += Mathf.Sin(t * Mathf.PI) * arcHeight;

            GameObject stone = CreatePlatformPrimitive($"StepStone_Fill_{i}", PlatformPresetType.StepStone);
            stone.transform.position = pos;
            stone.transform.localScale = new Vector3(2.0f, 0.6f, 2.0f);
            stone.transform.SetParent(parentGroup, true);

            var puzzle = stone.GetComponent<PuzzleInteractableObject>();
            if (puzzle != null)
            {
                puzzle.normalColor = new Color(0.95f, 0.85f, 0.4f);
                puzzle.ResetPlatformVisual();
            }

            Undo.RegisterCreatedObjectUndo(stone, "Spawn Stepping Stone");
        }

        Debug.Log($"<color=yellow>[징검다리 자동 연결 완료]</color> '{p1.name}'과 '{p2.name}' 사이에 {count}개의 디딤돌이 균등 배치되었습니다.");
    }

    private void SpawnInFrontOfSceneCamera()
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null) return;

        Camera cam = view.camera;
        Vector3 spawnPos = cam.transform.position + cam.transform.forward * 8.0f;
        spawnPos.y = Mathf.Max(0.5f, spawnPos.y);

        SpawnPlatformAt(spawnPos, _customScale, _selectedPreset, _platformColor);
    }

    // =========================================================================
    // 10. 스테이지 스타터 템플릿 일괄 생성
    // =========================================================================

    private void CreateStageStarterTemplate(int stageIndex, Vector3? customStartPos = null)
    {
        Transform group = GetOrCreateStageGroup(stageIndex);

        if (group.childCount > 0)
        {
            if (!EditorUtility.DisplayDialog("스타터 템플릿 생성",
                $"스테이지 {stageIndex} 그룹에 이미 {group.childCount}개의 발판이 있습니다.\n기존 발판에 추가로 시작 광장과 골 제단을 생성하시겠습니까?",
                "생성", "취소"))
            {
                return;
            }
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName($"Create Stage {stageIndex} Starter");

        // 기준 시작 오프셋 (스테이지마다 옆으로 70m씩 분리 배치하여 서로 겹치지 않음!)
        Vector3 startPos = customStartPos.HasValue ? customStartPos.Value : new Vector3((stageIndex - 1) * 70.0f, 0f, 0f);

        // 1. 시작 광장 (Start Plaza)
        GameObject startPlaza = CreatePlatformPrimitive($"Stage_{stageIndex}_Plat_Start", PlatformPresetType.WidePlaza);
        startPlaza.transform.position = startPos;
        startPlaza.transform.localScale = new Vector3(6.5f, 1.0f, 6.5f);
        startPlaza.transform.SetParent(group, true);
        var pStart = startPlaza.GetComponent<PuzzleInteractableObject>();
        if (pStart != null)
        {
            pStart.normalColor = new Color(0.85f, 0.85f, 0.9f);
            pStart.ResetPlatformVisual();
        }
        Undo.RegisterCreatedObjectUndo(startPlaza, "Create Start Plaza");

        // 2. 골 제단 (Goal Altar) - 전방 34m, 높이 +7.5m
        Vector3 goalPos = startPos + new Vector3(8.0f, 7.5f, 34.0f);
        GameObject goalAltar = CreatePlatformPrimitive($"Stage_{stageIndex}_Plat_Goal", PlatformPresetType.WidePlaza);
        goalAltar.transform.position = goalPos;
        goalAltar.transform.localScale = new Vector3(6.0f, 1.2f, 6.0f);
        goalAltar.transform.SetParent(group, true);
        var pGoal = goalAltar.GetComponent<PuzzleInteractableObject>();
        if (pGoal != null)
        {
            pGoal.normalColor = new Color(1.0f, 0.85f, 0.2f);
            pGoal.ResetPlatformVisual();
        }

        // 골 제단에 HJumpMapGoal 트리거 자동 생성
        GameObject goalTrigger = new GameObject("GoalTrigger");
        goalTrigger.transform.SetParent(goalAltar.transform, false);
        goalTrigger.transform.localPosition = new Vector3(0f, 1.2f, 0f);
        var boxCol = goalTrigger.AddComponent<BoxCollider>();
        boxCol.isTrigger = true;
        boxCol.size = new Vector3(4.0f, 2.0f, 4.0f);
        goalTrigger.AddComponent<HJumpMapGoal>();

        Undo.RegisterCreatedObjectUndo(goalAltar, "Create Goal Altar");

        // 3. 시작 광장 앞 첫 번째 디딤돌
        Vector3 firstStepPos = startPos + new Vector3(0f, 0.6f, 5.0f);
        GameObject step1 = CreatePlatformPrimitive($"Stage_{stageIndex}_Step_1", PlatformPresetType.BasicPlatform);
        step1.transform.position = firstStepPos;
        step1.transform.localScale = new Vector3(3.5f, 0.8f, 2.5f);
        step1.transform.SetParent(group, true);
        Undo.RegisterCreatedObjectUndo(step1, "Create First Step");

        // DB에 스폰 위치 동기화
        EnsureStageDatabase();
        var stage = _stageDatabase.GetStageByNumber(stageIndex);
        if (stage != null)
        {
            stage.spawnPosition = startPos + Vector3.up * 1.0f;
            EditorUtility.SetDirty(_stageDatabase);
            AssetDatabase.SaveAssets();
        }

        Selection.activeGameObject = step1;
        SceneView.lastActiveSceneView?.FrameSelected();

        Debug.Log($"<color=lime>[스테이지 {stageIndex} 스타터 템플릿 생성 완료!]</color> 시작 광장({startPos}) 및 골 제단({goalPos})이 준비되었습니다. 이제 방향키로 코스를 이어붙이세요!");
    }

    private void SelectStagePlatforms(int stageIndex)
    {
        var group = GameObject.Find(GetStageGroupName(stageIndex));
        if (group == null)
        {
            EditorUtility.DisplayDialog("안내", $"스테이지 {stageIndex} 그룹이 씬에 존재하지 않습니다.", "확인");
            return;
        }

        var children = new List<GameObject>();
        for (int i = 0; i < group.transform.childCount; i++)
        {
            children.Add(group.transform.GetChild(i).gameObject);
        }
        Selection.objects = children.ToArray();
    }

    private void FocusStageStart(int stageIndex)
    {
        var group = GameObject.Find(GetStageGroupName(stageIndex));
        if (group != null)
        {
            for (int i = 0; i < group.transform.childCount; i++)
            {
                var child = group.transform.GetChild(i);
                if (child.name.Contains("Start"))
                {
                    Selection.activeGameObject = child.gameObject;
                    SceneView.lastActiveSceneView?.FrameSelected();
                    return;
                }
            }
        }

        EnsureStageDatabase();
        var stage = _stageDatabase.GetStageByNumber(stageIndex);
        if (stage != null && SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.pivot = stage.spawnPosition;
            SceneView.lastActiveSceneView.size = 10f;
            SceneView.lastActiveSceneView.Repaint();
            return;
        }

        EditorUtility.DisplayDialog("안내", $"스테이지 {stageIndex}의 시작 발판을 찾을 수 없습니다.", "확인");
    }

    private void FocusStageGoal(int stageIndex)
    {
        var group = GameObject.Find(GetStageGroupName(stageIndex));
        if (group != null)
        {
            for (int i = 0; i < group.transform.childCount; i++)
            {
                var child = group.transform.GetChild(i);
                if (child.name.Contains("Goal"))
                {
                    Selection.activeGameObject = child.gameObject;
                    SceneView.lastActiveSceneView?.FrameSelected();
                    return;
                }
            }
        }
        EditorUtility.DisplayDialog("안내", $"스테이지 {stageIndex}의 골(Goal) 발판을 찾을 수 없습니다.", "확인");
    }

    private static string GetStageGroupName(int stageIndex) => $"[Stage_{stageIndex}_Platforms]";

    private static Transform GetOrCreateStageGroup(int stageIndex)
    {
        string groupName = GetStageGroupName(stageIndex);
        var groupObj = GameObject.Find(groupName);
        if (groupObj == null)
        {
            groupObj = new GameObject(groupName);
            Undo.RegisterCreatedObjectUndo(groupObj, "Create Stage Platform Group");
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

    public static void GenerateAllPlatformPrefabs()
    {
        EnsurePrefabDirectory();
        Material platformMat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);

        CreateAndSavePrefab("PF_Platform_Basic", new Vector3(4.0f, 0.8f, 2.8f), new Color(0.9f, 0.9f, 0.95f), platformMat, PlatformPresetType.BasicPlatform);
        CreateAndSavePrefab("PF_Platform_StepStone", new Vector3(2.0f, 0.6f, 2.0f), new Color(0.95f, 0.85f, 0.4f), platformMat, PlatformPresetType.StepStone);
        CreateAndSavePrefab("PF_Platform_LongBridge", new Vector3(1.5f, 0.6f, 6.5f), new Color(0.4f, 0.75f, 1.0f), platformMat, PlatformPresetType.LongBridge);
        CreateAndSavePrefab("PF_Platform_WidePlaza", new Vector3(6.5f, 1.0f, 6.5f), new Color(0.85f, 0.85f, 0.9f), platformMat, PlatformPresetType.WidePlaza);
        CreateAndSavePrefab("PF_Platform_PillarTower", new Vector3(3.2f, 5.5f, 3.2f), new Color(0.6f, 0.6f, 0.7f), platformMat, PlatformPresetType.PillarTower);
        CreateAndSavePrefab("PF_Platform_FloatingIsland", new Vector3(3.0f, 0.6f, 3.0f), new Color(0.85f, 0.45f, 0.95f), platformMat, PlatformPresetType.FloatingIsland);
        CreateAndSavePrefab("PF_Platform_RoundStone", new Vector3(2.6f, 0.5f, 2.6f), new Color(0.5f, 0.9f, 0.7f), platformMat, PlatformPresetType.RoundStone);
        CreateAndSavePrefab("PF_Platform_NarrowBeam", new Vector3(0.9f, 0.5f, 7.0f), new Color(0.95f, 0.6f, 0.4f), platformMat, PlatformPresetType.NarrowBeam);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("완료", "8종의 점프맵 퍼즐 발판 프리팹이 성공적으로 갱신되었습니다!\n경로: " + PREFAB_DIR, "확인");
    }

    private static void CreateAndSavePrefab(string name, Vector3 scale, Color color, Material mat, PlatformPresetType preset)
    {
        GameObject tempObj = CreatePlatformPrimitive(name, preset);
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
            puzzle.ResetPlatformVisual();
        }

        string savePath = $"{PREFAB_DIR}/{name}.prefab";
        PrefabUtility.SaveAsPrefabAsset(tempObj, savePath);
        DestroyImmediate(tempObj);
    }

    private static GameObject CreatePlatformPrimitive(string name, PlatformPresetType preset)
    {
        PrimitiveType primitiveType = (preset == PlatformPresetType.RoundStone) ? PrimitiveType.Cylinder : PrimitiveType.Cube;
        GameObject obj = GameObject.CreatePrimitive(primitiveType);
        obj.name = name;

        var puzzle = obj.AddComponent<PuzzleInteractableObject>();
        puzzle.startWithTrait = false;

        return obj;
    }
}
#endif
