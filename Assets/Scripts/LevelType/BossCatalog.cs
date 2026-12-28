using System.Collections.Generic;
using UnityEngine;

// Jefes posibles del acto final. Al llegar a él se elige uno al azar (GameManager.CompleteAct).
public enum BossType
{
    None = 0,
    Marubatsu = 1,   // dos tres en raya a la vez: cantas un romaji y tu ○ cae donde esté ese kana en cada uno
    Bokeshi = 2      // el jefe pide una consonante y, entre muchos kana, eliges los 5 de esa fila
}

public static class BossCatalog
{
    // Jefes que pueden salir. Para añadir uno: valor nuevo en BossType, su clase de lógica y añadirlo aquí.
    public static readonly List<BossType> Available = new List<BossType> { BossType.Marubatsu };   // Bōkeshi: cuando tenga página

    public static BossType PickRandom() => Available[Random.Range(0, Available.Count)];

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
