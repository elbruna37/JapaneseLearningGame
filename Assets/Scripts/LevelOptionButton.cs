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
    }

    public void OnClick()
    {
        LevelManager.Instance.SelectNextLevel(levelType);
    }
}