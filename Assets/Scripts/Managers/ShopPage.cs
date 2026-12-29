using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Tienda siempre disponible en el selector de nivel (antes de cada acto). Va en el LevelSelector.
// La tienda está en la página siguiente a la del selector: al pulsar "Tienda" se pasa una hoja y aparecen los dos
// paneles (ShopHUD), uno en cada página. El botón de volver devuelve la hoja atrás.
// Los marcapáginas en venta son modelos 3D y no van en la foto de la página: la hoja los destapa al abrir y los tapa al volver.
// Todo está hecho en la escena y se asigna en el inspector. La vida y el acto los pone HUDManager.
//
// Ofertas: cada hueco (ShopOffer) es un modelo de marcapáginas (prefab Marcapaginas) con su botón de compra.
// Se sortean una vez por acto (RunState.shopOffers) con BookmarkCatalog.RollOffers; lo comprado deja el hueco vacío
// y vuela a su sitio en el libro (BookmarkInventory).
// Interacción: al pasar el ratón por encima un marcapáginas crece para leerlo; con un click se queda grande y
// aparece su botón de compra. Un click en otro marcapáginas lo cambia y un click en cualquier otro sitio lo suelta.
// Botón de reroll: cambia todas las ofertas y rellena los huecos comprados. El precio está en EconomySettings.
// "Opciones" y "Salir" no hacen nada todavía.
public class ShopPage : MonoBehaviour
{
    [System.Serializable]
    public class ShopOffer
    {
        [Tooltip("Modelo del marcapáginas (Marcapaginas1, 2, 3)")]
        public BookmarkView view;
        [Tooltip("Texto del botón de compra: muestra el precio")]
        public TMP_Text priceText;
        [Tooltip("Solo se ve con el marcapáginas seleccionado")]
        public Button buyButton;

        [System.NonSerialized] public Vector3 baseScale, basePosition;
        [System.NonSerialized] public bool hasBase, big;
        [System.NonSerialized] public BoxCollider collider;
        [System.NonSerialized] public float worldSize;   // diagonal del marcapáginas a tamaño normal
        [System.NonSerialized] public float centerY, bottomY;   // centro y borde de abajo, en espacio local del marcapáginas
    }

    [Header("Selector (se esconde con la tienda abierta)")]
    [SerializeField] private Button shopButton;
    [Tooltip("Los kana que más fallas, debajo del botón de la tienda")]
    [SerializeField] private KanaNotes notes;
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
    [SerializeField] private string priceFormat = "{0} yen";
    [SerializeField] private string cantAffordFormat = "{0} yen";
    [SerializeField] private string fullText = "Sin hueco";
    [Tooltip("Cuando Sobrado no deja conseguir más marcapáginas en este nivel")]
    [SerializeField] private string blockedText = "Bloqueado";

    [Header("Cambiar las ofertas (reroll)")]
    [SerializeField] private Button rerollButton;
    [SerializeField] private TMP_Text rerollText;
    [SerializeField] private string rerollFormat = "Reroll · {0} yen";
    [Tooltip("Lo que tarda cada marcapáginas en irse, y lo que tarda el nuevo en llegar")]
    [SerializeField] private float rerollDuration = 0.28f;
    [Tooltip("Retraso entre un marcapáginas y el siguiente")]
    [SerializeField] private float rerollStagger = 0.08f;
    [Tooltip("Cuánto se mueven al irse y al llegar, en unidades del ShopHUD")]
    [SerializeField] private float rerollSlide = 0.25f;

    [Header("Tamaño de los marcapáginas")]
    [Tooltip("Multiplica el tamaño que tienen en la escena")]
    [SerializeField] private float shopScale = 1f;
    [Tooltip("Los baja (negativo) o sube respecto a su sitio en la escena, en unidades del ShopHUD")]
    [SerializeField] private float shopOffsetY = 0f;

