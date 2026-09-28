using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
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
}

/// <summary>
/// 전체 스테이지 목록 및 스테이지별 3개 패시브 구성을 저장하는 ScriptableObject 데이터베이스.
/// 런타임에는 Resources.Load로 자동 로드되며, 에디터 툴을 통해 실시간 편집 및 확장이 가능합니다.
/// </summary>
[CreateAssetMenu(fileName = "JumpMapStageDatabase", menuName = "TraitFall/JumpMap Stage Database")]
public class JumpMapStageDatabase : ScriptableObject
{
    public const string RESOURCE_NAME = "JumpMapStageDatabase";
    public const string ASSET_PATH = "Assets/Resources/JumpMapStageDatabase.asset";

    public List<JumpMapStageData> stages = new List<JumpMapStageData>();
    public int activeStageIndex = 0; // 0-indexed

    /// <summary>
    /// 스테이지 데이터베이스 에셋을 로드하거나 없을 경우 기본 3개 스테이지로 자동 생성합니다.
    /// </summary>
    public static JumpMapStageDatabase LoadOrCreateDatabase()
    {
        var db = Resources.Load<JumpMapStageDatabase>(RESOURCE_NAME);
        if (db != null && db.stages != null && db.stages.Count > 0)
        {
            return db;
        }

#if UNITY_EDITOR
        db = AssetDatabase.LoadAssetAtPath<JumpMapStageDatabase>(ASSET_PATH);
        if (db != null && db.stages != null && db.stages.Count > 0)
        {
            return db;
        }

        if (db == null)
        {
            db = CreateInstance<JumpMapStageDatabase>();
            string dir = Path.GetDirectoryName(ASSET_PATH);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            AssetDatabase.CreateAsset(db, ASSET_PATH);
        }

        db.PopulateDefaultStages();
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return db;
#else
        if (db == null)
        {
            db = CreateInstance<JumpMapStageDatabase>();
            db.PopulateDefaultStages();
        }
        return db;
#endif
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
        if (stages == null || stages.Count == 0) return null;
        return stages.Find(s => s.stageNumber == stageNumber);
    }

    public JumpMapStageData GetCurrentActiveStage()
    {
        if (stages == null || stages.Count == 0)
        {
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
            if (!File.Exists(JumpMapStageDatabase.ASSET_PATH))
            {
                JumpMapStageDatabase.LoadOrCreateDatabase();
            }
        };
    }
}
#endif

