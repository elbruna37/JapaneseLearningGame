using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Nivel de parejas: en la página izquierda salen kana de un tipo y en la derecha los mismos kana de otro tipo
// (hiragana, katakana o romaji). Se pulsa una carta y luego otra: si son el mismo kana, pareja hecha.
// Reutiliza los botones de AnswerRows (izquierda) y una copia de AnswerRows en la página derecha.
// Va en un hijo de Tutorial; HUDManager activa este objeto o RandomKana según el nivel elegido.
public class PairsLevel : MonoBehaviour
{
    public enum PairsMode
    {
        Random,           // cada tablero elige dos tipos al azar
        HiraganaKatakana,
        HiraganaRomaji,
        KatakanaRomaji
    }

    [Header("Botones")]
    [SerializeField] private Transform leftContainer;   // AnswerRows de la página izquierda
    [SerializeField] private Transform rightContainer;  // copia de AnswerRows en la página derecha
    // Filas de cada página que se usan (empiezan en 0) y botones de cada fila: 5 filas x 3 botones = 15 por lado
    [SerializeField] private int[] rowsUsed = { 0, 2, 4, 6, 8 };
    [SerializeField] private int buttonsPerRow = 3;

    [Header("Parejas")]
    [SerializeField] private PairsMode mode = PairsMode.Random;

    [Header("Aspecto")]
    [SerializeField] private Color normalColor = Color.black;
    [SerializeField] private Color selectedColor = new Color(0.15f, 0.35f, 0.85f);
    [SerializeField] private Color matchedColor = new Color(0.1f, 0.6f, 0.1f);
    [SerializeField] private Color wrongColor = Color.red;
    [SerializeField] private float selectedScale = 1.15f;   // cuánto crece la carta seleccionada
    [SerializeField] private float matchedAlpha = 0.75f;    // opacidad de las parejas hechas
    [SerializeField] private float wrongShowTime = 0.6f;    // tiempo que se ven en rojo antes de deseleccionarse
    [SerializeField] private float endDelay = 0.8f;         // pausa al completar el tablero antes de pasar página

    class Card
    {
        public Button button;
        public TextMeshProUGUI text;
        public CanvasGroup group;
        public bool isLeft;
        public int cod;
        public bool matched;
    }

    private readonly List<Card> cards = new List<Card>();
    private Card selected;
    private bool busy;          // true mientras se muestra un fallo o se acaba el tablero: no se puede pulsar
    private float baseFontSize; // tamaño normal del texto de los botones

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

        List<Button> leftButtons = ShowButtons(leftContainer);
        List<Button> rightButtons = ShowButtons(rightContainer);
        int pairCount = Mathf.Min(leftButtons.Count, rightButtons.Count);

        // Tipos de cada lado; también se sortea cuál va a la izquierda
        KanaFace faceA, faceB;
        GetFaces(out faceA, out faceB);
        if (Random.value < 0.5f) (faceA, faceB) = (faceB, faceA);

        List<int> kana = PickKana(pairCount);
        pairCount = kana.Count;

        // Cada lado con su propio orden
        List<int> leftOrder = kana.OrderBy(_ => Random.value).ToList();
        List<int> rightOrder = kana.OrderBy(_ => Random.value).ToList();

        for (int i = 0; i < pairCount; i++)
        {
            AddCard(leftButtons[i], true, leftOrder[i], faceA);
            AddCard(rightButtons[i], false, rightOrder[i], faceB);
        }

        // Botones que sobran si hay menos kana que botones
        for (int i = pairCount; i < leftButtons.Count; i++) leftButtons[i].gameObject.SetActive(false);
        for (int i = pairCount; i < rightButtons.Count; i++) rightButtons[i].gameObject.SetActive(false);

