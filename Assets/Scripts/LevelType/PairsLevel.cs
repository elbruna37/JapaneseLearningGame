using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Nivel de parejas: se pulsan cartas hasta tener una de cada grupo y, si son el mismo kana, pareja (o trío) hecho.
// Cada acto tiene su número de parejas y su modo (ver 'acts' en el inspector):
//   - Con 2 grupos, cada página es un grupo (p. ej. romaji a la izquierda y kana a la derecha).
//   - Con 3 grupos (hiragana, katakana y romaji), las cartas van mezcladas en las dos páginas.
// Reutiliza los botones de AnswerRows (izquierda) y PairRows, una copia de AnswerRows (derecha).
// Va en un hijo de Tutorial; HUDManager activa este objeto o RandomKana según el nivel elegido.
public class PairsLevel : MonoBehaviour
{
    public enum PairsMode
    {
        RomajiOneKana,     // romaji con hiragana o con katakana (uno de los dos, el mismo en todo el tablero)
        RomajiMixedKana,   // romaji con kana; cada carta de kana es hiragana o katakana al azar
        AllThree,          // tríos hiragana + katakana + romaji, todo mezclado: hay que seleccionar 3
        HiraganaKatakana
    }

    [System.Serializable]
    public class ActSettings
    {
        public int pairs = 10;
        public PairsMode mode = PairsMode.RomajiOneKana;
    }

    [Header("Botones")]
    [SerializeField] private Transform leftContainer;   // AnswerRows de la página izquierda
    [SerializeField] private Transform rightContainer;  // copia de AnswerRows en la página derecha
    // Filas de cada página que se usan (empiezan en 0). Las cartas de cada página se reparten entre ellas
    // a partes iguales, como mucho tantas por fila como botones tiene la fila (5).
    [SerializeField] private int[] rowsUsed = { 0, 2, 4, 6, 8 };

    [Header("Dificultad por acto (acto 1, 2, 3...)")]
    [SerializeField] private ActSettings[] acts =
    {
        new ActSettings { pairs = 10, mode = PairsMode.RomajiOneKana },
        new ActSettings { pairs = 10, mode = PairsMode.RomajiMixedKana },
        new ActSettings { pairs = 15, mode = PairsMode.AllThree },
    };

    [Header("Aspecto")]
    [SerializeField] private Color normalColor = Color.black;
    [SerializeField] private Color selectedColor = new Color(0.15f, 0.35f, 0.85f);
    [SerializeField] private Color matchedColor = new Color(0.1f, 0.6f, 0.1f);
    [SerializeField] private Color wrongColor = Color.red;
    [SerializeField] private float selectedScale = 1.15f;   // cuánto crece la carta seleccionada
    [SerializeField] private float matchedAlpha = 0.75f;    // opacidad de las parejas hechas
    [SerializeField] private float wrongShowTime = 0.5f;    // tiempo que se ve en rojo la carta pulsada antes de mostrar la correcta
    [SerializeField] private float endDelay = 0.8f;         // pausa al completar el tablero antes de pasar página
    [SerializeField] private float rightPageFadeTime = 0.25f; // la página derecha se vacía antes de que la hoja empiece a girar

    class Card
    {
        public Button button;
        public TextMeshProUGUI text;
        public CanvasGroup canvasGroup;
        public int group;   // hay que seleccionar una carta de cada grupo
        public int cod;
        public bool matched;   // ya no se puede pulsar: pareja hecha o perdida por un fallo
    }

    // Carta que hay que colocar: kana, cómo se ve y a qué grupo pertenece
    struct CardSpec
    {
        public int cod;
        public KanaFace face;
        public int group;
    }

    private readonly List<Card> cards = new List<Card>();
    // Área de clic original de cada gráfico que se ha recortado, para dejarla como estaba al limpiar
    private readonly Dictionary<Graphic, Vector4> originalPadding = new Dictionary<Graphic, Vector4>();
    private readonly List<Card> selected = new List<Card>();
    private int groupCount = 2;  // cartas que forman una pareja (2) o un trío (3)
    private bool busy;           // true mientras se muestra un fallo o se acaba el tablero: no se puede pulsar
    private float baseFontSize;  // tamaño normal del texto de los botones

