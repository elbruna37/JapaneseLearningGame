using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Qué hace un marcapáginas. Para programar uno nuevo: una clase aquí y su línea en BookmarkEffects.
// Los pasivos no tienen nada que activar: sus reglas están en BookmarkPlay (Hit, Miss, BeginRound...).
public abstract class BookmarkEffect
{
    public virtual bool IsActive => true;
    public virtual bool NeedsQuestion => true;       // actúa sobre la pregunta actual
    public virtual bool WorksOutsideLevel => false;  // también en el selector y en la tienda
    public virtual bool CanBeRepeated => true;       // Yamabiko y Yamauba pueden repetirlo

    // Yenes al venderlo: una parte de su precio (EconomySettings.sellRatio)
    public virtual int SellValue(BookmarkDefinition b, EconomySettings settings) => settings.SellPrice(b.GetPrice(settings));
    public virtual void Sold() { }

    // 'level' es null fuera de un nivel
    public virtual bool CanUse(IBookmarkLevel level, out string why) { why = ""; return true; }

    // Hace la ventaja, y la desventaja 'curses' veces (1 lo normal, 2 con Yamabiko, 0 con Yamauba)
    public virtual void Activate(IBookmarkLevel level, int curses) { }

    // La desventaja sola, para No me la juego y Yamauba. False si por sí sola no significa nada
    public virtual bool HasCurse => false;
    public virtual void Curse() { }

    protected static BookmarkState State => BookmarkPlay.State;
    protected static void Say(string text) => BookmarkPlay.Say(text);
    protected void Curse(int times) { for (int i = 0; i < times; i++) Curse(); }
    protected static bool Check(bool ok, string reason, out string why) { why = ok ? "" : reason; return ok; }
}

public static class BookmarkEffects
{
    public const float RushSeconds = 15f;
    public const float RaijinSeconds = 15f;

    static readonly Dictionary<string, BookmarkEffect> all = new Dictionary<string, BookmarkEffect>
    {
        // Comunes
        { "bento", new Bento() },
        { "chochin", new Chochin() },
        { "chuleta", new Chuleta() },
        { "falsa_eleccion", new FalsaEleccion() },
        { "goma_de_borrar", new GomaDeBorrar() },
        { "no_lo_tengo_claro", new Passive(() => BookmarkPlay.State.doubleDamageAct++) },
        { "traductor", new Traductor() },
        // Poco comunes
        { "doble_personalidad", new DoblePersonalidad() },
        { "favor_del_profe", new Passive(() => BookmarkPlay.State.halfYen = true) },
        { "hachimaki", new Passive(() => BookmarkPlay.State.extraDamageAct++) },
        { "hamaya", new Passive(() => BookmarkPlay.State.missDouble++) },
        { "instinto_rapido", new InstintoRapido() },
        { "kappa", new Passive(() => BookmarkPlay.State.missHalve++) },
        { "koban", new Koban() },
        { "no_me_la_juego", new NoMeLaJuego() },
        { "maneki_neko", new Passive(null) },
        { "repetidor", new Passive(() => BookmarkPlay.State.missHalve++) },
        // Raros
        { "gyakuten", new Passive(() => BookmarkPlay.State.missHalve++) },
        { "kintsugi", new Kintsugi() },
        { "reflejo_de_samurai", new ReflejoDeSamurai() },
        { "ryu_no_iki", new RyuNoIki() },
        { "sobrado", new Sobrado() },
        { "tanuki", new Tanuki() },
        { "yamauba", new Yamauba() },
        // Legendarios
        { "bakeneko", new Bakeneko() },
        { "daruma", new Passive(() => Economy.LoseAll(GameManager.Instance.run)) },
        { "raijin", new Passive(() => BookmarkPlay.State.blocked = true) },
        { "senbazuru", new Passive(null) },
        { "torii_no_kago", new Passive(() => BookmarkPlay.State.blocked = true) },
        { "yamabiko", new Yamabiko() },
    };

    public static BookmarkEffect Get(string id) => id != null && all.TryGetValue(id, out BookmarkEffect e) ? e : null;
    public static IEnumerable<string> Ids => all.Keys;

    public static string NameOf(string id)
    {
        BookmarkDefinition b = BookmarkCatalog.Get(id);
        return b != null ? b.displayName : id;
    }

    public static T Random<T>(IList<T> list) => list[RunRandom.Bookmarks.Range(0, list.Count)];
}

