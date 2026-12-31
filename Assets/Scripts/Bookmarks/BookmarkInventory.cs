using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// Marcapáginas (comodines) que lleva el jugador, metidos en el libro por debajo de la hoja 15.
// Asoman por el borde de arriba de la página izquierda y solo se les ve el sprite. La hoja 16 es la que gira en cada
// ronda, así que por debajo de la 15 se quedan quietos.
//
// El orden y el contenido son los de RunState.bookmarks, y el máximo es EconomySettings.maxBookmarks (GameManager):
// si se sube, los huecos se juntan (y encogen si hace falta) para caber en 'rowWidth'.
//
// Este objeto es el ancla del primer hueco: X va a lo largo del borde de la página, Y sale del libro y Z entra en la mesa.
// - Comprar: Add(). La ShopPage lo llama con la posición del marcapáginas de la tienda.
// - Usar y vender: Remove(). Los de su derecha se mueven un hueco y el último queda libre.
//
// Todas las animaciones son de DOTween sobre los parámetros de cada marcapáginas (Item); LateUpdate los convierte en
// posición, giro y tamaño. Entran y salen inclinados por el borde de la página, así que nunca atraviesan la hoja.
public class BookmarkInventory : MonoBehaviour
{
    public static BookmarkInventory Instance { get; private set; }

    [SerializeField] private BookmarkView bookmarkPrefab;

    [Header("Huecos")]
    [Tooltip("Distancia entre huecos. Con muchos huecos se reduce para que quepan en 'Row Width'")]
    [SerializeField] private float slotSpacing = 0.29f;
    [Tooltip("Ancho disponible a lo largo del borde de la página, desde el primer hueco hasta el último")]
    [SerializeField] private float rowWidth = 1.1f;
    [Tooltip("Tamaño de los marcapáginas guardados")]
    [SerializeField] private float storedScale = 0.27f;
    [Tooltip("Altura del modelo (en su espacio local) que queda justo en el borde de la página: por encima se ve, por debajo no")]
    [SerializeField] private float visibleFromY = 1.47f;

    [Tooltip("Grosor mientras está metido en el libro (1 = el del modelo): fino, para que ni la borla asome por encima de la hoja")]
    [SerializeField, Range(0.05f, 1f)] private float storedThickness = 0.3f;

    [Header("Ratón encima y click")]
    [Tooltip("Cuánto crece con el ratón encima (1.1 = un 10 %)")]
    [SerializeField] private float hoverScale = 1.1f;
    [Tooltip("Tamaño al sacarlo con un click, para leerlo entero")]
    [SerializeField] private float openScale = 0.45f;
    [Tooltip("Dónde se queda el sacado, en la pantalla: (0,0) abajo a la izquierda, (1,1) arriba a la derecha. Es el mismo sitio para todos")]
    [SerializeField] private Vector2 openScreenPosition = new Vector2(0.31f, 0.5f);
    [Tooltip("Distancia a la cámara del sacado: cuanto menos, más grande se ve")]
    [SerializeField] private float openDistance = 1.3f;

    [Header("Animaciones (DOTween)")]
    [Tooltip("Inclinación con la que entra y sale del libro, en grados (90 = de pie en el borde de la página)")]
    [SerializeField, Range(10f, 110f)] private float entryAngle = 100f;
    [Tooltip("Altura extra del arco al volar por encima del libro")]
    [SerializeField] private float arcHeight = 0.35f;
    [SerializeField] private float flyDuration = 0.8f;
    [SerializeField] private float insertDuration = 0.45f;
    [SerializeField] private float openDuration = 0.55f;
    [SerializeField] private float shiftDuration = 0.35f;
    [SerializeField] private float hoverDuration = 0.15f;

    // Parte de la apertura (0-1) en la que sale del libro; el resto es ir hasta su sitio delante de la cámara
    const float OutPhase = 0.45f;
    const float OutGap = 0.02f;

    class Item
    {
        public string id;
        public BookmarkView view;
        public BoxCollider collider;
        public float height;      // alto del modelo en su espacio local
        public float x;           // posición a lo largo del borde
        public float scale;       // tamaño guardado
        public float open;        // 0 metido en el libro, 1 sacado delante de la cámara
        public float hover;       // 0 normal, 1 con el ratón encima
        public float hidden = 1f; // 1 metido del todo (no se ve), 0 asomando
        public float flight = 1f; // 0 donde se compró, 1 en el borde del libro
        public float vanish;      // 1 desaparecido (al quitarlo)
        public bool flying, hoverOn, opening;
        public Vector3 fromPosition;
        public Quaternion fromRotation;
        public float fromScale;
        public Sequence buyTween;
        public Tween openTween, hoverTween, hiddenTween, shiftTween;
    }

