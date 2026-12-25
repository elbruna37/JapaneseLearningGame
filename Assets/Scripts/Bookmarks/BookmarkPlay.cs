using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Reglas de los marcapáginas durante la partida. Los niveles avisan aquí de cada ronda, acierto y fallo, y GameManager
// del final del acto; lo que hace cada marcapáginas está en BookmarkEffects.
//
// - Activos: se usan con el botón "Usar" al sacarlos del libro, una sola vez, y se gastan.
// - Todos se pueden vender con el botón "Vender", en cualquier momento, también con los marcapáginas bloqueados.
// - Pasivos: actúan solos mientras se llevan. Daruma, Torii no Kago y Senbazuru se gastan al hacer su efecto;
//   Kappa y Hamaya, con su desventaja, y Raijin al acabar el acto.
public static class BookmarkPlay
{
    // Nivel que se está jugando (null en el selector y en la tienda)
    public static IBookmarkLevel Level { get; private set; }

    static RunState Run => GameManager.Instance.run;
    public static BookmarkState State => Run.bookmarkState;
    public static BookmarkState.RoundRules Round => State.round;

    // Hay una elección en pantalla: el nivel espera
    public static bool Busy => BookmarkUI.Instance != null && BookmarkUI.Instance.IsPopupOpen;

    public static bool Owns(string id) => Run.bookmarks.Contains(id);

    public static void EnterLevel(IBookmarkLevel level) => Level = level;
    public static void LeaveLevel(IBookmarkLevel level) { if (Level == level) Level = null; }

    public static void Say(string text)
    {
        Debug.Log("Marcapáginas: " + text);
        if (BookmarkUI.Instance != null) BookmarkUI.Instance.ShowMessage(text);
    }

    // ---------- Usar ----------

    public static bool CanUse(string id, out string why)
    {
        BookmarkEffect effect = BookmarkEffects.Get(id);
        why = "";
        if (effect == null || !effect.IsActive) { why = "Actúa solo"; return false; }
        if (!Owns(id)) return false;
        if (Busy || GameManager.Instance.isGameOver) { why = "Ahora no"; return false; }
        if (!effect.WorksOutsideLevel && Level == null) { why = "Solo en un nivel"; return false; }
        if (Level != null && !Level.Ready) { why = "Espera a la pregunta"; return false; }
        if (Level != null && (State.blocked || Round.blocked || Level.QuestionBlocked)) { why = "Marcapáginas bloqueados"; return false; }
        return effect.CanUse(Level, out why);
    }

    public static bool Use(string id)
    {
        if (!CanUse(id, out string why))
        {
            if (why != "") Say(why);
            return false;
        }

        BookmarkEffect effect = BookmarkEffects.Get(id);
        if (effect.NeedsQuestion) Level.PrepareQuestion();
        Consume(id);
        effect.Activate(Level, 1);
        if (effect.CanBeRepeated) State.lastUsed = id;
        return true;
    }

    // ---------- Vender ----------

    // Yenes que se reciben. Kappa no los dobla
    public static int SellValue(string id)
    {
        BookmarkDefinition b = BookmarkCatalog.Get(id);
        if (b == null) return 0;
        EconomySettings settings = GameManager.Instance.economy;
        BookmarkEffect effect = BookmarkEffects.Get(id);
        return effect != null ? effect.SellValue(b, settings) : settings.SellPrice(b.GetPrice(settings));
    }

    public static bool CanSell(string id) => Owns(id) && !Busy && !GameManager.Instance.isGameOver;

    public static bool Sell(string id)
    {
        BookmarkDefinition b = BookmarkCatalog.Get(id);
        if (b == null || !CanSell(id)) return false;

        int value = SellValue(id);
        Consume(id);   // antes de cobrar: así la tienda ya ve el hueco libre
        BookmarkEffects.Get(id)?.Sold();
        Economy.Earn(Run, value, "venta de " + b.displayName, sale: true);
        return true;
    }

    public static void Consume(string id)
    {
        if (BookmarkInventory.Instance == null || !BookmarkInventory.Instance.Remove(id))
            Run.bookmarks.Remove(id);
    }

    public static void Give(BookmarkDefinition b)
    {
        if (b == null || Owns(b.id)) return;
        Run.bookmarks.Add(b.id);
        if (BookmarkInventory.Instance != null) BookmarkInventory.Instance.AddFromScreen(b);
    }

