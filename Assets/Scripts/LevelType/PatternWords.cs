using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Palabras del repaso "Descubrir el patrón". Están en Resources/Repaso/palabras.txt, una por línea:
// palabra, romaji, significado, nombre de su dibujo (Resources/Repaso/Dibujos) y nivel del juego, separados por tabuladores.
// Todas tienen que estar también en el glosario (Vocabulary), en su nivel.
public static class PatternWords
{
    public class Word
    {
        public string text;   // como se enseña: en el repaso de katakana, las de hiragana también van en katakana
        public string kana;   // como está en el glosario
        public string romaji;
        public string meaning;
        public string drawing;
        public KanaScript script;   // la de 'text'
        public int level;

        public Sprite LoadDrawing() => Resources.Load<Sprite>("Repaso/Dibujos/" + drawing);
        public int Times(char letter) => text.Count(c => c == letter);

        // En el tutorial todavía no se saben leer ゃ, っ ni ー
        public bool OnlyFullKana => text.All(c => KanaDatabase.TryFind(c, out _, out _));

        // En Unicode cada katakana está 0x60 posiciones detrás de su hiragana. Lo que ya es katakana se queda igual
        public Word InKatakana() => new Word
        {
            text = string.Concat(text.Select(c => c >= 'ぁ' && c <= 'ゖ' ? (char)(c + 0x60) : c)),
            kana = kana, romaji = romaji, meaning = meaning, drawing = drawing, level = level, script = KanaScript.Katakana
        };
    }

    static List<Word> words;

    // Las que pueden salir en el repaso de un nivel del juego. En el tutorial se practican los kana de 'script', así que salen
    // todas escritas con ella (menos las que solo existen en katakana, que no van en hiragana). En el nivel 1, solo sus palabras
    public static List<Word> For(CourseLevel level, KanaScript script)
    {
        if (level != CourseLevel.Tutorial) return All.Where(w => w.level == (int)level && w.script == script).ToList();
        IEnumerable<Word> written = script == KanaScript.Katakana ? All.Select(w => w.InKatakana()) : All.Where(w => w.script == script);
        return written.Where(w => w.OnlyFullKana).ToList();
    }

    public static List<Word> All
    {
        get
        {
            if (words == null) words = Read(Resources.Load<TextAsset>("Repaso/palabras").text);
            return words;
        }
    }

    static List<Word> Read(string file)
    {
        var result = new List<Word>();
        foreach (string line in file.Split('\n'))
        {
            string[] parts = line.Trim('\r', '\uFEFF').Split('\t');
            if (parts.Length < 5) continue;
            result.Add(new Word
            {
                text = parts[0].Trim(),
                kana = parts[0].Trim(),
                romaji = parts[1].Trim(),
                meaning = parts[2].Trim(),
                drawing = parts[3].Trim(),
                level = int.Parse(parts[4]),
                script = parts[0].Trim()[0] >= '゠' ? KanaScript.Katakana : KanaScript.Hiragana
            });
        }
        return result;
    }
}
