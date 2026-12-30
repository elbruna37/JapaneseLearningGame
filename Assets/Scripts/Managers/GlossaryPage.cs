using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Los apartados del glosario, en el mismo orden que sus botones del menú
public enum GlossarySection { Kana, Vocabulary, Rules, Bookmarks, Levels }

// Las páginas del glosario. HUDManager las abre desde el menú y las cierra con el botón Volver.
// En Kanas: a la izquierda, los hiragana, los katakana o los kanji en orden, con ? en los que aún no han salido en el juego
// (KanaStats.IsSeen); a la derecha se dibuja el que se pulse, trazo a trazo como en los tests.
// Los demás apartados todavía están vacíos.
public class GlossaryPage : MonoBehaviour
{
    // Lo que hay en cada casilla. Los espacios son huecos: a la izquierda los básicos y a la derecha los que llevan tenten o maru
    const int Columns = 10;
    const string HiraganaTable =
        "あいうえお     " +
        "かきくけこがぎぐげご" +
        "さしすせそざじずぜぞ" +
        "たちつてとだぢづでど" +
        "なにぬねの     " +
        "はひふへほばびぶべぼ" +
        "まみむめもぱぴぷぺぽ" +
        "や ゆ よ     " +
        "らりるれろ     " +
        "わ   を     " +
        "ん";

    [Header("Apartados")]
    [SerializeField] private GameObject[] kanaRoots;       // lo de Kanas en cada página
    [SerializeField] private TMP_Text emptyTitle;          // el título de los apartados que aún no tienen nada
    [SerializeField] private string[] sectionNames = { "Kanas", "Vocabulario", "Reglas lingüísticas", "Marcapáginas", "Niveles" };

    [Header("Página izquierda")]
    [Tooltip("Hiragana, katakana y kanji")]
    [SerializeField] private Button[] tabs;
    [Tooltip("Una casilla de muestra: las demás se copian de ella. Su sitio es el de la primera")]
    [SerializeField] private Button cell;
    [SerializeField] private Vector2 cellStep = new Vector2(0.118f, 0.135f);
    [Tooltip("Separación entre los básicos y los que llevan tenten o maru")]
    [SerializeField] private float blockGap = 0.06f;
    [SerializeField] private float kanjiRowStep = 0.16f;
    [SerializeField] private TMP_Text counter;
    [SerializeField] private string counterFormat = "Vistos: {0} de {1}";

    [Header("Página derecha")]
    [SerializeField] private Image[] strokes;
    [SerializeField] private Image tenten;
    [SerializeField] private Image maru;
    [Tooltip("El kanji, escrito entero: todavía no hay trazos de los kanji")]
    [SerializeField] private TMP_Text kanjiText;
    [SerializeField] private TMP_Text reading;
    [SerializeField] private TMP_Text hint;
    [SerializeField] private string emptyHint = "Pulsa uno para ver cómo se escribe";
    [SerializeField] private float strokeTime = 0.25f;
    [SerializeField] private float pauseBetweenStrokes = 0.25f;

    [Header("Colores")]
    [SerializeField] private Color inkColor = new Color(0.11f, 0.153f, 0.2f);
    [SerializeField] private Color selectedColor = new Color(0.153f, 0.42f, 0.62f);
    [SerializeField] private Color unknownColor = new Color(0.11f, 0.153f, 0.2f, 0.35f);

    private readonly List<Button> cells = new List<Button>();
    private Button selected;