    [Header("Interacción con los marcapáginas")]
    [Tooltip("Cuánto crece un marcapáginas con el ratón encima o seleccionado (crece desde su centro)")]
    [SerializeField] private float enlargedScale = 1.6f;
    [Tooltip("Hueco entre el borde de abajo del marcapáginas seleccionado y su botón de compra, en unidades del ShopHUD")]
    [SerializeField] private float buyButtonGap = 0.02f;
    [Tooltip("Cuánto se acerca a la cámara al crecer, en proporción a su altura, para quedar por encima de los otros")]
    [SerializeField] private float enlargedLift = 0.15f;
    [Tooltip("Duración de la animación (DOTween) al crecer y al volver, en segundos")]
    [SerializeField] private float animationDuration = 0.2f;
    [SerializeField] private Ease growEase = Ease.OutBack;
    [SerializeField] private Ease shrinkEase = Ease.OutQuad;

    int hovered = -1, selected = -1;
    bool turning;           // mientras gira la hoja no se puede pulsar nada
    Sequence rerollTween;   // mientras dura, no se puede tocar ningún marcapáginas

    void Awake()
    {
        shopButton.onClick.AddListener(OpenShop);
        backButton.onClick.AddListener(CloseShop);
        if (rerollButton != null) rerollButton.onClick.AddListener(Reroll);
        for (int i = 0; i < offers.Length; i++)
        {
            int slot = i;
            if (offers[i].buyButton != null) offers[i].buyButton.onClick.AddListener(() => Buy(slot));
        }
    }

    void Start()
    {
        // La moneda y lo demás de la página izquierda siempre va en la foto: es la página que se levanta y la que cae
        int layer = LayerMask.NameToLayer("UI");
        foreach (Renderer r in leftPanel.GetComponentsInChildren<Renderer>(true))
            r.gameObject.layer = layer;
    }

    void OnEnable()
    {
        Economy.CurrencyChanged += OnCurrencyChanged;
        turning = false;
        ShowSelector();   // al llegar a esta página siempre se ve el selector
        ShowCurrency(GameManager.Instance.run.currency);
    }

    void OnDisable()
    {
        Economy.CurrencyChanged -= OnCurrencyChanged;
    }

    public void OpenShop()
    {
        if (!CanTurn()) return;
        turning = true;

        // Se levanta la página derecha, la de los tipos de nivel. Cuando cae a la izquierda, la tienda ya está despejada
        AnimatorController.Instance.NextRound(TipoDePagina.Blanca, TipoDePagina.Blanca, () =>
        {
            ShowShop();
            ShowModels(false);
        },
        () => turning = false,
        () => ShowModels(true));
    }

    public void CloseShop()
    {
        if (!CanTurn()) return;
        turning = true;

        ResetSelection();
        RefreshOffers();

        StartCoroutine(TurnBack());
    }

    IEnumerator TurnBack()
    {
        // Si uno recién comprado va volando, la hoja lo cortaría: primero llega a su sitio
        while (BookmarkInventory.Instance != null && BookmarkInventory.Instance.IsAnyFlying)
            yield return null;

        // Se levanta la página izquierda, la de las opciones. Los marcapáginas siguen a la vista hasta que la hoja los tapa:
        // su panel sigue activo, pero sin textos ni botones, para que no salgan en la página nueva.
        AnimatorController.Instance.PreviousPage(TipoDePagina.Blanca, TipoDePagina.Blanca, () =>
        {
            ShowLeftAndOptions(false);
            GetGroup(rightPanel).alpha = 0f;
        },
        () => turning = false,
        () =>
        {
            rightPanel.SetActive(false);
            GetGroup(rightPanel).alpha = 1f;
        });
    }

    bool CanTurn() => !turning && !AnimatorController.Instance.IsTurningPages;

    void ShowShop()
    {
        ResetSelection();
        SetOpen(true);
        RollOffersIfNewAct();
        RefreshOffers();
        for (int i = 0; i < offers.Length; i++) PrepareOffer(i);   // tamaño de tienda desde el primer frame
    }

    void ShowSelector()
    {
        ResetSelection();
        SetOpen(false);
    }

    // Los marcapáginas en venta ya están puestos, pero no se ven hasta que la hoja empieza a destaparlos
    void ShowModels(bool visible)
    {
        foreach (Renderer r in rightPanel.GetComponentsInChildren<Renderer>(true))
            r.forceRenderingOff = !visible;
    }

    static CanvasGroup GetGroup(GameObject panel) =>
        panel.TryGetComponent(out CanvasGroup group) ? group : panel.AddComponent<CanvasGroup>();

