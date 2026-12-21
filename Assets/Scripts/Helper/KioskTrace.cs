using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 결제/화면 전환 추적 로그
/// - 빌드 폴더 옆 KioskLogs/trace_날짜.log 에 한 줄씩 기록 (재부팅해도 유지)
/// - 카드 응답 원문은 개인정보/결제정보라서 남기지 않는다
/// </summary>
public static class KioskTrace
{
    private const int KeepDays = 90;
    private static bool _cleaned;

    private static string FolderPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "KioskLogs"));

    /// <summary>
    /// 추적 로그 한 줄 기록 (실패해도 키오스크 흐름에는 영향 없음)
    /// </summary>
    public static void Write(string tag, string message)
    {
        string text = (message ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
        Debug.Log($"[{tag}] {text}");

        try
        {
            Directory.CreateDirectory(FolderPath);
            CleanOldFilesOnce();

            DateTime now = DateTime.Now;
            string path = Path.Combine(FolderPath, $"trace_{now:yyyyMMdd}.log");
            File.AppendAllText(path, $"[{now:yyyy-MM-dd HH:mm:ss.fff}] [{tag}] {text}\n", Encoding.UTF8);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Trace] 로그 기록 실패: {e.Message}");
        }
    }

    private static void CleanOldFilesOnce()
    {
        if (_cleaned) return;
        _cleaned = true;

        foreach (string file in Directory.GetFiles(FolderPath, "trace_*.log"))
        {
            if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-KeepDays))
                File.Delete(file);
        }
    }
}