    void Awake()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            int tab = i;
            tabs[i].onClick.AddListener(() => ShowTab(tab));
        }
        cell.gameObject.SetActive(false);
    }

    public void Open(GlossarySection section)
    {
        gameObject.SetActive(true);
        bool kana = section == GlossarySection.Kana;
        foreach (GameObject root in kanaRoots) root.SetActive(kana);
        emptyTitle.gameObject.SetActive(!kana);
        if (kana) ShowTab(0);
        else emptyTitle.text = sectionNames[(int)section];
    }

    public void Close()
    {
        StopAllCoroutines();
        gameObject.SetActive(false);
    }

    void ShowTab(int tab)
    {
        for (int i = 0; i < tabs.Length; i++) Paint(tabs[i], i == tab ? selectedColor : inkColor);
        ClearDrawing();
        hint.text = emptyHint;

        // Casillas nuevas cada vez: si se cambia la letra de una, TextMeshPro le puede dejar el color de la anterior
        foreach (Button old in cells) Destroy(old.gameObject);
        cells.Clear();

        int seen = 0;
        if (tab < 2)
        {
            KanaScript script = tab == 0 ? KanaScript.Hiragana : KanaScript.Katakana;
            for (int i = 0; i < HiraganaTable.Length; i++)
            {
                if (!KanaDatabase.TryFind(HiraganaTable[i], out _, out int kana)) continue;
                int column = i % Columns;
                Vector2 place = new Vector2(column * cellStep.x + (column >= Columns / 2 ? blockGap : 0f), -(i / Columns) * cellStep.y);
                string letter = KanaDatabase.Get(kana, script == KanaScript.Hiragana ? KanaFace.Hiragana : KanaFace.Katakana);
                bool known = KanaStats.IsSeen(script, kana);
                if (known) seen++;
                AddCell(place, known ? letter : null, () => Draw(script, kana));
            }
        }
        else
        {
            for (int i = 0; i < KanjiDatabase.All.Length; i++)
            {
                Kanji kanji = KanjiDatabase.All[i];
                float step = cellStep.x + blockGap / (Columns - 1);   // el mismo ancho que los kana
                bool known = KanaStats.IsSeen(kanji.letter[0]);
                if (known) seen++;
                AddCell(new Vector2(i % Columns * step, -(i / Columns) * kanjiRowStep), known ? kanji.letter : null, () => Draw(kanji));
            }
        }
        counter.text = string.Format(counterFormat, seen, cells.Count);
    }

    // Escribe una casilla. Con 'letter' null todavía no se ha visto: lleva un ? y no se puede pulsar
    void AddCell(Vector2 place, string letter, System.Action draw)
    {
        Button button = Instantiate(cell, cell.transform.parent);
        cells.Add(button);
        ((RectTransform)button.transform).anchoredPosition = ((RectTransform)cell.transform).anchoredPosition + place;
        button.GetComponent<TMP_Text>().text = letter ?? "?";
        button.interactable = letter != null;
        button.onClick.AddListener(() =>
        {
            ClearDrawing();
            selected = button;
            Paint(button, selectedColor);
            draw();
        });
        Paint(button, inkColor);
        button.gameObject.SetActive(true);
    }

    void Draw(KanaScript script, int kana)
    {
        reading.text = KanaDatabase.GetRomaji(kana);
        hint.text = KanaHints.Get(script, kana);
        StartCoroutine(KanaStrokes.Draw(script, kana, strokes, tenten, maru, strokeTime, pauseBetweenStrokes));
    }

    void Draw(Kanji kanji)
    {
        kanjiText.text = kanji.letter;
        reading.text = kanji.meaning;
        hint.text = kanji.kun == "" ? kanji.on : kanji.on == "" ? kanji.kun : kanji.on + "   " + kanji.kun;
    }

    // Deja la página derecha en blanco y ninguna casilla elegida
    void ClearDrawing()
    {
        StopAllCoroutines();
        foreach (Image stroke in strokes) stroke.fillAmount = 0f;
        tenten.fillAmount = maru.fillAmount = 0f;
        kanjiText.text = reading.text = hint.text = "";
        if (selected != null) Paint(selected, inkColor);
        selected = null;
    }

    // El texto es blanco y el botón lo tiñe
    void Paint(Button button, Color color)
    {
        ColorBlock colors = button.colors;
        colors.normalColor = colors.selectedColor = color;
        colors.highlightedColor = colors.pressedColor = selectedColor;
        colors.disabledColor = unknownColor;
        button.colors = colors;
    }
}
