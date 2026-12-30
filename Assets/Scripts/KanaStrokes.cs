using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using UnityEngine;
using UnityEngine.UI;

// Cómo se escribe cada kana, trazo a trazo. Lo usan los tests y el glosario.
// Los datos salen de charList.xml (se lee una sola vez) y cada trazo es un sprite de Resources/Sprites/Hiragana o Katakana.
public static class KanaStrokes
{
    class Stroke
    {
        public Image.FillMethod fillMethod = Image.FillMethod.Vertical;
        public int fillOrigin;
        public bool clockwise = true;
    }

    // Los kana con tenten (35-54) y con maru (55-59) no tienen trazos propios: usan los de su letra base
    const int FirstTenten = 35, FirstMaru = 55, LastMaru = 59;

    static Dictionary<KanaScript, Dictionary<int, string>> letters;
    static Dictionary<KanaScript, Dictionary<int, List<Stroke>>> strokes;

    // Romaji de cada kana por su código
    public static Dictionary<int, string> Letters(KanaScript script)
    {
        Load();
        return letters[script];
    }

    // Dibuja un kana en 'images', un trazo en cada una, y al final su tenten o su maru.
    // Hay que dejarlas vacías antes (fillAmount 0). Los tiempos son segundos
    public static IEnumerator Draw(KanaScript script, int kana, Image[] images, Image tenten, Image maru, float strokeTime, float pause)
    {
        Load();
        bool hasTenten = kana >= FirstTenten && kana < FirstMaru;
        bool hasMaru = kana >= FirstMaru && kana <= LastMaru;
        int cod = KanaSimilarity.BaseIndex(kana);

        if (!strokes[script].TryGetValue(cod, out List<Stroke> data))
        {
            Debug.LogError("charList.xml: no hay datos de trazo de " + BlockName(script) + " para el cod " + cod);
            yield break;
        }
        if (data.Count > images.Length)
            Debug.LogError("'" + letters[script][cod] + "' tiene " + data.Count + " trazos pero solo hay " + images.Length + " imágenes. Añade más en el inspector.");

        for (int i = 0; i < data.Count && i < images.Length; i++)
        {
            Image image = images[i];
            image.fillMethod = data[i].fillMethod;
            image.fillOrigin = data[i].fillOrigin;
            image.fillClockwise = data[i].clockwise;
            image.sprite = Resources.Load<Sprite>(SpriteFolder(script) + letters[script][cod] + i);
            yield return Fill(image, strokeTime);
            yield return new WaitForSeconds(pause);
        }

        if (hasTenten)
        {
            tenten.sprite = Resources.Load<Sprite>("Sprites/apostrophe");
            yield return Fill(tenten, strokeTime);
        }
        if (hasMaru)
        {
            maru.sprite = Resources.Load<Sprite>("Sprites/circle");
            yield return Fill(maru, strokeTime);
        }
    }

    // Rellena un trazo por tiempo, no por fotogramas
    static IEnumerator Fill(Image image, float time)
    {
        float elapsed = 0f;
        while (elapsed < time)
        {
            elapsed += Time.deltaTime;
            image.fillAmount = Mathf.Clamp01(elapsed / time);
            yield return null;
        }
        image.fillAmount = 1f;
    }

    static string BlockName(KanaScript script) => script == KanaScript.Katakana ? "katakana" : "hiragana";
    static string SpriteFolder(KanaScript script) => script == KanaScript.Katakana ? "Sprites/Katakana/" : "Sprites/Hiragana/";

    static void Load()
    {
        if (letters != null) return;
        letters = new Dictionary<KanaScript, Dictionary<int, string>>();
        strokes = new Dictionary<KanaScript, Dictionary<int, List<Stroke>>>();

        TextAsset xml = Resources.Load<TextAsset>("XML Files/charList");
        XElement root = xml != null ? XElement.Parse(xml.text) : null;
        if (root == null) Debug.LogError("No se encontró Resources/XML Files/charList.xml");

        foreach (KanaScript script in new[] { KanaScript.Hiragana, KanaScript.Katakana })
        {
            letters[script] = new Dictionary<int, string>();
            strokes[script] = new Dictionary<int, List<Stroke>>();
            XElement block = root?.Element(BlockName(script));
            if (block == null) Debug.LogError("charList.xml: falta el bloque <" + BlockName(script) + ">");
            else LoadScript(script, block);
        }
    }

    static void LoadScript(KanaScript script, XElement block)
    {
        foreach (XElement id in block.Elements("id"))
        {
            if (!int.TryParse((string)id.Attribute("cod"), out int cod))
            {
                Debug.LogError("charList.xml: hay un <id> con cod no válido: '" + (string)id.Attribute("cod") + "'");
                continue;
            }

            string letter = (string)id.Element("letter") ?? "";
            letters[script][cod] = letter;

            string where = "charList.xml: " + BlockName(script) + " '" + letter + "' (cod " + cod + "), trazo ";
            List<Stroke> data = (id.Element("strokes")?.Elements("stroke") ?? Enumerable.Empty<XElement>())
                .Select((s, n) => Parse(s, where + n + ": ")).ToList();
            if (data.Count > 0) strokes[script][cod] = data;
        }
    }

    // Lee un <stroke>. Si algo está mal escrito, avisa de qué kana y qué trazo es, y usa un valor por defecto
    static Stroke Parse(XElement element, string where)
    {
        Stroke stroke = new Stroke();

        string method = (string)element.Element("fillMethod");
        if (!System.Enum.TryParse(method, out stroke.fillMethod))
        {
            Debug.LogError(where + "fillMethod '" + method + "' no válido (Horizontal, Vertical, Radial90, Radial180 o Radial360).");
            stroke.fillMethod = Image.FillMethod.Vertical;
        }

        string origin = (string)element.Element("fillOrigin");
        if (!int.TryParse(origin, out stroke.fillOrigin))
            Debug.LogError(where + "fillOrigin '" + origin + "' no es un número.");

        // clockwise solo cuenta en los radiales (90, 180 y 360)
        string clockwise = (string)element.Element("clockwise");
        if (clockwise != null)
        {
            if (!bool.TryParse(clockwise, out stroke.clockwise))
                Debug.LogError(where + "clockwise '" + clockwise + "' debe ser true o false.");
        }
        else if (stroke.fillMethod != Image.FillMethod.Horizontal && stroke.fillMethod != Image.FillMethod.Vertical)
            Debug.LogWarning(where + "falta <clockwise> en un trazo radial; se usa true.");

        return stroke;
    }
}
