using UnityEngine;

// Página del jefe final (acto del jefe). Todavía no tiene objetos en la escena ni se ofrece en el selector:
// esta clase conecta la lógica de cada jefe con la vida, los pesos de los kana y el desbloqueo del Nivel 1.
// La interfaz (tablero, botones) llamará a OnMarubatsuAnswer / OnBokeshiPick.
public class BossLevel : MonoBehaviour
{
    [Header("Marubatsu")]
    [Tooltip("Vidas que se pierden si el cuaderno hace tres en raya (después se reparte otro tablero)")]
    [SerializeField] private int livesLostOnNotebookWin = 3;
    [Tooltip("Probabilidad de que el cuaderno juegue bien en cada turno (1 = imbatible)")]
    [SerializeField, Range(0f, 1f)] private float notebookSkill = 0.6f;

    [Header("Bōkeshi")]
    [SerializeField] private int bokeshiRounds = 3;
    [SerializeField] private int bokeshiGridSize = 15;

    public BossType Type { get; private set; }
    public KanaScript Script { get; private set; }
    public MarubatsuBoss Marubatsu { get; private set; }
    public BokeshiBoss Bokeshi { get; private set; }

    bool finished;

    void OnEnable()
    {
        StartBoss();
    }

    public void StartBoss()
    {
        RunState run = GameManager.Instance.run;
        if (run.boss == BossType.None)
            run.boss = BossCatalog.PickRandom();

        Type = run.boss;
        // El jefe se juega en hiragana o katakana al azar
        Script = Random.value < 0.5f ? KanaScript.Hiragana : KanaScript.Katakana;
        finished = false;
        Marubatsu = null;
        Bokeshi = null;

        switch (Type)
        {
            case BossType.Marubatsu:
                Marubatsu = new MarubatsuBoss(Script, LevelGenerator.KanaForAct(3), notebookSkill);
                break;
            case BossType.Bokeshi:
                Bokeshi = new BokeshiBoss(Script, bokeshiRounds, bokeshiGridSize);
                break;
        }

        Debug.Log("Jefe: " + Type.DisplayName() + " en " + Script);
    }

    // Marubatsu: el jugador ha elegido una casilla y ha respondido su romaji
    public MarubatsuBoss.Result OnMarubatsuAnswer(int cell, string romaji)
    {
        if (finished || Marubatsu == null) return MarubatsuBoss.Result.Continue;

        int kana = Marubatsu.kana[cell];
        MarubatsuBoss.Result result = Marubatsu.PlayerTurn(cell, romaji, out bool correct);
        RegisterAnswer(kana, correct);

        switch (result)
        {
            case MarubatsuBoss.Result.PlayerWon:
                Win();
                break;
            case MarubatsuBoss.Result.NotebookWon:
                LoseLives(livesLostOnNotebookWin);
                Marubatsu.NewBoard();
                break;
            case MarubatsuBoss.Result.Draw:
                Marubatsu.NewBoard();
                break;
        }
        return result;
    }

    // Bōkeshi: el jugador ha marcado un kana de la página
    public BokeshiBoss.Result OnBokeshiPick(int kana)
    {
        if (finished || Bokeshi == null) return BokeshiBoss.Result.AlreadyFound;

        BokeshiBoss.Result result = Bokeshi.Pick(kana);
        switch (result)
        {
            case BokeshiBoss.Result.Wrong:
                LoseLives(1);
                break;
            case BokeshiBoss.Result.RoundComplete:
                Bokeshi.NewRound();
                break;
            case BokeshiBoss.Result.BossDefeated:
                Win();
                break;
        }
        return result;
    }

    void RegisterAnswer(int kana, bool correct)
    {
        if (correct) KanaStats.RegisterHit(Script, kana);
        else
        {
            KanaStats.RegisterFail(Script, kana, -1);
            LoseLives(1);
        }
    }

    void LoseLives(int amount)
    {
        GameManager.Instance.RegisterMistake();
        GameManager.Instance.life -= amount;
        HUDManager.Instance.UpdateLifeDisplay();
    }

    void Win()
    {
        finished = true;
        GameManager.Instance.CompleteBoss();
    }
}
