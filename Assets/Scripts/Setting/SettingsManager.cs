using Core;
using UnityEngine;

public class SettingsManager : SingletonMonoBehaviour<SettingsManager>
{
    public GameSettings settings;
    private GameSettings _runtimeSettings;

    protected override void OnAwake()
    {
        // Keep player preferences separate from the authored ScriptableObject defaults.
        _runtimeSettings = settings != null ? Instantiate(settings) : ScriptableObject.CreateInstance<GameSettings>();
        _runtimeSettings.hideFlags = HideFlags.DontSave;
        settings = _runtimeSettings;
        LoadSettings();
        ApplySettings();
    }

    public void ApplySettings()
    {
        NormalizeVolumes();
        AudioListener.volume = settings.masterVolume;
        SFXManager sfx = GetComponent<SFXManager>();
        if (sfx != null) sfx.UpdateEffectVolume(settings.effectVolume);
        Screen.fullScreen = settings.isFullScreen;
    }

    public void LoadSettings()
    {
        settings.masterVolume = PlayerPrefs.GetFloat("MasterVolume", settings.masterVolume);
        settings.effectVolume = PlayerPrefs.GetFloat("EffectVolume", settings.effectVolume);
        int defaultFullScreen = settings.isFullScreen ? 1 : 0;
        settings.isFullScreen = PlayerPrefs.GetInt("IsFullScreen", defaultFullScreen) == 1;
        NormalizeVolumes();
    }

    public void SaveSettings()
    {
        NormalizeVolumes();
        PlayerPrefs.SetFloat("MasterVolume", settings.masterVolume);
        PlayerPrefs.SetFloat("EffectVolume", settings.effectVolume);
        PlayerPrefs.SetInt("IsFullScreen", settings.isFullScreen ? 1 : 0);
        PlayerPrefs.Save();
    }

    private void NormalizeVolumes()
    {
        settings.masterVolume = ValidVolume(settings.masterVolume);
        settings.effectVolume = ValidVolume(settings.effectVolume);
    }

    private static float ValidVolume(float value) =>
        float.IsNaN(value) || float.IsInfinity(value) ? 1f : Mathf.Clamp01(value);

    private void OnDestroy()
    {
        if (_runtimeSettings != null) Destroy(_runtimeSettings);
    }
}