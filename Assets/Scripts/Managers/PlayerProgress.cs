using UnityEngine;

// Niveles del juego. El tutorial enseña hiragana y katakana; superar su jefe desbloquea el Nivel 1 (N5).
public enum CourseLevel
{
    Tutorial = 0,
    N5 = 1,   // Nivel 1
    N4 = 2,
    N3 = 3,
    N2 = 4,
    N1 = 5
}

public static class CourseLevelExtensions
{
    public static string DisplayName(this CourseLevel level)
    {
        switch (level)
        {
            case CourseLevel.Tutorial: return "Tutorial";
            default: return "Nivel " + (int)level + " (" + level + ")";
        }
    }
}

// Progreso que se guarda entre partidas (PlayerPrefs): qué niveles ha desbloqueado el jugador.
// Al perder se reinicia la partida, pero lo desbloqueado se queda.
public static class PlayerProgress
{
    static string Key(CourseLevel level) => "unlocked_" + level;

    public static bool IsUnlocked(CourseLevel level)
    {
        if (level == CourseLevel.Tutorial) return true;
        return PlayerPrefs.GetInt(Key(level), 0) == 1;
    }

    public static void Unlock(CourseLevel level)
    {
        if (IsUnlocked(level)) return;
        PlayerPrefs.SetInt(Key(level), 1);
        PlayerPrefs.Save();
    }

    // Marcapáginas que solo salen en la tienda después de desbloquearlos (BookmarkDefinition.needsUnlock)
    static string BookmarkKey(string id) => "bookmark_" + id;

    public static bool IsBookmarkUnlocked(string id) => PlayerPrefs.GetInt(BookmarkKey(id), 0) == 1;

    public static void UnlockBookmark(string id)
    {
        if (IsBookmarkUnlocked(id)) return;
        PlayerPrefs.SetInt(BookmarkKey(id), 1);
        PlayerPrefs.Save();
    }

    // Marcapáginas que el jugador ha tenido alguna vez, comprados o regalados. Son los que se ven en el glosario
    static string ObtainedKey(string id) => "bookmark_obtained_" + id;

    public static bool IsBookmarkObtained(string id) => PlayerPrefs.GetInt(ObtainedKey(id), 0) == 1;

    public static void MarkBookmarkObtained(string id)
    {
        if (IsBookmarkObtained(id)) return;
        PlayerPrefs.SetInt(ObtainedKey(id), 1);
        PlayerPrefs.Save();
    }

    // Lo que llevan contado las condiciones de BookmarkUnlocks, sumando todas las partidas
    const string BookmarksUsedKey = "bookmarks_used";
    const string TimedStreakKey = "timed_streak";

    public static int BookmarksUsed
    {
        get => PlayerPrefs.GetInt(BookmarksUsedKey, 0);
        set => SetCount(BookmarksUsedKey, value);
    }

    // Aciertos seguidos en preguntas con temporizador
    public static int TimedStreak
    {
        get => PlayerPrefs.GetInt(TimedStreakKey, 0);
        set => SetCount(TimedStreakKey, value);
    }

    static void SetCount(string key, int value)
    {
        PlayerPrefs.SetInt(key, value);
        PlayerPrefs.Save();
    }

    // Para pruebas: vuelve a bloquear todos los niveles y los marcapáginas
    public static void ResetAll()
    {
        foreach (CourseLevel level in System.Enum.GetValues(typeof(CourseLevel)))
            PlayerPrefs.DeleteKey(Key(level));
        foreach (BookmarkDefinition b in BookmarkCatalog.All)
        {
            PlayerPrefs.DeleteKey(BookmarkKey(b.id));
            PlayerPrefs.DeleteKey(ObtainedKey(b.id));
        }
        PlayerPrefs.DeleteKey(BookmarksUsedKey);
        PlayerPrefs.DeleteKey(TimedStreakKey);
        PlayerPrefs.Save();
    }
}
