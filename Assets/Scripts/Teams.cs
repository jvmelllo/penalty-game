using System.Collections.Generic;
using UnityEngine;

// Times do modo campanha (v3 fase 3): os 20 clubes da Série A de 2027 e alguns extras.
// Escudos: imagens em Assets/Resources/Escudos/<SIGLA>.png (256x256, fundo transparente).
// Time sem imagem usa um escudo genérico desenhado por código, com as cores do time e a sigla por cima.
// A "força" vai de 1 (mais fraco) a 5 (mais forte). É uma estimativa só para a dificuldade dos bots:
// ajuste à vontade.
public static class Teams
{
    public struct Team
    {
        public string name;      // nome curto
        public string tag;       // sigla de 3 letras
        public Color c1, c2;     // cor principal e secundária
        public int pattern;      // 0 faixa, 1 metades, 2 listras verticais, 3 faixa diagonal, 4 listras horizontais
        public int strength;     // 1 a 5
        public bool serieA;      // false = extra (pode ser escolhido, mas não aparece como adversário)
    }

    static Color C(float r, float g, float b) { return new Color(r, g, b); }

    static readonly Color Red = C(0.84f, 0.10f, 0.13f);
    static readonly Color Black = C(0.09f, 0.09f, 0.10f);
    static readonly Color White = C(0.97f, 0.97f, 0.97f);
    static readonly Color Green = C(0.02f, 0.47f, 0.24f);
    static readonly Color Blue = C(0.05f, 0.27f, 0.70f);
    static readonly Color Yellow = C(0.99f, 0.82f, 0.08f);
    static readonly Color Grena = C(0.55f, 0.07f, 0.20f);
    static readonly Color Sky = C(0.05f, 0.60f, 0.86f);

    static Team T(string name, string tag, Color c1, Color c2, int pattern, int strength, bool serieA = true)
    {
        return new Team { name = name, tag = tag, c1 = c1, c2 = c2, pattern = pattern, strength = strength, serieA = serieA };
    }

    public static readonly Team[] All =
    {
        // Série A 2027
        T("Flamengo", "FLA", Red, Black, 4, 5),
        T("Palmeiras", "PAL", Green, White, 0, 5),
        T("Cruzeiro", "CRU", Blue, White, 0, 4),
        T("Fluminense", "FLU", Grena, Green, 2, 4),
        T("Atlético-MG", "CAM", Black, White, 2, 4),
        T("São Paulo", "SAO", White, Red, 0, 4),
        T("Corinthians", "COR", White, Black, 0, 4),
        T("Bahia", "BAH", Blue, Red, 1, 4),
        T("Grêmio", "GRE", Sky, Black, 2, 3),
        T("Santos", "SAN", White, Black, 1, 3),
        T("Vasco", "VAS", Black, White, 3, 3),
        T("Bragantino", "BRA", White, Red, 0, 3),
        T("Athletico-PR", "CAP", Red, Black, 4, 3),
        T("Fortaleza", "FOR", Blue, Red, 1, 3),
        T("Mirassol", "MIR", Yellow, Green, 0, 3),
        T("Vitória", "VIT", Red, Black, 4, 2),
        T("Coritiba", "CFC", Green, White, 4, 2),
        T("Juventude", "JUV", Green, White, 2, 2),
        T("Novorizontino", "NOV", Yellow, Black, 1, 2),
        T("Vila Nova", "VIL", Red, White, 0, 1),
        // extras (fora da Série A de 2027)
        T("Botafogo", "BOT", Black, White, 2, 4, false),
        T("Internacional", "INT", Red, White, 0, 3, false),
        T("Ceará", "CEA", Black, White, 2, 2, false),
        T("Sport", "SPT", Red, Black, 4, 2, false),
        T("Goiás", "GOI", Green, White, 0, 2, false),
        T("Atlético-GO", "ACG", Red, Black, 4, 2, false),
        T("América-MG", "AME", Green, Black, 2, 2, false),
        T("Chapecoense", "CHP", Green, White, 0, 2, false),
        T("Remo", "REM", C(0.05f, 0.12f, 0.35f), White, 0, 2, false),
        T("CRB", "CRB", Red, White, 4, 1, false),
        T("Náutico", "NAU", Red, White, 2, 1, false),
        T("Santa Cruz", "SCZ", Black, Red, 4, 1, false),
        T("Avaí", "AVA", Blue, White, 0, 2, false),
        T("Figueirense", "FIG", Black, White, 2, 1, false),
        T("Paysandu", "PAY", Sky, White, 2, 2, false),
        T("CSA", "CSA", Blue, White, 4, 1, false),
    };

    // clássicos: times do mesmo grupo são rivais
    static readonly string[][] RivalGroups =
    {
        new[] { "FLA", "FLU", "VAS", "BOT" },
        new[] { "PAL", "COR", "SAO", "SAN" },
        new[] { "GRE", "INT" },
        new[] { "CAM", "CRU", "AME" },
        new[] { "BAH", "VIT" },
        new[] { "CAP", "CFC" },
        new[] { "FOR", "CEA" },
        new[] { "SPT", "NAU", "SCZ" },
        new[] { "GOI", "ACG", "VIL" },
        new[] { "CRB", "CSA" },
        new[] { "CHP", "AVA", "FIG" },
        new[] { "REM", "PAY" },
    };

