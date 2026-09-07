using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Singleton 예제 HUD. 인스턴스 있음/없음과 상태 변경, Destroy/재생성을 묶습니다.
/// </summary>
public class SingletonExampleHud : MonoBehaviour
{
    [Header("[표시]")]
    [Space(10f)]
    public TMP_Text instanceText;
    public TMP_Text statusText;

    [Header("[버튼]")]
    [Space(10f)]
    public Button changeStatusButton;
    public Button destroyButton;
    public Button recreateButton;

    [Header("[HUD]")]
    [Space(10f)]
    public string nextStatus = "clicked";

    /// <summary>시작 시 버튼과 표시를 연결합니다.</summary>
    void Start()
    {
        Initialized();
    }

    /// <summary>인스턴스 있음/없음에 맞춰 글과 버튼을 갱신합니다.</summary>
    void Update()
    {
        RefreshTexts();
        RefreshButtons();
    }

    /// <summary>파괴 시 버튼 리스너를 뗍니다.</summary>
    void OnDestroy()
    {
        Destroy();
    }

    //[사용자 정의 함수]=====================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================

    /// <summary>버튼을 묶고 첫 표시를 맞춥니다.</summary>
    public void Initialized()
    {
        BindButtons();
        RefreshTexts();
        RefreshButtons();
    }

    /// <summary>버튼 클릭 리스너를 제거합니다.</summary>
    public void Destroy()
    {
        UnbindButtons();
    }

    /// <summary>상태 변경 / Destroy / 재생성 버튼을 연결합니다.</summary>
    void BindButtons()
    {
        if (changeStatusButton != null)
            changeStatusButton.onClick.AddListener(OnChangeStatusClicked);
        if (destroyButton != null)
            destroyButton.onClick.AddListener(OnDestroyClicked);
        if (recreateButton != null)
            recreateButton.onClick.AddListener(OnRecreateClicked);
    }

    /// <summary>버튼 클릭 리스너를 뗍니다.</summary>
    void UnbindButtons()
    {
        if (changeStatusButton != null)
            changeStatusButton.onClick.RemoveListener(OnChangeStatusClicked);
        if (destroyButton != null)
            destroyButton.onClick.RemoveListener(OnDestroyClicked);
        if (recreateButton != null)
            recreateButton.onClick.RemoveListener(OnRecreateClicked);
    }

    /// <summary>I 있음/없음과 status 를 라벨에 씁니다.</summary>
    void RefreshTexts()
    {
        bool hasInstance = SingletonExample.I != null;
        if (instanceText != null)
            instanceText.text = "싱글톤 = " + (hasInstance ? "있음" : "없음");
        if (statusText != null)
            statusText.text = "상태 = " + (hasInstance ? SingletonExample.I.status : "(null)");
    }

    /// <summary>인스턴스가 있으면 변경/Destroy, 없으면 재생성만 켭니다.</summary>
    void RefreshButtons()
    {
        bool hasInstance = SingletonExample.I != null;
        if (changeStatusButton != null)
            changeStatusButton.gameObject.SetActive(hasInstance);
        if (destroyButton != null)
            destroyButton.gameObject.SetActive(hasInstance);
        if (recreateButton != null)
            recreateButton.gameObject.SetActive(!hasInstance);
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

    /// <summary>같은 인스턴스의 status 를 HUD 값으로 바꿉니다.</summary>
    public void OnChangeStatusClicked()
    {
        if (SingletonExample.I != null)
            SingletonExample.I.SetStatus(nextStatus);
    }

    /// <summary>싱글톤 오브젝트를 파괴해 I 를 비웁니다.</summary>
    public void OnDestroyClicked()
    {
        if (SingletonExample.I != null)
            Destroy(SingletonExample.I.gameObject);
    }

    /// <summary>I 가 없을 때 새 오브젝트를 만들어 다시 찾게 합니다.</summary>
    public void OnRecreateClicked()
    {
        if (SingletonExample.I != null)
            return;

        var singletonObject = new GameObject("SingletonExample");
        singletonObject.AddComponent<SingletonExample>();
    }
}
