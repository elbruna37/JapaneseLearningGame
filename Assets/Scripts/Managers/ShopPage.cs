using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Tienda siempre disponible en el selector de nivel (antes de cada acto). Va en el LevelSelector.
// Al pulsar "Tienda" se esconden los tipos de nivel, los yenes y el botón, y aparecen los dos paneles
// de la tienda (ShopHUD), uno en cada página. El botón de volver hace lo contrario.
// Todo está hecho en la escena y se asigna en el inspector. La vida y el acto los pone HUDManager.
//
// Los marcapáginas del panel son solo el modelo, sin datos ni compra: las ofertas y los precios
// (BookmarkCatalog.RollOffers, Economy.TrySpend) se conectarán aquí cuando estén hechos.
// "Opciones" y "Salir" tampoco hacen nada todavía.
public class ShopPage : MonoBehaviour
{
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

    void Awake()
    {
        shopButton.onClick.AddListener(OpenShop);
        backButton.onClick.AddListener(CloseShop);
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

    public void OpenShop() => SetOpen(true);
    public void CloseShop() => SetOpen(false);

    void SetOpen(bool open)
    {
        leftPanel.SetActive(open);
        rightPanel.SetActive(open);

        levelOptions.SetActive(!open);
        yenText.gameObject.SetActive(!open);
        shopButton.gameObject.SetActive(!open);
    }

    void OnCurrencyChanged(int total, int change) => ShowCurrency(total);

    void ShowCurrency(int total)
    {
        yenText.text = string.Format(yenFormat, total);
        shopYenText.text = total.ToString();
    }
}
