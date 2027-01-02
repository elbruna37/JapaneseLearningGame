using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// El vocabulario del glosario, por los niveles del juego (el N5 se reparte en varios). El 1 tiene sus 40 palabras;
// el 2, de momento, solo las que salen en los repasos, y el 3 está vacío.
// Cada nivel está en Resources/Glosario/vocabulario_N.txt. Una línea "# Nombre" empieza un tema y las demás son palabras:
// kana, kanji (vacío si no se escribe con los de su nivel), significado y truco, separados por tabuladores.
// Las que no se leen como se escriben llevan además su romaji, con las sílabas separadas por espacios.
public static class Vocabulary
{
    public const int Levels = 3;

    public class Word
    {
        public string kana, kanji, meaning, hint, romaji;
        public string key;   // con lo que se guarda que ya se ha visto (KanaStats)
    }

    public class Theme
    {
        public string name;
        public readonly List<Word> words = new List<Word>();
    }

    static List<Theme>[] levels;
    static Dictionary<string, List<Word>> byKana;

    // Los temas de un nivel, del 1 al 3. Vacío si todavía no tiene palabras
    public static List<Theme> Level(int level)
    {
        Load();
        return levels[level - 1];
    }

    // La palabra que ha salido en un nivel del juego. 'meaning' distingue las que se escriben igual (はし: puente o palillos).
    // null si no está en el glosario
    public static Word Find(string kana, string meaning)
    {
        Load();
        if (!byKana.TryGetValue(kana, out List<Word> same)) return null;
        return same.Find(w => w.meaning.Replace(", ", ",").Split(',').Contains(meaning)) ?? same[0];
    }

    static void Load()
    {
        if (levels != null) return;
        byKana = new Dictionary<string, List<Word>>();
        levels = new List<Theme>[Levels];
        for (int i = 0; i < Levels; i++)
        {
            TextAsset file = Resources.Load<TextAsset>("Glosario/vocabulario_" + (i + 1));
            levels[i] = file != null ? Read(file.text) : new List<Theme>();
        }
    }

    static List<Theme> Read(string file)
    {
        var themes = new List<Theme>();
        foreach (string raw in file.Split('\n'))
        {
            string line = raw.Trim('\r', '\uFEFF');
            if (line.StartsWith("# "))
            {
                themes.Add(new Theme { name = line.Substring(2) });
                continue;
            }

            string[] parts = line.Split('\t');
            if (parts.Length < 4 || themes.Count == 0) continue;
            var word = new Word { kana = parts[0], kanji = parts[1], meaning = parts[2], hint = parts[3], romaji = parts.Length > 4 ? parts[4] : "" };

            // Las que se escriben igual se distinguen por su orden en el archivo
            if (!byKana.TryGetValue(word.kana, out List<Word> same)) byKana[word.kana] = same = new List<Word>();
            same.Add(word);
            word.key = same.Count == 1 ? word.kana : word.kana + same.Count;
            themes[themes.Count - 1].words.Add(word);
        }
        return themes;
    }
}
