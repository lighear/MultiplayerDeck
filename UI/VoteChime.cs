using System.Linq;
using UnityEngine;

namespace MultiplayerDeck
{
    internal sealed class VoteChime : MonoBehaviour
    {
        private static readonly int[] semitones = { 0, 2, 4, 5, 7, 9, 11, 12 };
        internal static int HighestNote => semitones.Length - 1;
        private static VoteChime instance;
        private AudioSource source;

        internal static void Play(int note)
        {
            var manager = SaveManager.savemanager;
            if (manager == null) return;
            if (instance == null)
            {
                var player = new GameObject("MultiplayerDeck Vote Chime");
                player.transform.SetParent(manager.transform, false);
                instance = player.AddComponent<VoteChime>();
                var source = instance.source = player.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.clip = CreateTone();
                source.outputAudioMixerGroup = manager.MainAudio?.FindMatchingGroups("SFX").FirstOrDefault(g => g.name == "SFX");
            }
            var voice = instance.source;
            var options = SaveManager.NowData.GameOptions;
            voice.volume = voice.outputAudioMixerGroup != null ? 1f :
                Mathf.Clamp01(options.SoundMainVolume / 100f) * Mathf.Clamp01(options.SoundEffectVolume / 100f);
            voice.pitch = Mathf.Pow(2f, semitones[Mathf.Clamp(note, 0, HighestNote)] / 12f);
            voice.Play();
        }

        private static AudioClip CreateTone()
        {
            const int rate = 24000;
            var samples = new float[rate / 4];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = i / (float)rate;
                float phase = 2f * Mathf.PI * 523.251f * time;
                float envelope = Mathf.Min(1f, time / .008f) * Mathf.Exp(-16f * time) *
                    Mathf.Min(1f, (samples.Length - 1 - i) / (.025f * rate));
                samples[i] = .22f * envelope * (Mathf.Sin(phase) + .22f * Mathf.Sin(2f * phase));
            }
            var clip = AudioClip.Create("Vote reminder C5", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (source != null && source.clip != null) Destroy(source.clip);
        }
    }
}
