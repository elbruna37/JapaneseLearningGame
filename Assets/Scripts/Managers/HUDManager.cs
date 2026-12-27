using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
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
    // Todavía sin página en la escena: se pueden dejar vacíos mientras no se ofrezcan en el selector
    [SerializeField] private GameObject reviewMode;     // Review (ReviewLevel)
    [SerializeField] private GameObject bossMode;       // Boss (BossLevel)

    public GameObject LifeHUD;
    [SerializeField] private TextMeshProUGUI lifeText;
    // {0} es la vida y {1} la vida máxima: se lee como la nota de un examen
    [SerializeField] private string lifeFormat = "{0}/{1}";
    private int lastLifeShown = -1; // para no reescribir el texto en cada frame
    [SerializeField] private float lifeFadeTime = 0.25f; // fundido de la vida al pasar página
    private CanvasGroup lifeGroup;
    private float lifeTargetAlpha = 1f;

    [Header("Game over")]
    // Opcionales: si los dejas vacíos se crean por código en las páginas del tutorial.
    // Si prefieres diseñarlos en el editor, crea dos TextMeshPro y arrástralos aquí.
    [SerializeField] private TextMeshProUGUI gameOverLeftText;   // "GAME", página izquierda
    [SerializeField] private TextMeshProUGUI gameOverRightText;  // "OVER", página derecha
    [SerializeField] private Color gameOverColor = new Color(0.55f, 0.05f, 0.05f);
    [SerializeField] private float gameOverMinTime = 0.5f; // evita que el clic del fallo cuente como "continuar"
    private bool showingGameOver = false;

    [Header("Progreso")]
    // El acto va dentro de LifeHUD: se ve, se esconde y se desvanece junto con la vida.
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
    // El texto de la página derecha se borra antes de levantar la primera hoja: si no, asoma por encima de ella
    [SerializeField] private float startMenuHideTime = 0.25f;
 
    private bool startingTutorial = false; // evita empezar dos veces con un doble clic
    private Vector4 originalPadding = new Vector4(0, 0, 1.3f, 0);

    private void Awake()
    {
        Instance = this;
        UpdateLifeDisplay();
    }

    private void Start()
    {
        lifeGroup = LifeHUD.GetComponent<CanvasGroup>();
        if (lifeGroup == null) lifeGroup = LifeHUD.AddComponent<CanvasGroup>();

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
        if (run.round != lastRoundShown || run.act != lastRoundActShown)
            UpdateRoundDisplay();

        // Mientras gira una hoja la vida se desvanece, y vuelve a aparecer al terminar
        // En NextRound se esconde cuando la hoja tapa la página izquierda; en los demás giros, desde el principio
        AnimatorController ac = AnimatorController.Instance;

        // run.act cambia al responder la última pregunta, con la página todavía a la vista:
        // el número se cambia cuando la hoja ya lo tapa (o cuando no hay ninguna hoja girando)
        bool turningPage = ac != null && ac.IsTurningPages;
        if (run.act != lastActShown && (!showLife || lifeGroup.alpha <= 0.01f || (!inQuestions && !turningPage)))
            UpdateActDisplay();

        bool turning = ac != null && (ac.IsLeftPageCovered || ac.IsTurningOtherPages);
        float targetAlpha = turning ? 0f : 1f;

        if (targetAlpha != lifeTargetAlpha)
        {
            lifeTargetAlpha = targetAlpha;
            lifeGroup.DOKill();
            lifeGroup.DOFade(targetAlpha, lifeFadeTime).SetEase(Ease.InOutSine).SetLink(LifeHUD);
        }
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
    void HideMasks(RectMask2D[] masks)
    {
        foreach (RectMask2D mask in masks)
        {
            if (mask == null) continue;
            DOTween.Kill(mask);
            mask.padding = originalPadding;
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

        AnimateMasks(masksStartMenu, 0f, 0f, startMenuHideTime, true);
        DOVirtual.DelayedCall(startMenuHideTime, TurnToLevelSelector).SetLink(gameObject);
    }

    void TurnToLevelSelector()
    {
        inQuestions = false;
        GameManager.Instance.isGameOver = false;
        GameManager.Instance.isInMenu = false;
        GameManager.Instance.life = GameManager.MaxLife;

        AnimatorController.Instance.PasarVariasPaginas(() =>
        {
            Debug.Log("Animación terminada");
            startingTutorial = false;
            canvasLife.SetActive(true);
            canvasLevelSelector.SetActive(true);
        },
        () =>
        {
            // El menú de la página izquierda no se borra: lo tapa la primera hoja, y ahí se quita
            HideMasks(masksMainMenu);
            canvasMenu.SetActive(false);
        });
    }
    // Abre la página de nivel (Tutorial) con el modo del tipo de nivel elegido.
    // El test de kana usa LevelManager.currentScript para saber si es hiragana o katakana.
    public void ShowLevel(LevelType type)
    {
        // Ocultar el selector antes de girar, para que la hoja no pase por encima de los botones
        canvasLevelSelector.SetActive(false);

        bool kanaTest = type == LevelType.HiraganaTest || type == LevelType.KatakanaTest || type == LevelType.Writing;
        showRound = kanaTest;
        if (kanaTestMode != null) kanaTestMode.SetActive(kanaTest);
        SetMode(pairsMode, type == LevelType.Pairs, "Pairs Mode");
        SetMode(reviewMode, type == LevelType.Review, "Review Mode");
        SetMode(bossMode, type == LevelType.Boss, "Boss Mode");

        AnimatorController.Instance.NextRound(type.PaginaIzquierda(), type.PaginaDerecha(), () =>
        {
            canvasTutorial.SetActive(true);
            inQuestions = true;

            // Empezar cuando la página ya está pasada
            GameManager.Instance.StartQuestions();
        });
    }

    static void SetMode(GameObject mode, bool active, string fieldName)
    {
        if (mode != null) mode.SetActive(active);
        else if (active) Debug.LogError("HUDManager: asigna '" + fieldName + "' en el inspector.");
    }

    // Al acabar un acto sin perder toda la vida: pasar página hacia delante y volver al selector de nivel
    // La página de preguntas desaparece cuando la hoja tapa la página izquierda ("Cubre Izquierda" en
    // el componente Libro), igual que las filas al pasar página a mitad de acto. 'onPageCovered' se llama en ese momento.
    public void ShowLevelSelectorAfterAct(System.Action onPageCovered)
    {
        // La ronda está en la página derecha, que es la que gira:
        // se esconde antes de empezar, si no se ve por encima de la hoja
        inQuestions = false;

        AnimatorController.Instance.NextRound(TipoDePagina.Blanca, TipoDePagina.Blanca, () =>
        {
            if (GameManager.Instance.isGameOver) return;
            canvasLevelSelector.SetActive(true);
        },
        () =>
        {
            onPageCovered?.Invoke();
            canvasTutorial.SetActive(false);
        });
    }

    // =========================
    // GAME OVER
    // =========================

    void OnGameOver()
    {
        if (showingGameOver) return;
        StartCoroutine(GameOverSequence());
    }

    IEnumerator GameOverSequence()
    {
        showingGameOver = true;
        inQuestions = false;

        // 1) "GAME" en la página izquierda y "OVER" en la derecha
        EnsureGameOverTexts();
        gameOverLeftText.gameObject.SetActive(true);
        gameOverRightText.gameObject.SetActive(true);

        // 2) Esperar a que el jugador haga clic (o toque la pantalla)
        yield return new WaitForSeconds(gameOverMinTime);

        while (!Input.GetMouseButtonDown(0) && !(Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began))
            yield return null;

        // 3) Quitar el game over y la página de preguntas
        gameOverLeftText.gameObject.SetActive(false);
        gameOverRightText.gameObject.SetActive(false);
        canvasTutorial.SetActive(false);
        canvasLife.SetActive(false);

        // 4) Pasar las páginas hacia atrás y, al terminar, volver a mostrar el menú.
        //    VolverAlMenu pone menuIsReady = true, y Update anima las máscaras del menú principal.
        AnimatorController.Instance.VolverAlMenu(() =>
        {
            canvasMenu.SetActive(true);
            showingGameOver = false;
        });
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
