using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Las dos páginas del final de la partida, perdida o ganada: a la izquierda las estadísticas y a la derecha la nota,
// en japonés con su furigana y en español. Todo está hecho en la escena (Tutorial, los objetos "Final" de cada página);
// aquí solo se rellenan los datos. HUDManager las enseña y las quita.
public class EndPages : MonoBehaviour
{
    [System.Serializable]
    public class KanaCell
    {
        public GameObject root;
        public TMP_Text letter;
        public TMP_Text times;
    }

    [Header("Página derecha")]
    [SerializeField] private GameObject defeatNote;
    [SerializeField] private GameObject victoryNote;

    [Header("Página izquierda")]
    [SerializeField] private GameObject statsPage;
    [Tooltip("Lo que va del color de la nota: rojo si se suspende y verde si se aprueba")]
    [SerializeField] private Graphic[] tinted;
    [SerializeField] private TMP_Text hitPercent;
    [SerializeField] private TMP_Text act;
    [SerializeField] private TMP_Text time;
    [SerializeField] private TMP_Text bestStreak;
    [SerializeField] private TMP_Text mistakes;
    [SerializeField] private TMP_Text boss;
    [SerializeField] private TMP_Text seed;
    [Tooltip("Solo al ganar")]
    [SerializeField] private GameObject unlocked;

    [Header("Kana fallados")]
    [SerializeField] private TMP_Text kanaTitle;
    [SerializeField] private KanaCell[] kanaCells;
    [Tooltip("Cuántos no caben")]
    [SerializeField] private TMP_Text moreKana;

    public void Show(RunSummary run, Color color, bool won)
    {
        hitPercent.text = run.hitPercent < 0 ? "-" : run.hitPercent + "%";
        act.text = run.act.ToString();
        time.text = Clock(run.seconds);
        bestStreak.text = run.bestStreak.ToString();
        mistakes.text = run.mistakes.ToString();
        boss.text = run.boss == BossType.None ? "" : (won ? "Jefe vencido: " : "Jefe: ") + run.boss.DisplayName();
        seed.text = "Semilla: " + run.seed;

        bool words = run.level != CourseLevel.Tutorial;
        kanaTitle.text = run.missedKana.Count > 0 ? (words ? "Palabras falladas" : "Kana fallados") : words ? "Ninguna palabra fallada" : "Ningún kana fallado";
        for (int i = 0; i < kanaCells.Length; i++)
        {
            bool used = i < run.missedKana.Count;
            kanaCells[i].root.SetActive(used);
            if (!used) continue;
            WriteLetter(kanaCells[i].letter, run.missedKana[i].letter);
            kanaCells[i].times.text = "x" + run.missedKana[i].times;
        }
        int rest = run.missedKana.Count - kanaCells.Length;
        moreKana.text = rest > 0 ? "y " + rest + " más" : "";

        foreach (Graphic graphic in tinted) graphic.color = color;
        unlocked.SetActive(won);
        defeatNote.SetActive(!won);
        victoryNote.SetActive(won);
        statsPage.SetActive(true);
    }

    // Un kana, o una palabra: entonces se encoge hasta que cabe
    private float letterSize;
    void WriteLetter(TMP_Text label, string text)
    {
        if (letterSize <= 0f) letterSize = label.fontSize;
        label.text = text;
        label.fontSize = letterSize;
        float width = label.GetPreferredValues(text, Mathf.Infinity, Mathf.Infinity).x, room = label.rectTransform.sizeDelta.x;
        if (text.Length > 1 && width > room) label.fontSize = letterSize * room / width;
    }

    public void Hide()
    {
        statsPage.SetActive(false);
        defeatNote.SetActive(false);
        victoryNote.SetActive(false);
    }

    // 12:05, o 1:02:05 si pasa de una hora
    static string Clock(int seconds)
    {
        System.TimeSpan t = System.TimeSpan.FromSeconds(seconds);
        return t.TotalHours >= 1 ? (int)t.TotalHours + t.ToString(@"\:mm\:ss") : t.ToString(@"m\:ss");
    }
}
