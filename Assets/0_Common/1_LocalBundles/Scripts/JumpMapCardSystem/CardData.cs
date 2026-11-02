using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 퍼즐 오브젝트에 부여하는 카드 능력(Trait) 유형
/// </summary>
public enum E_CardEffect
{
    Jump,           // 점프/바운스: 블록이 점프하거나 밟은 대상을 높이 튕겨줌
    Move,           // (미사용) 과거 이동 카드 — 항상 움직이는 블록(HMovingBlock)으로 대체되어 카드로는 더 이상 부여 불가. 자리만 보존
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
    SlowMovingBlock, // 감속: 항상 움직이는 블록(HMovingBlock) 전용 — 이동 속도를 늦춤
}

/// <summary>
/// 점프맵 카드 데이터 (등급 체제 제거 — 모든 카드는 동일한 단일 등급으로 취급)
/// </summary>
[Serializable]
public class CardData
{
    public string cardId;
    public string cardName;
    public string description;
    public Sprite icon;
    public E_CardEffect effectType;
    public int maxUses = 1;         // 스테이지당 최대 사용 횟수 (기본 1회)
    public float cooldown = 0.5f;   // 쿨다운(초)

    /// <summary>
    /// 등급 체제 제거: 기존 UI와의 호환성을 위해 단일 기본 등급(Common) 반환
    /// </summary>
    public ChoiceRarity rarity => ChoiceRarity.Common;

    public CardData() { }

    public CardData(string cardId, string cardName, string description, E_CardEffect effectType,
        int maxUses = 1, float cooldown = 0.5f, Sprite icon = null)
    {
        this.cardId = cardId;
        this.cardName = cardName;
        this.description = description;
        this.effectType = effectType;
        this.maxUses = maxUses;
        this.cooldown = cooldown;
        this.icon = icon;
    }

    /// <summary>
    /// 기존 호환용 생성자 (rarity 인자 무시)
    /// </summary>
    public CardData(string cardId, string cardName, string description, E_CardEffect effectType,
        ChoiceRarity rarity, int maxUses = 1, float cooldown = 0.5f, Sprite icon = null)
        : this(cardId, cardName, description, effectType, maxUses, cooldown, icon)
    {
    }

    public CardData Clone()
    {
        return new CardData(cardId, cardName, description, effectType, maxUses, cooldown, icon);
    }

    // --- JSON 직렬화 / 역직렬화 헬퍼 ---
    [Serializable]
    public class CardDataJsonList
    {
        public List<CardDataJsonItem> cards = new List<CardDataJsonItem>();
    }

    [Serializable]
    public class CardDataJsonItem
    {
        public string cardId;
        public string cardName;
        public string description;
        public string effectType;
        public int maxUses = 1;
        public float cooldown = 0.5f;

        public CardData ToCardData()
        {
            if (!Enum.TryParse(effectType, true, out E_CardEffect parsedEffect))
            {
                parsedEffect = E_CardEffect.Jump;
            }

            return new CardData(
                cardId,
                cardName,
                description,
                parsedEffect,
                maxUses > 0 ? maxUses : 1,
                cooldown > 0f ? cooldown : 0.5f,
                LoadCardIcon(cardId)
            );
        }
    }

    private static readonly Dictionary<string, Sprite> _iconCache = new Dictionary<string, Sprite>();

    /// <summary>씬 전환 시 호출하여 에셋 캐시를 해제합니다.</summary>
    public static void ClearCache()
    {
        _iconCache.Clear();
        _cachedCardPool = null;
    }

