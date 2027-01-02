using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;


// El test: una pregunta a la derecha y sus opciones a la izquierda. De qué pregunta lo dice TestSubject: kana o palabras.
// "Kana" es aquí el índice de lo que se pregunta, también cuando es una palabra.
public class LevelGenerator : MonoBehaviour, IBookmarkLevel
{

    // Imágenes de los trazos, en orden (Stroke0, Stroke1...). Si un kana necesita más trazos,
    // basta con añadir otra imagen al array en el inspector.
    public Image[] strokes;
    public Image apostrophe;
    public Image circle;
    [Tooltip("Cuadro de caligrafía en el que se dibuja el kana. Está impreso en la hoja: la goma no lo borra")]
    [SerializeField] private GameObject square;
    [Tooltip("Donde se escribe la pregunta del test de palabras, en vez del cuadro")]
    [SerializeField] private WordQuestion wordQuestion;

    [Header("Dibujo")]
    [SerializeField] private float strokeDrawTime = 0.25f;      // segundos que tarda cada trazo (antes ~0,33 s)
    [SerializeField] private float pauseBetweenStrokes = 0.25f; // pausa entre trazos (antes 0,3 s)

    [Header("Goma")]
    [SerializeField] private DeskEraser deskEraser;     // la goma de la mesa

    private KanaEraseMask eraseMask;                    // la tinta que queda del kana

    [Header("Comentario tras responder")]
    [Tooltip("Lo de debajo del cuadro: qué kana era y su truco. Solo se ve entre la respuesta y la goma")]
    [SerializeField] private CanvasGroup feedback;
    [SerializeField] private TMP_Text feedbackTitle;
    [SerializeField] private TMP_Text feedbackHint;
    [Tooltip("{0} es el kana y {1} cómo se lee")]
    [SerializeField] private string rightFeedback = "¡Bien! Ese es {0}, «{1}»";
    [SerializeField] private string wrongFeedback = "¡Casi! Ese es {0}, «{1}»";
    [SerializeField] private string timeOutFeedback = "¡Tiempo! Ese es {0}, «{1}»";
    [Tooltip("Segundos para leerlo antes de seguir. Con un clic se sigue sin esperar")]
    [SerializeField] private float rightReadTime = 1.5f;
    [SerializeField] private float wrongReadTime = 3f;
    const float FeedbackFade = 0.2f;

    // Se está enseñando el comentario: el final de la partida espera a que se lea (ver HUDManager.EndSequence)
    public bool ShowingFeedback { get; private set; }



    // Opciones de respuesta de la pregunta actual: depende del acto (3 o 5)
    int optionCount = 3;

    // Kanas posibles en la pregunta actual: de aquí salen el kana dibujado y sus distractores
    List<int> currentPool = new List<int>();

    // Modificador de la pregunta actual
    enum QuestionModifier { None, SimilarKana, Timer }
    QuestionModifier currentModifier = QuestionModifier.None;

    [Header("Temporizador")]
    [SerializeField] private float timerSeconds = 15f;   // tiempo para responder, desde que el kana termina de dibujarse
    [SerializeField] private TextMeshProUGUI timerText; // opcional: TextMeshPro donde se ve la cuenta atrás
    [SerializeField] private RelojDeArena hourglass;    // opcional: reloj de arena; si se deja vacío, se busca en la escena
    private Coroutine timerRoutine;

    //Answer method variables
    // Contenedor de las filas de respuestas (AnswerRows): cada hijo es una fila con sus botones.
    // Cada ronda usa la fila siguiente; al llenar la última se pasa página y se vuelve a la primera.
    public GameObject answerContainer;
    private List<string> currentOptions = new List<string>();

    [Header("Filas de respuestas")]
    [SerializeField] private float typeCharDelay = 0.05f;     // segundos entre letra y letra al escribir una respuesta
    [SerializeField] private float typeButtonPause = 0.08f;   // pausa entre una respuesta y la siguiente
    [SerializeField] private float answeredRowAlpha = 0.75f;  // opacidad de las filas ya respondidas (se apagan un 25 %)
    [SerializeField] private float highlightScale = 1.15f;    // cuánto crece la respuesta correcta al marcarla
    [SerializeField] private float wordHighlightScale = 1.05f; // y si es una palabra: con más, toca a la de al lado
    [SerializeField] private float rowFadeTime = 0.25f;

    private readonly List<Transform> rows = new List<Transform>();
    private int currentRowIndex = 0;
    private float baseFontSize = 0f;   // tamaño normal del texto de los botones (se lee al arrancar)
    private bool isTyping = false;     // true mientras se escriben las respuestas: no se puede responder
    private Coroutine typingRoutine;

    private bool hasAnswered = false;
    private bool isDrawing = false; // true mientras se dibuja el kana: no se puede responder
    private string correctAnswer = "";
    private int correctIndex = -1;

    // Los dos últimos kanas que han salido: el mismo puede salir 2 veces seguidas, pero no 3
    private int lastKana = -1;
    private int secondLastKana = -1;
    private int excludedKana = -1; // kana sacado de la lista en esta pregunta: tampoco sale como opción incorrecta

    // Desde el acto 2: el grupo de kana (fila) y la respuesta correcta de la pregunta anterior
    // no pueden repetirse en la siguiente. Sí pueden volver a salir más tarde en el mismo acto.
    private int lastGroup = -1;
    private string lastAnswer = null;
    private int historyAct = -1;                         // acto al que pertenece este historial
    private string historySubject;
    private readonly HashSet<int> asked = new HashSet<int>();   // lo que ya ha salido en el acto (TestSubject.AsksAllFirst)
    private int historyRun = -1;                         // y partida: si se pierde en otro nivel, este no se entera

