using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Jogo de pênaltis 2D. Coloque este script em um GameObject vazio chamado "Game".
// O campo, o gol, o goleiro e a bola são criados por código (nenhuma arte é necessária).
// A interface usa OnGUI para ser simples; depois dá para trocar por Canvas/UI.
public class PenaltyGame : MonoBehaviour
{
    enum State { Menu, Aiming, Shooting, Result, GameOver, Ranking }

    // ---------- Ajustes de gameplay (mexa à vontade) ----------
    [Header("Gameplay")]
    [SerializeField] float flightTime = 0.5f;        // tempo do chute até o gol
    [SerializeField] float baseGuessChance = 0.25f;  // chance inicial do goleiro adivinhar o lado
    [SerializeField] float guessPerGoal = 0.05f;     // quanto a chance aumenta a cada gol
    [SerializeField] float maxGuessChance = 0.7f;
    [SerializeField] float baseReach = 1.3f;         // alcance do goleiro
    [SerializeField] float reachPerGoal = 0.04f;
    [SerializeField] float maxReach = 1.8f;

    // ---------- Geometria do campo (unidades do mundo) ----------
    static readonly Vector2 GoalCenter = new Vector2(0f, 2.6f);
    const float GoalW = 8f;
    const float GoalH = 3f;
    static readonly Vector2 BallStart = new Vector2(0f, -3.4f);
    static readonly Vector2 KeeperStart = new Vector2(0f, 1.95f);
    const float BallSize = 0.7f;

    State state = State.Menu;
    State rankingReturn = State.Menu;

    Camera cam;
    SpriteRenderer ball, keeper;
    Sprite squareSprite, circleSprite;

    int score;
    string playerName = "";
    string resultText = "";
    string submitStatus = "";
    List<DreamloLeaderboard.Entry> ranking = new List<DreamloLeaderboard.Entry>();
    bool rankingLoading;

    // estado do chute em andamento
    float stateStart;
    float shotT;
    Vector2 shotTarget, keeperTarget;
    bool shotOnTarget, shotSaved;

    // estilos de interface
    GUIStyle title, big, hud, small, field, button, rowStyle;

    // ---------------------------------------------------------
    void Start()
    {
        cam = Camera.main;
        if (cam != null)
        {
            cam.orthographic = true;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.backgroundColor = new Color(0.1f, 0.35f, 0.15f);
            cam.clearFlags = CameraClearFlags.SolidColor;
        }

        squareSprite = MakeSquareSprite();
        circleSprite = MakeCircleSprite();
        BuildScene();

        playerName = PlayerPrefs.GetString("playerName", "");
        ResetRound();
        SetState(State.Menu);
    }

    // ---------- Construção visual ----------
    SpriteRenderer MakeSprite(string n, Sprite s, Color c, Vector2 pos, Vector2 size, int order, Transform parent = null)
    {
        var go = new GameObject(n);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.color = c;
        sr.sortingOrder = order;
        return sr;
    }

