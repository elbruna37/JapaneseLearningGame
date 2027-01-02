using System.Collections;
using System.Linq;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Las dos páginas del jefe "Bōkeshi de kana": a la derecha la consonante que pide el cuaderno, con los corazones debajo,
// y a la izquierda los kana, uno por casilla de la hoja genkouyoshi. Hay que marcar los 5 de esa fila.
// Con los 5 se gana la ronda y se tacha un corazón. Un fallo quita vida y se reparte otra vez con otra consonante.
// Todo se juega en la misma hoja: entre repartos la goma del escritorio borra la consonante y, mientras tanto,
// los kana se desvanecen y se escriben los nuevos en las mismas casillas.
// BossLevel la pone en marcha con Begin.
public class BokeshiPage : BossPage
{
    [Header("Páginas")]
    [Tooltip("Lo que se enseña y se esconde en cada página")]
    [SerializeField] private GameObject[] pageRoots;
    [Tooltip("Filas de botones de la página izquierda. Las coloca en las casillas su PageGridLayout")]
    [SerializeField] private Transform rows;
    [Tooltip("La consonante que se pide, en la página derecha")]
    [SerializeField] private TextMeshProUGUI consonantText;

    [Tooltip("Zona que borra la goma entre repartos: solo la consonante, sin los corazones ni el mensaje")]
    [SerializeField] private KanaEraseMask consonantArea;

    [Header("Rondas")]
    [SerializeField] private int roundsToWin = 3;
    [Tooltip("Vida que se pierde al marcar un kana de otra fila")]
    [SerializeField] private int livesLostOnMistake = 1;
    [Tooltip("Segundos por reparto si algún marcapáginas pone el temporizador normal. Sin marcapáginas no hay tiempo")]
    [SerializeField] private float timerSeconds = 15f;

    [Header("Ritmo")]
    [SerializeField] private float fadeTime = 0.4f;      // lo que tardan en desvanecerse los kana de antes
    [SerializeField] private float writeDelay = 0.04f;   // entre kana y kana al escribirlos
    [SerializeField] private float endOfDealTime = 1.5f;

    [Header("Textos (en el del fallo, {0} es el kana y {1} su romaji)")]
    [SerializeField] private string prompt = "Marca los 5 kana de la fila";
    [SerializeField] private string wrong = "¡No! {0} es {1}";
    [SerializeField] private string timeOut = "¡Tiempo!";
    [SerializeField] private string roundWon = "¡Los 5!";

    [Header("Colores de los kana")]
    [SerializeField] private Color freeColor = new Color(0.11f, 0.153f, 0.2f);
    [SerializeField] private Color foundColor = new Color(0.153f, 0.42f, 0.62f);
    [SerializeField] private Color wrongColor = new Color(0.77f, 0.2f, 0.13f);

    public BokeshiBoss Boss { get; private set; }
    // Se pueden marcar kana
    public bool PlayerTurn { get; private set; }

    private Button[] buttons;
    private int missedKana;       // el último fallado (-1 si se acabó el tiempo)
    private float missedWeight;   // su peso antes de fallarlo

    public override void Begin(System.Action onDefeated)
    {
        if (buttons == null)
        {
            buttons = rows.GetComponentsInChildren<Button>(true);
            consonantArea.Cover(consonantText);   // la consonante se dibuja con un material que la goma puede ir gastando
        }
        Clear();
        Boss = new BokeshiBoss(buttons.Length);
        StartCoroutine(Play(onDefeated));
    }

