// Progreso de la partida actual: en qué acto y en qué ronda va el jugador, y lo que lleva encima.
// Vive en GameManager, que lo reinicia entero al acabar la partida: al perder toda la vida o al vencer al jefe.
// SaveGame lo guarda tal cual en JSON: lo que se añada aquí se guarda solo, si es público y serializable.
[System.Serializable]
public class RunState
{
    // Nivel del juego al que se juega. Las partidas guardadas de antes no lo tienen: son del tutorial
    public CourseLevel level = CourseLevel.Tutorial;

    // Semilla de la partida: de ella sale todo el azar (ver RunRandom)
    public int seed;
    // Páginas superadas, contando los repasos. Cada una tiene su propio azar
    public int page = 0;
    public SeededRandom bookmarkRandom = new SeededRandom(1);

    // Partidas empezadas, cargadas o acabadas desde que se abrió el juego. Lo que un nivel recuerda de otra partida ya no vale
    public int finishedRuns = 0;

    // Toda partida empieza en el acto 0, que es solo un repaso. Al acabarlo se pasa al 1
    public const int FirstAct = 0;

    public int act = FirstAct;   // 0, 1, 2, 3... El acto del jefe va después del último acto normal
    public int round = 1;  // ronda dentro del acto, empieza en 1

    // Moneda de la partida (ver Economy). Se gana respondiendo y se gasta en la tienda.
    public int currency = 0;
    // Marcapáginas (comodines) que lleva el jugador, por id de BookmarkCatalog. Se compran en la tienda.
    public System.Collections.Generic.List<string> bookmarks = new System.Collections.Generic.List<string>();

    // Lo que los marcapáginas llevan apuntado (ver BookmarkPlay)
    public BookmarkState bookmarkState = new BookmarkState();

    // Ofertas de la tienda de este acto (se sortean una vez por acto) y las que ya se han comprado
    public int shopOffersAct = -1;
    public System.Collections.Generic.List<string> shopOffers = new System.Collections.Generic.List<string>();

    // Veces que se han cambiado las ofertas, para el precio de la siguiente (EconomySettings.rerollReset dice cuándo vuelve a 0)
    public int rerolls = 0;

    // Vida al empezar el acto actual, para la recompensa de fin de acto
    public int lifeAtActStart = 10;
    // Fallos en el acto actual, para la recompensa de acto sin fallos (no cuenta la vida recuperada)
    public int mistakesThisAct = 0;
    // Fallos de toda la partida, para las estadísticas del final, y el kana de cada uno (los que no son de un kana no están)
    public int mistakes = 0;
    public System.Collections.Generic.List<string> missedKana = new System.Collections.Generic.List<string>();
    // También para las estadísticas: aciertos, los que van seguidos y la mejor racha de la partida
    public int hits = 0;
    public int hitStreak = 0;
    public int bestStreak = 0;
    public float seconds = 0f;   // tiempo jugado

    // Última página que no es un acto (repaso): no se ofrecen dos seguidas
    public LevelType lastExtraPage = LevelType.Review;
    public bool lastPageWasExtra = false;
    // La escritura del último repaso: el nivel que viene justo después es de la misma
    public KanaScript reviewScript = KanaScript.Hiragana;

    // Jefe del acto final, elegido al azar al llegar a él
    public BossType boss = BossType.None;

    public void Reset()
    {
        finishedRuns++;
        level = CourseLevel.Tutorial;
        page = 0;
        act = FirstAct;
        round = 1;
        currency = 0;
        bookmarks.Clear();
        bookmarkState = new BookmarkState();
        shopOffersAct = -1;
        shopOffers.Clear();
        rerolls = 0;
        lifeAtActStart = 10;
        mistakesThisAct = 0;
        mistakes = 0;
        missedKana.Clear();
        hits = 0;
        hitStreak = 0;
        bestStreak = 0;
        seconds = 0f;
        lastPageWasExtra = false;
        reviewScript = KanaScript.Hiragana;
        boss = BossType.None;
    }
}
