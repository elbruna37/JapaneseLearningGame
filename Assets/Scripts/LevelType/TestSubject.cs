using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// De qué pregunta el test (LevelGenerator): kana sueltos en el tutorial y palabras en el nivel 1.
// El test trabaja con índices; aquí se dice qué es cada uno, cómo se pregunta y se responde, y cuánto pesa.
public abstract class TestSubject
{
    // Al cambiar, el test olvida lo que ya ha preguntado
    public abstract string Id { get; }
    public abstract List<int> All { get; }
    public abstract List<int> ForAct(int act);

    // Listas entre las que se sortea la de cada pregunta. null: todas las preguntas salen de ForAct
    public virtual List<int>[] RowsForAct(int act) => null;
    // La lista de la que salen las opciones de 'index'
    public virtual List<int> PoolOf(int index, int act) => ForAct(act);

    // Ni el mismo grupo ni la misma respuesta en dos preguntas seguidas
    public abstract int GroupOf(int index);
    public abstract bool AvoidsRepeats(int act);
    // Antes de repetir una, salen todas las del acto
    public virtual bool AsksAllFirst => false;

    public abstract int OptionCount(int act);
    // Con parecidos o temporizador
    public abstract bool IsHard(int act);

    public abstract string Question(int index);
    public abstract string Answer(int index);
    // En el comentario de después: qué era, qué se lee al lado y el truco
    public abstract string FullName(int index);
    public abstract string Reading(int index);
    public abstract string Hint(int index);
    // Como sale en la lista de fallos del final de la partida
    public abstract string MistakeName(int index);

    public abstract HashSet<int> Similar(int index);
    // 'other' también valdría como respuesta a 'index': no puede salir como incorrecta
    public virtual bool AlsoCorrect(int index, int other) => false;

    // Veces que se multiplica el peso al sortear la pregunta
    public virtual float Boost(int index, int act) => 1f;

    // La memoria de fallos (KanaStats)
    public abstract void MarkSeen(int index);
    public abstract int Weight(int index);
    public abstract void AddWeight(int index, int amount);
    public abstract void RegisterHit(int index);
    public abstract void RegisterFail(int index, int chosen);   // -1 si no se eligió ninguna
    public abstract void CountHit();   // acierto que no cambia pesos
    public abstract int Confusion(int index);   // -1 si no hay
    public abstract void ClearConfusion(int index);
}

// Los kana de una escritura, por su índice en charList.xml
public class KanaSubject : TestSubject
{
    public readonly KanaScript script;
    public KanaSubject(KanaScript script) => this.script = script;

    // Filas de consonantes para el acto 2: cada una con sus versiones con tenten y maru.
    // Índices según charList.xml: 0-34 básicos, 35-54 con tenten, 55-59 con maru, 60-65 wa/wo/n/ya/yo/yu, 66-70 vocales.
    public static readonly List<int>[] ConsonantRows =
    {
        Join(Range(0, 4), Range(35, 39)),                     // k + g
        Join(Range(5, 9), Range(40, 44)),                     // s + z
        Join(Range(10, 14), Range(45, 49)),                   // t + d
        Join(Range(15, 19), Range(50, 54), Range(55, 59)),    // h + b + p
        Range(20, 24),                                        // n
        Range(25, 29),                                        // m
        Range(30, 34),                                        // r
        Range(60, 65),                                        // y, w y n
    };
    static readonly int VowelGroup = ConsonantRows.Length;   // después de las filas de consonantes

    static List<int> Range(int from, int to) => Enumerable.Range(from, to - from + 1).ToList();   // los dos incluidos
    static List<int> Join(params List<int>[] lists) => lists.SelectMany(l => l).ToList();

    public override string Id => script.ToString();
    public override List<int> All => Range(0, 70);
    public override List<int> ForAct(int act) => LevelGenerator.KanaForAct(act);

    // Acto 2: una fila de consonante en cada pregunta (p. ej. ka, ke, ki, ko, ku), mezclada con ga, gi...
    public override List<int>[] RowsForAct(int act) => act == 2 ? ConsonantRows : null;
    public override List<int> PoolOf(int index, int act) =>
        act == 2 && GroupOf(index) != VowelGroup ? ConsonantRows[GroupOf(index)] : ForAct(act);

    // Su fila de consonante (con tenten y maru) o las vocales
    public override int GroupOf(int index)
    {
        int row = System.Array.FindIndex(ConsonantRows, r => r.Contains(index));
        return row >= 0 ? row : VowelGroup;
    }

    public override bool AvoidsRepeats(int act) => act >= 2;
    public override int OptionCount(int act) => act == 1 ? 3 : 5;
    public override bool IsHard(int act) => act >= 3;

    public override string Question(int index) => KanaDatabase.Get(index, script == KanaScript.Katakana ? KanaFace.Katakana : KanaFace.Hiragana);

    public override string Answer(int index)
    {
        if (KanaStrokes.Letters(script).TryGetValue(index, out string romaji)) return romaji;
        Debug.LogError("charList.xml: no hay ningún " + script + " con cod " + index);
        return "";
    }

    public override string FullName(int index) => Question(index);
    public override string Reading(int index) => Answer(index);
    public override string Hint(int index) => KanaHints.Get(script, index);
    public override string MistakeName(int index) => Question(index);

    // Sus versiones con tenten y maru, y las letras de su grupo en KanaSimilarity con las suyas
    public override HashSet<int> Similar(int index)
    {
        int baseIndex = KanaSimilarity.BaseIndex(index);
        var result = new HashSet<int>(KanaSimilarity.Variants(baseIndex));

        HashSet<string> similarLetters = KanaSimilarity.SimilarBaseLetters(script, Answer(baseIndex));
        foreach (KeyValuePair<int, string> entry in KanaStrokes.Letters(script))
            if (KanaSimilarity.BaseIndex(entry.Key) == entry.Key && similarLetters.Contains(entry.Value))
                result.UnionWith(KanaSimilarity.Variants(entry.Key));

        result.Remove(index);
        return result;
    }

    public override void MarkSeen(int index) => KanaStats.MarkSeen(Question(index));
    public override int Weight(int index) => KanaStats.Weight(script, index);
    public override void AddWeight(int index, int amount) => KanaStats.AddWeight(script, index, amount);
    public override void RegisterHit(int index) => KanaStats.RegisterHit(script, index);
    public override void RegisterFail(int index, int chosen) => KanaStats.RegisterFail(script, index, chosen);
    public override void CountHit() => KanaStats.CountHit();
    public override int Confusion(int index) => KanaStats.Confusion(script, index);
    public override void ClearConfusion(int index) => KanaStats.ClearConfusion(script, index);
}