    void Update()
    {
        // Mismo aviso que usa LevelGenerator: la página ya está a la vista y se puede empezar
        if (GameManager.Instance.canPaint)
        {
            GameManager.Instance.canPaint = false;
            BuildBoard();
        }

        if (GameManager.Instance.isGameOver && !GameManager.Instance.isInMenu)
        {
            StopAllCoroutines();
            ClearBoard();
            GameManager.Instance.isInMenu = true;
        }
    }

    // =========================
    // TABLERO
    // =========================

    ActSettings CurrentActSettings()
    {
        if (acts == null || acts.Length == 0)
            return new ActSettings();

        int act = GameManager.Instance.run.act;
        return acts[Mathf.Clamp(act - 1, 0, acts.Length - 1)];
    }

    void BuildBoard()
    {
        if (leftContainer == null || rightContainer == null)
        {
            Debug.LogError("PairsLevel: asigna Left Container (AnswerRows) y Right Container en el inspector.");
            return;
        }

        ClearBoard();

        leftContainer.gameObject.SetActive(true);
        rightContainer.gameObject.SetActive(true);

        ActSettings settings = CurrentActSettings();
        groupCount = settings.mode == PairsMode.AllThree ? 3 : 2;

        // Como mucho caben tantas cartas como botones hay en las filas usadas de las dos páginas
        int capacity = Capacity(leftContainer) + Capacity(rightContainer);
        int pairs = Mathf.Min(settings.pairs, capacity / groupCount);
        if (pairs < settings.pairs)
            Debug.LogWarning("PairsLevel: se piden " + settings.pairs + " parejas pero solo caben " + pairs + ".");

        List<int> kana = PickKana(pairs);

        List<CardSpec> left, right;
        if (groupCount == 2)
            BuildTwoSides(kana, settings.mode, out left, out right);
        else
            BuildMixed(kana, out left, out right);

        PlaceCards(leftContainer, left);
        PlaceCards(rightContainer, right);

        busy = false;
        Debug.Log("Parejas: acto " + GameManager.Instance.run.act + ", " + kana.Count + " x " + groupCount + ", modo " + settings.mode);
    }

    // Una página por grupo: romaji en una y kana en la otra (se sortea cuál va a la izquierda)
    void BuildTwoSides(List<int> kana, PairsMode mode, out List<CardSpec> left, out List<CardSpec> right)
    {
        KanaFace boardKana = Random.value < 0.5f ? KanaFace.Hiragana : KanaFace.Katakana;
        bool romajiLeft = Random.value < 0.5f;

        left = new List<CardSpec>();
        right = new List<CardSpec>();

        foreach (int cod in kana)
        {
            KanaFace faceA, faceB;
            switch (mode)
            {
                case PairsMode.RomajiMixedKana:
                    faceA = KanaFace.Romaji;
                    faceB = Random.value < 0.5f ? KanaFace.Hiragana : KanaFace.Katakana;
                    break;
                case PairsMode.HiraganaKatakana:
                    faceA = KanaFace.Hiragana;
                    faceB = KanaFace.Katakana;
                    break;
                default: // RomajiOneKana
                    faceA = KanaFace.Romaji;
                    faceB = boardKana;
                    break;
            }

            CardSpec a = new CardSpec { cod = cod, face = faceA, group = 0 };
            CardSpec b = new CardSpec { cod = cod, face = faceB, group = 1 };
            (romajiLeft ? left : right).Add(a);
            (romajiLeft ? right : left).Add(b);
        }

        Shuffle(left);
        Shuffle(right);
    }

