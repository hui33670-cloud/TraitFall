using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// FrontField 팝업 요청의 베이스. UIMng.ShowPopup(request)로 큐에 넣는다.
/// 변형별 요청(메시지/선택/결과/결과+보상)이 이 클래스를 상속한다.
/// </summary>
public abstract class UIPopupRequest
{
    /// <summary>ESC/뒤로가기(UIMng.HandleCancel)로 닫을 수 있는지. 명시적 확인이 필요하면 false.</summary>
    public bool cancelable = true;

    /// <summary>어떤 경로로든 팝업이 닫힐 때 1회 호출된다.</summary>
    public Action onClosed;
}

/// <summary>메시지 + 확인 버튼 1개.</summary>
public class PopupMessageRequest : UIPopupRequest
{
    public string messageKey;
    public string message;

    /// <summary>확인 버튼 라벨. labelKey가 있으면 "Localize" 테이블, 없으면 confirmLabel, 그것도 없으면 "확인".</summary>
    public string confirmLabelKey;
    public string confirmLabel;

    public Action onConfirm;
}

/// <summary>
/// 로그라이크식 카드/특성 선택. 여러 ChoiceOption 카드 중 하나를 고르고 하단 확인 버튼으로 확정한다.
/// onSkip / onReroll이 있으면 각각 '건너뛰기' / '다시뽑기' 버튼이 노출된다.
/// </summary>
public class PopupChoiceRequest : UIPopupRequest
{
    public string titleKey;
    public string title;

    public List<ChoiceOption> options = new List<ChoiceOption>();

    /// <summary>확인 버튼을 눌렀을 때 선택된 옵션을 전달한다.</summary>
    public Action<ChoiceOption> onSelect;

    /// <summary>null이 아니면 '건너뛰기' 버튼 노출. 누르면 실행 후 팝업이 닫힌다.</summary>
    public Action onSkip;

    /// <summary>null이 아니면 '다시뽑기' 버튼 노출. 누르면 실행 후 팝업이 닫힌다(호출부가 새 요청을 띄운다).</summary>
    public Action onReroll;

    public string confirmLabelKey;
    public string confirmLabel;
}

/// <summary>PopupChoiceRequest의 선택지 카드 하나.</summary>
public class ChoiceOption
{
    public Sprite icon;
    public string titleKey;
    public string title;
    public string descKey;
    public string desc;
    public ChoiceRarity rarity;

    /// <summary>호출부가 선택 결과를 식별하기 위해 담는 임의 데이터(선택).</summary>
    public object payload;

    public ChoiceOption(string title = null, string desc = null, Sprite icon = null,
        ChoiceRarity rarity = ChoiceRarity.Common, object payload = null)
    {
        this.title = title;
        this.desc = desc;
        this.icon = icon;
        this.rarity = rarity;
        this.payload = payload;
    }
}

/// <summary>선택지 카드 등급. 카드 프레임 색을 결정한다(UIChoiceCard._rarityColors).</summary>
public enum ChoiceRarity
{
    Common,
    Rare,
    Epic,
    Legendary,
}

/// <summary>타이틀 + 요약 + 액션 버튼들(재시도/다음/홈 등).</summary>
public class PopupResultRequest : UIPopupRequest
{
    public string titleKey;
    public string title;
    public string summaryKey;
    public string summary;
    public List<PopupButton> buttons = new List<PopupButton>();

    // [클리어 별 DOTween 순차 연출 옵션]
    public bool showStarsAnimation;
    public int starMask;
    public int newStarMask;

    // [리뉴얼 결과창] 아래 값이 있으면 요약 문장 대신 기록 칸·목표 줄·순위표로 나눠 보여준다 (리치텍스트 없이)
    public List<PopupResultStat> stats = new List<PopupResultStat>();
    public List<PopupResultGoal> goals = new List<PopupResultGoal>();
    public PopupResultRanking ranking;

    public bool HasDetails => stats.Count > 0 || goals.Count > 0 || ranking != null;
}

/// <summary>결과창 기록 칸 하나 (클리어 타임/낙하/최고 기록 등). 아이콘은 프리팹 칸 순서로 정해진다.</summary>
public class PopupResultStat
{
    public string label;
    public string value;
    /// <summary>비어 있지 않으면 칸 옆에 강조 배지로 표시 (예: 최고 기록 갱신).</summary>
    public string badge;
}

public enum PopupResultGoalState
{
    Achieved,
    PreviouslyAchieved,
    NotAchieved,
}

/// <summary>결과창 목표(별) 줄 하나.</summary>
public class PopupResultGoal
{
    public string label;
    public PopupResultGoalState state;
    public bool isNew;
}

/// <summary>결과창 순위표.</summary>
public class PopupResultRanking
{
    public int rank;
    public bool isNewRecord;
    public List<PopupResultRankLine> lines = new List<PopupResultRankLine>();
}

/// <summary>순위표 한 줄. isGap이면 "···" 구분 줄.</summary>
public class PopupResultRankLine
{
    public int rank;
    public string name;
    public string time;
    public bool isMine;
    public bool isGap;
}

/// <summary>결과창 + 보상 아이템 목록.</summary>
public class PopupRewardRequest : PopupResultRequest
{
    public List<RewardItem> rewards = new List<RewardItem>();
}

/// <summary>팝업 버튼 하나. labelKey가 있으면 "Localize" 테이블, 없으면 label 평문.</summary>
public class PopupButton
{
    public string labelKey;
    public string label;

    /// <summary>눌리면 onClick 실행 후 팝업이 닫힌다.</summary>
    public Action onClick;

    public PopupButton(string label = null, Action onClick = null, string labelKey = null)
    {
        this.label = label;
        this.onClick = onClick;
        this.labelKey = labelKey;
    }
}

/// <summary>
/// 보상 아이템 하나. 아이콘은 호출부가 직접 전달한다.
/// 확장 메모: ItemData에 아이콘 필드가 생기면 public static RewardItem FromItem(int iID, int count) 추가.
/// </summary>
public struct RewardItem
{
    public Sprite icon;
    public string nameKey;
    public string name;
    public int count;
}