    void BuildScene()
    {
        var root = new GameObject("Cenario").transform;

        // gramado em faixas
        for (int i = 0; i < 8; i++)
        {
            float y = -6f + i * 1.8f;
            Color c = (i % 2 == 0) ? new Color(0.16f, 0.52f, 0.22f) : new Color(0.20f, 0.58f, 0.26f);
            MakeSprite("Faixa" + i, squareSprite, c, new Vector2(0f, y + 0.9f), new Vector2(40f, 1.8f), -10, root);
        }

        // rede do gol
        MakeSprite("Rede", squareSprite, new Color(0.05f, 0.2f, 0.1f, 0.55f), GoalCenter, new Vector2(GoalW, GoalH), -5, root);
        for (float x = -GoalW / 2f + 0.5f; x < GoalW / 2f; x += 0.5f)
            MakeSprite("RedeV", squareSprite, new Color(1f, 1f, 1f, 0.18f), new Vector2(x, GoalCenter.y), new Vector2(0.03f, GoalH), -4, root);
        for (float y = GoalCenter.y - GoalH / 2f + 0.5f; y < GoalCenter.y + GoalH / 2f; y += 0.5f)
            MakeSprite("RedeH", squareSprite, new Color(1f, 1f, 1f, 0.18f), new Vector2(0f, y), new Vector2(GoalW, 0.03f), -4, root);

        // traves
        float p = 0.18f;
        MakeSprite("TraveEsq", squareSprite, Color.white, new Vector2(-GoalW / 2f - p / 2f, GoalCenter.y + p / 2f), new Vector2(p, GoalH + p), -3, root);
        MakeSprite("TraveDir", squareSprite, Color.white, new Vector2(GoalW / 2f + p / 2f, GoalCenter.y + p / 2f), new Vector2(p, GoalH + p), -3, root);
        MakeSprite("Trave", squareSprite, Color.white, new Vector2(0f, GoalCenter.y + GoalH / 2f + p / 2f), new Vector2(GoalW + 2f * p, p), -3, root);

        // marca do pênalti
        MakeSprite("Marca", circleSprite, new Color(1f, 1f, 1f, 0.8f), BallStart + new Vector2(0f, -0.1f), new Vector2(0.25f, 0.25f), -2, root);

        // goleiro: corpo + cabeça
        keeper = MakeSprite("Goleiro", squareSprite, new Color(0.95f, 0.75f, 0.1f), KeeperStart, new Vector2(1.1f, 1.7f), 3);
        var head = MakeSprite("Cabeca", circleSprite, new Color(0.96f, 0.80f, 0.65f), Vector2.zero, Vector2.one, 4, keeper.transform);
        head.transform.localPosition = new Vector3(0f, 0.62f, 0f);
        head.transform.localScale = new Vector3(0.55f / 1.1f, 0.55f / 1.7f, 1f);
        var gloveL = MakeSprite("LuvaE", circleSprite, new Color(0.9f, 0.2f, 0.2f), Vector2.zero, Vector2.one, 4, keeper.transform);
        gloveL.transform.localPosition = new Vector3(-0.72f, 0.3f, 0f);
        gloveL.transform.localScale = new Vector3(0.4f / 1.1f, 0.4f / 1.7f, 1f);
        var gloveR = MakeSprite("LuvaD", circleSprite, new Color(0.9f, 0.2f, 0.2f), Vector2.zero, Vector2.one, 4, keeper.transform);
        gloveR.transform.localPosition = new Vector3(0.72f, 0.3f, 0f);
        gloveR.transform.localScale = new Vector3(0.4f / 1.1f, 0.4f / 1.7f, 1f);

        // bola
        ball = MakeSprite("Bola", circleSprite, Color.white, BallStart, new Vector2(BallSize, BallSize), 5);
    }

    static Sprite MakeSquareSprite()
    {
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var px = new Color[16];
        for (int i = 0; i < 16; i++) px[i] = Color.white;
        tex.SetPixels(px);
        tex.filterMode = FilterMode.Point;
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
    }

