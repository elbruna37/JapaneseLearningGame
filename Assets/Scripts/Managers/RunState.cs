// Progreso de la partida actual: en qué acto y en qué ronda va el jugador.
// Vive en GameManager y se reinicia al empezar partida y al perder toda la vida.
[System.Serializable]
public class RunState
{
    public int act = 1;    // 1, 2, 3...
    public int round = 1;  // ronda dentro del acto, empieza en 1

    public void Reset()
    {
        act = 1;
        round = 1;
    }
}
