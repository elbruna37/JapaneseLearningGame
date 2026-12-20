using UnityEngine;

// Ajustes de la moneda y de la tienda. Se editan en el inspector de GameManager.
// La moneda son yenes: cada unidad es una moneda de 5 yenes (go-en) que se ve con CurrencyHUD.
[System.Serializable]
public class EconomySettings
{
    public string currencyName = "yen";

    [Header("Cómo se gana")]
    [Tooltip("Yenes al acabar un acto sin fallar (sin perder vida). Si se pierde vida no se gana nada")]
    public int actRewardPerfect = 1;
    [Tooltip("Yenes extra al vencer a un jefe")]
    public int bossReward = 1;

    [Header("Tienda")]
    [Tooltip("Marcapáginas que ofrece la tienda en cada visita (se renuevan antes de cada acto)")]
    public int offersPerVisit = 3;
    [Tooltip("Marcapáginas que puede llevar el jugador a la vez")]
    public int maxBookmarks = 3;
    [Tooltip("Precio en yenes por rareza: común, poco común, raro y legendario")]
    public int[] pricesByRarity = { 1, 2, 3, 4 };
    [Tooltip("Peso de cada rareza al sortear las ofertas: común, poco común, raro y legendario")]
    public float[] rarityWeights = { 60f, 28f, 10f, 2f };

    public int Price(BookmarkRarity r) => pricesByRarity != null && (int)r < pricesByRarity.Length ? pricesByRarity[(int)r] : 1;
    public float RarityWeight(BookmarkRarity r) => rarityWeights != null && (int)r < rarityWeights.Length ? Mathf.Max(0f, rarityWeights[(int)r]) : 0f;
}

// Reglas de la moneda de la partida. La moneda vive en RunState: se pierde al reiniciar la partida.
public static class Economy
{
    // Se lanza cada vez que cambia la moneda: (total, cambio). CurrencyHUD lo usa para el contador y las monedas.
    public static event System.Action<int, int> CurrencyChanged;

    // Se llama al acabar un acto: solo se gana moneda si no se ha perdido vida en él
    public static void RewardActCompleted(RunState run, int lifeNow, EconomySettings settings)
    {
        int lost = Mathf.Max(0, run.lifeAtActStart - lifeNow);
        if (lost == 0)
            Earn(run, settings.actRewardPerfect, "acto " + run.act + " sin fallar");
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
