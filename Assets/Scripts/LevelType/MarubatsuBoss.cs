using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Lógica del jefe "Marubatsu de kana" (tres en raya contra el cuaderno), sin nada de interfaz.
// Cada casilla tiene un kana. El jugador elige una casilla libre y responde su romaji:
// si acierta pone su ○; si falla pierde vida y no pone nada. Después el cuaderno pone su ×.
// Gana quien haga tres en raya. En empate se reparte un tablero nuevo.
public class MarubatsuBoss
{
    public enum Mark { Empty, Player, Notebook }
    public enum Result { Continue, PlayerWon, NotebookWon, Draw }

    public readonly int[] kana = new int[9];
    public readonly Mark[] cells = new Mark[9];

    readonly KanaScript script;
    readonly List<int> pool;

    // Probabilidad de que el cuaderno juegue bien (ganar o bloquear) en cada turno.
    // Con 1 juega perfecto y el tres en raya no se puede ganar; con 0 juega al azar.
    public float notebookSkill = 0.6f;

    static readonly int[][] Lines =
    {
        new[] { 0, 1, 2 }, new[] { 3, 4, 5 }, new[] { 6, 7, 8 },  // filas
        new[] { 0, 3, 6 }, new[] { 1, 4, 7 }, new[] { 2, 5, 8 },  // columnas
        new[] { 0, 4, 8 }, new[] { 2, 4, 6 },                     // diagonales
    };

    public MarubatsuBoss(KanaScript script, List<int> pool, float notebookSkill = 0.6f)
    {
        this.script = script;
        this.pool = pool;
        this.notebookSkill = notebookSkill;
        NewBoard();
    }

    // Tablero nuevo con 9 kana de romaji distintos, eligiendo antes los que más fallas
    public void NewBoard()
    {
        var used = new HashSet<string>();
        var candidates = pool.OrderByDescending(i => KanaStats.Weight(script, i) + Random.value * 2f).ToList();

        int n = 0;
        foreach (int k in candidates)
        {
            if (n >= 9) break;
            if (!used.Add(KanaDatabase.GetRomaji(k))) continue;
            kana[n] = k;
            cells[n] = Mark.Empty;
            n++;
        }

        if (n < 9) Debug.LogError("Marubatsu: hacen falta 9 kana con romaji distinto y solo hay " + n);
    }

    public bool CanPlay(int cell) => cell >= 0 && cell < 9 && cells[cell] == Mark.Empty;

    // El jugador ha elegido 'cell' y ha respondido 'romaji'. Devuelve si ha acertado y cómo queda la partida.
    public Result PlayerTurn(int cell, string romaji, out bool correct)
    {
        correct = false;
        if (!CanPlay(cell)) return Result.Continue;

        correct = romaji == KanaDatabase.GetRomaji(kana[cell]);
        if (correct)
        {
            cells[cell] = Mark.Player;
            Result afterPlayer = Evaluate();
            if (afterPlayer != Result.Continue) return afterPlayer;
        }

        // Turno del cuaderno
        int move = NotebookMove();
        if (move >= 0) cells[move] = Mark.Notebook;
        return Evaluate();
    }

    public Result Evaluate()
    {
        foreach (int[] line in Lines)
        {
            Mark m = cells[line[0]];
            if (m != Mark.Empty && m == cells[line[1]] && m == cells[line[2]])
                return m == Mark.Player ? Result.PlayerWon : Result.NotebookWon;
        }
        return cells.All(c => c != Mark.Empty) ? Result.Draw : Result.Continue;
    }

    // El cuaderno: si juega bien, gana si puede, si no bloquea, si no el centro o una esquina.
    // Si no, pone su × en una casilla libre al azar.
    int NotebookMove()
    {
        if (Random.value < notebookSkill)
        {
            int win = FindLineCompletion(Mark.Notebook);
            if (win >= 0) return win;

            int block = FindLineCompletion(Mark.Player);
            if (block >= 0) return block;

            if (cells[4] == Mark.Empty) return 4;
        }
        else
        {
            List<int> any = Enumerable.Range(0, 9).Where(c => cells[c] == Mark.Empty).ToList();
            return any.Count > 0 ? any[Random.Range(0, any.Count)] : -1;
        }

        int[] corners = { 0, 2, 6, 8 };
        List<int> free = corners.Where(c => cells[c] == Mark.Empty).ToList();
        if (free.Count == 0) free = Enumerable.Range(0, 9).Where(c => cells[c] == Mark.Empty).ToList();
        return free.Count > 0 ? free[Random.Range(0, free.Count)] : -1;
    }

    // Casilla que completa tres en raya para 'mark' (-1 si no hay)
    int FindLineCompletion(Mark mark)
    {
        foreach (int[] line in Lines)
        {
            int mine = line.Count(i => cells[i] == mark);
            int empty = line.Count(i => cells[i] == Mark.Empty);
            if (mine == 2 && empty == 1)
                return line.First(i => cells[i] == Mark.Empty);
        }
        return -1;
    }
}
