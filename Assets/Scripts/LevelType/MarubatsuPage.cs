using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Las dos páginas del jefe "Marubatsu de kana": un tablero en cada una y debajo los romaji que se pueden cantar.
// Son varias rondas: se pasa a la siguiente ganando. Si gana el cuaderno se pierde vida y se repite con otros kana,
// y si hay empate se repite sin perder nada. La primera ronda es con kana normales, luego con parecidos y al final con tiempo.
// BossLevel la pone en marcha con Begin.
public class MarubatsuPage : MonoBehaviour
{
    [System.Serializable]
    public class RoundSettings
    {
        [Tooltip("Los kana salen por grupos que se confunden entre sí")]
        public bool similarKana;
        [Tooltip("Segundos para cantar (0 = sin límite). Si se acaban, sale un romaji al azar")]
        public float seconds;
    }

    [Header("Páginas")]
    [Tooltip("Lo que se enseña y se esconde en cada página")]
    [SerializeField] private GameObject[] pageRoots;
    [Tooltip("Tablero de la página izquierda (hiragana) y de la derecha (katakana)")]
    [SerializeField] private MarubatsuBoard[] boards = new MarubatsuBoard[MarubatsuBoss.BoardCount];
    [Tooltip("Un botón por romaji, repartidos entre las dos páginas")]
    [SerializeField] private Button[] callButtons = new Button[MarubatsuBoss.Size];
    [SerializeField] private TextMeshProUGUI roundText;
    [SerializeField] private TextMeshProUGUI messageText;
    [SerializeField] private TextMeshProUGUI timerText;
    [Tooltip("Opcional: si se deja vacío, se busca en la escena")]
    [SerializeField] private RelojDeArena hourglass;

    [Header("Rondas")]
    [SerializeField] private RoundSettings[] rounds =
    {
        new RoundSettings(),
        new RoundSettings { similarKana = true },
        new RoundSettings { similarKana = true, seconds = 10f },
    };
    [Tooltip("Vida que se pierde si el cuaderno hace tres en raya")]
    [SerializeField] private int livesLostOnNotebookWin = 3;

    [Header("Ritmo")]
    [SerializeField] private float notebookThinkTime = 0.9f;
    [SerializeField] private float afterCallTime = 0.6f;
    [SerializeField] private float endOfBoardTime = 1.8f;

    [Header("Textos ({0} es el romaji)")]
    [SerializeField] private string roundFormat = "Ronda {0}/{1}";
    [SerializeField] private string yourTurn = "Canta un romaji";
    [SerializeField] private string thinking = "El cuaderno piensa...";
    [SerializeField] private string notebookCalls = "El cuaderno: ¡{0}!";
    [SerializeField] private string timeOut = "¡Tiempo! Sale {0}";
    [SerializeField] private string playerWins = "¡Tres en raya!";
    [SerializeField] private string notebookWins = "¡{0}! Gana el cuaderno";
    [SerializeField] private string draw = "Empate: otra vez";

    [Header("Colores de los romaji")]
    [SerializeField] private Color freeColor = new Color(0.11f, 0.153f, 0.2f);
    [SerializeField] private Color playerColor = new Color(0.153f, 0.42f, 0.62f);
    [SerializeField] private Color notebookColor = new Color(0.77f, 0.2f, 0.13f);

    public MarubatsuBoss Boss { get; private set; }
    // Ronda que se está jugando, desde 0
    public int Round { get; private set; }
    public bool PlayerTurn { get; private set; }

    private int chosenWord = -1;
    private int lastWord;   // la última que se ha cantado

    // Juega el jefe entero. 'onDefeated' se llama al ganar la última ronda
    public void Begin(System.Action onDefeated)
    {
        if (hourglass == null) hourglass = FindObjectOfType<RelojDeArena>();
        Clear();
        Boss = new MarubatsuBoss();
        Round = 0;
        StartCoroutine(Play(onDefeated));
    }

    IEnumerator Play(System.Action onDefeated)
    {
        while (true)
        {
            BookmarkPlay.BeginRound();
            yield return WriteBoards();
            yield return PlayBoard();

            MarubatsuBoss.Result result = Boss.Evaluate();
            ShowResult(result);
            yield return new WaitForSeconds(endOfBoardTime);

            if (result == MarubatsuBoss.Result.PlayerWon)
            {
                BookmarkPlay.Hit();
                Round++;
            }
            else if (result == MarubatsuBoss.Result.NotebookWon)
            {
                // Aquí no hay un kana fallado: se pasa el peso máximo para que Gyakuten no cuente como "ese te lo sabías"
                BookmarkPlay.Miss(livesLostOnNotebookWin, -1, KanaStats.MaxWeight);
                // Sin vida: GameManager se encarga del game over
                if (GameManager.Instance.life <= 0 || GameManager.Instance.isGameOver) yield break;
            }

            if (Round >= rounds.Length)
            {
                if (!BookmarkPlay.FailsAct()) onDefeated?.Invoke();
                yield break;
            }
            yield return TurnPage();
        }
    }

