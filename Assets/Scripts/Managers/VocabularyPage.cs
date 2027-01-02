using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// El apartado Vocabulario del glosario. Lo abre y lo cierra GlossaryPage.
// A la izquierda, las palabras de un nivel por temas, con ? en las que aún no han salido en el juego (KanaStats.IsWordSeen).
// Las que no caben siguen en otra hoja, con las flechas de abajo. A la derecha, la palabra que se pulse: sus letras con el romaji
// debajo, cómo se escribe con kanji si los tiene, qué significa y un truco para recordarla.
public class VocabularyPage : MonoBehaviour
{
    [SerializeField] private GameObject[] roots;   // lo de Vocabulario en cada página

    [Header("Página izquierda")]
    [Tooltip("Nivel 1, Nivel 2 y Nivel 3")]
    [SerializeField] private Button[] tabs;
    [SerializeField] private TMP_Text themeName;
    [Tooltip("Cuántas se han visto de todo el nivel")]
    [SerializeField] private TMP_Text counter;
    [Tooltip("Lo que se lee en un nivel que aún no tiene palabras")]
    [SerializeField] private GameObject emptyMessage;
    [Tooltip("Una casilla de muestra: las demás se copian de ella. Su sitio es el de la primera")]
    [SerializeField] private Button cell;
    [SerializeField] private Sprite cellSprite;
    [SerializeField] private Sprite selectedSprite;
    [Tooltip("La de las que aún no se han visto")]
    [SerializeField] private Sprite hiddenSprite;
    [SerializeField] private int columns = 4;
    [SerializeField] private int rows = 12;
    [SerializeField] private Vector2 cellStep = new Vector2(0.292f, 0.108f);
    [Tooltip("Lo que baja la primera fila de un tema desde la última del anterior, con el nombre en medio")]
    [SerializeField] private float themeStep = 0.24f;
    [Tooltip("Con más letras que estas, la palabra se parte en dos líneas y se escribe con el tamaño pequeño")]
    [SerializeField] private int maxLettersInLine = 7;
    [SerializeField] private float cellFontSize = 0.07f;
    [SerializeField] private float twoLinesFontSize = 0.046f;
    [SerializeField] private Button previous;
    [SerializeField] private Button next;
    [SerializeField] private TMP_Text pageNumber;

    [Header("Página derecha")]
    [Tooltip("Una letra de muestra, en su cuadro: las demás se copian de ella")]
    [SerializeField] private RectTransform letter;
    [Tooltip("El romaji de una sílaba, de muestra")]
    [SerializeField] private TMP_Text romaji;
    [SerializeField] private float letterSize = 0.32f;
    [Tooltip("Si la palabra no cabe en el ancho, las letras se encogen")]
    [SerializeField] private float maxWidth = 1.1f;
    [Tooltip("Altura de las letras cuando debajo va el kanji y cuando no")]
    [SerializeField] private float heightWithKanji = 0.6f;
    [SerializeField] private float heightAlone = 0.36f;
    [SerializeField] private float romajiGap = 0.06f;
    [SerializeField] private float romajiFontSize = 0.1f;
    [SerializeField] private TMP_Text kanji;
    [SerializeField] private float kanjiFontSize = 0.34f;
    [SerializeField] private TMP_Text meaning;
    [SerializeField] private float meaningFontSize = 0.16f;
    [Tooltip("La nota de abajo, con el truco")]
    [SerializeField] private GameObject note;
    [SerializeField] private TMP_Text hintTitle;
    [SerializeField] private TMP_Text hint;
    [SerializeField] private float hintFontSize = 0.072f;
    [SerializeField] private string hintName = "Truco";
    [SerializeField] private string emptyHint = "Pulsa una palabra para ver cómo se lee";

    [Header("Colores")]
    [SerializeField] private Color inkColor = new Color(0.11f, 0.153f, 0.2f);
    [SerializeField] private Color selectedColor = new Color(0.153f, 0.42f, 0.62f);
    [SerializeField] private Color unknownColor = new Color(0.11f, 0.153f, 0.2f, 0.35f);
    [SerializeField] private Color frameColor = new Color(0.11f, 0.153f, 0.2f, 0.6f);

    // Un tema en una hoja. 'top' es lo que baja desde el sitio de la primera casilla
    class Section
    {
        public string theme;
        public List<Vocabulary.Word> words;
        public float top;
    }

    private readonly List<List<Section>> pages = new List<List<Section>>();
    private readonly List<GameObject> cells = new List<GameObject>();   // las casillas y los nombres de los temas, menos el primero
    private readonly List<GameObject> drawn = new List<GameObject>();   // las letras y el romaji de la página derecha
    private int page;
    private Button selected;