    struct Pose
    {
        public Vector3 position;
        public Quaternion rotation;
        public float scale;
        public float thickness;
    }

    // El modelo mira hacia su +Z: se gira para que mire hacia fuera del libro
    static readonly Quaternion FaceOut = Quaternion.Euler(0f, 180f, 0f);

    readonly List<Item> items = new List<Item>();
    readonly List<Item> leaving = new List<Item>();
    Item opened;
    bool shown;
    GameObject clickBlocker;

    int MaxSlots => Mathf.Max(1, GameManager.Instance.economy.maxBookmarks);

    void Awake()
    {
        Instance = this;
        CreateClickBlocker();
    }

    void Start()
    {
        Rebuild();
    }

    void OnDestroy()
    {
        foreach (Item it in items) KillTweens(it);
        foreach (Item it in leaving) KillTweens(it);
        if (Instance == this) Instance = null;
    }

    // ---------- API ----------

    // true mientras algún marcapáginas comprado va volando a su sitio
    public bool IsAnyFlying => items.Exists(it => it.flying);

    // Coloca un marcapáginas recién comprado en el siguiente hueco, volando desde una posición del mundo.
    // Hay que llamarlo después de añadirlo a RunState.bookmarks. Con 'fromRope' la borla sigue como estaba en la tienda.
    public void Add(BookmarkDefinition definition, Vector3 fromPosition, Quaternion fromRotation, float fromScale, TasselRope fromRope = null)
    {
        Item it = Create(definition, BookmarkPlay.IsCopyAt(GameManager.Instance.run.bookmarks.Count - 1));
        it.hidden = 0f;
        it.flying = true;
        it.flight = 0f;
        it.open = OutPhase;   // al terminar el vuelo está fuera, apoyado en el borde: desde ahí se mete
        it.fromPosition = transform.InverseTransformPoint(fromPosition);
        it.fromRotation = Quaternion.Inverse(transform.rotation) * fromRotation;
        it.fromScale = fromScale / transform.lossyScale.x;
        it.view.gameObject.SetActive(true);

        it.buyTween = DOTween.Sequence()
            .Append(DOTween.To(() => it.flight, v => it.flight = v, 1f, flyDuration).SetEase(Ease.InOutSine))
            .Append(DOTween.To(() => it.open, v => it.open = v, 0f, insertDuration).SetEase(Ease.InOutSine))
            .OnComplete(() => it.flying = false);

        Layout(true, it);
        Apply(it);
        if (fromRope != null && it.view.TryGetComponent(out TasselRope rope)) rope.CopyFrom(fromRope);
    }

    // Uno conseguido sin comprarlo (Senbazuru, Sobrado): vuela desde el centro de la pantalla
    public void AddFromScreen(BookmarkDefinition definition)
    {
        Camera cam = Camera.main;
        Transform c = cam.transform;
        Add(definition, cam.ViewportToWorldPoint(new Vector3(0.5f, 0.35f, openDistance)), Quaternion.LookRotation(-c.forward, c.up), openScale);
    }

    // El que está sacado del todo y el punto de su borde de abajo. Lo usa BookmarkUI para los botones Usar y Vender
    public bool TryGetOpened(out string id, out Vector3 bottom)
    {
        bool ready = opened != null && opened.open > 0.95f;
        id = ready ? opened.id : null;
        bottom = ready ? opened.view.transform.position : Vector3.zero;
        return ready;
    }

    // Para el glosario, que saca los suyos al mismo sitio: con uno sacado, los clicks no llegan a los botones que tapa
    public bool BlockClicks { get; set; }
    public float OpenDuration => openDuration;

