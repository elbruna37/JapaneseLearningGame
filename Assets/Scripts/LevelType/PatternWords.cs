using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Palabras del repaso "Descubrir el patrón". Están en Resources/Repaso/palabras.txt, una por línea:
// palabra, romaji, significado y nombre de su dibujo (Resources/Repaso/Dibujos), separados por tabuladores.
public static class PatternWords
{
    public class Word
    {
        public string text;
        public string romaji;
        public string meaning;
        public string drawing;
        public KanaScript script;

        public Sprite LoadDrawing() => Resources.Load<Sprite>("Repaso/Dibujos/" + drawing);
        public int Times(char letter) => text.Count(c => c == letter);
    }

    static List<Word> words;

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
            if (parts.Length < 4) continue;
            result.Add(new Word
            {
                text = parts[0].Trim(),
                romaji = parts[1].Trim(),
                meaning = parts[2].Trim(),
                drawing = parts[3].Trim(),
                script = parts[0].Trim()[0] >= '゠' ? KanaScript.Katakana : KanaScript.Hiragana
            });
        }
        return result;
    }
}