    // Legendario terminado al azar que no se lleve ya. Senbazuru no cuenta: daría otro legendario con solo esperar
    public static BookmarkDefinition RandomLegendary()
    {
        List<BookmarkDefinition> pool = BookmarkCatalog.All
            .Where(b => b.rarity == BookmarkRarity.Legendary && b.IsFinished && b.id != "senbazuru" && !Owns(b.id)).ToList();
        return pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : null;
    }

    // ---------- Rondas ----------

    // Empieza una ronda: junta las reglas del acto con las que esperaban a la ronda siguiente
    public static void BeginRound()
    {
        BookmarkState s = State;
        var r = new BookmarkState.RoundRules
        {
            extraOptions = s.extraOptionsAct + s.nextExtraOptions,
            optionMultiplier = (Owns("favor_del_profe") ? 2 : 1) << s.nextDoubleOptions,
            shortTimer = s.shortTimerRounds > 0,
            longTimer = s.longTimerRounds > 0 ? BookmarkEffects.RushSeconds : 0f,
            blocked = s.nextBlocked,
            blockIfMissed = s.nextBlockIfMissed
        };
        if (Owns("raijin"))
        {
            r.longTimer = r.longTimer > 0f ? Mathf.Min(r.longTimer, BookmarkEffects.RaijinSeconds) : BookmarkEffects.RaijinSeconds;
            r.blocked = true;
        }
        s.nextExtraOptions = s.nextDoubleOptions = 0;
        s.nextBlocked = s.nextBlockIfMissed = false;
        s.shortTimerRounds = Mathf.Max(0, s.shortTimerRounds - 1);
        s.longTimerRounds = Mathf.Max(0, s.longTimerRounds - 1);
        if (s.rushRounds > 0) s.rushStarted = true;
        s.round = r;
    }

    // Las opciones ya están a la vista: en el test, en cada pregunta; en parejas, al repartir el tablero
    public static void OptionsShown(IBookmarkLevel level)
    {
        if (Owns("no_lo_tengo_claro") && level.WrongCount > 0) level.RemoveWrong(Mathf.Max(1, level.OptionCount / 2));
    }

    // Segundos de temporizador de esta ronda (0 = sin temporizador). 'normal' es el del nivel
    public static float TimerSeconds(float normal, bool levelWantsTimer)
    {
        float seconds = levelWantsTimer || Round.shortTimer ? normal : 0f;
        if (Round.longTimer > 0f) seconds = seconds > 0f ? Mathf.Min(seconds, Round.longTimer) : Round.longTimer;
        return seconds;
    }

    public static void Hit()
    {
        BookmarkState s = State;
        s.hits++;
        s.streak++;

        if (Owns("hachimaki") && s.streak % 5 == 0 && Heal(1) > 0)
            Say("Hachimaki: 5 seguidas, +1 de vida");

        if (Owns("raijin")) Heal(1);

        if (s.rushRounds > 0 && s.rushStarted && --s.rushRounds == 0)
        {
            s.rushStarted = false;
            s.doubleYen++;
            Say("Instinto Rápido: doble de yenes al acabar el nivel");
        }

        if (Owns("senbazuru") && ++s.craneHits % 10 == 0)
        {
            int cranes = s.craneHits / 10;
            BookmarkDefinition gift = cranes >= 3 ? RandomLegendary() : null;
            if (gift != null)
            {
                s.craneHits = 0;
                Consume("senbazuru");
                Give(gift);
                Say("Senbazuru: 3 grullas. Consigues " + gift.displayName);
            }
            else if (cranes <= 3) Say("Senbazuru: grulla " + cranes + " de 3");
        }
    }

