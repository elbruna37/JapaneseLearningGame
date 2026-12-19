using System.Collections.Generic;
using UnityEngine;

// Jefes posibles del acto final. Al llegar a él se elige uno al azar (GameManager.CompleteAct).
public enum BossType
{
    None = 0,
    Marubatsu = 1,   // tres en raya: para poner tu ○ aciertas el romaji del kana de la casilla
    Bokeshi = 2      // el jefe pide una consonante y, entre muchos kana, eliges los 5 de esa fila
}

public static class BossCatalog
{
    // Jefes que pueden salir. Para añadir uno: valor nuevo en BossType, su clase de lógica y añadirlo aquí.
    public static readonly List<BossType> Available = new List<BossType> { BossType.Marubatsu, BossType.Bokeshi };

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