    void Awake()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            int level = i + 1;
            tabs[i].onClick.AddListener(() => ShowLevel(level));
        }
        previous.onClick.AddListener(() => Turn(-1));
        next.onClick.AddListener(() => Turn(1));
        cell.gameObject.SetActive(false);
        letter.gameObject.SetActive(false);
        romaji.gameObject.SetActive(false);
    }

    public void Open()
    {
        foreach (GameObject root in roots) root.SetActive(true);
        ShowLevel(1);
    }

    public void Close()
    {
        foreach (GameObject root in roots) root.SetActive(false);
    }

    void ShowLevel(int level)
    {
        for (int i = 0; i < tabs.Length; i++) Paint(tabs[i], i == level - 1 ? selectedColor : inkColor);

        // En cada hoja van los temas que quepan enteros. El que no cabe empieza en la siguiente
        pages.Clear();
        int size = columns * rows, seen = 0, total = 0;
        float room = (rows - 1) * cellStep.y, end = 0f;   // hasta dónde se puede bajar y por dónde va la hoja
        foreach (Vocabulary.Theme theme in Vocabulary.Level(level))
        {
            for (int i = 0; i < theme.words.Count; i += size)
            {
                var section = new Section { theme = theme.name, words = theme.words.Skip(i).Take(size).ToList(), top = end + themeStep };
                float height = (section.words.Count - 1) / columns * cellStep.y;
                if (pages.Count == 0 || section.top + height > room + 0.001f)
                {
                    pages.Add(new List<Section>());
                    section.top = 0f;
                }
                pages[pages.Count - 1].Add(section);
                end = section.top + height;
            }
            seen += theme.words.Count(w => KanaStats.IsWordSeen(w.key));
            total += theme.words.Count;
        }
        counter.text = total > 0 ? seen + "/" + total + " vistas" : "";
        emptyMessage.SetActive(total == 0);
        ShowPage(0);
    }

    // Pasa la hoja y escribe las palabras siguientes o las anteriores
    void Turn(int step)
    {
        int target = page + step;
        if (AnimatorController.Instance.IsTurningPages || target < 0 || target >= pages.Count) return;
        if (step > 0) AnimatorController.Instance.NextRound(TipoDePagina.Blanca, TipoDePagina.Blanca, () => ShowPage(target));
        else AnimatorController.Instance.PreviousPage(TipoDePagina.Blanca, TipoDePagina.Blanca, () => ShowPage(target));
    }

    void ShowPage(int index)
    {
        page = index;
        ClearWord();
        foreach (GameObject old in cells) Destroy(old);
        cells.Clear();

        bool any = pages.Count > 0;
        note.SetActive(any);
        SetHint(any ? emptyHint : "");
        themeName.text = any ? pages[page][0].theme : "";
        pageNumber.text = any ? (page + 1) + "/" + pages.Count : "";
        previous.gameObject.SetActive(page > 0);
        next.gameObject.SetActive(page < pages.Count - 1);
        if (!any) return;

        foreach (Section section in pages[page])
        {
            if (section.top > 0f) AddThemeName(section);
            for (int i = 0; i < section.words.Count; i++)
                AddCell(section.words[i], new Vector2(i % columns * cellStep.x, -section.top - i / columns * cellStep.y));
        }
    }

    // El nombre de los temas que no son el primero de la hoja, encima de sus casillas
    void AddThemeName(Section section)
    {
        TMP_Text label = Instantiate(themeName, themeName.transform.parent);
        cells.Add(label.gameObject);
        label.rectTransform.anchoredPosition += Vector2.down * section.top;
        label.text = section.theme;
    }

    // Escribe una casilla. Si la palabra todavía no se ha visto lleva un ? y no se puede pulsar
    void AddCell(Vocabulary.Word word, Vector2 place)
    {
        Button button = Instantiate(cell, cell.transform.parent);
        cells.Add(button.gameObject);
        ((RectTransform)button.transform).anchoredPosition = ((RectTransform)cell.transform).anchoredPosition + place;
        button.interactable = KanaStats.IsWordSeen(word.key);
        TMP_Text label = Label(button);
        bool twoLines = button.interactable && word.kana.Length > maxLettersInLine;
        label.text = !button.interactable ? "?" : twoLines ? InTwoLines(word.kana) : word.kana;
        button.onClick.AddListener(() =>
        {
            ClearWord();
            selected = button;
            PaintCell(button);
            Write(word);
        });
        PaintCell(button);
        button.gameObject.SetActive(true);
        FitWidth(label, twoLines ? twoLinesFontSize : cellFontSize);
    }

    // Parte la palabra por la mitad, sin dejar una letra pequeña (ゃ, っ) al empezar la segunda línea
    static string InTwoLines(string word)
    {
        int half = word.Length / 2;
        while (half < word.Length - 1 && "ぁぃぅぇぉっゃゅょァィゥェォッャュョー".IndexOf(word[half]) >= 0) half++;
        return word.Insert(half, "\n");
    }

    static TMP_Text Label(Button button) => button.GetComponentInChildren<TMP_Text>(true);

    void PaintCell(Button button)
    {
        bool known = button.interactable, chosen = button == selected;
        button.image.sprite = !known ? hiddenSprite : chosen ? selectedSprite : cellSprite;
        Label(button).color = !known ? unknownColor : chosen ? selectedColor : inkColor;
        Paint(button, chosen ? selectedColor : frameColor);
    }

    // La página derecha
    void Write(Vocabulary.Word word)
    {
        float size = Mathf.Min(letterSize, maxWidth / word.kana.Length);
        float height = word.kanji == "" ? heightAlone : heightWithKanji;
        float Place(float index) => (index - (word.kana.Length - 1) / 2f) * size;

        for (int i = 0; i < word.kana.Length; i++)
        {
            RectTransform box = Instantiate(letter, letter.parent);
            drawn.Add(box.gameObject);
            box.localScale = Vector3.one * (size / letterSize);
            box.anchoredPosition = new Vector2(Place(i), height);
            box.GetComponentInChildren<TMP_Text>(true).text = word.kana[i].ToString();
            box.gameObject.SetActive(true);
        }

        var labels = new List<TMP_Text>();
        foreach (KanaRomaji.Syllable syllable in KanaRomaji.Split(word.kana, word.romaji))
        {
            TMP_Text label = Instantiate(romaji, romaji.transform.parent);
            drawn.Add(label.gameObject);
            label.rectTransform.anchoredPosition = new Vector2(Place(syllable.start + (syllable.length - 1) / 2f), height - size / 2f - romajiGap);
            label.rectTransform.sizeDelta = new Vector2(size * syllable.length * 0.9f, label.rectTransform.sizeDelta.y);
            label.text = syllable.romaji;
            label.gameObject.SetActive(true);
            FitWidth(label, romajiFontSize);
            labels.Add(label);
        }
        // Todo el romaji de la palabra, del mismo tamaño
        float smallest = labels.Min(l => l.fontSize);
        foreach (TMP_Text label in labels) label.fontSize = smallest;

        kanji.text = word.kanji;
        FitWidth(kanji, kanjiFontSize);
        meaning.text = word.meaning;
        FitWidth(meaning, meaningFontSize);
        hintTitle.text = hintName;
        SetHint(word.hint);
    }

    // Los textos se ajustan aquí: el Auto Size de TextMeshPro va en saltos de 0,05, demasiado grandes para estas páginas.
    // El texto tiene que estar activo: antes de eso no se puede medir
    static void FitWidth(TMP_Text label, float size)
    {
        label.fontSize = size;
        float width = label.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity).x, room = label.rectTransform.sizeDelta.x;
        if (width > room) label.fontSize = size * room / width;
    }

    // El truco puede ocupar varias líneas: se encoge hasta que cabe en la nota
    void SetHint(string text)
    {
        Vector2 room = hint.rectTransform.sizeDelta;
        hint.text = text;
        hint.fontSize = hintFontSize;
        while (hint.fontSize > hintFontSize / 2f && hint.GetPreferredValues(text, room.x, Mathf.Infinity).y > room.y) hint.fontSize *= 0.95f;
    }

    // Deja la página derecha en blanco y ninguna casilla elegida
    void ClearWord()
    {
        foreach (GameObject old in drawn) Destroy(old);
        drawn.Clear();
        kanji.text = meaning.text = hintTitle.text = hint.text = "";
        Button last = selected;
        selected = null;
        if (last != null) PaintCell(last);
    }

    // El texto de los botones de arriba y el recuadro de las casillas son blancos, y el botón los tiñe
    void Paint(Button button, Color color)
    {
        ColorBlock colors = button.colors;
        colors.normalColor = colors.selectedColor = color;
        colors.highlightedColor = colors.pressedColor = selectedColor;
        colors.disabledColor = unknownColor;
        button.colors = colors;
    }
}
