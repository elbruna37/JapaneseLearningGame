using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Word = PatternWords.Word;

public enum PatternKind
{
    OneKana,       // el kana que comparten las 4 palabras, sin letras que se le parezcan
    TwoKana,       // un kana en dos de las palabras y otro en las otras dos
    SimilarKana,   // como OneKana, pero con letras parecidas a él
    Katakana       // como OneKana, en katakana
}

// Un tablero de "Descubrir el patrón": 4 palabras y el kana (o los dos) que se repite en ellas.
// La solución es única: ninguna otra letra está en las 4 palabras (con dos kana, ninguna otra está en más de una).
public class PatternBoard
{
    public const int WordCount = 4;
    const int Tries = 40;   // grupos de palabras que se sortean por kana; se queda el mejor

    public KanaScript Script { get; private set; }
    public List<int> Kana { get; private set; }     // los que hay que descubrir
    public List<Word> Words { get; private set; }

    public string Letter(int kana) => Letter(Script, kana);
    static string Letter(KanaScript script, int kana) =>
        KanaDatabase.Get(kana, script == KanaScript.Hiragana ? KanaFace.Hiragana : KanaFace.Katakana);

    // Prefiere kana del acto, cuanto más peso más probable. 'used' son los tableros anteriores del nivel:
    // sus kana no se repiten, y sus palabras solo si no queda otra. Si con lo ideal no hay palabras, afloja poco a poco.
    public static PatternBoard Create(PatternKind kind, int act, List<PatternBoard> used)
    {
        KanaScript script = kind == PatternKind.Katakana ? KanaScript.Katakana : KanaScript.Hiragana;
        List<Word> all = PatternWords.All.Where(w => w.script == script).ToList();
        List<Word> fresh = all.Where(w => !used.Any(b => b.Words.Contains(w))).ToList();
        List<int> usedKana = used.Where(b => b.Script == script).SelectMany(b => b.Kana).ToList();
        List<int> actKana = LevelGenerator.KanaForAct(act).Except(usedKana).ToList();
        List<int> anyKana = Enumerable.Range(0, KanaDatabase.Count).Except(usedKana).ToList();

        // El último número son las palabras con letras parecidas que se exigen en SimilarKana. Con 0 vale cualquier grupo
        return Find(kind, script, actKana, fresh, 2)
            ?? Find(kind, script, actKana, fresh, 1)
            ?? Find(kind, script, actKana, all, 0)
            ?? Find(kind, script, anyKana, fresh, 1)
            ?? Find(kind, script, anyKana, all, 0);
    }

    static PatternBoard Find(PatternKind kind, KanaScript script, List<int> pool, List<Word> words, int minSimilar)
    {
        List<int> kana = ByWeight(script, pool);
        if (kind == PatternKind.TwoKana)
        {
            for (int b = 1; b < kana.Count; b++)
                for (int a = 0; a < b; a++)
                {
                    List<Word> pair = FindTwo(Letter(script, kana[a])[0], Letter(script, kana[b])[0], words);
                    if (pair != null) return new PatternBoard { Script = script, Kana = new List<int> { kana[a], kana[b] }, Words = pair };
                }
            return null;
        }

        foreach (int k in kana)
        {
            List<Word> four = FindOne(kind, script, k, words, minSimilar);
            if (four != null) return new PatternBoard { Script = script, Kana = new List<int> { k }, Words = four };
        }
        return null;
    }

    // 4 palabras que solo comparten 'kana', con las menos letras parecidas a él que se pueda (o las más, en SimilarKana)
    static List<Word> FindOne(PatternKind kind, KanaScript script, int kana, List<Word> words, int minSimilar)
    {
        char letter = Letter(script, kana)[0];
        List<Word> with = words.Where(w => w.Times(letter) == 1).ToList();
        if (with.Count < WordCount) return null;

        HashSet<char> similar = Similar(script, kana);
        List<Word> best = null;
        int bestSimilar = 0;
        for (int i = 0; i < Tries; i++)
        {
            List<Word> four = Shuffled(with).Take(WordCount).ToList();
            if (SameDrawing(four) || four[0].text.Any(c => c != letter && four.All(w => w.text.IndexOf(c) >= 0))) continue;

            int count = four.Count(w => w.text.Any(similar.Contains));
            bool better = kind == PatternKind.SimilarKana ? count > bestSimilar : count < bestSimilar;
            if (best != null && !better) continue;
            best = four;
            bestSimilar = count;
        }

        if (best == null || minSimilar == 0 || kind == PatternKind.Katakana) return best;
        return (kind == PatternKind.SimilarKana ? bestSimilar >= minSimilar : bestSimilar == 0) ? best : null;
    }

    static List<Word> FindTwo(char a, char b, List<Word> words)
    {
        List<Word> withA = words.Where(w => w.Times(a) == 1 && w.Times(b) == 0).ToList();
        List<Word> withB = words.Where(w => w.Times(b) == 1 && w.Times(a) == 0).ToList();
        if (withA.Count < 2 || withB.Count < 2) return null;

        for (int i = 0; i < Tries; i++)
        {
            List<Word> four = Shuffled(withA).Take(2).Concat(Shuffled(withB).Take(2)).ToList();
            if (SameDrawing(four)) continue;
            // Letras de cada palabra, sin contar dos veces las que repite ella misma
            List<char> letters = four.SelectMany(w => w.text.Distinct()).Where(c => c != a && c != b).ToList();
            if (letters.Distinct().Count() == letters.Count) return Shuffled(four);
        }
        return null;
    }

    static bool SameDrawing(List<Word> words) => words.Select(w => w.drawing).Distinct().Count() < words.Count;

    // Letras que se confunden con el kana: las parecidas y las mismas con tenten o maru
    static HashSet<char> Similar(KanaScript script, int kana)
    {
        int baseKana = KanaSimilarity.BaseIndex(kana);
        HashSet<string> letters = KanaSimilarity.SimilarBaseLetters(script, KanaDatabase.GetRomaji(baseKana));
        letters.Add(KanaDatabase.GetRomaji(baseKana));
        return new HashSet<char>(Enumerable.Range(0, KanaDatabase.Count)
            .Where(k => k != kana && letters.Contains(KanaDatabase.GetRomaji(KanaSimilarity.BaseIndex(k))))
            .Select(k => Letter(script, k)[0]));
    }

    // Todos los kana en un orden al azar en el que los de más peso tienden a ir antes
    static List<int> ByWeight(KanaScript script, List<int> kana) =>
        kana.OrderByDescending(k => Mathf.Pow(RunRandom.Level.Value, 1f / KanaStats.Weight(script, k))).ToList();

    static List<Word> Shuffled(List<Word> words) => words.OrderBy(_ => RunRandom.Level.Value).ToList();
}
