using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 퍼즐 오브젝트에 부여하는 카드 능력(Trait) 유형
/// </summary>
public enum E_CardEffect
{
    Jump,           // 점프/바운스: 블록이 점프하거나 밟은 대상을 높이 튕겨줌
    Move,           // (미사용) 과거 이동 카드 — 항상 움직이는 블록(HMovingBlock)으로 대체되어 카드로는 더 이상 부여 불가.
                    // 기존 직렬화 데이터의 ordinal이 밀리지 않도록 자리만 보존
    Scale,          // 크기 확장: 블록의 크기가 커져 다리를 형성
    Float,          // 부유 상승: 블록이 공중으로 떠올라 엘리베이터가 됨
    SuperBounce,    // 슈퍼 바운스: 블록을 밟으면 엄청난 높이로 로켓 점프
    Rotate,         // 회전 플랫폼: 360도 회전하며 타이밍 다리 형성
    Conveyor,       // 가속 부스터: 밟으면 전방으로 쏜살같이 밀어냄
    Teleport,       // 워프 포탈: 밟는 순간 앞쪽 발판으로 공간이동
    Catapult,       // 대각 발사대: 45도 포물선 탄도로 전방 상공을 향해 시원하게 도약
    Checkpoint,     // 세이브 캠프: 밟는 순간 임시 리스폰 지점으로 등록 (낙하 시 여기서 부활)
    Magnet,         // 마그넷 필드: 발판 주변 허공의 플레이어를 중심 상단으로 끌어당김
    Bridge,         // 도미노 브릿지: 다음 발판 방향으로 3개의 디딤돌을 순차 생성
    Updraft,        // 상승 기류: 발판 위로 바람 기둥을 뿜어내어 부드러운 활공/체공 부여
    SafetyNet,      // 세이프티 네트: 발판 아래에 거대 안전망을 설치하여 1회 추락 방지
    DoubleJump,     // (호환성)
    Dash,           // (호환성)
    SuperJump,      // (호환성)
    CreatePlatform, // (호환성)
    LowGravity,     // (호환성)
    SlowMovingBlock, // 감속: 항상 움직이는 블록(HMovingBlock) 전용 — 이동 속도를 늦춤. 다른 발판에는 적용 불가
}

/// <summary>
/// 점프맵 카드 데이터
/// </summary>
[Serializable]
public class CardData
{
    public string cardId;
    public string cardName;
    public string description;
    public ChoiceRarity rarity;
    public Sprite icon;
    public E_CardEffect effectType;
    public int maxUses = 1;         // 스테이지당 최대 사용 횟수 (무조건 1회 사용)
    public float cooldown = 0.5f;   // 쿨다운(초)

    public CardData(string cardId, string cardName, string description, E_CardEffect effectType,
        ChoiceRarity rarity = ChoiceRarity.Common, int maxUses = 1, float cooldown = 0.5f, Sprite icon = null)
    {
        this.cardId = cardId;
        this.cardName = cardName;
        this.description = description;
        this.effectType = effectType;
        this.rarity = rarity;
        this.maxUses = maxUses;
        this.cooldown = cooldown;
        this.icon = icon;
    }

    /// <summary>
    /// 점프맵 퍼즐용 기본 카드 풀 프리셋 반환 (총 8종, 모두 1회용)
    /// </summary>
    public static List<CardData> GetDefaultCardPool()
    {
        return new List<CardData>
        {
            new CardData(
                "Jump",
                "점프 특성",
                "블록이 위아래로 통통 뛰며, 밟았을 때 위로 튕겨줍니다.",
                E_CardEffect.Jump,
                ChoiceRarity.Common,
                maxUses: 1,
                cooldown: 0.5f
            ),
            new CardData(
                "SlowDown",
                "감속 특성",
                "항상 움직이는 블록의 이동 속도를 늦춥니다. (이동 블록 전용)",
                E_CardEffect.SlowMovingBlock,
                ChoiceRarity.Rare,
                maxUses: 1,
                cooldown: 0.5f
            ),
            new CardData(
                "Scale",
                "확장 특성",
                "블록 크기가 2.5배 커져 넓은 다리가 됩니다.",
                E_CardEffect.Scale,
                ChoiceRarity.Rare,
                maxUses: 1,
                cooldown: 0.5f
            ),
            new CardData(
                "Rotate",
                "회전 특성",
                "블록이 360도 회전하는 회전 플랫폼 다리가 됩니다.",
                E_CardEffect.Rotate,
                ChoiceRarity.Rare,
                maxUses: 1,
                cooldown: 0.5f
            ),
            new CardData(
                "Conveyor",
                "부스터 특성",
                "블록 위에 서면 전방으로 강하게 밀어내어 먼 거리를 도약합니다.",
                E_CardEffect.Conveyor,
                ChoiceRarity.Epic,
                maxUses: 1,
                cooldown: 0.5f
            ),
            new CardData(
                "Float",
                "부유 특성",
                "블록이 공중으로 서서히 떠오르는 엘리베이터가 됩니다.",
                E_CardEffect.Float,
                ChoiceRarity.Epic,
                maxUses: 1,
                cooldown: 0.5f
            ),
            new CardData(
                "Teleport",
                "워프 포탈",
                "밟는 순간 플레이어를 전방의 다음 발판으로 즉시 순간이동시킵니다.",
                E_CardEffect.Teleport,
                ChoiceRarity.Legendary,
                maxUses: 1,
                cooldown: 0.5f
            ),
            new CardData(
                "SuperBounce",
                "슈퍼 바운스",
                "밟는 순간 초강력 로켓 점프로 높은 절벽을 뛰어넘습니다.",
                E_CardEffect.SuperBounce,
                ChoiceRarity.Legendary,
                maxUses: 1,
                cooldown: 0.5f
            ),
            new CardData(
                "Catapult",
                "대각 발사대",
                "밟는 순간 45도 각도로 전방 상공을 향해 시원하게 포탄처럼 발사합니다.",
                E_CardEffect.Catapult,
                ChoiceRarity.Rare,
                maxUses: 1,
                cooldown: 0.5f
            ),
            new CardData(
                "Magnet",
                "마그넷 필드",
                "발판 주변 허공에서 떨어지는 플레이어를 발판 중심 상단으로 자석처럼 끌어당깁니다.",
                E_CardEffect.Magnet,
                ChoiceRarity.Rare,
                maxUses: 1,
                cooldown: 0.5f
            ),
            new CardData(
                "Bridge",
                "도미노 브릿지",
                "다음 발판 방향으로 3개의 디딤돌 징검다리를 순차 생성하여 간격을 연결합니다.",
                E_CardEffect.Bridge,
                ChoiceRarity.Epic,
                maxUses: 1,
                cooldown: 0.5f
            ),
            new CardData(
                "Updraft",
                "상승 기류",
                "발판 상공에 부드러운 바람 기둥을 뿜어내어 공중 활공 및 안전 착지를 돕습니다.",
                E_CardEffect.Updraft,
                ChoiceRarity.Rare,
                maxUses: 1,
                cooldown: 0.5f
            )
        };
    }

