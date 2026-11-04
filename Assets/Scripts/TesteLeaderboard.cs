using UnityEngine;

public class TesteLeaderboard : MonoBehaviour
{
    void Start()
    {
        DreamloLeaderboard.Instance.SubmitScore("TesteJV", 7, ok =>
        {
            Debug.Log("Enviou? " + ok);
            DreamloLeaderboard.Instance.GetTop(10, lista =>
            {
                foreach (var e in lista)
                    Debug.Log(e.rank + " " + e.name + " " + e.score);
            });
        });
    }
}