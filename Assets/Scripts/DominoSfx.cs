using UnityEngine;

public enum DominoSfxKind { Place, Slam, Draw, Pass, Turn, Win }

public sealed partial class LocalDominoTable
{
    AudioSource sfxSource;
    AudioClip[] sfxClips;

    bool SoundOn => Session?.SoundEnabled ?? PlayerPrefs.GetInt("Offline.sound", 1) != 0;

    void PlaySfx(DominoSfxKind kind)
    {
        if (!SoundOn) return;
        EnsureSfx();
        if (sfxSource && sfxClips != null && (int)kind < sfxClips.Length && sfxClips[(int)kind])
            sfxSource.PlayOneShot(sfxClips[(int)kind]);
    }

    void EnsureSfx()
    {
        if (!sfxSource)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = 0.7f;
        }
        if (sfxClips != null) return;
        float contact = 0f;
        sfxClips = new[]
        {
            BuildTone("SfxPlace", 0.08f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * (340f - 190f * t / 0.08f) * t) * 0.65f +
                 Mathf.Sin(2f * Mathf.PI * 1120f * t) * 0.25f + n * 0.28f) * Mathf.Exp(-t * 48f)),
            BuildTone("SfxSlam", 0.24f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * (150f - 95f * Mathf.Min(1f, t / 0.16f)) * t) * 0.85f +
                 n * 0.45f * Mathf.Exp(-t * 28f)) * Mathf.Exp(-t * 14f)),
            BuildTone("SfxDraw", 0.07f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * (520f + 220f * t / 0.07f) * t) * 0.45f + n * 0.18f) * Mathf.Exp(-t * 42f)),
            BuildTone("SfxKnock", 0.36f, (t, n) =>
            {
                // Soften the contact noise without blurring the initial knuckle strike.
                contact += .44f * (n - contact);
                float Knock(float dt, float hardness)
                {
                    if (dt < 0f || dt > .20f) return 0f;
                    // Both taps excite the same tabletop. Higher modes die out first.
                    float phase = 2f * Mathf.PI * dt;
                    float body = .28f * Mathf.Sin(phase * 154f) * Mathf.Exp(-dt * 39f)
                               + .32f * Mathf.Sin(phase * 327f) * Mathf.Exp(-dt * 53f)
                               + .22f * Mathf.Sin(phase * 513f) * Mathf.Exp(-dt * 76f);
                    float attack = .19f * Mathf.Sin(phase * 862f) * Mathf.Exp(-dt * 109f)
                                 + .15f * Mathf.Sin(phase * 1437f) * Mathf.Exp(-dt * 175f)
                                 + .27f * contact * Mathf.Exp(-dt * 280f);
                    return Mathf.Min(1f, dt * 4500f) * (body + hardness * attack);
                }
                return Knock(t, 1f) + .83f * Knock(t - .16f, .78f);
            }),

            BuildTone("SfxTurn", 0.22f, (t, _) =>
            {
                float f = t < 0.09f ? 587.33f : 880f;
                float env = t < 0.09f ? Mathf.Exp(-t * 16f) : Mathf.Exp(-(t - 0.09f) * 14f);
                return Mathf.Sin(2f * Mathf.PI * f * t) * 0.42f * env;
            }),
            BuildTone("SfxWin", 0.44f, (t, _) =>
            {
                float f = t < 0.11f ? 523.25f : t < 0.22f ? 659.25f : 783.99f;
                float start = t < 0.11f ? 0f : t < 0.22f ? 0.11f : 0.22f;
                return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.12f) *
                    Mathf.Exp(-(t - start) * 9f);
            })
        };
    }

    static AudioClip BuildTone(string name, float seconds, System.Func<float, float, float> sample)
    {
        const int rate = 22050;
        int count = Mathf.Max(1, Mathf.RoundToInt(rate * seconds));
        var data = new float[count];
        uint seed = (uint)name.GetHashCode() | 1u;
        for (int i = 0; i < count; i++)
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            float noise = ((seed & 0xFFFF) / 32767.5f) - 1f;
            data[i] = Mathf.Clamp(sample(i / (float)rate, noise), -0.95f, 0.95f);
        }
        var clip = AudioClip.Create(name, count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
