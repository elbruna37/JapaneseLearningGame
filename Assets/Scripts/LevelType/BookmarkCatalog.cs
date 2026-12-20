using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum BookmarkRarity { Common, Uncommon, Rare, Legendary }

// Un marcapáginas (comodín). Los efectos todavía no están programados: de momento solo se compran.
// Los textos son los del artifact "Marcapáginas de la tienda".
public class BookmarkData
{
    public string id;
    public string name;
    public BookmarkRarity rarity;
    public string advantage;
    public string disadvantage;      // null: por definir
    public bool finished = true;     // false: le falta ventaja o desventaja, no sale en la tienda
    public bool needsUnlock = false; // true: solo sale en la tienda después de desbloquearlo (PlayerProgress)
}

public static class BookmarkCatalog
{
    static BookmarkData B(string id, string name, BookmarkRarity r, string adv, string dis, bool unlock = false, bool finished = true)
        => new BookmarkData { id = id, name = name, rarity = r, advantage = adv, disadvantage = dis, needsUnlock = unlock, finished = finished && adv != null && dis != null };

    const BookmarkRarity C = BookmarkRarity.Common, U = BookmarkRarity.Uncommon, R = BookmarkRarity.Rare, L = BookmarkRarity.Legendary;

    public static readonly List<BookmarkData> All = new List<BookmarkData>
    {
        B("traductor", "Traductor", C, "Busca en el móvil la solución de la ronda.", "Un 20 % de las veces da la solución errónea."),
        B("chuleta", "Chuleta", C, "Mira una chuleta para encontrar la solución.", "Debes encontrar la chuleta correcta."),
        B("no_lo_tengo_claro", "No lo tengo claro", C, "Quita la mitad de las opciones.", "Desde que lo usas, cada fallo del nivel resta el doble de vida."),
        B("favor_del_profe", "Favor del Profe", U, "Fallar resta menos vida.", "Aparecen el doble de opciones."),
        B("sobrado", "Sobrado", R, "Da un marcapáginas legendario aleatorio.", "Elimina tus marcapáginas y no puedes conseguir más en este nivel.", unlock: true),
        B("repetidor", "Repetidor", U, "Repite una ronda fallada sin perder vida.", "Si la vuelves a fallar, pierdes la mitad de la vida."),
        B("instinto_rapido", "Instinto Rápido", U, "Doble de yenes si no fallas en las 3 rondas siguientes.", "Añade un temporizador de 20 segundos."),
        B("falsa_eleccion", "Falsa Elección", C, "Elige entre dos preguntas distintas.", "La descartada saldrá más adelante, sin poder usar marcapáginas."),
        B("no_me_la_juego", "No me la juego", U, "Te saltas la ronda actual.", "Usa la desventaja de uno de tus marcapáginas al azar."),
        B("doble_personalidad", "Doble Personalidad", U, "Elige dos respuestas, sin saber cuál era la correcta.", "Si las dos son incorrectas, pierdes el triple de vida."),
        B("reflejo_de_samurai", "Reflejo de Samurái", R, "Si no fallas hasta el final del nivel, la vida sube al máximo.", "Si fallas una sola, pierdes toda la vida.", unlock: true),
        B("yamauba", "Yamauba", R, "Otorga una ventaja aleatoria.", "Un 60 % de las veces la desventaja es de un legendario."),
        B("chochin", "Chōchin", C, "Ilumina una de las opciones correctas.", "La luz también se refleja en una incorrecta."),
        B("ryu_no_iki", "Ryū no Iki", R, "Cambia la pregunta por una más fácil.", "Si fallas la nueva, no puedes usar marcapáginas en el nivel."),
        B("yamabiko", "Yamabiko", L, "Repite el último marcapáginas usado.", "La desventaja se aplica 2 veces.", unlock: true),
        B("henge", "Henge", L, "Transforma el kana en romaji y el kanji en hiragana.", null, unlock: true),
        B("torii_no_kago", "Torii no Kago", L, "Te salva de un fallo, sin perder vida.", "No se pueden usar más marcapáginas.", unlock: true),
        B("goma_de_borrar", "Goma de borrar", C, "Borra una opción incorrecta.", "La pregunta siguiente tiene una opción más."),
        B("bento", "Bentō", C, "Recupera 2 de vida.", "La ronda siguiente lleva temporizador."),
        B("hamaya", "Hamaya", U, "El primer fallo de cada acto no quita vida.", "El segundo fallo del acto quita el doble."),
        B("hachimaki", "Hachimaki", U, "Cada 5 aciertos seguidos recuperas 1 de vida.", "Cada fallo quita 1 de vida más."),
        B("kintsugi", "Kintsugi", R, "Al acabar el acto, 1 de vida por cada 3 aciertos.", "Ese acto no da yenes."),
        B("daruma", "Daruma", L, "Si llegas a 0 de vida, vuelves con 3, una vez.", "Pierdes todos tus yenes.", unlock: true),
        B("senbazuru", "Senbazuru", L, "Cada 10 aciertos, una grulla; con 3, un legendario.", "Ocupa un hueco sin hacer nada hasta entonces.", unlock: true),
        B("koban", "Kōban", U, "Se vende por 3 yenes, y 1 más por cada acto superado con él.", "Ocupa un hueco sin hacer nada."),
        B("kappa", "Kappa", U, "Todo lo que da yenes da el doble.", "Si fallas, la vida baja a la mitad."),
        B("gyakuten", "Gyakuten", R, "Invierte los pesos de los kana.", "Las preguntas del acto tienen una opción más."),
        // Sin terminar: no salen en la tienda hasta tener ventaja y desventaja
        B("sin_nombre", "Sin nombre", C, "Suma vida, hasta un máximo de 15.", null),
        B("lector_de_kanji", "Lector de Kanji", U, "Muestra el furigana de un kanji.", null, unlock: true),
        B("memoria_fotografica", "Memoria Fotográfica", U, "Muestra 5 segundos.", null),
        B("diario", "Diario", C, "Revisa las respuestas anteriores del nivel.", null),
        B("maneki_neko", "Maneki-neko", U, null, null),
        B("tanuki", "Tanuki", R, "Copia uno de tus marcapáginas.", null),
        B("raijin", "Raijin", L, "Todo el acto con temporizador; cada acierto recupera 1 de vida.", null, unlock: true),
        B("bakeneko", "Bakeneko", L, "Copia un legendario que hayas usado en la partida.", null, unlock: true),
    };

