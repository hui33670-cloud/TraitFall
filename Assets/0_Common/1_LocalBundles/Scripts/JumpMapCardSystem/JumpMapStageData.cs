using System;
using System.Collections.Generic;
using UnityEngine;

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
        );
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
        );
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
            stageGroupName = data.stageGroupName
        };
    }
}