    // Kana fallados en este acto -> preguntas que les quedan para volver a salir.
    // Un kana fallado vuelve como mucho 3 preguntas después (antes si su peso lo hace salir).
    // Si en la tercera las reglas de repetición no le dejan salir, sale en cuanto puede.
    [Header("Kanas fallados")]
    [SerializeField] private int failedReturnWithin = 3;
    private readonly Dictionary<int, int> pendingFailed = new Dictionary<int, int>();

    // De qué son las preguntas: lo elegido en el selector
    private TestSubject subject = new KanaSubject(KanaScript.Hiragana);
    private PageGridLayout answerLayout;

    void Start()
    {
        CreateEraseMask();
        if (hourglass == null) hourglass = FindAnyObjectByType<RelojDeArena>();
        HideTimer();
        CacheRows();
        ClearAllRows();
    }

    void OnEnable()
    {
        BookmarkPlay.EnterLevel(this);
        ReadSubject();
        square.SetActive(!(subject is WordSubject));
        ClearFeedback();
    }

    void OnDisable()
    {
        BookmarkPlay.LeaveLevel(this);
        SetWideAnswers(false);   // las parejas usan las mismas filas
    }

    void ReadSubject()
    {
        LevelManager manager = LevelManager.Instance;
        if (manager == null) return;
        subject = manager.currentWordTest != WordTest.None ? (TestSubject)new WordSubject(manager.currentWordTest) : new KanaSubject(manager.currentScript);
        SetWideAnswers(subject is WordSubject);
    }

    void SetWideAnswers(bool wide)
    {
        if (answerLayout == null && answerContainer != null) answerLayout = answerContainer.GetComponent<PageGridLayout>();
        if (answerLayout != null) answerLayout.Wide = wide;
    }

    void Update()
    {
        if (GameManager.Instance.canPaint)
        {
            answerContainer.SetActive(true);
            TutorialKanaRandom();
            UpdateAnswersUI();
            GameManager.Instance.canPaint = false;
        }

        if (GameManager.Instance.LevelMustClear)
        {
            StopAllCoroutines();

            ClearAllStrokes();
            ClearFeedback();
            square.SetActive(false);   // la página del final de la partida va en blanco

            answerContainer.SetActive(false);

            ResetLevelState();

            GameManager.Instance.isInMenu = true;
        }
    }

    // Elige el kana de la pregunta y empieza a dibujarlo
    void TutorialKanaRandom()
    {
        // Fila de respuestas de esta ronda
        currentRowIndex = RowIndexForRound(GameManager.Instance.run.round);

        // Opciones, grupo de kana y modificador de esta pregunta según el acto
        int act = GameManager.Instance.run.act;
        ResetHistoryIfActChanged(act);

        // Si un marcapáginas ha cambiado la pregunta, la ronda es la misma y conserva sus reglas
        bool newRound = !replacingQuestion;
        replacingQuestion = false;
        if (newRound)
        {
            BookmarkPlay.BeginRound();
            easyQuestion = false;
            twoAnswers = false;
            currentModifier = PickModifier(act);
            if (postponedKana >= 0 && GameManager.Instance.run.round >= postponedRound)
            {
                forcedKana = postponedKana;
                postponedKana = -1;
                BookmarkPlay.Round.blocked |= postponedBlocked;
            }
        }
        if (easyQuestion) currentModifier = QuestionModifier.None;

        optionCount = easyQuestion ? 3 : subject.OptionCount(act);

        int kanaRandom;
        // El kana se elige de la misma lista que las opciones de respuesta,
        // así siempre está entre las opciones (antes había dos listas que no coincidían).
        if (forcedKana >= 0)
        {
            kanaRandom = forcedKana;
            forcedKana = -1;
            excludedKana = -1;
            pendingFailed.Remove(kanaRandom);
            currentPool = easyQuestion ? subject.ForAct(1) : subject.PoolOf(kanaRandom, act);
        }
        else kanaRandom = PickKana(act, out currentPool);
        correctIndex = kanaRandom;
        asked.Add(kanaRandom);

        secondLastKana = lastKana;
        lastKana = kanaRandom;
        lastGroup = subject.GroupOf(kanaRandom);
        lastAnswer = subject.Answer(kanaRandom);

        // Con tenten o maru incluido (p. ej. "ga")
        correctAnswer = lastAnswer;

        subject.MarkSeen(kanaRandom);
        StartCoroutine(DrawKana(kanaRandom));
    }

    void ClearAllStrokes()
    {
        foreach (Image img in strokes) img.fillAmount = 0;
        apostrophe.fillAmount = 0;
        circle.fillAmount = 0;

        // Dejar la máscara y la goma listas (por si un game over cortó el borrado a medias)
        if (deskEraser != null) deskEraser.ReturnHome();
        if (eraseMask != null) eraseMask.Restore();
        wordQuestion.Clear();
    }

    IEnumerator DrawKana(int kana)
    {
        isDrawing = true;
        SetAnswersInteractable(false);

        ClearAllStrokes();
        if (subject is WordSubject) yield return wordQuestion.Write(subject.Question(kana));
        else yield return KanaStrokes.Draw(((KanaSubject)subject).script, kana, strokes, apostrophe, circle, strokeDrawTime, pauseBetweenStrokes);

        // Kana terminado: se puede responder en cuanto acaben de escribirse las respuestas
        isDrawing = false;
        TryEnableAnswers();
    }

    // Cuando el kana está dibujado y las respuestas escritas: activar los botones y, si toca, el temporizador
    void TryEnableAnswers()
    {
        if (isDrawing || isTyping || hasAnswered)
            return;

        SetAnswersInteractable(true);
        StartTimer();
        BookmarkPlay.OptionsShown(this);
    }

