using System.Collections;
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
        text.text = content;
        text.maxVisibleCharacters = 0;
        text.fontSize = fontSize;
        float width = text.GetPreferredValues(content, Mathf.Infinity, Mathf.Infinity).x, room = text.rectTransform.sizeDelta.x;
        if (width > room) text.fontSize = fontSize * room / width;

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
