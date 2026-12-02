using System;
using UnityEngine;

namespace Rivals.Harbor
{
    public static class VoyageSettings
    {
        private const string Prefix = "rivals.settings.";
        public static event Action Changed;

        public static float Music => PlayerPrefs.GetFloat(Prefix + "music", .70f);
        public static float Effects => PlayerPrefs.GetFloat(Prefix + "effects", .83f);
        public static float Ambience => PlayerPrefs.GetFloat(Prefix + "ambience", .67f);
        public static bool ReducedMotion => PlayerPrefs.GetInt(Prefix + "reducedMotion", 0) == 1;

        public static void SetMusic(float value) => SetVolume("music", value);
        public static void SetEffects(float value) => SetVolume("effects", value);
        public static void SetAmbience(float value) => SetVolume("ambience", value);

        private static void SetVolume(string key, float value)
        {
            PlayerPrefs.SetFloat(Prefix + key, Mathf.Clamp01(value));
            Changed?.Invoke();
        }

        public static void SetReducedMotion(bool value)
        {
            PlayerPrefs.SetInt(Prefix + "reducedMotion", value ? 1 : 0);
            Changed?.Invoke();
            Save();
        }

        public static void Save() => PlayerPrefs.Save();
    }
}
