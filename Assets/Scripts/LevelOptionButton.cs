using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class LevelOptionButton : MonoBehaviour
{
    public TextMeshProUGUI label;

    private LevelType levelType;
    private KanaScript script;
    private WordTest wordTest = WordTest.None;

    // 'detail' va debajo del nombre, en pequeño: de qué va a ser el nivel. 'script' es la escritura con la que se jugará
    public void Setup(LevelType type, KanaScript script, string detail)
    {
        levelType = type;
        this.script = script;
        label.text = type.DisplayName() + "\n<size=50%>" + detail + "</size>";
        FitText();
    }

    // Una variante del test de palabras
    public void SetupWordTest(WordTest test)
    {
        levelType = LevelType.Test;
        wordTest = test;
        label.text = test.DisplayName() + "\n<size=60%>" + test.Description() + "</size>";
        FitText();
    }

    // Si el texto es largo, la letra se encoge para que quepa
    void FitText()
    {
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.margin = new Vector4(10f, 0f, 10f, 0f);   // para que no toque los bordes del botón
        label.fontSizeMin = label.fontSize * 0.5f;
        label.fontSizeMax = label.fontSize;
        label.enableAutoSizing = true;
    }

    // El botón del jefe dice también qué jefe es
    public void SetupBoss(BossType boss)
    {
        levelType = LevelType.Boss;
        label.text = LevelType.Boss.DisplayName() + ":\n" + boss.DisplayName();
        FitText();
    }

    public void OnClick()
    {
        LevelManager.Instance.SelectNextLevel(levelType, script, wordTest);
    }
}