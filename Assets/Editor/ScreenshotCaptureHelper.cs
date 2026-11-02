using System.Collections;
using System.IO;
using UnityEngine;

public class ScreenshotCaptureHelper : MonoBehaviour
{
    public static void TriggerCapture(string outputPath)
    {
        TriggerCaptureDelayed(outputPath, 0f);
    }

    public static void TriggerCaptureDelayed(string outputPath, float delay)
    {
        var go = new GameObject("ScreenshotCaptureHelper");
        var helper = go.AddComponent<ScreenshotCaptureHelper>();
        helper.targetPath = outputPath;
        helper.delaySeconds = delay;
    }

    public string targetPath = "Assets/Screenshots/gameview_full_ui.png";
    public float delaySeconds = 0f;

    private IEnumerator Start()
    {
        if (delaySeconds > 0f)
        {
            yield return new WaitForSecondsRealtime(delaySeconds);
        }
        yield return new WaitForEndOfFrame();
        var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
        tex.Apply();
        var dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
        File.WriteAllBytes(targetPath, tex.EncodeToPNG());
        Destroy(tex);
        Debug.Log("[ScreenshotCaptureHelper] Captured full GameView to: " + targetPath);
        Destroy(gameObject);
    }
}
