using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Mergifence.Editor
{
    /// <summary>
    /// Antigravity의 unity-mcp(Stdio) 서버와 자동으로 즉시 연결되도록
    /// MCP for Unity 브릿지를 Stdio 모드로 설정하고 자동 시작합니다.
    /// </summary>
    public static class UnityMcpAutoBridge
    {
        private const string UseHttpTransportKey = "MCPForUnity.UseHttpTransport";

        [InitializeOnLoadMethod]
        private static void EnsureStdioBridgeRunning()
        {
            EditorApplication.delayCall += () =>
            {
                try
                {
                    if (EditorPrefs.GetBool(UseHttpTransportKey, true))
                    {
                        EditorPrefs.SetBool(UseHttpTransportKey, false);
                    }

                    Type hostType = Type.GetType("MCPForUnity.Editor.Services.Transport.Transports.StdioBridgeHost, MCPForUnity.Editor");
                    if (hostType == null) return;

                    PropertyInfo isRunningProp = hostType.GetProperty("IsRunning", BindingFlags.Public | BindingFlags.Static);
                    bool running = isRunningProp != null && (bool)isRunningProp.GetValue(null);
                    if (running) return;

                    // EditorConfigurationCache가 캐시한 UseHttpTransport 값도 갱신
                    Type cacheType = Type.GetType("MCPForUnity.Editor.Helpers.EditorConfigurationCache, MCPForUnity.Editor");
                    if (cacheType != null)
                    {
                        PropertyInfo instProp = cacheType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                        object cacheInst = instProp?.GetValue(null);
                        MethodInfo setHttp = cacheType.GetMethod("SetUseHttpTransport", BindingFlags.Public | BindingFlags.Instance);
                        if (cacheInst != null && setHttp != null) setHttp.Invoke(cacheInst, new object[] { false });
                    }

                    MethodInfo startMethod = hostType.GetMethod("StartAutoConnect", BindingFlags.Public | BindingFlags.Static);
                    if (startMethod != null)
                    {
                        startMethod.Invoke(null, null);
                        Debug.Log("[UnityMcpAutoBridge] MCP for Unity Stdio 브릿지 자동 연결 완료!");
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[UnityMcpAutoBridge] 자동 연결 확인 중 알림: {ex.GetBaseException().Message}");
                }
            };
        }
    }
}
