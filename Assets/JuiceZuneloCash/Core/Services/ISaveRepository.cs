using JuiceZuneloCash.Core.Save;

namespace JuiceZuneloCash.Core.Services
{
    /// <summary>Persistence boundary; PlayerPrefs today, a server later.</summary>
    public interface ISaveRepository
    {
        /// <summary>The stored save or null when there is none.</summary>
        SaveData Load();

        void Save(SaveData data);

        void Delete();
    }
}
