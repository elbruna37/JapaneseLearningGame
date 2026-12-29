using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Lógica del jefe "Marubatsu de kana", sin nada de interfaz: dos tres en raya a la vez contra el cuaderno.
// Los dos tableros llevan los mismos 9 kana en distinto orden, el izquierdo en hiragana y el derecho en katakana.
// Por turnos, cada uno canta un romaji libre y su marca cae donde esté ese kana en cada tablero.
// Gana quien haga tres en raya en cualquiera de los dos. No hay respuestas falladas: quien confunde un kana
// pone la marca donde no quería, y el cuaderno juega siempre la mejor jugada.
//
// Los kana se nombran por su posición en 'kana' (0 a 8), que es la "palabra" que se canta.
public class MarubatsuBoss
{
    public enum Mark { Empty, Player, Notebook }
    public enum Result { Continue, PlayerWon, NotebookWon, Draw }

    public const int Size = 9;
    public const int BoardCount = 2;

    // Los 9 kana del tablero (índices de KanaDatabase), ordenados por romaji
    public readonly int[] kana = new int[Size];
    // Quién ha cantado cada palabra
    public readonly Mark[] marks = new Mark[Size];

    // wordAt[tablero][casilla] = palabra que hay en esa casilla
    readonly int[][] wordAt = { new int[Size], new int[Size] };

    // Partida en bits: una máscara de 9 bits por jugador, con las palabras que ha cantado
    const int Full = (1 << Size) - 1;
    readonly bool[] wins = new bool[Full + 1];
    // Valor de cada posición para quien mueve, calculado una vez por tablero (NotSolved = sin calcular)
    readonly sbyte[] values = new sbyte[1 << (2 * Size)];
    const sbyte NotSolved = sbyte.MinValue;

    static readonly int[][] Lines =
    {
        new[] { 0, 1, 2 }, new[] { 3, 4, 5 }, new[] { 6, 7, 8 },  // filas
        new[] { 0, 3, 6 }, new[] { 1, 4, 7 }, new[] { 2, 5, 8 },  // columnas
        new[] { 0, 4, 8 }, new[] { 2, 4, 6 },                     // diagonales
    };

    public static KanaScript ScriptOf(int board) => board == 0 ? KanaScript.Hiragana : KanaScript.Katakana;

    public int WordAt(int board, int cell) => wordAt[board][cell];
    public int CellOf(int board, int word) => System.Array.IndexOf(wordAt[board], word);
    public int KanaAt(int board, int cell) => kana[wordAt[board][cell]];
    public string Romaji(int word) => KanaDatabase.GetRomaji(kana[word]);
    public bool CanCall(int word) => word >= 0 && word < Size && marks[word] == Mark.Empty;

    public List<int> FreeWords() => Enumerable.Range(0, Size).Where(CanCall).ToList();

    // =========================
    // TABLEROS
    // =========================

    // Reparte dos tableros nuevos con 9 kana de 'pool'. Con 'similar' salen por grupos que se confunden (シ y ツ, ぬ y め...)
    public void NewBoards(List<int> pool, bool similar)
    {
        List<int> picked = PickKana(pool, similar);
        if (picked.Count < Size)
        {
            Debug.LogError("Marubatsu: hacen falta 9 kana con romaji distinto y solo hay " + picked.Count);
            return;
        }

        picked.Sort((a, b) => string.CompareOrdinal(KanaDatabase.GetRomaji(a), KanaDatabase.GetRomaji(b)));
        for (int i = 0; i < Size; i++)
        {
            kana[i] = picked[i];
            marks[i] = Mark.Empty;
        }

        // El jugador empieza, y siempre tiene que poder ganar aunque el cuaderno no falle.
        // Con dos órdenes distintos casi siempre es así; si no, se vuelven a barajar
        for (int attempt = 0; attempt < 100; attempt++)
        {
            Shuffle(wordAt[0]);
            Shuffle(wordAt[1]);
            Prepare();
            if (Value(0, 0) > 0) return;
        }
        Debug.LogWarning("Marubatsu: no se ha encontrado un reparto que el jugador pueda ganar seguro");
    }

    static void Shuffle(int[] board)
    {
        for (int i = 0; i < Size; i++) board[i] = i;
        for (int i = Size - 1; i > 0; i--)
        {
            int j = RunRandom.Level.Range(0, i + 1);
            (board[i], board[j]) = (board[j], board[i]);
        }
    }

