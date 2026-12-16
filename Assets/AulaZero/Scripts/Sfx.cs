using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace AulaZero
{
    public enum Sound
    {
        Shot, HitConfirm, Splat, Ash, Hurt, Death, Respawn, Click, Deny, Growl, Moan, Portal, Jump, Land,
        BeamCharge, Beam, ShieldUp, ShieldBlock, UltimateReady, UltimateHold, Explosion,
        Combo, Horn, WaveDone, GameOver, BossRoar, Scan
    }

    /// <summary>
    /// Sonidos 3D generados por código, sin archivos de audio. El volumen general está en GameSettings. Si el mismo
    /// sonido ya suena varias veces, cada copia suena más baja y a partir de la cuarta no se reproduce.
    /// </summary>
    public static class Sfx
    {
        const int Rate = 44100, Voices = 24, MaxCopies = 4;

        static readonly Dictionary<Sound, AudioClip> s_Clips = new();
        static readonly List<AudioSource> s_Sources = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            s_Clips.Clear();
            s_Sources.Clear();
            GameSettings.Instance.Changed -= ApplyVolume;
            GameSettings.Instance.Changed += ApplyVolume;
            ApplyVolume();
        }

        static void ApplyVolume()
        {
            if (Application.isPlaying) AudioListener.volume = GameSettings.Instance.volume;
        }

        /// <summary>Reproduce un sonido en un punto. Devuelve false si ya sonaban demasiadas copias.</summary>
        public static bool Play(Sound sound, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            var clip = Clip(sound);
            AudioSource free = null;
            int copies = 0;
            foreach (var source in s_Sources)
            {
                if (!source.isPlaying) free = source;
                else if (source.clip == clip) copies++;
            }
            if (copies >= MaxCopies || (free == null && s_Sources.Count >= Voices)) return false;
            if (free == null) s_Sources.Add(free = CreateSource("Sonido"));
            free.transform.position = position;
            free.clip = clip;
            free.pitch = pitch;
            free.volume = volume / (1f + copies * 0.6f);
            free.Play();
            return true;
        }

        /// <summary>Suena en la cabeza del jugador.</summary>
        public static void PlayUi(Sound sound, float volume = 1f, float pitch = 1f) =>
            Play(sound, Camera.main.transform.position, volume, pitch);

        static AudioSource CreateSource(string name)
        {
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1f;
            source.dopplerLevel = 0f;
            return source;
        }

        /// <summary>Zumbido continuo de un poder: se ajusta cada fotograma y con volumen 0 se para.</summary>
        public class Loop
        {
            readonly AudioSource m_Source;

            public Loop(Sound sound, Transform parent)
            {
                m_Source = CreateSource($"Zumbido {sound}");
                m_Source.transform.SetParent(parent, false);
                m_Source.clip = Clip(sound);
                m_Source.loop = true;
            }

            public void Set(Vector3 position, float volume, float pitch)
            {
                m_Source.transform.position = position;
                m_Source.volume = volume;
                m_Source.pitch = pitch;
                if (volume > 0f && !m_Source.isPlaying) m_Source.Play();
                else if (volume <= 0f && m_Source.isPlaying) m_Source.Stop();
            }
        }

        // ---------------------------------------------------------------- síntesis

        static float Tone(float frequency, float t) => Mathf.Sin(2f * Mathf.PI * frequency * t);
        static float Saw(float frequency, float t) => 2f * Mathf.Repeat(frequency * t, 1f) - 1f;
        static float Noise() => Random.value * 2f - 1f;
        static float Fade(float t, float d, float attack) => Mathf.Clamp01(t / attack) * Mathf.Clamp01((d - t) / (d * 0.5f));
        /// <summary>Tono que pasa de una frecuencia a otra.</summary>
        static float Slide(float from, float to, float t, float d) =>
            Mathf.Sin(2f * Mathf.PI * (from * t + (to - from) * t * t / (2f * d)));

        public static AudioClip Clip(Sound sound)
        {
            // El clip se destruye al salir de Play: hay que comprobarlo
            if (s_Clips.TryGetValue(sound, out var clip) && clip != null) return clip;
            var (seconds, wave) = Wave(sound);
            var data = new float[Mathf.CeilToInt(seconds * Rate)];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate, seconds), -1f, 1f);
            clip = AudioClip.Create(sound.ToString(), data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return s_Clips[sound] = clip;
        }

        static (float seconds, Func<float, float, float> wave) Wave(Sound sound) => sound switch
        {
            Sound.Shot => (0.16f, (t, d) => Slide(1100f, 260f, t, d) * Fade(t, d, 0.006f) * 0.5f),
            Sound.HitConfirm => (0.07f, (t, d) => (Tone(2100f, t) + 0.5f * Tone(3150f, t)) * Mathf.Exp(-t * 60f) * 0.4f),
            Sound.Splat => (0.35f, (t, d) => Noise() * Mathf.Exp(-t * 11f) * 0.7f + Slide(160f, 60f, t, d) * Mathf.Exp(-t * 8f) * 0.6f),
            Sound.Ash => (0.9f, (t, d) => Noise() * Fade(t, d, 0.05f) * (0.3f + 0.2f * Tone(23f, t)) * 0.5f),
            Sound.Hurt => (0.3f, (t, d) => Slide(120f, 55f, t, d) * Mathf.Exp(-t * 9f) * 0.9f),
            Sound.Death => (1.2f, (t, d) => Slide(330f, 60f, t, d) * Fade(t, d, 0.02f) * 0.6f),
            Sound.Respawn => (0.6f, (t, d) => Slide(200f, 880f, t, d) * Fade(t, d, 0.02f) * 0.4f),
            Sound.Click => (0.05f, (t, d) => Tone(1800f, t) * Mathf.Exp(-t * 90f) * 0.5f),
            Sound.Deny => (0.22f, (t, d) => Tone(t < 0.1f ? 240f : 170f, t) * Fade(t, d, 0.005f) * 0.5f),
            Sound.Growl => (1.4f, (t, d) =>
            {
                float f = 70f + 18f * Tone(5f, t);
                return ((Tone(f, t) + 0.5f * Tone(f * 2.02f, t)) * 0.45f + Noise() * (0.5f + 0.5f * Tone(9f, t)) * 0.25f) * Fade(t, d, 0.15f);
            }),
            Sound.Moan => (1.1f, (t, d) => (Slide(150f, 95f, t, d) + 0.4f * Slide(304f, 188f, t, d) + Noise() * 0.12f) *
                                           (0.8f + 0.2f * Tone(11f, t)) * Fade(t, d, 0.2f) * 0.35f),
            Sound.Portal => (0.9f, (t, d) => (Noise() * 0.4f + Slide(90f, 420f, t, d) * 0.4f) * Fade(t, d, 0.2f)),
            Sound.Jump => (0.35f, (t, d) => (Slide(180f, 520f, t, d) * 0.4f + Noise() * 0.15f) * Fade(t, d, 0.03f)),
            Sound.Land => (0.4f, (t, d) => Slide(120f, 38f, t, d) * Mathf.Exp(-t * 9f) * 0.9f + Noise() * Mathf.Exp(-t * 22f) * 0.4f),
            // Los zumbidos se repiten: un número entero de ciclos, para que no se oiga el corte
            Sound.BeamCharge => (0.5f, (t, d) => (Tone(120f, t) * 0.4f + Saw(60f, t) * 0.15f + Tone(242f, t) * 0.2f) * (0.8f + 0.2f * Tone(16f, t))),
            Sound.UltimateHold => (0.5f, (t, d) => (Tone(80f, t) * 0.5f + Tone(322f, t) * 0.2f + Tone(404f, t) * 0.15f) * (0.7f + 0.3f * Tone(12f, t))),
            Sound.Beam => (0.8f, (t, d) => (Saw(95f, t) * 0.3f + Slide(1400f, 120f, t, d) * 0.45f + Noise() * 0.25f) * Fade(t, d, 0.01f)),
            Sound.ShieldUp => (0.4f, (t, d) => (Slide(260f, 620f, t, d) + Slide(390f, 930f, t, d) * 0.5f) * Fade(t, d, 0.05f) * 0.35f),
            Sound.ShieldBlock => (0.45f, (t, d) => (Tone(520f, t) + Tone(787f, t) * 0.7f + Tone(1240f, t) * 0.4f) * Mathf.Exp(-t * 9f) * 0.35f),
            Sound.UltimateReady => (0.7f, (t, d) => Tone(t < 0.15f ? 660f : t < 0.3f ? 880f : 1320f, t) * Fade(t, d, 0.01f) * 0.35f),
            Sound.Explosion => (1.6f, (t, d) => Noise() * Mathf.Exp(-t * 3.5f) * 0.7f + Slide(110f, 28f, t, d) * Mathf.Exp(-t * 2f) * 0.9f),
            Sound.Combo => (0.25f, (t, d) => (Tone(880f, t) + 0.4f * Tone(1760f, t)) * Mathf.Exp(-t * 14f) * 0.35f),
            Sound.Horn => (1.1f, (t, d) => (Saw(147f, t) + Saw(196.5f, t)) * 0.2f * Fade(t, d, 0.06f)),
            Sound.WaveDone => (0.9f, (t, d) => Tone(t < 0.18f ? 523f : t < 0.36f ? 659f : 784f, t) * Fade(t, d, 0.01f) * 0.4f),
            Sound.GameOver => (1.5f, (t, d) => Tone(t < 0.35f ? 392f : t < 0.7f ? 330f : 220f, t) * Fade(t, d, 0.01f) * 0.45f),
            Sound.BossRoar => (2.2f, (t, d) =>
            {
                float f = 48f + 12f * Tone(3f, t);
                return (Saw(f, t) * 0.35f + Tone(f * 1.5f, t) * 0.35f + Noise() * 0.3f) * Fade(t, d, 0.2f);
            }),
            _ => (2f, (t, d) => (Slide(300f, 1200f, t, d) * 0.15f + Noise() * 0.03f) * Fade(t, d, 0.3f)),   // Scan
        };
    }
}
