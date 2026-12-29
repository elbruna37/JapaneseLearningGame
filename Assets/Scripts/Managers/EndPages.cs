using System.Linq;
using TMPro;
using UnityEngine;

// La nota del final de la partida en los tres idiomas de la página derecha
[System.Serializable]
public class EndWords
{
    public string japanese;
    public string romaji;
    public string spanish;
}

// Las dos páginas del final de la partida, perdida o ganada: a la izquierda las estadísticas y a la derecha la nota.
// Los textos se crean por código en las páginas del nivel. HUDManager las enseña y las quita.
public class EndPages
{
    // Todo en unidades del Canvas de la página, que mide 1.387 x 1.936 con el centro en 0
    const float TextWidth = 1.1f;
    const float JapaneseSize = 0.34f;
    const float SpanishSize = 0.2f;
    const float RomajiSize = 0.13f;
    const float RomajiDarken = 0.35f;   // cuánto se oscurece el color de la nota en el romaji
    const int MaxKana = 11;             // tipos de kana fallados que caben; del resto se dice cuántos son

    static readonly Color Ink = new Color(0.11f, 0.153f, 0.2f);

    readonly TextMeshProUGUI title, stats, unlocked;
    readonly TextMeshProUGUI japanese, romaji, spanish;

    public EndPages(Transform leftPage, Transform rightPage, TMP_FontAsset font)
    {
        title = Create("Titulo", leftPage, font, 0.62f, 0.2f, 0.15f, TextAlignmentOptions.Center);
        stats = Create("Estadisticas", leftPage, font, -0.05f, 1.05f, 0.08f, TextAlignmentOptions.TopLeft);
        stats.textWrappingMode = TextWrappingModes.Normal;
        stats.paragraphSpacing = 25f;
        unlocked = Create("Desbloqueado", leftPage, font, -0.75f, 0.2f, 0.11f, TextAlignmentOptions.Center);

        japanese = Create("Japones", rightPage, font, 0.2f, 0.45f, JapaneseSize, TextAlignmentOptions.Center);
        japanese.fontStyle = FontStyles.Bold;
        romaji = Create("Romaji", rightPage, font, -0.06f, 0.2f, RomajiSize, TextAlignmentOptions.Center);
        spanish = Create("Espanol", rightPage, font, -0.27f, 0.3f, SpanishSize, TextAlignmentOptions.Center);
    }

    public void Show(RunSummary run, EndWords words, Color color, bool won)
    {
        title.text = "Estadísticas";
        stats.text = Describe(run, won);
        unlocked.text = won ? "¡Nivel " + (int)CourseLevel.N5 + " desbloqueado!" : "";
        unlocked.color = color;

        japanese.text = words.japanese;
        romaji.text = words.romaji;
        spanish.text = words.spanish;
        japanese.color = spanish.color = color;
        romaji.color = Color.Lerp(color, Color.black, RomajiDarken);

        SetActive(true);
    }

    public void Hide() => SetActive(false);

    static string Describe(RunSummary run, bool won)
    {
        // <pos>: segunda columna
        string text = "Acto: " + run.act + "<pos=50%>Tiempo: " + Clock(run.seconds) + "\n";
        if (run.boss != BossType.None) text += (won ? "Jefe vencido: " : "Jefe: ") + run.boss.DisplayName() + "\n";
        text += "Aciertos: " + (run.hitPercent < 0 ? "-" : run.hitPercent + " %") + "<pos=50%>Mejor racha: " + run.bestStreak + "\n";
        text += "Fallos: " + run.mistakes + "\n";

        if (run.missedKana.Count > 0)
        {
            // <nobr>: que el kana y sus veces no queden en líneas distintas
            text += string.Join("  ", run.missedKana.Take(MaxKana).Select(k => "<nobr>" + k.letter + " x" + k.times + "</nobr>"));
            int rest = run.missedKana.Count - MaxKana;
            if (rest > 0) text += "  <nobr>y " + rest + " más</nobr>";
            text += "\n";
        }
        return text + "Semilla: " + run.seed;
    }

    // 12:05, o 1:02:05 si pasa de una hora
    static string Clock(int seconds)
    {
        System.TimeSpan t = System.TimeSpan.FromSeconds(seconds);
        return t.TotalHours >= 1 ? (int)t.TotalHours + t.ToString(@"\:mm\:ss") : t.ToString(@"m\:ss");
    }

    void SetActive(bool active)
    {
        foreach (TextMeshProUGUI text in new[] { title, stats, unlocked, japanese, romaji, spanish })
            text.gameObject.SetActive(active);
    }

    // Un texto centrado en la página, a la altura 'y'
    static TextMeshProUGUI Create(string name, Transform page, TMP_FontAsset font, float y, float height, float size, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject("Final_" + name, typeof(RectTransform));
        go.SetActive(false);
        go.layer = page.gameObject.layer;
        go.transform.SetParent(page, false);

        RectTransform rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(TextWidth, height);
        rt.anchoredPosition = new Vector2(0f, y);

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = font;
        tmp.fontSize = size;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = Ink;
        tmp.raycastTarget = false;
        return tmp;
    }
}
