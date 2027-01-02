using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Los valores van fijados a mano porque Unity guarda el enum como número en escenas y prefabs:
// Test conserva el 0 del antiguo QuestionTest y Writing su 1.
public enum LevelType
{
    Test = 0,     // de hiragana o de katakana: lo dice LevelManager.currentScript
    Writing = 1,
    // 2 era el test de katakana, que ahora es el mismo tipo que el de hiragana
    Pairs = 3,
    // 4 estaba reservado para la tienda, que ahora es un botón fijo en la página izquierda del selector (ShopPage)
    Review = 5,   // repaso "Descubrir el patrón" (PatternLevel), sin perder vida
    Boss = 6      // jefe final: único tipo del acto del jefe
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
            case LevelType.Test: return "Test";
            case LevelType.Writing: return "Writing";
            case LevelType.Pairs: return "Parejas";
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
            case LevelType.Boss:   // el jefe no se elige: es el único tipo del acto del jefe
                return false;
            default:
                return true;
        }
    }

    // El repaso es una página entre actos: no cuenta como acto ni lo hace avanzar (salvo en el acto 0, que es solo un repaso)
    public static bool IsExtraPage(this LevelType type) => type == LevelType.Review;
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

    // Escritura del nivel actual, sorteada al crear su botón. LevelGenerator la lee para elegir el bloque del XML
    // y los sprites, y PairsLevel para los tableros con un solo tipo de kana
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

    public void SelectNextLevel(LevelType type, KanaScript script = KanaScript.Hiragana)
    {
        Debug.Log("Jugador eligió: " + type);

        // La partida se guarda antes de entrar: si se cierra el juego a mitad del nivel, se vuelve a este selector
        GameManager.Instance.SaveRun();
        RunRandom.BeginLevel();

        // Guardas la elección
        currentLevelType = type;
        currentScript = script;

        // Aquí decides qué hacer
        StartNextLevel();
    }

    void StartNextLevel()
    {
        switch (currentLevelType)
        {
            case LevelType.Test:
                HUDManager.Instance.ShowLevel(LevelType.Test);
                break;

            case LevelType.Writing:
                // Todavía no existe: de momento usa el test
                HUDManager.Instance.ShowLevel(LevelType.Test);
                break;

            case LevelType.Pairs:
                HUDManager.Instance.ShowLevel(LevelType.Pairs);
                break;

            case LevelType.Review:
                GameManager.Instance.run.lastPageWasExtra = true;
                GameManager.Instance.run.reviewScript = currentScript;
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
