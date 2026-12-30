using System.Collections.Generic;
using System.Xml.Linq;
using UnityEngine;

// Datos de cada kana por su código (el mismo "cod" de charList.xml): romaji, hiragana y katakana.
// El romaji se lee de charList.xml; el carácter japonés sale de la tabla de abajo, porque el XML no lo tiene.
public static class KanaDatabase
{
    // Hiragana de cada código, en el mismo orden que charList.xml:
    // 0-34 básicos, 35-54 con tenten, 55-59 con maru, 60-65 wa/wo/n/ya/yo/yu, 66-70 vocales
    static readonly string[] Hiragana =
    {
        "か","け","き","こ","く",  "さ","せ","し","そ","す",  "た","て","ち","と","つ",
        "は","へ","ひ","ほ","ふ",  "な","ね","に","の","ぬ",  "ま","め","み","も","む",
        "ら","れ","り","ろ","る",
        "が","げ","ぎ","ご","ぐ",  "ざ","ぜ","じ","ぞ","ず",  "だ","で","ぢ","ど","づ",
        "ば","べ","び","ぼ","ぶ",
        "ぱ","ぺ","ぴ","ぽ","ぷ",
        "わ","を","ん","や","よ","ゆ",
        "あ","え","い","お","う"
    };

    static Dictionary<int, string> romaji;

    public static int Count => Hiragana.Length;

    public static string GetHiragana(int cod) => Hiragana[cod];

    // En Unicode cada katakana está 0x60 posiciones detrás de su hiragana (か U+304B -> カ U+30AB)
    public static string GetKatakana(int cod) => ((char)(Hiragana[cod][0] + 0x60)).ToString();

    // Qué kana es una letra. false si no es un kana de la tabla (romaji, ー, los pequeños...)
    public static bool TryFind(char letter, out KanaScript script, out int cod)
    {
        cod = System.Array.IndexOf(Hiragana, letter.ToString());
        script = cod >= 0 ? KanaScript.Hiragana : KanaScript.Katakana;
        if (cod < 0) cod = System.Array.IndexOf(Hiragana, ((char)(letter - 0x60)).ToString());
        return cod >= 0;
    }

    public static string GetRomaji(int cod)
    {
        LoadRomaji();
        return romaji.TryGetValue(cod, out string r) ? r : "";
    }

    public static string Get(int cod, KanaFace face)
    {
        switch (face)
        {
            case KanaFace.Hiragana: return GetHiragana(cod);
            case KanaFace.Katakana: return GetKatakana(cod);
            default: return GetRomaji(cod);
        }
    }

    static void LoadRomaji()
    {
        if (romaji != null) return;
        romaji = new Dictionary<int, string>();

        TextAsset xmlAsset = Resources.Load<TextAsset>("XML Files/charList");
        if (xmlAsset == null)
        {
            Debug.LogError("KanaDatabase: no se encontró Resources/XML Files/charList.xml");
            return;
        }

        // Hiragana y katakana comparten códigos y romaji: basta con leer el bloque de hiragana
        XElement block = XElement.Parse(xmlAsset.text).Element("hiragana");
        if (block == null) return;

        foreach (XElement id in block.Elements("id"))
            if (int.TryParse((string)id.Attribute("cod"), out int cod))
                romaji[cod] = (string)id.Element("letter") ?? "";

        if (romaji.Count != Hiragana.Length)
            Debug.LogWarning("KanaDatabase: charList.xml tiene " + romaji.Count + " kana y la tabla de KanaDatabase " + Hiragana.Length);
    }
}

// Cómo se muestra un kana en una carta
public enum KanaFace
{
    Hiragana,
    Katakana,
    Romaji
}
