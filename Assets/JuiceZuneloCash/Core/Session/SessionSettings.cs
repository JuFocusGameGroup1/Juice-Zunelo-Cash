using System;

namespace JuiceZuneloCash.Core.Session
{
    /// <summary>音乐/音效/震动 toggles of the 设置界面.</summary>
    [Serializable]
    public sealed class SessionSettings
    {
        public bool Music = true;
        public bool Sound = true;
        public bool Vibration = true;

        public SessionSettings Clone()
        {
            return new SessionSettings { Music = Music, Sound = Sound, Vibration = Vibration };
        }

        public void CopyFrom(SessionSettings other)
        {
            if (other == null)
            {
                return;
            }

            Music = other.Music;
            Sound = other.Sound;
            Vibration = other.Vibration;
        }
    }
}