    /// <summary>
    /// 카드 ID에 부합하는 일러스트 스프라이트를 Resources/UI/Cards에서 로드합니다. (O(1) 캐시)
    /// </summary>
    public static Sprite LoadCardIcon(string cardId)
    {
        if (string.IsNullOrEmpty(cardId)) return null;

        if (_iconCache.TryGetValue(cardId, out var cached) && cached != null)
            return cached;

        string clean = cardId.ToLowerInvariant().Replace(" ", "").Replace("_", "");
        var spr = Resources.Load<Sprite>($"UI/Cards/card_art_{clean}");
        if (spr != null)
        {
            _iconCache[cardId] = spr;
            return spr;
        }

        spr = Resources.Load<Sprite>($"UI/Cards/{cardId}");
        if (spr != null)
        {
            _iconCache[cardId] = spr;
            return spr;
        }

        string mapped = null;
        if (cardId.Contains("튕겨") || cardId.Contains("점프") || cardId.Contains("슬라임")) mapped = "jump";
        else if (cardId.Contains("감속") || cardId.Contains("거미") || cardId.Contains("끈적")) mapped = "slowdown";
        else if (cardId.Contains("거대") || cardId.Contains("골렘") || cardId.Contains("확대")) mapped = "scale";
        else if (cardId.Contains("회전") || cardId.Contains("톱니")) mapped = "rotate";
        else if (cardId.Contains("돌진") || cardId.Contains("컨베이어") || cardId.Contains("가속")) mapped = "conveyor";
        else if (cardId.Contains("부유") || cardId.Contains("유령") || cardId.Contains("떠올")) mapped = "float";
        else if (cardId.Contains("도약") || cardId.Contains("순간이동") || cardId.Contains("텔레포트") || cardId.Contains("그림자")) mapped = "teleport";
        else if (cardId.Contains("대도약") || cardId.Contains("슈퍼바운스") || cardId.Contains("킹슬라임")) mapped = "superbounce";
        else if (cardId.Contains("투석") || cardId.Contains("카타펄트") || cardId.Contains("내던지") || cardId.Contains("오우거")) mapped = "catapult";
        else if (cardId.Contains("인력") || cardId.Contains("자석") || cardId.Contains("블랙홀") || cardId.Contains("마그넷")) mapped = "magnet";
        else if (cardId.Contains("징검다리") || cardId.Contains("브릿지") || cardId.Contains("다리") || cardId.Contains("정령")) mapped = "bridge";
        else if (cardId.Contains("기류") || cardId.Contains("돌개바람") || cardId.Contains("상승") || cardId.Contains("하피")) mapped = "updraft";
        else if (cardId.Contains("안전") || cardId.Contains("세이프티") || cardId.Contains("그물") || cardId.Contains("구원")) mapped = "safetynet";

        if (!string.IsNullOrEmpty(mapped))
        {
            spr = Resources.Load<Sprite>($"UI/Cards/card_art_{mapped}");
            if (spr != null)
            {
                _iconCache[cardId] = spr;
                return spr;
            }
        }

        return null;
    }

    private static List<CardData> _cachedCardPool = null;

