using UnityEngine;

// Condiciones para desbloquear los marcapáginas con needsUnlock: hasta entonces no salen en la tienda.
// El texto que ve el jugador en el glosario es BookmarkDefinition.unlockHint: si se cambia una condición, hay que cambiar los dos.
// Los contadores que siguen de una partida a otra están en PlayerProgress; los de una sola partida, en BookmarkState.
public static class BookmarkUnlocks
{
    public const int KanaHits = 100;          // Senbazuru
    public const int BookmarksUsed = 10;      // Yamabiko
    public const int LegendariesUsed = 3;     // Bakeneko, en la misma partida
    public const int TimedStreak = 20;        // Raijin
    public const int ActWithoutUsing = 3;     // Daruma

    static RunState Run => GameManager.Instance.run;

    // Al abrir el juego: lo que ya se había conseguido antes de que existieran las condiciones
    public static void CheckSaved()
    {
        CheckKanaHits();
        if (PlayerProgress.IsUnlocked(CourseLevel.N5)) BossDefeated();
    }

    // Acierto. 'timed': la pregunta tenía temporizador
    public static void Hit(bool timed)
    {
        CheckKanaHits();
        if (!timed) return;
        PlayerProgress.TimedStreak++;
        if (PlayerProgress.TimedStreak >= TimedStreak) Unlock("raijin");
    }

    // Solo cortan la racha los fallos con temporizador: en cada partida salen pocas preguntas con él, y la racha sigue en la siguiente
    public static void Miss(bool timed)
    {
        if (timed) PlayerProgress.TimedStreak = 0;
    }

    static void CheckKanaHits()
    {
        if (KanaStats.TotalHits >= KanaHits) Unlock("senbazuru");
    }

    // Con el botón "Usar"
    public static void Used()
    {
        Run.bookmarkState.usedAny = true;
        PlayerProgress.BookmarksUsed++;
        if (PlayerProgress.BookmarksUsed >= BookmarksUsed) Unlock("yamabiko");
    }

    // Un legendario ha hecho su efecto, se use con el botón o actúe solo
    public static void LegendaryUsed()
    {
        if (++Run.bookmarkState.legendariesUsed >= LegendariesUsed) Unlock("bakeneko");
    }

    // Se ha acabado un acto, también el del jefe
    public static void ActCompleted()
    {
        if (Run.mistakesThisAct == 0) Unlock("reflejo_de_samurai");
    }

    public static void ActReached(int act)
    {
        if (act >= ActWithoutUsing && !Run.bookmarkState.usedAny) Unlock("daruma");
    }

    // Vencer al jefe acaba el tutorial y abre el Nivel 1: por ahora las tres condiciones se cumplen a la vez
    public static void BossDefeated()
    {
        Unlock("sobrado");
        Unlock("henge");
        Unlock("lector_de_kanji");
    }

    public static void RunLost() => Unlock("torii_no_kago");

    static void Unlock(string id)
    {
        BookmarkDefinition b = BookmarkCatalog.Get(id);
        if (b == null || !BookmarkCatalog.IsLocked(b)) return;
        PlayerProgress.UnlockBookmark(id);
        // Los que están sin terminar no salen en la tienda aunque se desbloqueen: no se avisa
        if (b.IsFinished) BookmarkPlay.Say("¡Desbloqueado! " + b.displayName + " ya puede salir en la tienda");
        else Debug.Log("Marcapáginas desbloqueado, pero sin terminar: " + b.displayName);
    }
}
