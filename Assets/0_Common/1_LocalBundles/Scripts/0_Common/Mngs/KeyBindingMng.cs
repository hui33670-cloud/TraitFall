using KGSHLib;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 키바인딩 저장/로드/중복검사 매니저.
/// </summary>
public class KeyBindingMng : Singleton<KeyBindingMng>
{
    /// <summary>
    /// 리바인딩 대상 Input Actions 에셋 (인스펙터에서 HPlayerControls.inputactions 할당)
    /// </summary>
    [SerializeField] private InputActionAsset _playerControls;

    /// <summary>리바인딩 대상 Input Actions 에셋. KeyBindingPanel이 액션맵 순회에 사용한다.</summary>
    public InputActionAsset PlayerControls => _playerControls;

    protected KeyBindingMng() { }

    void Start()
    {
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>
    /// 저장된 바인딩 오버라이드를 불러와 적용합니다. 저장된 값이 없으면 에셋 원본 바인딩을 그대로 둡니다.
    /// </summary>
    public void Initialize()
    {
        var save = HLocalDBMng.I.LoadJson<KeyBindingSave>(LocalDbCategory.Settings, LocalDbRowKey.KeyBindings);
        if (save != null && !string.IsNullOrEmpty(save.overridesJson))
            _playerControls.LoadBindingOverridesFromJson(save.overridesJson);
    }

    /// <summary>
    /// bindingIndex의 바인딩을 newPath로 변경합니다. 같은 액션맵의 다른 바인딩이 이미 newPath를 쓰고 있으면 거부합니다.
    /// </summary>
    public bool TryRebind(InputAction action, int bindingIndex, string newPath, out string errorMessage)
    {
        var bindings = action.actionMap.bindings;
        for (int i = 0; i < bindings.Count; i++)
        {
            if (i == bindingIndex)
                continue;

            if (bindings[i].effectivePath == newPath)
            {
                errorMessage = "이미 사용 중인 키입니다.";
                return false;
            }
        }

        action.ApplyBindingOverride(bindingIndex, newPath);
        Save();
        errorMessage = null;
        return true;
    }

    void Save()
    {
        var save = new KeyBindingSave { overridesJson = _playerControls.SaveBindingOverridesAsJson() };
        HLocalDBMng.I.SaveJson(LocalDbCategory.Settings, LocalDbRowKey.KeyBindings, save);
    }

    [System.Serializable]
    class KeyBindingSave
    {
        public string overridesJson;
    }
}
