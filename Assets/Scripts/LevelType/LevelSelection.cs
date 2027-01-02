using System.Collections.Generic;
using UnityEngine;

public class LevelSelection : MonoBehaviour
{
    [SerializeField] private LevelOptionButton buttonPrefab;
    [SerializeField] private Transform container;
    [SerializeField] private int optionsCount = 2;
    [Tooltip("Distancia entre un boton y el siguiente. El grupo queda centrado en la hoja")]
    [SerializeField] private float buttonSpacing = 0.75f;
    [Tooltip("Altura del centro de la hoja")]
    [SerializeField] private float centerY = 0f;
    [Tooltip("Para decir en su boton de que van a ser las parejas")]
    [SerializeField] private PairsLevel pairsLevel;

    private List<LevelOptionButton> buttons = new List<LevelOptionButton>();

    private void OnEnable()
    {
        GenerateOptions();
    }

    void GenerateOptions()
    {
        ClearButtons();

        SeededRandom random = RunRandom.For(RandomStream.Selector, GameManager.Instance.run.page);
        List<LevelType> options = GetRandomOptions(optionsCount, random);

        for (int i = 0; i < options.Count; i++)
        {
            var option = options[i];

            var btn = Instantiate(buttonPrefab, container);
            if (option == LevelType.Boss)
            {
                RunState run = GameManager.Instance.run;
                if (run.boss == BossType.None) run.boss = BossCatalog.PickRandom();
                btn.SetupBoss(run.boss);
            }
            else
            {
                KanaScript script = random.Value < 0.5f ? KanaScript.Hiragana : KanaScript.Katakana;
                // Justo después de un repaso toca lo que se ha repasado
                RunState run = GameManager.Instance.run;
                if (run.lastPageWasExtra) script = run.reviewScript;
                btn.Setup(option, script, Detail(option, script));
            }

            RectTransform rt = btn.GetComponent<RectTransform>();

            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, centerY + buttonSpacing * ((options.Count - 1) / 2f - i));

            buttons.Add(btn);
        }
    }

    // Lo que se lee debajo del nombre del nivel, en su boton
    string Detail(LevelType type, KanaScript script)
    {
        switch (type)
        {
            case LevelType.Test: return script.ToString();
            case LevelType.Pairs: return pairsLevel.Description(script);
            case LevelType.Review: return GameManager.Instance.run.level == CourseLevel.Tutorial
                ? "Descubrir el patrón: " + script.ToString().ToLowerInvariant() : "Descubrir el patrón";
            default: return "";
        }
    }

    // Tipos de nivel distintos, en orden aleatorio. Si hay menos tipos que botones
    // se muestran solo los que hay (antes salían repetidos: 3 botones con 2 tipos).
    List<LevelType> GetRandomOptions(int count, SeededRandom random)
    {
        RunState run = GameManager.Instance.run;

        // El acto 0 es solo un repaso
        if (GameManager.Instance.IsReviewAct)
            return new List<LevelType> { LevelType.Review };

        // En el acto del jefe solo hay una opcion: el jefe
        if (GameManager.Instance.IsBossAct)
            return new List<LevelType> { LevelType.Boss };

        List<LevelType> allTypes = new List<LevelType>((LevelType[])System.Enum.GetValues(typeof(LevelType)));

        // Los tipos que aun no estan hechos (Writing, tienda, repaso, jefe) no se ofrecen
        allTypes.RemoveAll(t => !t.IsOfferedInSelector());

        // Nunca dos paginas extra seguidas (p. ej. tienda y despues repaso)
        if (run.lastPageWasExtra)
            allTypes.RemoveAll(t => t.IsExtraPage());

        // Barajar (Fisher-Yates)
        for (int i = allTypes.Count - 1; i > 0; i--)
        {
            int j = random.Range(0, i + 1);
            (allTypes[i], allTypes[j]) = (allTypes[j], allTypes[i]);
        }

        return allTypes.GetRange(0, Mathf.Min(count, allTypes.Count));
    }

    void ClearButtons()
    {
        foreach (var btn in buttons)
        {
            Destroy(btn.gameObject);
        }

        buttons.Clear();
    }
}