using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Repaso "Descubrir el patrón": en la página izquierda hay 4 palabras con un kana en común y hay que rodearlo.
// Los descubiertos se quedan en la página derecha con su romaji y su truco. Son varios tableros, cada vez más difíciles.
// Prepara para lo que viene: en el tutorial, los kana del acto siguiente, en hiragana o katakana según elija el jugador;
// en el nivel 1, sus palabras.
// Va entre un acto y el siguiente: no cuenta como acto (menos en el acto 0, que es solo este nivel), no se pierde vida y los pesos de los kana no cambian. Por eso tampoco es
// un nivel para los marcapáginas (no llama a BookmarkPlay).
// Entre tableros no se pasa la hoja: las palabras se desvanecen y se escriben las nuevas.
// Va en un hijo de Tutorial; HUDManager lo activa al entrar en el nivel.
public class PatternLevel : MonoBehaviour
{
    // Un hueco de la página derecha
    [System.Serializable]
    public class Slot
    {
        public TextMeshProUGUI kana;
        public TextMeshProUGUI romaji;
        public TextMeshProUGUI hint;
    }

    [SerializeField] private PatternKind[] boards =
        { PatternKind.OneKana, PatternKind.TwoKana, PatternKind.SimilarKana, PatternKind.OneKana };

    [Header("Páginas")]
    [Tooltip("Lo que se enseña y se esconde en cada página")]
    [SerializeField] private GameObject[] pageRoots;
    [SerializeField] private PatternWordView[] words;
    [Tooltip("Un hueco por kana que hay que descubrir entre todos los tableros")]
    [SerializeField] private Slot[] slots;
    [SerializeField] private TextMeshProUGUI messageText;

    [Header("Fallo")]
    [Tooltip("El círculo que se dibuja al fallar, dentro de la zona que borra la goma")]
    [SerializeField] private Image wrongCircle;
    [SerializeField] private KanaEraseMask wrongArea;
    [SerializeField] private DeskEraser deskEraser;

    [Header("Ritmo")]
    [SerializeField] private float writeTime = 0.35f;
    [SerializeField] private float writeDelay = 0.15f;   // entre palabra y palabra
    [SerializeField] private float circleTime = 0.35f;
    [SerializeField] private float endOfBoardTime = 2f;

    [Header("Textos")]
    [SerializeField] private string oneKanaPrompt = "¿Qué kana se repite en las 4 palabras?";
    [SerializeField] private string twoKanaPrompt = "Hay 2 kana, cada uno en 2 palabras";
    [SerializeField] private string oneLeftPrompt = "¡Bien! Queda 1 kana";
    [SerializeField] private string wrongMessage = "Ese no. Prueba con otro";
    [SerializeField] private string boardDone = "¡Lo tienes!";

    [Header("Colores")]
    [Tooltip("El del primer kana de cada tablero y el del segundo")]
    [SerializeField] private Color[] foundColors = { new Color(0.153f, 0.42f, 0.62f), new Color(0.29f, 0.45f, 0.24f) };
    [SerializeField] private Color wrongColor = new Color(0.77f, 0.2f, 0.13f);

    public PatternBoard Board { get; private set; }
    // Se pueden pulsar letras
    public bool PlayerTurn { get; private set; }

    private readonly List<int> found = new List<int>();   // los de este tablero
    private int filledSlots;
    private bool prepared;

    void Update()
    {
        // Mismo aviso que usan los demás niveles: la página ya está a la vista y se puede empezar
        if (GameManager.Instance.canPaint)
        {
            GameManager.Instance.canPaint = false;
            Clear();
            StartCoroutine(Play());
        }

        if (GameManager.Instance.LevelMustClear)
        {
            Clear();
            GameManager.Instance.isInMenu = true;
        }
    }

