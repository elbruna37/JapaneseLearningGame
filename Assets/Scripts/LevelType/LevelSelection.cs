using System.Collections.Generic;
using UnityEngine;

public class LevelSelection : MonoBehaviour
{
    [SerializeField] private LevelOptionButton buttonPrefab;
    [SerializeField] private Transform container;
    [SerializeField] private int optionsCount = 3;

    private List<LevelOptionButton> buttons = new List<LevelOptionButton>();

    private void OnEnable()
    {
        GenerateOptions();
    }

    void GenerateOptions()
    {
        ClearButtons();

        List<LevelType> options = GetRandomOptions(optionsCount);

        for (int i = 0; i < options.Count; i++)
        {
            var option = options[i];

            var btn = Instantiate(buttonPrefab, container);
            btn.Setup(option);

            RectTransform rt = btn.GetComponent<RectTransform>();

            // Bajar 0.6 en Y por cada botón
            rt.anchoredPosition = new Vector2(
                rt.anchoredPosition.x,
                rt.anchoredPosition.y - (0.6f * i)
            );

            buttons.Add(btn);
        }
    }

    List<LevelType> GetRandomOptions(int count)
    {
        List<LevelType> result = new List<LevelType>();
        var values = System.Enum.GetValues(typeof(LevelType));

        for (int i = 0; i < count; i++)
        {
            LevelType randomType = (LevelType)values.GetValue(Random.Range(0, values.Length));
            result.Add(randomType);
        }

        return result;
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