using System;
using AirFishLab.ScrollingList;
using AirFishLab.ScrollingList.ContentManagement;
using UnityEngine;

/// <summary>
/// 스테이지 선택 화면 하단 CircularScrollingList에 공급할 챕터 데이터 은행.
/// 1챕터(마왕의 성탑)만 진입 가능하며 2·3챕터는 1챕터 클리어 여부와 무관하게 잠금 상태를 유지한다.
/// </summary>
public class HDungeonChapterListBank : BaseListBank
{
    [Serializable]
    public struct ChapterData
    {
        public int chapterIndex;
        public string chapterName;
        public string statusLabel;
        public bool isPlayable;
        public Color accentColor;
    }

    public class ChapterContent : IListContent
    {
        public int ChapterIndex;
        public string ChapterName;
        public string StatusLabel;
        public bool IsPlayable;
        public Color AccentColor;
    }

    [SerializeField]
    private ChapterData[] _chapters =
    {
        new ChapterData
        {
            chapterIndex = 1,
            chapterName = "마왕의 성탑",
            statusLabel = "입장 가능",
            isPlayable = true,
            accentColor = new Color(0.98f, 0.78f, 0.30f, 1f)
        },
        new ChapterData
        {
            chapterIndex = 2,
            chapterName = "신비의 고대숲",
            statusLabel = "입장 가능",
            isPlayable = true,
            accentColor = new Color(0.38f, 0.88f, 0.48f, 1f)
        },
        new ChapterData
        {
            chapterIndex = 3,
            chapterName = "심연의 침묵해",
            statusLabel = "개발중...",
            isPlayable = false,
            accentColor = new Color(0.52f, 0.62f, 0.74f, 1f)
        }
    };

    private readonly ChapterContent _contentWrapper = new ChapterContent();

    public override IListContent GetListContent(int index)
    {
        if (_chapters == null || _chapters.Length == 0)
        {
            return _contentWrapper;
        }

        int count = _chapters.Length;
        int wrapped = ((index % count) + count) % count;
        ChapterData data = _chapters[wrapped];

        _contentWrapper.ChapterIndex = data.chapterIndex;
        _contentWrapper.ChapterName = data.chapterName;
        _contentWrapper.StatusLabel = data.statusLabel;
        _contentWrapper.IsPlayable = data.isPlayable;
        _contentWrapper.AccentColor = data.accentColor;
        return _contentWrapper;
    }

    public override int GetContentCount() => _chapters != null ? _chapters.Length : 0;
}