// Actúa solo mientras se lleva. 'curse' es su desventaja suelta
class Passive : BookmarkEffect
{
    readonly System.Action curse;
    public Passive(System.Action curse) { this.curse = curse; }
    public override bool IsActive => false;
    public override bool HasCurse => curse != null;
    public override void Curse() => curse?.Invoke();
}

class Bento : BookmarkEffect
{
    public override bool NeedsQuestion => false;
    public override bool WorksOutsideLevel => true;
    public override bool HasCurse => true;
    public override bool CanUse(IBookmarkLevel level, out string why) =>
        Check(GameManager.Instance.life < GameManager.MaxLife, "Ya tienes toda la vida", out why);

    public override void Activate(IBookmarkLevel level, int curses)
    {
        Say("Bentō: +" + BookmarkPlay.Heal(2) + " de vida");
        Curse(curses);
    }
    public override void Curse() => State.shortTimerRounds++;
}

class Chochin : BookmarkEffect
{
    public override bool CanUse(IBookmarkLevel level, out string why) => Check(level.WrongCount > 0, "No quedan opciones incorrectas", out why);
    public override void Activate(IBookmarkLevel level, int curses)
    {
        level.Light(true);
        for (int i = 0; i < curses; i++) level.Light(false);
    }
}

// Tres chuletas boca abajo y solo se puede mirar una: el 60 % de las veces tiene la solución
class Chuleta : BookmarkEffect
{
    const float RightChance = 0.6f;

    public override void Activate(IBookmarkLevel level, int curses)
    {
        int sheets = 1 + 2 * curses;
        bool right = RunRandom.Bookmarks.Value < Mathf.Pow(RightChance, curses);
        var used = new List<int> { level.Kana };
        var kana = new List<int>();
        if (right) kana.Add(level.Kana);
        while (kana.Count < 3)
        {
            int other = level.OtherKana(used.ToArray());
            if (other < 0) break;
            used.Add(other);
            kana.Add(other);
        }
        string text = string.Join("\n", kana.OrderBy(_ => RunRandom.Bookmarks.Value).Select(k => level.QuestionText(k) + " = " + level.AnswerText(k)));

        BookmarkUI.Instance.ShowPopup("Mira una chuleta: " + level.QuestionText(level.Kana), Enumerable.Repeat("?", sheets).ToArray(),
            _ => BookmarkUI.Instance.ShowPopup("Chuleta: " + level.QuestionText(level.Kana), new[] { text }, null));
    }
}

class FalsaEleccion : BookmarkEffect
{
    public override bool HasCurse => true;
    public override bool CanUse(IBookmarkLevel level, out string why) => Check(level.AlternativeQuestion() >= 0, "Quedan pocas preguntas", out why);
    public override void Activate(IBookmarkLevel level, int curses)
    {
        int a = level.Kana, b = level.AlternativeQuestion();
        if (curses > 1) Curse();   // Yamabiko: además, la ronda siguiente va sin marcapáginas
        BookmarkUI.Instance.ShowPopup("Elige pregunta", new[] { level.QuestionText(a), level.QuestionText(b) },
            i => level.ChooseQuestion(i == 0 ? a : b, i == 0 ? b : a, curses > 0));
    }
    public override void Curse() => State.nextBlocked = true;
}

class GomaDeBorrar : BookmarkEffect
{
    public override bool NeedsQuestion => false;     // en parejas quita parejas enteras: no hace falta elegir carta
    public override bool HasCurse => true;
    public override bool CanUse(IBookmarkLevel level, out string why) => Check(level.WrongCount > 0, "No quedan opciones incorrectas", out why);
    public override void Activate(IBookmarkLevel level, int curses)
    {
        List<int> kana = level.RemoveWrong(1);
        if (curses > 0) kana.ForEach(k => level.AddWeight(k, curses));
    }
    public override void Curse()
    {
        IBookmarkLevel level = BookmarkPlay.Level;
        if (level != null && level.Kana >= 0) level.AddWeight(level.Kana, 1);
    }
}

class Traductor : BookmarkEffect
{
    public override void Activate(IBookmarkLevel level, int curses)
    {
        bool wrong = RunRandom.Bookmarks.Value > Mathf.Pow(0.8f, curses);
        int kana = wrong ? level.WrongKana() : level.Kana;
        if (kana < 0) kana = level.Kana;
        BookmarkUI.Instance.ShowPopup("Traductor", new[] { level.QuestionText(level.Kana) + "\n=\n" + level.AnswerText(kana) }, null);
    }
}

