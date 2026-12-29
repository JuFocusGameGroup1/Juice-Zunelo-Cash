// Bootstrap for MCP for Unity (com.coplaydev.unity-mcp).
// Starts the stdio bridge on every domain load so external MCP clients (ZCode) can
// connect without opening Window > MCP for Unity manually. Also flips the package's
// official AutoStartOnLoad switch so the MCP window shows the correct state.
// Added 2026-12-23 during unity-mcp setup — delete this file to disable auto-start.
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

internal static class McpForUnityAutoStartBootstrap
{
    private const string AutoStartPref = "MCPForUnity.AutoStartOnLoad";

    [InitializeOnLoadMethod]
    private static void StartBridgeOnLoad()
    {
        Type hostType = null;
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            hostType = assembly.GetType("MCPForUnity.Editor.Services.Transport.Transports.StdioBridgeHost", false);
            if (hostType != null)
            {
                break;
            }
        }

        if (hostType == null)
        {
            return;
        }

        EditorPrefs.SetBool(AutoStartPref, true);
        try
        {
            var isRunning = hostType.GetProperty("IsRunning", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as bool?;
            if (isRunning == true)
            {
                return;
            }

            hostType.GetMethod("StartAutoConnect", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
            var getPort = hostType.GetMethod("GetCurrentPort", BindingFlags.Public | BindingFlags.Static);
            Debug.Log($"[McpForUnityAutoStartBootstrap] stdio bridge started on port {getPort?.Invoke(null, null)}");
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[McpForUnityAutoStartBootstrap] bridge auto-start failed: {ex.Message}");
        }
    }
}
