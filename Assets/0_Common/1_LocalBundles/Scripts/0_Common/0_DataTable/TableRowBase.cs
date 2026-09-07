using System;

/// <summary>
/// 테이블 행(row) 클래스들의 공통 베이스. 인터페이스가 아니라 추상 클래스인 이유:
/// JsonUtility는 public 필드만 파싱하고 프로퍼티는 못 읽는데, C#은 필드로 인터페이스
/// 멤버를 구현할 수 없다. 베이스 클래스면 필드를 그대로 상속시킬 수 있어 파싱이 유지된다.
/// </summary>
[Serializable]
public abstract class TableRowBase
{
    public int iID;

    /// <summary>
    /// JsonUtility 파싱 직후(iID 필터링 전) 한 번 호출된다. JSON에 없는 계산/파생 필드는
    /// 여기서 채운다. 필요한 row 클래스에서만 오버라이드하면 된다.
    /// </summary>
    public virtual void OnParsed() { }
}
