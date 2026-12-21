using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Jogo de pênaltis 2D. Coloque este script em um GameObject vazio chamado "Game".
// Tudo é criado por código: o cenário (estádio, torcida, gramado, gol), o goleiro, a bola,
// os efeitos e os sons (veja ProceduralArt.cs e SoundSynth.cs). Nenhum arquivo de arte ou áudio é necessário.
// A interface usa OnGUI para ser simples; depois dá para trocar por Canvas/UI.
//
// v3 fase 1: chute na grama quica e entra no gol; "NA TRAVE!" só quando o toque cai em cima da trave/travessão;
// goleiro fica na linha do gol e defende com a mão (bola alta/média) ou com o pé (bola baixa); no celular,
// arrasta para mirar e solta para chutar. A chance de defender continua a mesma de antes.
//
// v3 fase 2: três níveis, escolhidos no menu. Os chutes são agrupados em séries ("melhor de N"):
// Fácil = melhor de 5 (faça 3 gols a cada 5 chutes), Médio = melhor de 3 (2 a cada 3), Difícil = errou, acabou.
// A série termina assim que está decidida, como numa disputa de pênaltis de verdade. A pontuação é o total de gols.
// Cada nível tem o seu recorde local e o seu ranking online (quadros facil, medio e dificil).
// Também na fase 2: gol 10% maior (8.8 x 3.3) e linhas da área com perspectiva igual.
//
// v3 fase 3: CAMPANHA (modo realista). Você escolhe um time (Série A 2027 + extras, veja Teams.cs) e enfrenta
// os outros, do mais fraco ao mais forte, com os rivais no fim. Cada jogo é uma disputa de pênaltis de verdade:
// 5 cobranças para cada lado, depois morte súbita. Você bate e também defende (clique onde o goleiro vai pular).
// Perdeu um jogo, a campanha acaba; o número de vitórias vai para o ranking "campanha".
public class PenaltyGame : MonoBehaviour
{
    enum State { Menu, Aiming, Shooting, Result, GameOver, Ranking, Tutorial, TeamSelect, MatchIntro, DefWait, MatchEnd }

    // ---------- Ajustes de gameplay (mexa à vontade) ----------
    [Header("Gameplay")]
    [SerializeField] float flightTime = 0.5f;        // tempo do chute até o gol
    [SerializeField] float baseGuessChance = 0.25f;  // chance inicial do goleiro adivinhar o lado
    [SerializeField] float guessPerGoal = 0.05f;     // quanto a chance aumenta a cada gol
    [SerializeField] float maxGuessChance = 0.7f;
    [SerializeField] float baseReach = 1.3f;         // alcance do goleiro
    [SerializeField] float reachPerGoal = 0.04f;
    [SerializeField] float maxReach = 1.8f;
    [SerializeField] float keeperSwayAmp = 0.9f;     // quanto o goleiro anda para cada lado antes do chute
    [SerializeField] float keeperSwaySpeed = 1.6f;   // velocidade desse vaivém
    [SerializeField, Range(0f, 0.8f)] float sideBias = 0.3f; // lado em que o goleiro está defende mais; lado oposto, menos

    // ---------- Geometria do campo (unidades do mundo) ----------
    static readonly Vector2 GoalCenter = new Vector2(0f, 2.75f);
    const float GoalW = 8.8f;                        // gol 10% maior que na v3 fase 1 (era 8 x 3), mesma proporção
    const float GoalH = 3.3f;
    const float GoalLineY = 1.1f;                    // GoalCenter.y - GoalH / 2
    const float FieldVanishY = 60f;                  // ponto de fuga (x = 0) para onde apontam as laterais das duas áreas
    static readonly Vector2 BallStart = new Vector2(0f, -3.4f);
    static readonly Vector2 KeeperStart = new Vector2(0f, 1.95f);
    const float BallSize = 0.7f;
    const float CamY = 1.4f;                         // a câmera olha um pouco para cima, para mostrar a torcida
    const float BoardBase = 4.58f;                   // base das placas de publicidade (logo acima do travessão: 2.75 + 1.65 + 0.18)
    const float BoardH = 0.7f;

    // ---------- Ranking online ----------
    const int MinScoreForRanking = 3;                // até 2 gols não vai para o ranking
    const int TicketAtScore = 2;                     // o bilhete da partida é pedido ao fazer este gol (precisa bater com FREE_POINTS do servidor)

    // ---------- Níveis (v3 fase 2) ----------
    const int LvFacil = 0, LvMedio = 1, LvDificil = 2;
    static readonly string[] LevelNames = { "FÁCIL", "MÉDIO", "DIFÍCIL" };
    static readonly string[] LevelTitles = { "Fácil", "Médio", "Difícil" };
    static readonly string[] LevelBoards = { "facil", "medio", "dificil" };   // quadros do servidor
    static readonly int[] LevelSeries = { 5, 3, 1 };                           // melhor de 5, melhor de 3, errou acabou
    static readonly string[] LevelRules = { "A cada 5 chutes, faça 3 gols", "A cada 3 chutes, faça 2 gols", "Errou uma vez, acabou" };
    static readonly Color[] LevelColors = { new Color(0.45f, 0.95f, 0.50f), new Color(1f, 0.74f, 0.26f), new Color(1f, 0.48f, 0.38f) };

    // ---------- Traves, quique e goleiro (v3 fase 1) ----------
    const float PostW = 0.18f;                       // espessura das traves (igual ao desenho do gol)
    const float PostHitMargin = 0.12f;               // folga em volta da trave: o toque precisa cair em cima dela (+ esta folga) para ser "na trave"
    const float BounceEntryHeight = 0.4f;            // altura (acima da linha do gol) em que a bola quicada entra no gol
    const float LowPoseMaxY = 1.8f;                  // bola abaixo disso: o goleiro defende com o pé; acima, com a mão
    const float KeeperMaxX = GoalW / 2f - 0.6f;      // o goleiro nunca passa daqui (3.8; o gol vai até 4.4)
    const float KeeperMaxY = 2.9f;                   // salto máximo: a cabeça fica sempre abaixo do travessão
    const float ArmLenMax = 1.30f;                   // ombro até a ponta da luva, com o braço esticado (parado dá 0.78)
    const float LegLenMax = 0.95f;                   // quadril até a ponta da chuteira, com a perna esticada (parada dá 0.38)

    State state = State.Menu;
    State rankingReturn = State.Menu;

    Camera cam;
    float shake;

    // sprites gerados por código
    Sprite squareSprite, circleSprite, ringSprite, roundSprite, vignetteSprite;

    // objetos da cena
    SpriteRenderer ball, ballShadow, keeperShadow, reticle, reticleDot;
    Transform keeperRoot, armL, armR, netT, crowdRoot, vignetteT, fxRoot;
    Transform legL, legR, armSpL, armSpR, gloveL, gloveR, sockL, sockR, bootL, bootR;   // membros do goleiro
    Vector3 armSpBase, sockBase;
    Texture2D ballTex;
    Vector3 netBaseScale;
    float netPulse, crowdPulse, goalFlash, flashTimer, trailTimer;

    // pontuação e textos
    int score, best;
    bool isRecord;
    string playerName = "";
    string resultText = "";
    int resultKind;                                  // 0 gol, 1 defesa, 2 pra fora, 3 na trave
    string submitStatus = "";
    List<DreamloLeaderboard.Entry> ranking = new List<DreamloLeaderboard.Entry>();
    bool rankingLoading;
    int rankingLevel = LvDificil;                    // aba aberta no ranking
    int rankingReq;                                  // ignora respostas de abas antigas

    // nível e série atual
    int level = LvDificil;
    readonly List<bool> seriesShots = new List<bool>();   // chutes da série atual (true = gol)
    bool seriesWonNow, gameLostNow;                  // resultado do último chute para a série
    string bannerSub = "";                           // linha embaixo de GOOOL! / DEFENDEU!

    // ---------- Campanha / modo realista (v3 fase 3) ----------
    const string CampaignBoard = "campanha";
    const float DiveTime = 0.35f;                    // tempo do mergulho do goleiro até o ponto escolhido
    const float SaveRadius = 1.0f;                   // distância da mão até a bola para defender
    static readonly string[] RankTabNames = { "FÁCIL", "MÉDIO", "DIFÍCIL", "CAMPANHA" };
    static readonly string[] RankTabBoards = { "facil", "medio", "dificil", CampaignBoard };
    bool matchMode;                                  // true = jogo da campanha
    bool botKicking;                                 // true = o adversário está batendo e você defende
    int myTeam = -1, pickTeam = -1, oppTeam = -1;
    readonly List<int> campaignOrder = new List<int>();
    int campaignStage, campaignWins, bestCampaign;
    bool campaignChampion, campaignOver, campaignRecord;
    readonly List<bool> kicksMine = new List<bool>(), kicksTheirs = new List<bool>();
    int matchOutcome;                                // 0 em andamento, 1 vitória, -1 derrota
    float defKickAt, curFlight;
    bool defDiveSet;
    Vector2 defDive;
    float defDiveAt;
    readonly List<SpriteRenderer> keeperJersey = new List<SpriteRenderer>();
    SpriteRenderer keeperStripe;
    // estádio a caráter (campanha): torcida inteira do adversário
    readonly List<SpriteRenderer> crowdRenderers = new List<SpriteRenderer>();
    Sprite crowdDefaultSprite;
    readonly Dictionary<int, Sprite> crowdTeamSprites = new Dictionary<int, Sprite>();
    Transform fanRoot;
    int fanTeam = -1, fanBehaviors;
    readonly List<Transform> bigFlags = new List<Transform>(), smallFlags = new List<Transform>();
    readonly List<float> bigFlagBaseY = new List<float>();
    float fanFxTimer;
    // placas de "títulos" na parede verde
    readonly Dictionary<string, List<DreamloLeaderboard.Entry>> topByBoard = new Dictionary<string, List<DreamloLeaderboard.Entry>>();
    readonly HashSet<string> topRequested = new HashSet<string>();
    static readonly Color DefaultJersey = new Color(0.98f, 0.80f, 0.12f);
    static readonly Color DefaultStripe = new Color(0.90f, 0.52f, 0.08f);

    // estado do chute em andamento
    float stateStart;
    float shotT;
    Vector2 shotTarget, keeperTarget, keeperFrom, ballVel;
    float idleT, idleSign = 1f, idleSpeedMul = 1f;   // vaivém do goleiro: recomeça do centro a cada cobrança
    bool shotOnTarget, shotSaved;
    enum ShotKind { Goal, Bounce, Post, Out }        // gol direto, quique na grama, trave/travessão, fora
    ShotKind shotKind;
    Vector2 bounceSpot, ballGround;                  // onde a bola toca a grama / ponto do gramado sob a bola (sombra)
    bool bounceDone;
    float ballGravity;                               // movimento da bola depois do chute (defesa, trave, fora)
    bool ballShrink;

    // pose final do goleiro neste chute (calculada em PlanKeeper)
    Vector2 poseRoot;
    float poseLean, poseArmL = -55f, poseArmR = 55f, poseLegL, poseLegR;
    float poseArmLExt = 1f, poseArmRExt = 1f, poseLegLExt = 1f, poseLegRExt = 1f;

    // mira por arrastar (celular): o dedo fica embaixo e a mira aparece acima dele
    bool aimTouching, touchAimValid;
    Vector2 touchAimWorld;

    // ---------- efeitos (confete, poeira, anéis) ----------
    class Fx
    {
        public Transform t;
        public SpriteRenderer sr;
        public Vector2 vel;
        public float rotVel, age, life, gravity, drag, sx, sy, growth;
        public Color color;
        public bool active;
    }

    class RingFx
    {
        public Transform t;
        public SpriteRenderer sr;
        public float age, life, maxSize;
        public Color color;
        public bool active;
    }

    readonly List<Fx> fxPool = new List<Fx>();
    readonly List<RingFx> ringPool = new List<RingFx>();

    static readonly Color[] ConfettiColors =
    {
        new Color(1f, 0.85f, 0.15f), new Color(0.2f, 0.85f, 0.35f), new Color(0.25f, 0.55f, 1f),
        new Color(1f, 1f, 1f), new Color(1f, 0.30f, 0.30f), new Color(1f, 0.60f, 0.15f)
    };

    // ---------- áudio ----------
    AudioSource sfx, ambience;
    AudioClip clipKick, clipGoal, clipSave, clipMiss, clipWhistle, clipClick, clipCrowd;
    bool muted;

    // ---------- interface ----------
    bool stylesReady;
    float guiScale = 1f;
    Rect soundRect;
    GUIStyle textStyle, cardStyle, pillStyle, rowStyle, rowMeStyle, fieldStyle;
    float textMaxW;                               // largura máxima do texto na tela atual (0 = usa a do retângulo)
    readonly GUIContent fitContent = new GUIContent();
    GUIStyle btnGreen, btnBlue, btnGray, btnSound, btnOrange, glowStyle, wrapStyle;
    GUIStyle btnLvlOff, btnPurple;
    GUIStyle[] btnLvlOn;
    Texture2D circleTex, ringTex;

    // ---------- pausa e tutorial ----------
    bool paused;
    float unpausedAt = -10f;   // ignora o clique que acabou de fechar a pausa
    Rect pauseRect;
    int tutPage;
    bool tutSeen;

    // =========================================================
    void Start()
    {
        cam = Camera.main;
        if (cam != null)
        {
            cam.orthographic = true;
            cam.transform.position = new Vector3(0f, CamY, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.09f);
            cam.clearFlags = CameraClearFlags.SolidColor;
        }

        squareSprite = MakeSquareSprite();
        circleSprite = ProceduralArt.ToSprite(ProceduralArt.Circle(128));
        ringSprite = ProceduralArt.ToSprite(ProceduralArt.Ring(128, 9f));
        roundSprite = ProceduralArt.ToSprite(ProceduralArt.RoundedRect(64, 64, 24f,
                          new Color(1f, 1f, 1f, 1f), new Color(0.72f, 0.75f, 0.82f, 1f)));

        BuildScene();
        SetupAudio();

        playerName = PlayerPrefs.GetString("playerName", "");
        // quem já jogava (tem recorde) continua no Difícil, que é o modo antigo; quem chega agora começa no Fácil
        int defLevel = PlayerPrefs.GetInt("bestScore", 0) > 0 ? LvDificil : LvFacil;
        SetLevel(PlayerPrefs.GetInt("level", defLevel));
        rankingLevel = level;
        tutSeen = PlayerPrefs.GetInt("tutSeen", 0) == 1;
        pickTeam = Mathf.Clamp(PlayerPrefs.GetInt("team", -1), -1, Teams.All.Length - 1);
        bestCampaign = PlayerPrefs.GetInt("bestScore_" + CampaignBoard, 0);
        ResetRound();
        SetState(State.Menu);
    }

    // ---------- Construção visual ----------
    // size = tamanho em unidades do mundo; pos = posição local (no mundo, se não houver pai)
    SpriteRenderer MakeSprite(string n, Sprite s, Color c, Vector2 pos, Vector2 size, int order, Transform parent = null)
    {
        var go = new GameObject(n);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
        Vector3 b = s.bounds.size;
        go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.color = c;
        sr.sortingOrder = order;
        return sr;
    }

    // x de uma linha do gramado na altura y, para uma linha que toca a linha de fundo em xAtGoalLine
    // e segue em direção ao ponto de fuga (perspectiva leve, igual para todas as linhas)
    static float Persp(float xAtGoalLine, float y)
    {
        return xAtGoalLine * (FieldVanishY - y) / (FieldVanishY - GoalLineY);
    }

    void Line(Transform parent, Vector2 a, Vector2 b, float width, Color c, int order)
    {
        Vector2 d = b - a;
        var sr = MakeSprite("Linha", squareSprite, c, (a + b) * 0.5f, new Vector2(d.magnitude, width), order, parent);
        sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
    }