    /// <summary>
    /// 지정된 특성 효과에 해당하는 CardData 인스턴스를 생성하여 반환합니다.
    /// </summary>
    public static CardData CreateCard(E_CardEffect effect)
    {
        switch (effect)
        {
            case E_CardEffect.Jump:
                return new CardData("Jump", "점프 특성", "블록이 위아래로 통통 뛰며, 밟았을 때 위로 튕겨줍니다.", E_CardEffect.Jump, ChoiceRarity.Common);
            case E_CardEffect.Scale:
                return new CardData("Scale", "확장 특성", "블록 크기가 2.5배 커져 넓은 다리가 됩니다.", E_CardEffect.Scale, ChoiceRarity.Rare);
            case E_CardEffect.Rotate:
                return new CardData("Rotate", "회전 특성", "블록이 360도 회전하는 회전 플랫폼 다리가 됩니다.", E_CardEffect.Rotate, ChoiceRarity.Rare);
            case E_CardEffect.Conveyor:
                return new CardData("Conveyor", "부스터 특성", "블록 위에 서면 전방으로 강하게 밀어내어 먼 거리를 도약합니다.", E_CardEffect.Conveyor, ChoiceRarity.Epic);
            case E_CardEffect.Float:
                return new CardData("Float", "부유 특성", "블록이 공중으로 서서히 떠오르는 엘리베이터가 됩니다.", E_CardEffect.Float, ChoiceRarity.Epic);
            case E_CardEffect.Teleport:
                return new CardData("Teleport", "워프 포탈", "밟는 순간 플레이어를 전방의 다음 발판으로 즉시 순간이동시킵니다.", E_CardEffect.Teleport, ChoiceRarity.Legendary);
            case E_CardEffect.SuperBounce:
                return new CardData("SuperBounce", "슈퍼 바운스", "밟는 순간 초강력 로켓 점프로 높은 절벽을 뛰어넘습니다.", E_CardEffect.SuperBounce, ChoiceRarity.Legendary);
            case E_CardEffect.Catapult:
                return new CardData("Catapult", "대각 발사대", "밟는 순간 45도 각도로 전방 상공을 향해 시원하게 포탄처럼 발사합니다.", E_CardEffect.Catapult, ChoiceRarity.Rare);
            case E_CardEffect.Magnet:
                return new CardData("Magnet", "마그넷 필드", "발판 주변 허공에서 떨어지는 플레이어를 발판 중심 상단으로 끌어당깁니다.", E_CardEffect.Magnet, ChoiceRarity.Rare);
            case E_CardEffect.Bridge:
                return new CardData("Bridge", "도미노 브릿지", "다음 발판 방향으로 3개의 디딤돌 징검다리를 순차 생성하여 간격을 연결합니다.", E_CardEffect.Bridge, ChoiceRarity.Epic);
            case E_CardEffect.Updraft:
                return new CardData("Updraft", "상승 기류", "발판 상공에 부드러운 바람 기둥을 뿜어내어 공중 활공 및 안전 착지를 돕습니다.", E_CardEffect.Updraft, ChoiceRarity.Rare);
            case E_CardEffect.SafetyNet:
                return new CardData("SafetyNet", "세이프티 네트", "발판 아래에 거대 안전망을 설치하여 1회 추락을 방지합니다.", E_CardEffect.SafetyNet, ChoiceRarity.Epic);
            case E_CardEffect.SlowMovingBlock:
                return new CardData("SlowDown", "감속 특성", "항상 움직이는 블록의 이동 속도를 늦춥니다.", E_CardEffect.SlowMovingBlock, ChoiceRarity.Rare);
            default:
                return new CardData("Jump", "점프 특성", "블록이 위아래로 통통 뛰며, 밟았을 때 위로 튕겨줍니다.", E_CardEffect.Jump, ChoiceRarity.Common);
        }
    }
}
