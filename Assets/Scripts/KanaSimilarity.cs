using System.Collections.Generic;

// Kana que se confunden entre sí, para usarlos como distractores.
// Los grupos van por romaji de la letra base (sin tenten ni maru); las versiones con tenten y maru
// de cada letra del grupo se consideran parecidas también (p. ej. か, が y ガ con カ).
// Para añadir o quitar parecidos basta con editar estas listas.
public static class KanaSimilarity
{
    static readonly string[][] Hiragana =
    {
        new[] { "sa", "chi", "ki" },        // さ ち き
        new[] { "nu", "me", "no", "a" },    // ぬ め の あ
        new[] { "wa", "re", "ne" },         // わ れ ね
        new[] { "ha", "ho", "ma", "ke" },   // は ほ ま け
        new[] { "ru", "ro", "so" },         // る ろ そ
        new[] { "i", "ri", "ko", "ni" },    // い り こ に
        new[] { "shi", "tsu", "mo" },       // し つ も
        new[] { "ta", "na", "ni" },         // た な に
        new[] { "ku", "he" },               // く へ
        new[] { "u", "ra", "tsu" },         // う ら つ
        new[] { "a", "o", "su", "mu" },     // あ お す む
    };

    static readonly string[][] Katakana =
    {
        new[] { "shi", "tsu" },             // シ ツ
        new[] { "so", "n", "ri" },          // ソ ン リ
        new[] { "ku", "ke", "ta", "wa" },   // ク ケ タ ワ
        new[] { "u", "wa", "fu", "ra" },    // ウ ワ フ ラ
        new[] { "nu", "su", "ma", "mu" },   // ヌ ス マ ム
        new[] { "ko", "yu", "ro", "yo", "e" }, // コ ユ ロ ヨ エ
        new[] { "a", "ma", "ya" },          // ア マ ヤ
        new[] { "chi", "te", "sa" },        // チ テ サ
        new[] { "no", "me", "nu" },         // ノ メ ヌ
        new[] { "wo", "yo", "fu" },         // ヲ ヨ フ
        new[] { "ru", "re", "ha" },         // ル レ ハ
        new[] { "ka", "ya", "se" },         // カ ヤ セ
        new[] { "ki", "sa", "chi" },        // キ サ チ
        new[] { "ni", "mi", "ko" },         // ニ ミ コ
    };

    // Letras base parecidas a 'baseLetter' (sin incluirla a ella)
    public static HashSet<string> SimilarBaseLetters(KanaScript script, string baseLetter)
    {
        var result = new HashSet<string>();
        foreach (string[] group in script == KanaScript.Katakana ? Katakana : Hiragana)
        {
            if (System.Array.IndexOf(group, baseLetter) < 0) continue;
            foreach (string letter in group)
                if (letter != baseLetter) result.Add(letter);
        }
        return result;
    }

    // Índices del XML: 0-34 básicos, 35-54 con tenten, 55-59 con maru, 60-70 resto y vocales
    public static int BaseIndex(int index)
    {
        if (index >= 35 && index <= 54) return index - 35;
        if (index >= 55 && index <= 59) return index - 40;
        return index;
    }

    // La letra base y sus versiones con tenten y maru (p. ej. ha -> ha, ba, pa)
    public static List<int> Variants(int baseIndex)
    {
        var result = new List<int> { baseIndex };
        if (baseIndex >= 0 && baseIndex <= 19) result.Add(baseIndex + 35);
        if (baseIndex >= 15 && baseIndex <= 19) result.Add(baseIndex + 40);
        return result;
    }
}
