using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
#endif

/// <summary>
/// 전체 스테이지 목록 및 스테이지별 3개 패시브 구성을 관리하는 데이터베이스.
/// Resources/JumpMapStageData.json 파일에서 로드/저장되며, 에디터 및 런타임에서 유연하게 사용됩니다.
/// </summary>
[CreateAssetMenu(fileName = "JumpMapStageDatabase", menuName = "TraitFall/JumpMap Stage Database")]
public class JumpMapStageDatabase : ScriptableObject
{
    public const string RESOURCE_JSON_NAME = "JumpMapStageData";
    public const string JSON_FILE_PATH = "Assets/Resources/JumpMapStageData.json";
    public const string RESOURCE_ASSET_NAME = "JumpMapStageDatabase";
    public const string ASSET_PATH = "Assets/Resources/JumpMapStageDatabase.asset";

    public List<JumpMapStageData> stages = new List<JumpMapStageData>();
    public int activeStageIndex = 0; // 0-indexed

    /// <summary>
    /// Resources/JumpMapStageData.json 파일에서 스테이지 목록을 로드하여 본 인스턴스에 적용합니다.
    /// </summary>
    public bool LoadFromJson()
    {
        var textAsset = Resources.Load<TextAsset>(RESOURCE_JSON_NAME);
        string jsonText = null;

        if (textAsset != null && !string.IsNullOrEmpty(textAsset.text))
        {
            jsonText = textAsset.text;
        }
#if UNITY_EDITOR
        else if (File.Exists(JSON_FILE_PATH))
        {
            jsonText = File.ReadAllText(JSON_FILE_PATH);
        }
#endif

        if (!string.IsNullOrEmpty(jsonText))
        {
            try
            {
                var parsed = JsonUtility.FromJson<JumpMapStageDataWrapper>(jsonText);
                if (parsed != null && parsed.stages != null && parsed.stages.Count > 0)
                {
                    if (stages == null) stages = new List<JumpMapStageData>();
                    stages.Clear();
                    foreach (var item in parsed.stages)
                    {
                        if (item != null)
                        {
                            stages.Add(item.ToStageData());
                        }
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[JumpMapStageDatabase] JSON 파싱 실패: {ex.Message}");
            }
        }

        return false;
    }

    /// <summary>
    /// 현재 스테이지 목록을 Assets/Resources/JumpMapStageData.json 파일로 저장합니다. (에디터 전용)
    /// </summary>
    public void SaveToJson()
    {
#if UNITY_EDITOR
        try
        {
            var wrapper = new JumpMapStageDataWrapper();
            if (stages != null)
            {
                foreach (var s in stages)
                {
                    if (s != null)
                        wrapper.stages.Add(JumpMapStageDataJsonItem.FromStageData(s));
                }
            }

            string json = JsonUtility.ToJson(wrapper, true);
            string dir = Path.GetDirectoryName(JSON_FILE_PATH);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(JSON_FILE_PATH, json);
            AssetDatabase.Refresh();
            Debug.Log($"<color=cyan>[JumpMapStageDatabase]</color> {JSON_FILE_PATH} 에 저장 완료 (총 {wrapper.stages.Count}개 스테이지)");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[JumpMapStageDatabase] JSON 저장 실패: {ex.Message}");
        }
#endif
    }

    /// <summary>
    /// 스테이지 데이터베이스를 로드하거나 없을 경우 JSON 파일 또는 기본값으로 생성합니다.
    /// </summary>
    public static JumpMapStageDatabase LoadOrCreateDatabase()
    {
        var db = Resources.Load<JumpMapStageDatabase>(RESOURCE_ASSET_NAME);
#if UNITY_EDITOR
        if (db == null)
        {
            db = AssetDatabase.LoadAssetAtPath<JumpMapStageDatabase>(ASSET_PATH);
        }
#endif

        if (db == null)
        {
            db = CreateInstance<JumpMapStageDatabase>();
#if UNITY_EDITOR
            string dir = Path.GetDirectoryName(ASSET_PATH);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            AssetDatabase.CreateAsset(db, ASSET_PATH);
#endif
        }

        // 우선 JSON 파일에서 데이터 로드 시도
        bool loadedFromJson = db.LoadFromJson();

        // JSON 로드 실패 시 기존 stages가 비어있으면 기본값 생성
        if (!loadedFromJson && (db.stages == null || db.stages.Count == 0))
        {
            db.PopulateDefaultStages();
#if UNITY_EDITOR
            db.SaveToJson();
#endif
        }

#if UNITY_EDITOR
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssets();
#endif
        return db;
    }

    /// <summary>
    /// 기본 스테이지 1, 2, 3 구성 생성
    /// </summary>
    public void PopulateDefaultStages()
    {
        if (stages == null) stages = new List<JumpMapStageData>();
        stages.Clear();

        stages.Add(new JumpMapStageData(
            1,
            "스테이지 1",
            "점프, 부스터, 슈퍼바운스를 활용해 장애물을 돌파하세요!",
            new Vector3(0f, 1f, 0f),
            E_CardEffect.Jump,
            E_CardEffect.Conveyor,
            E_CardEffect.SuperBounce,
            "[Stage_1_Platforms]"
        ));

        stages.Add(new JumpMapStageData(
            2,
            "스테이지 2",
            "워프 포탈과 도미노 브릿지, 확장 발판으로 먼 거리를 건너세요!",
            new Vector3(70f, 1f, 0f),
            E_CardEffect.Teleport,
            E_CardEffect.Bridge,
            E_CardEffect.Scale,
            "[Stage_2_Platforms]"
        ));

        stages.Add(new JumpMapStageData(
            3,
            "스테이지 3",
            "공중 부유 엘리베이터와 대각 발사대, 상승 기류로 정상을 정복하세요!",
            new Vector3(140f, 1f, 0f),
            E_CardEffect.Float,
            E_CardEffect.Catapult,
            E_CardEffect.Updraft,
            "[Stage_3_Platforms]"
        ));

        activeStageIndex = 0;
    }

    public JumpMapStageData GetStageByNumber(int stageNumber)
    {
        if (stages == null || stages.Count == 0)
        {
            LoadFromJson();
        }
        if (stages == null || stages.Count == 0) return null;
        return stages.Find(s => s.stageNumber == stageNumber);
    }

    public JumpMapStageData GetCurrentActiveStage()
    {
        if (stages == null || stages.Count == 0)
        {
            LoadFromJson();
            if (stages == null || stages.Count == 0)
                PopulateDefaultStages();
        }

        int idx = Mathf.Clamp(activeStageIndex, 0, stages.Count - 1);
        return stages[idx];
    }

    public JumpMapStageData AddNewStage(Vector3 startPos)
    {
        if (stages == null) stages = new List<JumpMapStageData>();
        int newNumber = stages.Count + 1;

        var newStage = new JumpMapStageData(
            newNumber,
            $"스테이지 {newNumber}",
            $"새로운 스테이지 {newNumber}에 도전하세요!",
            startPos,
            E_CardEffect.Jump,
            E_CardEffect.Conveyor,
            E_CardEffect.Teleport,
            $"[Stage_{newNumber}_Platforms]"
        );

        stages.Add(newStage);
#if UNITY_EDITOR
        SaveToJson();
#endif
        return newStage;
    }

    public bool RemoveStage(int stageNumber)
    {
        if (stages == null || stages.Count <= 1) return false;
        int idx = stages.FindIndex(s => s.stageNumber == stageNumber);
        if (idx >= 0)
        {
            stages.RemoveAt(idx);
            // 스테이지 번호 재정렬
            for (int i = 0; i < stages.Count; i++)
            {
                stages[i].stageNumber = i + 1;
                if (stages[i].stageName.StartsWith("스테이지 "))
                    stages[i].stageName = $"스테이지 {i + 1}";
                stages[i].stageGroupName = $"[Stage_{i + 1}_Platforms]";
            }
            if (activeStageIndex >= stages.Count)
                activeStageIndex = stages.Count - 1;

#if UNITY_EDITOR
            SaveToJson();
#endif
            return true;
        }
        return false;
    }
}

#if UNITY_EDITOR
[InitializeOnLoad]
public static class JumpMapStageDatabaseInitializer
{
    static JumpMapStageDatabaseInitializer()
    {
        EditorApplication.delayCall += () =>
        {
            if (!File.Exists(JumpMapStageDatabase.JSON_FILE_PATH) || !File.Exists(JumpMapStageDatabase.ASSET_PATH))
            {
                JumpMapStageDatabase.LoadOrCreateDatabase();
            }
        };
    }
}
#endif



/// <summary>
/// 개별 점프맵 스테이지 설정 데이터.
/// 스테이지 번호, 이름, 시작 스폰 위치, 그리고 처음에 지급될 3개의 패시브 특성 카드를 관리합니다.
/// </summary>
[Serializable]
public class JumpMapStageData
{
    public int stageNumber = 1;
    public string stageName = "스테이지 1";
    public string stageSubtitle = "지급된 3종의 특성 패시브를 활용하여 골 지점에 도달하세요.";
    public Vector3 spawnPosition = new Vector3(0f, 1f, 0f);

    [Header("[지급 패시브 3종]")]
    public E_CardEffect passive1 = E_CardEffect.Jump;
    public E_CardEffect passive2 = E_CardEffect.Conveyor;
    public E_CardEffect passive3 = E_CardEffect.SuperBounce;

    [Header("[씬 그룹]")]
    public string stageGroupName = "[Stage_1_Platforms]";

    [Header("[클리어 기록]")]
    [Tooltip("이 시간(초) 이내에 클리어하면 세 번째 별을 얻습니다. 0 이하면 시간 별은 없습니다.")]
    public float parTime = 0f;

    public JumpMapStageData() { }

    public JumpMapStageData(int number, string name, string subtitle, Vector3 spawn, E_CardEffect p1, E_CardEffect p2, E_CardEffect p3, string groupName = null)
    {
        stageNumber = number;
        stageName = name;
        stageSubtitle = subtitle;
        spawnPosition = spawn;
        passive1 = p1;
        passive2 = p2;
        passive3 = p3;
        stageGroupName = !string.IsNullOrEmpty(groupName) ? groupName : $"[Stage_{number}_Platforms]";
    }

    /// <summary>
    /// 이 스테이지에 배정된 3종의 패시브 CardData 리스트를 생성하여 반환합니다.
    /// </summary>
    public List<CardData> CreatePassiveCards()
    {
        return new List<CardData>
        {
            CardData.CreateCard(passive1),
            CardData.CreateCard(passive2),
            CardData.CreateCard(passive3)
        };
    }

    public JumpMapStageData Clone()
    {
        return new JumpMapStageData(
            stageNumber,
            stageName,
            stageSubtitle,
            spawnPosition,
            passive1,
            passive2,
            passive3,
            stageGroupName
        ) { parTime = parTime };
    }
}

// =========================================================================
// JSON 직렬화/역직렬화 헬퍼
// =========================================================================
[Serializable]
public class JumpMapStageDataWrapper
{
    public List<JumpMapStageDataJsonItem> stages = new List<JumpMapStageDataJsonItem>();
}

[Serializable]
public class JumpMapStageDataJsonItem
{
    public int stageNumber = 1;
    public string stageName = "스테이지 1";
    public string stageSubtitle = "";
    public Vector3 spawnPosition = Vector3.zero;
    public string passive1 = "Jump";
    public string passive2 = "Conveyor";
    public string passive3 = "SuperBounce";
    public string stageGroupName = "[Stage_1_Platforms]";
    public float parTime = 0f;

    public JumpMapStageData ToStageData()
    {
        if (!Enum.TryParse(passive1, true, out E_CardEffect p1)) p1 = E_CardEffect.Jump;
        if (!Enum.TryParse(passive2, true, out E_CardEffect p2)) p2 = E_CardEffect.Conveyor;
        if (!Enum.TryParse(passive3, true, out E_CardEffect p3)) p3 = E_CardEffect.SuperBounce;

        return new JumpMapStageData(
            stageNumber,
            stageName,
            stageSubtitle,
            spawnPosition,
            p1,
            p2,
            p3,
            stageGroupName
        ) { parTime = parTime };
    }

    public static JumpMapStageDataJsonItem FromStageData(JumpMapStageData data)
    {
        return new JumpMapStageDataJsonItem
        {
            stageNumber = data.stageNumber,
            stageName = data.stageName,
            stageSubtitle = data.stageSubtitle,
            spawnPosition = data.spawnPosition,
            passive1 = data.passive1.ToString(),
            passive2 = data.passive2.ToString(),
            passive3 = data.passive3.ToString(),
            stageGroupName = data.stageGroupName,
            parTime = data.parTime
        };
    }
}
