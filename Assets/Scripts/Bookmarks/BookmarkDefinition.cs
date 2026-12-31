using UnityEngine;

public enum BookmarkRarity { Common, Uncommon, Rare, Legendary }

// Un marcapáginas (comodín). Cada uno es un asset en Assets/Resources/Marcapaginas/ y BookmarkCatalog los carga todos.
// Para crear uno nuevo: clic derecho en esa carpeta > Create > Marcapáginas.
// Aquí solo hay datos, precio y aspecto. Lo que hace cada uno está en BookmarkEffects, por su id.
[CreateAssetMenu(fileName = "NuevoMarcapaginas", menuName = "Marcapáginas", order = 0)]
public class BookmarkDefinition : ScriptableObject
{
    [Header("Datos")]
    [Tooltip("Identificador único. Se guarda en RunState y en PlayerPrefs: no lo cambies si ya hay partidas guardadas")]
    public string id;
    public string displayName;
    public BookmarkRarity rarity;
    [TextArea(2, 4)] public string advantage;
    [TextArea(2, 4)] public string disadvantage;
    [Tooltip("Sirve para ganar yenes: con Maneki-neko sale más en la tienda")]
    public bool givesMoney;
    [Tooltip("Solo sale en la tienda después de desbloquearlo. La condición está en BookmarkUnlocks")]
    public bool needsUnlock;
    [Tooltip("Qué hay que hacer para desbloquearlo. Se lee en el glosario mientras no se consigue")]
    [TextArea(1, 3)] public string unlockHint;

    [Header("Tienda")]
    [Tooltip("Precio en yenes. Con -1 usa el de su rareza (EconomySettings.pricesByRarity)")]
    public int priceOverride = -1;

    [Header("Aspecto")]
    [Tooltip("Imagen para menús e inventario")]
    public Sprite icon;
    [Tooltip("Materiales que sustituyen a los del modelo Marcapaginas.fbx. Vacío: se queda el del modelo")]
    public Material borde;
    public Material interiorAnverso;
    public Material interiorReverso;
    public Material borla;

    // Sin ventaja o sin desventaja no está terminado y no sale en la tienda
    public bool IsFinished => !string.IsNullOrWhiteSpace(advantage) && !string.IsNullOrWhiteSpace(disadvantage);

    public int GetPrice(EconomySettings settings) => priceOverride >= 0 ? priceOverride : settings.Price(rarity);

    public string RarityName => BookmarkCatalog.RarityName(rarity);

    // Material que sustituye al hueco del modelo con ese nombre (MAT_Borde, MAT_Borla...), o null si no cambia
    public Material MaterialForSlot(string slotName)
    {
        switch (slotName)
        {
            case "MAT_Borde": return borde;
            case "MAT_Interior_Anverso": return interiorAnverso;
            case "MAT_Interior_Reverso": return interiorReverso;
            case "MAT_Borla": return borla;
            default: return null;
        }
    }

    void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(id)) id = name;
        if (string.IsNullOrWhiteSpace(displayName)) displayName = name;
    }
}
