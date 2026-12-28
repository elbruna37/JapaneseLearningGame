using UnityEngine;

// Página del jefe final (acto del jefe): pone en marcha el jefe que toca y, al vencerlo, desbloquea el Nivel 1.
// Va en un hijo de Tutorial; HUDManager lo activa al entrar en el nivel del jefe.
// De momento solo Marubatsu tiene página (MarubatsuPage). A Bōkeshi le falta la suya, que llamará a OnBokeshiPick.
public class BossLevel : MonoBehaviour
{
    [Header("Marubatsu")]
    [SerializeField] private MarubatsuPage marubatsuPage;

    [Header("Bōkeshi")]
    [SerializeField] private int bokeshiRounds = 3;
    [SerializeField] private int bokeshiGridSize = 15;

    public BossType Type { get; private set; }
    public BokeshiBoss Bokeshi { get; private set; }

    bool finished;

    void Update()
    {
        // Mismo aviso que usan los demás niveles: la página ya está a la vista y se puede empezar
        if (GameManager.Instance.canPaint)
        {
            GameManager.Instance.canPaint = false;
            StartBoss();
        }

        if (GameManager.Instance.isGameOver && !GameManager.Instance.isInMenu)
        {
            Clear();
            GameManager.Instance.isInMenu = true;
        }
    }

    void StartBoss()
    {
        RunState run = GameManager.Instance.run;
        if (run.boss == BossType.None)
            run.boss = BossCatalog.PickRandom();

        Type = run.boss;
        finished = false;
        Bokeshi = null;

        switch (Type)
        {
            case BossType.Marubatsu:
                marubatsuPage.Begin(Win);
                break;
            case BossType.Bokeshi:
                // Se juega en hiragana o katakana al azar
                Bokeshi = new BokeshiBoss(Random.value < 0.5f ? KanaScript.Hiragana : KanaScript.Katakana, bokeshiRounds, bokeshiGridSize);
                break;
        }

        Debug.Log("Jefe: " + Type.DisplayName());
    }

    void Clear()
    {
        if (marubatsuPage != null) marubatsuPage.Clear();
        Bokeshi = null;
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

    void LoseLives(int amount)
    {
        GameManager.Instance.RegisterMistake();
        GameManager.Instance.life -= amount;
        HUDManager.Instance.UpdateLifeDisplay();
    }

    void Win()
    {
        if (finished) return;
        finished = true;
        GameManager.Instance.CompleteBoss();
    }
}
