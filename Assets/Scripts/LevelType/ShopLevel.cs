using System.Collections.Generic;
using UnityEngine;

// Página de la tienda: se gasta la moneda de la partida en marcapáginas (comodines que recuperan vida).
// Es una página entre actos: no cuenta como acto. Todavía sin objetos en la escena ni en el selector.
public class ShopLevel : MonoBehaviour
{
    public enum ItemType { Bookmark }

    [System.Serializable]
    public class ShopItem
    {
        public ItemType type;
        public string displayName;
        public int price;
    }

    // Artículos de esta visita. De momento solo marcapáginas; aquí entrarían otros comodines.
    public List<ShopItem> Items { get; private set; } = new List<ShopItem>();

    void OnEnable()
    {
        Open();
    }

    public void Open()
    {
        EconomySettings eco = GameManager.Instance.economy;
        Items = new List<ShopItem>
        {
            new ShopItem { type = ItemType.Bookmark, displayName = "Marcapáginas (+" + eco.bookmarkLife + " vida)", price = eco.bookmarkPrice },
        };
        Debug.Log("Tienda: tienes " + GameManager.Instance.run.currency + " " + eco.currencyName);
    }

    public bool CanBuy(ShopItem item) => Economy.CanAfford(GameManager.Instance.run, item.price);

    public bool TryBuy(ShopItem item)
    {
        RunState run = GameManager.Instance.run;
        if (!Economy.TrySpend(run, item.price))
            return false;

        switch (item.type)
        {
            case ItemType.Bookmark:
                run.bookmarks++;
                break;
        }
        Debug.Log("Comprado: " + item.displayName + ". Quedan " + run.currency);
        return true;
    }

    // Salir de la tienda: se pasa página y vuelve el selector, sin avanzar de acto
    public void Leave()
    {
        HUDManager.Instance.ShowLevelSelectorAfterAct(null);
    }
}
