using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인게임 화면 상단 중앙의 스테이지 표시와, 좌측 중단의 플레이 시간·데스 수 HUD.
/// UICardInventoryHUD.CreateRetryButtons()와 동일하게 코드로 UI를 직접 생성합니다.
/// </summary>
public class HStageStatusHUD : MonoBehaviour
{
    [Header("[스테이지 정보]")]
    public string stageName = "스테이지 1";

    [Header("[폰트 에셋 설정 (TMP)]")]
    public TMP_FontAsset fontAsset;

    private TextMeshProUGUI _stageText;
    private TextMeshProUGUI _timeText;
    private TextMeshProUGUI _deathText;

    private float _elapsedTime;
    private int _deathCount;
    private Canvas _parentCanvas;

    private void Awake()
    {
        _parentCanvas = GetComponentInParent<Canvas>();
        EnsureKoreanFont();
        CreateStageBadge();
        CreateStatsPanel();
    }

    private void OnEnable()
    {
        HPlatformerPlayer.OnRespawned += HandlePlayerRespawned;
    }

    private void OnDisable()
    {
        HPlatformerPlayer.OnRespawned -= HandlePlayerRespawned;
    }

    private void Update()
    {
        // 카드 드래프트 팝업이 떠 있거나 게임이 아직 시작되지 않았으면 시간 정지
        if (UIPopupCardDraft.IsDraftActive) return;
        if (HGameInstance.I != null && !HGameInstance.I.isGameStarted) return;

        _elapsedTime += Time.deltaTime;
        UpdateTimeText();
    }

    /// <summary>
    /// 인스펙터에 폰트가 지정되지 않았을 때 프로젝트 내 한글 SDF 폰트를 자동 로드
    /// </summary>
    public void EnsureKoreanFont()
    {
        if (fontAsset == null)
        {
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
            if (fontAsset == null)
            {
                fontAsset = Resources.Load<TMP_FontAsset>("Maplestory Bold SDF");
            }
        }
    }

    /// <summary>스테이지 재도전/재시작 시 플레이 시간과 데스 수를 0으로 되돌립니다.</summary>
    public void ResetStats()
    {
        _elapsedTime = 0f;
        _deathCount = 0;
        UpdateTimeText();
        UpdateDeathText();
    }

    /// <summary>스테이지 표시 문구를 갱신합니다.</summary>
    public void SetStageName(string name)
    {
        stageName = name;
        if (_stageText != null)
            _stageText.text = stageName;
    }

    private void HandlePlayerRespawned()
    {
        _deathCount++;
        UpdateDeathText();
    }

    private void UpdateTimeText()
    {
        if (_timeText == null) return;
        int minutes = Mathf.FloorToInt(_elapsedTime / 60f);
        int seconds = Mathf.FloorToInt(_elapsedTime % 60f);
        _timeText.text = $"{minutes:00}:{seconds:00}";
    }

    private void UpdateDeathText()
    {
        if (_deathText == null) return;
        _deathText.text = _deathCount.ToString();
    }

    /// <summary>화면 상단 중앙에 스테이지 이름 배지를 생성합니다.</summary>
    private void CreateStageBadge()
    {
        Transform canvasTrans = _parentCanvas != null ? _parentCanvas.transform : transform;
        if (canvasTrans.Find("StageBadge") != null) return;

        GameObject badgeObj = new GameObject("StageBadge", typeof(RectTransform), typeof(Image));
        badgeObj.transform.SetParent(canvasTrans, false);

        var rect = badgeObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -20f);
        rect.sizeDelta = new Vector2(150f, 34f);

        var img = badgeObj.GetComponent<Image>();
        img.color = new Color(0.08f, 0.11f, 0.17f, 0.92f);

        var textObj = new GameObject("Text", typeof(RectTransform));
        textObj.transform.SetParent(badgeObj.transform, false);
        var textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        _stageText = textObj.AddComponent<TextMeshProUGUI>();
        _stageText.alignment = TextAlignmentOptions.Center;
        _stageText.fontSize = 16f;
        _stageText.fontStyle = FontStyles.Bold;
        _stageText.color = Color.white;
        _stageText.text = stageName;
        if (fontAsset != null) _stageText.font = fontAsset;
    }

    /// <summary>화면 좌측 중단에 시간·데스 수 스탯 패널을 생성합니다.</summary>
    private void CreateStatsPanel()
    {
        Transform canvasTrans = _parentCanvas != null ? _parentCanvas.transform : transform;
        if (canvasTrans.Find("StageStatsPanel") != null) return;

        GameObject groupObj = new GameObject("StageStatsPanel", typeof(RectTransform));
        groupObj.transform.SetParent(canvasTrans, false);

        var groupRect = groupObj.GetComponent<RectTransform>();
        groupRect.anchorMin = new Vector2(0f, 0.5f);
        groupRect.anchorMax = new Vector2(0f, 0.5f);
        groupRect.pivot = new Vector2(0f, 0.5f);
        groupRect.anchoredPosition = new Vector2(20f, 0f);
        groupRect.sizeDelta = new Vector2(96f, 116f);

        var layout = groupObj.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        _timeText = CreateStatCard(groupObj.transform, "시간", "00:00", Color.white);
        _deathText = CreateStatCard(groupObj.transform, "데스 수", "0", new Color(0.94f, 0.6f, 0.48f));
    }

    private TextMeshProUGUI CreateStatCard(Transform parent, string label, string initialValue, Color valueColor)
    {
        GameObject cardObj = new GameObject($"Stat_{label}", typeof(RectTransform), typeof(Image));
        cardObj.transform.SetParent(parent, false);

        var rect = cardObj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(96f, 54f);

        var img = cardObj.GetComponent<Image>();
        img.color = new Color(0.08f, 0.11f, 0.17f, 0.92f);

        var labelObj = new GameObject("Label", typeof(RectTransform));
        labelObj.transform.SetParent(cardObj.transform, false);
        var labelRect = labelObj.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0f, 0.5f);
        labelRect.anchorMax = new Vector2(1f, 1f);
        labelRect.offsetMin = new Vector2(10f, 0f);
        labelRect.offsetMax = new Vector2(-6f, -4f);
        var labelText = labelObj.AddComponent<TextMeshProUGUI>();
        labelText.alignment = TextAlignmentOptions.MidlineLeft;
        labelText.fontSize = 10f;
        labelText.color = new Color(0.6f, 0.64f, 0.7f);
        labelText.text = label;
        if (fontAsset != null) labelText.font = fontAsset;

        var valueObj = new GameObject("Value", typeof(RectTransform));
        valueObj.transform.SetParent(cardObj.transform, false);
        var valueRect = valueObj.GetComponent<RectTransform>();
        valueRect.anchorMin = new Vector2(0f, 0f);
        valueRect.anchorMax = new Vector2(1f, 0.5f);
        valueRect.offsetMin = new Vector2(10f, 4f);
        valueRect.offsetMax = new Vector2(-6f, 0f);
        var valueText = valueObj.AddComponent<TextMeshProUGUI>();
        valueText.alignment = TextAlignmentOptions.MidlineLeft;
        valueText.fontSize = 16f;
        valueText.fontStyle = FontStyles.Bold;
        valueText.color = valueColor;
        valueText.text = initialValue;
        if (fontAsset != null) valueText.font = fontAsset;

        return valueText;
    }
}
