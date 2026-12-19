using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Lógica del jefe "Bōkeshi de kana", sin nada de interfaz.
// En cada ronda el jefe pide una consonante (p. ej. "k") y reparte muchos kana en la página.
// El jugador tiene que marcar los 5 de esa fila (ka, ki, ku, ke, ko). Los distractores son kana
// parecidos y las versiones con tenten y maru de la misma fila (ga, gi...), que son la trampa.
// Cada kana equivocado cuesta vida. Superar 'roundsToWin' rondas vence al jefe.
public class BokeshiBoss
{
    public enum Result { Correct, Wrong, AlreadyFound, RoundComplete, BossDefeated }

    // Filas básicas de 5 kana (índices de charList.xml): k, s, t, h, n, m, r
    static readonly int[] RowStarts = { 0, 5, 10, 15, 20, 25, 30 };

    public int roundsToWin = 3;
    public int gridSize = 15;

    public int RoundsWon { get; private set; }
    public List<int> Grid { get; private set; } = new List<int>();
    public List<int> Target { get; private set; } = new List<int>();
    public string Consonant { get; private set; } = "";

    readonly KanaScript script;
    readonly HashSet<int> found = new HashSet<int>();
    int lastRow = -1;

    public BokeshiBoss(KanaScript script, int roundsToWin = 3, int gridSize = 15)
    {
        this.script = script;
        this.roundsToWin = roundsToWin;
        this.gridSize = Mathf.Max(gridSize, 10);
        NewRound();
    }

    public void NewRound()
    {
        // La fila no se repite en dos rondas seguidas
        List<int> rows = Enumerable.Range(0, RowStarts.Length).Where(r => r != lastRow).ToList();
        int row = rows[Random.Range(0, rows.Count)];
        lastRow = row;

        Target = Enumerable.Range(RowStarts[row], 5).ToList();
        Consonant = KanaDatabase.GetRomaji(Target[0]).Substring(0, 1);
        found.Clear();

        // Distractores: primero las versiones con tenten y maru de la fila y los kana parecidos, luego el resto
        HashSet<int> traps = new HashSet<int>();
        foreach (int k in Target)
        {
            foreach (int v in KanaSimilarity.Variants(k)) traps.Add(v);
            HashSet<string> similar = KanaSimilarity.SimilarBaseLetters(script, KanaDatabase.GetRomaji(k));
            for (int i = 0; i < KanaDatabase.Count; i++)
                if (KanaSimilarity.BaseIndex(i) == i && similar.Contains(KanaDatabase.GetRomaji(i)))
                    traps.Add(i);
        }
        traps.ExceptWith(Target);

        List<int> others = Enumerable.Range(0, KanaDatabase.Count)
            .Where(i => !Target.Contains(i))
            .OrderBy(i => traps.Contains(i) ? 0 : 1)
            .ThenBy(_ => Random.value)
            .Take(gridSize - Target.Count)
            .ToList();

        Grid = Target.Concat(others).OrderBy(_ => Random.value).ToList();
    }

    public bool IsFound(int kana) => found.Contains(kana);

    public Result Pick(int kana)
    {
        if (!Target.Contains(kana)) return Result.Wrong;
        if (!found.Add(kana)) return Result.AlreadyFound;
        if (found.Count < Target.Count) return Result.Correct;

        RoundsWon++;
        if (RoundsWon >= roundsToWin) return Result.BossDefeated;
        return Result.RoundComplete;
    }
}