class DoblePersonalidad : BookmarkEffect
{
    public override bool HasCurse => true;
    public override bool CanUse(IBookmarkLevel level, out string why) => Check(level.WrongCount >= 2, "Quedan pocas opciones", out why);
    public override void Activate(IBookmarkLevel level, int curses)
    {
        level.AllowTwoAnswers();
        State.round.tripleIfBothWrong += curses;
        Say("Elige dos respuestas");
    }
    public override void Curse() => State.missTriple++;
}

class InstintoRapido : BookmarkEffect
{
    public override bool NeedsQuestion => false;
    public override bool HasCurse => true;
    public override bool CanUse(IBookmarkLevel level, out string why) => Check(State.rushRounds == 0, "Ya está en marcha", out why);
    public override void Activate(IBookmarkLevel level, int curses)
    {
        State.rushRounds = 3;
        State.rushStarted = false;   // empieza en la ronda siguiente
        Curse(curses);
        Say("Instinto Rápido: no falles en las 3 rondas siguientes");
    }
    public override void Curse() => State.longTimerRounds += 3;
}

// No se usa, solo se vende, y con su propio precio
class Koban : BookmarkEffect
{
    public override bool IsActive => false;
    public override int SellValue(BookmarkDefinition b, EconomySettings settings) => 3 + State.kobanActs;
    public override void Sold() { if (!BookmarkPlay.Owns("koban")) State.kobanActs = 0; }   // con dos, los dos valen lo mismo
}

class NoMeLaJuego : BookmarkEffect
{
    static List<string> Others => GameManager.Instance.run.bookmarks.Where(id => id != "no_me_la_juego").ToList();
    public override bool CanUse(IBookmarkLevel level, out string why) => Check(Others.Count > 0, "Necesitas otro marcapáginas", out why);
    public override void Activate(IBookmarkLevel level, int curses)
    {
        for (int i = 0; i < curses && Others.Count > 0; i++)
        {
            string id = BookmarkEffects.Random(Others);
            BookmarkEffect other = BookmarkEffects.Get(id);
            if (other != null && other.HasCurse)
            {
                Say("Te toca la desventaja de " + BookmarkEffects.NameOf(id));
                other.Curse();
            }
            else Say("La desventaja de " + BookmarkEffects.NameOf(id) + " no te afecta");
        }
        level.SkipQuestion();
    }
}

class Kintsugi : BookmarkEffect
{
    public override bool NeedsQuestion => false;
    public override bool HasCurse => true;
    public override void Activate(IBookmarkLevel level, int curses)
    {
        State.lifePerHits++;
        Curse(curses);
        Say("Kintsugi: al acabar el nivel, 1 de vida por cada 3 aciertos");
    }
    public override void Curse() => State.noYen = true;
}

class ReflejoDeSamurai : BookmarkEffect
{
    public override bool NeedsQuestion => false;
    public override bool HasCurse => true;
    public override bool CanUse(IBookmarkLevel level, out string why) => Check(!State.samurai, "Ya está en marcha", out why);
    public override void Activate(IBookmarkLevel level, int curses)
    {
        State.samurai = true;
        Curse(curses);
        Say("Reflejo de Samurái: no falles hasta el final del nivel");
    }
    public override void Curse() => State.samuraiCurse = true;
}

class RyuNoIki : BookmarkEffect
{
    public override bool HasCurse => true;
    public override void Activate(IBookmarkLevel level, int curses)
    {
        level.MakeEasier();
        if (curses > 0) State.round.blockIfMissed = true;
    }
    public override void Curse() => State.nextBlockIfMissed = true;
}

class Sobrado : BookmarkEffect
{
    public override bool NeedsQuestion => false;
    public override bool WorksOutsideLevel => true;
    public override bool HasCurse => true;
    public override bool CanUse(IBookmarkLevel level, out string why) => Check(BookmarkPlay.LegendaryPool().Count > 0, "Ya tienes todos los legendarios", out why);
    public override void Activate(IBookmarkLevel level, int curses)
    {
        BookmarkDefinition gift = BookmarkPlay.RandomLegendary();
        if (curses > 0) Curse();
        if (gift == null) return;
        if (GameManager.Instance.run.bookmarks.Count >= GameManager.Instance.economy.maxBookmarks) { Say("No te queda hueco"); return; }
        BookmarkPlay.Give(gift);
        Say("Sobrado: consigues " + gift.displayName);
    }
    public override void Curse()
    {
        foreach (string id in GameManager.Instance.run.bookmarks.ToArray()) BookmarkPlay.Consume(id);
        State.noNewBookmarks = true;
    }
}

