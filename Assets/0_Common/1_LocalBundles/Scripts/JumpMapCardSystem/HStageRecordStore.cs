using System;
using System.Collections.Generic;

/// <summary>한 층의 누적 최고 기록. 별은 목표별 비트로 저장해 서로 다른 플레이에서 달성한 별을 합산합니다.</summary>
[Serializable]
public class HStageRecord
{
    public int stageNumber;
    public int starMask;
    public float bestTime;
    public int bestDeaths;
    public int clearCount;
}

[Serializable]
public class HStageRecordSave
{
    public List<HStageRecord> records = new List<HStageRecord>();
}

/// <summary>이번 클리어의 결과. 클리어 팝업 표시용.</summary>
public struct HStageClearResult
{
    public int runMask;
    public int newMask;
    public int totalMask;
    public float clearTime;
    public int deaths;
    public float parTime;
    public float bestTime;
    public float previousBestTime;
    public bool isNewBestTime;
}

/// <summary>
/// 층별 클리어 기록·별 저장소. HLocalDBMng JsonStore(LocalDbCategory.StageRecord)에 저장합니다.
/// 별 3개는 서로 독립적인 목표이며, 기록은 갱신만 되고 낮아지지 않습니다.
/// </summary>
public static class HStageRecordStore
{
    public const int StarClear = 1;
    public const int StarDeaths = 2;
    public const int StarTime = 4;
    public const int MaxStars = 3;
    public const int MaxDeathsForStar = 2;

    private static HStageRecordSave _save;

    public static int CountStars(int mask)
    {
        int count = 0;
        for (int bit = 1; bit <= StarTime; bit <<= 1)
            if ((mask & bit) != 0) count++;
        return count;
    }

    /// <summary>별 3개를 TMP 리치 텍스트로 만듭니다. 달성한 별은 금색, 못 얻은 별은 회색 빈 별입니다.</summary>
    public static string ToRichText(int starMask)
    {
        var builder = new System.Text.StringBuilder();
        for (int bit = StarClear; bit <= StarTime; bit <<= 1)
            builder.Append((starMask & bit) != 0 ? "<color=#FBBF24>★</color>" : "<color=#6B6256>☆</color>");
        return builder.ToString();
    }

    public static HStageRecord Get(int stageNumber)
    {
        var records = Load().records;
        for (int i = 0; i < records.Count; i++)
            if (records[i].stageNumber == stageNumber) return records[i];
        return null;
    }

    public static int GetStars(int stageNumber)
    {
        var record = Get(stageNumber);
        return record == null ? 0 : CountStars(record.starMask);
    }

    public static int GetTotalStars()
    {
        return GetTotalStars(HChapterContext.ChapterDungeon);
    }

    public static int GetTotalStars(int chapter)
    {
        int total = 0;
        var records = Load().records;
        for (int i = 0; i < records.Count; i++)
        {
            if (HChapterContext.GetChapterFromStorageStage(records[i].stageNumber) == chapter)
                total += CountStars(records[i].starMask);
        }
        return total;
    }

    /// <summary>클리어 결과를 반영해 기록을 갱신합니다. clearTime이 0 이하이면 시간 별과 최단 시간은 건드리지 않습니다.</summary>
    public static HStageClearResult Submit(int stageNumber, float clearTime, int deaths, float parTime)
    {
        var record = Get(stageNumber);
        if (record == null)
        {
            record = new HStageRecord { stageNumber = stageNumber };
            Load().records.Add(record);
        }

        bool hasTime = clearTime > 0f;
        int runMask = StarClear;
        if (deaths <= MaxDeathsForStar) runMask |= StarDeaths;
        if (hasTime && parTime > 0f && clearTime <= parTime) runMask |= StarTime;

        var result = new HStageClearResult
        {
            runMask = runMask,
            newMask = runMask & ~record.starMask,
            clearTime = clearTime,
            deaths = deaths,
            parTime = parTime,
            previousBestTime = record.bestTime,
            isNewBestTime = hasTime && (record.clearCount == 0 || record.bestTime <= 0f || clearTime < record.bestTime)
        };

        record.starMask |= runMask;
        record.clearCount++;
        if (result.isNewBestTime) record.bestTime = clearTime;
        if (record.clearCount == 1 || deaths < record.bestDeaths) record.bestDeaths = deaths;

        result.totalMask = record.starMask;
        result.bestTime = record.bestTime;
        Persist();
        return result;
    }

    /// <summary>모든 기록을 지웁니다. (던전 진행도 초기화용)</summary>
    public static void Reset()
    {
        _save = new HStageRecordSave();
        var db = HLocalDBMng.EnsureInstance();
        if (db != null)
            db.DeleteJson(LocalDbCategory.StageRecord, LocalDbRowKey.Main);
    }

    private static HStageRecordSave Load()
    {
        if (_save != null) return _save;

        var db = HLocalDBMng.EnsureInstance();
        if (db != null)
            _save = db.LoadJson<HStageRecordSave>(LocalDbCategory.StageRecord, LocalDbRowKey.Main);
        if (_save == null || _save.records == null)
            _save = new HStageRecordSave();
        return _save;
    }

    private static void Persist()
    {
        var db = HLocalDBMng.EnsureInstance();
        if (db != null)
            db.SaveJson(LocalDbCategory.StageRecord, LocalDbRowKey.Main, _save);
    }
}
