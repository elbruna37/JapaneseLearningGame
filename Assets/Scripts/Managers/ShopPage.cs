using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Tienda siempre disponible en el selector de nivel (antes de cada acto).
// Página izquierda: los yenes del jugador, sus marcapáginas y el botón "Tienda".
// Al pulsarlo, la página derecha cambia los tipos de nivel por las ofertas de la tienda.
//
// HUDManager lo añade al LevelSelector si no está. Los objetos que no se asignen en el inspector
// se crean por código; si se quiere un diseño propio, se asignan aquí y se usan esos.
public class ShopPage : MonoBehaviour
{
    [Header("Página izquierda (opcional: si están vacíos se crean)")]
    [SerializeField] private TMP_Text yenText;
    [SerializeField] private TMP_Text ownedText;
    [SerializeField] private Button shopButton;

    [Header("Página derecha (opcional: si están vacíos se buscan o se crean)")]
    [Tooltip("Lo que se esconde mientras la tienda está abierta: los botones de tipo de nivel")]
    [SerializeField] private GameObject levelOptions;
    [SerializeField] private GameObject shopPanel;

    [Header("Estilo de lo creado por código")]
    [SerializeField] private Color inkColor = new Color(0.12f, 0.1f, 0.1f);
    [SerializeField] private Color disabledColor = new Color(0.45f, 0.42f, 0.4f);

    RectTransform leftPage, rightPage;
    TMP_FontAsset font;
    TMP_Text statusText;
    readonly List<OfferRow> rows = new List<OfferRow>();
    bool built;

    class OfferRow
    {
        public GameObject root;
        public TMP_Text info;
        public Button buy;
        public TMP_Text buyLabel;
    }

    static RunState Run => GameManager.Instance != null ? GameManager.Instance.run : null;
    static EconomySettings Settings => GameManager.Instance != null ? GameManager.Instance.economy : null;

    void Awake()
    {
        Build();
    }

    void OnEnable()
    {
        Economy.CurrencyChanged += OnCurrencyChanged;
        CloseShop();
        Refresh();
    }

    void OnDisable()
    {
        Economy.CurrencyChanged -= OnCurrencyChanged;
        CloseShop();
    }

    void OnCurrencyChanged(int total, int change) => Refresh();

    // ---------- Construcción ----------

    void Build()
    {
        if (built) return;
        built = true;

        leftPage = transform.Find("LeftPageCanvas") as RectTransform;
        rightPage = transform.Find("RightPageCanvas") as RectTransform;
        if (levelOptions == null && rightPage != null)
        {
            Transform options = rightPage.Find("Options");
            if (options != null) levelOptions = options.gameObject;
        }

        // Misma fuente que el resto del libro
        TMP_Text sample = GetComponentInChildren<TMP_Text>(true);
        font = sample != null ? sample.font : TMP_Settings.defaultFontAsset;

        if (leftPage == null)
        {
            Debug.LogError("ShopPage: no se encuentra LeftPageCanvas dentro de " + name);
        }
        else
        {
            if (yenText == null)
                yenText = CreateText(leftPage, "YenText", new Vector2(0.1f, 0.78f), new Vector2(0.9f, 0.9f), TextAlignmentOptions.Center);
            if (ownedText == null)
                ownedText = CreateText(leftPage, "BookmarksText", new Vector2(0.1f, 0.3f), new Vector2(0.9f, 0.72f), TextAlignmentOptions.Top);
            if (shopButton == null)
                shopButton = CreateButton(leftPage, "ShopButton", "Tienda", new Vector2(0.25f, 0.1f), new Vector2(0.75f, 0.22f), out _);
        }
        if (shopButton != null) shopButton.onClick.AddListener(OpenShop);

        if (shopPanel == null && rightPage != null) BuildShopPanel();
        if (shopPanel != null) shopPanel.SetActive(false);
    }

    void BuildShopPanel()
    {
        GameObject panel = new GameObject("ShopPanel", typeof(RectTransform));
        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.SetParent(rightPage, false);
        Stretch(rt, Vector2.zero, Vector2.one);
        shopPanel = panel;

        CreateText(rt, "Title", new Vector2(0.1f, 0.85f), new Vector2(0.9f, 0.95f), TextAlignmentOptions.Center).text = "Tienda";

        int count = Settings != null ? Mathf.Max(1, Settings.offersPerVisit) : 3;
        // Las ofertas ocupan de 0.25 a 0.82 de la página
        float top = 0.82f, bottom = 0.27f;
        float h = (top - bottom) / count;
        for (int i = 0; i < count; i++)
        {
            float y1 = top - h * i, y0 = y1 - h + 0.01f;
            var row = new OfferRow();
            row.root = new GameObject("Offer" + (i + 1), typeof(RectTransform));
            RectTransform rowRt = row.root.GetComponent<RectTransform>();
            rowRt.SetParent(rt, false);
            Stretch(rowRt, new Vector2(0.06f, y0), new Vector2(0.94f, y1));

            row.info = CreateText(rowRt, "Info", new Vector2(0f, 0f), new Vector2(0.68f, 1f), TextAlignmentOptions.Left);
            int index = i;
            row.buy = CreateButton(rowRt, "Buy", "Comprar", new Vector2(0.7f, 0.2f), new Vector2(1f, 0.8f), out row.buyLabel);
            row.buy.onClick.AddListener(() => Buy(index));
            rows.Add(row);
        }

        statusText = CreateText(rt, "Status", new Vector2(0.1f, 0.17f), new Vector2(0.9f, 0.25f), TextAlignmentOptions.Center);
        CreateButton(rt, "BackButton", "Volver", new Vector2(0.3f, 0.05f), new Vector2(0.7f, 0.15f), out _).onClick.AddListener(CloseShop);
    }

