using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// El apartado Marcapáginas del glosario. Lo abre y lo cierra GlossaryPage.
// Los de la rareza elegida arriba, repartidos entre las dos páginas. Son los mismos modelos 3D que en la partida. Los que aún no se
// han conseguido (PlayerProgress.IsBookmarkObtained) llevan un ? y lo que hace falta para tenerlos.
// Los que no caben siguen en otra hoja, con las flechas de abajo, como en Vocabulario.
// Con un click se ponen delante de la cámara, en el mismo sitio que los de la partida (BookmarkInventory.PlaceInFront). Un click en
// otro lo cambia y un click fuera lo devuelve a la página.
public class BookmarksPage : MonoBehaviour
{
    [Tooltip("Lo de Marcapáginas en cada página, la izquierda y la derecha. Los modelos se crean dentro")]
    [SerializeField] private Transform[] pages;
    [Tooltip("Un botón por rareza, en el orden de BookmarkRarity")]
    [SerializeField] private Button[] tabs;
    [SerializeField] private TMP_Text counter;
    [SerializeField] private string counterFormat = "{0}/{1} conseguidos";
    [Tooltip("Las flechas y el número de hoja solo se ven si la rareza no cabe en las dos páginas")]
    [SerializeField] private Button previous;
    [SerializeField] private Button next;
    [SerializeField] private TMP_Text sheetNumber;
    [SerializeField] private BookmarkView bookmarkPrefab;

    [Header("Sitio de los modelos")]
    [SerializeField] private float scale = 0.3f;
    [SerializeField] private float columnStep = 0.42f;
    [SerializeField] private int columns = 3;
    [Tooltip("Altura en la página del borde de abajo de cada fila")]
    [SerializeField] private float[] rowHeights = { 0f, -0.745f };
    [Tooltip("Cuánto se separan del papel, para que no lo atraviesen")]
    [SerializeField] private float lift = 0.028f;

    [Header("Animaciones (DOTween)")]
    [SerializeField] private float hoverScale = 1.1f;
    [SerializeField] private float hoverDuration = 0.15f;
    [Tooltip("Lo que tarda cada uno en aparecer al cambiar de rareza, y el retraso con el siguiente")]
    [SerializeField] private float appearDuration = 0.25f;
    [SerializeField] private float appearDelay = 0.03f;

    [Header("Colores")]
    [SerializeField] private Color inkColor = new Color(0.11f, 0.153f, 0.2f);
    [SerializeField] private Color selectedColor = new Color(0.153f, 0.42f, 0.62f);

    // El siguiente no sale hasta que al anterior le queda menos de esto para llegar a la página: van al mismo sitio
    const float AlmostBack = 0.45f;

    class Item
    {
        public BookmarkView view;
        public BoxCollider collider;
        public Vector3 place;       // en la página
        public float height;        // alto del modelo en su espacio local
        public float appear = 1f;   // 0 no se ve, 1 en su sitio
        public float hover;         // 0 normal, 1 con el ratón encima
        public float open;          // 0 en la página, 1 delante de la cámara
        public bool hoverOn, opening;
        public Tween appearTween, hoverTween, openTween;
    }

    // El modelo mira hacia su +Z: se gira para que mire hacia fuera de la página
    static readonly Quaternion FaceOut = Quaternion.Euler(0f, 180f, 0f);

    private readonly List<Item> items = new List<Item>();
    private Item opened;
    private List<BookmarkDefinition> all = new List<BookmarkDefinition>();   // los de la rareza elegida
    private int sheet;

    private int SheetSize => columns * pages.Length * rowHeights.Length;
    private int SheetCount => Mathf.Max(1, Mathf.CeilToInt((float)all.Count / SheetSize));

