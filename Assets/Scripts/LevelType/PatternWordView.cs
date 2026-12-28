using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Una de las 4 palabras de "Descubrir el patrón": su dibujo, sus letras (cada una se puede pulsar), su romaji y su significado.
// Solo la enseña; el juego lo lleva PatternLevel.
public class PatternWordView : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;
    [SerializeField] private Image drawing;
    [SerializeField] private TextMeshProUGUI romaji;
    [SerializeField] private TextMeshProUGUI meaning;
    [Tooltip("Una por letra, de sobra para la palabra más larga. Dentro llevan su texto y su círculo a lápiz")]
    [SerializeField] private Button[] letters;
    [SerializeField] private Color inkColor = new Color(0.11f, 0.153f, 0.2f);
    [Tooltip("Lado de cada letra. Si la palabra no cabe en el ancho, se encogen")]
    [SerializeField] private float letterSize = 78f;
    [SerializeField] private float maxWidth = 320f;
    [SerializeField] private float circleTime = 0.35f;

    private string text = "";

    public void Write(PatternWords.Word word, float time, float delay, System.Action<char, RectTransform> onLetter)
    {
        Clear();
        text = word.text;
        romaji.text = word.romaji;
        meaning.text = word.meaning;
        drawing.sprite = word.LoadDrawing();
        drawing.enabled = drawing.sprite != null;
        drawing.color = inkColor;

        float size = Mathf.Min(letterSize, maxWidth / text.Length);
        for (int i = 0; i < text.Length && i < letters.Length; i++)
        {
            char letter = text[i];
            RectTransform rt = (RectTransform)letters[i].transform;
            rt.localScale = Vector3.one * (size / letterSize);
            rt.anchoredPosition = new Vector2((i - (text.Length - 1) / 2f) * size, rt.anchoredPosition.y);
            Label(i).text = letter.ToString();
            letters[i].onClick.AddListener(() => onLetter(letter, rt));
            letters[i].gameObject.SetActive(true);
        }
        group.DOFade(1f, time).SetDelay(delay).SetLink(gameObject);
    }

    // Rodea el kana descubierto y lo pinta de su color
    public void Highlight(char letter, Color color)
    {
        for (int i = 0; i < text.Length && i < letters.Length; i++)
        {
            if (text[i] != letter) continue;
            Label(i).DOColor(color, circleTime).SetLink(gameObject);
            DrawCircle(Circle(i), color, circleTime);
        }
    }

    public static Tween DrawCircle(Image circle, Color color, float time)
    {
        circle.DOKill();
        circle.color = color;
        circle.fillAmount = 0f;
        circle.enabled = true;
        return circle.DOFillAmount(1f, time).SetEase(Ease.InOutSine).SetLink(circle.gameObject);
    }

    public void Fade(float time)
    {
        group.DOKill();
        group.DOFade(0f, time).SetLink(gameObject);
    }

    public void Clear()
    {
        group.DOKill();
        group.alpha = 0f;
        text = "";
        for (int i = 0; i < letters.Length; i++)
        {
            letters[i].onClick.RemoveAllListeners();
            letters[i].gameObject.SetActive(false);
            Label(i).DOKill();
            Label(i).color = inkColor;
            Circle(i).DOKill();
            Circle(i).enabled = false;
        }
    }

    TextMeshProUGUI Label(int i) => letters[i].GetComponentInChildren<TextMeshProUGUI>(true);
    Image Circle(int i) => letters[i].transform.GetChild(0).GetComponent<Image>();
}
