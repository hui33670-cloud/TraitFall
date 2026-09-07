using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using KGSHLib;

public class HSecurityMng : SecurityMng<HSecurityMng>
{
    protected HSecurityMng() { }

    private void Start()
    {
        Initialize(HGameInstance.I.securityKey, HGameInstance.I.securityKey.Substring(0, 128 / 8));
    }
}
