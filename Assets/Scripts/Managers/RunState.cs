// Progreso de la partida actual: en qué acto y en qué ronda va el jugador, y lo que lleva encima.
// Vive en GameManager. De momento no se reinicia al perder toda la vida.
[System.Serializable]
public class RunState
{
    public int act = 1;    // 1, 2, 3... El acto del jefe va después del último acto normal
    public int round = 1;  // ronda dentro del acto, empieza en 1

    // Moneda de la partida (ver Economy). Se gana respondiendo y se gasta en la tienda.
    public int currency = 0;
    // Marcapáginas (comodines): recuperan vida. Se compran en la tienda.
    public int bookmarks = 0;

    // Aciertos seguidos en los tests, para las recompensas por racha
    public int streak = 0;
    // Vida al empezar el acto actual, para la recompensa de fin de acto
    public int lifeAtActStart = 10;

    // Última página que no es un acto (tienda o repaso): no se ofrecen dos seguidas
    public LevelType lastExtraPage = LevelType.HiraganaTest;
    public bool lastPageWasExtra = false;

    // Jefe del acto final, elegido al azar al llegar a él
    public BossType boss = BossType.None;

    public void Reset()
    {
        act = 1;
        round = 1;
        currency = 0;
        bookmarks = 0;
        streak = 0;
        lifeAtActStart = 10;
        lastPageWasExtra = false;
        boss = BossType.None;
    }
}