    IEnumerator WriteBoards()
    {
        RoundSettings settings = rounds[Round];
        Boss.NewBoards(LevelGenerator.KanaForAct(3), settings.similarKana);

        foreach (GameObject root in pageRoots) root.SetActive(true);
        roundText.text = string.Format(roundFormat, Round + 1, rounds.Length);

        for (int b = 0; b < boards.Length; b++)
        {
            int board = b;
            KanaFace face = MarubatsuBoss.ScriptOf(board) == KanaScript.Hiragana ? KanaFace.Hiragana : KanaFace.Katakana;
            string[] kana = Enumerable.Range(0, MarubatsuBoss.Size).Select(c => KanaDatabase.Get(Boss.KanaAt(board, c), face)).ToArray();
            if (board < boards.Length - 1) StartCoroutine(boards[board].Write(kana));
            else yield return boards[board].Write(kana);
        }

        for (int i = 0; i < callButtons.Length; i++)
        {
            int word = i;
            TextMeshProUGUI label = Label(word);
            label.text = Boss.Romaji(word);
            label.color = freeColor;
            label.fontStyle = FontStyles.Normal;
            callButtons[word].onClick.RemoveAllListeners();
            callButtons[word].onClick.AddListener(() => OnCallClicked(word));
            callButtons[word].gameObject.SetActive(true);
        }
    }

    // Una partida: por turnos hasta que alguien gana o no quedan romaji. Siempre empieza el jugador
    IEnumerator PlayBoard()
    {
        while (true)
        {
            yield return WaitForPlayer();
            if (Mark(chosenWord, MarubatsuBoss.Mark.Player) != MarubatsuBoss.Result.Continue) yield break;
            yield return new WaitForSeconds(afterCallTime);

            messageText.text = thinking;
            yield return new WaitForSeconds(notebookThinkTime);

            int word = Boss.BestNotebookCall();
            messageText.text = string.Format(notebookCalls, Boss.Romaji(word));
            if (Mark(word, MarubatsuBoss.Mark.Notebook) != MarubatsuBoss.Result.Continue) yield break;
            yield return new WaitForSeconds(afterCallTime);
        }
    }

    // Espera a que el jugador cante. Si se acaba el tiempo, sale un romaji libre al azar
    IEnumerator WaitForPlayer()
    {
        chosenWord = -1;
        PlayerTurn = true;
        messageText.text = yourTurn;
        SetButtonsInteractable(true);

        float remaining = BookmarkPlay.TimerSeconds(rounds[Round].seconds, rounds[Round].seconds > 0f);
        if (remaining > 0f)
        {
            // Mientras el reloj de arena se da la vuelta ya se puede cantar: ese tiempo no se descuenta
            if (hourglass != null)
            {
                hourglass.Flip();
                while (hourglass.IsFlipping && chosenWord < 0) yield return null;
                if (chosenWord < 0) hourglass.StartSand(remaining);
            }

            if (timerText != null) timerText.gameObject.SetActive(chosenWord < 0);
            while (remaining > 0f && chosenWord < 0)
            {
                if (timerText != null) timerText.text = Mathf.CeilToInt(remaining).ToString();
                if (hourglass != null) hourglass.SetPaused(BookmarkPlay.Busy);
                if (!BookmarkPlay.Busy) remaining -= Time.deltaTime;
                yield return null;
            }
            HideTimer();

            if (chosenWord < 0)
            {
                List<int> free = Boss.FreeWords();
                chosenWord = free[Random.Range(0, free.Count)];
                messageText.text = string.Format(timeOut, Boss.Romaji(chosenWord));
            }
        }
        else
            while (chosenWord < 0) yield return null;

        PlayerTurn = false;
        SetButtonsInteractable(false);
    }

    void OnCallClicked(int word)
    {
        if (!PlayerTurn || chosenWord >= 0 || BookmarkPlay.Busy || !Boss.CanCall(word)) return;
        chosenWord = word;
    }

    MarubatsuBoss.Result Mark(int word, MarubatsuBoss.Mark who)
    {
        lastWord = word;
        bool byPlayer = who == MarubatsuBoss.Mark.Player;
        MarubatsuBoss.Result result = Boss.Call(word, who);

        for (int b = 0; b < boards.Length; b++)
            boards[b].Place(Boss.CellOf(b, word), byPlayer);

        TextMeshProUGUI label = Label(word);
        label.color = byPlayer ? playerColor : notebookColor;
        label.fontStyle = FontStyles.Strikethrough;
        callButtons[word].interactable = false;
        return result;
    }

    void ShowResult(MarubatsuBoss.Result result)
    {
        if (result == MarubatsuBoss.Result.Draw)
        {
            messageText.text = draw;
            return;
        }

        bool playerWon = result == MarubatsuBoss.Result.PlayerWon;
        messageText.text = string.Format(playerWon ? playerWins : notebookWins, Boss.Romaji(lastWord));
        for (int b = 0; b < boards.Length; b++)
            boards[b].Highlight(Boss.WinningCells(b, playerWon ? MarubatsuBoss.Mark.Player : MarubatsuBoss.Mark.Notebook));
    }

    IEnumerator TurnPage()
    {
        bool done = false;
        AnimatorController.Instance.NextRound(ClearPages, () => done = true);
        while (!done) yield return null;
    }

    TextMeshProUGUI Label(int word) => callButtons[word].GetComponentInChildren<TextMeshProUGUI>(true);

    void SetButtonsInteractable(bool value)
    {
        for (int i = 0; i < callButtons.Length; i++)
            callButtons[i].interactable = value && Boss.CanCall(i);
    }

    void HideTimer()
    {
        if (timerText != null) timerText.gameObject.SetActive(false);
        if (hourglass != null) hourglass.Finish();
    }

    void ClearPages()
    {
        foreach (MarubatsuBoard board in boards) board.Clear();
        foreach (Button button in callButtons) button.gameObject.SetActive(false);
        roundText.text = messageText.text = "";
    }

    // Para la partida y deja las páginas en blanco
    public void Clear()
    {
        StopAllCoroutines();
        PlayerTurn = false;
        HideTimer();
        ClearPages();
        foreach (GameObject root in pageRoots) root.SetActive(false);
    }
}