    /// <summary>
    /// Resources/CardData.json 파일에서 전체 카드 목록을 로드합니다.
    /// 파일이 없거나 예외 발생 시 기본 fallback 카드 풀을 반환합니다.
    /// </summary>
    public static List<CardData> GetDefaultCardPool(bool forceReload = false)
    {
        if (_cachedCardPool != null && !forceReload && _cachedCardPool.Count > 0)
        {
            return CloneList(_cachedCardPool);
        }

        var loadedList = new List<CardData>();
        var jsonAsset = Resources.Load<TextAsset>("CardData");
        if (jsonAsset != null && !string.IsNullOrEmpty(jsonAsset.text))
        {
            try
            {
                var parsed = JsonUtility.FromJson<CardDataJsonList>(jsonAsset.text);
                if (parsed != null && parsed.cards != null && parsed.cards.Count > 0)
                {
                    foreach (var item in parsed.cards)
                    {
                        if (item != null)
                        {
                            loadedList.Add(item.ToCardData());
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CardData] JSON 파싱 실패, fallback 카드 풀을 사용합니다: {ex.Message}");
            }
        }

        if (loadedList.Count == 0)
        {
            loadedList = GetHardcodedFallbackCardPool();
        }

        _cachedCardPool = loadedList;
        return CloneList(_cachedCardPool);
    }

    private static List<CardData> CloneList(List<CardData> source)
    {
        var result = new List<CardData>(source.Count);
        foreach (var c in source)
        {
            result.Add(c.Clone());
        }
        return result;
    }

    /// <summary>
    /// 지정된 특성 효과에 해당하는 CardData 인스턴스를 생성하여 반환합니다.
    /// </summary>
    public static CardData CreateCard(E_CardEffect effect)
    {
        var pool = GetDefaultCardPool();
        var found = pool.Find(c => c.effectType == effect);
        if (found != null)
        {
            return found.Clone();
        }

        // 일치하는 항목이 없을 경우 fallback
        return new CardData("Jump", "슬라임의 튕겨내기", "발판이 통통 튀며, 밟았을 때 높이 튕겨냅니다.", E_CardEffect.Jump);
    }

    private static List<CardData> GetHardcodedFallbackCardPool()
    {
        return new List<CardData>
        {
            new CardData("Jump", "슬라임의 튕겨내기", "발판이 통통 튀며, 밟았을 때 높이 튕겨냅니다.", E_CardEffect.Jump, icon: LoadCardIcon("Jump")),
            new CardData("SlowDown", "맹독 거미의 끈적한 감속", "항상 움직이는 블록의 이동 속도를 늦춥니다.", E_CardEffect.SlowMovingBlock, icon: LoadCardIcon("SlowDown")),
            new CardData("Scale", "바위 골렘의 거대화", "발판이 2.5배로 거대해져 넓은 다리가 됩니다.", E_CardEffect.Scale, icon: LoadCardIcon("Scale")),
            new CardData("Rotate", "톱니 마귀의 회전 선회", "발판이 360도 회전하며 타이밍 다리가 됩니다.", E_CardEffect.Rotate, icon: LoadCardIcon("Rotate")),
            new CardData("Conveyor", "고블린의 돌진 가속", "발판에 서면 전방으로 맹렬히 밀어내어 도약합니다.", E_CardEffect.Conveyor, icon: LoadCardIcon("Conveyor")),
            new CardData("Float", "유령의 공중 부유", "발판이 공중으로 떠올라 높은 곳으로 인도합니다.", E_CardEffect.Float, icon: LoadCardIcon("Float")),
            new CardData("Teleport", "그림자 마귀의 공간 도약", "밟는 순간 다음 발판으로 즉시 순간이동합니다.", E_CardEffect.Teleport, icon: LoadCardIcon("Teleport")),
            new CardData("SuperBounce", "킹 슬라임의 대도약", "밟는 순간 로켓 점프로 높은 절벽을 뛰어넘습니다.", E_CardEffect.SuperBounce, icon: LoadCardIcon("SuperBounce")),
            new CardData("Catapult", "오우거의 투석 내던지기", "밟는 순간 45도 탄도로 상공을 향해 시원하게 쏩니다.", E_CardEffect.Catapult, icon: LoadCardIcon("Catapult")),
            new CardData("Magnet", "블랙홀 마귀의 중력 인력", "허공으로 추락하는 플레이어를 발판 중심 상단으로 당깁니다.", E_CardEffect.Magnet, icon: LoadCardIcon("Magnet")),
            new CardData("Bridge", "대지 정령의 징검다리", "다음 발판 방향으로 3개의 디딤돌을 생성합니다.", E_CardEffect.Bridge, icon: LoadCardIcon("Bridge")),
            new CardData("Updraft", "하피의 돌개바람 기류", "상공에 부드러운 바람 기둥을 뿜어 활공을 돕습니다.", E_CardEffect.Updraft, icon: LoadCardIcon("Updraft")),
            new CardData("SafetyNet", "수호 거미의 안전 그물망", "발판 아래에 거대 안전망을 설치해 1회 추락을 막습니다.", E_CardEffect.SafetyNet, icon: LoadCardIcon("SafetyNet"))
        };
    }
}