    TMP_Text CreateText(RectTransform parent, string objName, Vector2 anchorMin, Vector2 anchorMax, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        Stretch(rt, anchorMin, anchorMax);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.color = inkColor;
        t.alignment = align;
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.01f;
        t.fontSizeMax = 72f;
        t.raycastTarget = false;
        return t;
    }

    // Botón de solo texto (tinta sobre el papel): el propio texto recibe el clic
    Button CreateButton(RectTransform parent, string objName, string label, Vector2 anchorMin, Vector2 anchorMax, out TMP_Text labelText)
    {
        labelText = CreateText(parent, objName, anchorMin, anchorMax, TextAlignmentOptions.Center);
        labelText.text = label;
        labelText.raycastTarget = true;
        labelText.color = Color.white;   // el color lo pone el tinte del botón

        Button b = labelText.gameObject.AddComponent<Button>();
        b.targetGraphic = labelText;
        ColorBlock colors = b.colors;
        colors.normalColor = inkColor;
        colors.highlightedColor = new Color(0.7f, 0.15f, 0.15f);
        colors.pressedColor = new Color(0.45f, 0.05f, 0.05f);
        colors.selectedColor = inkColor;
        colors.disabledColor = disabledColor;
        b.colors = colors;
        return b;
    }

    static void Stretch(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
    }

    // ---------- Tienda ----------

    public void OpenShop()
    {
        Build();
        if (shopPanel == null || Run == null) return;
        EnsureOffers();
        if (levelOptions != null) levelOptions.SetActive(false);
        shopPanel.SetActive(true);
        SetStatus("");
        Refresh();
    }

    public void CloseShop()
    {
        if (shopPanel != null) shopPanel.SetActive(false);
        if (levelOptions != null && !levelOptions.activeSelf) levelOptions.SetActive(true);
    }

    // Las ofertas se sortean una vez por acto: cerrar y abrir la tienda no las cambia
    void EnsureOffers()
    {
        RunState run = Run;
        if (run.shopOffersAct == run.act) return;
        run.shopOffersAct = run.act;
        run.shopOffers.Clear();
        foreach (BookmarkData b in BookmarkCatalog.RollOffers(Settings.offersPerVisit, Settings, run.bookmarks))
            run.shopOffers.Add(b.id);
    }

    void Buy(int index)
    {
        RunState run = Run;
        if (run == null || index >= run.shopOffers.Count) return;
        BookmarkData b = BookmarkCatalog.Get(run.shopOffers[index]);
        if (b == null) return;

        if (run.bookmarks.Count >= Settings.maxBookmarks)
        {
            SetStatus("Ya llevas " + Settings.maxBookmarks + " marcapáginas");
            return;
        }
        int price = Settings.Price(b.rarity);
        if (!Economy.TrySpend(run, price))   // TrySpend avisa a CurrencyHUD y las monedas desaparecen
        {
            SetStatus("No tienes yenes suficientes");
            return;
        }

        run.bookmarks.Add(b.id);
        run.shopOffers[index] = null;   // comprado: el hueco se queda vacío hasta el acto siguiente
        SetStatus("Has comprado " + b.name);
        Refresh();
    }

    void SetStatus(string msg)
    {
        if (statusText != null) statusText.text = msg;
    }

    // ---------- Textos ----------

    void Refresh()
    {
        RunState run = Run;
        if (run == null) return;

        if (yenText != null) yenText.text = "Yenes: " + run.currency;

        if (ownedText != null)
        {
            string s = "Marcapáginas (" + run.bookmarks.Count + "/" + Settings.maxBookmarks + ")";
            foreach (string id in run.bookmarks)
            {
                BookmarkData b = BookmarkCatalog.Get(id);
                s += "\n- " + (b != null ? b.name : id);
            }
            ownedText.text = s;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            OfferRow row = rows[i];
            string id = i < run.shopOffers.Count ? run.shopOffers[i] : null;
            BookmarkData b = id != null ? BookmarkCatalog.Get(id) : null;
            if (b == null)
            {
                bool sold = i < run.shopOffers.Count;
                row.info.text = sold ? "<i>Vendido</i>" : "";
                row.info.color = disabledColor;
                row.buy.gameObject.SetActive(false);
                continue;
            }

            int price = Settings.Price(b.rarity);
            row.info.color = inkColor;
            row.info.text = "<b>" + b.name + "</b> <size=70%>(" + BookmarkCatalog.RarityName(b.rarity) + ")</size>\n"
                          + "<size=60%>+ " + b.advantage + "\n- " + b.disadvantage + "</size>";
            row.buy.gameObject.SetActive(true);
            row.buyLabel.text = price + (price == 1 ? " yen" : " yenes");
            row.buy.interactable = Economy.CanAfford(run, price) && run.bookmarks.Count < Settings.maxBookmarks;
        }
    }
}