    // Salen más los que más fallas. Nunca dos con el mismo romaji (じ y ぢ): no se sabría cuál se canta
    static List<int> PickKana(List<int> pool, bool similar)
    {
        var result = new List<int>();
        var usedRomaji = new HashSet<string>();
        List<int> free = pool.ToList();

        while (result.Count < Size && free.Count > 0)
        {
            int seed = LevelGenerator.WeightedPick(free, Weight);
            Add(seed);
            if (!similar) continue;

            // Uno o dos que se confunden con él, en hiragana o en katakana
            KanaScript script = RunRandom.Level.Value < 0.5f ? KanaScript.Hiragana : KanaScript.Katakana;
            string letter = KanaDatabase.GetRomaji(KanaSimilarity.BaseIndex(seed));
            HashSet<string> letters = KanaSimilarity.SimilarBaseLetters(script, letter);
            List<int> lookalikes = free.Where(k => k == KanaSimilarity.BaseIndex(k) && letters.Contains(KanaDatabase.GetRomaji(k)))
                .OrderBy(_ => RunRandom.Level.Value).Take(2).ToList();
            foreach (int k in lookalikes)
                if (result.Count < Size) Add(k);
        }
        return result;

        void Add(int k)
        {
            if (usedRomaji.Add(KanaDatabase.GetRomaji(k))) result.Add(k);
            free.RemoveAll(x => usedRomaji.Contains(KanaDatabase.GetRomaji(x)));
        }
    }

    // Se juega con las dos escrituras a la vez: cuenta la que peor se lleva
    static float Weight(int kana) => LevelGenerator.InvertIfNeeded(
        Mathf.Max(KanaStats.Weight(KanaScript.Hiragana, kana), KanaStats.Weight(KanaScript.Katakana, kana)));

    // =========================
    // PARTIDA
    // =========================

    // 'who' canta 'word': su marca cae en los dos tableros
    public Result Call(int word, Mark who)
    {
        if (!CanCall(word)) return Evaluate();
        marks[word] = who;
        return Evaluate();
    }

    public Result Evaluate()
    {
        if (wins[Mask(Mark.Player)]) return Result.PlayerWon;
        if (wins[Mask(Mark.Notebook)]) return Result.NotebookWon;
        return marks.All(m => m != Mark.Empty) ? Result.Draw : Result.Continue;
    }

    // Casillas de las líneas completas de 'who' en un tablero (vacía si no hay)
    public List<int> WinningCells(int board, Mark who) =>
        Lines.Where(line => line.All(c => marks[wordAt[board][c]] == who)).SelectMany(line => line).Distinct().ToList();

    // La mejor jugada del cuaderno: gana cuanto antes o, si no puede, aguanta todo lo posible. Entre iguales, al azar.
    // Devuelve -1 si no quedan palabras.
    public int BestNotebookCall()
    {
        int mine = Mask(Mark.Notebook), theirs = Mask(Mark.Player);
        int best = -1, bestValue = int.MinValue, ties = 0;
        foreach (int word in FreeWords())
        {
            int value = ValueOfCall(mine, theirs, word);
            if (value > bestValue) { bestValue = value; best = word; ties = 1; }
            else if (value == bestValue && RunRandom.Level.Range(0, ++ties) == 0) best = word;
        }
        return best;
    }

    int Mask(Mark who)
    {
        int mask = 0;
        for (int i = 0; i < Size; i++)
            if (marks[i] == who) mask |= 1 << i;
        return mask;
    }

    // =========================
    // JUEGO PERFECTO (negamax con memoria; un tablero entero se calcula en un instante)
    // =========================

    void Prepare()
    {
        for (int i = 0; i < values.Length; i++) values[i] = NotSolved;

        var lineMasks = new List<int>();
        foreach (int[] board in wordAt)
            foreach (int[] line in Lines)
                lineMasks.Add(line.Aggregate(0, (mask, cell) => mask | 1 << board[cell]));

        for (int mask = 0; mask < wins.Length; mask++)
            wins[mask] = lineMasks.Any(line => (mask & line) == line);
    }

    // Valor para quien mueve: positivo si gana (más cuanto antes), negativo si pierde y 0 si empata
    int Value(int mover, int other)
    {
        int key = mover | other << Size;
        if (values[key] != NotSolved) return values[key];

        int best = int.MinValue;
        for (int word = 0; word < Size; word++)
            if (((mover | other) >> word & 1) == 0)
                best = Mathf.Max(best, ValueOfCall(mover, other, word));

        if (best == int.MinValue) best = 0;   // no quedan palabras: empate
        values[key] = (sbyte)best;
        return best;
    }

    int ValueOfCall(int mover, int other, int word)
    {
        int after = mover | 1 << word;
        if (!wins[after]) return -Value(other, after);

        int empty = Size;
        for (int used = after | other; used != 0; used &= used - 1) empty--;
        return empty + 1;
    }
}