    // Lleva un marcapáginas desde donde está ('t' = 0) hasta el sitio del sacado, delante de la cámara ('t' = 1)
    public void PlaceInFront(Transform bookmark, float height, Vector3 outOfPage, float t)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        float unit = transform.lossyScale.x;
        Vector3 from = bookmark.position, to = FrontPosition(cam, height);
        bookmark.position = Bezier(from, from + outOfPage * (arcHeight * unit), to, to, t);
        bookmark.rotation = Quaternion.Slerp(bookmark.rotation, FrontRotation(cam), t);
        bookmark.localScale = Vector3.Lerp(bookmark.localScale, Vector3.one * (openScale * unit / bookmark.parent.lossyScale.x), t);
    }

    // Quita un marcapáginas de la partida (al usarlo o venderlo). Si hay dos iguales (Tanuki), el que está sacado o, si no, la copia. Los de su derecha ocupan su hueco y el último queda libre.
    public bool Remove(string id, out bool wasCopy)
    {
        wasCopy = false;
        int index = opened != null && opened.id == id ? items.IndexOf(opened) : items.FindLastIndex(i => i.id == id);
        if (index < 0) return false;

        Item it = items[index];
        List<string> owned = GameManager.Instance.run.bookmarks;
        wasCopy = BookmarkPlay.IsCopyAt(index);
        if (index < owned.Count && owned[index] == id) owned.RemoveAt(index);
        else owned.Remove(id);
        items.RemoveAt(index);
        if (opened == it) opened = null;

        KillTweens(it);
        leaving.Add(it);
        Sequence s = DOTween.Sequence();
        if (it.open < OutPhase)
            s.Append(DOTween.To(() => it.open, v => it.open = v, OutPhase, insertDuration).SetEase(Ease.InOutSine));
        s.Append(DOTween.To(() => it.vanish, v => it.vanish = v, 1f, 0.25f).SetEase(Ease.InBack));
        s.OnComplete(() =>
        {
            leaving.Remove(it);
            Destroy(it.view.gameObject);
        });
        it.buyTween = s;

        Layout(true, null);
        return true;
    }

    // ---------- Contenido y huecos ----------

    Item Create(BookmarkDefinition definition, bool isCopy)
    {
        PlayerProgress.MarkBookmarkObtained(definition.id);   // aquí pasan todos: comprados, regalados y los de una partida cargada

        BookmarkView view = Instantiate(bookmarkPrefab, transform);
        view.name = "Comodin_" + definition.id;
        view.Show(definition, isCopy && BookmarkPlay.IsCursedCopy(definition.id) ? BookmarkPlay.CopyDisadvantage : "");

        var it = new Item { id = definition.id, view = view, height = 2.4f };
        if (view.TryGetLocalBounds(out Bounds b))
        {
            it.collider = view.gameObject.AddComponent<BoxCollider>();
            it.collider.center = b.center;
            it.collider.size = b.size;
            it.height = b.max.y;
        }
        items.Add(it);
        return it;
    }

    // Deja los marcapáginas como en RunState, sin animación (al cargar la escena o al reiniciar la partida)
    void Rebuild()
    {
        foreach (Item it in items)
        {
            KillTweens(it);
            Destroy(it.view.gameObject);
        }
        items.Clear();
        opened = null;
        shown = false;

        List<string> owned = GameManager.Instance.run.bookmarks;
        for (int i = 0; i < owned.Count; i++)
        {
            BookmarkDefinition b = BookmarkCatalog.Get(owned[i]);
            if (b != null) Create(b, BookmarkPlay.IsCopyAt(i)).view.gameObject.SetActive(false);
        }
        Layout(false, null);
    }

    bool MatchesRun()
    {
        List<string> owned = GameManager.Instance.run.bookmarks;
        if (owned.Count != items.Count) return false;
        for (int i = 0; i < items.Count; i++)
            if (items[i].id != owned[i]) return false;
        return true;
    }

    // Reparte los huecos en orden de compra. 'instant' es uno nuevo, que ya vuela directo a su hueco.
    void Layout(bool animate, Item instant)
    {
        int slots = Mathf.Max(MaxSlots, items.Count);
        float spacing = slots > 1 ? Mathf.Min(slotSpacing, rowWidth / (slots - 1)) : slotSpacing;
        float scale = storedScale * Mathf.Min(1f, spacing / slotSpacing);

        for (int i = 0; i < items.Count; i++)
        {
            Item it = items[i];
            float x = spacing * i;
            it.shiftTween?.Kill();
            if (!animate || it == instant)
            {
                it.x = x;
                it.scale = scale;
                continue;
            }
            float fromX = it.x, fromScale = it.scale;
            it.shiftTween = DOVirtual.Float(0f, 1f, shiftDuration, v =>
            {
                it.x = Mathf.Lerp(fromX, x, v);
                it.scale = Mathf.Lerp(fromScale, scale, v);
            }).SetEase(Ease.InOutSine);
        }
    }

    // ---------- Ratón ----------

    void Update()
    {
        UpdateShown();
        // Al acabar la partida se pierden todos: primero se meten en el libro y, cuando ya no se ven, se quitan
        bool hiding = GameManager.Instance.isGameOver && items.Exists(it => it.hidden < 1f);
        if (!hiding && !MatchesRun()) Rebuild();

        AnimatorController book = AnimatorController.Instance;
        bool canUse = shown && !BookmarkPlay.Busy && (book == null || !book.IsTurningPages);
        Camera cam = Camera.main;
        Item over = canUse && cam != null ? ItemUnderMouse(cam.ScreenPointToRay(Input.mousePosition)) : null;

        if (!canUse) Open(null);
        else if (Input.GetMouseButtonDown(0) && !IsOnButtons()) Open(over);   // otro lo cambia; fuera de ellos vuelve a su sitio

        StartOpening();

        foreach (Item it in items) SetHover(it, it == over && it != opened);

        // Con uno sacado, los clicks no llegan a los botones que tapa (p. ej. las respuestas).
        // Se quita al soltar el botón, para que el click que lo guarda tampoco pulse nada.
        if (opened != null || BlockClicks) clickBlocker.SetActive(true);
        else if (clickBlocker.activeSelf && !Input.GetMouseButton(0) && !Input.GetMouseButtonUp(0)) clickBlocker.SetActive(false);
    }

    static bool IsOnButtons() => BookmarkUI.Instance != null && BookmarkUI.Instance.IsPointerOnButtons(Input.mousePosition);

    // Solo se ven con la partida en curso y las hojas ya pasadas a la izquierda.
    // Al volver una hoja atrás se quedan: van por debajo de la que se levanta
    void UpdateShown()
    {
        AnimatorController book = AnimatorController.Instance;
        bool show = !GameManager.Instance.isGameOver && (book == null || !book.IsTurningManyPages);
        if (show == shown) return;
        shown = show;

        foreach (Item it in items)
        {
            it.hiddenTween?.Kill();
            if (show) it.view.gameObject.SetActive(true);
            it.hiddenTween = DOTween.To(() => it.hidden, v => it.hidden = v, show ? 0f : 1f, insertDuration)
                .SetEase(Ease.InOutSine)
                .OnComplete(() => { if (!show) it.view.gameObject.SetActive(false); });
        }
    }

    void Open(Item target)
    {
        if (target == opened) return;
        Item previous = opened;
        opened = target;
        if (previous != null)
        {
            previous.opening = false;
            TweenOpen(previous, 0f);
        }
    }

    // Todos se sacan al mismo sitio: el nuevo espera a que el anterior haya vuelto al borde del libro, así no se tapan
    void StartOpening()
    {
        if (opened == null || opened.opening) return;
        foreach (Item it in items)
            if (it != opened && it.open > OutPhase && !it.flying) return;
        foreach (Item it in leaving)
            if (it.open > OutPhase) return;

        opened.opening = true;
        TweenOpen(opened, 1f);
    }

    void TweenOpen(Item it, float to)
    {
        it.openTween?.Kill();
        it.openTween = DOTween.To(() => it.open, v => it.open = v, to, openDuration).SetEase(Ease.InOutSine);
    }

    void SetHover(Item it, bool on)
    {
        if (it.hoverOn == on) return;
        it.hoverOn = on;
        it.hoverTween?.Kill();
        it.hoverTween = DOTween.To(() => it.hover, v => it.hover = v, on ? 1f : 0f, hoverDuration).SetEase(Ease.OutQuad);
    }

    Item ItemUnderMouse(Ray ray)
    {
        Item best = null;
        float bestDistance = float.MaxValue;
        foreach (Item it in items)
        {
            if (it.flying || it.collider == null || !it.view.gameObject.activeInHierarchy) continue;
            if (!it.collider.Raycast(ray, out RaycastHit hit, 1000f) || hit.distance >= bestDistance) continue;
            // La parte que está bajo la página no cuenta
            if (it.open < OutPhase && it.view.transform.InverseTransformPoint(hit.point).y < visibleFromY) continue;
            best = it;
            bestDistance = hit.distance;
        }
        return best;
    }

    // Imagen transparente a pantalla completa que se queda con los clicks de la interfaz
    void CreateClickBlocker()
    {
        clickBlocker = new GameObject("BloqueoClicks", typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
        clickBlocker.transform.SetParent(transform, false);
        Canvas canvas = clickBlocker.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        clickBlocker.GetComponent<Image>().color = Color.clear;
        clickBlocker.SetActive(false);
    }

    // ---------- Posiciones ----------

    void LateUpdate()
    {
        foreach (Item it in items) Apply(it);
        foreach (Item it in leaving) Apply(it);
    }

    void Apply(Item it)
    {
        Pose p = OpenPose(it);
        if (it.flight < 1f)
        {
            Vector3 up = Vector3.back * arcHeight;   // hacia fuera del libro
            p.position = Bezier(it.fromPosition, it.fromPosition + up, p.position + up, p.position, it.flight);
            p.rotation = Quaternion.Slerp(it.fromRotation, p.rotation, it.flight);
            p.scale = Mathf.Lerp(it.fromScale, p.scale, it.flight);
            p.thickness = Mathf.Lerp(1f, p.thickness, it.flight);
        }
        Transform tr = it.view.transform;
        tr.localPosition = p.position;
        tr.localRotation = p.rotation;
        tr.localScale = new Vector3(1f, 1f, p.thickness) * (p.scale * (1f - it.vanish));
    }

    // Posición según lo abierto que esté: primero sale del libro deslizándose por el borde, cada vez más inclinado,
    // y después va hasta su sitio delante de la cámara, girado hacia ella
    Pose OpenPose(Item it)
    {
        float stored = it.scale * Mathf.Lerp(1f, hoverScale, it.hover);
        float inside = -Mathf.Lerp(visibleFromY, it.height + 0.6f, it.hidden) * stored;
        float slide = Mathf.Clamp01(it.open / OutPhase);

        float angle = entryAngle * slide;
        Vector3 along = Quaternion.AngleAxis(-angle, Vector3.right) * Vector3.up;
        var p = new Pose
        {
            position = new Vector3(it.x, 0f, 0f) + along * Mathf.Lerp(inside, OutGap, slide),
            rotation = Quaternion.AngleAxis(-angle, Vector3.right) * FaceOut,
            scale = stored,
            thickness = storedThickness
        };
        if (it.open <= OutPhase) return p;

        float t = (it.open - OutPhase) / (1f - OutPhase);
        Pose end = FrontPose(it);
        p.position = Bezier(p.position, p.position + Vector3.back * arcHeight, end.position, end.position, t);
        p.rotation = Quaternion.Slerp(p.rotation, end.rotation, t);
        p.scale = Mathf.Lerp(stored, openScale, t);
        p.thickness = Mathf.Lerp(storedThickness, 1f, t);
        return p;
    }

    // Sitio del sacado: centrado en 'openScreenPosition' y paralelo a la pantalla, para leerlo sin deformación
    Pose FrontPose(Item it)
    {
        var p = new Pose { position = new Vector3(it.x, 0f, 0f), rotation = FaceOut };
        Camera cam = Camera.main;
        if (cam == null) return p;

        p.position = transform.InverseTransformPoint(FrontPosition(cam, it.height));
        p.rotation = Quaternion.Inverse(transform.rotation) * FrontRotation(cam);
        return p;
    }

    // En el mundo. La posición es la del borde de abajo del marcapáginas
    Vector3 FrontPosition(Camera cam, float height)
    {
        Vector3 center = cam.ViewportToWorldPoint(new Vector3(openScreenPosition.x, openScreenPosition.y, openDistance));
        return center - cam.transform.up * (height * openScale * transform.lossyScale.x * 0.5f);
    }

    static Quaternion FrontRotation(Camera cam) => Quaternion.LookRotation(-cam.transform.forward, cam.transform.up);

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
    }

    static void KillTweens(Item it)
    {
        it.buyTween?.Kill();
        it.openTween?.Kill();
        it.hoverTween?.Kill();
        it.hiddenTween?.Kill();
        it.shiftTween?.Kill();
    }
}
