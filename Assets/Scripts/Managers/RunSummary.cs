using System.Collections.Generic;
using System.Linq;

// Lo que se enseña de una partida al acabarla. Se copia antes de que RunState vuelva a cero
public class RunSummary
{
    public readonly int seed;
    public readonly int act;
    public readonly BossType boss;   // None si no se llegó al acto del jefe
    public readonly int mistakes;
    // Los kana fallados y cuántas veces cada uno, de más a menos
    public readonly List<(string letter, int times)> missedKana;

    public RunSummary(RunState run, bool inBossAct)
    {
        seed = run.seed;
        act = run.act;
        boss = inBossAct ? run.boss : BossType.None;
        mistakes = run.mistakes;
        missedKana = run.missedKana.GroupBy(k => k).Select(g => (g.Key, g.Count()))
            .OrderByDescending(k => k.Item2).ToList();
    }
}