    // Tríos: hiragana, katakana y romaji de cada kana, todo barajado y repartido entre las dos páginas
    void BuildMixed(List<int> kana, out List<CardSpec> left, out List<CardSpec> right)
    {
        List<CardSpec> all = new List<CardSpec>();
        foreach (int cod in kana)
        {
            all.Add(new CardSpec { cod = cod, face = KanaFace.Hiragana, group = 0 });
            all.Add(new CardSpec { cod = cod, face = KanaFace.Katakana, group = 1 });
            all.Add(new CardSpec { cod = cod, face = KanaFace.Romaji, group = 2 });
        }

        Shuffle(all);

        // Si la izquierda no cabe entera, lo que sobra pasa a la derecha
        int leftCount = Mathf.Min((all.Count + 1) / 2, Capacity(leftContainer));
        left = all.GetRange(0, leftCount);
        right = all.GetRange(leftCount, all.Count - leftCount);
    }

    static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    // Filas usadas que existen en el contenedor
    List<Transform> UsedRows(Transform container)
    {
        List<Transform> result = new List<Transform>();
        foreach (int r in rowsUsed)
            if (r >= 0 && r < container.childCount)
                result.Add(container.GetChild(r));
        return result;
    }

    int Capacity(Transform container) => UsedRows(container).Sum(row => row.childCount);

    // Esconde todos los botones del contenedor y coloca las cartas en las filas usadas,
    // repartidas a partes iguales (p. ej. 10 cartas en 5 filas = 2 por fila; 23 = 5, 5, 5, 4, 4)
    void PlaceCards(Transform container, List<CardSpec> specs)
    {
        for (int r = 0; r < container.childCount; r++)
        {
            Transform row = container.GetChild(r);
            row.gameObject.SetActive(true);

            // Por si el test de kana dejó la fila apagada
            CanvasGroup rowGroup = row.GetComponent<CanvasGroup>();
            if (rowGroup != null)
            {
                rowGroup.alpha = 1f;
                rowGroup.interactable = true;
                rowGroup.blocksRaycasts = true;
            }

            foreach (Transform child in row)
                child.gameObject.SetActive(false);
        }

        List<Transform> rows = UsedRows(container);
        if (rows.Count == 0) return;

        int next = 0;
        int remaining = specs.Count;
        for (int r = 0; r < rows.Count && remaining > 0; r++)
        {
            int rowsLeft = rows.Count - r;
            int inThisRow = Mathf.Min(rows[r].childCount, Mathf.CeilToInt(remaining / (float)rowsLeft));

            for (int b = 0; b < inThisRow; b++)
            {
                Button btn = rows[r].GetChild(b).GetComponent<Button>();
                if (btn == null) continue;

                btn.gameObject.SetActive(true);
                FitClickArea(btn, rows[r]);
                AddCard(btn, specs[next++]);
            }

            remaining -= inThisRow;
        }

        if (remaining > 0)
            Debug.LogWarning("PairsLevel: no caben " + remaining + " cartas en " + container.name);
    }

    // El botón es mucho más grande que su hueco en la fila: su área de clic se sale de la fila e incluso de la página
    // (el último de la izquierda tapaba al primero de la derecha). Se recorta con raycastPadding al hueco de la carta.
    void FitClickArea(Button button, Transform row)
    {
        RectTransform rowRT = (RectTransform)row;
        float slotWidth = rowRT.rect.width / Mathf.Max(1, row.childCount);
        float slotHeight = rowRT.rect.height;

        foreach (Graphic g in button.GetComponentsInChildren<Graphic>(true))
        {
            if (!g.raycastTarget) continue;
            if (!originalPadding.ContainsKey(g)) originalPadding[g] = g.raycastPadding;

            // Escala del gráfico respecto a la fila, para pasar de unidades de la fila a las del gráfico
            Vector3 rel = new Vector3(
                g.transform.lossyScale.x / rowRT.lossyScale.x,
                g.transform.lossyScale.y / rowRT.lossyScale.y, 1f);
            if (rel.x <= 0f || rel.y <= 0f) continue;

            Rect r = g.rectTransform.rect;
            float padX = Mathf.Max(0f, (r.width * rel.x - slotWidth) / 2f) / rel.x;
            float padY = Mathf.Max(0f, (r.height * rel.y - slotHeight) / 2f) / rel.y;

            g.raycastPadding = new Vector4(padX, padY, padX, padY); // izquierda, abajo, derecha, arriba
        }
    }