    public static bool AreRivals(int a, int b)
    {
        if (a < 0 || b < 0 || a == b) return false;
        string ta = All[a].tag, tb = All[b].tag;
        foreach (var g in RivalGroups)
        {
            bool ha = false, hb = false;
            foreach (var t in g) { if (t == ta) ha = true; if (t == tb) hb = true; }
            if (ha && hb) return true;
        }
        return false;
    }

    // Adversários da campanha: todos os times da Série A menos o seu, do mais fraco para o mais forte.
    // Os rivais ficam para o fim (os jogos mais difíceis).
    public static List<int> CampaignOrder(int mine)
    {
        var list = new List<int>();
        for (int i = 0; i < All.Length; i++)
            if (i != mine && (All[i].serieA || AreRivals(mine, i))) list.Add(i);   // extras só entram como rivais
        list.Sort((a, b) =>
        {
            bool ra = AreRivals(mine, a), rb = AreRivals(mine, b);
            if (ra != rb) return ra ? 1 : -1;
            if (All[a].strength != All[b].strength) return All[a].strength.CompareTo(All[b].strength);
            return string.CompareOrdinal(All[a].name, All[b].name);
        });
        return list;
    }

    // ---------- escudos genéricos ----------
    static readonly Dictionary<int, Texture2D> cache = new Dictionary<int, Texture2D>();

    static readonly Dictionary<int, bool> real = new Dictionary<int, bool>();

    // Escudo do time: primeiro procura a imagem em Assets/Resources/Escudos/<SIGLA>.png;
    // se não houver, desenha o escudo genérico com as cores do time.
    public static Texture2D Shield(int i)
    {
        if (i < 0 || i >= All.Length) return null;
        if (cache.TryGetValue(i, out var t) && t != null) return t;
        t = Resources.Load<Texture2D>("Escudos/" + All[i].tag);
        real[i] = t != null;
        if (t == null) t = MakeShield(All[i]);
        cache[i] = t;
        return t;
    }

    // true = o time tem a imagem do escudo (aí a sigla não é escrita por cima)
    public static bool HasRealShield(int i)
    {
        if (i < 0 || i >= All.Length) return false;
        if (!real.ContainsKey(i)) Shield(i);
        return real.TryGetValue(i, out var r) && r;
    }

    // meia largura do escudo na altura v (0 = ponta de baixo, 1 = topo)
    static float HalfWidth(float v)
    {
        if (v >= 0.45f) return 0.46f;
        float k = Mathf.Clamp01((0.45f - v) / 0.43f);
        return 0.46f * Mathf.Sqrt(Mathf.Max(0f, 1f - k * k));
    }

    static Texture2D MakeShield(Team tm)
    {
        const int w = 96, h = 112;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color[w * h];
        Color outline = new Color(0.04f, 0.05f, 0.10f, 1f);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                // distância (em fração da largura) até a borda: lados, topo e ponta
                float side = HalfWidth(v) - Mathf.Abs(u - 0.5f);
                float top = 0.965f - v - 0.03f * Mathf.Abs(u - 0.5f);   // topo levemente arqueado
                float sd = Mathf.Min(side, top * (float)h / w);
                if (v < 0.02f) sd = Mathf.Min(sd, (v - 0.02f));
                float a = Mathf.Clamp01(sd * w + 0.5f);
                if (a <= 0f) { px[y * w + x] = new Color(0f, 0f, 0f, 0f); continue; }

                Color c;
                if (sd < 0.055f) c = outline;
                else if (sd < 0.085f) c = tm.c2;
                else c = PatternColor(tm, u, v);
                // brilho suave no alto e sombra embaixo, para dar volume
                c = Color.Lerp(c, Color.white, Mathf.Clamp01((v - 0.75f) * 0.35f));
                c = Color.Lerp(c, Color.black, Mathf.Clamp01((0.35f - v) * 0.30f));
                c.a = a;
                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Color PatternColor(Team tm, float u, float v)
    {
        switch (tm.pattern)
        {
            case 1: return u < 0.5f ? tm.c1 : tm.c2;                                         // metades
            case 2: return (Mathf.FloorToInt(u * 5f) % 2 == 0) ? tm.c1 : tm.c2;              // listras verticais
            case 3: return Mathf.Abs(u - (1f - v)) < 0.13f ? tm.c2 : tm.c1;                  // faixa diagonal
            case 4: return (Mathf.FloorToInt(v * 6f) % 2 == 0) ? tm.c1 : tm.c2;              // listras horizontais
            default: return Mathf.Abs(v - 0.55f) < 0.12f ? tm.c2 : tm.c1;                    // faixa no meio
        }
    }
}
