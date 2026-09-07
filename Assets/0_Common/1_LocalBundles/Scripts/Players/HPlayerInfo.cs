using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;


[Serializable]
/// <summary>
/// 서버에서 받은 유저정보 저장 클래스
/// 플레이어 만들때 이 정보를 가져가 플레이어에 저장합니다.
/// </summary>
public class HPlayerInfo : ICloneable
{
    /// <summary>
    /// 닉네임
    /// </summary>
    public string nickName;

    /// <summary>
    /// 아이디
    /// </summary>
    public string id;
    

    /// <summary>
    /// 캐릭터 번호요!
    /// </summary>
    public int charNum;

    
    /// <summary>
    /// 총알 타입
    /// </summary>
    public int bulletType;

    /// <summary>
    /// 골드
    /// </summary>
    public int gold;

    /// <summary>
    /// 서버에 저장되어진 인덱스 아이디
    /// </summary>
    public int uid;
    

    //[사용자 정의 함수]==================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================


    public void Initialized()
    {
        nickName = string.Empty;
        id = string.Empty;
        charNum = -100;
        bulletType = -100;
        gold = -100;
}


    public void Destroy()
    {


    }

    /// <summary>
    /// 깊은 복사
    /// </summary>
    public object Clone()
    {
        HPlayerInfo clonedInfo = new HPlayerInfo();

        clonedInfo.nickName = nickName;
        clonedInfo.id = id;
        clonedInfo.charNum = charNum;
        clonedInfo.bulletType = bulletType;
        clonedInfo.gold = gold;
        clonedInfo.uid = uid;

        return clonedInfo;
    }
}