    void StartTimer()
    {
        float seconds = BookmarkPlay.TimerSeconds(timerSeconds, currentModifier == QuestionModifier.Timer);
        if (seconds > 0f && timerRoutine == null)
            timerRoutine = StartCoroutine(TimerCountdown(seconds));
    }

    // =========================
    // TEMPORIZADOR
    // =========================

    IEnumerator TimerCountdown(float remaining)
    {
        // El reloj de arena se da la vuelta y, en cuanto queda de pie, empieza a contar.
        // Mientras gira ya se puede responder: ese tiempo no se descuenta.
        if (hourglass != null)
        {
            hourglass.Flip();
            while (hourglass.IsFlipping) yield return null;
            hourglass.StartSand(remaining);
        }

        if (timerText != null) timerText.gameObject.SetActive(true);

        while (remaining > 0f && !hasAnswered)
        {
            if (timerText != null) timerText.text = Mathf.CeilToInt(remaining).ToString();
            if (hourglass != null) hourglass.SetPaused(BookmarkPlay.Busy);
            if (!BookmarkPlay.Busy) remaining -= Time.deltaTime;   // en pausa mientras se elige algo de un marcapáginas
            yield return null;
        }

        HideTimer();

        if (!hasAnswered)
            OnTimeOut();
    }

    void StopTimer()
    {
        if (timerRoutine != null)
        {
            StopCoroutine(timerRoutine);
            timerRoutine = null;
        }
        HideTimer();
    }

    void HideTimer()
    {
        if (timerText != null) timerText.gameObject.SetActive(false);
        if (hourglass != null) hourglass.Finish();
    }

    // Se acaba el tiempo: cuenta como fallo y se marca cuál era la correcta
    void OnTimeOut()
    {
        if (hasAnswered) return;
        timerRoutine = null;

        Debug.Log("Tiempo agotado. Correcta: " + correctAnswer);
        ResolveQuestion();
    }

    // =========================
    // GOMA
    // =========================

    // Crea la zona borrable del tamaño del kana y mete dentro todos los trazos.
    // Todos los trazos ocupan el mismo rectángulo, así que basta con copiar el del primero.
    void CreateEraseMask()
    {
        RectTransform reference = strokes[0].rectTransform;

        GameObject maskGO = new GameObject("KanaEraseMask", typeof(RectTransform));
        RectTransform maskRT = (RectTransform)maskGO.transform;
        maskRT.SetParent(reference.parent, false);
        maskRT.SetSiblingIndex(reference.GetSiblingIndex());
        CopyRect(reference, maskRT);
        eraseMask = maskGO.AddComponent<KanaEraseMask>();

        foreach (Image img in strokes) eraseMask.Add(img);
        eraseMask.Add(apostrophe);
        eraseMask.Add(circle);
    }

    static void CopyRect(RectTransform from, RectTransform to)
    {
        to.anchorMin = from.anchorMin;
        to.anchorMax = from.anchorMax;
        to.pivot = from.pivot;
        to.sizeDelta = from.sizeDelta;
        to.anchoredPosition3D = from.anchoredPosition3D;
        to.localRotation = from.localRotation;
        to.localScale = from.localScale;
    }

    // La goma de la mesa va hasta el kana y lo borra frotando en diagonal: la tinta desaparece por donde pasa.
    // Al acabar, la goma vuelve sola a su sitio mientras sigue el juego.
    IEnumerator EraseKana()
    {
        if (deskEraser != null) yield return deskEraser.Erase(subject is WordSubject ? wordQuestion.Ink : eraseMask).WaitForCompletion();

        ClearAllStrokes(); // vacía los trazos y repone la tinta
    }

    // La hoja no puede girar con la goma encima
    IEnumerator WaitForEraser()
    {
        while (deskEraser != null && !deskEraser.IsHome) yield return null;
    }

    void SetAnswersInteractable(bool value)
    {
        if (rows.Count == 0) return;

        for (int i = 0; i < CurrentRow.childCount; i++)
        {
            Button btn = CurrentRow.GetChild(i).GetComponent<Button>();
            if (btn != null)
                btn.interactable = value;
        }
    }

    // =========================
    // FILAS DE RESPUESTAS
    // =========================

    Transform CurrentRow => rows[currentRowIndex];

    void CacheRows()
    {
        rows.Clear();
        if (answerContainer == null)
        {
            Debug.LogError("LevelGenerator: asigna AnswerRows en 'Answer Container'.");
            return;
        }

        foreach (Transform row in answerContainer.transform)
            rows.Add(row);

        if (rows.Count == 0)
        {
            Debug.LogError("LevelGenerator: 'Answer Container' no tiene filas.");
            return;
        }

        TextMeshProUGUI sample = rows[0].GetComponentInChildren<TextMeshProUGUI>(true);
        if (sample != null) baseFontSize = sample.fontSize;
    }

    // La fila de cada ronda sale del número de ronda: ronda 1 -> fila 1, ronda 11 -> fila 1 de la página siguiente...
    int RowIndexForRound(int round) => rows.Count == 0 ? 0 : (round - 1) % rows.Count;

    static CanvasGroup GetRowGroup(Transform row)
    {
        CanvasGroup group = row.GetComponent<CanvasGroup>();
        if (group == null) group = row.gameObject.AddComponent<CanvasGroup>();
        return group;
    }

    // Deja una fila como al principio: sin textos, sin colores, opaca y con los botones escondidos
    void ClearRow(Transform row)
    {
        CanvasGroup group = GetRowGroup(row);
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;

        foreach (Transform button in row)
        {
            TextMeshProUGUI tmp = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
            {
                tmp.DOKill();
                tmp.text = "";
                tmp.color = InkColor;
                tmp.fontStyle = FontStyles.Normal;
                if (baseFontSize > 0f) tmp.fontSize = baseFontSize;
                tmp.maxVisibleCharacters = 99999;
            }

            Button btn = button.GetComponent<Button>();
            if (btn != null) btn.interactable = true;

            button.gameObject.SetActive(false);
        }
    }

