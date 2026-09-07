using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using kgsh.localization;

/// <summary>결과 + 보상 아이템 목록 팝업. UI_PopupReward.prefab에 붙는다.</summary>
public class UIPopupReward : UIPopupBase
{
    [SerializeField] private TextMeshProUGUI _titleText;
    [SerializeField] private TextLocalizer _titleLocalized;
    [SerializeField] private TextMeshProUGUI _summaryText;
    [SerializeField] private TextLocalizer _summaryLocalized;
    [SerializeField] private UIPopupButtonBar _buttonBar;

    [SerializeField] private Transform _rewardRoot;
    [SerializeField] private UIRewardItem _rewardItemPrefab;

    public override Type RequestType => typeof(PopupRewardRequest);

    readonly List<UIRewardItem> _spawnedRewards = new List<UIRewardItem>();

    protected override void Apply(UIPopupRequest request)
    {
        var r = (PopupRewardRequest)request;
        ApplyResultCore(r, _titleText, _titleLocalized, _summaryText, _summaryLocalized, _buttonBar);

        foreach (var spawned in _spawnedRewards)
        {
            if (spawned != null)
                Destroy(spawned.gameObject);
        }
        _spawnedRewards.Clear();

        foreach (var reward in r.rewards)
        {
            var view = Instantiate(_rewardItemPrefab, _rewardRoot);
            view.Setup(reward);
            _spawnedRewards.Add(view);
        }
    }
}