    void SetOpen(bool open)
    {
        rightPanel.SetActive(open);
        ShowLeftAndOptions(open);
    }

    // Todo menos el panel de los marcapáginas
    void ShowLeftAndOptions(bool open)
    {
        leftPanel.SetActive(open);
        levelOptions.SetActive(!open);
        notes.gameObject.SetActive(!open);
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
        foreach (BookmarkDefinition b in BookmarkCatalog.RollOffers(offers.Length, GameManager.Instance.economy, run.bookmarks, OffersRandom(run)))
            run.shopOffers.Add(b.id);
        while (run.shopOffers.Count < offers.Length) run.shopOffers.Add("");
    }

    // Cada acto y cada cambio de ofertas tiene su propio azar: da igual si antes se ha abierto la tienda o no
    static SeededRandom OffersRandom(RunState run) => RunRandom.For(RandomStream.Shop, run.act * 1000 + run.rerolls);

    void RefreshOffers()
    {
        RunState run = GameManager.Instance.run;
        EconomySettings settings = GameManager.Instance.economy;
        bool blocked = run.bookmarkState.noNewBookmarks;
        bool full = blocked || run.bookmarks.Count >= settings.maxBookmarks;

        for (int i = 0; i < offers.Length; i++)
        {
            ShopOffer slot = offers[i];
            BookmarkDefinition b = i < run.shopOffers.Count ? BookmarkCatalog.Get(run.shopOffers[i]) : null;

            if (slot.view != null && rerollTween == null)   // en el reroll los cambia la animación
            {
                slot.view.gameObject.SetActive(b != null);
                if (b != null) slot.view.Show(b);
            }
            if (slot.buyButton != null)
            {
                slot.buyButton.gameObject.SetActive(b != null && i == selected);
                if (b == null) continue;
                int price = BookmarkPlay.ShopPrice(b);
                bool canAfford = Economy.CanAfford(run, price);
                slot.buyButton.interactable = canAfford && !full;
                if (slot.priceText != null)
                    slot.priceText.text = full ? (blocked ? blockedText : fullText) : string.Format(canAfford ? priceFormat : cantAffordFormat, price);
            }
        }

        if (rerollButton == null) return;
        int cost = settings.RerollCost(run.rerolls);
        rerollButton.interactable = rerollTween == null && Economy.CanAfford(run, cost);
        if (rerollText != null) rerollText.text = string.Format(rerollFormat, cost);
    }

    void Buy(int slot)
    {
        RunState run = GameManager.Instance.run;
        EconomySettings settings = GameManager.Instance.economy;
        if (slot >= run.shopOffers.Count) return;
        BookmarkDefinition b = BookmarkCatalog.Get(run.shopOffers[slot]);
        if (b == null || run.bookmarks.Count >= settings.maxBookmarks || run.bookmarkState.noNewBookmarks) return;

        // Desde dónde sale volando: se guarda antes de gastar, porque al refrescar se esconde el de la tienda
        Transform source = offers[slot].view != null ? offers[slot].view.transform : transform;
        Vector3 fromPosition = source.position;
        Quaternion fromRotation = source.rotation;
        float fromScale = source.lossyScale.x;

        run.shopOffers[slot] = "";               // antes de gastar: TrySpend avisa y se refrescan las ofertas
        if (!Economy.TrySpend(run, BookmarkPlay.ShopPrice(b)))
        {
            run.shopOffers[slot] = b.id;
            return;
        }
        run.bookmarks.Add(b.id);
        if (BookmarkInventory.Instance != null)
            BookmarkInventory.Instance.Add(b, fromPosition, fromRotation, fromScale, source.GetComponent<TasselRope>());
        Debug.Log("Comprado el marcapáginas " + b.displayName + ". Llevas: " + string.Join(", ", run.bookmarks));
        if (selected == slot) selected = -1;
        RefreshOffers();
    }

    // ---------- Cambiar las ofertas (reroll) ----------

