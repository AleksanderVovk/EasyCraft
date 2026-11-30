using UnityEngine;

namespace EasyCraft
{
    /// <summary>Preferences follow this device/browser across worlds.</summary>
    public sealed class LocalGameSettings
    {
        const string EffectsKey = "EasyCraft.Settings.EffectsVolume";
        const string MusicKey = "EasyCraft.Settings.MusicVolume";
        const string SensitivityKey = "EasyCraft.Settings.CameraSensitivity";
        public const float DefaultEffects = 1,
            DefaultMusic = .35f,
            DefaultSensitivity = 1;
        public const float MinSensitivity = .25f,
            MaxSensitivity = 3;

        public float EffectsVolume = Mathf.Clamp01(
            PlayerPrefs.GetFloat(EffectsKey, DefaultEffects)
        );
        public float MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, DefaultMusic));
        public float CameraSensitivity = Mathf.Clamp(
            PlayerPrefs.GetFloat(SensitivityKey, DefaultSensitivity),
            MinSensitivity,
            MaxSensitivity
        );

        public void Save()
        {
            PlayerPrefs.SetFloat(EffectsKey, EffectsVolume);
            PlayerPrefs.SetFloat(MusicKey, MusicVolume);
            PlayerPrefs.SetFloat(SensitivityKey, CameraSensitivity);
            PlayerPrefs.Save();
        }
    }
}