    IEnumerator Play()
    {
        foreach (GameObject root in pageRoots) root.SetActive(true);

        RunState run = GameManager.Instance.run;
        bool tutorial = run.level == CourseLevel.Tutorial;
        KanaScript script = tutorial ? LevelManager.Instance.currentScript : KanaScript.Hiragana;
        List<PatternWords.Word> pool = PatternWords.For(run.level, script);
        // En el acto 0, los del acto 1: las vocales. En el nivel 1 ya se saben todos
        List<int> kana = tutorial ? LevelGenerator.KanaForAct(run.act) : Enumerable.Range(0, KanaDatabase.Count).ToList();

        var played = new List<PatternBoard>();
        foreach (PatternKind kind in boards)
        {
            PatternBoard board = PatternBoard.Create(kind, script, pool, kana, played);
            if (board == null)
            {
                Debug.LogError("PatternLevel: no hay palabras para un tablero " + kind + " en " + script);
                continue;
            }

            if (played.Count > 0)
            {
                messageText.text = "";
                foreach (PatternWordView word in words) word.Fade(writeTime);
                yield return new WaitForSeconds(writeTime);
            }

            Board = board;
            played.Add(Board);
            found.Clear();
            KanaStats.MarkSeen(string.Concat(Board.Words.ConvertAll(w => w.text)));
            KanaStats.MarkSeen(Board.Words.ConvertAll(w => Vocabulary.Find(w.kana, w.meaning)));
            for (int i = 0; i < words.Length; i++)
                words[i].Write(Board.Words[i], writeTime, i * writeDelay, OnLetterClicked);
            yield return new WaitForSeconds(writeTime + writeDelay * (words.Length - 1));

            messageText.text = Prompt();
            PlayerTurn = true;
            while (found.Count < Board.Kana.Count) yield return null;

            messageText.text = boardDone;
            yield return new WaitForSeconds(endOfBoardTime);
        }

        GameManager.Instance.CompleteReview();
        HUDManager.Instance.ShowLevelSelectorAfterAct(Clear);
    }

    string Prompt() => Board.Kana.Count == 1 ? oneKanaPrompt : found.Count == 0 ? twoKanaPrompt : oneLeftPrompt;

    void OnLetterClicked(char letter, RectTransform place)
    {
        if (!PlayerTurn || BookmarkPlay.Busy) return;
        if (found.Exists(k => Board.Letter(k)[0] == letter)) return;

        int kana = Board.Kana.FindIndex(k => Board.Letter(k)[0] == letter);
        if (kana < 0) StartCoroutine(Wrong(place));
        else Found(Board.Kana[kana]);
    }

    void Found(int kana)
    {
        Color color = foundColors[found.Count % foundColors.Length];
        found.Add(kana);
        foreach (PatternWordView word in words) word.Highlight(Board.Letter(kana)[0], color);

        Slot slot = slots[filledSlots++];
        Write(slot.kana, Board.Letter(kana));
        slot.kana.color = color;
        Write(slot.romaji, KanaDatabase.GetRomaji(kana));
        Write(slot.hint, KanaHints.Get(Board.Script, kana));

        if (found.Count == Board.Kana.Count) PlayerTurn = false;
        else messageText.text = Prompt();
    }

    // Se rodea el kana y la goma borra el círculo. No cuesta nada: se puede probar otra vez
    IEnumerator Wrong(RectTransform place)
    {
        PlayerTurn = false;
        messageText.text = wrongMessage;
        wrongArea.Area.position = place.position;
        wrongArea.Restore();
        yield return PatternWordView.DrawCircle(wrongCircle, wrongColor, circleTime).WaitForCompletion();
        yield return deskEraser.Erase(wrongArea).WaitForCompletion();

        wrongCircle.enabled = false;
        messageText.text = Prompt();
        PlayerTurn = true;
    }

    void Write(TextMeshProUGUI label, string text)
    {
        label.text = text;
        label.alpha = 0f;
        label.DOFade(1f, writeTime).SetLink(gameObject);
    }

    // Para el nivel y deja las páginas en blanco
    void Clear()
    {
        StopAllCoroutines();
        PlayerTurn = false;
        if (!prepared)
        {
            wrongArea.Cover(wrongCircle);   // el círculo se dibuja con un material que la goma puede ir gastando
            prepared = true;
        }
        deskEraser.ReturnHome();
        wrongCircle.DOKill();
        wrongCircle.enabled = false;
        messageText.text = "";
        foreach (PatternWordView word in words) word.Clear();
        foreach (Slot slot in slots) slot.kana.text = slot.romaji.text = slot.hint.text = "";
        filledSlots = 0;
        foreach (GameObject root in pageRoots) root.SetActive(false);
    }
}
