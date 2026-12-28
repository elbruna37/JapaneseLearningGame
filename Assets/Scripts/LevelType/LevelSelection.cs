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
            float slot = i;
            if (option == LevelType.Boss)
            {
                // El jefe va solo, en el centro de la hoja
                RunState run = GameManager.Instance.run;
                if (run.boss == BossType.None) run.boss = BossCatalog.PickRandom();
                btn.SetupBoss(run.boss);
                slot = (optionsCount - 1) / 2f;
            }
            else btn.Setup(option);

            RectTransform rt = btn.GetComponent<RectTransform>();

            // Bajar 0.6 en Y por cada botón
            rt.anchoredPosition = new Vector2(
                rt.anchoredPosition.x,
                rt.anchoredPosition.y - (0.6f * slot)
            );

            buttons.Add(btn);
        }
    }

    // Tipos de nivel distintos, en orden aleatorio. Si hay menos tipos que botones
    // se muestran solo los que hay (antes salían repetidos: 3 botones con 2 tipos).
    List<LevelType> GetRandomOptions(int count)
    {
        RunState run = GameManager.Instance.run;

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
            int j = Random.Range(0, i + 1);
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