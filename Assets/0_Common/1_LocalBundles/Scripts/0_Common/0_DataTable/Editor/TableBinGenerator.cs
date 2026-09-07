using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

/// <summary>
/// TableDataJ/*.json을 암호화 + bytes로 변환해서 TableData/bin_{fileName}.bytes로 만들고
/// Addressable "TableData" 그룹에 등록한다(5. bin generate). Tools/Table/Bin Generator로 연다.
/// </summary>
public class TableBinGenerator : EditorWindow
{
    const string SourceFolder = "Assets/0_Common/1_LocalBundles/TableDataJ";
    const string OutputFolder = "Assets/0_Common/1_LocalBundles/TableData";
    const string AddressableGroupName = "TableData";

    readonly Dictionary<string, bool> _checked = new Dictionary<string, bool>();
    Vector2 _scroll;

    [MenuItem("Tools/Table/Bin Generator")]
    static void Open()
    {
        GetWindow<TableBinGenerator>("Table Bin Generator");
    }

    void OnEnable()
    {
        RefreshFileList();
    }

    void RefreshFileList()
    {
        _checked.Clear();
        foreach (var path in GetJsonFiles())
            _checked[path] = false;
    }

    static IEnumerable<string> GetJsonFiles()
    {
        if (!Directory.Exists(SourceFolder))
            return Enumerable.Empty<string>();

        return Directory.GetFiles(SourceFolder, "*.json").Select(p => p.Replace('\\', '/'));
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("변경할 JSON 선택 (선택 없으면 전체 진행)", EditorStyles.boldLabel);

        if (GUILayout.Button("목록 새로고침"))
            RefreshFileList();

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        foreach (var path in _checked.Keys.ToList())
            _checked[path] = EditorGUILayout.ToggleLeft(Path.GetFileName(path), _checked[path]);
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();

        if (GUILayout.Button("Bin 생성", GUILayout.Height(30)))
            Generate();
    }

    void Generate()
    {
        var selected = _checked.Where(kv => kv.Value).Select(kv => kv.Key).ToList();
        var targets = selected.Count > 0 ? selected : _checked.Keys.ToList();

        if (targets.Count == 0)
        {
            Debug.LogWarning("[TableBinGenerator] TableDataJ에 json 파일이 없습니다.");
            return;
        }

        Directory.CreateDirectory(OutputFolder);

        var group = GetOrCreateGroup();
        foreach (var sourcePath in targets)
            GenerateOne(sourcePath, group);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[TableBinGenerator] {targets.Count}개 파일 생성 완료.");
    }

    static void GenerateOne(string sourcePath, AddressableAssetGroup group)
    {
        var fileName = Path.GetFileNameWithoutExtension(sourcePath);
        var json = File.ReadAllText(sourcePath, System.Text.Encoding.UTF8);
        var encrypted = TableCrypto.Encrypt(json, fileName + ".json");

        var outputPath = $"{OutputFolder}/bin_{fileName}.bytes";
        File.WriteAllBytes(outputPath, encrypted);

        AssetDatabase.ImportAsset(outputPath, ImportAssetOptions.ForceUpdate);
        RegisterAddressable(outputPath, "bin_" + fileName, group);
    }

    static AddressableAssetGroup GetOrCreateGroup()
    {
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        var group = settings.FindGroup(AddressableGroupName);
        if (group == null)
        {
            group = settings.CreateGroup(AddressableGroupName, false, false, true, null,
                typeof(BundledAssetGroupSchema));

            var schema = group.GetSchema<BundledAssetGroupSchema>();
            //!< 이미 암호화된 바이트라 압축 효율이 없으므로 압축을 끈다.
            schema.Compression = BundledAssetGroupSchema.BundleCompressionMode.Uncompressed;
        }
        return group;
    }

    static void RegisterAddressable(string assetPath, string address, AddressableAssetGroup group)
    {
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        var guid = AssetDatabase.AssetPathToGUID(assetPath);
        var entry = settings.CreateOrMoveEntry(guid, group);
        entry.address = address;
    }
}
