using System;
using UnityEngine;

namespace SmartTanks
{
    /// <summary>Square wave blips in the spirit of the original console. Generated in code.</summary>
    public static class Sfx
    {
        public enum Kind { Fire, Bounce, Hit }

        private static AudioSource _source;
        private static AudioClip _fire, _bounce, _hit;

        public static bool Muted { get; set; }

        public static void Play(Kind kind, Vector3 at = default)
        {
            if (Muted || !Application.isPlaying) return;
            if (_source == null)
            {
                var go = new GameObject("SmartTanks.Sfx") { hideFlags = HideFlags.HideAndDontSave };
                _source = go.AddComponent<AudioSource>();
                _source.spatialBlend = 0f;
                _source.volume = 0.35f;
            }
            AudioClip clip = kind switch
            {
                Kind.Fire => _fire ??= Blip("fire", 520f, 140f, 0.12f),
                Kind.Bounce => _bounce ??= Blip("bounce", 900f, 900f, 0.05f),
                _ => _hit ??= Blip("hit", 300f, 60f, 0.6f),
            };
            _source.PlayOneShot(clip);
        }

        private static AudioClip Blip(string name, float startHz, float endHz, float seconds)
        {
            const int rate = 22050;
            int count = Mathf.CeilToInt(rate * seconds);
            var data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                phase += Mathf.Lerp(startHz, endHz, t) / rate;
                data[i] = (phase % 1f < 0.5f ? 1f : -1f) * (1f - t) * 0.5f;
            }
            var clip = AudioClip.Create(name, count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
