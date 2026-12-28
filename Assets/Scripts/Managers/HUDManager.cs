using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class HUDManager : MonoBehaviour
{
    public static HUDManager Instance;

    public GameObject canvasMenu;
    public GameObject canvasTutorial;
    public GameObject canvasLife;
    public GameObject canvasLevelSelector;

    [Header("Modos de la página de nivel (hijos de Tutorial)")]
    // Solo uno está activo a la vez: así el Update de los demás no se ejecuta
    // (p. ej. en Parejas no se dibuja ningún kana aleatorio)
    [SerializeField] private GameObject kanaTestMode;   // RandomKana (LevelGenerator)
    [SerializeField] private GameObject pairsMode;      // Pairs (PairsLevel)
    // Todavía sin página en la escena: se puede dejar vacío mientras no se ofrezca en el selector
    [SerializeField] private GameObject reviewMode;     // Review (ReviewLevel)
    [SerializeField] private GameObject bossMode;       // Boss (BossLevel)

    public GameObject LifeHUD;
    [SerializeField] private TextMeshProUGUI lifeText;
    // {0} es la vida y {1} la vida máxima: se lee como la nota de un examen
    [SerializeField] private string lifeFormat = "{0}/{1}";
    private int lastLifeShown = -1; // para no reescribir el texto en cada frame

    [Header("Game over")]
    // Opcionales: si los dejas vacíos se crean por código en las páginas del tutorial.
    // Si prefieres diseñarlos en el editor, crea dos TextMeshPro y arrástralos aquí.
    [SerializeField] private TextMeshProUGUI gameOverLeftText;   // "GAME", página izquierda
    [SerializeField] private TextMeshProUGUI gameOverRightText;  // "OVER", página derecha
    [SerializeField] private Color gameOverColor = new Color(0.55f, 0.05f, 0.05f);
    [SerializeField] private string[] gameOverWords = { "GAME", "OVER" };
    [SerializeField] private float gameOverMinTime = 0.5f; // evita que el clic del fallo cuente como "continuar"
    [Header("Victoria")]
    // Se escribe en los mismos textos: 合格 es "aprobado"
    [SerializeField] private string[] victoryWords = { "合", "格" };
    [SerializeField] private Color victoryColor = new Color(0.29f, 0.45f, 0.24f);
    private bool showingGameOver = false;

    [Header("Progreso")]
    // El acto va dentro de LifeHUD: se ve y se esconde junto con la vida.
    // La ronda va en la página de preguntas. Pueden quedar vacíos.
    // {0} es el número; en la ronda, {1} es el total de rondas del acto.
    [SerializeField] private TextMeshProUGUI actText;
    [SerializeField] private TextMeshProUGUI roundText;
    [SerializeField] private string actFormat = "Acto: {0}";
    [SerializeField] private string roundFormat = "Ronda {0}/{1}";
    private int lastActShown = -1;
    private int lastRoundShown = -1;
    private int lastRoundActShown = -1; // el total de rondas depende del acto
    // true solo mientras se responden preguntas: desde que se abre la página de preguntas hasta que acaba la ronda
    private bool inQuestions = false;
    // La ronda solo se muestra en los tests; en parejas todavía no se cuentan rondas
    private bool showRound = true;

    public RectMask2D [] masksMainMenu;
    public RectMask2D [] masksStartMenu;
    [Tooltip("El botón Start del menú: al acabar una partida se vuelve con su apartado ya abierto")]
    [SerializeField] private TextSwitcher startButton;

    private GraphicRaycaster[] pageRaycasters; // los clics de los Canvas de las páginas
    private bool startingTutorial = false; // evita empezar dos veces con un doble clic
    private Vector4 originalPadding = new Vector4(0, 0, 1.3f, 0);

    private void Awake()
    {
        Instance = this;
        UpdateLifeDisplay();
    }

    private void Start()
    {
        pageRaycasters = new[] { canvasMenu, canvasTutorial, canvasLife, canvasLevelSelector }
            .SelectMany(canvas => canvas.GetComponentsInChildren<GraphicRaycaster>(true)).ToArray();

        GameManager.Instance.GameOver += OnGameOver;
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.GameOver -= OnGameOver;
    }

    void Update()
    {

        if (GameManager.Instance.menuIsReady)
        {
            GameManager.Instance.menuIsReady = false;

            AnimateMasks(masksMainMenu, 2f, 0.5f, 1f, false);
        }

        // La vida se muestra mientras haya partida en curso.
        // isGameOver es un estado que dura, no un aviso de un solo frame como canPaint,
        // así que ya no depende de qué script ejecute antes su Update.
        bool showLife = !GameManager.Instance.isGameOver;

        if (LifeHUD.activeSelf != showLife)
            LifeHUD.SetActive(showLife);

        if (showLife && GameManager.Instance.life != lastLifeShown)
            UpdateLifeDisplay();

        // La ronda solo se ve durante las preguntas (página de preguntas abierta y partida en curso):
        // no sale en el menú, en el selector de nivel ni en el game over
        SetActiveIfAssigned(roundText, showLife && inQuestions && showRound);

        RunState run = GameManager.Instance.run;
        // Al acabar el acto la ronda vuelve a 1, pero la página de preguntas se queda con la última hasta que se pasa
        bool actFinished = inQuestions && run.act != lastRoundActShown;
        if (!actFinished && (run.round != lastRoundShown || run.act != lastRoundActShown))
            UpdateRoundDisplay();

        // Mientras gira una hoja, lo que se ve en las páginas es una foto: no se puede pulsar
        AnimatorController ac = AnimatorController.Instance;
        bool turningPage = ac != null && ac.IsTurningPages;
        foreach (GraphicRaycaster raycaster in pageRaycasters)
            raycaster.enabled = !turningPage;

        // run.act cambia al responder la última pregunta, con la página todavía a la vista:
        // el número nuevo sale ya en la página siguiente (o cuando no hay ninguna hoja girando)
        bool oldPage = turningPage && !ac.IsPageChanged;
        if (run.act != lastActShown && (!showLife || (!inQuestions && !oldPage)))
            UpdateActDisplay();
    }

    static void SetActiveIfAssigned(TextMeshProUGUI text, bool active)
    {
        if (text != null && text.gameObject.activeSelf != active)
            text.gameObject.SetActive(active);
    }

    // Escriben el acto y la ronda en sus TextMeshPro (si están asignados en el inspector)
    void UpdateActDisplay()
    {
        lastActShown = GameManager.Instance.run.act;

        if (actText != null)
            actText.text = string.Format(actFormat, lastActShown);
    }

    void UpdateRoundDisplay()
    {
        RunState run = GameManager.Instance.run;
        lastRoundShown = run.round;
        lastRoundActShown = run.act;

        if (roundText != null)
            roundText.text = string.Format(roundFormat, run.round, GameManager.Instance.RoundsInCurrentAct);
    }

    public void UpdateLifeDisplay()
    {
        if (lifeText != null)
        {
            lastLifeShown = GameManager.Instance.life;
            lifeText.text = string.Format(lifeFormat, lastLifeShown, GameManager.MaxLife);
        }
    }

    void AnimateMasks(RectMask2D[] masks, float delayBeforeStart, float delayBetweenEach, float duration, bool reverse)
    {
        Debug.Log(reverse ? "Comenzando desaparicion menu" : "Comenzando aparicion menu");

        for (int i = 0; i < masks.Length; i++)
        {
            RectMask2D mask = masks[i];
            if (mask == null) continue;

            float totalDelay = delayBeforeStart + (i * delayBetweenEach);

            DOTween.Kill(mask); // si todavía se estaba escribiendo o borrando
            float startValue = reverse ? mask.padding.z : originalPadding.z;
            float endValue = reverse ? originalPadding.z : 0f;

            DOVirtual.Float(startValue, endValue, duration, value =>
            {
                if (mask != null)
                {
                    mask.padding = new Vector4(
                        originalPadding.x,
                        originalPadding.y,
                        value,
                        originalPadding.w
                    );
                }
            })
            .SetDelay(totalDelay)
            .SetEase(Ease.InOutCubic)
            .SetTarget(mask)
            .SetLink(mask.gameObject); // se mata si la máscara se destruye
        }
    }

    // Deja los textos sin escribir, listos para la próxima vez que se abra el menú
    void HideMasks(RectMask2D[] masks) => SetMasks(masks, originalPadding);

    // Los textos ya escritos, sin animación
    void ShowMasks(RectMask2D[] masks) =>
        SetMasks(masks, new Vector4(originalPadding.x, originalPadding.y, 0f, originalPadding.w));

    static void SetMasks(RectMask2D[] masks, Vector4 padding)
    {
        foreach (RectMask2D mask in masks)
        {
            if (mask == null) continue;
            DOTween.Kill(mask);
            mask.padding = padding;
        }
    }

    public void StartPressed()
    {
        AnimateMasks(masksStartMenu, 0.5f, 0.5f, 1f, false);
    }

    public void StartTutorial()
    {
        if (startingTutorial) return;
        startingTutorial = true;

        inQuestions = false;
        GameManager.Instance.isGameOver = false;
        GameManager.Instance.isInMenu = false;
        GameManager.Instance.life = GameManager.MaxLife;

        AnimatorController.Instance.PasarVariasPaginas(() =>
        {
            HideMasks(masksMainMenu);
            HideMasks(masksStartMenu);
            canvasMenu.SetActive(false);
            canvasLife.SetActive(true);
            canvasLevelSelector.SetActive(true);
        },
        () => startingTutorial = false);
    }
    // Abre la página de nivel (Tutorial) con el modo del tipo de nivel elegido.
    // El test de kana usa LevelManager.currentScript para saber si es hiragana o katakana.
    public void ShowLevel(LevelType type)
    {
        bool kanaTest = type == LevelType.HiraganaTest || type == LevelType.KatakanaTest || type == LevelType.Writing;

        AnimatorController.Instance.NextRound(type.PaginaIzquierda(), type.PaginaDerecha(), () =>
        {
            canvasLevelSelector.SetActive(false);

            showRound = kanaTest;
            if (kanaTestMode != null) kanaTestMode.SetActive(kanaTest);
            SetMode(pairsMode, type == LevelType.Pairs, "Pairs Mode");
            SetMode(reviewMode, type == LevelType.Review, "Review Mode");
            SetMode(bossMode, type == LevelType.Boss, "Boss Mode");

            canvasTutorial.SetActive(true);
            inQuestions = true;
        },
        // Empezar cuando la página ya está pasada
        () => GameManager.Instance.StartQuestions());
    }

    static void SetMode(GameObject mode, bool active, string fieldName)
    {
        if (mode != null) mode.SetActive(active);
        else if (active) Debug.LogError("HUDManager: asigna '" + fieldName + "' en el inspector.");
    }

    // Al acabar un acto sin perder toda la vida: pasar página hacia delante y volver al selector de nivel
    // 'clearPage' vacía la página de preguntas. Se llama antes de quitarla, cuando la hoja ya la lleva impresa.
    public void ShowLevelSelectorAfterAct(System.Action clearPage)
    {
        AnimatorController.Instance.NextRound(TipoDePagina.Blanca, TipoDePagina.Blanca, () =>
        {
            clearPage?.Invoke();
            inQuestions = false;
            canvasTutorial.SetActive(false);
            canvasLevelSelector.SetActive(!GameManager.Instance.isGameOver);
        });
    }

    // =========================
    // GAME OVER
    // =========================

    void OnGameOver()
    {
        if (showingGameOver) return;
        StartCoroutine(EndSequence(gameOverWords, gameOverColor));
    }

    // Jefe vencido: como el game over, pero con otras palabras
    public void ShowVictory()
    {
        if (showingGameOver) return;
        StartCoroutine(EndSequence(victoryWords, victoryColor));
    }

    IEnumerator EndSequence(string[] words, Color color)
    {
        showingGameOver = true;
        inQuestions = false;

        // 1) Una palabra en cada página: "GAME" y "OVER", o las de la victoria
        EnsureGameOverTexts();
        gameOverLeftText.text = words[0];
        gameOverRightText.text = words[1];
        gameOverLeftText.color = gameOverRightText.color = color;
        gameOverLeftText.gameObject.SetActive(true);
        gameOverRightText.gameObject.SetActive(true);

        // 2) Esperar a que el jugador haga clic (o toque la pantalla)
        yield return new WaitForSeconds(gameOverMinTime);

        while (!Input.GetMouseButtonDown(0) && !(Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began))
            yield return null;

        // 3) Pasar las páginas hacia atrás hasta el menú, que llega ya escrito y con el apartado de Start abierto:
        //    para empezar otra partida basta con pulsar Tutorial
        AnimatorController.Instance.VolverAlMenu(() =>
        {
            gameOverLeftText.gameObject.SetActive(false);
            gameOverRightText.gameObject.SetActive(false);
            canvasTutorial.SetActive(false);
            canvasLife.SetActive(false);
            ShowMasks(masksMainMenu);
            ShowMasks(masksStartMenu);
            canvasMenu.SetActive(true);
            startButton.Select();
        },
        () => showingGameOver = false);
    }

    void EnsureGameOverTexts()
    {
        if (gameOverLeftText == null)
            gameOverLeftText = CreatePageText(canvasTutorial.transform.Find("LeftPageCanvas"), "GAME");

        if (gameOverRightText == null)
            gameOverRightText = CreatePageText(canvasTutorial.transform.Find("RightPageCanvas"), "OVER");
    }

    // Crea un texto centrado que ocupa el centro de una página y se ajusta solo de tamaño
    TextMeshProUGUI CreatePageText(Transform page, string content)
    {
        GameObject go = new GameObject("GameOver_" + content, typeof(RectTransform));
        go.transform.SetParent(page, false);

        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0.1f, 0.35f);
        rt.anchorMax = new Vector2(0.9f, 0.65f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;   // el canvas es world space: mejor que un tamaño fijo
        tmp.fontSizeMin = 0f;
        tmp.fontSizeMax = 1000f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = gameOverColor;
        tmp.raycastTarget = false;
        if (lifeText != null) tmp.font = lifeText.font; // misma fuente que el resto del HUD

        go.SetActive(false);
        return tmp;
    }
}