    void RestoreClickAreas()
    {
        foreach (var entry in originalPadding)
            if (entry.Key != null) entry.Key.raycastPadding = entry.Value;
        originalPadding.Clear();
    }

    // Kana al azar sin repetir romaji (じ y ぢ son los dos "ji": nunca salen juntos, si no habría dos parejas iguales)
    List<int> PickKana(int count)
    {
        List<int> result = new List<int>();
        HashSet<string> usedRomaji = new HashSet<string>();

        foreach (int cod in Enumerable.Range(0, KanaDatabase.Count).OrderBy(_ => Random.value))
        {
            if (result.Count >= count) break;
            if (usedRomaji.Add(KanaDatabase.GetRomaji(cod)))
                result.Add(cod);
        }

        return result;
    }

    void AddCard(Button button, CardSpec spec)
    {
        Card card = new Card
        {
            button = button,
            text = button.GetComponentInChildren<TextMeshProUGUI>(true),
            canvasGroup = GetGroup(button.gameObject),
            group = spec.group,
            cod = spec.cod
        };

        if (baseFontSize <= 0f && card.text != null) baseFontSize = card.text.fontSize;
        if (card.text != null) AllowMoreGlyphs(card.text.font);

        ResetLook(card);
        card.text.text = KanaDatabase.Get(spec.cod, spec.face);

        Image img = button.GetComponent<Image>();
        if (img != null) img.color = Color.white;

        button.interactable = true;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => OnCardClicked(card));