    // Un fallo. 'damage' es la vida que quita el nivel. Devuelve false si un marcapáginas lo ha perdonado del todo
    public static bool Miss(int damage, bool bothWrong = false)
    {
        GameManager gm = GameManager.Instance;
        BookmarkState s = State;
        BookmarkState.RoundRules r = s.round;
        int before = gm.life;

        // 1) Lo que se perdería
        int multiplier = (1 << s.doubleDamageAct) << s.missDouble;
        for (int i = 0; i < s.missTriple + (bothWrong ? r.tripleIfBothWrong : 0); i++) multiplier *= 3;
        bool hamaya = Owns("hamaya");
        bool forgiven = hamaya && Run.mistakesThisAct == 0;
        bool hamayaBreaks = hamaya && Run.mistakesThisAct == 1;
        if (hamayaBreaks) multiplier *= 2;
        if (Owns("no_lo_tengo_claro")) multiplier *= 2;

        int loss = (damage + s.extraDamageAct + (Owns("hachimaki") ? 1 : 0)) * multiplier;
        float half = s.halfLife;
        if (Owns("favor_del_profe") && !forgiven)
        {
            half += loss * 0.5f;
            loss = Mathf.FloorToInt(half);
            half -= loss;
        }
        int halves = r.halveIfMissed + s.missHalve + (Owns("kappa") ? 1 : 0);
        loss = Mathf.Max(loss, before - (before >> halves));
        if (s.samuraiCurse) loss = before;
        if (forgiven) loss = 0;

        // 2) Torii: solo se gasta si se iba a perder vida
        if (loss > 0 && Owns("torii_no_kago"))
        {
            Consume("torii_no_kago");
            s.blocked = true;
            Say("Torii no Kago te salva del fallo. Sin marcapáginas hasta acabar el nivel");
            return false;
        }

        // 3) El fallo cuenta
        gm.RegisterMistake();
        s.streak = 0;
        s.missDouble = s.missTriple = s.missHalve = 0;
        s.halfLife = half;
        s.samurai = s.samuraiCurse = false;
        if (s.rushRounds > 0 && s.rushStarted)
        {
            s.rushRounds = 0;
            s.rushStarted = false;
            Say("Instinto Rápido: has fallado, sin doble de yenes");
        }
        if (r.blockIfMissed)
        {
            s.blocked = true;
            Say("Ryū no Iki: sin marcapáginas hasta acabar el nivel");
        }
        if (forgiven) Say("Hamaya: el primer fallo no quita vida");

        if (hamayaBreaks)
        {
            Consume("hamaya");
            Say("Hamaya: segundo fallo, el doble de vida. Se rompe");
        }
        if (!forgiven && Owns("kappa"))
        {
            Consume("kappa");
            Say("Kappa: la vida baja a la mitad y Kappa se va");
        }

        SetLifeAfterLoss(before - loss);
        return true;
    }

    static void SetLifeAfterLoss(int life)
    {
        GameManager gm = GameManager.Instance;
        gm.life = Mathf.Max(0, life);
        if (gm.life <= 0 && Owns("daruma"))
        {
            Consume("daruma");
            gm.life = 3;
            Economy.LoseAll(Run);
            Say("Daruma: vuelves con 3 de vida, sin yenes");
        }
        HUDManager.Instance.UpdateLifeDisplay();
    }

    // Recupera vida sin pasar del máximo. Devuelve cuánta
    public static int Heal(int amount)
    {
        GameManager gm = GameManager.Instance;
        int healed = Mathf.Clamp(amount, 0, Mathf.Max(0, GameManager.MaxLife - gm.life));
        gm.life += healed;
        if (HUDManager.Instance != null) HUDManager.Instance.UpdateLifeDisplay();
        return healed;
    }

    // ---------- Final del acto ----------

    // Lo llama el nivel al resolver lo último del acto, antes de darlo por superado. True si se suspende: la vida es 0
    // y GameManager se encarga del game over
    public static bool FailsAct()
    {
        if (!Owns("raijin") || Run.mistakesThisAct <= State.hits) return false;
        Consume("raijin");
        Say("Raijin: más fallos que aciertos, suspenso");
        SetLifeAfterLoss(0);
        return GameManager.Instance.life <= 0;
    }

    // Precio en la tienda. Maneki-neko lo dobla (no cambia lo que dan al vender)
    public static int ShopPrice(BookmarkDefinition b) => b.GetPrice(GameManager.Instance.economy) * (Owns("maneki_neko") ? 2 : 1);

    // Antes de pagar los yenes del acto
    public static void ActCompleted()
    {
        BookmarkState s = State;
        if (s.lifePerHits > 0)
            Say("Kintsugi: " + s.hits + " aciertos, +" + Heal(s.hits / 3 * s.lifePerHits) + " de vida");
        if (s.samurai)
        {
            Heal(GameManager.MaxLife);
            Say("Reflejo de Samurái: sin fallos, vida al máximo");
        }
        if (Owns("koban")) s.kobanActs++;
        if (Owns("raijin")) Consume("raijin");
    }

    // Yenes que se pagan de verdad al acabar el acto
    public static int ActReward(int amount)
    {
        BookmarkState s = State;
        if (s.noYen) return 0;
        amount <<= s.doubleYen;
        s.doubleYen = 0;
        return amount;
    }

    public static void ClearAct() => State.ClearAct();
}
