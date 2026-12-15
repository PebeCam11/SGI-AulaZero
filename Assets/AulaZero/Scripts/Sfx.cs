using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace AulaZero
{
    /// <summary>Sonidos 3D generados por código, sin archivos de audio.</summary>
    public static class Sfx
    {
        const int Rate = 44100;
        static AudioClip s_Zap, s_Hurt, s_Death, s_Respawn, s_Click, s_Splat, s_Growl, s_Portal;

        // El clip se destruye al salir de Play: con "??=" no se detectaría
        static AudioClip Get(ref AudioClip clip, string name, float seconds, Func<float, float, float> wave)
        {
            if (clip != null) return clip;
            var data = new float[Mathf.CeilToInt(seconds * Rate)];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate, seconds), -1f, 1f);
            clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Tone(float frequency, float t) => Mathf.Sin(2f * Mathf.PI * frequency * t);
        static float Noise() => Random.value * 2f - 1f;
        static float Fade(float t, float d, float attack) => Mathf.Clamp01(t / attack) * Mathf.Clamp01((d - t) / (d * 0.5f));

        public static AudioClip Zap => Get(ref s_Zap, "Disparo", 0.16f, (t, d) =>
            Tone(Mathf.Lerp(1100f, 260f, t / d), t) * Fade(t, d, 0.006f) * 0.5f);
        public static AudioClip Splat => Get(ref s_Splat, "Impacto", 0.35f, (t, d) =>
            Noise() * Mathf.Exp(-t * 11f) * 0.7f + Tone(Mathf.Lerp(160f, 60f, t / d), t) * Mathf.Exp(-t * 8f) * 0.6f);
        public static AudioClip Hurt => Get(ref s_Hurt, "Daño", 0.3f, (t, d) =>
            Tone(Mathf.Lerp(120f, 55f, t / d), t) * Mathf.Exp(-t * 9f) * 0.9f);
        public static AudioClip Death => Get(ref s_Death, "Muerte", 1.2f, (t, d) =>
            Tone(Mathf.Lerp(330f, 60f, t / d), t) * Fade(t, d, 0.02f) * 0.6f);
        public static AudioClip Respawn => Get(ref s_Respawn, "Reaparición", 0.6f, (t, d) =>
            Tone(Mathf.Lerp(200f, 880f, t / d), t) * Fade(t, d, 0.02f) * 0.4f);
        public static AudioClip Click => Get(ref s_Click, "Botón", 0.05f, (t, d) =>
            Tone(1800f, t) * Mathf.Exp(-t * 90f) * 0.5f);
        public static AudioClip Growl => Get(ref s_Growl, "Gruñido", 1.4f, (t, d) =>
        {
            float f = 70f + 18f * Tone(5f, t);
            return ((Tone(f, t) + 0.5f * Tone(f * 2.02f, t)) * 0.45f + Noise() * (0.5f + 0.5f * Tone(9f, t)) * 0.25f) * Fade(t, d, 0.15f);
        });
        public static AudioClip Portal => Get(ref s_Portal, "Portal", 0.9f, (t, d) =>
            (Noise() * 0.4f + Tone(Mathf.Lerp(90f, 420f, t / d), t) * 0.4f) * Fade(t, d, 0.2f));

        public static void Play(AudioClip clip, Vector3 position, float volume = 1f) =>
            AudioSource.PlayClipAtPoint(clip, position, volume);
    }
}
