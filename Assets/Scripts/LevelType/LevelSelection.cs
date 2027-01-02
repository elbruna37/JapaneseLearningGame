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
    [Header("Variantes del test del nivel 1: más botones, más pequeños")]
    [SerializeField] private float wordTestScale = 0.74f;
    [SerializeField] private float wordTestSpacing = 0.41f;
    [SerializeField] private float wordTestCenterY = 0.09f;
    [Space]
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
        float spacing = buttonSpacing, center = centerY, scale = 1f;

        SeededRandom random = RunRandom.For(RandomStream.Selector, GameManager.Instance.run.page);
        if (GameManager.Instance.IsReviewNext) AddReviews();
        else if (GameManager.Instance.IsBossAct) AddBoss();
        else if (GameManager.Instance.run.level != CourseLevel.Tutorial)
        {
            AddWordTests();
            (spacing, center, scale) = (wordTestSpacing, wordTestCenterY, wordTestScale);
        }
        else
        {
            foreach (LevelType type in GetRandomOptions(optionsCount, random))
                AddOption(type, random.Value < 0.5f ? KanaScript.Hiragana : KanaScript.Katakana);
        }

        for (int i = 0; i < buttons.Count; i++)
        {
            RectTransform rt = buttons[i].GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, center + spacing * ((buttons.Count - 1) / 2f - i));
            rt.localScale = Vector3.one * scale;
        }
    }

    // Antes de cada acto solo hay repaso, y el jugador elige con qué escritura. El del nivel 1 es de sus palabras: no hay que elegir
    void AddReviews()
    {
        AddOption(LevelType.Review, KanaScript.Hiragana);
        if (GameManager.Instance.run.level == CourseLevel.Tutorial) AddOption(LevelType.Review, KanaScript.Katakana);
    }

    // El nivel 1 es de palabras: se elige cómo se preguntan
    void AddWordTests()
    {
        foreach (WordTest test in new[] { WordTest.Meaning, WordTest.Word, WordTest.Drawing, WordTest.Kanji })
            AddButton().SetupWordTest(test);
    }

    // En el acto del jefe solo hay una opcion: el jefe
    void AddBoss()
    {
        RunState run = GameManager.Instance.run;
        if (run.boss == BossType.None) run.boss = BossCatalog.PickRandom();
        AddButton().SetupBoss(run.boss);
    }

    void AddOption(LevelType type, KanaScript script) => AddButton().Setup(type, script, Detail(type, script));

    LevelOptionButton AddButton()
    {
        LevelOptionButton button = Instantiate(buttonPrefab, container);
        buttons.Add(button);
        return button;
    }

    // Lo que se lee debajo del nombre del nivel, en su boton
    string Detail(LevelType type, KanaScript script)
    {
        switch (type)
        {
            case LevelType.Test: return script.ToString();
            case LevelType.Pairs: return pairsLevel.Description(script);
            case LevelType.Review: return GameManager.Instance.run.level == CourseLevel.Tutorial
                ? script.ToString() : "Descubrir el patrón";
            default: return "";
        }
    }

    // Tipos de nivel distintos, en orden aleatorio. Si hay menos tipos que botones
    // se muestran solo los que hay (antes salían repetidos: 3 botones con 2 tipos).
    List<LevelType> GetRandomOptions(int count, SeededRandom random)
    {
        List<LevelType> allTypes = new List<LevelType>((LevelType[])System.Enum.GetValues(typeof(LevelType)));

        // Los tipos que aun no estan hechos (Writing) no se ofrecen. El repaso y el jefe tienen su momento
        allTypes.RemoveAll(t => !t.IsOfferedInSelector());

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