using System.Collections.Generic;
using UnityEngine;

// Jefes posibles del acto final. Al llegar a él sale uno al azar, según la semilla (GameManager.CompleteAct).
public enum BossType
{
    None = 0,
    Marubatsu = 1,   // dos tres en raya a la vez: cantas un romaji y tu ○ cae donde esté ese kana en cada uno
    Bokeshi = 2      // el cuaderno pide una consonante y, entre 20 kana, marcas los 5 de esa fila
}

public static class BossCatalog
{
    // Jefes que pueden salir. Para añadir uno: valor nuevo en BossType, su clase de lógica y añadirlo aquí.
    public static readonly List<BossType> Available = new List<BossType> { BossType.Marubatsu, BossType.Bokeshi };

    public static BossType PickRandom() => Available[RunRandom.For(RandomStream.Boss).Range(0, Available.Count)];

    public static string DisplayName(this BossType type)
    {
        switch (type)
        {
            case BossType.Marubatsu: return "Marubatsu de kana";
            case BossType.Bokeshi: return "Bōkeshi de kana";
            default: return "Sin jefe";
        }
    }
}
