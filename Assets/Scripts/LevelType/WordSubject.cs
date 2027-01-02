using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Las variantes del test de palabras del nivel 1. Cada una tiene su botón en el selector
public enum WordTest
{
    None,      // test de kana
    Meaning,   // sale la palabra y se elige qué significa
    Word       // sale el significado y se elige la palabra
}

public static class WordTestExtensions
{
    public static string DisplayName(this WordTest test)
    {
        switch (test)
        {
            case WordTest.Meaning: return "Test: significado";
            case WordTest.Word: return "Test: traducción";
            default: return "Test";
        }
    }

    public static string Description(this WordTest test)
    {
        switch (test)
        {
            case WordTest.Meaning: return "De japonés a español";
            case WordTest.Word: return "De español a japonés";
            default: return "";
        }
    }
}

// Las palabras del nivel 1, para el test. Cada acto añade un tema del glosario a los de los actos anteriores.
public class WordSubject : TestSubject
{
    class Entry
    {
        public PatternWords.Word word;    // con el significado en una sola palabra
        public Vocabulary.Word glossary;  // con el truco
        public int theme;                 // desde 0, en el orden del glosario
        public string baseMeaning;        // sin la aclaración: "yo (formal)" es "yo"
    }

    const int Level = (int)CourseLevel.N5;
    const float NewWordBoost = 3f;
    const int SimilarCount = 5;

    static List<Entry> entries;

    readonly WordTest test;
    public WordSubject(WordTest test) => this.test = test;

    static List<Entry> Entries
    {
        get
        {
            if (entries != null) return entries;
            entries = new List<Entry>();
            List<Vocabulary.Theme> themes = Vocabulary.Level(Level);
            foreach (PatternWords.Word word in PatternWords.All.Where(w => w.level == Level))
            {
                Vocabulary.Word glossary = Vocabulary.Find(word.kana, word.meaning);
                int theme = themes.FindIndex(t => t.words.Contains(glossary));
                if (theme < 0)
                {
                    Debug.LogError("El glosario no tiene '" + word.kana + "' en el nivel " + Level);
                    continue;
                }
                entries.Add(new Entry { word = word, glossary = glossary, theme = theme, baseMeaning = word.meaning.Split('(')[0].Trim() });
            }
            return entries;
        }
    }

    public static int ThemeCount => Vocabulary.Level(Level).Count;

    public override string Id => test.ToString();
    public override List<int> All => Enumerable.Range(0, Entries.Count).ToList();
    public override List<int> ForAct(int act) => All.Where(i => Entries[i].theme < Mathf.Max(1, act)).ToList();

    public override int GroupOf(int index) => index;
    public override bool AvoidsRepeats(int act) => true;
    public override bool AsksAllFirst => true;
    public override int OptionCount(int act) => act == 1 ? 3 : 4;   // las palabras ocupan más que el romaji: con 5 no caben
    public override bool IsHard(int act) => act >= ThemeCount;

    public override string Question(int index) => test == WordTest.Meaning ? Entries[index].word.text : Entries[index].word.meaning;
    public override string Answer(int index) => test == WordTest.Meaning ? Entries[index].word.meaning : Entries[index].word.text;
    public override string OnButton(string answer) => InTwoLines(answer);

    // «yo (formal)» no cabe en una línea: la aclaración va debajo
    public static string InTwoLines(string text) => text.Replace(" (", "\n(");

    public override string Name(int index) => Entries[index].word.text;
    public override string Reading(int index) => Entries[index].word.meaning;
    public override string Hint(int index) => Entries[index].glossary.hint;

    public override HashSet<int> Similar(int index) =>
        new HashSet<int>(All.Where(i => i != index).OrderByDescending(i => Likeness(Entries[index], Entries[i])).Take(SimilarCount));

    // Cuantos más kana compartan, más se parecen. A igualdad, las de largo parecido y las del mismo tema
    static int Likeness(Entry a, Entry b) => 3 * a.word.text.Distinct().Count(c => b.word.text.Contains(c))
        - Mathf.Abs(a.word.text.Length - b.word.text.Length) + (a.theme == b.theme ? 1 : 0);

    // く y きゅう son «nueve», y わたし y わたくし, «yo»
    public override bool AlsoCorrect(int index, int other) => Entries[index].baseMeaning == Entries[other].baseMeaning;

    // Las que trae el acto salen más que las de los anteriores
    public override float Boost(int index, int act) => Entries[index].theme == act - 1 ? NewWordBoost : 1f;

    string Key(int index) => Entries[index].glossary.key;

    public override void MarkSeen(int index)
    {
        KanaStats.MarkSeen(Entries[index].word.text);
        KanaStats.MarkSeen(new[] { Entries[index].glossary });
    }

    public override int Weight(int index) => KanaStats.WordWeight(Key(index));
    public override void AddWeight(int index, int amount) => KanaStats.AddWordWeight(Key(index), amount);
    public override void RegisterHit(int index) => KanaStats.RegisterWordHit(Key(index));
    public override void RegisterFail(int index, int chosen) => KanaStats.RegisterWordFail(Key(index), chosen >= 0 ? Key(chosen) : "");
    public override void CountHit() { }   // KanaStats solo cuenta los kana
    public override int Confusion(int index)
    {
        string key = KanaStats.WordConfusion(Key(index));
        return key == "" ? -1 : Entries.FindIndex(e => e.glossary.key == key);
    }
    public override void ClearConfusion(int index) => KanaStats.ClearWordConfusion(Key(index));
}
