using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Todos los marcapáginas del juego: los assets BookmarkDefinition de Assets/Resources/Marcapaginas/.
// Para añadir o editar uno no hace falta tocar código: se crea o se cambia su asset.
public static class BookmarkCatalog
{
    const string ResourcesFolder = "Marcapaginas";

    static List<BookmarkDefinition> all;

    public static IReadOnlyList<BookmarkDefinition> All
    {
        get
        {
            if (all == null) Load();
            return all;
        }
    }

    static void Load()
    {
        all = Resources.LoadAll<BookmarkDefinition>(ResourcesFolder)
            .OrderBy(b => b.rarity).ThenBy(b => b.displayName)
            .ToList();

        foreach (var dup in all.GroupBy(b => b.id).Where(g => g.Count() > 1))
            Debug.LogWarning("Hay varios marcapáginas con el id '" + dup.Key + "': " + string.Join(", ", dup.Select(b => b.name)));
    }

    public static BookmarkDefinition Get(string id) => All.FirstOrDefault(b => b.id == id);

    public static string RarityName(BookmarkRarity r)
    {
        switch (r)
        {
            case BookmarkRarity.Common: return "Común";
            case BookmarkRarity.Uncommon: return "Poco común";
            case BookmarkRarity.Rare: return "Raro";
            default: return "Legendario";
        }
    }

    // Necesita desbloquearse y todavía no lo está
    public static bool IsLocked(BookmarkDefinition b) => b.needsUnlock && !PlayerProgress.IsBookmarkUnlocked(b.id);

    // Los que pueden salir en la tienda: terminados y, si lo necesitan, desbloqueados (o con debugIncludeLocked)
    public static bool CanAppearInShop(BookmarkDefinition b, EconomySettings settings) =>
        b.IsFinished && (!IsLocked(b) || settings.debugIncludeLocked);

    // Saca 'count' ofertas distintas: primero se sortea la rareza con sus pesos y después un marcapáginas de esa rareza.
    // No salen los que ya tiene el jugador. Si una rareza no tiene ninguno disponible, se sortea entre las que sí.
    public static List<BookmarkDefinition> RollOffers(int count, EconomySettings settings, ICollection<string> owned, SeededRandom random)
    {
        List<BookmarkDefinition> pool = All.Where(b => CanAppearInShop(b, settings) && !owned.Contains(b.id)).ToList();
        var offers = new List<BookmarkDefinition>();

        while (offers.Count < count && pool.Count > 0)
        {
            // Maneki-neko: a veces solo se sortea entre los que dan dinero
            List<BookmarkDefinition> all = pool;
            int manekis = owned.Count(id => id == "maneki_neko");
            if (random.Value < 1f - Mathf.Pow(1f - settings.manekiMoneyChance, manekis))
            {
                List<BookmarkDefinition> money = all.Where(b => b.givesMoney).ToList();
                if (money.Count > 0) pool = money;
            }

            var rarities = pool.Select(b => b.rarity).Distinct().ToList();
            float total = rarities.Sum(r => settings.RarityWeight(r));
            float roll = random.Value * total;
            BookmarkRarity chosen = rarities[rarities.Count - 1];
            foreach (BookmarkRarity r in rarities)
            {
                roll -= settings.RarityWeight(r);
                if (roll < 0f) { chosen = r; break; }
            }

            List<BookmarkDefinition> ofRarity = pool.Where(b => b.rarity == chosen).ToList();
            BookmarkDefinition pick = ofRarity[random.Range(0, ofRarity.Count)];
            offers.Add(pick);
            pool = all;
            pool.Remove(pick);
        }
        return offers;
    }

    // Cambia todas las ofertas por otras distintas y rellena los huecos ya comprados ("").
    // Si no hay bastantes distintas, completa con las que ya estaban
    public static void Reroll(List<string> offers, EconomySettings settings, ICollection<string> owned, SeededRandom random)
    {
        int count = offers.Count;
        List<string> rolled = RollOffers(count, settings, owned.Concat(offers).ToList(), random).Select(b => b.id).ToList();
        rolled.AddRange(RollOffers(count - rolled.Count, settings, owned.Concat(rolled).ToList(), random).Select(b => b.id));

        for (int i = 0; i < count; i++) offers[i] = i < rolled.Count ? rolled[i] : "";
    }
}
