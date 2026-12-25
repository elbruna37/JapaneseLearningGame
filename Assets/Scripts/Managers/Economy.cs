using UnityEngine;

// Cada cuánto vuelve a su precio inicial cambiar las ofertas de la tienda
public enum RerollReset { EachAct, EachRun }

// Ajustes de la moneda y de la tienda. Se editan en el inspector de GameManager.
// La moneda son yenes: cada unidad es una moneda de 5 yenes (go-en) que se ve con CurrencyHUD.
[System.Serializable]
public class EconomySettings
{
    public string currencyName = "yen";

    [Header("Cómo se gana")]
    [Tooltip("Yenes al acabar un acto, se pierda la vida que se pierda")]
    public int actRewardBase = 1;
    [Tooltip("Yenes al acabar un acto perdiendo menos vida que 'lifeLostLimitForGood'")]
    public int actRewardGood = 2;
    [Tooltip("Si en el acto se pierde menos vida que esto, se gana actRewardGood en vez de actRewardBase")]
    public int lifeLostLimitForGood = 3;
    [Tooltip("Yenes extra al acabar un acto sin ningún fallo. Se suman a los de arriba (aunque se recupere vida, un fallo lo quita)")]
    public int perfectActBonus = 1;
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

    [Tooltip("Con Maneki-neko: probabilidad de que cada oferta sea de los que dan dinero (Gives Money en el marcapáginas)")]
    [Range(0f, 1f)] public float manekiMoneyChance = 0.5f;

    [Header("Cambiar las ofertas (reroll)")]
    [Tooltip("Precio en yenes de la primera vez")]
    public int rerollBaseCost = 0;
    [Tooltip("Lo que sube el precio con cada uso")]
    public int rerollCostIncrease = 0;
    [Tooltip("Cuándo vuelve al precio inicial: en cada acto o solo al empezar otra partida")]
    public RerollReset rerollReset = RerollReset.EachAct;
    [Tooltip("Para probar: en la tienda salen también los marcapáginas que todavía no se han desbloqueado")]
    public bool debugIncludeLocked = false;

    [Header("Vender")]
    [Tooltip("Parte del precio que se recupera al vender un marcapáginas (0.5 = la mitad). Redondea hacia abajo, con 1 yen como mínimo")]
    [Range(0f, 1f)] public float sellRatio = 0.5f;

    public int RerollCost(int timesUsed) => Mathf.Max(0, rerollBaseCost + rerollCostIncrease * timesUsed);
    public int SellPrice(int price) => price > 0 ? Mathf.Max(1, Mathf.FloorToInt(price * sellRatio)) : 0;

    public int Price(BookmarkRarity r) => pricesByRarity != null && (int)r < pricesByRarity.Length ? pricesByRarity[(int)r] : 1;
    public float RarityWeight(BookmarkRarity r) => rarityWeights != null && (int)r < rarityWeights.Length ? Mathf.Max(0f, rarityWeights[(int)r]) : 0f;
}

// Reglas de la moneda de la partida. La moneda vive en RunState: se pierde al reiniciar la partida.
public static class Economy
{
    // Se lanza cada vez que cambia la moneda: (total, cambio). CurrencyHUD lo usa para el contador y las monedas.
    public static event System.Action<int, int> CurrencyChanged;

    // Se llama al acabar un acto. Son dos recompensas aparte que se suman:
    // - por la vida perdida (al acabar, contando la recuperada): actRewardGood si es poca, si no actRewardBase
    // - perfectActBonus si no ha habido ningún fallo en el acto
    public static void RewardActCompleted(RunState run, int lifeNow, EconomySettings settings)
    {
        int lost = Mathf.Max(0, run.lifeAtActStart - lifeNow);
        int reward = lost < settings.lifeLostLimitForGood ? settings.actRewardGood : settings.actRewardBase;
        string reason = "acto " + run.act + " con " + lost + " de vida perdida";
        if (run.mistakesThisAct == 0)
        {
            reward += settings.perfectActBonus;
            reason += " y sin fallos";
        }
        Earn(run, BookmarkPlay.ActReward(reward), reason);
    }

    // Se llama al vencer a un jefe
    public static void RewardBossDefeated(RunState run, EconomySettings settings)
    {
        Earn(run, settings.bossReward, "jefe vencido");
    }

    // 'sale': es una venta. Kappa no la dobla, para no ganar yenes comprando y vendiendo
    public static void Earn(RunState run, int amount, string reason, bool sale = false)
    {
        if (amount <= 0) return;
        if (!sale && run.bookmarks.Contains("kappa")) amount *= 2;   // Kappa: todo lo que da yenes da el doble, menos vender
        run.currency += amount;
        Debug.Log("+" + amount + " yen (" + reason + "). Total: " + run.currency);
        CurrencyChanged?.Invoke(run.currency, amount);
    }

    // Al reiniciar la partida la moneda vuelve a 0: avisa al contador para que se vacíe
    public static void NotifyReset(RunState run)
    {
        CurrencyChanged?.Invoke(run.currency, 0);
    }

    public static void LoseAll(RunState run)
    {
        int lost = run.currency;
        if (lost <= 0) return;
        run.currency = 0;
        CurrencyChanged?.Invoke(0, -lost);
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