    void Reroll()
    {
        RunState run = GameManager.Instance.run;
        EconomySettings settings = GameManager.Instance.economy;
        if (rerollTween != null || turning) return;
        if (!Economy.TrySpend(run, settings.RerollCost(run.rerolls))) return;

        run.rerolls++;
        BookmarkCatalog.Reroll(run.shopOffers, settings, run.bookmarks, OffersRandom(run));

        // Cada uno se va hacia abajo encogiendo y el nuevo llega desde arriba, uno detrás de otro. En un hueco vacío solo llega
        hovered = selected = -1;
        rerollTween = DOTween.Sequence();
        int order = 0;
        for (int i = 0; i < offers.Length; i++)
        {
            ShopOffer o = offers[i];
            if (o.view == null) continue;
            BookmarkDefinition b = BookmarkCatalog.Get(run.shopOffers[i]);
            Transform tr = o.view.transform;
            o.big = false;
            tr.DOKill();

            Sequence one = DOTween.Sequence();
            if (o.view.gameObject.activeSelf)
                one.Append(tr.DOScale(o.baseScale * 0.01f, rerollDuration).SetEase(Ease.InBack))
                    .Join(tr.DOLocalMove(o.basePosition + Vector3.down * rerollSlide, rerollDuration).SetEase(Ease.InQuad));
            else
            {
                tr.localScale = o.baseScale * 0.01f;
                one.AppendInterval(rerollDuration);
            }
            one.AppendCallback(() => SwapOffer(o, b))
                .Append(tr.DOScale(o.baseScale, rerollDuration).SetEase(Ease.OutBack))
                .Join(tr.DOLocalMove(o.basePosition, rerollDuration).From(o.basePosition + Vector3.up * rerollSlide, false).SetEase(Ease.OutQuad));
            rerollTween.Insert(rerollStagger * order++, one);
        }
        rerollTween.OnComplete(() =>
        {
            rerollTween = null;
            RefreshOffers();
        });
        RefreshOffers();
    }

    void SwapOffer(ShopOffer o, BookmarkDefinition b)
    {
        Transform tr = o.view.transform;
        o.view.gameObject.SetActive(b != null);
        if (b == null) return;
        Vector3 scale = tr.localScale;
        tr.localScale = o.baseScale;   // el contenido se coloca a tamaño normal
        o.view.Show(b);
        tr.localScale = scale;
        if (o.view.TryGetComponent(out TasselRope rope)) rope.Scatter();
    }

    // ---------- Interacción: crecer con el ratón, seleccionar con click ----------

    void Update()
    {
        if (!rightPanel.activeInHierarchy || rerollTween != null || turning) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        for (int i = 0; i < offers.Length; i++) PrepareOffer(i);

        Vector3 mouse = Input.mousePosition;
        hovered = BookmarkUnderMouse(cam, mouse);

        if (Input.GetMouseButtonDown(0) && !IsOverSelectedBuyButton(cam, mouse))
        {
            int previous = selected;
            selected = hovered;   // otro marcapáginas lo cambia; fuera de ellos (-1) lo suelta
            if (selected != previous) RefreshOffers();
        }

        for (int i = 0; i < offers.Length; i++)
            SetBig(i, i == selected || i == hovered, cam);
    }

    void LateUpdate()
    {
        if (selected >= 0 && selected < offers.Length && rightPanel.activeInHierarchy)
            FollowWithBuyButton(offers[selected]);
    }

    // Anima con DOTween un marcapáginas a grande o a su tamaño normal, solo cuando cambia
    void SetBig(int i, bool big, Camera cam)
    {
        ShopOffer o = offers[i];
        if (!o.hasBase || o.view == null || o.big == big) return;
        o.big = big;

        Transform tr = o.view.transform;
        Vector3 targetScale = big ? o.baseScale * enlargedScale : o.baseScale;
        Vector3 targetPos = o.basePosition;
        // Crece desde su centro: baja lo que sube de más por tener el origen abajo
        targetPos.y -= o.centerY * (targetScale.y - o.baseScale.y);
        if (big && tr.parent != null)
        {
            // Hacia la cámara, para que el grande quede por delante de los otros
            Vector3 worldBase = tr.parent.TransformPoint(o.basePosition);
            Vector3 towardsCamera = (cam.transform.position - worldBase).normalized * o.worldSize * enlargedLift;
            Vector3 grown = tr.parent.TransformPoint(targetPos);
            targetPos = tr.parent.InverseTransformPoint(grown + towardsCamera);
        }

        Ease ease = big ? growEase : shrinkEase;
        tr.DOKill();
        tr.DOScale(targetScale, animationDuration).SetEase(ease);
        tr.DOLocalMove(targetPos, animationDuration).SetEase(ease);
    }

