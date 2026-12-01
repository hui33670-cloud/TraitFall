using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization.Settings;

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
    VineZip,        // 덩굴 매달리기: 발판 위 공중 덩굴을 점프해 잡고 대기하다 재점프로 전방 스윙 도약
    SporeFloat,     // 포자 릴레이: 밟을 때마다 다음 버섯(마지막은 다음 발판)으로 포물선 도약
    PurifyWind,     // 순풍 정화: 밟으면 주변 함정 정화 + 공중 [점프] 에어 대시 1회
    VineLadder,     // (미사용) 과거 고대 덩굴 사다리 — 카드 풀에서 제거됨. 직렬화 호환을 위해 자리만 보존
    AmberShield,    // 고대 호박 수호막: 피격 1회 방어 + 공중 [점프] 돌진·패링 도약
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

    /// <summary>카드 이름·설명 String Table (키: card_{cardId}_name / card_{cardId}_desc)</summary>
    public const string LocalizationTable = "Cards";

    /// <summary>현재 언어의 카드 이름 (키가 없으면 cardName)</summary>
    public string GetDisplayName() => GetLocalizedOrFallback($"card_{cardId}_name", cardName);

    /// <summary>현재 언어의 카드 설명 (키가 없으면 description)</summary>
    public string GetDisplayDescription() => GetLocalizedOrFallback($"card_{cardId}_desc", description);

    private static string GetLocalizedOrFallback(string key, string fallback)
    {
        try
        {
            var entry = LocalizationSettings.StringDatabase.GetTableEntryAsync(LocalizationTable, key).WaitForCompletion().Entry;
            string value = entry != null ? entry.GetLocalizedString() : null;
            return string.IsNullOrEmpty(value) ? fallback : value;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[CardData] '{key}' 로컬라이즈 조회 실패, 기본 문자열 사용: {e.Message}");
            return fallback;
        }
    }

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
        else if (cardId.Contains("덩굴사다리") || cardId.Contains("덩굴 사다리") || cardId.Contains("vineladder")) mapped = "vineladder";
        else if (cardId.Contains("호박") || cardId.Contains("수호막") || cardId.Contains("ambershield")) mapped = "ambershield";
        else if (cardId.Contains("덩굴") || cardId.Contains("매달") || cardId.Contains("짚라인") || cardId.Contains("vinezip")) mapped = "vinezip";
        else if (cardId.Contains("포자") || cardId.Contains("활공") || cardId.Contains("sporefloat")) mapped = "sporefloat";
        else if (cardId.Contains("순풍") || cardId.Contains("정화") || cardId.Contains("purifywind")) mapped = "purifywind";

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
            new CardData("Jump", "슬라임의 튕겨내기", "밟으면 수직 상공으로 높이 튕겨 올라 원하는 방향으로 조종합니다.", E_CardEffect.Jump, icon: LoadCardIcon("Jump")),
            new CardData("Scale", "바위 골렘의 거대화", "발판이 사방으로 크게 확장되어 넓은 다리가 됩니다.", E_CardEffect.Scale, icon: LoadCardIcon("Scale")),
            new CardData("Conveyor", "고블린의 돌진 가속", "레일 위를 미끄러져 가다 끝단에서 [점프]하면 속도를 이어받아 크게 도약합니다.", E_CardEffect.Conveyor, icon: LoadCardIcon("Conveyor")),
            new CardData("Float", "유령의 공중 부유", "발판이 공중으로 떠올라 높은 곳으로 인도합니다.", E_CardEffect.Float, icon: LoadCardIcon("Float")),
            new CardData("Teleport", "그림자 마귀의 공간 도약", "밟는 순간 다음 발판으로 즉시 순간이동합니다.", E_CardEffect.Teleport, icon: LoadCardIcon("Teleport")),
            new CardData("SuperBounce", "킹 슬라임의 대도약", "밟으면 초고공으로 로켓 점프해 높은 절벽을 직접 조종해 넘습니다.", E_CardEffect.SuperBounce, icon: LoadCardIcon("SuperBounce")),
            new CardData("Catapult", "오우거의 투석 내던지기", "발판이 가리키는 전방 대각선으로 시원한 사선 포물선 발사를 가합니다.", E_CardEffect.Catapult, icon: LoadCardIcon("Catapult")),
            new CardData("Bridge", "대지 정령의 징검다리", "다음 발판 방향 간격과 높이에 맞춰 디딤돌 계단을 생성합니다.", E_CardEffect.Bridge, icon: LoadCardIcon("Bridge")),
            new CardData("Updraft", "하피의 돌개바람 기류", "바람 기둥으로 솟구친 뒤 공중 활공 바람을 타고 멀리 날아갑니다.", E_CardEffect.Updraft, icon: LoadCardIcon("Updraft")),
            new CardData("VineZip", "요정의 덩굴 매달리기", "점프해 덩굴을 잡고 앞뒤로 흔들어 반동을 모은 뒤, 점프 타이밍에 맞춰 날아갑니다.", E_CardEffect.VineZip, icon: LoadCardIcon("VineZip")),
            new CardData("SporeFloat", "빛버섯의 포자 계단", "버섯을 밟으면 다음 빛버섯으로 튕겨 오르고, 마지막 버섯에서 다음 발판까지 도약합니다. 이동 방향으로 다음 버섯 위치를 조금 옮길 수 있습니다.", E_CardEffect.SporeFloat, icon: LoadCardIcon("SporeFloat")),
            new CardData("PurifyWind", "숲정령의 정화 순풍", "밟으면 주변 함정을 정화하고, 공중에서 [점프]를 누르면 에어 대시로 나아가며 함정을 정화합니다.", E_CardEffect.PurifyWind, icon: LoadCardIcon("PurifyWind")),
            new CardData("AmberShield", "고대 호박 돌진방패", "호박 방패로 피격 1회를 막고, 공중에서 [점프]로 돌진하다 함정에 부딪치면 패링 도약합니다.", E_CardEffect.AmberShield, icon: LoadCardIcon("AmberShield"))
        };
    }
}
