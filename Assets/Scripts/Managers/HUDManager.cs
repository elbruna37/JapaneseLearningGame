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
    [SerializeField] private GameObject reviewMode;     // Review (PatternLevel)
    [SerializeField] private GameObject bossMode;       // Boss (BossLevel)

    public GameObject LifeHUD;
    [SerializeField] private TextMeshProUGUI lifeText;
    // {0} es la vida y {1} la vida máxima: se lee como la nota de un examen
    [SerializeField] private string lifeFormat = "{0}/{1}";
    private int lastLifeShown = -1; // para no reescribir el texto en cada frame

    [Header("Game over")]
    [SerializeField] private Color gameOverColor = new Color(0.55f, 0.05f, 0.05f);
    [Tooltip("Segundos que se sigue viendo la página del nivel antes de pasar a la del final")]
    [SerializeField] private float endPageDelay = 1f;
    [SerializeField] private float gameOverMinTime = 0.5f; // evita que el clic del fallo cuente como "continuar"
    [Header("Victoria")]
    [SerializeField] private Color victoryColor = new Color(0.29f, 0.45f, 0.24f);
    private bool showingGameOver = false;
    [Tooltip("Lo que se escribe en las dos páginas al acabar la partida")]
    [SerializeField] private EndPages endPages;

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
    [Tooltip("Los apartados del glosario, en la página derecha del menú")]
    [SerializeField] private RectMask2D[] masksGlossaryMenu;
    [Tooltip("El botón Glossary del menú: al volver del glosario queda como pulsado, con sus apartados a la vista")]
    [SerializeField] private TextSwitcher glossaryButton;
    [SerializeField] private GlossaryPage glossary;
    [Tooltip("El botón Start del menú: al acabar una partida se vuelve con su apartado ya abierto")]
    [SerializeField] private TextSwitcher startButton;

    [Header("Guardado y salir")]
    [Tooltip("El botón Load del menú: se ve apagado si no hay partida guardada")]
    [SerializeField] private CanvasGroup loadButton;
    [SerializeField, Range(0f, 1f)] private float loadDisabledAlpha = 0.35f;
    [Tooltip("Pregunta de la página derecha del menú, con sus botones de sí y no")]
    [SerializeField] private GameObject confirmPanel;
    [SerializeField] private TextMeshProUGUI confirmText;
    [SerializeField] private RectMask2D[] masksConfirm;
    [SerializeField, TextArea] private string quitQuestion = "¿Seguro que quieres salir?";
    [SerializeField, TextArea] private string newRunQuestion = "Tienes una partida guardada. ¿Borrarla y empezar otra?";
    [Header("Nivel 1")]
    [Tooltip("El botón Nivel 1 del menú: se ve apagado hasta que se vence al jefe del tutorial")]
    [SerializeField] private CanvasGroup level1Button;
    private System.Action onConfirm;   // lo que se hace si se responde que sí

    private GraphicRaycaster[] pageRaycasters; // los clics de los Canvas de las páginas
    private bool leavingMenu = false; // evita salir dos veces del menú con un doble clic
    // Tapa el texto entero: tiene que pasar del ancho de la máscara más ancha (Tutorial, 1.3017).
    // Desde Unity 6.7 el padding se mide en la escala de la máscara, no en la del Canvas
    private Vector4 originalPadding = new Vector4(0, 0, 1.31f, 0);

    private void Awake()
    {
        Instance = this;
        UpdateLifeDisplay();
    }

    private void Start()
    {
        pageRaycasters = new[] { canvasMenu, canvasTutorial, canvasLife, canvasLevelSelector, glossary.gameObject }
            .SelectMany(canvas => canvas.GetComponentsInChildren<GraphicRaycaster>(true)).ToArray();

        GameManager.Instance.GameOver += OnGameOver;

        // Sin escribir hasta que se abra el libro: el padding guardado en la escena no llega a taparlos
        HideMasks(masksMainMenu);
        HideSubmenus();

        confirmPanel.SetActive(false);
        RefreshLoadButton();
        RefreshLevel1Button();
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

        // Partida acabada, con la página del nivel todavía a la vista: se queda como estaba y no se puede pulsar
        if (GameManager.Instance.keepLevelPage)
        {
            foreach (GraphicRaycaster raycaster in pageRaycasters)
                raycaster.enabled = false;
            return;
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

    // Lo que abren los botones del menú en la página derecha
    void HideSubmenus()
    {
        HideMasks(masksStartMenu);
        HideMasks(masksGlossaryMenu);
    }

    public void StartPressed()
    {
        CloseConfirm();
        HideMasks(masksGlossaryMenu);
        AnimateMasks(masksStartMenu, 0.5f, 0.5f, 1f, false);
    }

    // Botón Glossary: escribe sus apartados
    public void GlossaryPressed()
    {
        CloseConfirm();
        HideMasks(masksStartMenu);
        AnimateMasks(masksGlossaryMenu, 0.3f, 0.25f, 0.8f, false);
    }

    // Los apartados del glosario. 'section' es un GlossarySection (los botones de la escena solo pueden pasar números)
    public void OpenGlossary(int section)
    {
        if (leavingMenu) return;
        leavingMenu = true;
        AnimatorController.Instance.PasarVariasPaginas(() =>
        {
            LeaveMenu();
            glossary.Open((GlossarySection)section);
        },
        () => leavingMenu = false);
    }

    // Botón Volver del glosario
    public void CloseGlossary()
    {
        if (AnimatorController.Instance.IsTurningPages) return;
        AnimatorController.Instance.VolverAlMenu(() =>
        {
            glossary.Close();
            ShowMasks(masksGlossaryMenu);
            ShowMainMenu();
            glossaryButton.Select();
        });
    }

    // Botón Tutorial: partida nueva. Si hay una guardada se perdería, así que antes pregunta
    public void StartTutorial() => StartLevel(CourseLevel.Tutorial);

    // Botón Nivel 1: igual que el del tutorial, pero solo si ya se ha completado
    public void StartLevel1() => StartLevel(CourseLevel.N5);

    void StartLevel(CourseLevel level)
    {
        if (leavingMenu || !PlayerProgress.IsUnlocked(level)) return;
        if (SaveGame.Exists) Ask(newRunQuestion, () => StartNewRun(level));
        else StartNewRun(level);
    }

    void StartNewRun(CourseLevel level)
    {
        if (leavingMenu) return;
        GameManager.Instance.NewRun(level);
        OpenSelector();
    }

    // Botón Load: sigue la partida guardada por el selector en el que se dejó
    public void LoadPressed()
    {
        if (leavingMenu) return;
        if (GameManager.Instance.LoadRun()) OpenSelector();
        else RefreshLoadButton();
    }

    // Botón Quit del menú: cierra el juego. La partida ya está guardada
    public void QuitPressed() => Ask(quitQuestion, QuitGame);

    static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public bool IsInSelector => canvasLevelSelector.activeInHierarchy && !GameManager.Instance.isGameOver;

    // Botón Salir del selector: guarda la partida y pasa las hojas hacia atrás hasta el menú
    public void SaveAndExit()
    {
        if (!IsInSelector || AnimatorController.Instance.IsTurningPages) return;
        GameManager.Instance.SaveRun();

        AnimatorController.Instance.VolverAlMenu(() =>
        {
            GameManager.Instance.LeaveRun();
            canvasLevelSelector.SetActive(false);
            canvasLife.SetActive(false);
            HideSubmenus();
            ShowMainMenu();
            TextSwitcher.DeselectCurrent();
        });
    }

    // Quita el menú y lo deja sin escribir
    void LeaveMenu()
    {
        HideMasks(masksMainMenu);
        HideSubmenus();
        CloseConfirm();
        canvasMenu.SetActive(false);
    }

    // El menú ya escrito, sin animación
    void ShowMainMenu()
    {
        CloseConfirm();
        ShowMasks(masksMainMenu);
        RefreshLoadButton();
        RefreshLevel1Button();
        canvasMenu.SetActive(true);
    }

    void RefreshLoadButton() => SetMenuButton(loadButton, SaveGame.Exists);
    void RefreshLevel1Button() => SetMenuButton(level1Button, PlayerProgress.IsUnlocked(CourseLevel.N5));

    // Apagado no se puede pulsar ni reacciona al ratón
    void SetMenuButton(CanvasGroup button, bool available)
    {
        button.alpha = available ? 1f : loadDisabledAlpha;
        button.interactable = button.blocksRaycasts = available;
    }

    // ---------- Pregunta de sí o no, en la página derecha del menú ----------

    void Ask(string question, System.Action yes)
    {
        onConfirm = yes;
        confirmText.text = question;
        HideSubmenus();
        HideMasks(masksConfirm);
        confirmPanel.SetActive(true);
        AnimateMasks(masksConfirm, 0.1f, 0.25f, 0.6f, false);
    }

    void CloseConfirm()
    {
        onConfirm = null;
        HideMasks(masksConfirm);
        confirmPanel.SetActive(false);
    }

    public void ConfirmYes()
    {
        System.Action yes = onConfirm;
        onConfirm = null;   // un doble clic no lo hace dos veces
        yes?.Invoke();
    }

    public void ConfirmNo()
    {
        CloseConfirm();
        TextSwitcher.DeselectCurrent();
    }

    // Pasa del menú al selector de nivel, con la partida ya en marcha
    void OpenSelector()
    {
        leavingMenu = true;
        inQuestions = false;
        UpdateLifeDisplay();

        AnimatorController.Instance.PasarVariasPaginas(() =>
        {
            LeaveMenu();
            canvasLife.SetActive(true);
            canvasLevelSelector.SetActive(true);
            GameManager.Instance.SaveRun();
        },
        () => leavingMenu = false);
    }
    // Abre la página de nivel (Tutorial) con el modo del tipo de nivel elegido.
    // El test de kana usa LevelManager.currentScript para saber si es hiragana o katakana.
    public void ShowLevel(LevelType type)
    {
        bool kanaTest = type == LevelType.Test || type == LevelType.Writing;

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
            GameManager.Instance.SaveRun();
        });
    }

    // =========================
    // GAME OVER
    // =========================

    void OnGameOver()
    {
        if (showingGameOver) return;
        StartCoroutine(EndSequence(gameOverColor, false));
    }

    // Jefe vencido: como el game over, pero aprobado y con el nivel desbloqueado
    public void ShowVictory()
    {
        if (showingGameOver) return;
        StartCoroutine(EndSequence(victoryColor, true));
    }

    IEnumerator EndSequence(Color color, bool won)
    {
        showingGameOver = true;
        GameManager.Instance.keepLevelPage = true;

        // 1) Un momento para ver la última respuesta, y se pasa a una hoja en blanco con el final:
        //    a la derecha, la nota (suspenso o aprobado); a la izquierda, las estadísticas de la partida
        yield return new WaitForSeconds(endPageDelay);
        LevelGenerator test = kanaTestMode != null ? kanaTestMode.GetComponent<LevelGenerator>() : null;
        while (test != null && test.isActiveAndEnabled && test.ShowingFeedback) yield return null;   // da tiempo a leer el último fallo

        bool turned = false;
        AnimatorController.Instance.NextRound(TipoDePagina.Blanca, TipoDePagina.Blanca, () =>
        {
            GameManager.Instance.keepLevelPage = false;   // la hoja ya lleva impreso el nivel: puede limpiarse
            inQuestions = false;
            endPages.Show(GameManager.Instance.lastRun, color, won);
        },
        () => turned = true);
        while (!turned) yield return null;

        // 2) Esperar a que el jugador haga clic (o toque la pantalla)
        yield return new WaitForSeconds(gameOverMinTime);

        while (!Input.GetMouseButtonDown(0) && !(Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began))
            yield return null;

        // 3) Pasar las páginas hacia atrás hasta el menú, que llega ya escrito y con el apartado de Start abierto:
        //    para empezar otra partida basta con pulsar Tutorial
        AnimatorController.Instance.VolverAlMenu(() =>
        {
            endPages.Hide();
            canvasTutorial.SetActive(false);
            canvasLife.SetActive(false);
            HideMasks(masksGlossaryMenu);
            ShowMasks(masksStartMenu);
            ShowMainMenu();
            startButton.Select();
        },
        () => showingGameOver = false);
    }
}
