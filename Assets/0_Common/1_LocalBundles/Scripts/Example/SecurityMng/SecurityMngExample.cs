using KGSHLib;
using UnityEngine;

/// <summary>
/// KGSHLib.SecurityMng 사용 예제입니다.
/// </summary>
/// <remarks>
/// 역할:
/// 문자열을 AES(CBC, PKCS7) 로 암호화하고 다시 풉니다.
/// int 전용이 아니고, 0~255 제한도 없습니다. 평문은 아무 문자열이나 됩니다.
/// 본편 <c>HSecurityMng</c> / <c>HGameInstance.securityKey</c> 는 쓰지 않습니다.
///
/// 동작:
/// 1. <c>Initialize(secretKey, iv)</c> — 키는 32바이트, IV는 16바이트로 맞춥니다.
/// 2. <c>Encrypt(plain)</c> — 평문 → Base64 암호문.
/// 3. <c>Decrypt(cipher)</c> — Base64 → 평문. 실패하면 입력을 그대로 반환합니다.
///
/// 이 씬에서 확인하는 것:
/// - 암호문이 원문과 다른지
/// - 복호화가 원문과 같은지
///
/// 사용 위치:
/// 씬 <c>Assets/Scenes/Example/SecurityMng.unity</c> 만 Play 합니다.
/// 본편 빌드에는 넣지 않습니다. HUD는 <see cref="SecurityMngExampleHud"/> 입니다.
/// </remarks>
public class SecurityMngExample : SecurityMng<SecurityMngExample>
{
    public const string DemoSecretKey = "kgshlib-example-secret-key-32b!!";
    public const string DemoIvKey = "kgshlib-examp-iv";

    [Header("[암호]")]
    [Space(10f)]
    public string plainText = "KGSHLib Security 1000";
    public string cipherText = string.Empty;
    public string restoredText = string.Empty;
    public bool isRoundTripSame;

    /// <summary>싱글톤 생성자. 외부에서 new 하지 않습니다.</summary>
    protected SecurityMngExample() { }

    /// <summary>Unity 생성 직후. 이 예제에서는 할 일이 없습니다.</summary>
    void Awake()
    {
    }

    /// <summary>시작 시 키를 넣고 샘플을 암호화합니다.</summary>
    void Start()
    {
        Initialized();
    }

    /// <summary>매 프레임. 이 예제에서는 할 일이 없습니다.</summary>
    void Update()
    {
    }

    /// <summary>파괴 시 DLL 캐시를 비우고 Destroy 를 호출합니다.</summary>
    protected override void OnDestroy()
    {
        base.OnDestroy();
        Destroy();
    }

    //[사용자 정의 함수]=====================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================

    /// <summary>데모 키/IV 로 초기화한 뒤 샘플을 암호화합니다.</summary>
    public void Initialized()
    {
        Initialize(DemoSecretKey, DemoIvKey);
        EncryptSample();
    }

    /// <summary>정리. 이 예제에서는 할 일이 없습니다.</summary>
    public void Destroy()
    {
    }

    /// <summary>평문을 암호화하고 다시 풀어, 왕복 일치를 저장합니다.</summary>
    public void EncryptSample()
    {
        cipherText = Encrypt(plainText);
        restoredText = Decrypt(cipherText);
        isRoundTripSame = restoredText == plainText;
    }

    //[오버라이드 함수]======================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================


    //[버튼 정의 함수]=======================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
}
