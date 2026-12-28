using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

// Repaso en la página izquierda del selector de nivel: los kana con más peso (los que más fallas), de más a menos,
// con su romaji, su peso y un truco para recordarlos. Hiragana y katakana van juntos.
// Si hay menos que filas, se completa con kana del acto que viene, para que haya apuntes desde la primera partida.
// Las filas están hechas en la escena. ShopPage lo esconde con la tienda abierta.
public class KanaNotes : MonoBehaviour
{
    [System.Serializable]
    public class Row
    {
        public TMP_Text kana;
        public TMP_Text romaji;
        public TMP_Text weight;
        public TMP_Text hint;
    }

    [SerializeField] private Row[] rows;
    [SerializeField] private string hintFormat = "Truco: {0}";

    [Header("Colores del peso: 4 y 5, 2 y 3, y 1")]
    [SerializeField] private Color highColor = new Color(0.77f, 0.2f, 0.13f);
    [SerializeField] private Color mediumColor = new Color(0.72f, 0.54f, 0.1f);
    [SerializeField] private Color lowColor = new Color(0.29f, 0.45f, 0.24f);

    private List<(KanaScript script, int kana)> shown;
    private (int run, int act) shownFor;

    // Al llegar a la página y al volver de la tienda. La lista solo cambia con el acto o con la partida
    void OnEnable()
    {
        RunState run = GameManager.Instance.run;
        if (shown == null || shownFor != (run.finishedRuns, run.act))
        {
            shown = Pick(run.act);
            shownFor = (run.finishedRuns, run.act);
        }
        for (int i = 0; i < rows.Length; i++) Write(rows[i], shown[i].script, shown[i].kana);
    }

    List<(KanaScript script, int kana)> Pick(int act)
    {
        List<(KanaScript script, int kana)> result = KanaStats.Heaviest(rows.Length);

        KanaScript script = Random.value < 0.5f ? KanaScript.Hiragana : KanaScript.Katakana;
        result.AddRange(LevelGenerator.KanaForAct(act)
            .Where(k => !result.Contains((script, k)))
            .OrderBy(_ => Random.value).Take(rows.Length - result.Count).OrderBy(k => k)
            .Select(k => (script, k)).ToList());

        // En el acto 1 solo hay 5 vocales: si alguna ya estaba entre las falladas, faltan de la otra escritura
        KanaScript other = script == KanaScript.Hiragana ? KanaScript.Katakana : KanaScript.Hiragana;
        result.AddRange(LevelGenerator.KanaForAct(act)
            .Where(k => !result.Contains((other, k))).Take(rows.Length - result.Count)
            .Select(k => (other, k)).ToList());
        return result;
    }

    void Write(Row row, KanaScript script, int kana)
    {
        int weight = KanaStats.Weight(script, kana);
        row.kana.text = KanaDatabase.Get(kana, script == KanaScript.Hiragana ? KanaFace.Hiragana : KanaFace.Katakana);
        row.romaji.text = KanaDatabase.GetRomaji(kana);
        row.hint.text = string.Format(hintFormat, KanaHints.Get(script, kana));
        row.weight.text = new string('●', weight) + new string('○', KanaStats.MaxWeight - weight) + " " + weight;
        row.weight.color = weight >= 4 ? highColor : weight >= 2 ? mediumColor : lowColor;
    }
}
