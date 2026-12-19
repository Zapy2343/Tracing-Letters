using UnityEngine;

/// <summary>Storage boundary for local progress. Tests can supply an isolated in-memory store.</summary>
public interface IGameSaveStore
{
    int GetInt(string key, int fallback);
    float GetFloat(string key, float fallback);
    string GetString(string key, string fallback);
    void SetInt(string key, int value);
    void SetFloat(string key, float value);
    void SetString(string key, string value);
    void DeleteKey(string key);
    void Save();
}

internal sealed class PlayerPrefsStore : IGameSaveStore
{
    public static readonly PlayerPrefsStore Local = new PlayerPrefsStore();
    public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
    public float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);
    public string GetString(string key, string fallback) => PlayerPrefs.GetString(key, fallback);
    public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
    public void SetFloat(string key, float value) => PlayerPrefs.SetFloat(key, value);
    public void SetString(string key, string value) => PlayerPrefs.SetString(key, value);
    public void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);
    public void Save() => PlayerPrefs.Save();
}
