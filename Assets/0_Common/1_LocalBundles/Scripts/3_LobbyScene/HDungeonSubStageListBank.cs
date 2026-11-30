using System;
using System.Collections.Generic;
using AirFishLab.ScrollingList;
using AirFishLab.ScrollingList.ContentManagement;
using UnityEngine;

/// <summary>
/// 세부 층 선택(Panel_SubStageSelect) CircularScrollingList에 1~5층 스테이지 상태·기록을 공급하는 리스트 뱅크.
/// </summary>
public class HDungeonSubStageListBank : BaseListBank
{
    public class SubStageContent : IListContent
    {
        public int stageNumber;
        public string stageName;
        public string difficultyTag;
        public Color tagColor;
        public string gimmickTitle;
        public string description;
        public int starMask;
        public float bestTime;
        public bool isUnlocked;
        public bool isCleared;
    }

    private struct StageStaticMeta
    {
        public string stageName;
        public string difficultyTag;
        public Color tagColor;
        public string gimmickTitle;
        public string description;
    }

    private static readonly StageStaticMeta[] StageCatalog =
    {
        new StageStaticMeta
        {
            stageName = "1층: 잊혀진 회랑",
            difficultyTag = "입문",
            tagColor = new Color(0.45f, 0.90f, 0.55f),
            gimmickTitle = "슬라임 도약 & 고블린 돌진",
            description = "단차 극복 & 슬라임 점프\n고대 유적의 기본 코스 돌파"
        },
        new StageStaticMeta
        {
            stageName = "2층: 룬의 디딤돌",
            difficultyTag = "초급",
            tagColor = new Color(0.98f, 0.85f, 0.35f),
            gimmickTitle = "대지 가교 & 거대화",
            description = "불길 · 회전 톱날 · 가시 다리\n용암 협곡의 시련 극복"
        },
        new StageStaticMeta
        {
            stageName = "3층: 중력의 균열",
            difficultyTag = "중급",
            tagColor = new Color(0.98f, 0.65f, 0.35f),
            gimmickTitle = "공중 부유 & 대지 가교",
            description = "빙판 궤도 · 석탑 사다리 · 톱날\n중력의 균열 돌파"
        },
        new StageStaticMeta
        {
            stageName = "4층: 마왕의 결투장",
            difficultyTag = "상급",
            tagColor = new Color(0.98f, 0.50f, 0.50f),
            gimmickTitle = "공간 도약 & 투석기",
            description = "정예 수호자 결투장 & 회전 톱날\n마왕 성채 장애물 제패"
        },
        new StageStaticMeta
        {
            stageName = "5층: 마왕의 옥좌",
            difficultyTag = "최종장",
            tagColor = new Color(0.98f, 0.35f, 0.35f),
            gimmickTitle = "돌개바람 기류 & 공중 부유",
            description = "최상층 톱날 다리 & 최종 탈출\n마왕의 옥좌 대탈출!"
        }
    };

    private static readonly StageStaticMeta[] ForestStageCatalog =
    {
        new StageStaticMeta
        {
            stageName = "1층: 속삭이는 숲길",
            difficultyTag = "입문",
            tagColor = new Color(0.45f, 0.92f, 0.56f),
            gimmickTitle = "덩굴 매달리기 & 정화 순풍",
            description = "식충식물 순화와 덩굴 반동 도약!\n빛버섯 포자 계단으로 숲길 돌파"
        },
        new StageStaticMeta
        {
            stageName = "2층: 이끼 낀 통나무 다리",
            difficultyTag = "초급",
            tagColor = new Color(0.75f, 0.92f, 0.38f),
            gimmickTitle = "덩굴 매달리기 & 정화 순풍",
            description = "독포자·돌풍 토템 정화 & 덩굴 스윙\n이끼 낀 통나무 다리 건너기"
        },
        new StageStaticMeta
        {
            stageName = "3층: 요정의 버섯 협곡",
            difficultyTag = "중급",
            tagColor = new Color(0.98f, 0.72f, 0.36f),
            gimmickTitle = "포자 계단 & 호박 돌진방패",
            description = "왕복 통나무 · 사다리 · 호박 방패\n요정의 버섯 협곡 등반"
        },
        new StageStaticMeta
        {
            stageName = "4층: 수호자의 고대 유적",
            difficultyTag = "상급",
            tagColor = new Color(0.98f, 0.54f, 0.42f),
            gimmickTitle = "덩굴 스윙 & 호박 돌진방패",
            description = "수호 가시바퀴·독포자·돌풍 돌파\n고대 숲 유적 관문 정복"
        },
        new StageStaticMeta
        {
            stageName = "5층: 세계수의 정상 성소",
            difficultyTag = "최종장",
            tagColor = new Color(0.98f, 0.40f, 0.40f),
            gimmickTitle = "포자 계단 · 정화 순풍 · 덩굴 스윙",
            description = "가라앉는 이끼 · 복합 함정 지대\n세계수 정상 성소 최종 도전!"
        }
    };

    private int _currentChapter = HChapterContext.ChapterDungeon;
    public int CurrentChapter => _currentChapter;

    private readonly List<SubStageContent> _stages = new List<SubStageContent>(5);

    private void Awake()
    {
        EnsurePopulated();
    }

    public void RefreshStages(int unlockedStage, int chapter = HChapterContext.ChapterDungeon)
    {
        _currentChapter = chapter == HChapterContext.ChapterForest
            ? HChapterContext.ChapterForest
            : HChapterContext.ChapterDungeon;
        var catalog = _currentChapter == HChapterContext.ChapterForest ? ForestStageCatalog : StageCatalog;
        int clampedUnlocked = Mathf.Clamp(unlockedStage, 1, catalog.Length);
        EnsurePopulated();

        for (int i = 0; i < catalog.Length; i++)
        {
            int stageNum = i + 1;
            int storageStageNum = HChapterContext.ToStorageStageNumber(_currentChapter, stageNum);
            var meta = catalog[i];
            var rec = Application.isPlaying ? HStageRecordStore.Get(storageStageNum) : null;
            bool isUnlocked = stageNum <= clampedUnlocked;
            bool isCleared = stageNum < clampedUnlocked || (rec != null && rec.bestTime > 0f);
            int starMask = rec != null ? rec.starMask : 0;
            float bestTime = rec != null ? rec.bestTime : 0f;

            var item = _stages[i];
            item.stageNumber = stageNum;
            item.stageName = meta.stageName;
            item.difficultyTag = meta.difficultyTag;
            item.tagColor = meta.tagColor;
            item.gimmickTitle = meta.gimmickTitle;
            item.description = meta.description;
            item.starMask = starMask;
            item.bestTime = bestTime;
            item.isUnlocked = isUnlocked;
            item.isCleared = isCleared;
        }
    }

    public SubStageContent GetStageData(int index)
    {
        EnsurePopulated();
        int count = _stages.Count;
        int wrapped = ((index % count) + count) % count;
        return _stages[wrapped];
    }

    public override IListContent GetListContent(int index) => GetStageData(index);

    public override int GetContentCount()
    {
        EnsurePopulated();
        return _stages.Count;
    }

    private void EnsurePopulated()
    {
        if (_stages.Count == StageCatalog.Length) return;

        _stages.Clear();
        for (int i = 0; i < StageCatalog.Length; i++)
            _stages.Add(new SubStageContent());

        int unlocked = Application.isPlaying
            ? HChapterContext.GetUnlockedStage(_currentChapter)
            : 1;
        RefreshStages(unlocked, _currentChapter);
    }
}