    void BuildScene()
    {
        var root = new GameObject("Cenario").transform;
        fxRoot = new GameObject("Efeitos").transform;

        // ---- torcida (3 cópias lado a lado, as laterais espelhadas) ----
        crowdRoot = new GameObject("Torcida").transform;
        crowdRoot.SetParent(root, false);
        var crowdSprite = ProceduralArt.ToSprite(ProceduralArt.Crowd(1024, 384, 42));
        const float crowdW = 24f;
        const float crowdH = 9f;
        for (int i = -1; i <= 1; i++)
        {
            var cs = MakeSprite("Torcida" + i, crowdSprite, Color.white,
                                new Vector2(i * crowdW, BoardBase + BoardH + crowdH / 2f),
                                new Vector2(crowdW, crowdH), -90, crowdRoot);
            cs.flipX = (i != 0);
            crowdRenderers.Add(cs);
        }
        crowdDefaultSprite = crowdSprite;

        // ---- placas de publicidade ----
        var boardSprite = ProceduralArt.ToSprite(ProceduralArt.Boards(1600, 100));
        const float boardW = 11.2f;
        for (int i = -4; i <= 4; i++)
            MakeSprite("Placa" + i, boardSprite, Color.white,
                       new Vector2(i * boardW, BoardBase + BoardH / 2f), new Vector2(boardW, BoardH), -85, root);
        MakeSprite("SombraPlaca", squareSprite, new Color(0f, 0f, 0f, 0.35f),
                   new Vector2(0f, BoardBase - 0.1f), new Vector2(120f, 0.2f), -84, root);

        // ---- gramado com listras em perspectiva (mais altas perto da câmera) ----
        Color c1 = new Color(0.13f, 0.47f, 0.20f);
        Color c2 = new Color(0.17f, 0.55f, 0.25f);
        float edge = GoalLineY;
        float h = 0.55f;
        int idx = 0;
        while (edge > -16f)
        {
            MakeSprite("Faixa" + idx, squareSprite, (idx % 2 == 0) ? c1 : c2,
                       new Vector2(0f, edge - h / 2f), new Vector2(120f, h + 0.02f), -70, root);
            edge -= h;
            h *= 1.2f;
            idx++;
        }

        // área atrás do gol (mais escura)
        MakeSprite("AtrasDoGol", squareSprite, new Color(0.07f, 0.28f, 0.13f),
                   new Vector2(0f, (GoalLineY + BoardBase) / 2f), new Vector2(120f, BoardBase - GoalLineY), -69, root);

        // ---- linhas do campo ----
        Color white = new Color(1f, 1f, 1f, 0.9f);
        Line(root, new Vector2(-60f, GoalLineY), new Vector2(60f, GoalLineY), 0.08f, white, -60);      // linha de fundo
        // As laterais da pequena e da grande área apontam para o mesmo ponto de fuga, então as duas abrem
        // no mesmo padrão (antes a pequena área abria bem mais que a grande e parecia torta).
        const float smallX = 6.4f, smallY = -0.6f;       // pequena área: canto na linha de fundo e linha da frente
        const float bigX = 9.0f, bigY = -7.2f;           // grande área
        float smallFront = Persp(smallX, smallY), bigFront = Persp(bigX, bigY);
        Line(root, new Vector2(-smallFront, smallY), new Vector2(smallFront, smallY), 0.07f, white, -60);   // pequena área
        Line(root, new Vector2(-smallFront, smallY), new Vector2(-smallX, GoalLineY), 0.07f, white, -60);
        Line(root, new Vector2(smallFront, smallY), new Vector2(smallX, GoalLineY), 0.07f, white, -60);
        Line(root, new Vector2(-bigFront, bigY), new Vector2(-bigX, GoalLineY), 0.08f, white, -60);         // grande área
        Line(root, new Vector2(bigFront, bigY), new Vector2(bigX, GoalLineY), 0.08f, white, -60);
        Line(root, new Vector2(-bigFront, bigY), new Vector2(bigFront, bigY), 0.09f, white, -60);

        // marca do pênalti
        MakeSprite("Marca", circleSprite, new Color(1f, 1f, 1f, 0.9f),
                   new Vector2(BallStart.x, BallStart.y - 0.3f), new Vector2(0.34f, 0.2f), -55, root);

        // ---- rede do gol ----
        var netSprite = ProceduralArt.ToSprite(ProceduralArt.Net(320, 120, 20));
        var netSr = MakeSprite("Rede", netSprite, Color.white, GoalCenter, new Vector2(GoalW, GoalH), -30, root);
        netT = netSr.transform;
        netBaseScale = netT.localScale;
        MakeSprite("RedeSombra", squareSprite, new Color(0f, 0f, 0f, 0.30f),
                   new Vector2(0f, GoalCenter.y + GoalH / 2f - 0.3f), new Vector2(GoalW, 0.6f), -29, root);

        // ---- traves (branco com um sombreado fino para dar volume) ----
        float p = PostW;
        Color shade = new Color(0.72f, 0.76f, 0.84f);
        MakeSprite("TraveEsq", squareSprite, Color.white,
                   new Vector2(-GoalW / 2f - p / 2f, GoalCenter.y + p / 2f), new Vector2(p, GoalH + p), -20, root);
        MakeSprite("TraveEsqSombra", squareSprite, shade,
                   new Vector2(-GoalW / 2f - 0.03f, GoalCenter.y + p / 2f), new Vector2(0.06f, GoalH + p), -19, root);
        MakeSprite("TraveDir", squareSprite, Color.white,
                   new Vector2(GoalW / 2f + p / 2f, GoalCenter.y + p / 2f), new Vector2(p, GoalH + p), -20, root);
        MakeSprite("TraveDirSombra", squareSprite, shade,
                   new Vector2(GoalW / 2f + 0.03f, GoalCenter.y + p / 2f), new Vector2(0.06f, GoalH + p), -19, root);
        MakeSprite("Trave", squareSprite, Color.white,
                   new Vector2(0f, GoalCenter.y + GoalH / 2f + p / 2f), new Vector2(GoalW + 2f * p, p), -20, root);
        MakeSprite("TraveSombra", squareSprite, shade,
                   new Vector2(0f, GoalCenter.y + GoalH / 2f + 0.03f), new Vector2(GoalW, 0.06f), -19, root);

        // ---- sombras ----
        ballShadow = MakeSprite("SombraBola", circleSprite, new Color(0f, 0f, 0f, 0.35f),
                                new Vector2(BallStart.x + 0.05f, BallStart.y - 0.3f), new Vector2(0.6f, 0.2f), -40, root);
        keeperShadow = MakeSprite("SombraGoleiro", circleSprite, new Color(0f, 0f, 0f, 0.35f),
                                  new Vector2(KeeperStart.x, GoalLineY - 0.02f), new Vector2(1.0f, 0.28f), -38, root);

        BuildKeeper();

        // ---- bola ----
        ballTex = ProceduralArt.Ball(160);
        ball = MakeSprite("Bola", ProceduralArt.ToSprite(ballTex), Color.white, BallStart, new Vector2(BallSize, BallSize), 20);

        // ---- mira (só aparece com mouse) ----
        reticle = MakeSprite("Mira", ringSprite, new Color(1f, 1f, 1f, 0.85f), Vector2.zero, new Vector2(0.6f, 0.6f), 45, root);
        reticleDot = MakeSprite("MiraPonto", circleSprite, new Color(1f, 1f, 1f, 0.9f), Vector2.zero, new Vector2(0.1f, 0.1f), 46, root);
        reticle.enabled = false;
        reticleDot.enabled = false;

        // ---- escurecimento nas bordas da tela (filho da câmera) ----
        if (cam != null)
        {
            vignetteSprite = ProceduralArt.ToSprite(ProceduralArt.Vignette(128, 72));
            var v = MakeSprite("Vinheta", vignetteSprite, Color.white, Vector2.zero, Vector2.one, 100);
            vignetteT = v.transform;
            vignetteT.SetParent(cam.transform, false);
            vignetteT.localPosition = new Vector3(0f, 0f, 10f);
            vignetteT.localRotation = Quaternion.identity;
        }
    }

    void BuildKeeper()
    {
        keeperRoot = new GameObject("Goleiro").transform;
        keeperRoot.position = KeeperStart;
        Transform k = keeperRoot;

        Color jersey = new Color(0.98f, 0.80f, 0.12f);
        Color stripe = new Color(0.90f, 0.52f, 0.08f);
        Color shorts = new Color(0.10f, 0.13f, 0.30f);
        Color skin = new Color(0.96f, 0.78f, 0.62f);
        Color hair = new Color(0.20f, 0.12f, 0.08f);
        Color boot = new Color(0.08f, 0.08f, 0.10f);
        Color glove = new Color(0.95f, 0.25f, 0.22f);
        Color eye = new Color(0.10f, 0.10f, 0.12f);

        // pernas (o pivô fica no quadril; a perna pende para baixo quando o ângulo é 0 e pode esticar para defender)
        legL = new GameObject("QuadrilE").transform;
        legL.SetParent(k, false);
        legL.localPosition = new Vector3(-0.19f, -0.50f, 0f);
        legR = new GameObject("QuadrilD").transform;
        legR.SetParent(k, false);
        legR.localPosition = new Vector3(0.19f, -0.50f, 0f);
        sockL = MakeSprite("MeiaE", roundSprite, jersey, new Vector2(0f, -0.16f), new Vector2(0.24f, 0.42f), 10, legL).transform;
        bootL = MakeSprite("ChuteiraE", roundSprite, boot, new Vector2(-0.02f, -0.30f), new Vector2(0.32f, 0.16f), 11, legL).transform;
        sockR = MakeSprite("MeiaD", roundSprite, jersey, new Vector2(0f, -0.16f), new Vector2(0.24f, 0.42f), 10, legR).transform;
        bootR = MakeSprite("ChuteiraD", roundSprite, boot, new Vector2(0.02f, -0.30f), new Vector2(0.32f, 0.16f), 11, legR).transform;
        sockBase = sockL.localScale;
        MakeSprite("ShortE", roundSprite, shorts, new Vector2(-0.18f, -0.36f), new Vector2(0.34f, 0.46f), 12, k);
        MakeSprite("ShortD", roundSprite, shorts, new Vector2(0.18f, -0.36f), new Vector2(0.34f, 0.46f), 12, k);

        // tronco
        MakeSprite("Tronco", roundSprite, jersey, new Vector2(0f, 0.16f), new Vector2(0.84f, 0.86f), 13, k);
        MakeSprite("FaixaCamisa", squareSprite, stripe, new Vector2(0f, 0.02f), new Vector2(0.78f, 0.10f), 14, k);

        // braços (o pivô fica no ombro; o braço pende para baixo quando o ângulo é 0)
        armL = new GameObject("OmbroE").transform;
        armL.SetParent(k, false);
        armL.localPosition = new Vector3(-0.47f, 0.50f, 0f);
        armR = new GameObject("OmbroD").transform;
        armR.SetParent(k, false);
        armR.localPosition = new Vector3(0.47f, 0.50f, 0f);
        armSpL = MakeSprite("BracoE", roundSprite, jersey, new Vector2(0f, -0.27f), new Vector2(0.22f, 0.58f), 15, armL).transform;
        gloveL = MakeSprite("LuvaE", circleSprite, glove, new Vector2(0f, -0.62f), new Vector2(0.32f, 0.32f), 16, armL).transform;
        armSpR = MakeSprite("BracoD", roundSprite, jersey, new Vector2(0f, -0.27f), new Vector2(0.22f, 0.58f), 15, armR).transform;
        gloveR = MakeSprite("LuvaD", circleSprite, glove, new Vector2(0f, -0.62f), new Vector2(0.32f, 0.32f), 16, armR).transform;
        armSpBase = armSpL.localScale;

        // cabeça
        MakeSprite("Cabelo", circleSprite, hair, new Vector2(0f, 0.69f), new Vector2(0.54f, 0.50f), 17, k);
        MakeSprite("Cabeca", circleSprite, skin, new Vector2(0f, 0.63f), new Vector2(0.48f, 0.48f), 18, k);
        MakeSprite("OlhoE", circleSprite, eye, new Vector2(-0.09f, 0.64f), new Vector2(0.07f, 0.07f), 19, k);
        MakeSprite("OlhoD", circleSprite, eye, new Vector2(0.09f, 0.64f), new Vector2(0.07f, 0.07f), 19, k);

        // peças da camisa, para trocar as cores na campanha (goleiro com as cores do time que está defendendo)
        foreach (var sr in keeperRoot.GetComponentsInChildren<SpriteRenderer>())
        {
            string n = sr.gameObject.name;
            if (n == "Tronco" || n == "BracoE" || n == "BracoD" || n == "MeiaE" || n == "MeiaD") keeperJersey.Add(sr);
            else if (n == "FaixaCamisa") keeperStripe = sr;
        }

        SetArms(-55f, 55f);
    }

    void SetKeeperKit(Color jersey, Color stripe)
    {
        foreach (var sr in keeperJersey) if (sr != null) sr.color = jersey;
        if (keeperStripe != null) keeperStripe.color = stripe;
    }

    void SetKeeperKitOf(int team)
    {
        if (team < 0) { SetKeeperKit(DefaultJersey, DefaultStripe); return; }
        var t = Teams.All[team];
        SetKeeperKit(t.c1, t.c2);
    }

    void SetArms(float left, float right)
    {
        armL.localRotation = Quaternion.Euler(0f, 0f, left);
        armR.localRotation = Quaternion.Euler(0f, 0f, right);
    }

    void SetLegs(float left, float right)
    {
        legL.localRotation = Quaternion.Euler(0f, 0f, left);
        legR.localRotation = Quaternion.Euler(0f, 0f, right);
    }

    // f = 1 é o membro parado; maior que 1 estica (o braço/perna alonga e a luva/chuteira acompanha, sem deformar)
    static void StretchLimb(Transform limb, Transform end, Vector3 baseScale, float limbY, float endY, float f)
    {
        limb.localPosition = new Vector3(limb.localPosition.x, limbY * f, 0f);
        limb.localScale = new Vector3(baseScale.x, baseScale.y * f, 1f);
        end.localPosition = new Vector3(end.localPosition.x, endY * f, 0f);
    }

    void SetArmStretch(float left, float right)
    {
        StretchLimb(armSpL, gloveL, armSpBase, -0.27f, -0.62f, left);
        StretchLimb(armSpR, gloveR, armSpBase, -0.27f, -0.62f, right);
    }

    void SetLegStretch(float left, float right)
    {
        StretchLimb(sockL, bootL, sockBase, -0.16f, -0.30f, left);
        StretchLimb(sockR, bootR, sockBase, -0.16f, -0.30f, right);
    }

