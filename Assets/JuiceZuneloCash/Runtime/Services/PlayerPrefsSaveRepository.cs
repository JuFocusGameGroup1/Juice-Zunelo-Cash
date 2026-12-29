using System;
using JuiceZuneloCash.Core.Save;
using JuiceZuneloCash.Core.Services;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Services
{
    /// <summary>Save data as JSON in PlayerPrefs. Swap for a server-backed repository later.</summary>
    public sealed class PlayerPrefsSaveRepository : ISaveRepository
    {
        private readonly string _key;

        public PlayerPrefsSaveRepository(string key = "juice.zunelo.cash.save")
        {
            _key = key;
        }

        public SaveData Load()
        {
            if (!PlayerPrefs.HasKey(_key))
            {
                return null;
            }

            string json = PlayerPrefs.GetString(_key, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(json);
                return data ?? null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Save] Could not parse save data, starting a new game: " + exception.Message);
                return null;
            }
        }

        public void Save(SaveData data)
        {
            data.Version = SaveData.CurrentVersion;
            PlayerPrefs.SetString(_key, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        public void Delete()
        {
            PlayerPrefs.DeleteKey(_key);
            PlayerPrefs.Save();
        }
    }
}