        cards.Add(card);
    }

    // =========================
    // SELECCIÓN
    // =========================

    void OnCardClicked(Card card)
    {
        if (busy || card.matched)
            return;

        // Volver a pulsar una seleccionada: deseleccionar
        if (selected.Contains(card))
        {
            ResetLook(card);
            selected.Remove(card);
            return;
        }

        // Ya había una del mismo grupo: se cambia por esta (todavía no se ha completado la selección)
        Card sameGroup = selected.FirstOrDefault(c => c.group == card.group);
        if (sameGroup != null)
        {
            ResetLook(sameGroup);
            selected.Remove(sameGroup);
        }

        Select(card);

        // En cuanto una carta no es del mismo kana que la primera, fallo (no hace falta completar el trío)
        bool mismatch = selected.Any(c => c.cod != selected[0].cod);
        if (!mismatch && selected.Count < groupCount)
            return;

        List<Card> chosen = new List<Card>(selected);
        selected.Clear();

        if (mismatch)
            StartCoroutine(Wrong(chosen));
        else
            Match(chosen);
    }

    void Select(Card card)
    {
        selected.Add(card);
        card.text.color = selectedColor;
        card.text.fontStyle = FontStyles.Bold;
        card.text.fontSize = baseFontSize * selectedScale;
    }

    void Match(List<Card> chosen)
    {
        foreach (Card c in chosen)
            Resolve(c, matchedColor);

        CheckBoardComplete();
    }

    // Fallo: primero se ven en rojo las cartas pulsadas. Luego las demás vuelven a la normalidad y se pone en rojo
    // la pareja correcta de la primera (o su trío); esas cartas quedan apagadas y fuera del tablero.
    // Se pierde una vida por cada carta de la pareja o trío que faltaba por acertar:
    // en parejas siempre 1; en tríos 2 si falla la segunda y 1 si falla la tercera.
    IEnumerator Wrong(List<Card> chosen)
    {
        busy = true;

        int correct = chosen.Count(c => c.cod == chosen[0].cod);
        GameManager.Instance.RegisterMistake();
        GameManager.Instance.life -= groupCount - correct;
        HUDManager.Instance.UpdateLifeDisplay();

        foreach (Card c in chosen)
        {
            c.text.color = wrongColor;
            c.text.fontStyle = FontStyles.Bold;
        }

        yield return new WaitForSeconds(wrongShowTime);

        // Si se ha perdido toda la vida, Update se encarga del game over
        if (GameManager.Instance.isGameOver)
            yield break;

        Card first = chosen[0];

        foreach (Card c in chosen)
            if (c != first) ResetLook(c);

        foreach (Card c in cards.Where(c => c.cod == first.cod))
            Resolve(c, wrongColor);

        busy = false;
        CheckBoardComplete();
    }

    // Carta fuera de juego: se queda con su color, apagada y sin poder pulsarse
    void Resolve(Card c, Color color)
    {
        c.matched = true;
        c.text.color = color;
        c.text.fontStyle = FontStyles.Bold;
        c.text.fontSize = baseFontSize;
        c.button.interactable = false;
        c.canvasGroup.alpha = matchedAlpha;
    }

    void CheckBoardComplete()
    {
        if (cards.All(c => c.matched))
            StartCoroutine(FinishBoard());
    }

    // Tablero completo: el nivel de parejas cuenta como un acto entero. Se pasa al acto siguiente y se vuelve al selector.
    IEnumerator FinishBoard()
    {
        busy = true;
        yield return new WaitForSeconds(endDelay);

        if (GameManager.Instance.isGameOver)
            yield break;

        // La hoja que gira sale de la página derecha: si las cartas siguen ahí, se ven por encima de la hoja.
        // Se vacía antes de girar; la izquierda se borra cuando la hoja la tapa, como en el test de kana.
        yield return FadeOut(rightContainer, rightPageFadeTime);

        GameManager.Instance.CompleteAct();

        HUDManager.Instance.ShowLevelSelectorAfterAct(ClearBoard);
    }

    // =========================
    // LIMPIEZA
    // =========================

    void ResetLook(Card card)
    {
        card.text.color = normalColor;
        card.text.fontStyle = FontStyles.Normal;
        if (baseFontSize > 0f) card.text.fontSize = baseFontSize;
        card.text.maxVisibleCharacters = 99999;
        card.canvasGroup.alpha = 1f;
    }

    // Deja los botones como los espera LevelGenerator: sin texto, sin colores, escondidos y sin listeners
    void ClearBoard()
    {
        foreach (Card card in cards)
        {
            ResetLook(card);
            card.text.text = "";
            card.button.interactable = true;
            card.button.onClick.RemoveAllListeners();
            card.button.gameObject.SetActive(false);
        }

        cards.Clear();
        selected.Clear();
        RestoreClickAreas();
        busy = false;

        if (leftContainer != null) leftContainer.gameObject.SetActive(false);
        if (rightContainer != null) rightContainer.gameObject.SetActive(false);
    }

    IEnumerator FadeOut(Transform container, float time)
    {
        CanvasGroup group = GetGroup(container.gameObject);
        float start = group.alpha;

        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            group.alpha = Mathf.Lerp(start, 0f, t / time);
            yield return null;
        }

        container.gameObject.SetActive(false);
        group.alpha = 1f;
    }

    // Los kana salen de la fuente de reserva (KleeOne), que es dinámica: va añadiendo cada carácter a su textura
    // la primera vez que se usa. Con una sola textura de 1024 a 90 pt solo caben unos 80 caracteres, y hiragana +
    // katakana son 142: cuando se llena, los que faltan salen como rectángulos. Con varias texturas no se llena.
    private readonly HashSet<TMP_FontAsset> checkedFonts = new HashSet<TMP_FontAsset>();

    void AllowMoreGlyphs(TMP_FontAsset font)
    {
        if (font == null || !checkedFonts.Add(font)) return;

        if (font.atlasPopulationMode == AtlasPopulationMode.Dynamic && !font.isMultiAtlasTexturesEnabled)
            font.isMultiAtlasTexturesEnabled = true;

        if (font.fallbackFontAssetTable != null)
            foreach (TMP_FontAsset fallback in font.fallbackFontAssetTable)
                AllowMoreGlyphs(fallback);
    }

    static CanvasGroup GetGroup(GameObject go)
    {
        CanvasGroup group = go.GetComponent<CanvasGroup>();
        if (group == null) group = go.AddComponent<CanvasGroup>();
        return group;
    }
}
