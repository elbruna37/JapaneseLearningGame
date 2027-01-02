using System.Collections.Generic;
using System.Linq;

// Lo que se enseña de una partida al acabarla. Se copia antes de que RunState vuelva a cero
public class RunSummary
{
    public readonly int seed;
    public readonly CourseLevel level;
    public readonly int act;
    public readonly BossType boss;   // None si no se llegó al acto del jefe
    public readonly int mistakes;
    public readonly int hitPercent;   // -1 si no se llegó a responder nada
    public readonly int bestStreak;
    public readonly int seconds;
    // Los kana fallados (o las palabras, en el nivel 1) y cuántas veces cada uno, de más a menos
    public readonly List<(string letter, int times)> missedKana;

    public RunSummary(RunState run, bool inBossAct)
    {
        seed = run.seed;
        level = run.level;
        act = run.act;
        boss = inBossAct ? run.boss : BossType.None;
        mistakes = run.mistakes;
        // Hacia abajo: con algún fallo nunca pone 100 %
        int answers = run.hits + run.mistakes;
        hitPercent = answers > 0 ? run.hits * 100 / answers : -1;
        bestStreak = run.bestStreak;
        seconds = (int)run.seconds;
        missedKana = run.missedKana.GroupBy(k => k).Select(g => (g.Key, g.Count()))
            .OrderByDescending(k => k.Item2).ToList();
    }
}