// Otro igual que uno de los comunes o poco comunes que se llevan. Las copias no se pueden copiar. La copia tiene su propia desventaja y además la de
// Tanuki: mientras se lleva, y hasta acabar el nivel en el que se gasta, solo salen los kana con más peso
class Tanuki : BookmarkEffect
{
    static List<string> Options => GameManager.Instance.run.bookmarks
        .Where((id, i) => BookmarkCatalog.Get(id)?.rarity < BookmarkRarity.Rare && !BookmarkPlay.IsCopyAt(i)).ToList();

    public override bool NeedsQuestion => false;
    public override bool WorksOutsideLevel => true;
    public override bool HasCurse => true;
    public override bool CanUse(IBookmarkLevel level, out string why) =>
        Check(Options.Count > 0, "Necesitas uno común o poco común que no sea copia", out why) && Check(!State.noNewBookmarks, "No puedes conseguir más", out why);
    public override void Activate(IBookmarkLevel level, int curses)
    {
        string id = BookmarkEffects.Random(Options);
        State.tanukiCopies.Add(id);   // antes de darla: así la tarjeta ya sale con las dos desventajas
        if (curses == 0) State.cleanCopies.Add(id);
        BookmarkPlay.Give(BookmarkCatalog.Get(id), copy: true);
        Say("Tanuki copia " + BookmarkEffects.NameOf(id));
    }
    public override void Curse() => State.onlyHeavy = true;
}

class Bakeneko : BookmarkEffect
{
    const int LifeLost = 3;

    public override bool NeedsQuestion => false;
    public override bool WorksOutsideLevel => true;
    public override bool HasCurse => true;
    public override bool CanUse(IBookmarkLevel level, out string why) =>
        Check(State.lastLegendary != "", "Todavía no has usado un legendario", out why)
        && Check(!BookmarkPlay.Owns(State.lastLegendary), "Ya llevas " + BookmarkEffects.NameOf(State.lastLegendary), out why)
        && Check(!State.noNewBookmarks, "No puedes conseguir más", out why);
    public override void Activate(IBookmarkLevel level, int curses)
    {
        BookmarkPlay.Give(BookmarkCatalog.Get(State.lastLegendary));
        Say("Bakeneko copia " + BookmarkEffects.NameOf(State.lastLegendary));
        Curse(curses);
    }
    public override void Curse() => BookmarkPlay.LoseMaxLife(LifeLost);
}

// Ventaja de otro marcapáginas al azar, sin su desventaja; la desventaja sale aparte
class Yamauba : BookmarkEffect
{
    static readonly string[] Excluded = { "yamauba", "yamabiko", "no_me_la_juego", "sobrado" };

    static List<string> Advantages(IBookmarkLevel level) => BookmarkEffects.Ids.Where(id =>
    {
        BookmarkEffect e = BookmarkEffects.Get(id);
        return e.IsActive && e.CanBeRepeated && !Excluded.Contains(id) && e.CanUse(level, out _);
    }).ToList();

    public override bool CanUse(IBookmarkLevel level, out string why) => Check(Advantages(level).Count > 0, "Ahora no hay ventajas", out why);

    public override void Activate(IBookmarkLevel level, int curses)
    {
        string advantage = BookmarkEffects.Random(Advantages(level));
        Say("Yamauba: ventaja de " + BookmarkEffects.NameOf(advantage));
        BookmarkEffects.Get(advantage).Activate(level, 0);

        for (int i = 0; i < curses; i++)
        {
            bool legendary = RunRandom.Bookmarks.Value < 0.6f;
            List<string> pool = BookmarkEffects.Ids.Where(id =>
            {
                BookmarkDefinition b = BookmarkCatalog.Get(id);
                return b != null && BookmarkEffects.Get(id).HasCurse && (b.rarity == BookmarkRarity.Legendary) == legendary;
            }).ToList();
            string curse = BookmarkEffects.Random(pool);
            Say("Yamauba: desventaja de " + BookmarkEffects.NameOf(curse));
            BookmarkEffects.Get(curse).Curse();
        }
    }
}

class Yamabiko : BookmarkEffect
{
    static BookmarkEffect Last => BookmarkEffects.Get(State.lastUsed);
    public override bool CanBeRepeated => false;
    public override bool NeedsQuestion => Last != null && Last.NeedsQuestion;
    public override bool CanUse(IBookmarkLevel level, out string why)
    {
        why = "Todavía no has usado ninguno";
        return Last != null && Last.CanUse(level, out why);
    }
    public override void Activate(IBookmarkLevel level, int curses)
    {
        Say("Yamabiko repite " + BookmarkEffects.NameOf(State.lastUsed));
        Last.Activate(level, 2);
    }
}