    // El botón de compra del seleccionado va pegado al borde de abajo del marcapáginas, también mientras crece
    // o vuelve (sigue a la animación de DOTween). El botón tiene que estar en el mismo ShopHUD que el marcapáginas.
    void FollowWithBuyButton(ShopOffer o)
    {
        if (o.buyButton == null || o.collider == null || !o.buyButton.gameObject.activeSelf) return;
        var rt = (RectTransform)o.buyButton.transform;
        Transform parent = rt.parent;
        if (parent == null) return;

        // Borde de abajo del marcapáginas, bajo el centro del cuerpo, pasado al espacio del ShopHUD (vale aunque el libro esté girado)
        BoxCollider c = o.collider;
        // x = 0 es el centro del cuerpo en el modelo (la caja entera se va a un lado por la borla)
        Vector3 bottomLocal = new Vector3(0f, c.center.y - c.size.y * 0.5f, c.center.z);
        Vector3 bottom = parent.InverseTransformPoint(o.view.transform.TransformPoint(bottomLocal));

        float halfHeight = rt.rect.height * (1f - rt.pivot.y);
        Vector3 pos = rt.localPosition;
        pos.x = bottom.x + rt.rect.width * (rt.pivot.x - 0.5f);   // centrado bajo su marcapáginas
        pos.y = bottom.y - buyButtonGap - halfHeight;
        rt.localPosition = pos;
    }

    // Guarda la posición y el tamaño de cada marcapáginas y le pone un collider para detectar el ratón
    void PrepareOffer(int i)
    {
        ShopOffer o = offers[i];
        if (o.view == null) return;
        Transform tr = o.view.transform;
        if (!o.hasBase)
        {
            o.baseScale = tr.localScale * shopScale;
            o.basePosition = tr.localPosition + Vector3.up * shopOffsetY;
            tr.localScale = o.baseScale;
            tr.localPosition = o.basePosition;
            o.hasBase = true;
        }
        if (o.collider != null || !o.view.gameObject.activeInHierarchy) return;

        // Caja del modelo en el espacio local del marcapáginas, a partir de sus mallas
        // (no de los bounds del mundo, que se agrandan si el libro está inclinado)
        if (!o.view.TryGetLocalBounds(out Bounds local)) return;

        o.view.transform.DOKill();
        o.big = false;
        Vector3 scaleNow = tr.localScale, posNow = tr.localPosition;
        tr.localScale = o.baseScale;
        tr.localPosition = o.basePosition;

        o.collider = o.view.gameObject.AddComponent<BoxCollider>();
        o.collider.center = local.center;
        o.collider.size = local.size;
        o.worldSize = tr.TransformVector(local.size).magnitude;
        o.centerY = local.center.y;
        o.bottomY = local.min.y;

        tr.localScale = scaleNow;
        tr.localPosition = posNow;
    }

    int BookmarkUnderMouse(Camera cam, Vector3 mouse)
    {
        Ray ray = cam.ScreenPointToRay(mouse);
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < offers.Length; i++)
        {
            BoxCollider c = offers[i].collider;
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            if (c.Raycast(ray, out RaycastHit hit, 1000f) && hit.distance < bestDistance)
            {
                best = i;
                bestDistance = hit.distance;
            }
        }
        return best;
    }

    bool IsOverSelectedBuyButton(Camera cam, Vector3 mouse)
    {
        if (selected < 0 || selected >= offers.Length) return false;
        Button b = offers[selected].buyButton;
        if (b == null || !b.gameObject.activeInHierarchy) return false;
        return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)b.transform, mouse, cam);
    }

    // Todos los marcapáginas vuelven a su sitio al momento
    void ResetSelection()
    {
        rerollTween?.Kill();
        rerollTween = null;
        hovered = selected = -1;
        foreach (ShopOffer o in offers)
        {
            if (!o.hasBase || o.view == null) continue;
            o.big = false;
            o.view.transform.DOKill();
            o.view.transform.localScale = o.baseScale;
            o.view.transform.localPosition = o.basePosition;
        }
    }

    void ShowCurrency(int total)
    {
        shopYenText.text = total.ToString();
    }
}
