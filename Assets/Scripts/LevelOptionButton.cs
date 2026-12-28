using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class LevelOptionButton : MonoBehaviour
{
    public TextMeshProUGUI label;

    private LevelType levelType;

    public void Setup(LevelType type)
    {
        levelType = type;
        label.text = type.DisplayName();

        // Si el nombre es largo, la letra se encoge para que quepa
        label.enableWordWrapping = false;
        label.margin = new Vector4(10f, 0f, 10f, 0f);   // para que no toque los bordes del botón
        label.fontSizeMin = label.fontSize * 0.5f;
        label.fontSizeMax = label.fontSize;
        label.enableAutoSizing = true;
    }

    // El botón del jefe dice también qué jefe es
    public void SetupBoss(BossType boss)
    {
        Setup(LevelType.Boss);
        label.text = label.text + ":\n" + boss.DisplayName();
    }

    public void OnClick()
    {
        LevelManager.Instance.SelectNextLevel(levelType);
    }
}