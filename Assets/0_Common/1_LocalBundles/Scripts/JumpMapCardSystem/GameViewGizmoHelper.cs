#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 게임 뷰(Game View)에서 캔버스 외곽선 라인 및 콜라이더 기즈모가 화면을 가리지 않도록
/// 기즈모(Gizmos) 표시 설정을 자동으로 비활성화해 주는 에디터 헬퍼.
/// </summary>
[InitializeOnLoad]
public static class GameViewGizmoHelper
{
    static GameViewGizmoHelper()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.delayCall += DisableGameViewGizmos;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredPlayMode)
        {
            DisableGameViewGizmos();
        }
    }

    [MenuItem("Tools/게임 뷰 기즈모(캔버스 및 콜라이더 라인) 끄기", false, 100)]
    public static void DisableGameViewGizmos()
    {
        try
        {
            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            // 1. GameView 처리
            var gvType = Type.GetType("UnityEditor.GameView, UnityEditor");
            if (gvType != null)
            {
                var windows = Resources.FindObjectsOfTypeAll(gvType);
                foreach (var w in windows)
                {
                    var f = gvType.GetField("m_Gizmos", flags);
                    if (f != null) f.SetValue(w, false);

                    var p = gvType.GetProperty("gizmos", flags);
                    if (p != null && p.CanWrite) p.SetValue(w, false, null);

                    ((EditorWindow)w).Repaint();
                }
            }

            // 2. PlayModeView 처리
            var playModeType = Type.GetType("UnityEditor.PlayModeView, UnityEditor");
            if (playModeType != null)
            {
                var windows = Resources.FindObjectsOfTypeAll(playModeType);
                foreach (var w in windows)
                {
                    var f = playModeType.GetField("m_ShowGizmos", flags);
                    if (f != null) f.SetValue(w, false);

                    var p = playModeType.GetProperty("showGizmos", flags);
                    if (p != null && p.CanWrite) p.SetValue(w, false, null);

                    ((EditorWindow)w).Repaint();
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[GameViewGizmoHelper] 기즈모 설정 처리 중 예외: {ex.Message}");
        }
    }
}
#endif
