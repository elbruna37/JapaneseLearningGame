using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Página de repaso: sirve para memorizar sin poder perder vida. Es una página entre actos.
// Primero repasa "lo que ha pasado" (tus kana con más peso, es decir, los que más fallas)
// y después presenta "lo que viene" (los kana nuevos del acto siguiente).
// Todavía sin objetos en la escena ni en el selector: la interfaz llamará a Current, Reveal y Next.
public class ReviewLevel : MonoBehaviour
{
    [SerializeField] private int failedToShow = 5;
    [SerializeField] private int upcomingToShow = 5;

    public class Card
    {
        public int kana;
        public bool upcoming;   // true: kana nuevo que se presenta; false: kana fallado que se repasa
        public bool revealed;
    }

    public KanaScript Script { get; private set; }
    public List<Card> Cards { get; private set; } = new List<Card>();
    public int Index { get; private set; }
    public Card Current => Index < Cards.Count ? Cards[Index] : null;
    public bool IsFinished => Index >= Cards.Count;

    void OnEnable()
    {
        Open(LevelManager.Instance != null ? LevelManager.Instance.currentScript : KanaScript.Hiragana);
    }

    public void Open(KanaScript script)
    {
        Script = script;
        Index = 0;
        Cards = BuildCards(script, GameManager.Instance.run.act, failedToShow, upcomingToShow);
    }

    // Tarjetas del repaso: los kana más fallados de los actos jugados y los nuevos del acto siguiente
    public static List<Card> BuildCards(KanaScript script, int act, int failedCount, int upcomingCount)
    {
        var seen = new HashSet<int>();
        for (int a = 1; a <= act; a++)
            seen.UnionWith(LevelGenerator.KanaForAct(a));

        List<Card> cards = KanaStats.TopWeighted(script, seen, failedCount)
            .Select(k => new Card { kana = k })
            .ToList();

        List<int> upcoming = LevelGenerator.KanaForAct(act + 1)
            .Where(k => !seen.Contains(k))
            .OrderBy(_ => Random.value)
            .Take(upcomingCount)
            .ToList();
        cards.AddRange(upcoming.Select(k => new Card { kana = k, upcoming = true }));

        return cards;
    }

    // Dar la vuelta a la tarjeta: se ve el romaji (y se puede dibujar el kana trazo a trazo)
    public void Reveal()
    {
        if (Current != null) Current.revealed = true;
    }

    public void Next()
    {
        if (!IsFinished) Index++;
        if (IsFinished) Finish();
    }

    // Al acabar: se pasa página y vuelve el selector, sin avanzar de acto ni tocar la vida
    void Finish()
    {
        HUDManager.Instance.ShowLevelSelectorAfterAct(null);
    }
}