    static Sprite MakeCircleSprite()
    {
        const int N = 128;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        float r = N / 2f;
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01((1f - d) * r * 0.5f);      // borda suave
                float edge = Mathf.InverseLerp(0.82f, 0.9f, d);    // contorno escuro
                Color c = Color.Lerp(Color.white, new Color(0.15f, 0.15f, 0.15f), edge);
                px[y * N + x] = new Color(c.r, c.g, c.b, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
    }

    // ---------- Fluxo do jogo ----------
    void SetState(State s)
    {
        state = s;
        stateStart = Time.time;
    }

    void ResetRound()
    {
        ball.transform.position = BallStart;
        ball.transform.localScale = new Vector3(BallSize, BallSize, 1f);
        keeper.transform.position = KeeperStart;
        keeper.transform.rotation = Quaternion.identity;
        shotT = 0f;
    }

    void StartGame()
    {
        playerName = (playerName ?? "").Replace("*", "").Replace("|", "").Trim();
        if (playerName.Length == 0) playerName = "Jogador" + Random.Range(100, 999);
        PlayerPrefs.SetString("playerName", playerName);
        score = 0;
        submitStatus = "";
        ResetRound();
        SetState(State.Aiming);
    }

    void EndGame()
    {
        SetState(State.GameOver);
        submitStatus = "Enviando pontuação...";
        if (DreamloLeaderboard.Instance == null)
        {
            submitStatus = "Placar indisponível (objeto Leaderboard ausente).";
            return;
        }
        DreamloLeaderboard.Instance.SubmitScore(playerName, score, ok =>
        {
            submitStatus = ok ? "Pontuação enviada!" : "Falha ao enviar. Verifique a internet.";
            LoadRanking();
        });
    }

    void LoadRanking()
    {
        if (DreamloLeaderboard.Instance == null) return;
        rankingLoading = true;
        DreamloLeaderboard.Instance.GetTop(10, list =>
        {
            ranking = list;
            rankingLoading = false;
        });
    }

    float GuessChance() { return Mathf.Min(baseGuessChance + guessPerGoal * score, maxGuessChance); }
    float Reach() { return Mathf.Min(baseReach + reachPerGoal * score, maxReach); }

    static int ZoneOf(float x)
    {
        if (x < -GoalW / 6f) return 0;
        if (x > GoalW / 6f) return 2;
        return 1;
    }

    static float ZoneCenter(int z) { return (z - 1) * (GoalW / 3f); }

    void Shoot(Vector2 target)
    {
        shotTarget = target;
        shotOnTarget = Mathf.Abs(target.x - GoalCenter.x) <= GoalW / 2f &&
                       Mathf.Abs(target.y - GoalCenter.y) <= GoalH / 2f;

        // decisão do goleiro
        if (Random.value < GuessChance())
        {
            keeperTarget = target + new Vector2(Random.Range(-0.9f, 0.9f), Random.Range(-0.5f, 0.5f));
        }
        else
        {
            int z = ZoneOf(target.x);
            int other = (z + Random.Range(1, 3)) % 3;   // qualquer zona diferente
            keeperTarget = new Vector2(ZoneCenter(other) + Random.Range(-1f, 1f),
                                       GoalCenter.y + Random.Range(-0.8f, 0.8f));
        }
        keeperTarget.x = Mathf.Clamp(keeperTarget.x, -GoalW / 2f + 0.5f, GoalW / 2f - 0.5f);
        keeperTarget.y = Mathf.Clamp(keeperTarget.y, GoalCenter.y - GoalH / 2f + 0.6f, GoalCenter.y + GoalH / 2f - 0.3f);

        shotSaved = shotOnTarget && Vector2.Distance(shotTarget, keeperTarget) < Reach();
        shotT = 0f;
        SetState(State.Shooting);
    }

    void Update()
    {
        FitCamera();

        switch (state)
        {
            case State.Aiming:
                if (Time.time - stateStart > 0.15f && Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
                {
                    Vector2 world = ScreenToWorld(Pointer.current.position.ReadValue());
                    if (world.y > -1.5f) Shoot(world);   // ignora toques na parte de baixo
                }
                break;

            case State.Shooting:
                shotT += Time.deltaTime / flightTime;
                float t = Mathf.Clamp01(shotT);
                float ease = 1f - (1f - t) * (1f - t);
                Vector2 bp = Vector2.Lerp(BallStart, shotTarget, ease);
                ball.transform.position = bp;
                float sc = Mathf.Lerp(BallSize, BallSize * 0.6f, t);
                ball.transform.localScale = new Vector3(sc, sc, 1f);
                ball.transform.Rotate(0f, 0f, 700f * Time.deltaTime);

                // goleiro mergulha
                float kt = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(shotT * 1.25f));
                Vector2 kp = Vector2.Lerp(KeeperStart, keeperTarget, kt);
                keeper.transform.position = kp;
                float tilt = Mathf.Clamp((keeperTarget.x - KeeperStart.x) * -9f, -45f, 45f);
                keeper.transform.rotation = Quaternion.Euler(0f, 0f, tilt * kt);

                if (shotT >= 1f)
                {
                    if (!shotOnTarget) { resultText = "PRA FORA!"; }
                    else if (shotSaved) { resultText = "DEFENDEU!"; }
                    else { score++; resultText = "GOOOL!"; }
                    SetState(State.Result);
                }
                break;

            case State.Result:
                if (Time.time - stateStart > 1.0f)
                {
                    if (resultText == "GOOOL!") { ResetRound(); SetState(State.Aiming); }
                    else EndGame();
                }
                break;
        }
    }

    // Garante que o gol (largura 8) sempre caiba na tela, inclusive em celular na vertical
    void FitCamera()
    {
        if (cam == null) return;
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        cam.orthographicSize = Mathf.Max(5f, 5.4f / aspect);
    }

    Vector2 ScreenToWorld(Vector2 screenPos)
    {
        Vector3 w = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -cam.transform.position.z));
        return new Vector2(w.x, w.y);
    }

    // ---------- Interface ----------
    void EnsureStyles()
    {
        if (title != null) return;
        title = new GUIStyle(GUI.skin.label) { fontSize = 80, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        title.normal.textColor = Color.white;
        big = new GUIStyle(GUI.skin.label) { fontSize = 84, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        big.normal.textColor = new Color(1f, 0.9f, 0.2f);
        hud = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        hud.normal.textColor = Color.white;
        small = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
        small.normal.textColor = Color.white;
        field = new GUIStyle(GUI.skin.textField) { fontSize = 32, alignment = TextAnchor.MiddleCenter };
        button = new GUIStyle(GUI.skin.button) { fontSize = 34, fontStyle = FontStyle.Bold };
        rowStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleLeft };
    }

    void DrawPanel(float W, float H)
    {
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.75f);
        GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture);
        GUI.color = old;
    }

    void OnGUI()
    {
        float s = Screen.height / 720f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float W = Screen.width / s, H = 720f;
        EnsureStyles();

        switch (state)
        {
            case State.Aiming:
            case State.Shooting:
            case State.Result:
                GUI.Label(new Rect(24, 10, 500, 60), "Gols: " + score, hud);
                if (state == State.Result) GUI.Label(new Rect(0, H * 0.38f, W, 120), resultText, big);
                if (state == State.Aiming && score == 0)
                    GUI.Label(new Rect(0, H - 70, W, 50), "Toque ou clique no gol para chutar", small);
                break;

            case State.Menu: DrawMenu(W, H); break;
            case State.GameOver: DrawGameOver(W, H); break;
            case State.Ranking: DrawRanking(W, H); break;
        }
    }

    void DrawMenu(float W, float H)
    {
        DrawPanel(W, H);
        GUI.Label(new Rect(0, 50, W, 110), "PÊNALTIS", title);
        GUI.Label(new Rect(0, 190, W, 40), "Seu nome:", small);
        playerName = GUI.TextField(new Rect(W / 2 - 190, 235, 380, 60), playerName ?? "", 12, field);
        if (GUI.Button(new Rect(W / 2 - 190, 325, 380, 80), "JOGAR", button)) StartGame();
        if (GUI.Button(new Rect(W / 2 - 190, 425, 380, 64), "RANKING", button))
        {
            rankingReturn = State.Menu;
            LoadRanking();
            SetState(State.Ranking);
        }
        GUI.Label(new Rect(0, H - 60, W, 40), "Faça a maior sequência de gols!", small);
    }

    void DrawGameOver(float W, float H)
    {
        DrawPanel(W, H);
        GUI.Label(new Rect(0, 60, W, 100), "FIM DE JOGO", title);
        GUI.Label(new Rect(0, 170, W, 60), "Sequência: " + score + (score == 1 ? " gol" : " gols"), small);
        GUI.Label(new Rect(0, 230, W, 50), submitStatus, small);
        if (GUI.Button(new Rect(W / 2 - 190, 320, 380, 80), "JOGAR DE NOVO", button)) StartGame();
        if (GUI.Button(new Rect(W / 2 - 190, 420, 380, 64), "RANKING", button))
        {
            rankingReturn = State.GameOver;
            LoadRanking();
            SetState(State.Ranking);
        }
        if (GUI.Button(new Rect(W / 2 - 190, 500, 380, 64), "MENU", button)) SetState(State.Menu);
    }

    void DrawRanking(float W, float H)
    {
        DrawPanel(W, H);
        GUI.Label(new Rect(0, 20, W, 80), "RANKING GLOBAL", MakeSized(title, 56));
        float y = 110f;
        if (rankingLoading) GUI.Label(new Rect(0, y, W, 50), "Carregando...", small);
        else if (ranking.Count == 0) GUI.Label(new Rect(0, y, W, 50), "Ainda não há pontuações.", small);
        else
        {
            for (int i = 0; i < ranking.Count; i++)
            {
                var e = ranking[i];
                bool me = e.name == playerName;
                rowStyle.normal.textColor = me ? new Color(1f, 0.9f, 0.2f) : Color.white;
                float x = W / 2 - 260;
                GUI.Label(new Rect(x, y, 80, 40), e.rank + "º", rowStyle);
                GUI.Label(new Rect(x + 90, y, 300, 40), e.name, rowStyle);
                GUI.Label(new Rect(x + 400, y, 120, 40), e.score.ToString(), rowStyle);
                y += 42f;
            }
        }
        if (GUI.Button(new Rect(W / 2 - 150, H - 80, 300, 60), "VOLTAR", button)) SetState(rankingReturn);
    }

    GUIStyle sizedCache;
    int sizedFor;
    GUIStyle MakeSized(GUIStyle baseStyle, int size)
    {
        if (sizedCache == null || sizedFor != size)
        {
            sizedCache = new GUIStyle(baseStyle) { fontSize = size };
            sizedFor = size;
        }
        return sizedCache;
    }
}