        busy = false;
        Debug.Log("Parejas: " + pairCount + " parejas, " + faceA + " - " + faceB);
    }

    // Esconde todos los botones del contenedor y muestra solo los de las filas usadas.
    // Devuelve los botones visibles, en orden.
    List<Button> ShowButtons(Transform container)
    {
        List<Button> visible = new List<Button>();

        for (int r = 0; r < container.childCount; r++)
        {
            Transform row = container.GetChild(r);
            bool rowUsed = rowsUsed.Contains(r);
            row.gameObject.SetActive(true);

            // Por si el test de kana dejó la fila apagada
            CanvasGroup rowGroup = row.GetComponent<CanvasGroup>();
            if (rowGroup != null)
            {
                rowGroup.alpha = 1f;
                rowGroup.interactable = true;
                rowGroup.blocksRaycasts = true;
            }

            for (int b = 0; b < row.childCount; b++)
            {
                Transform child = row.GetChild(b);
                bool show = rowUsed && b < buttonsPerRow;
                child.gameObject.SetActive(show);

                Button btn = child.GetComponent<Button>();
                if (show && btn != null) visible.Add(btn);
            }
        }

        return visible;
    }

    void GetFaces(out KanaFace a, out KanaFace b)
    {
        PairsMode m = mode;
        if (m == PairsMode.Random)
            m = (PairsMode)Random.Range(1, 4);

        switch (m)
        {
            case PairsMode.HiraganaRomaji: a = KanaFace.Hiragana; b = KanaFace.Romaji; break;
            case PairsMode.KatakanaRomaji: a = KanaFace.Katakana; b = KanaFace.Romaji; break;
            default: a = KanaFace.Hiragana; b = KanaFace.Katakana; break;
        }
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

    void AddCard(Button button, bool isLeft, int cod, KanaFace face)
    {
        Card card = new Card
        {
            button = button,
            text = button.GetComponentInChildren<TextMeshProUGUI>(true),
            group = GetGroup(button.gameObject),
            isLeft = isLeft,
            cod = cod
        };

        if (baseFontSize <= 0f && card.text != null) baseFontSize = card.text.fontSize;

        ResetLook(card);
        card.text.text = KanaDatabase.Get(cod, face);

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

        // Sin nada seleccionado: seleccionar
        if (selected == null)
        {
            Select(card);
            return;
        }

        // Volver a pulsar la seleccionada: deseleccionar
        if (selected == card)
        {
            Deselect();
            return;
        }

        // Otra del mismo lado: se cambia la selección (todavía no se ha elegido pareja)
        if (selected.isLeft == card.isLeft)
        {
            Deselect();
            Select(card);
            return;
        }

        // Una de cada lado: comprobar
        Card first = selected;
        selected = null;

        if (first.cod == card.cod)
            Match(first, card);
        else
            StartCoroutine(Wrong(first, card));
    }

    void Select(Card card)
    {
        selected = card;
        card.text.color = selectedColor;
        card.text.fontStyle = FontStyles.Bold;
        card.text.fontSize = baseFontSize * selectedScale;
    }

    void Deselect()
    {
        if (selected != null) ResetLook(selected);
        selected = null;
    }

    void Match(Card a, Card b)
    {
        foreach (Card c in new[] { a, b })
        {
            c.matched = true;
            c.text.color = matchedColor;
            c.text.fontStyle = FontStyles.Bold;
            c.text.fontSize = baseFontSize;
            c.button.interactable = false;
            c.group.alpha = matchedAlpha;
        }

        if (cards.All(c => c.matched))
            StartCoroutine(FinishBoard());
    }

    IEnumerator Wrong(Card a, Card b)
    {
        busy = true;

        GameManager.Instance.life--;
        HUDManager.Instance.UpdateLifeDisplay();

        a.text.color = wrongColor;
        b.text.color = wrongColor;
        a.text.fontStyle = FontStyles.Bold;
        b.text.fontStyle = FontStyles.Bold;

        yield return new WaitForSeconds(wrongShowTime);

        // Si se ha perdido toda la vida, Update se encarga del game over
        if (GameManager.Instance.isGameOver)
            yield break;

        ResetLook(a);
        ResetLook(b);
        busy = false;
    }

    // Tablero completo. De momento no cuenta rondas: se vuelve al selector de nivel.
    IEnumerator FinishBoard()
    {
        busy = true;
        yield return new WaitForSeconds(endDelay);

        if (GameManager.Instance.isGameOver)
            yield break;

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
        card.group.alpha = 1f;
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
        selected = null;
        busy = false;

        if (leftContainer != null) leftContainer.gameObject.SetActive(false);
        if (rightContainer != null) rightContainer.gameObject.SetActive(false);
    }

    static CanvasGroup GetGroup(GameObject go)
    {
        CanvasGroup group = go.GetComponent<CanvasGroup>();
        if (group == null) group = go.AddComponent<CanvasGroup>();
        return group;
    }
}
