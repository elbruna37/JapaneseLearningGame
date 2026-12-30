using System.Collections.Generic;

// Cómo se lee una palabra escrita en kana, sílaba a sílaba, para poner el romaji debajo de cada letra.
// Las letras que se leen juntas (きゃ, ティ) van en la misma sílaba
public static class KanaRomaji
{
    public class Syllable
    {
        public int start, length;   // letras de la palabra que ocupa
        public string romaji;
    }

    const string SmallY = "ゃゅょャュョ";
    const string SmallVowels = "ぁぃぅぇぉァィゥェォ";
    const string Vowels = "aiueo";

    // 'exact' es el romaji ya separado por espacios, para las palabras que no se leen como se escriben (こんにちは). Puede ir vacío
    public static List<Syllable> Split(string word, string exact = "")
    {
        var result = new List<Syllable>();
        for (int i = 0; i < word.Length; i++)
        {
            char letter = word[i];
            Syllable last = result.Count > 0 ? result[result.Count - 1] : null;

            if (last != null && SmallY.IndexOf(letter) >= 0)
            {
                string start = last.romaji.Substring(0, last.romaji.Length - 1);   // sin la i
                bool noY = start == "sh" || start == "ch" || start == "j";
                last.romaji = start + (noY ? "" : "y") + "auo"[SmallY.IndexOf(letter) % 3];
                last.length++;
            }
            else if (last != null && SmallVowels.IndexOf(letter) >= 0)
            {
                string start = last.romaji == "u" ? "w" : last.romaji.Substring(0, last.romaji.Length - 1);
                last.romaji = start + Vowels[SmallVowels.IndexOf(letter) % 5];
                last.length++;
            }
            else result.Add(new Syllable { start = i, length = 1, romaji = Read(letter, last) });
        }

        // La っ dobla la consonante que viene detrás
        for (int i = 0; i < result.Count - 1; i++)
            if (IsSmallTsu(word[result[i].start]))
                result[i].romaji = result[i + 1].romaji.StartsWith("ch") ? "t" : result[i + 1].romaji.Substring(0, 1);

        string[] parts = string.IsNullOrEmpty(exact) ? new string[0] : exact.Split(' ');
        for (int i = 0; i < parts.Length && i < result.Count; i++) result[i].romaji = parts[i];
        return result;
    }

    static string Read(char letter, Syllable last)
    {
        if (letter == 'ー') return last != null ? last.romaji.Substring(last.romaji.Length - 1) : "";
        return KanaDatabase.TryFind(letter, out _, out int kana) ? KanaDatabase.GetRomaji(kana) : "";
    }

    static bool IsSmallTsu(char letter) => letter == 'っ' || letter == 'ッ';
}
