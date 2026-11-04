using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

public class DreamloLeaderboard : MonoBehaviour
{
    [Header("Códigos do dreamlo (mantenha o repositório privado)")]
    [SerializeField] string privateCode;
    [SerializeField] string publicCode;

    // Troque para "https://" se o dreamlo liberar SSL (WebGL no itch.io precisa)
    [SerializeField] string baseUrl = "http://dreamlo.com/lb/";

    public static DreamloLeaderboard Instance { get; private set; }

    public struct Entry
    {
        public int rank;
        public string name;
        public int score;
    }

    void Awake()
    {
        Instance = this;
    }

    // Nome não pode ter '*' nem '|' e fica limitado a 15 caracteres
    static string Clean(string s)
    {
        s = (s ?? "").Replace("*", "").Replace("|", "").Trim();
        if (s.Length == 0) s = "Anonimo";
        return s.Length > 15 ? s.Substring(0, 15) : s;
    }

    public void SubmitScore(string playerName, int score, Action<bool> onDone = null)
    {
        StartCoroutine(SubmitRoutine(playerName, score, onDone));
    }

    IEnumerator SubmitRoutine(string playerName, int score, Action<bool> onDone)
    {
        string url = baseUrl + privateCode + "/add/" +
                     UnityWebRequest.EscapeURL(Clean(playerName)) + "/" + score;
        using (var req = UnityWebRequest.Get(url))
        {
            yield return req.SendWebRequest();
            bool ok = req.result == UnityWebRequest.Result.Success && req.downloadHandler.text.Trim() == "OK";
            if (!ok) Debug.LogWarning("Dreamlo submit falhou: " + req.error + " " + req.downloadHandler.text);
            onDone?.Invoke(ok);
        }
    }

    public void GetTop(int count, Action<List<Entry>> onDone)
    {
        StartCoroutine(GetRoutine(count, onDone));
    }

    IEnumerator GetRoutine(int count, Action<List<Entry>> onDone)
    {
        string url = baseUrl + publicCode + "/pipe/" + count;
        using (var req = UnityWebRequest.Get(url))
        {
            yield return req.SendWebRequest();
            var list = new List<Entry>();
            if (req.result == UnityWebRequest.Result.Success)
            {
                // Formato por linha: nome|pontos|segundos|texto|data|posição
                string[] lines = req.downloadHandler.text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < lines.Length; i++)
                {
                    string[] p = lines[i].Split('|');
                    if (p.Length < 2) continue;
                    int.TryParse(p[1], out int sc);
                    list.Add(new Entry { rank = i + 1, name = UnityWebRequest.UnEscapeURL(p[0]), score = sc });
                }
            }
            else Debug.LogWarning("Dreamlo get falhou: " + req.error);
            onDone?.Invoke(list);
        }
    }
}