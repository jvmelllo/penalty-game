using System.Collections.Generic;
using UnityEngine;

// Gera por código todas as imagens do jogo (nenhum arquivo de arte externo é necessário).
public static class ProceduralArt
{
    public static Texture2D NewTexture(int w, int h, Color[] px)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        return tex;
    }

    // Sprite com 1 unidade de largura (a altura segue a proporção da imagem)
    public static Sprite ToSprite(Texture2D tex)
    {
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f),
                             tex.width, 0, SpriteMeshType.FullRect);
    }

    static Color Dim(Color c, float k)
    {
        return new Color(c.r * k, c.g * k, c.b * k, 1f);
    }

    // ---------- formas básicas ----------

    public static Texture2D Circle(int n)
    {
        var px = new Color[n * n];
        float r = n / 2f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d));
            }
        return NewTexture(n, n, px);
    }

    public static Texture2D Ring(int n, float thickness)
    {
        var px = new Color[n * n];
        float r = n / 2f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(Mathf.Min(r - d, d - (r - thickness)));
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        return NewTexture(n, n, px);
    }

    // Retângulo de cantos arredondados com degradê vertical
    public static Texture2D RoundedRect(int w, int h, float radius, Color top, Color bottom)
    {
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            Color c = Color.Lerp(bottom, top, (float)y / (h - 1));
            for (int x = 0; x < w; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - w / 2f) - (w / 2f - radius);
                float qy = Mathf.Abs(y + 0.5f - h / 2f) - (h / 2f - radius);
                float dist = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude
                             + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                float a = Mathf.Clamp01(0.5f - dist);
                px[y * w + x] = new Color(c.r, c.g, c.b, c.a * a);
            }
        }
        return NewTexture(w, h, px);
    }

    // Degradê cinza vertical (usado como sombreado do gramado). lum 1/1 = quadrado branco.
    public static Texture2D VerticalGradient(int h, float bottomLum, float topLum)
    {
        const int w = 4;
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float l = Mathf.Lerp(bottomLum, topLum, (float)y / (h - 1));
            for (int x = 0; x < w; x++) px[y * w + x] = new Color(l, l, l, 1f);
        }
        return NewTexture(w, h, px);
    }

    // ---------- bola de futebol ----------

    public static Texture2D Ball(int n)
    {
        var px = new Color[n * n];
        float r = n / 2f;
        Vector3 light = new Vector3(-0.45f, 0.55f, 0.7f).normalized;
        float seg = 2f * Mathf.PI / 5f;
        float inradius = 0.30f * Mathf.Cos(Mathf.PI / 5f);

        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float nx = (x + 0.5f - r) / r;
                float ny = (y + 0.5f - r) / r;
                float rr = Mathf.Sqrt(nx * nx + ny * ny);
                float alpha = Mathf.Clamp01((1f - rr) * r);
                if (alpha <= 0f)
                {
                    px[y * n + x] = new Color(0f, 0f, 0f, 0f);
                    continue;
                }

                float nz = Mathf.Sqrt(Mathf.Max(0f, 1f - rr * rr));
                float shade = Mathf.Clamp01(Vector3.Dot(new Vector3(nx, ny, nz), light));
                float lum = 0.60f + 0.40f * shade;

                // pentágono escuro no centro
                bool dark = false;
                float ang = Mathf.Atan2(ny, nx) - Mathf.PI / 2f;
                float local = ((ang % seg) + seg) % seg;
                if (rr * Mathf.Cos(local - seg / 2f) <= inradius) dark = true;

                // gomos escuros ao redor
                if (!dark)
                {
                    for (int k = 0; k < 5; k++)
                    {
                        float a = Mathf.PI / 2f + k * seg;
                        Vector2 c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.80f;
                        if (Vector2.Distance(new Vector2(nx, ny), c) < 0.21f) { dark = true; break; }
                    }
                }

                float v = dark ? 0.10f : 1f;
                if (rr > 0.92f) v *= 0.78f;
                px[y * n + x] = new Color(v * lum, v * lum, v * lum * 1.02f, alpha);
            }
        return NewTexture(n, n, px);
    }

    // ---------- cenário ----------

    // Rede do gol: malha branca sobre fundo escuro translúcido
    public static Texture2D Net(int w, int h, int cell)
    {
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool line = (x % cell) < 2 || (y % cell) < 2;
                float shade = Mathf.Lerp(1f, 0.55f, (float)y / h);
                px[y * w + x] = line
                    ? new Color(1f, 1f, 1f, 0.50f * shade)
                    : new Color(0.02f, 0.07f, 0.05f, 0.42f);
            }
        return NewTexture(w, h, px);
    }

    static void Disc(Color[] px, int w, int h, float cx, float cy, float r, Color c)
    {
        int x0 = Mathf.Max(0, (int)(cx - r - 1f)), x1 = Mathf.Min(w - 1, (int)(cx + r + 1f));
        int y0 = Mathf.Max(0, (int)(cy - r - 1f)), y1 = Mathf.Min(h - 1, (int)(cy + r + 1f));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                float a = Mathf.Clamp01(r - d + 0.5f);
                if (a <= 0f) continue;
                Color old = px[y * w + x];
                px[y * w + x] = new Color(Mathf.Lerp(old.r, c.r, a), Mathf.Lerp(old.g, c.g, a),
                                          Mathf.Lerp(old.b, c.b, a), 1f);
            }
    }

    // Arquibancada lotada: fileiras de torcedores de várias cores
    public static Texture2D Crowd(int w, int h, int seed)
    {
        return Crowd(w, h, seed, null);
    }

    // shirtsOverride: cores das camisas (ex.: as do time na campanha). null = torcida variada.
    public static Texture2D Crowd(int w, int h, int seed, Color[] shirtsOverride)
    {
        var rnd = new System.Random(seed);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            Color bg = Color.Lerp(new Color(0.10f, 0.12f, 0.20f), new Color(0.03f, 0.04f, 0.09f), (float)y / h);
            for (int x = 0; x < w; x++) px[y * w + x] = bg;
        }

        Color[] shirts =
        {
            new Color(0.95f, 0.80f, 0.10f), new Color(0.10f, 0.55f, 0.25f), new Color(0.15f, 0.35f, 0.80f),
            new Color(0.93f, 0.93f, 0.95f), new Color(0.85f, 0.15f, 0.15f), new Color(0.95f, 0.50f, 0.10f)
        };
        if (shirtsOverride != null && shirtsOverride.Length > 0) shirts = shirtsOverride;
        Color[] skins =
        {
            new Color(0.96f, 0.80f, 0.65f), new Color(0.80f, 0.58f, 0.42f),
            new Color(0.55f, 0.37f, 0.26f), new Color(0.38f, 0.25f, 0.18f)
        };

        var rows = new List<float>();
        float yy = 16f;
        while (yy < h - 6f)
        {
            rows.Add(yy);
            yy += Mathf.Lerp(10f, 4.5f, yy / h) * 2.6f;
        }

        // das fileiras do fundo para as da frente
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            float y = rows[i];
            float rad = Mathf.Lerp(10f, 4.5f, y / h);
            float step = rad * 2.5f;
            float off = (i % 2 == 0) ? 0f : step * 0.5f;
            float dim = Mathf.Lerp(1f, 0.55f, y / h);
            for (float x = off; x < w + step; x += step)
            {
                float jx = x + ((float)rnd.NextDouble() - 0.5f) * rad * 0.5f;
                Color shirt = Dim(shirts[rnd.Next(shirts.Length)], dim);
                Color skin = Dim(skins[rnd.Next(skins.Length)], dim);
                Disc(px, w, h, jx, y - rad * 1.55f, rad * 1.35f, shirt);
                Disc(px, w, h, jx, y, rad * 0.85f, skin);
                if (rnd.NextDouble() < 0.12)
                    Disc(px, w, h, jx + rad * 1.3f, y + rad * 0.9f, rad * 0.4f, skin);
            }
        }

        // escurece o topo (teto / noite)
        for (int y = 0; y < h; y++)
        {
            float t = Mathf.InverseLerp(0.55f * h, h, y);
            float k = 1f - 0.55f * t;
            for (int x = 0; x < w; x++)
            {
                Color c = px[y * w + x];
                px[y * w + x] = new Color(c.r * k, c.g * k, c.b * k, 1f);
            }
        }
        return NewTexture(w, h, px);
    }

    // Placas de publicidade ao redor do campo (formas geométricas, sem texto)
    public static Texture2D Boards(int w, int h)
    {
        Color[] panels =
        {
            new Color(0.10f, 0.30f, 0.65f), new Color(0.85f, 0.12f, 0.15f),
            new Color(0.95f, 0.78f, 0.10f), new Color(0.12f, 0.50f, 0.28f)
        };
        int pw = 200;
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int p = x / pw;
                Color c = panels[p % panels.Length];
                if (((x + y) % 36) < 7) c = Dim(c, 1.15f);

                float cx = p * pw + pw / 2f;
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, h / 2f));
                if (d < h * 0.30f) c = Color.white;
                else if (d < h * 0.38f) c = Dim(c, 0.55f);

                if (y < 2 || y > h - 3) c = new Color(0.92f, 0.92f, 0.95f);
                if (x % pw < 3) c = new Color(0.06f, 0.07f, 0.12f);
                px[y * w + x] = new Color(c.r, c.g, c.b, 1f);
            }
        return NewTexture(w, h, px);
    }

    // Escurecimento suave nas bordas da tela
    public static Texture2D Vignette(int w, int h)
    {
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) / w * 2f - 1f;
                float dy = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, d)) * 0.60f;
                px[y * w + x] = new Color(0f, 0f, 0f, a);
            }
        return NewTexture(w, h, px);
    }
}