    // goleiro em pé, relaxado
    void ResetKeeperLimbs()
    {
        SetArms(-55f, 55f);
        SetLegs(0f, 0f);
        SetArmStretch(1f, 1f);
        SetLegStretch(1f, 1f);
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

    // ---------- Áudio ----------
    void SetupAudio()
    {
        if (cam != null && cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0f;
        sfx.ignoreListenerPause = true;   // o clique dos botões toca mesmo com o jogo pausado

        ambience = gameObject.AddComponent<AudioSource>();
        ambience.playOnAwake = false;
        ambience.loop = true;
        ambience.volume = 0.22f;
        ambience.spatialBlend = 0f;

        clipKick = SoundSynth.Kick();
        clipGoal = SoundSynth.Goal();
        clipSave = SoundSynth.Save();
        clipMiss = SoundSynth.Miss();
        clipWhistle = SoundSynth.Whistle();
        clipClick = SoundSynth.Click();
        clipCrowd = SoundSynth.CrowdLoop();

        ambience.clip = clipCrowd;
        ambience.Play();

        muted = PlayerPrefs.GetInt("muted", 0) == 1;
        AudioListener.volume = muted ? 0f : 1f;
    }

    void Play(AudioClip c, float volume = 1f)
    {
        if (c != null && sfx != null) sfx.PlayOneShot(c, volume);
    }

    // ---------- Fluxo do jogo ----------
    void SetState(State s)
    {
        state = s;
        stateStart = Time.time;
        aimTouching = false;
    }

    void ResetRound()
    {
        ball.transform.position = BallStart;
        ball.transform.rotation = Quaternion.identity;
        ball.transform.localScale = new Vector3(BallSize, BallSize, 1f);
        keeperRoot.position = KeeperStart;
        keeperRoot.rotation = Quaternion.identity;
        ResetKeeperLimbs();
        idleT = 0f;                                        // sai do centro, sem teleporte
        idleSign = Random.value < 0.5f ? -1f : 1f;         // começa para um lado sorteado
        idleSpeedMul = Random.Range(0.85f, 1.15f);         // ritmo varia um pouco, para não decorar
        shotT = 0f;
        ballVel = Vector2.zero;
        ballGravity = 0f;
        ballShrink = false;
    }

    void StartGame()
    {
        CleanPlayerName();
        score = 0;
        isRecord = false;
        submitStatus = "";
        seriesShots.Clear();
        seriesWonNow = false;
        gameLostNow = false;
        bannerSub = "";
        matchMode = false;
        botKicking = false;
        SetKeeperKitOf(-1);
        SetPaused(false);
        ResetRound();
        Play(clipWhistle, 0.5f);
        SetState(State.Aiming);
    }

    void EndGame()
    {
        isRecord = score > best && score > 0;
        if (isRecord)
        {
            best = score;
            PlayerPrefs.SetInt(BestKey(level), best);
        }
        rankingLevel = level;                                // o ranking aberto depois mostra o nível jogado
        SetState(State.GameOver);
        ResetRound();
        Play(clipWhistle, 0.5f);
        if (score < MinScoreForRanking)                      // poucos gols: não vai para o ranking (poupa o servidor)
        {
            submitStatus = "Faça " + MinScoreForRanking + " gols ou mais para entrar no ranking.";
            return;
        }
        submitStatus = "Enviando pontuação...";
        if (DreamloLeaderboard.Instance == null)
        {
            submitStatus = "Placar indisponível (objeto Leaderboard ausente).";
            return;
        }
        DreamloLeaderboard.Instance.SubmitScore(playerName, score, ok =>
        {
            submitStatus = ok ? "Pontuação enviada!" : "Falha ao enviar. Verifique a internet.";
            topByBoard.Remove(LevelBoards[level]);
            LoadRanking();
        }, LevelBoards[level]);
    }

    void LoadRanking()
    {
        if (DreamloLeaderboard.Instance == null) return;
        rankingLoading = true;
        int req = ++rankingReq;
        DreamloLeaderboard.Instance.GetTop(10, list =>
        {
            if (req != rankingReq) return;                   // o jogador já trocou de aba
            ranking = list;
            rankingLoading = false;
        }, RankTabBoards[rankingLevel]);
    }

    // abas do ranking: 0 Fácil, 1 Médio, 2 Difícil, 3 Campanha
    void OpenRanking(int lv)
    {
        rankingLevel = Mathf.Clamp(lv, 0, RankTabBoards.Length - 1);
        ranking = new List<DreamloLeaderboard.Entry>();
        LoadRanking();
        if (state != State.Ranking) SetState(State.Ranking);
    }

    // ---------- Níveis e séries ----------
    static string BestKey(int lv) { return lv == LvDificil ? "bestScore" : "bestScore_" + LevelBoards[lv]; }   // o Difícil mantém o recorde antigo

    void SetLevel(int lv)
    {
        level = Mathf.Clamp(lv, LvFacil, LvDificil);
        PlayerPrefs.SetInt("level", level);
        best = PlayerPrefs.GetInt(BestKey(level), 0);
    }

    int SeriesLen() { return LevelSeries[level]; }
    int SeriesNeed() { return SeriesLen() / 2 + 1; }                 // gols para vencer a série: 3 de 5, 2 de 3, 1 de 1
    int SeriesMaxMiss() { return SeriesLen() - SeriesNeed() + 1; }    // erros que perdem a série: 3, 2, 1

    int SeriesCount(bool goals)
    {
        int n = 0;
        for (int i = 0; i < seriesShots.Count; i++) if (seriesShots[i] == goals) n++;
        return n;
    }

    // registra o chute na série e monta a frase que aparece embaixo do resultado
    void RegisterShot(bool goal)
    {
        seriesShots.Add(goal);
        seriesWonNow = goal && SeriesCount(true) >= SeriesNeed();
        gameLostNow = !goal && SeriesCount(false) >= SeriesMaxMiss();
        bannerSub = "";
        if (SeriesLen() == 1) return;                    // Difícil: nada a explicar
        if (goal)
        {
            int falta = SeriesNeed() - SeriesCount(true);
            bannerSub = seriesWonNow ? "Série vencida! Começa outra."
                      : (falta == 1 ? "Falta 1 gol para vencer a série" : "Faltam " + falta + " gols para vencer a série");
        }
        else if (!gameLostNow)
        {
            int resta = SeriesMaxMiss() - SeriesCount(false);   // erros que ainda encerram a partida
            bannerSub = resta == 1 ? "Cuidado: mais um erro e acabou!" : "Pode errar mais " + (resta - 1) + " vez nesta série";
        }
    }

    // =========================================================
    // Campanha (v3 fase 3)
    // =========================================================
    static int Goals(List<bool> kicks)
    {
        int n = 0;
        for (int i = 0; i < kicks.Count; i++) if (kicks[i]) n++;
        return n;
    }

    string CleanPlayerName()
    {
        playerName = (playerName ?? "").Replace("*", "").Replace("|", "").Trim();
        if (playerName.Length == 0) playerName = "Jogador" + Random.Range(100, 999);
        PlayerPrefs.SetString("playerName", playerName);
        return playerName;
    }

    void StartCampaign()
    {
        if (pickTeam < 0) return;
        CleanPlayerName();
        myTeam = pickTeam;
        PlayerPrefs.SetInt("team", myTeam);
        campaignOrder.Clear();
        campaignOrder.AddRange(Teams.CampaignOrder(myTeam));
        campaignStage = 0;
        campaignWins = 0;
        campaignChampion = false;
        campaignOver = false;
        campaignRecord = false;
        campaignQuit = false;
        submitStatus = "";
        kicksMine.Clear();
        kicksTheirs.Clear();
        matchOutcome = 0;
        oppTeam = campaignOrder[0];
        SetState(State.MatchIntro);
    }

    void StartMatch()
    {
        oppTeam = campaignOrder[campaignStage];
        matchMode = true;
        kicksMine.Clear();
        kicksTheirs.Clear();
        matchOutcome = 0;
        SetPaused(false);
        Play(clipWhistle, 0.5f);
        NextKick();
    }

    // você bate primeiro em cada rodada; depois o adversário bate e você defende
    void NextKick()
    {
        ResetRound();
        defDiveSet = false;
        bannerSub = "";
        if (kicksMine.Count == kicksTheirs.Count)
        {
            botKicking = false;
            SetKeeperKitOf(oppTeam);                     // quem defende é o goleiro deles
            SetState(State.Aiming);
        }
        else
        {
            botKicking = true;
            SetKeeperKitOf(myTeam);                      // agora o goleiro é o seu
            defKickAt = Time.time + Random.Range(1.1f, 1.7f);
            SetState(State.DefWait);
        }
    }

    // 1 = você venceu, -1 = perdeu, 0 = continua. 5 cobranças cada; empate, morte súbita.
    int MatchCheck()
    {
        int km = kicksMine.Count, kt = kicksTheirs.Count;
        int m = Goals(kicksMine), t = Goals(kicksTheirs);
        if (km <= 5 && kt <= 5)
        {
            if (m > t + (5 - kt)) return 1;              // nem acertando todas o adversário alcança
            if (t > m + (5 - km)) return -1;
            return 0;
        }
        if (km == kt && m != t) return m > t ? 1 : -1;   // morte súbita: decide quando a rodada fecha
        return 0;
    }

    string MatchSubtitle()
    {
        string placar = Teams.All[myTeam].tag + " " + Goals(kicksMine) + " x " + Goals(kicksTheirs) + " " + Teams.All[oppTeam].tag;
        if (matchOutcome == 0 && kicksMine.Count == 5 && kicksTheirs.Count == 5) return placar + " - morte súbita!";
        return placar;
    }

    void EndMatch()
    {
        ResetRound();
        Play(clipWhistle, 0.5f);
        matchMode = false;
        botKicking = false;
        if (matchOutcome > 0)
        {
            if (Teams.AreRivals(myTeam, oppTeam))
                PlayerPrefs.SetInt("classicos_vencidos", PlayerPrefs.GetInt("classicos_vencidos", 0) + 1);
            campaignWins++;
            if (campaignWins == TicketAtScore && DreamloLeaderboard.Instance != null)
                DreamloLeaderboard.Instance.BeginRun(CampaignBoard);
            campaignStage++;
            if (campaignStage >= campaignOrder.Count)
            {
                campaignChampion = true;
                AddCampaignTitle(Teams.All[myTeam].tag);
                EndCampaign();
            }
        }
        else EndCampaign();
        SetState(State.MatchEnd);
    }

    // fim da campanha (derrota, título ou desistência): guarda o recorde e manda as vitórias para o ranking
    void EndCampaign()
    {
        if (campaignOver) return;
        campaignOver = true;
        matchMode = false;
        botKicking = false;
        campaignRecord = campaignWins > bestCampaign && campaignWins > 0;
        if (campaignRecord)
        {
            bestCampaign = campaignWins;
            PlayerPrefs.SetInt("bestScore_" + CampaignBoard, bestCampaign);
        }
        if (campaignWins < MinScoreForRanking)
        {
            submitStatus = "Vença " + MinScoreForRanking + " jogos ou mais para entrar no ranking.";
            return;
        }
        if (DreamloLeaderboard.Instance == null)
        {
            submitStatus = "Placar indisponível (objeto Leaderboard ausente).";
            return;
        }
        submitStatus = "Enviando vitórias...";
        DreamloLeaderboard.Instance.SubmitScore(playerName, campaignWins, ok =>
        {
            submitStatus = ok ? "Vitórias enviadas ao ranking!" : "Falha ao enviar. Verifique a internet.";
            topByBoard.Remove(CampaignBoard);
        }, CampaignBoard);
    }

    // ---------- você defende ----------
    void KeeperReady()
    {
        float t = Time.time;
        keeperRoot.position = new Vector3(KeeperStart.x, KeeperStart.y + Mathf.Abs(Mathf.Sin(t * 4.4f)) * 0.05f, 0f);
        keeperRoot.rotation = Quaternion.identity;
        float w = Mathf.Sin(t * 4.4f) * 6f;
        SetArms(-70f + w, 70f - w);                      // braços abertos, pronto para pular
    }

    float DiveProgress()
    {
        if (!defDiveSet) return 0f;
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - defDiveAt) / DiveTime));
    }

    void ApplyKeeperPose(float kp)
    {
        Vector2 kpos = Vector2.Lerp(keeperFrom, poseRoot, kp);
        kpos.y += Mathf.Sin(Mathf.PI * kp) * 0.12f;
        keeperRoot.position = new Vector3(kpos.x, kpos.y, 0f);
        keeperRoot.rotation = Quaternion.Euler(0f, 0f, poseLean * kp);
        SetArms(Mathf.Lerp(-55f, poseArmL, kp), Mathf.Lerp(55f, poseArmR, kp));
        SetLegs(Mathf.Lerp(0f, poseLegL, kp), Mathf.Lerp(0f, poseLegR, kp));
        SetArmStretch(Mathf.Lerp(1f, poseArmLExt, kp), Mathf.Lerp(1f, poseArmRExt, kp));
        SetLegStretch(Mathf.Lerp(1f, poseLegLExt, kp), Mathf.Lerp(1f, poseLegRExt, kp));
    }

    // um clique (ou toque) escolhe para onde o goleiro pula; depois de escolhido, não muda
    void HandleDiveInput()
    {
        if (defDiveSet || paused) return;
        if (state == State.DefWait && Time.time - stateStart < 0.2f) return;
        Pointer ptr = Pointer.current;
        if (ptr == null || !ptr.press.wasPressedThisFrame) return;
        if (Time.unscaledTime - unpausedAt < 0.25f) return;
        Vector2 sp = ptr.position.ReadValue();
        if (OverSoundButton(sp)) return;
        Vector2 w = ScreenToWorld(sp);
        if (w.y < -1.5f) return;
        float top = GoalCenter.y + GoalH / 2f;
        defDive = new Vector2(Mathf.Clamp(w.x, -GoalW / 2f, GoalW / 2f), Mathf.Clamp(w.y, GoalLineY + 0.15f, top));
        defDiveSet = true;
        defDiveAt = Time.time;
        keeperFrom = keeperRoot.position;
        keeperTarget = defDive;
        PlanKeeper(defDive, true);
        Play(clipClick, 0.4f);
    }

    // o adversário bate: times mais fortes erram menos, chutam mais no canto e mais forte
    void BotKick()
    {
        int s = Teams.All[oppTeam].strength;
        float top = GoalCenter.y + GoalH / 2f;
        float postX = GoalW / 2f + PostW / 2f, barY = top + PostW / 2f;
        float sign = Random.value < 0.5f ? -1f : 1f;
        Vector2 target;
        if (Random.value < 0.27f - 0.04f * s)                       // erra: 23% (força 1) a 7% (força 5)
        {
            if (Random.value < 0.35f)
            {
                target = Random.value < 0.3f
                    ? new Vector2(Random.Range(-GoalW / 2f + 0.6f, GoalW / 2f - 0.6f), barY)
                    : new Vector2(sign * postX, Random.Range(GoalLineY + 0.5f, top - 0.3f));
                shotKind = ShotKind.Post;
            }
            else
            {
                target = Random.value < 0.5f
                    ? new Vector2(sign * Random.Range(GoalW / 2f + 0.5f, GoalW / 2f + 1.5f), Random.Range(GoalLineY + 0.3f, top + 0.3f))
                    : new Vector2(Random.Range(-GoalW / 2f + 0.5f, GoalW / 2f - 0.5f), top + Random.Range(0.45f, 1.1f));
                shotKind = ShotKind.Out;
            }
        }
        else
        {
            float ax = Random.value < 0.30f + 0.10f * s ? Random.Range(0.6f, 0.95f) : Random.Range(0f, 0.6f);
            target = new Vector2(sign * ax * (GoalW / 2f - 0.25f), Random.Range(GoalLineY + 0.3f, top - 0.3f));
            shotKind = ShotKind.Goal;
        }
        shotTarget = target;
        shotOnTarget = shotKind == ShotKind.Goal;
        shotSaved = false;
        bounceDone = false;
        botKicking = true;
        curFlight = 0.95f - 0.06f * s;                               // 0.89 s (força 1) a 0.65 s (força 5)
        shotT = 0f;
        if (!defDiveSet) keeperFrom = keeperRoot.position;
        ballGround = new Vector2(BallStart.x, BallStart.y - 0.3f);
        trailTimer = 0f;
        Play(clipKick, 0.9f);
        SetState(State.Shooting);
    }

    // a bola chegou: a mão do goleiro estava perto o bastante?
    bool PlayerKeeperSaves()
    {
        Vector2 still = new Vector2(KeeperStart.x, KeeperStart.y + 0.45f);   // o que o goleiro parado alcança
        if (!defDiveSet)
        {
            poseRoot = keeperRoot.position;
            return Vector2.Distance(still, shotTarget) <= 0.85f;
        }
        Vector2 hand = Vector2.Lerp(still, defDive, DiveProgress());
        return Vector2.Distance(hand, shotTarget) <= SaveRadius;
    }

    // na campanha o goleiro adversário tem a esperteza do time dele (força 1 a 5), sem crescer a cada gol
    float GuessChance()
    {
        if (matchMode && oppTeam >= 0) return 0.18f + 0.07f * Teams.All[oppTeam].strength;
        return Mathf.Min(baseGuessChance + guessPerGoal * score, maxGuessChance);
    }
    float Reach()
    {
        if (matchMode) return baseReach;
        return Mathf.Min(baseReach + reachPerGoal * score, maxReach);
    }

    static int ZoneOf(float x)
    {
        if (x < -GoalW / 6f) return 0;
        if (x > GoalW / 6f) return 2;
        return 1;
    }

    static float ZoneCenter(int z) { return (z - 1) * (GoalW / 3f); }

    // Onde o toque caiu: dentro do gol, na grama entre as traves (a bola quica e entra),
    // em cima da trave/travessão ou fora.
    ShotKind ClassifyShot(Vector2 t)
    {
        float ax = Mathf.Abs(t.x);
        float postX = GoalW / 2f + PostW / 2f;                       // centro de cada trave
        float barY = GoalCenter.y + GoalH / 2f + PostW / 2f;         // centro do travessão
        float hit = PostW / 2f + PostHitMargin;                      // meia espessura + folga
        bool onPost = Mathf.Abs(ax - postX) <= hit && t.y >= GoalLineY && t.y <= barY + hit;
        bool onBar = ax <= postX + hit && Mathf.Abs(t.y - barY) <= hit;
        if (onPost || onBar) return ShotKind.Post;

        bool insideX = ax <= GoalW / 2f;
        if (insideX && t.y >= GoalLineY && t.y <= GoalCenter.y + GoalH / 2f) return ShotKind.Goal;
        if (insideX && t.y < GoalLineY) return ShotKind.Bounce;
        return ShotKind.Out;
    }

    static Vector2 Rot(Vector2 v, float deg)
    {
        float r = deg * Mathf.Deg2Rad;
        float c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    static Vector2 ClampKeeper(Vector2 p)
    {
        return new Vector2(Mathf.Clamp(p.x, -KeeperMaxX, KeeperMaxX), Mathf.Clamp(p.y, KeeperStart.y, KeeperMaxY));
    }

    static float LeanFor(Vector2 root, Vector2 contact)
    {
        return Mathf.Clamp(-(contact.x - root.x) * 6f, -14f, 14f);
    }

    // Define a pose final do goleiro. O goleiro fica sempre na linha do gol: só desliza de lado e salta um pouco.
    // 'contact' é onde a mão (bola alta/média) ou o pé (bola baixa) precisa chegar: a própria bola numa defesa,
    // ou o ponto para onde ele tenta ir quando não alcança. A chance de defender não muda: é decidida em Shoot().
    void PlanKeeper(Vector2 contact, bool reaches)
    {
        bool foot = contact.y < LowPoseMaxY;
        float lim = (foot ? LegLenMax : ArmLenMax) - 0.1f;

        Vector2 root = ClampKeeper(keeperTarget);
        bool right = contact.x >= root.x;
        Vector2 off = foot ? new Vector2(right ? 0.19f : -0.19f, -0.50f)      // quadril
                           : new Vector2(right ? 0.47f : -0.47f, 0.50f);      // ombro
        float leanK = foot ? -0.5f : 1f;

        if (reaches)
        {
            // numa defesa o corpo chega só até onde a mão/pé encosta na bola
            for (int i = 0; i < 4; i++)
            {
                Vector2 dr = contact - (root + Rot(off, LeanFor(root, contact) * leanK));
                float dl = dr.magnitude;
                if (dl <= lim) break;
                root = ClampKeeper(root + dr * (1f - lim / dl));
            }
        }

        float lean = LeanFor(root, contact) * leanK;
        Vector2 d = contact - (root + Rot(off, lean));
        float dist = d.magnitude;
        float local = Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg - lean;     // ângulo do membro dentro do corpo (0 = pendurado)

        poseRoot = root;
        poseLean = lean;
        poseArmL = -55f; poseArmR = 55f; poseLegL = 0f; poseLegR = 0f;
        poseArmLExt = 1f; poseArmRExt = 1f; poseLegLExt = 1f; poseLegRExt = 1f;

        if (foot)
        {
            local = Mathf.Clamp(Mathf.DeltaAngle(0f, local), -105f, 105f);   // a perna nunca sobe muito acima do quadril
            float f = Mathf.Clamp((dist - 0.08f) / 0.30f, 1f, (LegLenMax - 0.08f) / 0.30f);
            if (right) { poseLegR = local; poseLegRExt = f; }
            else { poseLegL = local; poseLegLExt = f; }
            poseArmL = -68f; poseArmR = 68f;                               // braços abertos para equilibrar
        }
        else
        {
            if (dist < 0.6f)
            {
                // o ponto está colado no corpo: salta com os dois braços abertos
                poseArmL = -100f; poseArmR = 100f;
            }
            else
            {
                float rest = right ? 55f : -55f;
                local = rest + Mathf.DeltaAngle(rest, local);              // gira pelo caminho mais curto a partir da posição parada
                float f = Mathf.Clamp((dist - 0.16f) / 0.62f, 1f, (ArmLenMax - 0.16f) / 0.62f);
                if (right) { poseArmR = local; poseArmRExt = f; }
                else { poseArmL = local; poseArmLExt = f; }
            }
        }
    }

    void Shoot(Vector2 target)
    {
        shotKind = ClassifyShot(target);
        shotOnTarget = shotKind == ShotKind.Goal || shotKind == ShotKind.Bounce;
        bounceDone = false;
        bounceSpot = target;

        // Ponto em que a bola chega ao gol. Na grama ela quica no ponto tocado e entra rasteira no mesmo x:
        // para o goleiro é igual a um chute baixo naquele lugar (mesma chance de defender).
        Vector2 entry = target;
        if (shotKind == ShotKind.Bounce) entry = new Vector2(target.x, GoalLineY + BounceEntryHeight);
        shotTarget = entry;

        // decisão do goleiro: mesma curva de dificuldade, mas o lado onde ele está no momento do chute pesa.
        // side: -1 goleiro todo à esquerda, +1 todo à direita. align > 0 = bola do mesmo lado do goleiro.
        float side = Mathf.Clamp((keeperRoot.position.x - KeeperStart.x) / Mathf.Max(0.01f, keeperSwayAmp), -1f, 1f);
        float align = Mathf.Clamp(entry.x / 2f, -1f, 1f) * side;
        float guess = Mathf.Clamp(GuessChance() * (1f + sideBias * align), 0f, 0.95f);
        if (Random.value < guess)
        {
            keeperTarget = entry + new Vector2(Random.Range(-0.9f, 0.9f), Random.Range(-0.5f, 0.5f));
        }
        else
        {
            int z = ZoneOf(entry.x);
            int other = (z + Random.Range(1, 3)) % 3;   // qualquer zona diferente
            keeperTarget = new Vector2(ZoneCenter(other) + Random.Range(-1f, 1f),
                                       GoalCenter.y + Random.Range(-0.8f, 0.8f));
        }
        keeperTarget.x = Mathf.Clamp(keeperTarget.x, -GoalW / 2f + 0.5f, GoalW / 2f - 0.5f);
        keeperTarget.y = Mathf.Clamp(keeperTarget.y, GoalCenter.y - GoalH / 2f + 0.6f, GoalCenter.y + GoalH / 2f - 0.3f);

        shotSaved = shotOnTarget && Vector2.Distance(entry, keeperTarget) < Reach();
        PlanKeeper(shotSaved ? entry : keeperTarget, shotSaved);

        botKicking = false;
        curFlight = flightTime;
        shotT = 0f;
        keeperFrom = keeperRoot.position;
        ballGround = new Vector2(BallStart.x, BallStart.y - 0.3f);
        trailTimer = 0f;

        // chute: som + poeira
        Play(clipKick, 0.9f);
        for (int i = 0; i < 7; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Spawn(BallStart + new Vector2(0f, -0.3f), new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.5f) * Random.Range(0.6f, 1.6f),
                  new Color(0.85f, 0.95f, 0.8f, 0.55f), Random.Range(0.12f, 0.22f), 0.45f, 0f, 2f, 1.5f, true, 1f);
        }
        SetState(State.Shooting);
    }

    // a bola toca a grama: poeira, marca no gramado e um "tum"
    void BounceFx()
    {
        Play(clipKick, 0.35f);
        SpawnRing(bounceSpot, new Color(1f, 1f, 1f, 0.55f), 1.1f, 0.28f);
        for (int i = 0; i < 8; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Spawn(bounceSpot + new Vector2(0f, -0.1f), new Vector2(Mathf.Cos(a) * 1.4f, Mathf.Abs(Mathf.Sin(a)) * 1.2f) * Random.Range(0.6f, 1.4f),
                  new Color(0.85f, 0.95f, 0.8f, 0.6f), Random.Range(0.12f, 0.24f), 0.45f, 0f, 2f, 1.5f, true, 1f);
        }
    }

    void BeginResult()
    {
        ballGravity = 0f;
        ballShrink = false;

        if (shotKind == ShotKind.Post)
        {
            resultText = "NA TRAVE!";
            resultKind = 3;
            Play(clipSave, 0.6f);
            shake = 0.10f;
            SpawnRing(shotTarget, new Color(1f, 0.95f, 0.7f, 0.95f), 1.8f, 0.35f);
            for (int i = 0; i < 8; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                Spawn(shotTarget, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(1.5f, 4f),
                      new Color(1f, 1f, 0.8f, 0.9f), 0.09f, 0.3f, 0f, 3f, -0.5f, true, 1f);
            }
            float barY = GoalCenter.y + GoalH / 2f + PostW / 2f;
            float hit = PostW / 2f + PostHitMargin;
            if (Mathf.Abs(shotTarget.y - barY) <= hit)
            {
                // travessão: a bola sobe e se afasta
                ballVel = new Vector2(Random.Range(-2.5f, 2.5f), Random.Range(3.5f, 5f));
                ballShrink = true;
            }
            else
            {
                // poste: a bola volta para o lado de fora e cai
                float side = shotTarget.x >= 0f ? 1f : -1f;
                ballVel = new Vector2(side * Random.Range(2.5f, 4f), Random.Range(0.5f, 2.5f));
                ballGravity = 9f;
            }
        }
        else if (!shotOnTarget)
        {
            resultText = "PRA FORA!";
            resultKind = 2;
            Play(clipMiss, 0.55f);
            ballVel = (shotTarget - BallStart).normalized * 5f;
            ballShrink = true;
        }
        else if (shotSaved)
        {
            resultText = "DEFENDEU!";
            resultKind = 1;
            Play(clipSave, 0.95f);
            shake = 0.09f;
            SpawnRing(shotTarget, new Color(0.7f, 0.9f, 1f, 0.9f), 2.0f, 0.4f);
            for (int i = 0; i < 10; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                Spawn(shotTarget, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(2f, 5f),
                      new Color(1f, 1f, 0.8f, 0.9f), 0.10f, 0.35f, 0f, 3f, -0.5f, true, 1f);
            }
            float side = (shotTarget.x >= poseRoot.x) ? 1f : -1f;
            ballVel = new Vector2(side * Random.Range(2.5f, 4.5f), Random.Range(2f, 4f));
            ballGravity = 12f;
        }
        else if (botKicking)
        {
            // gol do adversário: a rede balança, mas sem festa
            resultText = "GOL DELES";
            resultKind = 0;
            Play(clipGoal, 0.35f);
            shake = 0.08f;
            netPulse = 1f;
            ballVel = Vector2.zero;
            SpawnRing(shotTarget, new Color(1f, 0.5f, 0.4f, 0.8f), 2.2f, 0.45f);
        }
        else
        {
            if (!matchMode)
            {
                score++;
                if (score == TicketAtScore && DreamloLeaderboard.Instance != null)
                    DreamloLeaderboard.Instance.BeginRun(LevelBoards[level]);   // só quem chega ao 2º gol pede o bilhete ao servidor
            }
            resultText = "GOOOL!";
            resultKind = 0;
            Play(clipGoal, 0.7f);
            shake = 0.14f;
            netPulse = 1f;
            crowdPulse = 1f;
            goalFlash = 1.6f;
            ballVel = Vector2.zero;
            SpawnRing(shotTarget, new Color(1f, 0.88f, 0.25f, 0.95f), 3.2f, 0.6f);
            Confetti(shotTarget, 36, 5f);
            if (!matchMode) ConfettiRain(50);
        }
        if (matchMode)
        {
            // a torcida é toda do adversário: festa no gol deles e no seu erro, silêncio no seu gol
            crowdPulse = (botKicking ? resultKind == 0 : resultKind != 0) ? 1f : 0f;
            if (botKicking) kicksTheirs.Add(resultKind == 0);
            else kicksMine.Add(resultKind == 0);
            matchOutcome = MatchCheck();
            bannerSub = MatchSubtitle();
        }
        else RegisterShot(resultKind == 0);
        SetState(State.Result);
    }

    // ---------- Efeitos ----------
    void Spawn(Vector2 pos, Vector2 vel, Color color, float size, float life, float gravity, float drag, float growth, bool round, float tall)
    {
        Fx f = null;
        for (int i = 0; i < fxPool.Count; i++)
        {
            if (!fxPool[i].active) { f = fxPool[i]; break; }
        }
        if (f == null)
        {
            if (fxPool.Count >= 200) return;
            f = new Fx();
            var go = new GameObject("Fx");
            go.transform.SetParent(fxRoot, false);
            f.t = go.transform;
            f.sr = go.AddComponent<SpriteRenderer>();
            f.sr.sortingOrder = 40;
            fxPool.Add(f);
        }
        f.active = true;
        f.age = 0f;
        f.life = life;
        f.vel = vel;
        f.rotVel = Random.Range(-420f, 420f);
        f.gravity = gravity;
        f.drag = drag;
        f.growth = growth;
        f.sx = size;
        f.sy = size * tall;
        f.color = color;
        f.sr.sprite = round ? circleSprite : squareSprite;
        f.sr.color = color;
        f.sr.enabled = true;
        f.t.position = new Vector3(pos.x, pos.y, 0f);
        f.t.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        f.t.localScale = new Vector3(f.sx, f.sy, 1f);
    }

    void SpawnRing(Vector2 pos, Color color, float maxSize, float life)
    {
        RingFx r = null;
        for (int i = 0; i < ringPool.Count; i++)
        {
            if (!ringPool[i].active) { r = ringPool[i]; break; }
        }
        if (r == null)
        {
            if (ringPool.Count >= 10) return;
            r = new RingFx();
            var go = new GameObject("Anel");
            go.transform.SetParent(fxRoot, false);
            r.t = go.transform;
            r.sr = go.AddComponent<SpriteRenderer>();
            r.sr.sprite = ringSprite;
            r.sr.sortingOrder = 41;
            ringPool.Add(r);
        }
        r.active = true;
        r.age = 0f;
        r.life = life;
        r.maxSize = maxSize;
        r.color = color;
        r.sr.enabled = true;
        r.sr.color = color;
        r.t.position = new Vector3(pos.x, pos.y, 0f);
        r.t.localScale = new Vector3(0.2f * maxSize, 0.2f * maxSize, 1f);
    }

    void Confetti(Vector2 pos, int n, float speed)
    {
        for (int i = 0; i < n; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            float sp = Random.Range(0.4f, 1f) * speed;
            Vector2 v = new Vector2(Mathf.Cos(a) * sp, Mathf.Sin(a) * sp + speed * 0.4f);
            Spawn(pos, v, ConfettiColors[Random.Range(0, ConfettiColors.Length)],
                  0.13f, Random.Range(0.9f, 1.5f), 9f, 1.2f, 0f, false, 1.6f);
        }
    }

    void ConfettiRain(int n)
    {
        if (cam == null) return;
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float halfW = cam.orthographicSize * aspect;
        float top = cam.transform.position.y + cam.orthographicSize;
        for (int i = 0; i < n; i++)
        {
            Vector2 pos = new Vector2(Random.Range(-halfW, halfW), top + Random.Range(0f, 2.5f));
            Vector2 v = new Vector2(Random.Range(-1f, 1f), Random.Range(-3.5f, -1.5f));
            Spawn(pos, v, ConfettiColors[Random.Range(0, ConfettiColors.Length)],
                  0.14f, Random.Range(2.0f, 3.0f), 0.8f, 0.2f, 0f, false, 1.6f);
        }
    }

    void UpdateFx(float dt)
    {
        for (int i = 0; i < fxPool.Count; i++)
        {
            Fx f = fxPool[i];
            if (!f.active) continue;
            f.age += dt;
            if (f.age >= f.life)
            {
                f.active = false;
                f.sr.enabled = false;
                continue;
            }
            f.vel.y -= f.gravity * dt;
            f.vel *= Mathf.Max(0f, 1f - f.drag * dt);
            Vector3 p = f.t.position;
            p.x += f.vel.x * dt;
            p.y += f.vel.y * dt;
            f.t.position = p;
            f.t.Rotate(0f, 0f, f.rotVel * dt);
            float k = f.age / f.life;
            float sc = Mathf.Max(0.05f, 1f + f.growth * k);
            f.t.localScale = new Vector3(f.sx * sc, f.sy * sc, 1f);
            Color c = f.color;
            c.a = f.color.a * (k < 0.6f ? 1f : (1f - k) / 0.4f);
            f.sr.color = c;
        }

        for (int i = 0; i < ringPool.Count; i++)
        {
            RingFx r = ringPool[i];
            if (!r.active) continue;
            r.age += dt;
            if (r.age >= r.life)
            {
                r.active = false;
                r.sr.enabled = false;
                continue;
            }
            float k = r.age / r.life;
            float ease = 1f - (1f - k) * (1f - k);
            float size = Mathf.Lerp(0.2f * r.maxSize, r.maxSize, ease);
            r.t.localScale = new Vector3(size, size, 1f);
            Color c = r.color;
            c.a = r.color.a * (1f - k);
            r.sr.color = c;
        }
    }

    // ---------- Atualização por quadro ----------
    void Update()
    {
        HandleKeys();
        if (paused) return;                                  // pausado: nada se mexe (Time.timeScale também fica em 0)
        float dt = Time.deltaTime;
        shake = Mathf.MoveTowards(shake, 0f, dt * 0.5f);
        netPulse = Mathf.MoveTowards(netPulse, 0f, dt * 1.6f);
        crowdPulse = Mathf.MoveTowards(crowdPulse, 0f, dt * 0.8f);
        FitCamera();

        int wantFans = (matchMode || state == State.MatchIntro || state == State.MatchEnd) ? oppTeam : -1;
        if (wantFans != fanTeam) SetStadiumTeam(wantFans);

        switch (state)
        {
            case State.Aiming:
            {
                AnimateKeeperIdle();
                float pulse = 1f + 0.04f * Mathf.Sin(Time.time * 5f);
                ball.transform.localScale = new Vector3(BallSize * pulse, BallSize * pulse, 1f);
                HandleAimInput();
                UpdateReticle();
                break;
            }

            case State.DefWait:
            {
                // o adversário vai bater: você pode escolher o canto antes do chute (ou esperar e reagir)
                HideReticle();
                HandleDiveInput();
                if (defDiveSet) ApplyKeeperPose(DiveProgress());
                else KeeperReady();
                ball.transform.localScale = new Vector3(BallSize, BallSize, 1f);
                if (Time.time >= defKickAt) BotKick();
                break;
            }

            case State.Shooting:
            {
                HideReticle();
                if (botKicking) HandleDiveInput();               // dá para pular enquanto a bola vem
                shotT += dt / Mathf.Max(0.05f, curFlight);
                float t = Mathf.Clamp01(shotT);
                float ease = 1f - (1f - t) * (1f - t);
                Vector2 bp;
                if (shotKind == ShotKind.Bounce)
                {
                    // 1) voa até o ponto tocado na grama, 2) quica e entra rasteira no gol
                    float tb = Mathf.Clamp((bounceSpot.y - BallStart.y) / (shotTarget.y - BallStart.y), 0.35f, 0.9f);
                    if (ease < tb)
                    {
                        float a = ease / tb;
                        bp = Vector2.Lerp(BallStart, bounceSpot, a);
                        bp.y += Mathf.Sin(Mathf.PI * a) * 0.35f;
                        ballGround = new Vector2(bp.x, Mathf.Lerp(BallStart.y - 0.3f, bounceSpot.y, a));
                    }
                    else
                    {
                        if (!bounceDone) { bounceDone = true; BounceFx(); }
                        float s = Mathf.Clamp01((ease - tb) / (1f - tb));
                        float gy = Mathf.Lerp(bounceSpot.y, GoalLineY, s);
                        float h = BounceEntryHeight * s + 0.6f * Mathf.Sin(Mathf.PI * s) * (1f - 0.35f * s);
                        bp = new Vector2(bounceSpot.x, gy + h);
                        ballGround = new Vector2(bounceSpot.x, gy);
                    }
                }
                else
                {
                    bp = Vector2.Lerp(BallStart, shotTarget, ease);
                    bp.y += Mathf.Sin(Mathf.PI * t) * 0.35f;       // pequeno arco só visual
                    ballGround = new Vector2(bp.x, Mathf.Lerp(BallStart.y - 0.3f, GoalLineY, ease));
                }
                ball.transform.position = bp;
                float sc = Mathf.Lerp(BallSize, BallSize * 0.6f, t);
                ball.transform.localScale = new Vector3(sc, sc, 1f);
                ball.transform.Rotate(0f, 0f, 700f * dt);

                // rastro da bola
                trailTimer -= dt;
                if (trailTimer <= 0f)
                {
                    trailTimer = 0.035f;
                    Spawn(bp, Vector2.zero, new Color(1f, 1f, 1f, 0.35f), sc * 0.85f, 0.25f, 0f, 0f, -0.6f, true, 1f);
                }

                // goleiro defende sem sair do gol: desliza na linha, salta um pouco e estica a mão (bola alta/média) ou o pé (bola baixa)
                if (botKicking)
                {
                    if (defDiveSet) ApplyKeeperPose(DiveProgress());   // você controla o goleiro
                    else KeeperReady();
                }
                else ApplyKeeperPose(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(shotT * 1.15f)));

                if (shotT >= 1f)
                {
                    if (botKicking) shotSaved = shotOnTarget && PlayerKeeperSaves();
                    BeginResult();
                }
                break;
            }

            case State.Result:
            {
                HideReticle();
                float rt = Time.time - stateStart;
                if (resultKind == 0)
                {
                    // a bola cai na rede
                    Vector3 p = ball.transform.position;
                    p.y = Mathf.Max(p.y - 1.8f * dt, GoalLineY + 0.4f);
                    ball.transform.position = p;
                }
                else
                {
                    // a bola é rebatida (defesa, trave) ou segue para fora
                    ballVel.y -= ballGravity * dt;
                    Vector3 p = ball.transform.position;
                    p.x += ballVel.x * dt;
                    p.y += ballVel.y * dt;
                    ball.transform.position = p;
                    ball.transform.Rotate(0f, 0f, 500f * dt);
                    if (ballShrink)
                    {
                        float s2 = Mathf.Max(0.2f, ball.transform.localScale.x - 0.25f * dt);
                        ball.transform.localScale = new Vector3(s2, s2, 1f);
                    }
                }

                // erro que não encerra (Fácil/Médio) fica um pouco mais na tela, para dar tempo de ler o aviso
                float hold = resultKind == 0 ? 1.15f : (gameLostNow ? 1.0f : 1.4f);
                if (matchMode) hold = matchOutcome != 0 ? 1.6f : 1.35f;
                if (rt > hold)
                {
                    if (matchMode)
                    {
                        if (matchOutcome != 0) EndMatch();
                        else NextKick();
                    }
                    else if (gameLostNow) EndGame();
                    else
                    {
                        if (seriesWonNow) seriesShots.Clear();   // série vencida: começa outra
                        seriesWonNow = false;
                        ResetRound();
                        SetState(State.Aiming);
                    }
                }
                break;
            }

            default:
                HideReticle();
                AnimateKeeperIdle();
                break;
        }

        UpdateScene(dt);
        UpdateFx(dt);
    }

    void AnimateKeeperIdle()
    {
        float t = Time.time;
        idleT += Time.deltaTime;
        float sway = idleSign * Mathf.Sin(idleT * keeperSwaySpeed * idleSpeedMul) * keeperSwayAmp;
        float hop = Mathf.Abs(Mathf.Sin(t * 4.4f)) * 0.05f;
        keeperRoot.position = new Vector3(KeeperStart.x + sway, KeeperStart.y + hop, 0f);
        keeperRoot.rotation = Quaternion.Euler(0f, 0f, -sway * 2f);
        float w = Mathf.Sin(t * 4.4f) * 6f;
        SetArms(-55f + w, 55f - w);
    }

    // celular/toque: arrastar para mirar e soltar para chutar. PC: clique no gol.
    static bool TouchLike()
    {
        return Application.isMobilePlatform || Pointer.current is Touchscreen;
    }

    // a mira fica um pouco acima do dedo para não ficar escondida embaixo dele
    static float TouchAimOffsetPx()
    {
        return Mathf.Max(70f, Screen.height * 0.085f);
    }

    bool OverSoundButton(Vector2 screenPos)
    {
        Vector2 gp = new Vector2(screenPos.x / guiScale, (Screen.height - screenPos.y) / guiScale);
        return soundRect.Contains(gp) || pauseRect.Contains(gp);
    }

    void HandleAimInput()
    {
        Pointer ptr = Pointer.current;
        if (ptr == null) return;
        // o mesmo clique que aperta CONTINUAR não pode virar chute
        if (Time.unscaledTime - unpausedAt < 0.25f) return;
        bool ready = Time.time - stateStart > 0.15f;
        Vector2 sp = ptr.position.ReadValue();

        if (!TouchLike())
        {
            if (ready && ptr.press.wasPressedThisFrame)
            {
                Vector2 world = ScreenToWorld(sp);
                if (!OverSoundButton(sp) && world.y > -1.5f) Shoot(world);   // ignora cliques embaixo e no botão de som
            }
            return;
        }

        if (ready && ptr.press.wasPressedThisFrame && !OverSoundButton(sp)) aimTouching = true;
        if (!aimTouching) return;

        touchAimWorld = ScreenToWorld(sp + new Vector2(0f, TouchAimOffsetPx()));
        touchAimValid = touchAimWorld.y > -1.5f;           // soltar com o dedo lá embaixo cancela o chute
        if (ptr.press.wasReleasedThisFrame)
        {
            aimTouching = false;
            if (touchAimValid) Shoot(touchAimWorld);
        }
        else if (!ptr.press.isPressed)
        {
            aimTouching = false;
        }
    }

    void UpdateReticle()
    {
        bool show = false;
        if (aimTouching && touchAimValid)
        {
            float s = 0.85f + 0.06f * Mathf.Sin(Time.time * 6f);
            reticle.transform.position = new Vector3(touchAimWorld.x, touchAimWorld.y, 0f);
            reticle.transform.localScale = new Vector3(s, s, 1f);
            reticleDot.transform.position = new Vector3(touchAimWorld.x, touchAimWorld.y, 0f);
            show = true;
        }
        else if (!TouchLike() && Mouse.current != null)
        {
            Vector2 mp = Mouse.current.position.ReadValue();
            if (mp.x >= 0f && mp.y >= 0f && mp.x <= Screen.width && mp.y <= Screen.height)
            {
                Vector2 w = ScreenToWorld(mp);
                if (w.y > -1.5f)
                {
                    float s = 0.6f + 0.05f * Mathf.Sin(Time.time * 6f);
                    reticle.transform.position = new Vector3(w.x, w.y, 0f);
                    reticle.transform.localScale = new Vector3(s, s, 1f);
                    reticleDot.transform.position = new Vector3(w.x, w.y, 0f);
                    show = true;
                }
            }
        }
        reticle.enabled = show;
        reticleDot.enabled = show;
    }

    void HideReticle()
    {
        if (reticle.enabled) reticle.enabled = false;
        if (reticleDot.enabled) reticleDot.enabled = false;
    }

    // sombras, rede, torcida e flashes
    void UpdateScene(float dt)
    {
        // sombra da bola
        if (state == State.Result)
        {
            ballShadow.enabled = false;
        }
        else
        {
            ballShadow.enabled = true;
            Vector2 bpos = ball.transform.position;
            Vector2 ground = new Vector2(BallStart.x + 0.05f, BallStart.y - 0.3f);
            float scale = 1f;
            float alpha = 0.35f;
            if (state == State.Shooting)
            {
                float t = Mathf.Clamp01(shotT);
                ground = new Vector2(ballGround.x + 0.05f, ballGround.y);
                float height = Mathf.Max(0f, bpos.y - ground.y);
                scale = Mathf.Lerp(1f, 0.55f, t);
                alpha = 0.35f / (1f + height * 0.2f);
            }
            ballShadow.transform.position = new Vector3(ground.x, ground.y, 0f);
            ballShadow.transform.localScale = new Vector3(0.6f * scale, 0.2f * scale, 1f);
            ballShadow.color = new Color(0f, 0f, 0f, alpha);
        }

        // sombra do goleiro
        float up = Mathf.Max(0f, keeperRoot.position.y - KeeperStart.y);
        keeperShadow.transform.position = new Vector3(keeperRoot.position.x, GoalLineY - 0.02f, 0f);
        float ks = Mathf.Max(0.4f, 1f - up * 0.15f);
        keeperShadow.transform.localScale = new Vector3(1.0f * ks, 0.28f * ks, 1f);
        keeperShadow.color = new Color(0f, 0f, 0f, 0.35f / (1f + up * 0.3f));

        // rede balança no gol
        float wob = netPulse * Mathf.Sin(Time.time * 32f);
        netT.localScale = new Vector3(netBaseScale.x * (1f + 0.035f * wob), netBaseScale.y * (1f + 0.05f * wob), 1f);
        Vector2 pull = (shotTarget - GoalCenter) * 0.05f * netPulse * Mathf.Cos(Time.time * 26f);
        netT.position = new Vector3(GoalCenter.x + pull.x, GoalCenter.y + pull.y, 0f);

        // torcida pula
        float jump = (fanBehaviors & Teams.Avalanche) != 0 ? 0.45f : 0.18f;
        float party = (fanBehaviors & Teams.Festa) != 0 ? 0.05f : 0f;
        crowdRoot.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.time * 13f)) * jump * crowdPulse
                                                 + Mathf.Abs(Mathf.Sin(Time.time * 7f)) * party, 0f);
        UpdateFans(dt);

        // flashes de câmera na arquibancada
        if (goalFlash > 0f && cam != null)
        {
            goalFlash -= dt;
            flashTimer -= dt;
            if (flashTimer <= 0f)
            {
                flashTimer = 0.07f;
                float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
                float halfW = cam.orthographicSize * aspect;
                float top = cam.transform.position.y + cam.orthographicSize;
                Vector2 pos = new Vector2(Random.Range(-halfW, halfW), Random.Range(BoardBase + BoardH + 0.3f, Mathf.Max(BoardBase + BoardH + 0.8f, top - 0.2f)));
                Spawn(pos, Vector2.zero, new Color(1f, 1f, 0.9f, 0.95f), 0.14f, 0.14f, 0f, 0f, 2.5f, true, 1f);
            }
        }
    }

    // O gol (largura 8) sempre cabe na tela, inclusive em celular na vertical
    void FitCamera()
    {
        if (cam == null) return;
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        cam.orthographicSize = Mathf.Max(5.6f, 5.8f / aspect);
        Vector2 off = shake > 0f ? Random.insideUnitCircle * shake : Vector2.zero;
        cam.transform.position = new Vector3(off.x, CamY + off.y, -10f);

        if (vignetteT != null && vignetteSprite != null)
        {
            float hh = cam.orthographicSize * 2f * 1.02f;
            float ww = hh * aspect;
            Vector3 b = vignetteSprite.bounds.size;
            vignetteT.localScale = new Vector3(ww / b.x, hh / b.y, 1f);
        }
    }

    Vector2 ScreenToWorld(Vector2 screenPos)
    {
        Vector3 w = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -cam.transform.position.z));
        return new Vector2(w.x, w.y);
    }

    // ---------- Interface ----------
    void EnsureStyles()
    {
        if (stylesReady) return;
        stylesReady = true;

        textStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };
        textStyle.normal.textColor = Color.white;

        var card = ProceduralArt.RoundedRect(64, 64, 26f, new Color(0.08f, 0.12f, 0.26f, 0.90f), new Color(0.03f, 0.05f, 0.14f, 0.92f));
        cardStyle = new GUIStyle(GUI.skin.box) { border = new RectOffset(26, 26, 26, 26) };
        cardStyle.normal.background = card;

        var pill = ProceduralArt.RoundedRect(64, 64, 28f, new Color(0.05f, 0.08f, 0.18f, 0.80f), new Color(0.02f, 0.04f, 0.10f, 0.80f));
        pillStyle = new GUIStyle(GUI.skin.box) { border = new RectOffset(28, 28, 28, 28) };
        pillStyle.normal.background = pill;

        var row = ProceduralArt.RoundedRect(32, 32, 10f, new Color(1f, 1f, 1f, 0.07f), new Color(1f, 1f, 1f, 0.07f));
        rowStyle = new GUIStyle(GUI.skin.box) { border = new RectOffset(10, 10, 10, 10) };
        rowStyle.normal.background = row;

        var rowMe = ProceduralArt.RoundedRect(32, 32, 10f, new Color(1f, 0.85f, 0.2f, 0.28f), new Color(1f, 0.85f, 0.2f, 0.22f));
        rowMeStyle = new GUIStyle(GUI.skin.box) { border = new RectOffset(10, 10, 10, 10) };
        rowMeStyle.normal.background = rowMe;

        var fld = ProceduralArt.RoundedRect(64, 64, 18f, new Color(1f, 1f, 1f, 1f), new Color(0.86f, 0.89f, 0.95f, 1f));
        fieldStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            border = new RectOffset(18, 18, 18, 18), padding = new RectOffset(12, 12, 6, 6)
        };
        SetAllBackgrounds(fieldStyle, fld);
        SetAllTextColors(fieldStyle, new Color(0.08f, 0.10f, 0.22f));

        btnGreen = MakeButton(new Color(0.34f, 0.84f, 0.38f), new Color(0.13f, 0.58f, 0.24f), 34);
        btnBlue = MakeButton(new Color(0.36f, 0.62f, 1f), new Color(0.15f, 0.34f, 0.75f), 32);
        btnGray = MakeButton(new Color(0.62f, 0.66f, 0.74f), new Color(0.33f, 0.37f, 0.46f), 30);
        btnSound = MakeButton(new Color(0.62f, 0.66f, 0.74f), new Color(0.33f, 0.37f, 0.46f), 20);
        btnOrange = MakeButton(new Color(1f, 0.74f, 0.26f), new Color(0.86f, 0.46f, 0.08f), 30);
        btnLvlOff = MakeButton(new Color(0.42f, 0.46f, 0.56f), new Color(0.22f, 0.25f, 0.33f), 24);
        btnLvlOn = new[]
        {
            MakeButton(new Color(0.34f, 0.84f, 0.38f), new Color(0.13f, 0.58f, 0.24f), 24),   // Fácil
            MakeButton(new Color(1f, 0.74f, 0.26f), new Color(0.86f, 0.46f, 0.08f), 24),      // Médio
            MakeButton(new Color(1f, 0.44f, 0.36f), new Color(0.74f, 0.16f, 0.13f), 24),      // Difícil
            MakeButton(new Color(0.70f, 0.52f, 1f), new Color(0.42f, 0.24f, 0.80f), 24)       // Campanha
        };
        btnPurple = MakeButton(new Color(0.70f, 0.52f, 1f), new Color(0.42f, 0.24f, 0.80f), 30);

        var glow = ProceduralArt.RoundedRect(64, 64, 24f, Color.white, Color.white);
        glowStyle = new GUIStyle(GUI.skin.box) { border = new RectOffset(24, 24, 24, 24) };
        glowStyle.normal.background = glow;

        wrapStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = true, alignment = TextAnchor.UpperCenter, clipping = TextClipping.Overflow };
        wrapStyle.normal.textColor = Color.white;

        circleTex = ProceduralArt.Circle(64);
        ringTex = ProceduralArt.Ring(64, 5f);
    }

    static void SetAllBackgrounds(GUIStyle st, Texture2D tex)
    {
        st.normal.background = tex;
        st.hover.background = tex;
        st.active.background = tex;
        st.focused.background = tex;
        st.onNormal.background = tex;
        st.onHover.background = tex;
        st.onActive.background = tex;
        st.onFocused.background = tex;
    }

    static void SetAllTextColors(GUIStyle st, Color c)
    {
        st.normal.textColor = c;
        st.hover.textColor = c;
        st.active.textColor = c;
        st.focused.textColor = c;
        st.onNormal.textColor = c;
        st.onHover.textColor = c;
        st.onActive.textColor = c;
        st.onFocused.textColor = c;
    }

    GUIStyle MakeButton(Color top, Color bottom, int fontSize)
    {
        Color hoverTop = Color.Lerp(top, Color.white, 0.25f);
        Color hoverBottom = Color.Lerp(bottom, Color.white, 0.25f);
        Color downTop = Color.Lerp(bottom, Color.black, 0.15f);
        Color downBottom = Color.Lerp(bottom, Color.black, 0.35f);
        var n = ProceduralArt.RoundedRect(64, 64, 24f, top, bottom);
        var h = ProceduralArt.RoundedRect(64, 64, 24f, hoverTop, hoverBottom);
        var a = ProceduralArt.RoundedRect(64, 64, 24f, downTop, downBottom);

        var st = new GUIStyle(GUI.skin.button)
        {
            fontSize = fontSize, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            border = new RectOffset(24, 24, 24, 24), padding = new RectOffset(10, 10, 6, 6)
        };
        st.normal.background = n;
        st.focused.background = n;
        st.hover.background = h;
        st.active.background = a;
        st.onNormal.background = n;
        st.onFocused.background = n;
        st.onHover.background = h;
        st.onActive.background = a;
        SetAllTextColors(st, Color.white);
        return st;
    }

    // Largura do texto (em unidades da interface) com o tamanho de fonte dado
    float TextWidth(GUIStyle st, string text, int size)
    {
        int old = st.fontSize;
        st.fontSize = size;
        fitContent.text = text;
        float w = st.CalcSize(fitContent).x;
        st.fontSize = old;
        return w;
    }

    // Diminui a fonte quando o texto não cabe (celular em pé, tela estreita)
    int FitSize(GUIStyle st, string text, int size, float maxWidth)
    {
        if (size <= 0 || maxWidth <= 0f) return size;
        float w = TextWidth(st, text, size);
        if (w <= maxWidth || w <= 0f) return size;
        return Mathf.Max(10, Mathf.FloorToInt(size * maxWidth / w));
    }

    bool Button(Rect r, string label, GUIStyle st)
    {
        int orig = st.fontSize;
        st.fontSize = FitSize(st, label, orig, r.width - 24f);
        bool clicked = GUI.Button(r, label, st);
        st.fontSize = orig;
        if (clicked)
        {
            Play(clipClick, 0.6f);
            return true;
        }
        return false;
    }

    // fx: 0 = só o texto, 1 = com sombra, 2 = com contorno
    void DrawText(Rect r, string text, int size, Color fill, TextAnchor anchor = TextAnchor.MiddleCenter, int fx = 2)
    {
        float maxW = r.width - 8f;
        if (textMaxW > 0f) maxW = Mathf.Min(maxW, textMaxW);
        size = FitSize(textStyle, text, size, maxW);
        textStyle.fontSize = size;
        textStyle.alignment = anchor;
        if (fx == 1)
        {
            float o = Mathf.Max(1.5f, size * 0.06f);
            textStyle.normal.textColor = new Color(0f, 0f, 0f, 0.7f * fill.a);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, textStyle);
        }
        else if (fx == 2)
        {
            float o = Mathf.Max(2f, size * 0.05f);
            textStyle.normal.textColor = new Color(0.02f, 0.04f, 0.10f, 0.9f * fill.a);
            GUI.Label(new Rect(r.x - o, r.y, r.width, r.height), text, textStyle);
            GUI.Label(new Rect(r.x + o, r.y, r.width, r.height), text, textStyle);
            GUI.Label(new Rect(r.x, r.y - o, r.width, r.height), text, textStyle);
            GUI.Label(new Rect(r.x, r.y + o, r.width, r.height), text, textStyle);
            GUI.Label(new Rect(r.x - o, r.y - o, r.width, r.height), text, textStyle);
            GUI.Label(new Rect(r.x + o, r.y - o, r.width, r.height), text, textStyle);
            GUI.Label(new Rect(r.x - o, r.y + o, r.width, r.height), text, textStyle);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, textStyle);
        }
        textStyle.normal.textColor = fill;
        GUI.Label(r, text, textStyle);
    }

    void DrawDim(float W, float H, float alpha)
    {
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0.05f, alpha);
        GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture);
        GUI.color = old;
    }

    static readonly Color Gold = new Color(1f, 0.86f, 0.25f);
    static readonly Color Outline = new Color(0.02f, 0.04f, 0.10f, 0.9f);

    void OnGUI()
    {
        float s = Screen.height / 720f;
        guiScale = s;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float W = Screen.width / s, H = 720f;
        EnsureStyles();
        bool narrow = W < 700f;
        textMaxW = 0f;

        switch (state)
        {
            case State.Aiming:
            case State.Shooting:
            case State.Result:
            case State.DefWait:
            {
                DrawWallPlaques(W, H);
                if (fanTeam >= 0) DrawFanBanner(W);
                if (matchMode) DrawMatchHud(W, narrow);
                else DrawHud(narrow);
                if (state == State.Result) DrawBanner(W, H, narrow);
                string hint = null;
                if (!matchMode && state == State.Aiming && score == 0)
                    hint = TouchLike() ? "Arraste para mirar e solte para chutar" : "Clique no gol para chutar";
                else if (matchMode && state == State.Aiming)
                    hint = TouchLike() ? "Sua cobrança: arraste e solte" : "Sua cobrança: clique no gol";
                else if (matchMode && (state == State.DefWait || (state == State.Shooting && botKicking)) && !defDiveSet)
                    hint = TouchLike() ? "DEFENDA! Toque onde o goleiro vai pular" : "DEFENDA! Clique onde o goleiro vai pular";
                if (hint != null)
                {
                    float hw = Mathf.Min(600f, W - 24f);
                    Rect hr = new Rect(W / 2f - hw / 2f, H - 170f, hw, 56f);   // acima da bola
                    GUI.Box(hr, GUIContent.none, pillStyle);
                    DrawText(hr, hint, narrow ? 21 : 27, botKicking ? new Color(1f, 0.86f, 0.4f) : Color.white, TextAnchor.MiddleCenter, 0);
                }
                break;
            }

            case State.TeamSelect: DrawTeamSelect(W, H, narrow); break;
            case State.MatchIntro: if (fanTeam >= 0) DrawFanBanner(W); DrawMatchIntro(W, H, narrow); break;
            case State.MatchEnd: DrawMatchEnd(W, H, narrow); break;
            case State.Menu: DrawMenu(W, H, narrow); break;
            case State.GameOver: DrawGameOver(W, H, narrow); break;
            case State.Ranking: DrawRanking(W, H, narrow); break;
            case State.Tutorial: DrawTutorial(W, H, narrow); break;
        }

        DrawPauseUi(W, H, narrow);
        DrawSoundButton(W);
    }

    void DrawHud(bool narrow)
    {
        GUI.Box(new Rect(16f, 12f, 250f, 84f), GUIContent.none, pillStyle);
        if (ballTex != null) GUI.DrawTexture(new Rect(28f, 26f, 52f, 52f), ballTex);
        DrawText(new Rect(90f, 16f, 170f, 50f), "Gols: " + score, 38, Color.white, TextAnchor.MiddleLeft, 1);
        DrawText(new Rect(90f, 58f, 170f, 30f), "Recorde: " + Mathf.Max(best, score), 21, Gold, TextAnchor.MiddleLeft, 1);

        // nível e chutes da série atual (verde = gol, vermelho = erro, vazio = ainda não chutou)
        float ly = narrow ? 126f : 102f;                 // em tela estreita, fica abaixo do botão PAUSAR
        Rect lp = new Rect(16f, ly, 250f, 42f);
        GUI.Box(lp, GUIContent.none, pillStyle);
        int n = SeriesLen();
        if (n == 1)
        {
            DrawText(new Rect(lp.x + 14f, ly, lp.width - 28f, 42f), "DIFÍCIL: errou, acabou", 19, LevelColors[level], TextAnchor.MiddleLeft, 1);
            return;
        }
        DrawText(new Rect(lp.x + 14f, ly, 92f, 42f), LevelNames[level], 20, LevelColors[level], TextAnchor.MiddleLeft, 1);
        float d = 20f, gap = 5f;
        float x0 = lp.xMax - 14f - n * d - (n - 1) * gap;
        for (int i = 0; i < n; i++)
        {
            Vector2 c = new Vector2(x0 + d / 2f + i * (d + gap), ly + 21f);
            if (i < seriesShots.Count)
            {
                FillDisc(c, d + 4f, new Color(0.02f, 0.04f, 0.10f, 0.8f));
                FillDisc(c, d, seriesShots[i] ? new Color(0.35f, 0.92f, 0.42f) : new Color(1f, 0.36f, 0.30f));
            }
            else DrawRingAt(c, d, new Color(1f, 1f, 1f, 0.55f));
        }
    }

    void DrawBanner(float W, float H, bool narrow)
    {
        float t = Time.time - stateStart;
        float pop = 1f + 0.30f * Mathf.Exp(-t * 6f) * Mathf.Cos(t * 16f);
        pop *= Mathf.Clamp01(t / 0.10f);
        pop = Mathf.Max(0.05f, pop);
        Color fill = resultKind == 0 ? Gold
                   : (resultKind == 1 ? new Color(0.65f, 0.88f, 1f)
                   : (resultKind == 3 ? new Color(1f, 0.82f, 0.40f) : new Color(1f, 0.55f, 0.30f)));
        if (botKicking) fill = resultKind == 0 ? new Color(1f, 0.45f, 0.38f) : Gold;   // quando você defende, o gol deles é ruim

        Matrix4x4 old = GUI.matrix;
        float cy = H * 0.34f;
        GUIUtility.ScaleAroundPivot(new Vector2(pop, pop), new Vector2(W / 2f, cy));
        DrawBigText(new Rect(0f, cy - 70f, W, 140f), resultText, narrow ? 46 : 64, narrow ? 80f / 46f : 116f / 64f,
                    fill, Outline, (W - 24f) / 1.25f);   // folga para o "pulo" do texto
        GUI.matrix = old;

        // Fácil/Médio: como está a série (quanto falta, quantos erros ainda cabem)
        if (!string.IsNullOrEmpty(bannerSub))
        {
            float a = Mathf.Clamp01((t - 0.15f) / 0.2f);
            DrawText(new Rect(0f, cy + 66f, W, 40f), bannerSub, narrow ? 22 : 28, new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter, 2);
        }
    }

    // Texto grande com contorno. No IMGUI, textos muito grandes ignoram a cor do estilo e saem brancos,
    // então a cor é aplicada por GUI.contentColor (que funciona em qualquer tamanho) sobre uma fonte branca.
    void DrawBigText(Rect r, string text, int size, float scale, Color fill, Color outline, float maxW = 0f)
    {
        // se o texto ampliado não cabe na tela, reduz a escala até caber
        if (maxW <= 0f) maxW = textMaxW > 0f ? textMaxW : r.width - 24f;
        float wide = TextWidth(textStyle, text, size) * scale;
        if (wide > maxW && wide > 0f) scale *= maxW / wide;

        Matrix4x4 old = GUI.matrix;
        Color oldContent = GUI.contentColor;
        GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), r.center);
        textStyle.fontSize = size;
        textStyle.alignment = TextAnchor.MiddleCenter;
        textStyle.normal.textColor = Color.white;
        float o = Mathf.Max(2.5f, size * 0.07f);
        GUI.contentColor = outline;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                GUI.Label(new Rect(r.x + dx * o, r.y + dy * o, r.width, r.height), text, textStyle);
            }
        }
        GUI.contentColor = fill;
        GUI.Label(r, text, textStyle);
        GUI.contentColor = oldContent;
        GUI.matrix = old;
    }

    // =========================================================
    // Pausa
    // =========================================================
    bool IsPlaying()
    {
        return state == State.Aiming || state == State.Shooting || state == State.Result || state == State.DefWait;
    }

    void SetPaused(bool p)
    {
        if (p && !IsPlaying()) return;
        if (paused == p) return;
        paused = p;
        if (!p) unpausedAt = Time.unscaledTime;
        Time.timeScale = p ? 0f : 1f;
        AudioListener.pause = p;
        aimTouching = false;
        if (p) HideReticle();
    }

    void ExitToMenu()
    {
        SetPaused(false);
        if (matchMode && !campaignOver) EndCampaign();   // sair no meio do jogo encerra a campanha (vitórias até aqui valem)
        matchMode = false;
        botKicking = false;
        SetKeeperKitOf(-1);
        ResetRound();
        SetState(State.Menu);
    }

    void HandleKeys()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        bool esc = kb.escapeKey.wasPressedThisFrame;
        if (state == State.Tutorial)
        {
            if (esc) SetState(State.Menu);
            return;
        }
        if (!IsPlaying()) return;
        if (esc || kb.pKey.wasPressedThisFrame) SetPaused(!paused);
    }

    // no celular, sair do navegador/app ou trocar de aba pausa sozinho
    void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && Application.isMobilePlatform) SetPaused(true);
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && Application.isMobilePlatform) SetPaused(true);
    }

    void OnDestroy()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    void DrawPauseUi(float W, float H, bool narrow)
    {
        pauseRect = Rect.zero;
        if (paused)
        {
            DrawPause(W, H, narrow);
            return;
        }
        if (IsPlaying())
        {
            pauseRect = new Rect(W - 128f, 70f, 112f, 50f);
            if (Button(pauseRect, "PAUSAR", btnSound)) SetPaused(true);
        }
    }

    void DrawPause(float W, float H, bool narrow)
    {
        DrawDim(W, H, 0.6f);
        float cw = Mathf.Min(480f, W - 24f);
        float cx = W / 2f - cw / 2f;
        textMaxW = cw - 24f;
        GUI.Box(new Rect(cx, 170f, cw, 400f), GUIContent.none, cardStyle);
        DrawBigText(new Rect(0f, 186f, W, 90f), "PAUSADO", 42, (narrow ? 56f : 76f) / 42f, Gold, Outline);

        float bw = Mathf.Min(360f, cw - 60f);
        if (Button(new Rect(W / 2f - bw / 2f, 300f, bw, 84f), "CONTINUAR", btnGreen)) SetPaused(false);
        if (Button(new Rect(W / 2f - bw / 2f, 404f, bw, 64f), "SAIR PARA O MENU", btnGray)) ExitToMenu();
        DrawText(new Rect(0f, 490f, W, 30f), matchMode ? "Sair encerra a campanha (as vitórias até aqui contam)." : "Sair não envia a pontuação desta partida.",
                 narrow ? 17 : 20, new Color(0.8f, 0.86f, 1f), TextAnchor.MiddleCenter, 1);
        if (!TouchLike())
            DrawText(new Rect(0f, 522f, W, 28f), "Dica: a tecla P ou Esc pausa e continua.", narrow ? 17 : 20, new Color(0.8f, 0.86f, 1f), TextAnchor.MiddleCenter, 1);
    }

    // =========================================================
    // Tutorial (3 telas, abertas pela caixa "COMO JOGAR" do menu)
    // =========================================================
    void FillRect(Rect r, Color c)
    {
        Color o = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = o;
    }

    void FillDisc(Vector2 c, float d, Color col)
    {
        Color o = GUI.color;
        GUI.color = col;
        GUI.DrawTexture(new Rect(c.x - d / 2f, c.y - d / 2f, d, d), circleTex);
        GUI.color = o;
    }

    void DrawRingAt(Vector2 c, float d, Color col)
    {
        Color o = GUI.color;
        GUI.color = col;
        GUI.DrawTexture(new Rect(c.x - d / 2f, c.y - d / 2f, d, d), ringTex);
        GUI.color = o;
    }

    void DrawBallIcon(Vector2 c, float d)
    {
        if (ballTex != null) GUI.DrawTexture(new Rect(c.x - d / 2f, c.y - d / 2f, d, d), ballTex);
        else FillDisc(c, d, Color.white);
    }

    void DrawDots(Vector2 a, Vector2 b, int n, Color col)
    {
        for (int i = 1; i <= n; i++) FillDisc(Vector2.Lerp(a, b, i / (n + 1f)), 6f, col);
    }

    void DrawKeeperIcon(Vector2 feet, float s)
    {
        Color jersey = new Color(0.98f, 0.80f, 0.12f);
        Color shorts = new Color(0.10f, 0.13f, 0.30f);
        FillRect(new Rect(feet.x - 9f * s, feet.y - 18f * s, 7f * s, 18f * s), shorts);
        FillRect(new Rect(feet.x + 2f * s, feet.y - 18f * s, 7f * s, 18f * s), shorts);
        FillRect(new Rect(feet.x - 12f * s, feet.y - 44f * s, 24f * s, 28f * s), jersey);
        FillRect(new Rect(feet.x - 24f * s, feet.y - 42f * s, 12f * s, 7f * s), jersey);
        FillRect(new Rect(feet.x + 12f * s, feet.y - 42f * s, 12f * s, 7f * s), jersey);
        FillDisc(new Vector2(feet.x, feet.y - 53f * s), 16f * s, new Color(0.96f, 0.78f, 0.62f));
    }

    void DrawWrapped(Rect r, string text, int size, Color fill)
    {
        wrapStyle.fontSize = size;
        Color oc = GUI.contentColor;
        GUI.contentColor = new Color(0f, 0f, 0.05f, 0.85f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, wrapStyle);
        GUI.contentColor = fill;
        GUI.Label(r, text, wrapStyle);
        GUI.contentColor = oc;
    }

    // mini campo ilustrado: page 0 = mira, 1 = grama e trave, 2 = lado do goleiro
    void DrawMiniScene(Rect r, int page)
    {
        Color ok = new Color(0.45f, 1f, 0.5f);
        Color bad = new Color(1f, 0.50f, 0.38f);

        FillRect(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(0.02f, 0.04f, 0.10f, 0.9f));
        FillRect(r, new Color(0.10f, 0.40f, 0.18f));
        for (int i = 0; i < 6; i += 2)
            FillRect(new Rect(r.x, r.y + r.height * i / 6f, r.width, r.height / 6f), new Color(0.12f, 0.45f, 0.20f));

        Rect g = new Rect(r.x + r.width * 0.16f, r.y + r.height * 0.22f, r.width * 0.68f, r.height * 0.40f);
        FillRect(g, new Color(1f, 1f, 1f, 0.10f));
        float t = 5f;
        FillRect(new Rect(g.x - t, g.y - t, g.width + 2f * t, t), Color.white);
        FillRect(new Rect(g.x - t, g.y - t, t, g.height + t), Color.white);
        FillRect(new Rect(g.xMax, g.y - t, t, g.height + t), Color.white);
        FillRect(new Rect(r.x + 8f, g.yMax, r.width - 16f, 3f), new Color(1f, 1f, 1f, 0.85f));

        float bs = r.height * 0.14f;
        Vector2 ballPos = new Vector2(r.center.x, r.yMax - r.height * 0.13f);

        if (page == 0)
        {
            Vector2 aim = new Vector2(g.x + g.width * 0.74f, g.y + g.height * 0.34f);
            Color gold = new Color(1f, 0.86f, 0.25f);
            DrawDots(ballPos + new Vector2(0f, -bs * 0.6f), aim + new Vector2(0f, bs * 0.5f), 5, new Color(1f, 1f, 1f, 0.55f));
            DrawBallIcon(ballPos, bs);
            DrawRingAt(aim, 42f, gold);
            FillDisc(aim, 9f, gold);
            if (TouchLike())
            {
                Vector2 fin = aim + new Vector2(10f, 70f);
                FillDisc(fin, 56f, new Color(1f, 1f, 1f, 0.30f));
                FillDisc(fin, 26f, new Color(1f, 1f, 1f, 0.55f));
            }
            DrawText(new Rect(aim.x - 80f, aim.y - 58f, 160f, 26f), TouchLike() ? "MIRA" : "CLIQUE AQUI", 20, gold, TextAnchor.MiddleCenter, 1);
        }
        else if (page == 1)
        {
            DrawBallIcon(ballPos, bs);
            Vector2 pIn = new Vector2(g.x + g.width * 0.26f, g.y + g.height * 0.40f);
            DrawBallIcon(pIn, bs);
            DrawText(new Rect(pIn.x - 60f, pIn.y + bs * 0.55f, 120f, 24f), "GOL", 20, ok, TextAnchor.MiddleCenter, 1);

            Vector2 pGr = new Vector2(g.center.x + g.width * 0.14f, g.yMax + r.height * 0.15f);
            DrawDots(pGr + new Vector2(0f, -bs * 0.6f), new Vector2(pGr.x, g.yMax - bs * 0.2f), 2, new Color(1f, 1f, 1f, 0.6f));
            DrawBallIcon(pGr, bs);
            DrawText(new Rect(pGr.x + bs * 0.7f, pGr.y - 13f, 120f, 26f), "GRAMA", 20, ok, TextAnchor.MiddleLeft, 1);

            Vector2 pPost = new Vector2(g.xMax + t * 0.5f, g.y + g.height * 0.30f);
            DrawBallIcon(pPost, bs);
            DrawText(new Rect(pPost.x + bs * 0.6f, pPost.y - 13f, Mathf.Max(40f, r.xMax - pPost.x - bs * 0.6f - 2f), 26f), "TRAVE", 17, bad, TextAnchor.MiddleLeft, 1);

            Vector2 pOut = new Vector2(g.x + g.width * 0.55f, g.y - r.height * 0.12f);
            DrawBallIcon(pOut, bs);
            DrawText(new Rect(pOut.x + bs * 0.7f, pOut.y - 13f, 100f, 26f), "FORA", 20, bad, TextAnchor.MiddleLeft, 1);
        }
        else
        {
            DrawBallIcon(ballPos, bs);
            float midX = g.x + g.width * 0.5f;
            FillRect(new Rect(g.x, g.y, midX - g.x, g.height), new Color(1f, 0.25f, 0.2f, 0.28f));
            FillRect(new Rect(midX, g.y, g.xMax - midX, g.height), new Color(0.3f, 1f, 0.4f, 0.25f));
            float s = r.height / 170f;
            Vector2 kf = new Vector2(g.x + g.width * 0.26f, g.yMax);
            DrawKeeperIcon(kf, s);
            DrawText(new Rect(kf.x - 62f * s, kf.y - 56f * s, 26f, 30f), "<", 28, Color.white, TextAnchor.MiddleCenter, 1);
            DrawText(new Rect(kf.x + 36f * s, kf.y - 56f * s, 26f, 30f), ">", 28, Color.white, TextAnchor.MiddleCenter, 1);
            DrawText(new Rect(g.x, g.yMax + 5f, midX - g.x, 24f), "MAIS DIFÍCIL", 17, bad, TextAnchor.MiddleCenter, 1);
            DrawText(new Rect(midX, g.yMax + 5f, g.xMax - midX, 24f), "MAIS LIVRE", 17, ok, TextAnchor.MiddleCenter, 1);
        }
    }

    void DrawTutorial(float W, float H, bool narrow)
    {
        DrawDim(W, H, 0.62f);
        float cw = Mathf.Min(600f, W - 20f);
        float cx = W / 2f - cw / 2f;
        textMaxW = cw - 24f;
        GUI.Box(new Rect(cx, 40f, cw, 660f), GUIContent.none, cardStyle);

        string[] titles = { "1. MIRE E CHUTE", "2. GRAMA E TRAVE", "3. LEIA O GOLEIRO" };
        DrawBigText(new Rect(0f, 52f, W, 70f), titles[tutPage], 34, (narrow ? 36f : 46f) / 34f, Gold, Outline);

        float ax = cx + 22f, aw = cw - 44f;
        float ah = narrow ? 190f : 230f;
        float ay = 134f;
        DrawMiniScene(new Rect(ax, ay, aw, ah), tutPage);

        string body;
        if (tutPage == 0)
            body = TouchLike()
                ? "Toque na tela e arraste: a mira aparece acima do dedo. Solte para chutar (soltar lá embaixo cancela). Os cantos são os pontos mais difíceis para o goleiro."
                : "Mova o mouse para ver a mira e clique no ponto do gol onde quer chutar. Os cantos são os pontos mais difíceis para o goleiro.";
        else if (tutPage == 1)
            body = "Chute na grama, na frente do gol: a bola quica e entra rasteira, igual a um chute baixo. Trave, fora ou defesa contam como erro. Quantos erros cabem depende do nível.";
        else
            body = "O goleiro anda de um lado para o outro. O lado onde ele está é mais perigoso para chutar; o lado oposto fica mais livre. A cada gol ele fica mais esperto.";
        DrawWrapped(new Rect(cx + 26f, ay + ah + 16f, cw - 52f, 200f), body, narrow ? 19 : 23, Color.white);

        // bolinhas de página
        for (int i = 0; i < 3; i++)
            FillDisc(new Vector2(W / 2f + (i - 1) * 26f, 592f), i == tutPage ? 14f : 10f, i == tutPage ? Gold : new Color(1f, 1f, 1f, 0.35f));

        float bw2 = (cw - 60f) / 2f;
        Rect left = new Rect(cx + 20f, 614f, bw2, 66f);
        Rect right = new Rect(cx + cw - 20f - bw2, 614f, bw2, 66f);
        if (tutPage > 0) { if (Button(left, "VOLTAR", btnGray)) tutPage--; }
        else { if (Button(left, "FECHAR", btnGray)) SetState(State.Menu); }
        if (tutPage < 2) { if (Button(right, "PRÓXIMO", btnGreen)) tutPage++; }
        else { if (Button(right, "ENTENDI!", btnGreen)) SetState(State.Menu); }
    }

    void DrawSoundButton(float W)
    {
        soundRect = new Rect(W - 128f, 14f, 112f, 50f);
        if (Button(soundRect, muted ? "SOM: OFF" : "SOM: ON", btnSound))
        {
            muted = !muted;
            PlayerPrefs.SetInt("muted", muted ? 1 : 0);
            AudioListener.volume = muted ? 0f : 1f;
        }
    }

    void DrawMenu(float W, float H, bool narrow)
    {
        DrawDim(W, H, 0.45f);
        float cw = Mathf.Min(540f, W - 24f);
        float cx = W / 2f - cw / 2f;
        textMaxW = cw - 24f;
        GUI.Box(new Rect(cx, 62f, cw, 644f), GUIContent.none, cardStyle);

        DrawBigText(new Rect(0f, 70f, W, 90f), "PÊNALTIS", 42, (narrow ? 58f : 80f) / 42f, Gold, Outline);
        DrawText(new Rect(0f, 160f, W, 30f), "Marque o máximo de gols!", narrow ? 19 : 23, Color.white, TextAnchor.MiddleCenter, 1);
        DrawText(new Rect(0f, 196f, W, 28f), "Seu nome:", 22, new Color(0.8f, 0.86f, 1f), TextAnchor.MiddleCenter, 1);

        float bw = Mathf.Min(400f, cw - 50f);
        float bx = W / 2f - bw / 2f;
        playerName = GUI.TextField(new Rect(bx, 226f, bw, 54f), playerName ?? "", 12, fieldStyle);

        // nível: três botões, o escolhido fica colorido
        float lgap = 8f, lw = (bw - 2f * lgap) / 3f;
        for (int i = 0; i < 3; i++)
        {
            Rect lr = new Rect(bx + i * (lw + lgap), 294f, lw, 50f);
            if (Button(lr, LevelNames[i], i == level ? btnLvlOn[i] : btnLvlOff) && i != level) SetLevel(i);
        }
        DrawText(new Rect(0f, 348f, W, 28f), LevelRules[level], narrow ? 18 : 21, LevelColors[level], TextAnchor.MiddleCenter, 1);

        if (Button(new Rect(bx, 386f, bw, 70f), "JOGAR", btnGreen)) StartGame();
        if (Button(new Rect(bx, 466f, bw, 60f), "CAMPANHA (TIMES)", btnPurple)) SetState(State.TeamSelect);

        float hb = (bw - 10f) / 2f;
        if (Button(new Rect(bx, 538f, hb, 56f), "RANKING", btnBlue))
        {
            rankingReturn = State.Menu;
            OpenRanking(level);
        }

        int fs = narrow ? 18 : 22;
        Rect tutR = new Rect(bx + hb + 10f, 538f, hb, 56f);
        if (!tutSeen)
        {
            // até abrir o tutorial pela primeira vez, a caixa pisca de leve
            float a = 0.40f + 0.30f * Mathf.Sin(Time.time * 4f);
            Color oc = GUI.color;
            GUI.color = new Color(1f, 0.86f, 0.25f, a);
            GUI.Box(new Rect(tutR.x - 7f, tutR.y - 7f, tutR.width + 14f, tutR.height + 14f), GUIContent.none, glowStyle);
            GUI.color = oc;
        }
        if (Button(tutR, "COMO JOGAR", btnOrange))
        {
            tutPage = 0;
            tutSeen = true;
            PlayerPrefs.SetInt("tutSeen", 1);
            SetState(State.Tutorial);
        }
        DrawText(new Rect(0f, 608f, W, 28f), "O goleiro fica mais esperto a cada gol!", fs, new Color(1f, 0.78f, 0.45f), TextAnchor.MiddleCenter, 1);
        if (best > 0)
            DrawText(new Rect(0f, 646f, W, 30f), "Seu recorde no " + LevelTitles[level] + ": " + best, fs + 2, Gold, TextAnchor.MiddleCenter, 1);
    }

    void DrawGameOver(float W, float H, bool narrow)
    {
        DrawDim(W, H, 0.45f);
        float cw = Mathf.Min(540f, W - 24f);
        float cx = W / 2f - cw / 2f;
        textMaxW = cw - 24f;
        GUI.Box(new Rect(cx, 72f, cw, 620f), GUIContent.none, cardStyle);

        DrawBigText(new Rect(0f, 88f, W, 86f), "FIM DE JOGO", 42, (narrow ? 48f : 70f) / 42f, new Color(1f, 0.45f, 0.35f), Outline);
        DrawText(new Rect(0f, 186f, W, 30f), level == LvDificil ? "Sua sequência no Difícil" : "Seus gols no " + LevelTitles[level],
                 24, new Color(0.8f, 0.86f, 1f), TextAnchor.MiddleCenter, 1);
        DrawBigText(new Rect(0f, 212f, W, 110f), score.ToString(), 56, 100f / 56f, Gold, Outline);
        DrawText(new Rect(0f, 318f, W, 32f), score == 1 ? "gol" : "gols", 26, Color.white, TextAnchor.MiddleCenter, 1);
        if (isRecord)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f);
            DrawText(new Rect(0f, 354f, W, 40f), "NOVO RECORDE!", 30, new Color(1f, 0.9f * pulse + 0.1f, 0.25f * pulse), TextAnchor.MiddleCenter, 2);
        }
        DrawText(new Rect(0f, 398f, W, 34f), submitStatus, narrow ? 19 : 22, Color.white, TextAnchor.MiddleCenter, 1);

        float bw = Mathf.Min(380f, cw - 60f);
        if (Button(new Rect(W / 2f - bw / 2f, 444f, bw, 76f), "JOGAR DE NOVO", btnGreen)) StartGame();
        if (Button(new Rect(W / 2f - bw / 2f, 530f, bw, 60f), "RANKING", btnBlue))
        {
            rankingReturn = State.GameOver;
            OpenRanking(level);
        }
        if (Button(new Rect(W / 2f - bw / 2f, 600f, bw, 56f), "MENU", btnGray)) SetState(State.Menu);
    }

    void DrawRanking(float W, float H, bool narrow)
    {
        DrawDim(W, H, 0.5f);
        float cw = Mathf.Min(660f, W - 16f);
        float cx = W / 2f - cw / 2f;
        textMaxW = cw - 24f;
        GUI.Box(new Rect(cx, 70f, cw, 640f), GUIContent.none, cardStyle);

        DrawBigText(new Rect(0f, 76f, W, 60f), "RANKING GLOBAL", 36, (narrow ? 40f : 52f) / 36f, Gold, Outline);

        // uma aba por nível e uma para a campanha (vitórias)
        int tabs = RankTabNames.Length;
        float tbw = Mathf.Min(560f, cw - 30f), tgap = 6f, tw = (tbw - (tabs - 1) * tgap) / tabs;
        float tx = W / 2f - tbw / 2f;
        for (int i = 0; i < tabs; i++)
        {
            Rect tr = new Rect(tx + i * (tw + tgap), 142f, tw, 44f);
            if (Button(tr, RankTabNames[i], i == rankingLevel ? btnLvlOn[i] : btnLvlOff) && i != rankingLevel) OpenRanking(i);
        }

        float y = 196f;
        if (rankingLoading) DrawText(new Rect(0f, y, W, 50f), "Carregando...", 26, Color.white, TextAnchor.MiddleCenter, 1);
        else if (ranking.Count == 0) DrawText(new Rect(0f, y, W, 50f), "Ainda não há pontuações neste nível.", 24, Color.white, TextAnchor.MiddleCenter, 1);
        else
        {
            int fs = narrow ? 20 : 24;
            for (int i = 0; i < ranking.Count; i++)
            {
                var e = ranking[i];
                bool me = e.name == playerName;
                Rect rr = new Rect(cx + 10f, y, cw - 20f, 36f);
                GUI.Box(rr, GUIContent.none, me ? rowMeStyle : rowStyle);

                Color rankColor = Color.white;
                if (e.rank == 1) rankColor = new Color(1f, 0.84f, 0.2f);
                else if (e.rank == 2) rankColor = new Color(0.85f, 0.88f, 0.95f);
                else if (e.rank == 3) rankColor = new Color(0.93f, 0.60f, 0.35f);

                float x0 = rr.x + 12f;
                float rankW = narrow ? 52f : 70f, scoreW = narrow ? 64f : 110f;
                DrawText(new Rect(x0, y, rankW, 36f), e.rank + "º", fs, rankColor, TextAnchor.MiddleLeft, 1);
                DrawText(new Rect(x0 + rankW + 4f, y, rr.width - 24f - rankW - 4f - scoreW, 36f), e.name, fs, me ? Gold : Color.white, TextAnchor.MiddleLeft, 1);
                DrawText(new Rect(rr.xMax - 12f - scoreW, y, scoreW, 36f), e.score.ToString(), fs + 2, me ? Gold : Color.white, TextAnchor.MiddleRight, 1);
                y += 40f;
            }
        }

        float bw = Mathf.Min(300f, cw - 40f);
        if (Button(new Rect(W / 2f - bw / 2f, 636f, bw, 60f), "VOLTAR", btnGray)) SetState(rankingReturn);
    }
    // =========================================================
    // Telas da campanha (v3 fase 3)
    // =========================================================
    bool campaignQuit;                                   // o jogador encerrou a campanha por conta própria

    // escudo genérico (cores do time) com a sigla por cima
    void DrawShield(int team, Rect r)
    {
        if (team < 0) return;
        var tex = Teams.Shield(team);
        if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
        if (Teams.HasRealShield(team)) return;          // escudo de verdade: sem sigla por cima
        float old = textMaxW;
        textMaxW = 0f;
        DrawText(new Rect(r.x - 4f, r.y + r.height * 0.18f, r.width + 8f, r.height * 0.5f), Teams.All[team].tag,
                 Mathf.Max(10, Mathf.RoundToInt(r.height * 0.27f)), Color.white, TextAnchor.MiddleCenter, 2);
        textMaxW = old;
    }

    // força de 1 a 5 em bolinhas
    void DrawStrength(Vector2 center, int s)
    {
        float d = 18f, gap = 7f, x0 = center.x - (5f * d + 4f * gap) / 2f;
        for (int i = 0; i < 5; i++)
        {
            Vector2 c = new Vector2(x0 + d / 2f + i * (d + gap), center.y);
            if (i < s) FillDisc(c, d, Gold);
            else DrawRingAt(c, d, new Color(1f, 1f, 1f, 0.5f));
        }
    }

    void DrawKickDots(List<bool> kicks, float x, float y, float d, float gap)
    {
        for (int i = 0; i < 5; i++)
        {
            Vector2 c = new Vector2(x + d / 2f + i * (d + gap), y);
            if (i < kicks.Count)
            {
                FillDisc(c, d + 4f, new Color(0.02f, 0.04f, 0.10f, 0.8f));
                FillDisc(c, d, kicks[i] ? new Color(0.35f, 0.92f, 0.42f) : new Color(1f, 0.36f, 0.30f));
            }
            else DrawRingAt(c, d, new Color(1f, 1f, 1f, 0.55f));
        }
    }

    // placar da disputa no alto da tela
    void DrawMatchHud(float W, bool narrow)
    {
        if (myTeam < 0 || oppTeam < 0) return;
        float pw = Mathf.Min(470f, W - 24f), ph = 98f;
        float py = narrow ? 128f : 8f;
        Rect p = new Rect(W / 2f - pw / 2f, py, pw, ph);
        GUI.Box(p, GUIContent.none, pillStyle);
        float sh = 52f, sw = sh * 0.86f;
        DrawShield(myTeam, new Rect(p.x + 12f, p.y + 6f, sw, sh));
        DrawShield(oppTeam, new Rect(p.xMax - 12f - sw, p.y + 6f, sw, sh));
        float mid = p.center.x;
        DrawText(new Rect(p.x + 16f + sw, p.y + 6f, mid - 56f - (p.x + 16f + sw), 52f), Teams.All[myTeam].tag, 24, Color.white, TextAnchor.MiddleLeft, 1);
        DrawText(new Rect(mid + 56f, p.y + 6f, p.xMax - 16f - sw - (mid + 56f), 52f), Teams.All[oppTeam].tag, 24, Color.white, TextAnchor.MiddleRight, 1);
        DrawText(new Rect(mid - 60f, p.y + 4f, 120f, 56f), Goals(kicksMine) + " x " + Goals(kicksTheirs), 38, Gold, TextAnchor.MiddleCenter, 2);

        float d = 16f, gap = 6f, y = p.y + 76f, dotsW = 5f * d + 4f * gap;
        DrawKickDots(kicksMine, p.x + 14f, y, d, gap);
        DrawKickDots(kicksTheirs, p.xMax - 14f - dotsW, y, d, gap);
        bool sudden = kicksMine.Count > 5 || kicksTheirs.Count > 5 || (kicksMine.Count == 5 && kicksTheirs.Count == 5);
        if (sudden && pw > 400f)
            DrawText(new Rect(mid - 80f, y - 13f, 160f, 26f), "MORTE SÚBITA", 16, new Color(1f, 0.62f, 0.42f), TextAnchor.MiddleCenter, 1);
    }

    void DrawTeamSelect(float W, float H, bool narrow)
    {
        DrawDim(W, H, 0.55f);
        float cw = Mathf.Min(760f, W - 16f);
        float cx = W / 2f - cw / 2f;
        textMaxW = cw - 24f;
        GUI.Box(new Rect(cx, 26f, cw, 682f), GUIContent.none, cardStyle);
        DrawBigText(new Rect(0f, 32f, W, 58f), "ESCOLHA SEU TIME", 34, (narrow ? 32f : 44f) / 34f, Gold, Outline);

        int n = Teams.All.Length;
        int cols = narrow ? 6 : 8;
        int rows = (n + cols - 1) / cols;
        float gx = cx + 12f, gw = cw - 24f, cellW = gw / cols, cellH = narrow ? 76f : 92f, gy = 94f;
        textMaxW = 0f;
        for (int i = 0; i < n; i++)
        {
            int r = i / cols, c = i % cols;
            Rect cell = new Rect(gx + c * cellW + 3f, gy + r * cellH + 3f, cellW - 6f, cellH - 6f);
            bool sel = i == pickTeam;
            GUI.Box(cell, GUIContent.none, sel ? rowMeStyle : rowStyle);
            float shh = cellH - 36f, shw = shh * 0.86f;
            DrawShield(i, new Rect(cell.center.x - shw / 2f, cell.y + 4f, shw, shh));
            DrawText(new Rect(cell.x + 2f, cell.yMax - 28f, cell.width - 4f, 26f), Teams.All[i].name, narrow ? 13 : 16,
                     sel ? Gold : Color.white, TextAnchor.MiddleCenter, 1);
            if (GUI.Button(cell, GUIContent.none, GUIStyle.none)) { pickTeam = i; Play(clipClick, 0.6f); }
        }
        textMaxW = cw - 24f;

        float by = gy + rows * cellH + 6f;
        float bw = Mathf.Min(300f, (cw - 50f) / 2f);
        float yb = Mathf.Min(narrow ? by + 4f : by + 40f, 640f);
        if (Button(new Rect(W / 2f - bw - 6f, yb, bw, 60f), "VOLTAR", btnGray)) SetState(State.Menu);
        bool old = GUI.enabled;
        GUI.enabled = pickTeam >= 0;
        if (Button(new Rect(W / 2f + 6f, yb, bw, 60f), "COMEÇAR", btnGreen)) StartCampaign();
        GUI.enabled = old;
    }

    void DrawMatchIntro(float W, float H, bool narrow)
    {
        if (myTeam < 0 || oppTeam < 0) { SetState(State.Menu); return; }
        DrawDim(W, H, 0.5f);
        float cw = Mathf.Min(600f, W - 24f);
        float cx = W / 2f - cw / 2f;
        textMaxW = cw - 24f;
        GUI.Box(new Rect(cx, 56f, cw, 650f), GUIContent.none, cardStyle);
        var me = Teams.All[myTeam];
        var op = Teams.All[oppTeam];

        DrawBigText(new Rect(0f, 64f, W, 60f), "JOGO " + (campaignStage + 1) + " DE " + campaignOrder.Count, 34, (narrow ? 36f : 46f) / 34f, Gold, Outline);
        if (Teams.AreRivals(myTeam, oppTeam))
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f);
            DrawText(new Rect(0f, 126f, W, 34f), "CLÁSSICO!", 28, new Color(1f, 0.55f * pulse + 0.2f, 0.25f), TextAnchor.MiddleCenter, 2);
        }

        float sw = narrow ? 92f : 118f, shh = sw / 0.86f, gapX = narrow ? 30f : 64f, sy = 166f;
        Rect ls = new Rect(W / 2f - gapX - sw, sy, sw, shh);
        Rect rs = new Rect(W / 2f + gapX, sy, sw, shh);
        DrawShield(myTeam, ls);
        DrawShield(oppTeam, rs);
        DrawBigText(new Rect(0f, sy + shh / 2f - 30f, W, 60f), "X", 34, 1.2f, Color.white, Outline);
        DrawText(new Rect(ls.center.x - 120f, ls.yMax + 4f, 240f, 30f), me.name, narrow ? 17 : 22, Color.white, TextAnchor.MiddleCenter, 1);
        DrawText(new Rect(rs.center.x - 120f, rs.yMax + 4f, 240f, 30f), op.name, narrow ? 17 : 22, Color.white, TextAnchor.MiddleCenter, 1);

        float fy = sy + shh + 44f;
        DrawText(new Rect(0f, fy, W, 28f), "Força do adversário", narrow ? 17 : 20, new Color(0.8f, 0.86f, 1f), TextAnchor.MiddleCenter, 1);
        DrawStrength(new Vector2(W / 2f, fy + 40f), op.strength);
        DrawText(new Rect(0f, fy + 60f, W, 30f), "Vitórias na campanha: " + campaignWins + (bestCampaign > 0 ? "   (recorde: " + bestCampaign + ")" : ""),
                 narrow ? 17 : 21, Gold, TextAnchor.MiddleCenter, 1);
        DrawWrapped(new Rect(cx + 24f, fy + 96f, cw - 48f, 80f),
                    "5 cobranças para cada lado; empatou, morte súbita. Quando eles batem, " + (TouchLike() ? "toque" : "clique") + " onde o seu goleiro vai pular.",
                    narrow ? 16 : 19, Color.white);

        float bw = Mathf.Min(380f, cw - 60f);
        if (Button(new Rect(W / 2f - bw / 2f, 566f, bw, 70f), "COMEÇAR JOGO", btnGreen)) StartMatch();
        if (campaignWins == 0)
        {
            if (Button(new Rect(W / 2f - bw / 2f, 646f, bw, 50f), "TROCAR DE TIME", btnGray)) SetState(State.TeamSelect);
        }
        else if (Button(new Rect(W / 2f - bw / 2f, 646f, bw, 50f), "ENCERRAR CAMPANHA", btnGray))
        {
            campaignQuit = true;
            EndCampaign();
            SetState(State.MatchEnd);
        }
    }

    void DrawMatchEnd(float W, float H, bool narrow)
    {
        if (myTeam < 0 || oppTeam < 0) { SetState(State.Menu); return; }
        DrawDim(W, H, 0.5f);
        float cw = Mathf.Min(560f, W - 24f);
        float cx = W / 2f - cw / 2f;
        textMaxW = cw - 24f;
        GUI.Box(new Rect(cx, 72f, cw, 620f), GUIContent.none, cardStyle);

        string title;
        Color tc;
        if (campaignChampion) { title = "CAMPEÃO!"; tc = Gold; }
        else if (campaignQuit) { title = "FIM DA CAMPANHA"; tc = new Color(0.65f, 0.88f, 1f); }
        else if (matchOutcome > 0) { title = "VITÓRIA!"; tc = new Color(0.45f, 0.95f, 0.5f); }
        else { title = "ELIMINADO"; tc = new Color(1f, 0.45f, 0.35f); }
        DrawBigText(new Rect(0f, 84f, W, 80f), title, 42, (narrow ? 44f : 64f) / 42f, tc, Outline);
        if (campaignChampion)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f);
            DrawText(new Rect(0f, 156f, W, 28f), "Você venceu todos os adversários!", 20, new Color(1f, 0.9f * pulse + 0.1f, 0.4f), TextAnchor.MiddleCenter, 1);
        }

        if (!campaignQuit)
        {
            float sw = 64f, shh = sw / 0.86f, y0 = 186f;
            DrawShield(myTeam, new Rect(W / 2f - 200f, y0, sw, shh));
            DrawShield(oppTeam, new Rect(W / 2f + 200f - sw, y0, sw, shh));
            DrawBigText(new Rect(0f, y0 + shh / 2f - 34f, W, 68f), Goals(kicksMine) + " x " + Goals(kicksTheirs), 40, 1.3f, Color.white, Outline);
            DrawText(new Rect(0f, y0 + shh + 4f, W, 26f), kicksMine.Count > 5 ? "nos pênaltis (morte súbita)" : "nos pênaltis",
                     narrow ? 16 : 19, new Color(0.8f, 0.86f, 1f), TextAnchor.MiddleCenter, 1);
        }

        DrawText(new Rect(0f, 304f, W, 34f), "Vitórias na campanha: " + campaignWins, 26, Gold, TextAnchor.MiddleCenter, 1);
        if (campaignOver && campaignRecord)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f);
            DrawText(new Rect(0f, 340f, W, 36f), "NOVO RECORDE!", 28, new Color(1f, 0.9f * pulse + 0.1f, 0.25f * pulse), TextAnchor.MiddleCenter, 2);
        }
        if (campaignOver)
            DrawText(new Rect(0f, 382f, W, 30f), submitStatus, narrow ? 17 : 20, Color.white, TextAnchor.MiddleCenter, 1);
        else if (campaignStage < campaignOrder.Count)
            DrawText(new Rect(0f, 382f, W, 30f), "Próximo adversário: " + Teams.All[campaignOrder[campaignStage]].name, narrow ? 17 : 20, Color.white, TextAnchor.MiddleCenter, 1);

        float bw = Mathf.Min(380f, cw - 60f);
        float bx = W / 2f - bw / 2f;
        if (!campaignOver)
        {
            if (Button(new Rect(bx, 446f, bw, 76f), "PRÓXIMO JOGO", btnGreen))
            {
                oppTeam = campaignOrder[campaignStage];
                SetState(State.MatchIntro);
            }
            if (Button(new Rect(bx, 536f, bw, 56f), "ENCERRAR CAMPANHA", btnGray))
            {
                campaignQuit = true;
                EndCampaign();
            }
        }
        else
        {
            if (Button(new Rect(bx, 440f, bw, 70f), "NOVA CAMPANHA", btnPurple)) SetState(State.TeamSelect);
            if (Button(new Rect(bx, 520f, bw, 56f), "RANKING", btnBlue))
            {
                rankingReturn = State.MatchEnd;
                OpenRanking(3);
            }
            if (Button(new Rect(bx, 586f, bw, 52f), "MENU", btnGray))
            {
                SetKeeperKitOf(-1);
                SetState(State.Menu);
            }
        }
    }
    // =========================================================
    // Estádio a caráter e placas de títulos (v3 fase 3)
    // =========================================================
    void SetStadiumTeam(int team)
    {
        fanTeam = team;
        fanBehaviors = team >= 0 ? Teams.Behaviors(team) : 0;
        Sprite sp = crowdDefaultSprite;
        if (team >= 0 && (!crowdTeamSprites.TryGetValue(team, out sp) || sp == null))
        {
            var t = Teams.All[team];
            Color dark = Color.Lerp(t.c1, Color.black, 0.3f);
            var shirts = new[] { t.c1, t.c1, t.c1, dark, t.c2, t.c2 };   // quase todo mundo de camisa do time
            sp = ProceduralArt.ToSprite(ProceduralArt.Crowd(1024, 384, 42 + team, shirts));
            crowdTeamSprites[team] = sp;
        }
        foreach (var r in crowdRenderers) if (r != null) r.sprite = sp;

        if (fanRoot != null) Destroy(fanRoot.gameObject);
        fanRoot = null;
        bigFlags.Clear();
        bigFlagBaseY.Clear();
        smallFlags.Clear();
        if (team >= 0) BuildFans(team);
    }

    void BuildFans(int team)
    {
        var t = Teams.All[team];
        fanRoot = new GameObject("TorcidaDoTime").transform;
        fanRoot.SetParent(crowdRoot, false);
        float baseY = BoardBase + BoardH;

        // dois bandeirões com o escudo, um de cada lado do gol
        Texture2D shield = Teams.Shield(team);
        Sprite shieldSprite = shield != null
            ? Sprite.Create(shield, new Rect(0, 0, shield.width, shield.height), new Vector2(0.5f, 0.5f), shield.height)
            : null;
        for (int side = -1; side <= 1; side += 2)
        {
            var flag = new GameObject("Bandeirao").transform;
            flag.SetParent(fanRoot, false);
            float y = baseY + 0.85f;                         // a faixa de torcida visível tem ~1.7 de altura
            flag.localPosition = new Vector3(side * 6.8f, y, 0f);
            MakeSprite("Borda", squareSprite, t.c2, Vector2.zero, new Vector2(3.4f, 1.6f), -89, flag);
            MakeSprite("Pano", squareSprite, t.c1, Vector2.zero, new Vector2(3.2f, 1.4f), -88, flag);
            MakeSprite("Faixa", squareSprite, t.c2, Vector2.zero, new Vector2(3.2f, 0.22f), -88, flag);
            if (shieldSprite != null)
                MakeSprite("Escudo", shieldSprite, Color.white, Vector2.zero, new Vector2(1.25f, 1.25f), -87, flag);
            bigFlags.Add(flag);
            bigFlagBaseY.Add(y);
        }

        // bandeirinhas tremulando
        if ((fanBehaviors & Teams.Bandeiras) != 0)
        {
            for (int i = 0; i < 14; i++)
            {
                float x = -15f + i * 2.3f + Random.Range(-0.4f, 0.4f);
                if (Mathf.Abs(Mathf.Abs(x) - 6.8f) < 2.1f) continue;      // não cobre os bandeirões
                var f = new GameObject("Bandeirinha").transform;
                f.SetParent(fanRoot, false);
                f.localPosition = new Vector3(x, baseY + Random.Range(0.45f, 1.3f), 0f);
                MakeSprite("Mastro", squareSprite, new Color(0.15f, 0.12f, 0.1f), new Vector2(0f, -0.35f), new Vector2(0.05f, 0.9f), -88, f);
                MakeSprite("Pano", squareSprite, (i % 2 == 0) ? t.c1 : t.c2, new Vector2(0.32f, 0f), new Vector2(0.62f, 0.42f), -88, f);
                smallFlags.Add(f);
            }
        }
    }

    void UpdateFans(float dt)
    {
        if (fanTeam < 0) return;
        float tm = Time.time;
        for (int i = 0; i < bigFlags.Count; i++)
        {
            var f = bigFlags[i];
            if (f == null) continue;
            float ph = i * 1.7f;
            // o bandeirão sobe quando a torcida comemora
            f.localPosition = new Vector3(f.localPosition.x, bigFlagBaseY[i] + crowdPulse * 0.25f + Mathf.Sin(tm * 2.2f + ph) * 0.08f, 0f);
            f.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(tm * 1.8f + ph) * 3f);
            f.localScale = new Vector3(1f, 1f + Mathf.Sin(tm * 3.1f + ph) * 0.04f, 1f);
        }
        for (int i = 0; i < smallFlags.Count; i++)
            if (smallFlags[i] != null) smallFlags[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(tm * 6f + i) * 14f);

        if (cam == null) return;
        fanFxTimer -= dt;
        if (fanFxTimer > 0f) return;
        fanFxTimer = 0.25f;
        var tt = Teams.All[fanTeam];
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float halfW = cam.orthographicSize * aspect;
        float baseY = BoardBase + BoardH + 0.4f;
        if ((fanBehaviors & Teams.Sinalizador) != 0)
        {
            Color c = tt.c1; c.a = 0.35f;
            Spawn(new Vector2(Random.Range(-halfW, halfW), baseY + Random.Range(0f, 1f)), new Vector2(Random.Range(-0.2f, 0.2f), 0.7f),
                  c, 0.6f, 2.4f, -0.05f, 0.4f, 0.9f, true, 1f);
        }
        if ((fanBehaviors & Teams.PoDeArroz) != 0 && (crowdPulse > 0.2f || Random.value < 0.3f))
        {
            for (int k = 0; k < 2; k++)
                Spawn(new Vector2(Random.Range(-halfW, halfW), baseY + Random.Range(0f, 2f)), new Vector2(Random.Range(-0.3f, 0.3f), 0.5f),
                      new Color(1f, 1f, 1f, 0.45f), 0.7f, 2.0f, -0.05f, 0.4f, 1.1f, true, 1f);
        }
        if ((fanBehaviors & Teams.PapelPicado) != 0 && (crowdPulse > 0.2f || Random.value < 0.4f))
        {
            float top = cam.transform.position.y + cam.orthographicSize;
            for (int k = 0; k < 3; k++)
                Spawn(new Vector2(Random.Range(-halfW, halfW), top + Random.Range(0f, 1f)), new Vector2(Random.Range(-0.6f, 0.6f), -1.6f),
                      (k % 2 == 0) ? tt.c1 : tt.c2, 0.12f, 3.0f, 0.4f, 0.3f, 0f, false, 1.5f);
        }
    }

    Vector2 WorldToGui(Vector2 w)
    {
        Vector3 sp = cam.WorldToScreenPoint(new Vector3(w.x, w.y, 0f));
        return new Vector2(sp.x / guiScale, (Screen.height - sp.y) / guiScale);
    }

    static float Lum(Color c) { return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b; }

    // faixa da torcida sobre as placas: os gritos do time passando
    void DrawFanBanner(float W)
    {
        if (cam == null || fanTeam < 0) return;
        var t = Teams.All[fanTeam];
        Vector2 a = WorldToGui(new Vector2(0f, BoardBase + BoardH));
        Vector2 b = WorldToGui(new Vector2(0f, BoardBase));
        Rect r = new Rect(0f, a.y, W, b.y - a.y);
        Color bg = t.c1; bg.a = 0.97f;
        FillRect(r, bg);
        FillRect(new Rect(0f, r.y, W, r.height * 0.12f), t.c2);
        FillRect(new Rect(0f, r.yMax - r.height * 0.12f, W, r.height * 0.12f), t.c2);
        Color tc = Lum(t.c1) > 0.55f ? (Lum(t.c2) < 0.45f ? t.c2 : new Color(0.08f, 0.08f, 0.1f)) : (Lum(t.c2) > 0.6f ? t.c2 : Color.white);

        string line = "";
        foreach (var c in Teams.Chants(fanTeam)) line += c + "        ";
        int fs = Mathf.Clamp(Mathf.RoundToInt(r.height * 0.55f), 12, 30);
        float old = textMaxW;
        textMaxW = 0f;
        float segW = Mathf.Max(200f, line.Length * fs * 0.62f);
        float off = (Time.time * 60f) % segW;
        for (float x = -off; x < W; x += segW)
            DrawText(new Rect(x, r.y, segW, r.height), line, fs, tc, TextAnchor.MiddleLeft, 0);
        textMaxW = old;
    }

    string CurrentBoard() { return (matchMode || state == State.MatchIntro || state == State.MatchEnd) ? CampaignBoard : LevelBoards[level]; }

    List<DreamloLeaderboard.Entry> TopOf(string board)
    {
        if (topByBoard.TryGetValue(board, out var l)) return l;
        if (!topRequested.Contains(board) && DreamloLeaderboard.Instance != null)
        {
            topRequested.Add(board);
            DreamloLeaderboard.Instance.GetTop(3, list => { topByBoard[board] = list; topRequested.Remove(board); }, board);
        }
        return null;
    }

    static Dictionary<string, int> LoadCampaignTitles()
    {
        var d = new Dictionary<string, int>();
        foreach (var part in PlayerPrefs.GetString("titulos_campanha", "").Split(','))
        {
            var kv = part.Split('=');
            if (kv.Length == 2 && int.TryParse(kv[1], out int n)) d[kv[0]] = n;
        }
        return d;
    }

    static void AddCampaignTitle(string tag)
    {
        var d = LoadCampaignTitles();
        d[tag] = (d.TryGetValue(tag, out int n) ? n : 0) + 1;
        var parts = new List<string>();
        foreach (var kv in d) parts.Add(kv.Key + "=" + kv.Value);
        PlayerPrefs.SetString("titulos_campanha", string.Join(",", parts));
    }

    // duas placas na parede verde ao lado do gol: títulos do modo (top 3) e os seus títulos
    void DrawWallPlaques(float W, float H)
    {
        if (cam == null) return;
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float halfW = cam.orthographicSize * aspect;
        float inner = GoalW / 2f + PostW + 0.6f, outer = halfW - 0.3f;
        if (outer - inner < 2.6f) return;                       // tela estreita: sem espaço ao lado do gol
        float yTop = BoardBase - 0.3f, yBot = GoalLineY + 0.3f;
        Vector2 lt = WorldToGui(new Vector2(-outer, yTop)), lb = WorldToGui(new Vector2(-inner, yBot));
        Vector2 rt = WorldToGui(new Vector2(inner, yTop)), rb = WorldToGui(new Vector2(outer, yBot));
        Rect left = new Rect(lt.x, lt.y, lb.x - lt.x, lb.y - lt.y);
        Rect right = new Rect(rt.x, rt.y, rb.x - rt.x, rb.y - rt.y);
        if (left.width < 140f) return;

        float old = textMaxW;
        textMaxW = 0f;
        bool camp = CurrentBoard() == CampaignBoard;
        string modeName = camp ? "Campanha" : LevelTitles[level];
        string unit = camp ? "vit." : "gols";

        // ---- títulos do modo ----
        DrawPlaque(left);
        float rowH = Mathf.Min(34f, left.height / 4.4f);
        int fs = Mathf.Clamp(Mathf.RoundToInt(rowH * 0.58f), 11, 20);
        DrawText(new Rect(left.x, left.y + 4f, left.width, rowH), "TÍTULOS DO MODO - " + modeName.ToUpperInvariant(), fs, Gold, TextAnchor.MiddleCenter, 1);
        var top = TopOf(CurrentBoard());
        if (top == null) DrawText(new Rect(left.x, left.y + rowH * 1.6f, left.width, rowH), "carregando...", fs, Color.white, TextAnchor.MiddleCenter, 1);
        else if (top.Count == 0) DrawText(new Rect(left.x, left.y + rowH * 1.6f, left.width, rowH), "ainda sem campeões", fs, Color.white, TextAnchor.MiddleCenter, 1);
        else
        {
            for (int i = 0; i < Mathf.Min(3, top.Count); i++)
            {
                float y = left.y + 6f + rowH * (1.1f + i);
                var e = top[i];
                DrawText(new Rect(left.x + 10f, y, 34f, rowH), (i + 1) + "º", fs, i == 0 ? Gold : Color.white, TextAnchor.MiddleLeft, 1);
                for (int k = 0; k < 3 - i; k++)                    // estrelas: 3, 2 e 1
                    FillDisc(new Vector2(left.x + 46f + k * (fs * 0.75f), y + rowH / 2f), fs * 0.5f, Gold);
                float nx = left.x + 52f + 3 * fs * 0.75f;
                DrawText(new Rect(nx, y, left.xMax - nx - 74f, rowH), e.name, fs, Color.white, TextAnchor.MiddleLeft, 1);
                DrawText(new Rect(left.xMax - 74f, y, 64f, rowH), e.score + " " + unit, fs, Gold, TextAnchor.MiddleRight, 1);
            }
        }

        // ---- seus títulos ----
        DrawPlaque(right);
        DrawText(new Rect(right.x, right.y + 4f, right.width, rowH), "SEUS TÍTULOS", fs, Gold, TextAnchor.MiddleCenter, 1);
        var lines = new List<string>();
        if (camp)
        {
            lines.Add("Recorde: " + bestCampaign + " vitórias");
            var titles = LoadCampaignTitles();
            if (titles.Count == 0) lines.Add("Campeão: ainda não");
            else
            {
                string s2 = "";
                int c = 0;
                foreach (var kv in titles) { if (c++ >= 2) break; s2 += (s2.Length > 0 ? ", " : "") + kv.Key + " x" + kv.Value; }
                lines.Add("Campeão com " + s2);
            }
            lines.Add("Clássicos vencidos: " + PlayerPrefs.GetInt("classicos_vencidos", 0));
        }
        else
        {
            for (int lv = 0; lv < 3; lv++)
                lines.Add("Recorde " + LevelTitles[lv] + ": " + PlayerPrefs.GetInt(BestKey(lv), 0) + " gols");
        }
        for (int i = 0; i < lines.Count; i++)
            DrawText(new Rect(right.x + 12f, right.y + 6f + rowH * (1.1f + i), right.width - 24f, rowH), lines[i], fs, Color.white, TextAnchor.MiddleLeft, 1);
        textMaxW = old;
    }

    void DrawPlaque(Rect r)
    {
        FillRect(r, new Color(0.04f, 0.20f, 0.09f, 0.92f));
        Color edge = new Color(0.73f, 0.46f, 0.09f, 0.95f);
        FillRect(new Rect(r.x, r.y, r.width, 2f), edge);
        FillRect(new Rect(r.x, r.yMax - 2f, r.width, 2f), edge);
        FillRect(new Rect(r.x, r.y, 2f, r.height), edge);
        FillRect(new Rect(r.xMax - 2f, r.y, 2f, r.height), edge);
    }
}
