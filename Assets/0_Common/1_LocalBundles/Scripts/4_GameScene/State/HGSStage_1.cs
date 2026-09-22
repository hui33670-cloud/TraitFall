using System.Collections;
using kgsh.debug.log;
using System.Collections.Generic;
using UnityEngine;
using KGSHLib;

public class HGSStage_1 : StateRoot
{
    public override void Enter(params object[] oParams)
    {
        //한번만 호출
        //Debug.Log("[HGSStage_1 Enter]");
        DebugMng.I?.D("[HGSStage_1 Enter]");
    }

    public override void Execute()
    {
         //Debug.Log("[HGSStage_1 Execute]");
    }

    public override void Exit()
    {

    }

    void OnDestroy()
    {

    }
}