    void Awake()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            int rarity = i;
            tabs[i].onClick.AddListener(() => ShowRarity((BookmarkRarity)rarity, true));
        }
        previous.onClick.AddListener(() => Turn(-1));
        next.onClick.AddListener(() => Turn(1));
    }

    // Al abrir ya están puestos, para que vayan impresos en la hoja que gira
    public void Open()
    {
        foreach (Transform page in pages) page.gameObject.SetActive(true);
        ShowRarity(BookmarkRarity.Common, false);
    }

    public void Close()
    {
        Clear();
        foreach (Transform page in pages) page.gameObject.SetActive(false);
    }

    void OnDisable() => Clear();

    void Clear()
    {
        foreach (Item it in items)
        {
            it.appearTween?.Kill();
            it.hoverTween?.Kill();
            it.openTween?.Kill();
            if (it.view != null) Destroy(it.view.gameObject);
        }
        items.Clear();
        opened = null;
        BlockClicks(false);
    }

    void ShowRarity(BookmarkRarity rarity, bool animate)
    {
        for (int i = 0; i < tabs.Length; i++) Paint(tabs[i], i == (int)rarity ? selectedColor : inkColor);
        all = BookmarkCatalog.All.Where(b => b.rarity == rarity).ToList();
        counter.text = string.Format(counterFormat, all.Count(b => PlayerProgress.IsBookmarkObtained(b.id)), all.Count);
        ShowSheet(0, animate);
    }

    // Pasa la hoja y pone los siguientes o los anteriores
    void Turn(int step)
    {
        int target = sheet + step;
        if (AnimatorController.Instance.IsTurningPages || target < 0 || target >= SheetCount) return;
        if (step > 0) AnimatorController.Instance.NextRound(TipoDePagina.Blanca, TipoDePagina.Blanca, () => ShowSheet(target, false));
        else AnimatorController.Instance.PreviousPage(TipoDePagina.Blanca, TipoDePagina.Blanca, () => ShowSheet(target, false));
    }

    void ShowSheet(int index, bool animate)
    {
        sheet = index;
        Clear();
        previous.gameObject.SetActive(sheet > 0);
        next.gameObject.SetActive(sheet < SheetCount - 1);
        sheetNumber.text = SheetCount > 1 ? (sheet + 1) + "/" + SheetCount : "";

        // Cada fila va de lado a lado del cuaderno: primero la página izquierda, luego la derecha y después la fila de abajo
        List<BookmarkDefinition> shown = all.Skip(sheet * SheetSize).Take(SheetSize).ToList();
        for (int i = 0; i < shown.Count; i++)
        {
            int row = i / (columns * pages.Length), column = i % columns, page = i / columns % pages.Length;
            Add(pages[page], shown[i], new Vector3((column - (columns - 1) / 2f) * columnStep, rowHeights[row], -lift));
        }

        for (int i = 0; animate && i < items.Count; i++)
        {
            Item it = items[i];
            it.appear = 0f;
            it.appearTween = DOTween.To(() => it.appear, v => it.appear = v, 1f, appearDuration).SetEase(Ease.OutBack).SetDelay(i * appearDelay);
        }
        foreach (Item it in items) Apply(it);
    }

    void Add(Transform page, BookmarkDefinition bookmark, Vector3 place)
    {
        BookmarkView view = Instantiate(bookmarkPrefab, page);
        view.name = "Marcapaginas_" + bookmark.id;
        if (PlayerProgress.IsBookmarkObtained(bookmark.id)) view.Show(bookmark);
        else view.ShowUnknown(bookmark, BookmarkCatalog.IsLocked(bookmark) ? bookmark.unlockHint : "");

        // En la capa de los Canvas: así salen en la foto de la página mientras gira la hoja
        foreach (Transform t in view.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = page.gameObject.layer;

        var it = new Item { view = view, place = place, collider = view.gameObject.AddComponent<BoxCollider>() };
        if (view.TryGetLocalBounds(out Bounds b))
        {
            it.collider.center = b.center;
            it.collider.size = b.size;
            it.height = b.max.y;
        }
        items.Add(it);
    }

    // ---------- Ratón ----------

    void Update()
    {
        if (items.Count == 0) return;
        Camera cam = Camera.main;
        bool canUse = cam != null && !AnimatorController.Instance.IsTurningPages;
        Item over = canUse ? ItemUnderMouse(cam.ScreenPointToRay(Input.mousePosition)) : null;

        if (!canUse) SetOpened(null);
        else if (Input.GetMouseButtonDown(0)) SetOpened(over);

        if (opened != null && !opened.opening && !items.Exists(it => it != opened && it.open > AlmostBack))
        {
            opened.opening = true;
            TweenOpen(opened, 1f);
        }
        foreach (Item it in items) SetHover(it, it == over && it != opened);
        BlockClicks(opened != null);
    }

    static void BlockClicks(bool block)
    {
        if (BookmarkInventory.Instance != null) BookmarkInventory.Instance.BlockClicks = block;
    }

    void SetOpened(Item target)
    {
        if (target == opened) return;
        if (opened != null)
        {
            opened.opening = false;
            TweenOpen(opened, 0f);
        }
        opened = target;
    }

    static void TweenOpen(Item it, float to)
    {
        it.openTween?.Kill();
        it.openTween = DOTween.To(() => it.open, v => it.open = v, to, BookmarkInventory.Instance.OpenDuration).SetEase(Ease.InOutSine);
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
            if (!it.collider.Raycast(ray, out RaycastHit hit, 1000f) || hit.distance >= bestDistance) continue;
            best = it;
            bestDistance = hit.distance;
        }
        return best;
    }

    // ---------- Posiciones ----------

    void LateUpdate()
    {
        foreach (Item it in items) Apply(it);
    }

    void Apply(Item it)
    {
        // Crece desde el centro: el origen del modelo está en su borde de abajo
        float size = scale * it.appear * Mathf.Lerp(1f, hoverScale, it.hover);
        Transform tr = it.view.transform;
        tr.localPosition = it.place + Vector3.up * ((scale - size) * it.height / 2f);
        tr.localRotation = FaceOut;
        tr.localScale = Vector3.one * size;
        if (it.open > 0f) BookmarkInventory.Instance.PlaceInFront(tr, it.height, -tr.parent.forward, it.open);
    }

    // El texto de los botones es blanco, y el botón lo tiñe
    void Paint(Button button, Color color)
    {
        ColorBlock colors = button.colors;
        colors.normalColor = colors.selectedColor = color;
        colors.highlightedColor = colors.pressedColor = selectedColor;
        button.colors = colors;
    }
}
