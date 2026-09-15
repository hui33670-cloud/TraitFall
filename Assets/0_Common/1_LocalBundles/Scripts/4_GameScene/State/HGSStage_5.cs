using System.Collections;
using kgsh.debug.log;
using System.Collections.Generic;
using UnityEngine;
using KGSHLib;

public class HGSStage_5 : StateRoot
{
    public override void Enter(params object[] oParams)
    {
        //한번만 호출
        //Debug.Log("[HGSStage_5 Enter]");
        DebugMng.I?.D("[HGSStage_5 Enter]");
    }

    public override void Execute()
    {

    }

    public override void Exit()
    {

    }

    void OnDestroy()
    {

    }
}