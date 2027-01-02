using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;


    public bool isGameOver = true;
    public bool backToMenu = false;
    public bool isInMenu = true;
    public bool canPaint = false;
    // Al acabar la partida, la página del nivel sigue escrita hasta que se pasa (ver HUDManager.EndSequence)
    [System.NonSerialized] public bool keepLevelPage = false;
    // Aviso a los niveles: la partida ha acabado y hay que limpiar la página
    public bool LevelMustClear => isGameOver && !isInMenu && !keepLevelPage;

    public int life = 10;

    [Header("Progresión")]
    // Rondas (preguntas) de cada acto. Al responder la última se pasa página y vuelve el selector de nivel.
    // Por ahora 3 actos; para añadir más, basta con añadir números aquí o en el inspector.
    [SerializeField] private int[] roundsPerAct = { 10, 10, 15 };
    [Tooltip("Las del nivel 1. Cada acto añade un tema de su glosario")]
    [SerializeField] private int[] level1RoundsPerAct = { 10, 12, 13, 15 };
    int[] RoundsPerAct => run.level == CourseLevel.Tutorial ? roundsPerAct : level1RoundsPerAct;

    public RunState run = new RunState();
    // Cómo acabó la última partida: 'run' ya está a cero cuando se enseña el final
    public RunSummary lastRun;

    [Tooltip("Para probar: todas las partidas nuevas usan esta semilla. Con 0, cada una tiene la suya")]
    [SerializeField] private int fixedSeed = 0;

    [Header("Jefe final")]
    // Tras el último acto normal viene el acto del jefe (con 3 actos, el acto 4), cuyo único nivel es un jefe
    // elegido al azar. Superarlo desbloquea el Nivel 1 (N5).
    [SerializeField] private bool bossActEnabled = true;

    [Header("Economía (tienda y marcapáginas)")]
    public EconomySettings economy = new EconomySettings();

    const int BaseMaxLife = 10;
    public static int MaxLife => Mathf.Max(1, BaseMaxLife - Instance.run.bookmarkState.maxLifeLost);   // Bakeneko la baja

    // Actos normales (sin contar el del jefe)
    public int ActCount => RoundsPerAct.Length;
    // Número del acto del jefe: el siguiente al último acto normal
    public int BossAct => ActCount + 1;
    // El nivel 1 todavía no tiene jefe: se queda en su último acto
    bool HasBoss => bossActEnabled && run.level == CourseLevel.Tutorial;
    public bool IsBossAct => HasBoss && run.act == BossAct;
    bool IsReviewAct => run.act == RunState.FirstAct;
    // Ahora toca un repaso: el acto 0 es solo eso, y en el tutorial hay uno obligatorio antes de cada acto
    public bool IsReviewNext => IsReviewAct || run.reviewPending;
    public int RoundsInCurrentAct => RoundsPerAct.Length == 0 ? 1 : RoundsPerAct[Mathf.Clamp(run.act - 1, 0, RoundsPerAct.Length - 1)];

    // Se lanza una vez cuando la vida llega a 0. HUDManager lo escucha para mostrar el game over.
    public event System.Action GameOver;

    //bools de control
    public bool menuIsReady;

    [SerializeField] private float delayBeforeOpenBook = 1.5f;
    [SerializeField] private float delayBeforeFirstQuestion = 0.5f;


    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }

        Application.targetFrameRate = 60;

        life = 10;
        run.act = RunState.FirstAct;   // la escena tiene guardado otro valor
    }

    void Start()
    {
        BookmarkUnlocks.CheckSaved();
    }

    private void Update()
    {
        // Tiempo de la partida: no corre en el menú ni con la ventana en segundo plano
        if (!isGameOver && Application.isFocused) run.seconds += Time.deltaTime;

        if (life <= 0)
        {
            BookmarkUnlocks.RunLost();
            EndRun();
            GameOver?.Invoke();
        }
    }

    // La partida ha acabado, perdida o ganada: se pierden yenes, marcapáginas y progreso, y la siguiente empieza de cero.
    // Los pesos de los kana (KanaStats) y lo desbloqueado (PlayerProgress) no están en RunState y se conservan siempre.
    void EndRun()
    {
        lastRun = new RunSummary(run, IsBossAct);
        SaveGame.Delete();
        CloseRun();
    }

    // Deja de haber partida en curso. Si estaba guardada, lo sigue estando
    void CloseRun()
    {
        isGameOver = true;   // los niveles limpian su página
        backToMenu = true;
        run.Reset();
        life = MaxLife;
        Economy.NotifyReset(run);
    }

    // =========================
    // EMPEZAR, GUARDAR Y CARGAR
    // =========================

    public void NewRun(CourseLevel level)
    {
        run.Reset();
        run.level = level;
        run.seed = fixedSeed != 0 ? fixedSeed : RunRandom.NewSeed();
        run.bookmarkRandom = RunRandom.For(RandomStream.Bookmarks);
        life = MaxLife;
        Debug.Log("Partida nueva: " + level.DisplayName() + ". Semilla: " + run.seed);
        BeginRun();
    }

    // Sigue la partida guardada. Devuelve false si no hay
    public bool LoadRun()
    {
        if (!SaveGame.TryLoad(out RunState saved, out int savedLife)) return false;

        saved.finishedRuns = run.finishedRuns + 1;
        saved.bookmarks.RemoveAll(id => BookmarkCatalog.Get(id) == null);   // alguno que ya no exista en el juego
        run = saved;
        life = Mathf.Min(savedLife, MaxLife);
        Debug.Log("Partida cargada. Semilla: " + run.seed + ", acto " + run.act);
        BeginRun();
        return true;
    }

    void BeginRun()
    {
        isGameOver = false;
        isInMenu = false;
        Economy.NotifyReset(run);
    }

    // Solo desde el selector de nivel: lo que pasa dentro de un nivel no se guarda
    public void SaveRun()
    {
        if (!isGameOver) SaveGame.Save(run, life);
    }

    // Vuelve al menú con la partida ya guardada
    public void LeaveRun()
    {
        CloseRun();
        isInMenu = true;   // no hay ningún nivel abierto que limpiar
    }

    // Al cerrar la ventana en el selector, por si se ha comprado algo desde la última vez que se guardó
    void OnApplicationQuit()
    {
        if (HUDManager.Instance != null && HUDManager.Instance.IsInSelector) SaveRun();
    }

    // Se llama al responder una pregunta (una ronda). Devuelve true si con ella se ha acabado el acto.
    public bool CompleteRound()
    {
        run.round++;

        if (run.round <= RoundsInCurrentAct)
            return false;

        CompleteAct();
        return true;
    }

    // Pasa al acto siguiente (o repite el último, que todavía no hay final) y vuelve a la ronda 1.
    // Lo usa CompleteRound al acabar la última ronda, y los niveles que se juegan de una vez, como parejas.
    public void CompleteAct()
    {
        run.page++;
        BookmarkPlay.ActCompleted();
        BookmarkUnlocks.ActCompleted();

        // Recompensa de moneda según la vida que se ha perdido en el acto
        Economy.RewardActCompleted(run, life, economy);

        if (run.act < ActCount)
        {
            run.act++;
            Debug.Log("Acto " + (run.act - 1) + " completado. Empieza el acto " + run.act);
        }
        else if (HasBoss && run.act == ActCount)
        {
            // Tras el último acto normal llega el jefe, elegido al azar entre los que hay
            run.act = BossAct;
            run.boss = BossCatalog.PickRandom();
            Debug.Log("Último acto completado. Empieza el acto del jefe: " + run.boss);
        }
        else
        {
            // Todavía no hay final: se repite el último acto
            Debug.Log("Último acto completado. De momento se repite el acto " + run.act);
        }

        BookmarkUnlocks.ActReached(run.act);
        run.reviewPending = run.level == CourseLevel.Tutorial;

        run.round = 1;
        run.lifeAtActStart = life;
        run.mistakesThisAct = 0;
        if (economy.rerollReset == RerollReset.EachAct) run.rerolls = 0;
        BookmarkPlay.ClearAct();
    }

    // Repaso acabado. En el acto 0 es lo único que hay y se pasa al 1, sin recompensa. En los demás, ya se puede jugar el acto.
    public void CompleteReview()
    {
        run.page++;
        run.reviewPending = false;
        if (IsReviewAct) run.act++;
    }

    // Lo llama BookmarkPlay con cada acierto
    public void RegisterHit()
    {
        run.hits++;
        run.hitStreak++;
        run.bestStreak = Mathf.Max(run.bestStreak, run.hitStreak);
    }

    // Lo llaman los niveles cada vez que el jugador falla (pierda o no vida)
    // 'letter' es el kana fallado, tal como se escribe (null si no es de un kana concreto)
    public void RegisterMistake(string letter = null)
    {
        run.mistakesThisAct++;
        run.mistakes++;
        run.hitStreak = 0;
        if (!string.IsNullOrEmpty(letter)) run.missedKana.Add(letter);
    }

    // Jefe superado: se desbloquea el Nivel 1 (N5) y la partida acaba: se vuelve al menú para empezar otra.
    // Lo llama BossLevel al ganar.
    public void CompleteBoss()
    {
        Debug.Log("Jefe " + run.boss + " superado. Se desbloquea " + CourseLevel.N5.DisplayName());
        PlayerProgress.Unlock(CourseLevel.N5);
        BookmarkUnlocks.ActCompleted();
        BookmarkUnlocks.BossDefeated();

        // El Nivel 1 se empieza desde el menú, en una partida nueva. Economy.RewardBossDefeated sigue sin usarse
        EndRun();
        HUDManager.Instance.ShowVictory();
    }



    public void LoadNextScene()
    {
        StartCoroutine(LoadNextSceneAndOpenBook());
    }

    IEnumerator LoadNextSceneAndOpenBook()
    {
        // Cargar la siguiente escena en el build settings y esperar a que esté lista
        // (antes se esperaban 1,5 s fijos contando desde el LoadScene)
        int currentSceneIndex = SceneManager.GetActiveScene().buildIndex;
        AsyncOperation load = SceneManager.LoadSceneAsync(currentSceneIndex + 1);

        while (!load.isDone)
            yield return null;

        // Pausa estética antes de abrir el libro, ya con la escena cargada
        yield return new WaitForSeconds(delayBeforeOpenBook);

        // Abrir el libro y esperar a que termine la animación (antes: 2 s fijos)
        bool bookOpened = false;
        AnimatorController.Instance.AbrirLibro(true, () => bookOpened = true);

        while (!bookOpened)
            yield return null;

        AnimatorController.Instance.PasarPagina();

        menuIsReady = true;
    }

    // Lo llama HUDManager cuando la página de preguntas ya está a la vista.
    // Antes el temporizador (3 s) arrancaba en StartTutorial, mientras el jugador
    // aún estaba en el selector de nivel.
    public void StartQuestions()
    {
        StartCoroutine(WaitToPaint());
    }

    IEnumerator WaitToPaint()
    {
        yield return new WaitForSeconds(delayBeforeFirstQuestion);

        if (!isGameOver)
            canPaint = true;
    }
}
