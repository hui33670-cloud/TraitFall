using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class GoogleSheetTest : MonoBehaviour
{
    readonly string _googleSheetCsvUrl = "여기에_복사한_구글시트_CSV_주소를_넣으세요";

    [SerializeField] private TMP_InputField _inputField;
    [SerializeField] private Button _fetchButton;
    [SerializeField] private ScrollRect _scrollRect;
    [SerializeField] private GoogleSheetKeyValueItem _reserveItem;
    [SerializeField] private Button _SaveDbButton;

    readonly GoogleSheetDb _db = new GoogleSheetDb();
    readonly List<GoogleSheetEntry> _lastParsedEntries = new List<GoogleSheetEntry>();

    private void Awake()
    {
        // 버튼 클릭 시 데이터를 가져오는 코루틴을 실행하도록 이벤트를 연결합니다.
        _fetchButton.onClick.AddListener(() => StartCoroutine(DownloadGoogleSheetData()));
        _SaveDbButton.onClick.AddListener(() => SaveDataToDatabase());
    }

    private void OnDestroy()
    {
        _db.Close();
    }

    IEnumerator DownloadGoogleSheetData()
    {
        if(string.IsNullOrEmpty(_inputField.text) || _inputField.text.Equals(_googleSheetCsvUrl))
        {
            Debug.Log("주소 입력이 잘못되었습니다.");
            yield break;
        }

        _fetchButton.gameObject.SetActive(false);

        foreach (Transform child in _scrollRect.content) Destroy(child.gameObject);

        yield return null;

        Debug.Log("구글 문서에서 데이터를 가져오는 중...");

        // 웹서버(구글)에 데이터를 요청합니다.
        using (UnityWebRequest webRequest = UnityWebRequest.Get(_inputField.text))
        {
            // 데이터가 다운로드될 때까지 기다립니다.
            yield return webRequest.SendWebRequest();

            // 만약 인터넷 연결이 끊겼거나 주소가 틀려서 에러가 나면 처리합니다.
            if (webRequest.result == UnityWebRequest.Result.ConnectionError ||
                webRequest.result == UnityWebRequest.Result.ProtocolError)
            {
                Debug.LogError($"에러 발생: {webRequest.error}");
            }
            else
            {
                // 성공적으로 가져온 텍스트(CSV) 데이터입니다.
                string csvData = webRequest.downloadHandler.text;
                Debug.Log("데이터 가져오기 성공!");

                // 가져온 가공되지 않은 텍스트를 콘솔창에 먼저 보여줍니다.
                Debug.Log($"원본 CSV 데이터:\n{csvData}");

                // 한 줄씩 쪼개서 읽는 함수를 실행합니다.
                ParseCSVData(csvData);
            }
            _fetchButton.gameObject.SetActive(true);
        }
    }

    // 가져온 데이터를 콤마(,)와 엔터(줄바꿈) 기준으로 쪼개주는 함수입니다.
    void ParseCSVData(string csvText)
    {
        _lastParsedEntries.Clear();

        // 엔터(\n)를 기준으로 행(Row)을 나눕니다.
        string[] rows = csvText.Split('\n');

        // 첫 번째 줄(rows[0])은 제목(ID, Value)이므로 1번째 줄(데이터)부터 읽습니다.
        for (int i = 1; i < rows.Length; i++)
        {
            // 빈 줄이면 건너뜁니다.
            if (string.IsNullOrWhiteSpace(rows[i])) continue;

            // 콤마(,)를 기준으로 칸(Column)을 나눕니다.
            string[] columns = rows[i].Split(',');

            if (columns.Length >= 2)
            {
                string id = columns[0].Trim();     // 예: Gold
                string value = columns[1].Trim();  // 예: 500

                Debug.Log($"[게임 데이터 반영] 아이템: {id} / 수량: {value}");

                // 아이템을 생성하고 데이터를 설정합니다.
                GoogleSheetKeyValueItem newItem = Instantiate(_reserveItem, _scrollRect.content);
                newItem.SetData(id, value);

                _lastParsedEntries.Add(new GoogleSheetEntry { key = id, value = value });
            }
        }
    }

    void SaveDataToDatabase()
    {
        if (_lastParsedEntries.Count == 0)
        {
            Debug.Log("저장할 데이터가 없습니다. 먼저 데이터를 가져오세요.");
            return;
        }

        _db.SaveEntries(_lastParsedEntries);

        // 실제로 잘 저장됐는지 바로 다시 읽어서 확인합니다(테스트용).
        var loaded = _db.LoadEntries();
        Debug.Log($"GoogleSheet.db에 {_lastParsedEntries.Count}개 항목 저장 완료. (저장 후 조회: {loaded.Count}개)");
    }
}
