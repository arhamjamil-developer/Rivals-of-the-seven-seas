using UnityEngine;

namespace Rivals.Harbor
{
    public sealed class VoyageAudio : MonoBehaviour
    {
        [SerializeField] private AudioSource main, alternate, ambience, effects;
        [SerializeField] private AudioClip theme, heavySeas, defeat, button;

        private AudioSource current, outgoing;
        private float blend = 1;
        private bool paused, inBattle;

        private void OnEnable() => VoyageSettings.Changed += Apply;
        private void OnDisable() => VoyageSettings.Changed -= Apply;

        private void Start()
        {
            StartTheme();
            if (ambience != null && ambience.clip != null && !ambience.isPlaying) ambience.Play();
        }

        public void Click()
        {
            if (button != null && effects != null) effects.PlayOneShot(button, .7f);
        }

        public void StartTheme() => Play(theme, true);
        public void StartHeavySeas() => Play(heavySeas, true);
        public void PlayDefeat() => Play(defeat, false);

        public void Duck(bool enabled)
        {
            paused = enabled;
            Apply();
        }

        internal void SetBattleMix(bool enabled)
        {
            inBattle = enabled;
            Apply();
        }

        private void Play(AudioClip track, bool loop)
        {
            if (track == null || (current != null && current.clip == track && current.isPlaying)) return;
            var next = current == main ? alternate : main;
            if (next == null) return;
            outgoing = current;
            current = next;
            current.clip = track;
            current.loop = loop;
            blend = outgoing == null ? 1 : 0;
            Apply();
            current.Play();
        }

        private void Update()
        {
            if (blend >= 1) return;
            blend = Mathf.MoveTowards(blend, 1, Time.unscaledDeltaTime / .82f);
            Apply();
            if (blend >= 1 && outgoing != null)
            {
                outgoing.Stop();
                outgoing = null;
            }
        }

        private static float Gain(float slider) => Mathf.Pow(Mathf.Clamp01(slider), 1.65f);

        private void Apply()
        {
            float music = .84f * Gain(VoyageSettings.Music) * (paused ? .48f : 1);
            if (current != null) current.volume = music * blend;
            if (outgoing != null) outgoing.volume = music * (1 - blend);
            if (ambience != null)
                ambience.volume = (paused ? .16f : inBattle ? .25f : .44f) * Gain(VoyageSettings.Ambience);
            if (effects != null) effects.volume = Gain(VoyageSettings.Effects);
        }
    }
}
