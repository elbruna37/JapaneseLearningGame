using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Los valores van fijados a mano porque Unity guarda el enum como número en escenas y prefabs:
// HiraganaTest conserva el 0 del antiguo QuestionTest y Writing su 1.
public enum LevelType
{
    HiraganaTest = 0,
    Writing = 1,
    KatakanaTest = 2,
    Pairs = 3,
    Shop = 4,     // tienda: se compran marcapáginas con la moneda de la partida. Todavía sin página
    Review = 5,   // repaso: memorizar sin perder vida. Todavía sin página
    Boss = 6      // jefe final: único tipo del acto del jefe. Todavía sin página
}

// Escritura con la que se juega un nivel de kana
public enum KanaScript
{
    Hiragana,
    Katakana
}

public static class LevelTypeExtensions
{
    // Nombre que se muestra en los botones del selector
    public static string DisplayName(this LevelType type)
    {
        switch (type)
        {
            case LevelType.HiraganaTest: return "Hiragana Test";
            case LevelType.KatakanaTest: return "Katakana Test";
            case LevelType.Writing: return "Writing";
            case LevelType.Pairs: return "Parejas";
            case LevelType.Shop: return "Tienda";
            case LevelType.Review: return "Repaso";
            case LevelType.Boss: return "Jefe";
            default: return type.ToString();
        }
    }

    // Tipos que todavía no se ofrecen en el selector porque no tienen página hecha.
    // Para activarlos, basta con quitarlos de aquí (y asignar su página en HUDManager).
    public static bool IsOfferedInSelector(this LevelType type)
    {
        switch (type)
        {
            case LevelType.Writing:
            case LevelType.Shop:
            case LevelType.Review:
            case LevelType.Boss:   // el jefe no se elige: es el único tipo del acto del jefe
                return false;
            default:
                return true;
        }
    }

    // Tienda y repaso son páginas entre actos: no cuentan como acto ni lo hacen avanzar
    public static bool IsExtraPage(this LevelType type) => type == LevelType.Shop || type == LevelType.Review;
}

[System.Serializable]
public class LevelData
{
    public string canvasName;
    public LevelType type;
    public int difficulty;
}

public class LevelManager : MonoBehaviour
{
    public static LevelManager Instance;

    public int currentLevelIndex = 0;
    public int currentDifficulty = 1;

    public LevelType currentLevelType;

    // Escritura del nivel actual: LevelGenerator la lee para elegir el bloque del XML y los sprites
    public KanaScript currentScript = KanaScript.Hiragana;

    public List<LevelData> levelPool;

    private void Awake()
    {
        Instance = this;
    }

    public List<LevelData> GetNextLevelOptions()
    {
        List<LevelData> options = new List<LevelData>();

        for (int i = 0; i < 3; i++)
        {
            LevelData randomLevel = levelPool[Random.Range(0, levelPool.Count)];
            options.Add(randomLevel);
        }

        return options;
    }

    public void LoadLevel(LevelData level, GameObject canvas)
    {
        currentLevelIndex++;

        if (currentLevelIndex % 5 == 0)
        {
            // Boss cada 5 niveles

            return;
        }

        canvas.SetActive(true);
    }

    public void SelectNextLevel(LevelType type)
    {
        Debug.Log("Jugador eligió: " + type);

        // Guardas la elección
        currentLevelType = type;

        // Aquí decides qué hacer
        StartNextLevel();
    }

    void StartNextLevel()
    {
        switch (currentLevelType)
        {
            case LevelType.HiraganaTest:
                currentScript = KanaScript.Hiragana;
                HUDManager.Instance.ShowLevel(LevelType.HiraganaTest);
                break;

            case LevelType.KatakanaTest:
                currentScript = KanaScript.Katakana;
                HUDManager.Instance.ShowLevel(LevelType.KatakanaTest);
                break;

            case LevelType.Writing:
                // Todavía no existe: de momento usa el test de hiragana
                currentScript = KanaScript.Hiragana;
                HUDManager.Instance.ShowLevel(LevelType.HiraganaTest);
                break;

            case LevelType.Pairs:
                HUDManager.Instance.ShowLevel(LevelType.Pairs);
                break;

            case LevelType.Shop:
            case LevelType.Review:
                GameManager.Instance.run.lastPageWasExtra = true;
                GameManager.Instance.run.lastExtraPage = currentLevelType;
                HUDManager.Instance.ShowLevel(currentLevelType);
                break;

            case LevelType.Boss:
                HUDManager.Instance.ShowLevel(LevelType.Boss);
                break;
        }

        // Cualquier acto normal deja libre la siguiente página extra
        if (!currentLevelType.IsExtraPage())
            GameManager.Instance.run.lastPageWasExtra = false;
    }

}
