using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;

// La pregunta del test de palabras, en el sitio del cuadro del kana: un texto que después borra la goma.
public class WordQuestion : MonoBehaviour
{
    [Tooltip("Tinta borrable de toda la zona: la goma la recorre entera")]
    [SerializeField] private KanaEraseMask ink;
    [SerializeField] private TMP_Text text;
    [Tooltip("Tamaño de letra. Si no cabe en el ancho, se encoge")]
    [SerializeField] private float fontSize = 0.34f;
    [Tooltip("Lo que se agranda el español para que se vea del mismo tamaño que los kana")]
    [SerializeField] private float latinScale = 1.125f;
    [Tooltip("Separación de los renglones si son dos, en centésimas de letra")]
    [SerializeField] private float lineSpacing = -50f;
    [Tooltip("Segundos entre letra y letra")]
    [SerializeField] private float letterTime = 0.08f;

    public KanaEraseMask Ink => ink;

    void Awake()
    {
        ink.Cover(text);
        Clear();
    }

    public IEnumerator Write(string content)
    {
        content = WordSubject.InTwoLines(content);
        text.text = content;
        text.lineSpacing = lineSpacing;
        text.maxVisibleCharacters = 0;
        text.fontSize = content.All(c => c <= 0xFF) ? fontSize * latinScale : fontSize;
        float width = text.GetPreferredValues(content, Mathf.Infinity, Mathf.Infinity).x, room = text.rectTransform.sizeDelta.x;
        if (width > room) text.fontSize *= room / width;

        for (int i = 1; i <= content.Length; i++)
        {
            text.maxVisibleCharacters = i;
            yield return new WaitForSeconds(letterTime);
        }
    }

    public void Clear()
    {
        text.text = "";
        ink.Restore();
    }
}
