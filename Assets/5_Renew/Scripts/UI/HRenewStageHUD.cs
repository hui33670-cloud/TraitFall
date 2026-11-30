using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 리뉴얼 인게임 HUD(PF_R_StageHUD 루트)에 붙는 뷰.
/// 스테이지 이름/진행도/시간/추락/버튼을 표시하고, 퀘스트는 HRenewQuestPanel에 위임합니다.
///
/// 데이터는 기존 시스템을 읽기만 합니다.
/// - 시간·추락: HStageStatusHUD.I.ElapsedTime / DeathCount (클리어 기록과 같은 값)
/// - 스테이지 이름·기준 시간: GameScene.I.stageDatabase + currentStageNumber
/// - 진행도: 플레이어 스폰 지점 → 가장 가까운 HJumpMapGoal 까지의 Z 진행 비율 (기존 HUD와 같은 계산)
/// 옛 배지/시간·추락/퀘스트/톱니바퀴·재도전 버튼 생성은 HStageStatusHUD / UICardInventoryHUD에서 주석 처리돼 있습니다.
/// </summary>
public class HRenewStageHUD : MonoBehaviour
{
    private const int MaxPercent = 100;

    /// <summary>새 스테이지 시작 또는 같은 스테이지 재시작 시 (스테이지 번호, 스테이지 데이터 — 없으면 null).</summary>
    public static event System.Action<int, JumpMapStageData> OnStageBegan;

    [Header("타이틀 / 진행도")]
    [SerializeField] private TextMeshProUGUI _titleText;
    [SerializeField] private TextMeshProUGUI _progressPercentText;
    [Tooltip("진행도 채움이 들어가는 영역(이 너비가 100%)")]
    [SerializeField] private RectTransform _progressAreaRect;
    [Tooltip("왼쪽 기준으로 너비가 늘어나는 채움 이미지")]
    [SerializeField] private RectTransform _progressFillRect;

    [Header("시간 / 추락")]
    [SerializeField] private TextMeshProUGUI _timeText;
    [SerializeField] private TextMeshProUGUI _deathText;

    [Header("버튼")]
    [SerializeField] private Button _pauseButton;
    [SerializeField] private Button _retryButton;
    [Tooltip("재도전 버튼의 눌림 연출(없으면 바로 재시작)")]
    [SerializeField] private HDungeonUIButton _retryButtonEffect;

    [Header("퀘스트")]
    [SerializeField] private HRenewQuestPanel _questPanel;

    private readonly char[] _timeBuffer = new char[8];

    private int _shownStageNumber = -1;
    private float _lastElapsedTime = -1f;
    private int _shownSeconds = -1;
    private int _shownDeaths = -1;
    private int _shownPercent = -1;
    private float _shownFillWidth = -1f;

    private float _stageStartZ;
    private float _stageGoalZ = 1f;
    private Vector3 _cachedSpawnPosition = new Vector3(float.NaN, 0f, 0f);
    private HJumpMapGoal _cachedGoal;
    private bool _isRetryPending;

    private void Awake()
    {
        if (_pauseButton != null) _pauseButton.onClick.AddListener(OnClickPause);

        if (_retryButton == null)
        {
            var retryTr = transform.Find("Btn_Retry");
            if (retryTr != null) _retryButton = retryTr.GetComponent<Button>();
        }
        if (_retryButton != null)
        {
            if (_retryButtonEffect == null) _retryButtonEffect = _retryButton.GetComponent<HDungeonUIButton>();
            _retryButton.gameObject.SetActive(true);
            _retryButton.onClick.RemoveListener(OnClickRetry);
            _retryButton.onClick.AddListener(OnClickRetry);
        }
    }

    private void OnDestroy()
    {
        if (_pauseButton != null) _pauseButton.onClick.RemoveListener(OnClickPause);
        if (_retryButton != null) _retryButton.onClick.RemoveListener(OnClickRetry);
    }

    private void Update()
    {
        var statusHud = HStageStatusHUD.I;
        var gameScene = GameScene.I;
        if (statusHud == null || gameScene == null) return;

        float elapsedTime = statusHud.ElapsedTime;
        int deathCount = statusHud.DeathCount;

        // 스테이지가 바뀌었거나 같은 스테이지를 다시 시작(시간 리셋)했으면 새 판으로 처리
        bool isNewRun = gameScene.currentStageNumber != _shownStageNumber || elapsedTime < _lastElapsedTime;
        _lastElapsedTime = elapsedTime;
        if (isNewRun) BeginStage(gameScene);

        RefreshCourseBoundsIfSpawnMoved();
        UpdateProgress();
        UpdateStats(elapsedTime, deathCount);

        if (_questPanel != null) _questPanel.Refresh(elapsedTime, deathCount);
    }

    private void BeginStage(GameScene gameScene)
    {
        _shownStageNumber = gameScene.currentStageNumber;
        _shownSeconds = -1;
        _shownDeaths = -1;
        _shownPercent = -1;
        _cachedSpawnPosition = new Vector3(float.NaN, 0f, 0f);
        _cachedGoal = null;

        var stageData = gameScene.stageDatabase != null ? gameScene.stageDatabase.GetStageByNumber(_shownStageNumber) : null;
        if (_titleText != null)
            _titleText.text = stageData != null ? stageData.stageName : string.Empty;

        if (_questPanel != null)
        {
            float parTime = stageData != null ? stageData.parTime : 0f;
            _questPanel.Begin(_shownStageNumber, parTime, HStageRecordStore.MaxDeathsForStar);
        }

        OnStageBegan?.Invoke(_shownStageNumber, stageData);
    }

