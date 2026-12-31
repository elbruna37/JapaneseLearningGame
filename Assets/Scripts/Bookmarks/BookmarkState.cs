using System.Collections.Generic;

// Lo que los marcapáginas llevan apuntado durante la partida. Vive en RunState.
[System.Serializable]
public class BookmarkState
{
    // Reglas de la ronda actual. Las lee el nivel al preparar la pregunta
    [System.Serializable]
    public class RoundRules
    {
        public bool timed;               // la pregunta actual tiene temporizador, sea cual sea
        public bool shortTimer;          // temporizador normal del nivel
        public float longTimer;          // temporizador de Instinto Rápido, en segundos (0 = no)
        public bool blocked;             // no se pueden usar marcapáginas
        public bool blockIfMissed;       // si se falla, no se pueden usar en el resto del nivel
        public int halveIfMissed;        // si se falla, la vida baja a la mitad (tantas veces)
        public int tripleIfBothWrong;    // Doble Personalidad: si fallan las dos, x3 (tantas veces)
    }

    public RoundRules round = new RoundRules();

    // ---------- Hasta el final del acto (nivel) ----------
    public int hits;
    public int extraDamageAct;
    public int doubleDamageAct;
    public int lifePerHits;       // Kintsugi: 1 de vida por cada 3 aciertos (tantas veces)
    public bool noYen;
    public bool samurai;          // si no falla, vida al máximo
    public bool samuraiCurse;     // si falla, la pierde toda
    public bool blocked;          // no se pueden usar marcapáginas
    public bool noNewBookmarks;   // no se pueden conseguir más
    public bool toriiUsed;        // Torii no Kago ya ha salvado un fallo
    public bool onlyHeavy;        // solo salen los kana con más peso (Tanuki, después de gastar la copia)
    public bool halfYen;          // desventaja suelta de Favor del Profe

    // ---------- Para la ronda siguiente ----------
    public bool nextBlocked;
    public bool nextBlockIfMissed;
    public int shortTimerRounds;
    public int longTimerRounds;

    // ---------- Para el próximo fallo ----------
    public int missDouble;
    public int missTriple;
    public int missHalve;
    public float halfLife;        // medio punto de vida pendiente de Favor del Profe

    // ---------- De toda la partida ----------
    public int streak;            // aciertos seguidos
    public int rushRounds;        // Instinto Rápido: rondas que faltan sin fallar
    public bool rushStarted;
    public int doubleYen;         // próximas pagas de fin de acto que se doblan
    public int craneHits;         // Senbazuru
    public int kobanActs;         // actos superados con Kōban
    public string lastUsed = "";
    public string lastLegendary = "";                        // el último legendario que ha hecho su efecto (Bakeneko)
    public List<string> tanukiCopies = new List<string>();   // copias de Tanuki que todavía se llevan
    public List<string> cleanCopies = new List<string>();    // de esas, las que no suman la desventaja (con Yamauba)
    public bool usedAny;          // ha usado alguno o ha jugado con uno que actúa solo (BookmarkUnlocks)
    public int legendariesUsed;   // legendarios que han hecho su efecto
    public bool toriiCounted;     // Torii no Kago ya está en legendariesUsed: salva un fallo en cada acto, pero es el mismo
    public int maxLifeLost;                                  // vida máxima perdida con Bakeneko

    public void ClearAct()
    {
        round = new RoundRules();
        hits = extraDamageAct = doubleDamageAct = lifePerHits = 0;
        noYen = samurai = samuraiCurse = blocked = noNewBookmarks = toriiUsed = onlyHeavy = halfYen = false;
    }
}