    void ClearAllRows()
    {
        foreach (Transform row in rows)
            ClearRow(row);
    }

    // Fila ya respondida: se apaga y deja de poder pulsarse
    IEnumerator FadeRow(Transform row)
    {
        CanvasGroup group = GetRowGroup(row);
        group.interactable = false;
        group.blocksRaycasts = false;

        float start = group.alpha;
        float elapsed = 0f;
        while (elapsed < rowFadeTime)
        {
            elapsed += Time.deltaTime;
            group.alpha = Mathf.Lerp(start, answeredRowAlpha, Mathf.Clamp01(elapsed / rowFadeTime));
            yield return null;
        }
        group.alpha = answeredRowAlpha;
    }

    // Escribe las respuestas letra a letra, una detrás de otra, como en un teclado
    IEnumerator TypeAnswers(int count)
    {
        isTyping = true;

        for (int i = 0; i < count; i++)
        {
            TextMeshProUGUI tmp = CurrentRow.GetChild(i).GetComponentInChildren<TextMeshProUGUI>();
            int length = tmp.text.Length;

            for (int c = 1; c <= length; c++)
            {
                tmp.maxVisibleCharacters = c;
                yield return new WaitForSeconds(typeCharDelay);
            }

            yield return new WaitForSeconds(typeButtonPause);
        }

        isTyping = false;
        typingRoutine = null;
        TryEnableAnswers();
    }

