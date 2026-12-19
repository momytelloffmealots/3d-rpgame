using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MenuAudioManager : MonoBehaviour
{
    [Header("Default Settings")]
    [Range(0.0001f, 1f)] public float defaultBgmVolume = 0.25f;
    [Range(0.0001f, 1f)] public float defaultSfxVolume = 1f;

    [Header("UI References")]
    public Slider bgmSlider;
    public Slider sfxSlider;
    public Toggle muteBgmToggle;
    public Toggle muteSfxToggle;
    public TMP_Text bgmValueText;
    public TMP_Text sfxValueText;
    private AudioManager audioManager;
    private AudioSettingsTabs tabs;

    private void OnEnable()
    {
        if (bgmSlider != null)
        {
            bgmSlider.minValue = 0f;
            bgmSlider.onValueChanged.AddListener(SetBGMVolume);
        }
        if (sfxSlider != null)
        {
            sfxSlider.minValue = 0f;
            sfxSlider.onValueChanged.AddListener(SetSFXVolume);
        }
        if (muteBgmToggle != null) muteBgmToggle.onValueChanged.AddListener(ToggleMuteBGM);
        if (muteSfxToggle != null) muteSfxToggle.onValueChanged.AddListener(ToggleMuteSFX);
        audioManager = AudioManager.GetOrCreate();
        if (Application.isPlaying && tabs == null && bgmSlider != null && sfxSlider != null &&
            sfxSlider.transform.parent.parent.Find("Btn_Back") != null)
            tabs = new AudioSettingsTabs(audioManager, bgmSlider, sfxSlider);
        audioManager.OnVolumeChanged += OnAudioChanged;
        RefreshUIAndAudio();
    }

    private void OnDisable()
    {
        if (bgmSlider != null) bgmSlider.onValueChanged.RemoveListener(SetBGMVolume);
        if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(SetSFXVolume);
        if (muteBgmToggle != null) muteBgmToggle.onValueChanged.RemoveListener(ToggleMuteBGM);
        if (muteSfxToggle != null) muteSfxToggle.onValueChanged.RemoveListener(ToggleMuteSFX);
        if (audioManager != null) audioManager.OnVolumeChanged -= OnAudioChanged;
    }

    public void RefreshUIAndAudio()
    {
        var audio = AudioManager.GetOrCreate();
        audio.ApplyAllVolumes();
        SyncUI(audio);
    }

    private void SyncUI(AudioManager audio)
    {
        if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(audio.IsBgmMuted ? 0f : audio.CurrentBgmVolume);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(audio.IsSfxMuted ? 0f : audio.CurrentSfxVolume);
        if (muteBgmToggle != null) muteBgmToggle.SetIsOnWithoutNotify(audio.IsBgmMuted);
        if (muteSfxToggle != null) muteSfxToggle.SetIsOnWithoutNotify(audio.IsSfxMuted);
        if (bgmValueText != null)
        {
            bgmValueText.text = audio.IsBgmMuted ? "TẮT" : $"{Mathf.RoundToInt(audio.CurrentBgmVolume * 100f)}%";
        }
        if (sfxValueText != null)
        {
            sfxValueText.text = audio.IsSfxMuted ? "TẮT" : $"{Mathf.RoundToInt(audio.CurrentSfxVolume * 100f)}%";
        }
    }

    private void OnAudioChanged()
    {
        SyncUI(audioManager);
        tabs?.Refresh();
    }

    public void SetBGMVolume(float volume)
    {
        var audio = AudioManager.GetOrCreate();
        audio.SetBGMVolume(volume);
        SyncUI(audio);
    }

    public void ToggleMuteBGM(bool muted)
    {
        var audio = AudioManager.GetOrCreate();
        audio.SetBGMMuted(muted);
        SyncUI(audio);
    }

    public void SetSFXVolume(float volume)
    {
        var audio = AudioManager.GetOrCreate();
        audio.SetSFXVolume(volume);
        SyncUI(audio);
    }

    public void ToggleMuteSFX(bool muted)
    {
        var audio = AudioManager.GetOrCreate();
        audio.SetSFXMuted(muted);
        SyncUI(audio);
    }

    [ContextMenu("Reset All Audio Settings To Default")]
    public void ResetToDefault()
    {
        if (!Application.isPlaying)
        {
            AudioManager.ResetSavedSettings();
            return;
        }
        var audio = AudioManager.GetOrCreate();
        audio.ResetToDefault();
        SyncUI(audio);
    }
}
