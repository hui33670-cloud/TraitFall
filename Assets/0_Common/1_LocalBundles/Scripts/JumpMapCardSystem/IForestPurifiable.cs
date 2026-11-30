using UnityEngine;

/// <summary>
/// 숲 전용 '순풍 정화(PurifyWind)' 카드로 무력화·정화할 수 있는 함정 공통 인터페이스입니다.
/// </summary>
public interface IForestPurifiable
{
    bool IsPurified { get; }
    bool TryPurify(Vector3 sourcePos);
    void RestoreFromPurify();
}