    public static BookmarkData Get(string id) => All.FirstOrDefault(b => b.id == id);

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

    // Los que pueden salir en la tienda: terminados y, si lo necesitan, desbloqueados
    public static bool CanAppearInShop(BookmarkData b) => b.finished && (!b.needsUnlock || PlayerProgress.IsBookmarkUnlocked(b.id));

    // Saca 'count' ofertas distintas: primero se sortea la rareza con sus pesos y después un marcapáginas de esa rareza.
    // No salen los que ya tiene el jugador. Si una rareza no tiene ninguno disponible, se sortea entre las que sí.
    public static List<BookmarkData> RollOffers(int count, EconomySettings settings, ICollection<string> owned)
    {
        List<BookmarkData> pool = All.Where(b => CanAppearInShop(b) && !owned.Contains(b.id)).ToList();
        var offers = new List<BookmarkData>();

        while (offers.Count < count && pool.Count > 0)
        {
            var rarities = pool.Select(b => b.rarity).Distinct().ToList();
            float total = rarities.Sum(r => settings.RarityWeight(r));
            float roll = Random.value * total;
            BookmarkRarity chosen = rarities[rarities.Count - 1];
            foreach (BookmarkRarity r in rarities)
            {
                roll -= settings.RarityWeight(r);
                if (roll < 0f) { chosen = r; break; }
            }

            List<BookmarkData> ofRarity = pool.Where(b => b.rarity == chosen).ToList();
            BookmarkData pick = ofRarity[Random.Range(0, ofRarity.Count)];
            offers.Add(pick);
            pool.Remove(pick);
        }
        return offers;
    }
}