    private void RefreshCourseBoundsIfSpawnMoved()
    {
        var player = HPlatformerPlayer.I;
        if (player == null) return;

        if (player.spawnPosition == _cachedSpawnPosition &&
            _cachedGoal != null &&
            _cachedGoal.gameObject.activeInHierarchy)
        {
            return;
        }

        var goals = FindObjectsByType<HJumpMapGoal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int goalIndex = FindNearestGoalIndex(goals, player.spawnPosition);
        HJumpMapGoal activeGoal = goalIndex >= 0 ? goals[goalIndex] : null;

        _cachedSpawnPosition = player.spawnPosition;
        _cachedGoal = activeGoal;
        _stageStartZ = player.spawnPosition.z;
        float bestGoalZ = activeGoal != null ? activeGoal.transform.position.z : _stageStartZ + 48f;
        _stageGoalZ = Mathf.Max(_stageStartZ + 15f, bestGoalZ);
    }

    private static int FindNearestGoalIndex(HJumpMapGoal[] goals, Vector3 spawnPosition)
    {
        int bestIndex = -1;
        float bestSqrDist = float.MaxValue;
        for (int i = 0; i < goals.Length; i++)
        {
            if (goals[i] == null) continue;
            float sqrDist = (goals[i].transform.position - spawnPosition).sqrMagnitude;
            if (sqrDist < bestSqrDist)
            {
                bestSqrDist = sqrDist;
                bestIndex = i;
            }
        }
        return bestIndex;
    }

    private void UpdateProgress()
    {
        var player = HPlatformerPlayer.I;
        if (player == null) return;

        float totalDistance = Mathf.Max(10f, _stageGoalZ - _stageStartZ);
        float progress = Mathf.Clamp01((player.transform.position.z - _stageStartZ) / totalDistance);

        if (_progressFillRect != null && _progressAreaRect != null)
        {
            float targetWidth = _progressAreaRect.rect.width * progress;
            if (!Mathf.Approximately(targetWidth, _shownFillWidth))
            {
                _shownFillWidth = targetWidth;
                var size = _progressFillRect.sizeDelta;
                size.x = targetWidth;
                _progressFillRect.sizeDelta = size;
            }
        }

        int percent = Mathf.RoundToInt(progress * MaxPercent);
        if (percent != _shownPercent && _progressPercentText != null)
        {
            _shownPercent = percent;
            _progressPercentText.SetText("{0}%", percent);
        }
    }

    private void UpdateStats(float elapsedTime, int deathCount)
    {
        int seconds = Mathf.FloorToInt(elapsedTime);
        if (seconds != _shownSeconds && _timeText != null)
        {
            _shownSeconds = seconds;
            int length = HRenewHudTextUtil.WriteTime(_timeBuffer, 0, seconds);
            _timeText.SetCharArray(_timeBuffer, 0, length);
        }

        if (deathCount != _shownDeaths && _deathText != null)
        {
            _shownDeaths = deathCount;
            _deathText.SetText("× {0}", deathCount);
        }
    }

    private void OnClickPause()
    {
        if (HRenewSettingsModal.IsOpen || HDungeonSettingsModal.IsOpen || UICardInventoryHUD.I == null)
        {
            HSoundMng.PlayButtonClick();
        }
        if (UICardInventoryHUD.I != null) UICardInventoryHUD.I.ToggleSettingsMenu();
    }

    private void OnClickRetry()
    {
        if (_isRetryPending || HSceneLoadingOverlay.Instance.IsLoading) return;
        _isRetryPending = true;

        HSoundMng.PlayButtonClick();
        if (_retryButtonEffect != null) _retryButtonEffect.AnimateClick(StartBriefRetryLoading);
        else StartBriefRetryLoading();
    }

    private void StartBriefRetryLoading()
    {
        _isRetryPending = false;
        HSceneLoadingOverlay.RunWithBriefLoading(RestartStage);
    }

    private static void RestartStage()
    {
        Time.timeScale = 1f;
        if (GameScene.I != null) GameScene.I.RestartStage(keepCards: true);
    }
}

/// <summary>HUD 텍스트를 GC 없이 채우기 위한 도우미 (리치텍스트 미사용).</summary>
public static class HRenewHudTextUtil
{
    /// <summary>"mm:ss" 형식(99분 초과 시 분은 그대로 늘어남)을 buffer[offset]부터 쓰고 길이를 돌려줍니다.</summary>
    public static int WriteTime(char[] buffer, int offset, int totalSeconds)
    {
        if (totalSeconds < 0) totalSeconds = 0;
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        if (minutes > 99) minutes = 99;

        buffer[offset] = (char)('0' + minutes / 10);
        buffer[offset + 1] = (char)('0' + minutes % 10);
        buffer[offset + 2] = ':';
        buffer[offset + 3] = (char)('0' + seconds / 10);
        buffer[offset + 4] = (char)('0' + seconds % 10);
        return offset + 5;
    }
}
