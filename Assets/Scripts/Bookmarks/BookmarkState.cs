using System.Collections.Generic;

// Lo que los marcapáginas llevan apuntado durante la partida. Vive en RunState.
[System.Serializable]
public class BookmarkState
{
    // Reglas de la ronda actual. Las lee el nivel al preparar la pregunta
    [System.Serializable]
    public class RoundRules
    {
        public int extraOptions;         // opciones de más
        public int optionMultiplier = 1; // Favor del Profe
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
    public int extraOptionsAct;
    public int extraDamageAct;
    public int doubleDamageAct;
    public int lifePerHits;       // Kintsugi: 1 de vida por cada 3 aciertos (tantas veces)
    public bool noYen;
    public bool samurai;          // si no falla, vida al máximo
    public bool samuraiCurse;     // si falla, la pierde toda
    public bool blocked;          // no se pueden usar marcapáginas
    public bool noNewBookmarks;   // no se pueden conseguir más
    public bool invertWeights;

    // ---------- Para la ronda siguiente ----------
    public int nextExtraOptions;
    public int nextDoubleOptions;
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

    public void ClearAct()
    {
        round = new RoundRules();
        hits = extraOptionsAct = extraDamageAct = doubleDamageAct = lifePerHits = 0;
        noYen = samurai = samuraiCurse = blocked = noNewBookmarks = invertWeights = false;
    }
}
