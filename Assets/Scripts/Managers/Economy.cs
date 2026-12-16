using UnityEngine;

// Ajustes de la moneda y de la tienda. Se editan en el inspector de GameManager.
// La moneda propuesta son los hanamaru (はなまる), el círculo en forma de flor que los profesores
// japoneses dibujan en rojo sobre un buen ejercicio (ver el documento "Tipos de nivel", apartado Tienda).
[System.Serializable]
public class EconomySettings
{
    public string currencyName = "Hanamaru";

    [Header("Cómo se gana")]
    [Tooltip("Aciertos seguidos en los tests para ganar 1 hanamaru")]
    public int streakForReward = 5;
    [Tooltip("Hanamaru al acabar un acto sin perder vida")]
    public int actRewardPerfect = 3;
    [Tooltip("Hanamaru al acabar un acto perdiendo como mucho 'fewLivesLost' vidas")]
    public int actRewardGood = 2;
    public int fewLivesLost = 2;
    [Tooltip("Hanamaru al acabar un acto en cualquier otro caso")]
    public int actRewardBase = 1;

    [Header("Tienda")]
    public int bookmarkPrice = 5;
    [Tooltip("Vida que recupera un marcapáginas (por decidir)")]
    public int bookmarkLife = 3;
}

// Reglas de la moneda de la partida. La moneda vive en RunState: se pierde al reiniciar la partida.
public static class Economy
{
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

    public static void Earn(RunState run, int amount, string reason)
    {
        if (amount <= 0) return;
        run.currency += amount;
        Debug.Log("+" + amount + " de moneda (" + reason + "). Total: " + run.currency);
    }

    public static bool CanAfford(RunState run, int price) => run.currency >= price;

    public static bool TrySpend(RunState run, int price)
    {
        if (price < 0 || run.currency < price) return false;
        run.currency -= price;
        return true;
    }
}
