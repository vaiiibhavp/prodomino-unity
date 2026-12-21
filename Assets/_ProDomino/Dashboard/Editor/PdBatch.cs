using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace ProDomino.Dashboard.Editor
{
    // Command-line entry point: runs the editor methods named in PD_BATCH (space separated,
    // "Class.Method" inside ProDomino.Dashboard.Editor) in one batchmode session.
    // Unity.exe -batchmode -quit -projectPath . -executeMethod ProDomino.Dashboard.Editor.PdBatch.Run
    internal static class PdBatch
    {
        public static void Run()
        {
            var list = Environment.GetEnvironmentVariable("PD_BATCH") ?? "";
            var failed = false;
            foreach (var entry in list.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var dot = entry.LastIndexOf('.');
                var type = typeof(PdBatch).Assembly.GetType("ProDomino.Dashboard.Editor." + entry.Substring(0, dot));
                var method = type?.GetMethod(entry.Substring(dot + 1), BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (method == null) { Debug.LogError("PD_BATCH missing " + entry); failed = true; continue; }
                try { method.Invoke(null, null); Debug.Log("PD_BATCH ok " + entry); }
                catch (Exception e) { Debug.LogError("PD_BATCH failed " + entry + ": " + (e.InnerException ?? e)); failed = true; }
            }
            if (Application.isBatchMode) EditorApplication.Exit(failed ? 1 : 0);
        }
    }
}
