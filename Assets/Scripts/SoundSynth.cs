using UnityEngine;

// Sons gerados por código (nenhum arquivo de áudio externo é necessário).
public static class SoundSynth
{
    const int Rate = 44100;

    static float Noise(System.Random r)
    {
        return (float)r.NextDouble() * 2f - 1f;
    }

    // Normaliza o volume de pico e cria o AudioClip
    static AudioClip Make(string name, float[] data)
    {
        float peak = 0.0001f;
        for (int i = 0; i < data.Length; i++)
        {
            float a = Mathf.Abs(data[i]);
            if (a > peak) peak = a;
        }
        float g = 0.9f / peak;
        for (int i = 0; i < data.Length; i++) data[i] *= g;

        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // Chute: "tum" grave com estalo de couro
    public static AudioClip Kick()
    {
        int n = (int)(0.22f * Rate);
        var d = new float[n];
        var rnd = new System.Random(1);
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float f = 55f + 140f * Mathf.Exp(-t * 28f);
            phase += 2f * Mathf.PI * f / Rate;
            float body = Mathf.Sin(phase) * Mathf.Exp(-t * 14f);
            float slap = Noise(rnd) * Mathf.Exp(-t * 90f) * 0.6f;
            d[i] = body + slap;
        }
        return Make("kick", d);
    }

    // Gol: rede balançando + torcida vibrando + três notas subindo
    public static AudioClip Goal()
    {
        int n = (int)(1.9f * Rate);
        var d = new float[n];
        var rnd = new System.Random(7);
        float lp = 0f;
        float[] notes = { 523.25f, 659.25f, 783.99f };
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float env = Mathf.Clamp01(t / 0.12f) * Mathf.Exp(-Mathf.Max(0f, t - 0.5f) * 1.6f);
            lp += (Noise(rnd) - lp) * 0.18f;
            float roar = lp * env * (0.75f + 0.25f * Mathf.Sin(t * 9f));

            float jingle = 0f;
            for (int k = 0; k < notes.Length; k++)
            {
                float start = k * 0.11f;
                if (t >= start)
                {
                    float tt = t - start;
                    jingle += Mathf.Sin(2f * Mathf.PI * notes[k] * tt) * Mathf.Exp(-tt * 5f) * 0.35f;
                }
            }
            d[i] = roar * 2.4f + jingle;
        }
        return Make("goal", d);
    }

    // Defesa: tapa seco da luva na bola
    public static AudioClip Save()
    {
        int n = (int)(0.3f * Rate);
        var d = new float[n];
        var rnd = new System.Random(3);
        float lp = 0f;
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            lp += (Noise(rnd) - lp) * 0.25f;
            float slap = lp * Mathf.Exp(-t * 38f);
            phase += 2f * Mathf.PI * (120f - 40f * t) / Rate;
            float thump = Mathf.Sin(phase) * Mathf.Exp(-t * 16f);
            d[i] = slap * 1.2f + thump * 0.8f;
        }
        return Make("save", d);
    }

    // Erro / fim de jogo: "uuuh" descendo
    public static AudioClip Miss()
    {
        int n = (int)(0.9f * Rate);
        var d = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float f = 330f * Mathf.Exp(-t * 0.9f);
            f *= 1f + 0.02f * Mathf.Sin(2f * Mathf.PI * 6f * t);
            phase += 2f * Mathf.PI * f / Rate;
            float wave = Mathf.Sin(phase) + 0.5f * Mathf.Sin(2f * phase) + 0.25f * Mathf.Sin(3f * phase);
            float env = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 2.2f);
            d[i] = wave * env;
        }
        return Make("miss", d);
    }

    // Apito do juiz
    public static AudioClip Whistle()
    {
        float len = 0.6f;
        int n = (int)(len * Rate);
        var d = new float[n];
        var rnd = new System.Random(5);
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float f = 2700f + 120f * Mathf.Sin(2f * Mathf.PI * 26f * t);
            phase += 2f * Mathf.PI * f / Rate;
            float trill = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 34f * t);
            float env = Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((len - t) / 0.1f);
            d[i] = (Mathf.Sin(phase) * trill + Noise(rnd) * 0.08f) * env;
        }
        return Make("whistle", d);
    }

    // Clique de botão
    public static AudioClip Click()
    {
        int n = (int)(0.07f * Rate);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float w = Mathf.Sin(2f * Mathf.PI * 880f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1760f * t);
            d[i] = w * Mathf.Exp(-t * 55f);
        }
        return Make("click", d);
    }

    // Murmúrio de torcida em loop (começo e fim se emendam sem estalo)
    public static AudioClip CrowdLoop()
    {
        float len = 2.5f;
        int n = (int)(len * Rate);
        int fade = (int)(0.2f * Rate);
        var raw = new float[n + fade];
        var rnd = new System.Random(11);
        float lp1 = 0f, lp2 = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float t = (float)i / Rate;
            lp1 += (Noise(rnd) - lp1) * 0.10f;
            lp2 += (lp1 - lp2) * 0.30f;
            float swell = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / len);
            raw[i] = lp2 * swell;
        }

        var d = new float[n];
        for (int i = 0; i < n; i++) d[i] = raw[i];
        for (int i = 0; i < fade; i++)
        {
            float a = (float)i / fade;
            d[i] = raw[i] * a + raw[n + i] * (1f - a);
        }
        return Make("crowd", d);
    }
}
