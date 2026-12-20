using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Tienda siempre disponible en el selector de nivel (antes de cada acto). Va en el LevelSelector.
// Al pulsar "Tienda" se esconden los tipos de nivel, los yenes y el botón, y aparecen los dos paneles
// de la tienda (ShopHUD), uno en cada página. El botón de volver hace lo contrario.
// Todo está hecho en la escena y se asigna en el inspector. La vida y el acto los pone HUDManager.
//
// Ofertas: cada hueco (ShopOffer) es un modelo de marcapáginas con su nombre y su botón de compra.
// Se sortean una vez por acto (RunState.shopOffers) con BookmarkCatalog.RollOffers; lo comprado deja el hueco vacío.
// "Opciones" y "Salir" no hacen nada todavía.
public class ShopPage : MonoBehaviour
{
    [System.Serializable]
    public class ShopOffer
    {
        [Tooltip("Modelo del marcapáginas (Marcapaginas1, 2, 3)")]
        public BookmarkView view;
        public TMP_Text nameText;
        [Tooltip("Texto del botón de compra: muestra el precio")]
        public TMP_Text priceText;
        public Button buyButton;
        [Tooltip("Opcional: rareza, ventaja y desventaja")]
        public TMP_Text descriptionText;
    }

    [Header("Selector (se esconde con la tienda abierta)")]
    [SerializeField] private TMP_Text yenText;
    [SerializeField] private string yenFormat = "Yenes: {0}";
    [SerializeField] private Button shopButton;
    [Tooltip("Los botones de tipo de nivel")]
    [SerializeField] private GameObject levelOptions;

    [Header("Tienda")]
    [SerializeField] private GameObject leftPanel;
    [SerializeField] private GameObject rightPanel;
    [Tooltip("Número de yenes junto a la moneda")]
    [SerializeField] private TMP_Text shopYenText;
    [SerializeField] private Button backButton;

    [Header("Ofertas")]
    [SerializeField] private ShopOffer[] offers;
    [SerializeField] private string priceFormat = "Comprar: {0} yenes";
    [SerializeField] private string cantAffordFormat = "{0} yenes";
    [SerializeField] private string fullText = "Sin hueco";

    void Awake()
    {
        shopButton.onClick.AddListener(OpenShop);
        backButton.onClick.AddListener(CloseShop);
        for (int i = 0; i < offers.Length; i++)
        {
            int slot = i;
            if (offers[i].buyButton != null) offers[i].buyButton.onClick.AddListener(() => Buy(slot));
        }
    }

    void OnEnable()
    {
        Economy.CurrencyChanged += OnCurrencyChanged;
        CloseShop();
        ShowCurrency(GameManager.Instance.run.currency);
    }

    void OnDisable()
    {
        Economy.CurrencyChanged -= OnCurrencyChanged;
    }

    public void OpenShop()
    {
        SetOpen(true);
        RollOffersIfNewAct();
        RefreshOffers();
    }

    public void CloseShop() => SetOpen(false);

    void SetOpen(bool open)
    {
        leftPanel.SetActive(open);
        rightPanel.SetActive(open);

        levelOptions.SetActive(!open);
        yenText.gameObject.SetActive(!open);
        shopButton.gameObject.SetActive(!open);
    }

    void OnCurrencyChanged(int total, int change)
    {
        ShowCurrency(total);
        RefreshOffers();
    }

    // Las ofertas se sortean la primera vez que se abre la tienda en cada acto. Un id vacío es un hueco ya comprado.
    void RollOffersIfNewAct()
    {
        RunState run = GameManager.Instance.run;
        if (run.shopOffersAct == run.act && run.shopOffers.Count == offers.Length) return;

        run.shopOffersAct = run.act;
        run.shopOffers.Clear();
        foreach (BookmarkDefinition b in BookmarkCatalog.RollOffers(offers.Length, GameManager.Instance.economy, run.bookmarks))
            run.shopOffers.Add(b.id);
        while (run.shopOffers.Count < offers.Length) run.shopOffers.Add("");
    }

    void RefreshOffers()
    {
        RunState run = GameManager.Instance.run;
        EconomySettings settings = GameManager.Instance.economy;
        bool full = run.bookmarks.Count >= settings.maxBookmarks;

        for (int i = 0; i < offers.Length; i++)
        {
            ShopOffer slot = offers[i];
            BookmarkDefinition b = i < run.shopOffers.Count ? BookmarkCatalog.Get(run.shopOffers[i]) : null;

            if (slot.view != null)
            {
                slot.view.gameObject.SetActive(b != null);
                if (b != null) slot.view.Show(b);
            }
            if (slot.nameText != null) slot.nameText.text = b != null ? b.displayName : "";
            if (slot.descriptionText != null)
                slot.descriptionText.text = b != null ? b.RarityName + "\n+ " + b.advantage + "\n- " + b.disadvantage : "";

            if (slot.buyButton != null)
            {
                slot.buyButton.gameObject.SetActive(b != null);
                if (b == null) continue;
                int price = b.GetPrice(settings);
                bool canAfford = Economy.CanAfford(run, price);
                slot.buyButton.interactable = canAfford && !full;
                if (slot.priceText != null)
                    slot.priceText.text = full ? fullText : string.Format(canAfford ? priceFormat : cantAffordFormat, price);
            }
        }
    }

    void Buy(int slot)
    {
        RunState run = GameManager.Instance.run;
        EconomySettings settings = GameManager.Instance.economy;
        if (slot >= run.shopOffers.Count) return;
        BookmarkDefinition b = BookmarkCatalog.Get(run.shopOffers[slot]);
        if (b == null || run.bookmarks.Count >= settings.maxBookmarks) return;

        run.shopOffers[slot] = "";               // antes de gastar: TrySpend avisa y se refrescan las ofertas
        if (!Economy.TrySpend(run, b.GetPrice(settings)))
        {
            run.shopOffers[slot] = b.id;
            return;
        }
        run.bookmarks.Add(b.id);
        Debug.Log("Comprado el marcapáginas " + b.displayName + ". Llevas: " + string.Join(", ", run.bookmarks));
        RefreshOffers();
    }

    void ShowCurrency(int total)
    {
        yenText.text = string.Format(yenFormat, total);
        shopYenText.text = total.ToString();
    }
}
