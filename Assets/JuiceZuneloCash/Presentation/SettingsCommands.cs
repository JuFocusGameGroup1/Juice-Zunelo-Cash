using JuiceZuneloCash.Core.Session;

namespace JuiceZuneloCash.Presentation
{
    /// <summary>设置开关状态切换规则（纯函数，不依赖 MonoBehaviour）。</summary>
    public static class SettingsCommands
    {
        public static SessionSettings Toggle(SessionSettings current, int index)
        {
            SessionSettings next = current.Clone();
            if (index == 0)
            {
                next.Music = !next.Music;
            }
            else if (index == 1)
            {
                next.Sound = !next.Sound;
            }
            else
            {
                next.Vibration = !next.Vibration;
            }

            return next;
        }
    }
}
