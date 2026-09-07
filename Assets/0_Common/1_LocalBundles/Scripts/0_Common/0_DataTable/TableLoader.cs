using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;

/// <summary>
/// 테이블 원본 JSON 텍스트를 가져온다.
/// 에디터에서는 TableDataJ 폴더를 직접 읽고, 빌드에서는 Addressable로 등록된
/// TableData/bin_{fileName}.bytes를 받아 복호화한다.
/// </summary>
public static class TableLoader
{
#if UNITY_EDITOR
    public static Task<string> LoadJsonAsync(string fileName)
    {
        //!< Application.dataPath는 메인 스레드에서만 접근 가능하므로 미리 계산해두고,
        //!< 실제 파일 읽기(느려질 수 있음)만 백그라운드 스레드로 넘긴다.
        var path = Path.Combine(Application.dataPath, "0_Common/1_LocalBundles/TableDataJ", fileName + ".json");
        return Task.Run(() => File.ReadAllText(path, System.Text.Encoding.UTF8));
    }
#else
    public static async Task<string> LoadJsonAsync(string fileName)
    {
        var handle = Addressables.LoadAssetAsync<TextAsset>("bin_" + fileName);
        var textAsset = await handle.Task;

        //!< TextAsset.bytes는 메인 스레드에서 미리 읽어두고, 복호화(순수 C# 연산)만 백그라운드로 넘긴다.
        var bytes = textAsset.bytes;
        var json = await Task.Run(() => TableCrypto.Decrypt(bytes, fileName + ".json"));

        Addressables.Release(handle);
        return json;
    }
#endif
}
