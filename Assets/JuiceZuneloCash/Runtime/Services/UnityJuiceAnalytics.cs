using JuiceZuneloCash.Core.Analytics;
using JuiceZuneloCash.Core.Withdraw;
using JuiceZuneloCash.Runtime.Board;
using JuiceZuneloCash.Runtime.Bootstrap;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Services
{
    /// <summary>
    /// Unity-side hooks for《网赚果汁合成_埋点文档》: app_open (cold/warm), page_home, game_home,
    /// user_logout / app_close, 30-minute health ping (non-iOS), error_log, level session lifecycle
    /// and activity_withdraw task quarters. Marks transport ready once session, board and UI exist.
    /// </summary>
    [DefaultExecutionOrder(600)]
    public sealed class UnityJuiceAnalytics : MonoBehaviour
    {
        public const double HealthIntervalSeconds = 1800d;
        public const double WithdrawCheckIntervalSeconds = 1d;

        public string OpenSource { get; set; } = "normal";

        private GameBoot _boot;
        private BoardController _board;
        private bool _focused = true, _paused, _foreground = true, _quitting, _lifecycleStarted, _attached;
        private double _foregroundStart, _lastHealthAt, _lastWithdrawCheckAt;

        public void Initialize(GameBoot boot)
        {
            Detach();
            _boot = boot;
            _board = boot.Board;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
            if (_boot.Session != null)
            {
                _boot.Session.Levels.LevelChanged += OnLevelChanged;
                _boot.Session.Withdraw.ProgressChanged += OnWithdrawProgressChanged;
            }

            if (_board != null)
            {
                _board.Failed += OnBoardFailed;
            }

            _attached = true;

            double now = Time.realtimeSinceStartupAsDouble;
            if (!_lifecycleStarted)
            {
                _foregroundStart = now;
                _lastHealthAt = now;
                _lastWithdrawCheckAt = now;
                _lifecycleStarted = true;
            }

            JuiceAnalytics analytics = boot.JuiceAnalytics;
            analytics.LevelStarted();
            analytics.Track(AnalyticsEvents.AppOpen, new JObject
            {
                ["start_type"] = "cold_start",
                ["open_source"] = OpenSource ?? "normal",
            });
            analytics.Track(AnalyticsEvents.PageHome);
            analytics.Home(JuiceAnalytics.Inventory(boot.Session.Inventory));
            analytics.SetTransportReady(true);
            CheckWithdrawTask();
        }

        private void Update()
        {
            if (_boot == null || !_attached)
            {
                return;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            if (Application.platform != RuntimePlatform.IPhonePlayer && now - _lastHealthAt >= HealthIntervalSeconds)
            {
                _lastHealthAt = now;
                _boot.JuiceAnalytics.Track(AnalyticsEvents.Health);
            }

            if (now - _lastWithdrawCheckAt >= WithdrawCheckIntervalSeconds)
            {
                _lastWithdrawCheckAt = now;
                CheckWithdrawTask();
            }
        }

        private void OnLevelChanged(int level)
        {
            if (_boot == null)
            {
                return;
            }

            _boot.JuiceAnalytics.LevelPassed();
            _boot.JuiceAnalytics.LevelStarted();
        }

        private void OnBoardFailed()
        {
            _boot?.JuiceAnalytics.LevelFailed("warning_line");
        }

        private void OnWithdrawProgressChanged() => CheckWithdrawTask();

        private void CheckWithdrawTask()
        {
            if (_boot == null || _boot.Session == null)
            {
                return;
            }

            var session = _boot.Session;
            WithdrawController withdraw = session.Withdraw;
            int stage;
            double ratio;
            switch (withdraw.Stage)
            {
                case WithdrawStage.LevelRequirement:
                {
                    stage = 1;
                    LevelDisplayInfo display = session.GetLevelDisplay();
                    ratio = display.TargetActualLevel > 0
                        ? Mathf.Clamp01((float)(display.ActualLevel / display.TargetActualLevel))
                        : 1f;
                    break;
                }

                case WithdrawStage.Eligibility:
                    stage = 2;
                    ratio = withdraw.EligibilityProgress;
                    break;

                case WithdrawStage.IdentityVerification:
                    stage = 3;
                    ratio = withdraw.IdentityProgress;
                    break;

                default:
                    return;
            }

            int cycle = System.Math.Max(1, withdraw.CompletedWithdrawals + 1);
            if (_boot.JuiceAnalytics.WithdrawalProgress(session.WithdrawAnalytics, cycle, stage, ratio))
            {
                session.MarkDirty();
            }
        }

        private JObject Items() =>
            JuiceAnalytics.Inventory(_boot?.Session != null ? _boot.Session.Inventory : null);

        private void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
            {
                return;
            }

            _boot?.JuiceAnalytics.Track(AnalyticsEvents.GameErrorLog, new JObject
            {
                ["error_type"] = "game",
                ["error_code"] = "",
                ["error_msg"] = message,
            });
        }

        private void OnApplicationFocus(bool value)
        {
            _focused = value;
            UpdateForeground();
        }

        private void OnApplicationPause(bool value)
        {
            _paused = value;
            UpdateForeground();
        }

        private void UpdateForeground()
        {
            bool next = _focused && !_paused;
            if (next == _foreground || _boot == null || _quitting)
            {
                return;
            }

            if (!next)
            {
                Logout("background");
            }
            else
            {
                _foreground = true;
                _foregroundStart = Time.realtimeSinceStartupAsDouble;
                _boot.JuiceAnalytics.Track(AnalyticsEvents.AppOpen, new JObject
                {
                    ["start_type"] = "warm_start",
                    ["open_source"] = OpenSource ?? "normal",
                });
                _boot.JuiceAnalytics.Track(AnalyticsEvents.PageHome);
            }
        }

        private void Logout(string type)
        {
            if (!_foreground || _boot == null)
            {
                return;
            }

            _boot.JuiceAnalytics.Track(AnalyticsEvents.UserLogout, new JObject
            {
                ["logout_type"] = type,
                ["items_detail"] = Items(),
                ["online_duration"] = System.Math.Max(0L, (long)(Time.realtimeSinceStartupAsDouble - _foregroundStart)),
            });
            _foreground = false;
        }

        private void OnApplicationQuit()
        {
            _quitting = true;
            _boot?.JuiceAnalytics.Track(AnalyticsEvents.AppClose);
            Logout("normal");
            Detach();
        }

        private void OnDisable()
        {
            if (!_quitting && Application.isPlaying && _boot != null)
            {
                Logout("normal");
            }

            Detach();
        }

        private void Detach()
        {
            if (!_attached)
            {
                return;
            }

            Application.logMessageReceived -= OnLog;
            if (_boot != null && _boot.Session != null)
            {
                _boot.Session.Levels.LevelChanged -= OnLevelChanged;
                _boot.Session.Withdraw.ProgressChanged -= OnWithdrawProgressChanged;
            }

            if (_board != null)
            {
                _board.Failed -= OnBoardFailed;
            }

            _attached = false;
        }
    }
}