    void StopTyping()
    {
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }
        isTyping = false;
    }

    // Pasa página a mitad de acto: la siguiente tiene las filas vacías
    IEnumerator TurnPageForRows()
    {
        bool done = false;
        AnimatorController.Instance.NextRound(ClearAllRows, () => done = true);

        while (!done)
            yield return null;
    }

    void UpdateAnswersUI()
    {
        currentOptions.Clear();
        hasAnswered = false;

        // Kanas posibles en esta pregunta (la misma lista de la que sale el kana dibujado)
        List<int> validIndices = currentPool;

        if (rows.Count == 0)
            return;

        // Fila de esta ronda
        currentRowIndex = RowIndexForRound(GameManager.Instance.run.round);
        ClearRow(CurrentRow);

        int buttons = CurrentRow.childCount;
        removedOptions.Clear();
        firstChoice = -1;

        // 1) La respuesta correcta
        currentOptions.Add(correctAnswer);

        // 2) Distractores de la misma lista, sin repetir romaji
        //    (p. ej. じ y ぢ son los dos "ji": nunca saldrán juntos en la misma pregunta).
        //    Con el modificador de kana parecidos, primero van todos los parecidos que quepan y luego el resto al azar.
        List<int> candidates = validIndices.Where(i => i != correctIndex && !subject.AlsoCorrect(correctIndex, i)).OrderBy(_ => RunRandom.Level.Value).ToList();

        // El kana sacado de la lista (por haber salido 2 veces seguidas) tampoco sale como opción incorrecta,
        // salvo que sin él no haya romaji distintos suficientes para llenar la fila (p. ej. filas de 5 kana con 5 opciones)
        if (excludedKana >= 0)
        {
            string excludedLetter = subject.Answer(excludedKana);
            List<int> withoutExcluded = candidates.Where(i => subject.Answer(i) != excludedLetter).ToList();
            int distinct = withoutExcluded.Select(i => subject.Answer(i)).Where(l => l != correctAnswer).Distinct().Count();
            if (distinct >= optionCount - 1)
                candidates = withoutExcluded;
        }

        if (currentModifier == QuestionModifier.SimilarKana)
        {
            HashSet<int> similar = subject.Similar(correctIndex);
            candidates = candidates.OrderBy(i => similar.Contains(i) && validIndices.Contains(i) ? 0 : 1).ToList(); // OrderBy es estable: el azar se mantiene dentro de cada grupo
        }

        // Si la última vez confundiste este kana con otro, ese otro sale como distractor el primero
        // (solo si está en la lista de esta pregunta y no es el kana sacado por repetirse)
        int confused = subject.Confusion(correctIndex);
        bool usedConfusion = false;
        if (confused >= 0 && validIndices.Contains(confused) && candidates.Contains(confused) && subject.Answer(confused) != correctAnswer)
        {
            candidates.Remove(confused);
            candidates.Insert(0, confused);
            usedConfusion = true;
        }

        foreach (int index in candidates)
        {
            if (currentOptions.Count >= optionCount) break;

            string letter = subject.Answer(index);
            if (!currentOptions.Contains(letter))
                currentOptions.Add(letter);
        }

        if (currentOptions.Count < optionCount)
        {
            Debug.LogError("No hay suficientes respuestas distintas en el acto " + GameManager.Instance.run.act);
            return;
        }

        if (usedConfusion)
            subject.ClearConfusion(correctIndex);

        // 3) Barajar para que la correcta no esté siempre en la misma posición
        currentOptions = currentOptions.OrderBy(_ => RunRandom.Level.Value).ToList();

        // Mostrar solo los botones que se usan en esta ronda (el layout de la fila los reparte a lo ancho)
        for (int i = 0; i < buttons; i++)
            CurrentRow.GetChild(i).gameObject.SetActive(i < optionCount);

        // Asignar letras a los botones
        for (int i = 0; i < optionCount; i++)
        {
            Transform answerButton = CurrentRow.GetChild(i);

            // Asignar el texto, todavía invisible: se escribe letra a letra
            TextMeshProUGUI tmp = answerButton.GetComponentInChildren<TextMeshProUGUI>();
            tmp.text = subject.OnButton(currentOptions[i]);
            tmp.maxVisibleCharacters = 0;

            // Reset color
            Image img = answerButton.GetComponent<Image>();
            img.color = Color.white;

            // Asignar evento de click
            Button btn = answerButton.GetComponent<Button>();
            btn.onClick.RemoveAllListeners(); // limpiar listeners previos
            int index = i; // evitar error de closure
            btn.onClick.AddListener(() => CheckAnswer(index));

        }

        SetAnswersInteractable(false);
        StopTyping();
        typingRoutine = StartCoroutine(TypeAnswers(optionCount));

        Debug.Log("Botones configurados. Correcta: " + correctAnswer);
    }

    // Al cambiar de partida, de acto o de escritura el historial de repeticiones empieza de cero
    void ResetHistoryIfActChanged(int act)
    {
        int run = GameManager.Instance.run.finishedRuns;
        if (run == historyRun && act == historyAct && subject.Id == historySubject)
            return;

        historyRun = run;
        historyAct = act;
        historySubject = subject.Id;
        ClearHistory();
    }

    void ClearHistory()
    {
        lastKana = -1;
        secondLastKana = -1;
        lastGroup = -1;
        lastAnswer = null;
        pendingFailed.Clear();
        asked.Clear();
    }

    // ¿Puede ser 'index' la respuesta correcta de esta pregunta, según las reglas de repetición?
    // - Siempre: el mismo kana puede salir 2 veces seguidas, pero no 3.
    // - Desde el acto 2 (en las palabras, siempre): ni el mismo grupo de kana ni la misma respuesta (romaji) que en la pregunta anterior.
    bool IsAllowedAnswer(int index, int act)
    {
        if (lastKana >= 0 && lastKana == secondLastKana && index == lastKana)
            return false;

        if (subject.AvoidsRepeats(act))
        {
            if (subject.GroupOf(index) == lastGroup) return false;
            if (lastAnswer != null && subject.Answer(index) == lastAnswer) return false;
        }

        return true;
    }

    // Elige el kana de la pregunta y devuelve en 'pool' la lista de la que salen también las opciones.
    // Primero se aplican las reglas de repetición; entre los kana que quedan, se elige según su peso
    // (los que más fallas salen más). Un kana fallado al que se le acaba el plazo sale sí o sí.
    int PickKana(int act, out List<int> pool)
    {
        // El kana sacado por haber salido 2 veces seguidas tampoco sale como opción incorrecta
        excludedKana = (lastKana >= 0 && lastKana == secondLastKana) ? lastKana : -1;

        int due = BookmarkPlay.WeightsInverted ? -1 : DueFailedKana(act);   // con Gyakuten los fallados no vuelven antes

        // Desde el acto 2, si un kana fallado tiene que salir en la pregunta siguiente,
        // ahora se evita su grupo y su respuesta para que la regla de no repetir no le cierre el paso
        HashSet<int> reservedGroups = new HashSet<int>();
        HashSet<string> reservedAnswers = new HashSet<string>();
        if (due < 0 && subject.AvoidsRepeats(act) && !BookmarkPlay.WeightsInverted)
        {
            foreach (KeyValuePair<int, int> p in pendingFailed)
            {
                if (p.Value > 2) continue;
                reservedGroups.Add(subject.GroupOf(p.Key));
                reservedAnswers.Add(subject.Answer(p.Key));
            }
        }
        Func<int, bool> notReserved = i => !reservedGroups.Contains(subject.GroupOf(i)) && !reservedAnswers.Contains(subject.Answer(i));

        List<int>[] kanaRows = subject.RowsForAct(act);
        if (kanaRows != null)
        {
            // Una fila en cada pregunta. No puede ser la misma que en la anterior
            if (due >= 0)
            {
                pool = subject.PoolOf(due, act);
            }
            else
            {
                List<int> rowsOk = Enumerable.Range(0, kanaRows.Length)
                    .Where(r => kanaRows[r].Any(i => IsAllowedAnswer(i, act)))
                    .ToList();
                if (rowsOk.Count == 0) rowsOk = Enumerable.Range(0, kanaRows.Length).ToList();

                List<int> rowsFree = rowsOk.Where(r => kanaRows[r].Any(i => IsAllowedAnswer(i, act) && notReserved(i))).ToList();
                if (rowsFree.Count > 0) rowsOk = rowsFree;

                if (BookmarkPlay.OnlyHeavy)
                    rowsOk = Heaviest(rowsOk, r => kanaRows[r].Where(i => IsAllowedAnswer(i, act)).Select(i => Weight(i)).DefaultIfEmpty(0f).Max());

                // Cada fila pesa la media de sus kana: con todos a 1 todas las filas salen igual que antes,
                // y una fila con kana fallados sale más
                int row = WeightedPick(rowsOk, r =>
                {
                    List<int> ok = kanaRows[r].Where(i => IsAllowedAnswer(i, act)).ToList();
                    if (ok.Count == 0) ok = kanaRows[r];
                    return (float)ok.Average(i => Weight(i));
                });
                pool = kanaRows[row];
            }
        }
        else
        {
            pool = subject.ForAct(act);
        }

        int picked = due;
        if (picked < 0)
        {
            List<int> choices = pool.Where(i => IsAllowedAnswer(i, act)).ToList();
            if (choices.Count == 0) choices = pool; // no debería pasar: siempre hay otros grupos

            List<int> free = choices.Where(notReserved).ToList();
            if (free.Count > 0) choices = free;

            if (subject.AsksAllFirst)
            {
                List<int> fresh = choices.Where(i => !asked.Contains(i)).ToList();
                if (fresh.Count > 0) choices = fresh;
            }

            if (BookmarkPlay.OnlyHeavy) choices = Heaviest(choices, Weight);
            picked = WeightedPick(choices, i => Weight(i) * subject.Boost(i, act));
        }

        // El kana que sale deja de estar pendiente; a los demás fallados les queda una pregunta menos
        pendingFailed.Remove(picked);
        foreach (int k in pendingFailed.Keys.ToList())
            pendingFailed[k]--;

        return picked;
    }

    // Todos los kana que pueden salir en un acto (también lo usan el repaso y el jefe)
    public static List<int> KanaForAct(int act)
    {
        switch (act)
        {
            case 0:
            case 1: return Enumerable.Range(66, 5).ToList();   // las vocales
            case 2: return KanaSubject.ConsonantRows.SelectMany(r => r).ToList();
            default: return Enumerable.Range(0, 71).ToList();
        }
    }

    // Kana fallado al que se le ha acabado el plazo y que puede salir ya según las reglas (-1 si no hay)
    int DueFailedKana(int act)
    {
        List<int> actKana = subject.ForAct(act);
        List<int> due = pendingFailed
            .Where(p => p.Value <= 1 && actKana.Contains(p.Key) && IsAllowedAnswer(p.Key, act))
            .OrderBy(p => p.Value).ThenBy(_ => RunRandom.Level.Value)
            .Select(p => p.Key)
            .ToList();
        return due.Count > 0 ? due[0] : -1;
    }

    // Elige un elemento al azar con probabilidad proporcional a su peso
    public static int WeightedPick(List<int> items, Func<int, float> weight)
    {
        float total = items.Sum(i => Mathf.Max(0f, weight(i)));
        if (total <= 0f) return items[RunRandom.Level.Range(0, items.Count)];

        float r = RunRandom.Level.Value * total;
        foreach (int i in items)
        {
            r -= Mathf.Max(0f, weight(i));
            if (r < 0f) return i;
        }
        return items[items.Count - 1];
    }

    // Los que empatan con el peso más alto (Tanuki)
    static List<int> Heaviest(List<int> items, Func<int, float> weight)
    {
        float max = items.Max(weight);
        return items.Where(i => weight(i) >= max).ToList();
    }

    // Peso de un kana; Gyakuten los invierte (el más fallado pasa a ser el que menos sale)
    float Weight(int kana) => InvertIfNeeded(subject.Weight(kana));

    public static float InvertIfNeeded(float weight) =>
        BookmarkPlay.WeightsInverted ? KanaStats.MinWeight + KanaStats.MaxWeight - weight : weight;

    // Guarda el resultado de la pregunta en la memoria de fallos.
    // 'chosenLetter' es la respuesta que eligió el jugador (null si se acabó el tiempo).
    void RegisterResult(bool isCorrect, string chosenLetter)
    {
        if (isCorrect)
        {
            subject.RegisterHit(correctIndex);
            return;
        }

        // Kana que eligió el jugador: el de la lista con ese romaji (para usarlo de distractor la próxima vez)
        int chosen = chosenLetter == null ? -1 :
            currentPool.Where(i => i != correctIndex && subject.Answer(i) == chosenLetter).DefaultIfEmpty(-1).First();

        subject.RegisterFail(correctIndex, chosen);
        pendingFailed[correctIndex] = failedReturnWithin;
    }

    // En los actos difíciles: parecidos o temporizador, al azar en cada pregunta
    QuestionModifier PickModifier(int act)
    {
        if (!subject.IsHard(act)) return QuestionModifier.None;
        return RunRandom.Level.Value < 0.5f ? QuestionModifier.SimilarKana : QuestionModifier.Timer;
    }

    void CheckAnswer(int index)
    {
        if (hasAnswered || isDrawing || isTyping || BookmarkPlay.Busy || removedOptions.Contains(index))
            return;

        if (!twoAnswers)
        {
            ResolveQuestion(index);
            return;
        }

        // Doble Personalidad: hacen falta dos. Volver a pulsar la primera la suelta
        TextMeshProUGUI tmp = OptionText(index);
        if (firstChoice < 0)
        {
            firstChoice = index;
            tmp.color = ChosenColor;
            tmp.fontStyle = FontStyles.Bold;
        }
        else if (firstChoice == index)
        {
            firstChoice = -1;
            tmp.color = InkColor;
            tmp.fontStyle = FontStyles.Normal;
        }
        else ResolveQuestion(firstChoice, index);
    }

    // Repetidor: las falladas se quedan en rojo y se elige otra en la misma ronda. El kana cuenta como fallado en la memoria
    void RetryQuestion(int[] chosen)
    {
        RegisterResult(false, chosen.Length > 0 ? currentOptions[chosen[0]] : null);
        foreach (int i in chosen)
        {
            removedOptions.Add(i);
            CurrentRow.GetChild(i).GetComponent<Button>().interactable = false;
            TextMeshProUGUI tmp = OptionText(i);
            tmp.DOKill();
            tmp.color = WrongColor;
        }
        twoAnswers = false;
        firstChoice = -1;
        StartTimer();
    }

    TextMeshProUGUI OptionText(int index) => CurrentRow.GetChild(index).GetComponentInChildren<TextMeshProUGUI>();

    // Respuesta dada: una opción, dos con Doble Personalidad o ninguna si se acaba el tiempo
    void ResolveQuestion(params int[] chosen)
    {
        StopTimer();

        bool isCorrect = chosen.Any(i => currentOptions[i] == correctAnswer);
        if (!isCorrect && BookmarkPlay.Retry())
        {
            RetryQuestion(chosen);
            return;
        }

        hasAnswered = true;
        float weight = subject.Weight(correctIndex);   // antes de que el fallo lo suba
        bool two = chosen.Length == 2;

        // Con dos respuestas no se sabe cuál era la buena: el acierto no cuenta para la memoria de kana
        if (!two || !isCorrect) RegisterResult(isCorrect, chosen.Length > 0 ? currentOptions[chosen[0]] : null);
        else subject.CountHit();

        for (int i = 0; i < currentOptions.Count; i++)
        {
            TextMeshProUGUI tmp = OptionText(i);
            bool wasChosen = chosen.Contains(i);
            bool isAnswer = currentOptions[i] == correctAnswer;
            if (!wasChosen && !(isAnswer && !isCorrect)) continue;

            tmp.DOKill();
            tmp.color = !wasChosen ? Color.gray : isCorrect ? RightColor : WrongColor;   // en gris, cuál era la correcta
            if (wasChosen && !isCorrect) continue;
            tmp.fontStyle = FontStyles.Bold;
            tmp.fontSize = (baseFontSize > 0f ? baseFontSize : tmp.fontSize) * (subject is WordSubject ? wordHighlightScale : highlightScale);
        }

        if (isCorrect) BookmarkPlay.Hit();
        else BookmarkPlay.Miss(1, correctIndex, weight, two, subject.Name(correctIndex));

        RunState run = GameManager.Instance.run;
        Debug.Log("Acto " + run.act + ", ronda " + run.round + "/" + GameManager.Instance.RoundsInCurrentAct + (isCorrect ? " (acierto)" : " (fallo)"));

        ShowFeedback(isCorrect ? rightFeedback : chosen.Length == 0 ? timeOutFeedback : wrongFeedback, isCorrect ? RightColor : WrongColor);
        StartCoroutine(ProceedToNextQuestion(isCorrect ? rightReadTime : wrongReadTime));
    }

    // =========================
    // COMENTARIO TRAS RESPONDER
    // =========================

    void ShowFeedback(string title, Color color)
    {
        feedbackTitle.text = string.Format(title, subject.Name(correctIndex), subject.Reading(correctIndex));
        feedbackTitle.color = color;
        feedbackHint.text = subject.Hint(correctIndex);
        FadeFeedback(1f);
        ShowingFeedback = true;
    }

    void FadeFeedback(float alpha, float delay = 0f)
    {
        feedback.DOKill();
        feedback.DOFade(alpha, FeedbackFade).SetDelay(delay).SetLink(feedback.gameObject);
    }

    void ClearFeedback()
    {
        feedback.DOKill();
        feedback.alpha = 0f;
        ShowingFeedback = false;
    }

    // Espera a que se lea el comentario, o a que se haga clic para seguir
    IEnumerator ReadFeedback(float seconds)
    {
        yield return null;   // el clic de la respuesta no cuenta
        for (float t = 0f; t < seconds && !Input.GetMouseButtonDown(0); t += Time.deltaTime) yield return null;
        ShowingFeedback = false;
    }

    // =========================
    // MARCAPÁGINAS (IBookmarkLevel)
    // =========================

    static readonly Color InkColor = new Color(0.11f, 0.153f, 0.2f);
    static readonly Color RightColor = new Color(0.29f, 0.45f, 0.24f);
    static readonly Color WrongColor = new Color(0.77f, 0.2f, 0.13f);
    static readonly Color ChosenColor = new Color(0.153f, 0.42f, 0.62f);
    static readonly Color LightColor = new Color(0.95f, 0.6f, 0.05f);

    private readonly HashSet<int> removedOptions = new HashSet<int>();
    private bool twoAnswers;                   // Doble Personalidad
    private int firstChoice = -1;
    private bool replacingQuestion;            // la pregunta que viene sustituye a la actual en la misma ronda
    private bool easyQuestion;                 // Ryū no Iki: 3 opciones, vocales y sin modificador del acto
    private int forcedKana = -1;
    private int postponedKana = -1;            // Falsa Elección: la descartada y la ronda en la que vuelve
    private int postponedRound;
    private bool postponedBlocked;

    void ForgetBookmarkQuestions()
    {
        replacingQuestion = easyQuestion = twoAnswers = false;
        forcedKana = postponedKana = -1;
    }

    public bool Ready => currentOptions.Count > 0 && !hasAnswered && !isDrawing && !isTyping && !GameManager.Instance.isGameOver;
    public bool QuestionBlocked => false;   // la aplazada bloquea su ronda entera (RoundRules.blocked)
    public void PrepareQuestion() { }

    public int Kana => correctIndex;
    public string QuestionText(int kana) => subject.Question(kana);
    public string AnswerText(int kana) => subject.Answer(kana);

    // Primero de los que salen en el acto; si no quedan, cualquiera
    public int OtherKana(int[] except)
    {
        HashSet<string> used = new HashSet<string>(except.Select(AnswerText));
        List<int> free = subject.ForAct(GameManager.Instance.run.act).Where(k => !used.Contains(AnswerText(k))).ToList();
        if (free.Count == 0) free = subject.All.Where(k => !used.Contains(AnswerText(k))).ToList();
        return free.Count > 0 ? free[RunRandom.Level.Range(0, free.Count)] : -1;
    }

    List<int> WrongOptions() => Enumerable.Range(0, currentOptions.Count).Where(i => currentOptions[i] != correctAnswer && !removedOptions.Contains(i)).ToList();

    public int WrongKana()
    {
        List<int> wrong = WrongOptions();
        if (wrong.Count == 0) return -1;
        string letter = currentOptions[wrong[RunRandom.Level.Range(0, wrong.Count)]];
        return subject.All.First(k => AnswerText(k) == letter);
    }

    public int WrongCount => WrongOptions().Count;
    public int OptionCount => currentOptions.Count - removedOptions.Count;

    public List<int> RemoveWrong(int count)
    {
        foreach (int i in WrongOptions().OrderBy(_ => RunRandom.Level.Value).Take(count))
        {
            removedOptions.Add(i);
            if (firstChoice == i) firstChoice = -1;
            CurrentRow.GetChild(i).GetComponent<Button>().interactable = false;
            FadeText(OptionText(i), 0f);
        }
        return new List<int> { correctIndex };
    }

    public void AddWeight(int kana, int amount) => subject.AddWeight(kana, amount);

    static void FadeText(TextMeshProUGUI tmp, float alpha)
    {
        tmp.DOKill();
        DOTween.ToAlpha(() => tmp.color, c => tmp.color = c, alpha, 0.35f).SetTarget(tmp).SetLink(tmp.gameObject);
    }

    public void Light(bool correct)
    {
        List<int> options = correct
            ? Enumerable.Range(0, currentOptions.Count).Where(i => currentOptions[i] == correctAnswer).ToList()
            : WrongOptions().Where(i => OptionText(i).color != LightColor).ToList();
        if (options.Count == 0) return;

        TextMeshProUGUI tmp = OptionText(options[RunRandom.Level.Range(0, options.Count)]);
        tmp.color = LightColor;
        tmp.fontStyle = FontStyles.Bold;
        tmp.transform.DOPunchScale(tmp.transform.localScale * 0.3f, 0.5f, 4).SetLink(tmp.gameObject);
    }

    public void AllowTwoAnswers()
    {
        twoAnswers = true;
        firstChoice = -1;
    }

    public void SkipQuestion()
    {
        hasAnswered = true;
        StopTimer();
        StartCoroutine(ProceedToNextQuestion(0.5f));
    }

    // La descartada tiene que caber en lo que queda de acto
    public int AlternativeQuestion()
    {
        if (postponedKana >= 0 || GameManager.Instance.run.round >= GameManager.Instance.RoundsInCurrentAct) return -1;
        if (alternativeFor != GameManager.Instance.run.round || alternative < 0 || AnswerText(alternative) == correctAnswer)
        {
            alternativeFor = GameManager.Instance.run.round;
            alternative = OtherKana(new[] { correctIndex });
        }
        return alternative;
    }
    private int alternative = -1, alternativeFor = -1;

    public void ChooseQuestion(int chosen, int postponed, bool blockBookmarks)
    {
        postponedKana = postponed;
        postponedBlocked = blockBookmarks;
        postponedRound = Mathf.Min(GameManager.Instance.run.round + RunRandom.Level.Range(2, 4), GameManager.Instance.RoundsInCurrentAct);
        if (chosen != correctIndex) ReplaceQuestion(chosen, false);
    }

    // La más fácil: una del acto 1 (una vocal, en los kana), la que menos fallas
    public void MakeEasier()
    {
        int kana = subject.ForAct(1).Where(k => k != correctIndex)
            .OrderBy(k => subject.Weight(k)).ThenBy(_ => RunRandom.Level.Value).First();
        ReplaceQuestion(kana, true);
    }

    void ReplaceQuestion(int kana, bool easy)
    {
        hasAnswered = true;
        StopTimer();
        StartCoroutine(ReplaceQuestionRoutine(kana, easy));
    }

    IEnumerator ReplaceQuestionRoutine(int kana, bool easy)
    {
        yield return EraseKana();
        if (GameManager.Instance.isGameOver) yield break;
        forcedKana = kana;
        easyQuestion = easy;
        replacingQuestion = true;
        GameManager.Instance.canPaint = true;
    }

    IEnumerator ProceedToNextQuestion(float wait)
    {
        // Un momento para ver el resultado. El viaje de la goma hasta el kana cuenta como parte de la espera
        yield return ReadFeedback(Mathf.Max(0f, wait - (deskEraser != null ? deskEraser.TravelTime : 0f)));

        // Si se ha perdido toda la vida, la hoja pasa con el kana y su comentario escritos, y Update la limpia después
        if (GameManager.Instance.isGameOver)
            yield break;

        // La fila respondida se apaga y se desactiva, conservando sus colores (verde, rojo, gris) y la correcta agrandada
        if (rows.Count > 0)
            StartCoroutine(FadeRow(CurrentRow));

        // Borrado con goma: una sola pasada de izquierda a derecha sobre todo el kana
        FadeFeedback(0f, deskEraser != null ? deskEraser.TravelTime : 0f);   // cuando llega la goma
        yield return EraseKana();

        if (GameManager.Instance.run.round >= GameManager.Instance.RoundsInCurrentAct && BookmarkPlay.FailsAct())
            yield break;

        // Cada pregunta es una ronda, aciertes o falles. Al acabar la última del acto, vuelve el selector.
        if (GameManager.Instance.CompleteRound())
        {
            yield return WaitForEraser();
            EndAct();
            yield break;
        }

        // Página llena: la siguiente ronda empieza en la primera fila de una página nueva
        if (rows.Count > 0 && RowIndexForRound(GameManager.Instance.run.round) == 0)
        {
            yield return WaitForEraser();
            yield return TurnPageForRows();
        }

        // Generar la siguiente pregunta
        GameManager.Instance.canPaint = true;

    }

    // Acto superado: volver al selector de nivel con un paso de página.
    void EndAct()
    {
        ForgetBookmarkQuestions();

        HUDManager.Instance.ShowLevelSelectorAfterAct(() =>
        {
            ClearAllRows();
            answerContainer.SetActive(false);
        });
    }

    void ResetLevelState()
    {
        currentOptions.Clear();
        correctAnswer = "";
        hasAnswered = false;
        ForgetBookmarkQuestions();
        isDrawing = false;
        timerRoutine = null;
        HideTimer();
        StopTyping();

        // La partida nueva empieza sin historial de repeticiones
        historyAct = -1;
        ClearHistory();

        ClearAllRows(); // ← Restablece visualmente
    }

}


