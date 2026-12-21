using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

// Cliente do ranking.
// O nome da classe continua "DreamloLeaderboard" para o objeto da cena não perder a referência,
// mas agora o jogo conversa com o nosso servidor (Cloudflare Worker + banco D1), não mais com o dreamlo.
// Nenhum segredo fica no jogo: a proteção é feita no servidor com um "bilhete" por partida.
public class DreamloLeaderboard : MonoBehaviour
{
    [SerializeField] string serverUrl = "https://purple-bird-4ab0.jvam-1234mello.workers.dev";

    // quadros aceitos pelo servidor: dificil, medio, facil, campanha
    public const string DefaultBoard = "dificil";

    public static DreamloLeaderboard Instance { get; private set; }

    public struct Entry
    {
        public int rank;
        public string name;
        public int score;
    }

    readonly Dictionary<string, string> tickets = new Dictionary<string, string>();   // bilhete da partida atual, por quadro
    int startsInFlight;

    void Awake()
    {
        Instance = this;
    }

    string Url(string path)
    {
        return serverUrl.TrimEnd('/') + path;
    }

    // Nome não pode ter '*' nem '|' e fica limitado a 15 caracteres
    static string Clean(string s)
    {
        s = (s ?? "").Replace("*", "").Replace("|", "").Trim();
        if (s.Length == 0) s = "Anonimo";
        return s.Length > 15 ? s.Substring(0, 15) : s;
    }

    // Chame no começo de cada partida: pede ao servidor o bilhete que vale para esta partida.
    public void BeginRun(string board = DefaultBoard)
    {
        StartCoroutine(StartRoutine(board));
    }

    IEnumerator StartRoutine(string board)
    {
        tickets.Remove(board);
        startsInFlight++;
        using (var req = UnityWebRequest.Get(Url("/v1/start?board=" + UnityWebRequest.EscapeURL(board))))
        {
            yield return req.SendWebRequest();
            string t = req.downloadHandler != null ? req.downloadHandler.text.Trim() : "";
            if (req.result == UnityWebRequest.Result.Success && t.Length > 0 && !t.StartsWith("ERR")) tickets[board] = t;
            else Debug.LogWarning("Ranking: não consegui o bilhete da partida: " + req.error + " " + t);
        }
        startsInFlight--;
    }

    public void SubmitScore(string playerName, int score, Action<bool> onDone = null, string board = DefaultBoard)
    {
        StartCoroutine(SubmitRoutine(playerName, score, board, onDone));
    }

    IEnumerator SubmitRoutine(string playerName, int score, string board, Action<bool> onDone)
    {
        while (startsInFlight > 0) yield return null;   // o bilhete ainda está a caminho (raro)

        if (!tickets.TryGetValue(board, out string ticket))
        {
            Debug.LogWarning("Ranking: sem bilhete para este quadro.");
            onDone?.Invoke(false);
            yield break;
        }
        tickets.Remove(board);                           // cada bilhete vale uma vez só

        var form = new WWWForm();
        form.AddField("board", board);
        form.AddField("name", Clean(playerName));
        form.AddField("score", score);
        form.AddField("token", ticket);

        using (var req = UnityWebRequest.Post(Url("/v1/score"), form))
        {
            yield return req.SendWebRequest();
            string t = req.downloadHandler != null ? req.downloadHandler.text.Trim() : "";
            bool ok = req.result == UnityWebRequest.Result.Success && t == "OK";
            if (!ok) Debug.LogWarning("Ranking: envio falhou: " + req.error + " " + t);
            onDone?.Invoke(ok);
        }
    }

    public void GetTop(int count, Action<List<Entry>> onDone, string board = DefaultBoard)
    {
        StartCoroutine(GetRoutine(count, board, onDone));
    }

    IEnumerator GetRoutine(int count, string board, Action<List<Entry>> onDone)
    {
        string url = Url("/v1/top?board=" + UnityWebRequest.EscapeURL(board) + "&n=" + count);
        using (var req = UnityWebRequest.Get(url))
        {
            yield return req.SendWebRequest();
            var list = new List<Entry>();
            if (req.result == UnityWebRequest.Result.Success)
            {
                // Formato por linha: nome|pontos|0||data|posição  (nome codificado como URL)
                string[] lines = req.downloadHandler.text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < lines.Length; i++)
                {
                    string[] p = lines[i].Split('|');
                    if (p.Length < 2) continue;
                    int.TryParse(p[1], out int sc);
                    list.Add(new Entry { rank = list.Count + 1, name = UnityWebRequest.UnEscapeURL(p[0]), score = sc });
                }
            }
            else Debug.LogWarning("Ranking: leitura falhou: " + req.error);
            onDone?.Invoke(list);
        }
    }
}
