using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Lógica del jefe "Bōkeshi de kana", sin nada de interfaz.
// En cada reparto el cuaderno pide una consonante (p. ej. "k") y llena la página de kana.
// El jugador tiene que marcar los 5 de esa fila (ka, ki, ku, ke, ko). Los demás son kana parecidos
// y las versiones con tenten y maru de la misma fila (ga, gi...), que son la trampa.
public class BokeshiBoss
{
    public enum Result { Correct, Wrong, AlreadyFound }

    // Filas básicas de 5 kana (índices de charList.xml): k, s, t, h, n, m, r
    static readonly int[] RowStarts = { 0, 5, 10, 15, 20, 25, 30 };
    const int RowSize = 5;
    const int NRow = 20;
    const int N = 62;   // ん

    // Se juega en hiragana o en katakana, al azar en cada reparto
    public KanaScript Script { get; private set; }
    public List<int> Grid { get; private set; } = new List<int>();
    public List<int> Target { get; private set; } = new List<int>();
    public string Consonant { get; private set; } = "";
    public bool IsComplete => found.Count == RowSize;

    readonly int gridSize;
    readonly HashSet<int> found = new HashSet<int>();
    int lastRow = -1;

    public BokeshiBoss(int gridSize)
    {
        this.gridSize = gridSize;
    }

    // Reparte otros kana. La fila no se repite en dos repartos seguidos, y salen más las que peor se llevan
    public void NewRound()
    {
        Script = RunRandom.Level.Value < 0.5f ? KanaScript.Hiragana : KanaScript.Katakana;

        List<int> starts = RowStarts.Where(r => r != lastRow).ToList();
        int row = LevelGenerator.WeightedPick(starts, r => Row(r).Sum(Weight));
        lastRow = row;

        Target = Row(row);
        Consonant = KanaDatabase.GetRomaji(row).Substring(0, 1);
        found.Clear();

        // Primero las trampas y luego el resto. Con la fila de la n no sale ん: no se sabría si cuenta
        HashSet<int> traps = Traps();
        List<int> others = Enumerable.Range(0, KanaDatabase.Count)
            .Where(k => !Target.Contains(k) && !(row == NRow && k == N)).ToList();
        List<int> trapsLeft = others.Where(traps.Contains).ToList();
        List<int> restLeft = others.Where(k => !traps.Contains(k)).ToList();

        Grid = Target.ToList();
        while (Grid.Count < gridSize)
        {
            List<int> from = trapsLeft.Count > 0 ? trapsLeft : restLeft;
            int kana = LevelGenerator.WeightedPick(from, Weight);
            from.Remove(kana);
            Grid.Add(kana);
        }
        Grid = Grid.OrderBy(_ => RunRandom.Level.Value).ToList();
    }

    static List<int> Row(int start) => Enumerable.Range(start, RowSize).ToList();

    // Las versiones con tenten y maru de la fila y los kana que se confunden con los suyos
    HashSet<int> Traps()
    {
        var traps = new HashSet<int>();
        foreach (int k in Target)
        {
            traps.UnionWith(KanaSimilarity.Variants(k));
            HashSet<string> similar = KanaSimilarity.SimilarBaseLetters(Script, KanaDatabase.GetRomaji(k));
            traps.UnionWith(Enumerable.Range(0, KanaDatabase.Count)
                .Where(i => KanaSimilarity.BaseIndex(i) == i && similar.Contains(KanaDatabase.GetRomaji(i))));
        }
        return traps;
    }

    float Weight(int kana) => LevelGenerator.InvertIfNeeded(KanaStats.Weight(Script, kana));

    public Result Pick(int kana)
    {
        if (!Target.Contains(kana)) return Result.Wrong;
        return found.Add(kana) ? Result.Correct : Result.AlreadyFound;
    }
}
