using System;
using System.Collections.Generic;

/// <summary>MsgBox 버튼 종류. Custom은 labelKey/label을 그대로 표시하는 자유 버튼.</summary>
public enum MsgBoxButtonType
{
    Ok,
    Cancel,
    Apply,
    Custom,
}

/// <summary>
/// MsgBox에 표시할 버튼 하나. labelKey가 있으면 로컬라이제이션(String Table "Localize")을 쓰고,
/// 없으면 label을 그대로 표시한다(디버그/프로토타입용).
/// </summary>
public class MsgBoxButtonData
{
    public MsgBoxButtonType type;
    public string labelKey;
    public string label;
    public Action onClick;

    public MsgBoxButtonData(MsgBoxButtonType type, string labelKey = null, string label = null, Action onClick = null)
    {
        this.type = type;
        this.labelKey = labelKey;
        this.label = label;
        this.onClick = onClick;
    }
}

/// <summary>
/// MsgBoxField 큐에 등록하는 요청 하나. 버튼은 몇 개든(Ok/Cancel/Apply/Custom 조합) 구성 가능하다.
/// </summary>
public class MsgBoxRequest
{
    public string messageKey;
    public string message;
    public List<MsgBoxButtonData> buttons = new List<MsgBoxButtonData>();
}
