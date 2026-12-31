using System;
using JuiceZuneloCash.Core.Analytics;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Services
{
    /// <summary>
    /// JNI transport matching RingAnalytics' native protocol: command "buryPoint" with
    /// _1 = eventName, _2 = parameter JSON string, wrapped in UnityAndroidData fields and passed
    /// to a static Java method. Java class and method names are supplied by the host project.
    /// </summary>
    public sealed class AndroidBuryPointTransport : IAnalyticsTransport
    {
        private readonly string _javaClassName;
        private readonly string _methodName;

        public AndroidBuryPointTransport(string javaClassName, string methodName)
        {
            _javaClassName = javaClassName;
            _methodName = methodName;
        }

        public void Send(string eventName, string parametersJson)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (string.IsNullOrEmpty(_javaClassName) || string.IsNullOrEmpty(_methodName))
            {
                return;
            }

            try
            {
                string json = JsonUtility.ToJson(new UnityAndroidData
                {
                    yXhgBGtA6O86Fd_0 = "buryPoint",
                    yXhgBGtA6O86Fd_1 = eventName,
                    yXhgBGtA6O86Fd_2 = parametersJson,
                });
                using (var bridge = new AndroidJavaClass(_javaClassName))
                {
                    bridge.CallStatic<string>(_methodName, json);
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("[Analytics] buryPoint JNI failed: " + error.Message);
            }
#endif
        }

        [Serializable]
        private sealed class UnityAndroidData
        {
            public string yXhgBGtA6O86Fd_0;
            public string yXhgBGtA6O86Fd_1;
            public string yXhgBGtA6O86Fd_2;
            public string yXhgBGtA6O86Fd_3 = "";
            public string yXhgBGtA6O86Fd_4 = "";
            public string yXhgBGtA6O86Fd_5 = "";
            public string yXhgBGtA6O86Fd_6 = "";
        }
    }
}
