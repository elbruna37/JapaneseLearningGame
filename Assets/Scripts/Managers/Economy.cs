using UnityEngine;

// Ajustes de la moneda y de la tienda. Se editan en el inspector de GameManager.
// La moneda son yenes: cada unidad es una moneda de 5 yenes (go-en) que se ve con CurrencyHUD.
[System.Serializable]
public class EconomySettings
{
    public string currencyName = "yen";

    [Header("Cómo se gana")]
    [Tooltip("Aciertos seguidos en los tests para ganar 1 yen")]
    public int streakForReward = 5;
    [Tooltip("Yenes al acabar un acto sin perder vida")]
    public int actRewardPerfect = 3;
    [Tooltip("Yenes al acabar un acto perdiendo como mucho 'fewLivesLost' vidas")]
    public int actRewardGood = 2;
    public int fewLivesLost = 2;
    [Tooltip("Yenes al acabar un acto en cualquier otro caso")]
    public int actRewardBase = 1;
    [Tooltip("Yenes extra al vencer a un jefe")]
    public int bossReward = 1;

    [Header("Tienda")]
    public int bookmarkPrice = 5;
    [Tooltip("Vida que recupera un marcapáginas (por decidir)")]
    public int bookmarkLife = 3;
}

// Reglas de la moneda de la partida. La moneda vive en RunState: se pierde al reiniciar la partida.
public static class Economy
{
    // Se lanza cada vez que cambia la moneda: (total, cambio). CurrencyHUD lo usa para el contador y las monedas.
    public static event System.Action<int, int> CurrencyChanged;

    // Se llama después de cada pregunta de los tests. Cada 'streakForReward' aciertos seguidos se gana 1.
    public static void RegisterAnswer(RunState run, bool correct, EconomySettings settings)
    {
        if (!correct)
        {
            run.streak = 0;
            return;
        }

        run.streak++;
        if (settings.streakForReward > 0 && run.streak % settings.streakForReward == 0)
            Earn(run, 1, "racha de " + run.streak + " aciertos");
    }

    // Se llama al acabar un acto: más moneda cuanta menos vida se haya perdido en él
    public static void RewardActCompleted(RunState run, int lifeNow, EconomySettings settings)
    {
        int lost = Mathf.Max(0, run.lifeAtActStart - lifeNow);
        int reward = lost == 0 ? settings.actRewardPerfect
                   : lost <= settings.fewLivesLost ? settings.actRewardGood
                   : settings.actRewardBase;
        Earn(run, reward, "acto " + run.act + " con " + lost + " vidas perdidas");
    }

    // Se llama al vencer a un jefe
    public static void RewardBossDefeated(RunState run, EconomySettings settings)
    {
        Earn(run, settings.bossReward, "jefe vencido");
    }

    public static void Earn(RunState run, int amount, string reason)
    {
        if (amount <= 0) return;
        run.currency += amount;
        Debug.Log("+" + amount + " yen (" + reason + "). Total: " + run.currency);
        CurrencyChanged?.Invoke(run.currency, amount);
    }

    // Al reiniciar la partida la moneda vuelve a 0: avisa al contador para que se vacíe
    public static void NotifyReset(RunState run)
    {
        CurrencyChanged?.Invoke(run.currency, 0);
    }

    public static bool CanAfford(RunState run, int price) => run.currency >= price;

    public static bool TrySpend(RunState run, int price)
    {
        if (price < 0 || run.currency < price) return false;
        run.currency -= price;
        CurrencyChanged?.Invoke(run.currency, -price);
        return true;
    }
}