    IEnumerator Play(System.Action onDefeated)
    {
        foreach (GameObject root in pageRoots) root.SetActive(true);
        DrawHearts(roundsToWin);

        int won = 0;
        for (bool again = false; ; again = true)
        {
            BookmarkPlay.BeginRound();
            yield return WriteDeal(again);
            yield return WaitForPlayer();

            messageText.text = Boss.IsComplete ? roundWon
                : missedKana < 0 ? timeOut
                : string.Format(wrong, KanaText(missedKana), KanaDatabase.GetRomaji(missedKana));
            if (Boss.IsComplete) CrossHeart(won);
            yield return new WaitForSeconds(endOfDealTime);

            if (Boss.IsComplete)
            {
                BookmarkPlay.Hit();
                won++;
            }
            else
            {
                BookmarkPlay.Miss(livesLostOnMistake, missedKana, missedWeight, false,
                    missedKana < 0 ? null : KanaText(missedKana));
                // Sin vida: GameManager se encarga del game over
                if (GameManager.Instance.life <= 0 || GameManager.Instance.isGameOver) yield break;
            }

            if (won >= roundsToWin)
            {
                if (!BookmarkPlay.FailsAct()) onDefeated?.Invoke();
                yield break;
            }
        }
    }

    // Reparte kana y consonante. Con 'again' se quitan antes los del reparto anterior, las dos páginas a la vez
    IEnumerator WriteDeal(bool again)
    {
        Boss.NewRound();
        messageText.text = "";
        Coroutine kana = StartCoroutine(WriteKana(again));

        if (again && deskEraser != null) yield return deskEraser.Erase(consonantArea).WaitForCompletion();
        consonantArea.Restore();
        consonantText.text = Boss.Consonant.ToUpperInvariant();
        messageText.text = prompt;

        yield return kana;
    }

    IEnumerator WriteKana(bool again)
    {
        if (again)
        {
            foreach (Button button in buttons) Label(button).DOFade(0f, fadeTime).SetLink(gameObject);
            yield return new WaitForSeconds(fadeTime);
        }
        ClearKana();
        KanaStats.MarkSeen(string.Concat(Boss.Grid.ConvertAll(KanaText)));

        for (int i = 0; i < buttons.Length; i++)
        {
            int kana = Boss.Grid[i];
            Button button = buttons[i];
            Label(button).text = KanaText(kana);
            button.onClick.AddListener(() => OnKanaClicked(button, kana));
            yield return new WaitForSeconds(writeDelay);
        }
    }

    // Espera hasta que se marcan los 5, se falla uno o se acaba el tiempo
    IEnumerator WaitForPlayer()
    {
        missedKana = -1;
        missedWeight = KanaStats.MaxWeight;   // sin kana fallado, para que Gyakuten no cuente como "ese te lo sabías"
        PlayerTurn = true;

        float seconds = BookmarkPlay.TimerSeconds(timerSeconds, false);
        if (seconds > 0f) yield return Countdown(seconds, () => !PlayerTurn);
        else
            while (PlayerTurn) yield return null;

        PlayerTurn = false;
    }

    void OnKanaClicked(Button button, int kana)
    {
        if (!PlayerTurn || BookmarkPlay.Busy) return;

        switch (Boss.Pick(kana))
        {
            case BokeshiBoss.Result.Correct:
                KanaStats.RegisterHit(Boss.Script, kana);
                Label(button).color = foundColor;
                if (Boss.IsComplete) PlayerTurn = false;
                break;

            case BokeshiBoss.Result.Wrong:
                Label(button).color = wrongColor;
                missedKana = kana;
                missedWeight = KanaStats.Weight(Boss.Script, kana);
                KanaStats.RegisterFail(Boss.Script, kana, -1);
                PlayerTurn = false;
                break;
        }
    }

    string KanaText(int kana) => KanaDatabase.Get(kana, Boss.Script == KanaScript.Hiragana ? KanaFace.Hiragana : KanaFace.Katakana);

    static TextMeshProUGUI Label(Button button) => button.GetComponentInChildren<TextMeshProUGUI>(true);

    // Deja las casillas vacías, listas para escribir
    void ClearKana()
    {
        foreach (Button button in buttons)
        {
            button.onClick.RemoveAllListeners();
            Label(button).DOKill();
            Label(button).text = "";
            Label(button).color = freeColor;
        }
    }

    public override void Clear()
    {
        base.Clear();
        PlayerTurn = false;
        if (buttons != null) ClearKana();
        consonantText.text = "";
        consonantArea.Restore();
        foreach (GameObject root in pageRoots) root.SetActive(false);
    }
}
