using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Serialization;

namespace kgsh.localization
{
    /// <summary>
    /// LocalizedString의 StringChanged 이벤트를 구독해서 TMP 텍스트를 갱신합니다.
    /// 로케일 변경 시(LocalizationSettings.SelectedLocaleChanged)에도 명시적으로 다시 불러옵니다.
    /// [ExecuteAlways]로 에디트 모드(Play 전)에서도 인스펙터에 설정한 키의 값을 미리 보여줍니다.
    /// 코드에서 키를 지정할 때는 <see cref="SetKey"/>를 씁니다(테이블 이름 매직 스트링 없음).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TextMeshProUGUI))]
    public class TextLocalizer : MonoBehaviour
    {
        [SerializeField]
        [FormerlySerializedAs("stringReference")]
        LocalizedString _stringReference = new LocalizedString();

#if UNITY_EDITOR
        [SerializeField]
        [Tooltip("에디트 모드(Play 전) 미리보기 언어 코드입니다. 비우면 Project Locale을 사용하며, Play 중에는 항상 무시됩니다. (드롭다운은 TextLocalizerEditor 제공)")]
        string _editorPreviewLocaleCode = "ko-KR";
#endif

        TextMeshProUGUI _text;

        /// <summary>지정한 테이블에서 key로 문자열을 지정하고 즉시 갱신합니다.</summary>
        public void SetKey(string key, LocalizeTable table = LocalizeTable.Localize)
        {
            _stringReference.SetReference(TableName(table), key);
            _stringReference.RefreshString();
        }

        static string TableName(LocalizeTable table) => table switch
        {
            LocalizeTable.Localize => "Localize",
            _ => table.ToString(),
        };

        void OnEnable()
        {
            if (_text == null)
                _text = GetComponent<TextMeshProUGUI>();

            _stringReference.StringChanged += OnStringChanged;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

#if UNITY_EDITOR
            if (!Application.isPlaying && TryEditorPreview())
                return;
#endif
            _stringReference.RefreshString();
        }

        void OnDisable()
        {
            _stringReference.StringChanged -= OnStringChanged;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        }

        void OnLocaleChanged(Locale locale)
        {
            _stringReference.RefreshString();
        }

        void OnStringChanged(string value)
        {
            if (_text != null)
                _text.text = value;
        }

#if UNITY_EDITOR
        // 인스펙터에서 테이블/키/미리보기 언어를 바꾸는 즉시 반영합니다.
        void OnValidate()
        {
            if (!isActiveAndEnabled || _stringReference == null || _stringReference.IsEmpty)
                return;

            if (_text == null)
                _text = GetComponent<TextMeshProUGUI>();

            if (Application.isPlaying)
            {
                _stringReference.RefreshString();
                return;
            }

            if (!TryEditorPreview())
                _stringReference.RefreshString();
        }

        /// <summary>_editorPreviewLocale 언어로 문자열을 직접 조회해 표시합니다. 언어 미지정/미설정이면 false.</summary>
        bool TryEditorPreview()
        {
            if (string.IsNullOrEmpty(_editorPreviewLocaleCode) || !LocalizationSettings.HasSettings)
                return false;

            // 테이블/키가 비어 있으면 조회 시 ArgumentException이 발생하므로(빌드 중 씬 로드 시에도 실패 원인) 건너뜁니다.
            if (_stringReference == null || _stringReference.IsEmpty)
                return false;

            var locale = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(_editorPreviewLocaleCode));
            if (locale == null)
                return false;

            var op = LocalizationSettings.StringDatabase.GetLocalizedStringAsync(
                _stringReference.TableReference,
                _stringReference.TableEntryReference,
                locale,
                FallbackBehavior.UseProjectSettings);

            if (op.IsDone)
                ApplyPreview(op.Result);
            else
                op.Completed += h => ApplyPreview(h.Result);

            return true;
        }

        void ApplyPreview(string value)
        {
            if (this != null && _text != null)
                _text.text = value;
        }
#endif
    }
}
