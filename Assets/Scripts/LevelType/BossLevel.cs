using UnityEngine;

// Página del jefe final (acto del jefe): pone en marcha el jefe que toca y, al vencerlo, desbloquea el Nivel 1.
// Va en un hijo de Tutorial; HUDManager lo activa al entrar en el nivel del jefe.
public class BossLevel : MonoBehaviour
{
    [SerializeField] private MarubatsuPage marubatsuPage;
    [SerializeField] private BokeshiPage bokeshiPage;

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
            marubatsuPage.Clear();
            bokeshiPage.Clear();
            GameManager.Instance.isInMenu = true;
        }
    }

    void StartBoss()
    {
        RunState run = GameManager.Instance.run;
        if (run.boss == BossType.None)
            run.boss = BossCatalog.PickRandom();

        Debug.Log("Jefe: " + run.boss.DisplayName());
        BossPage page = run.boss == BossType.Bokeshi ? (BossPage)bokeshiPage : marubatsuPage;
        page.Begin(GameManager.Instance.CompleteBoss);
    }
}
