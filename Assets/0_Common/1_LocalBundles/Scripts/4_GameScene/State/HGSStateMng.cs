using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using KGSHLib;
using TMPro;
using UnityEngine.PlayerLoop;

public class HGSStateMng : SingleState<HGSStateMng>
{
    protected HGSStateMng() { }

    /// <summary>
    /// 스테이지 확인 버튼내 text
    /// </summary>
    public TextMeshProUGUI stageText;
    public int curStage = 1;
    
    
    void Start()
    {
        ChangeState("HGSStage_1");
    }


    public override void Update()
    {
        base.Update();
    }

    public void ChangeStage()
    {
        curStage++;

        if (curStage > StateList.Count)
            curStage = 1;


        stageText.text = "Stage " + curStage;

        ChangeState("HGSStage_" + curStage);
    }
}
