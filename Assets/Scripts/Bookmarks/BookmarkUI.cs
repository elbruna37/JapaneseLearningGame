using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Interfaz de los marcapáginas, por encima de todo: el botón "Usar" bajo el que se ha sacado del libro, los avisos
// de lo que ha pasado y las elecciones (chuletas, preguntas...). Se crea sola; aquí solo se eligen sprites y fuente.
public class BookmarkUI : MonoBehaviour
{
    public static BookmarkUI Instance { get; private set; }

    [Header("Botón lápiz")]
    [SerializeField] private Sprite buttonSprite;
    [SerializeField] private Sprite hoverSprite;
    [SerializeField] private Sprite pressedSprite;
    [SerializeField] private Sprite disabledSprite;
    [SerializeField] private TMP_FontAsset font;
    [Tooltip("Tamaño del botón Usar, con la pantalla a 1920x1080")]
    [SerializeField] private Vector2 useButtonSize = new Vector2(250f, 74f);
    [SerializeField] private float useButtonGap = 12f;
    [Tooltip("Grosor del borde dibujado: más alto, más fino")]
    [SerializeField] private float borderPixels = 3f;

    [Header("Elecciones")]
    [Tooltip("Centro de las tarjetas respecto al de la pantalla: sobre la página izquierda, para no tapar el kana de la derecha")]
    [SerializeField] private float popupX = -400f;

    [Header("Avisos")]
    [SerializeField] private float messageTime = 2.2f;

    RectTransform root;
    Button useButton;
    TextMeshProUGUI useText;
    CanvasGroup messageGroup;
    TextMeshProUGUI messageText;
    GameObject popup;
    readonly Queue<string> messages = new Queue<string>();
    string useId;

    public bool IsPopupOpen => popup != null;

    void Awake()
    {
        Instance = this;

        var go = new GameObject("MarcapaginasUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1001;   // por encima del bloqueo de clicks de BookmarkInventory
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root = (RectTransform)go.transform;

        useButton = CreateButton(root, "Usar", useButtonSize, 40f, out useText);
        ((RectTransform)useButton.transform).pivot = new Vector2(0.5f, 1f);
        useButton.onClick.AddListener(() => { if (useId != null) BookmarkPlay.Use(useId); });
        useButton.gameObject.SetActive(false);

        Button message = CreateButton(root, "Aviso", new Vector2(1000f, 84f), 36f, out messageText);
        Destroy(message);
        message.image.raycastTarget = false;
        var rt = (RectTransform)message.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 70f);
        messageGroup = message.gameObject.AddComponent<CanvasGroup>();
        messageGroup.alpha = 0f;
        messageGroup.blocksRaycasts = false;
    }

    void OnDestroy()
    {
        messageGroup.DOKill();
        if (Instance == this) Instance = null;
    }

    // ---------- Botón Usar ----------

    void LateUpdate()
    {
        if (GameManager.Instance.isGameOver) ClosePopup();

        string id = null;
        Vector3 bottom = Vector3.zero;
        BookmarkInventory inventory = BookmarkInventory.Instance;
        if (inventory != null && !IsPopupOpen && inventory.TryGetOpened(out string opened, out bottom)
            && BookmarkEffects.Get(opened) != null && BookmarkEffects.Get(opened).IsActive)
            id = opened;

        if (id != useId)
        {
            useId = id;
            useButton.transform.DOKill();
            useButton.gameObject.SetActive(id != null);
            if (id != null)
            {
                useButton.transform.localScale = Vector3.zero;
                useButton.transform.DOScale(1f, 0.2f).SetEase(Ease.OutBack);
            }
        }
        if (id == null) return;

        bool canUse = BookmarkPlay.CanUse(id, out string why);
        useButton.interactable = canUse;
        useText.text = canUse || why == "" ? BookmarkEffects.Get(id).ButtonText : why;
        var rt = (RectTransform)useButton.transform;
        // Los motivos son más largos que "Usar"
        rt.sizeDelta = new Vector2(Mathf.Max(useButtonSize.x, useText.preferredWidth + 60f), useButtonSize.y);
        Vector2 screen = Camera.main.WorldToScreenPoint(bottom);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out Vector2 local);
        float lowest = root.rect.yMin + useButtonSize.y + 8f;
        rt.localPosition = new Vector3(local.x, Mathf.Max(lowest, local.y - useButtonGap), 0f);
    }

    // El click en el botón no guarda el marcapáginas
    public bool IsPointerOnUseButton(Vector2 mouse) =>
        useButton.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)useButton.transform, mouse, null);

    // ---------- Avisos: uno detrás de otro ----------

    public void ShowMessage(string text)
    {
        messages.Enqueue(text);
        if (messages.Count == 1) NextMessage();
    }

    void NextMessage()
    {
        messageText.text = messages.Peek();
        ((RectTransform)messageGroup.transform).sizeDelta = new Vector2(messageText.preferredWidth + 80f, 84f);
        messageGroup.DOKill();
        DOTween.Sequence().SetTarget(messageGroup)
            .Append(messageGroup.DOFade(1f, 0.2f))
            .AppendInterval(messageTime)
            .Append(messageGroup.DOFade(0f, 0.25f))
            .OnComplete(() =>
            {
                messages.Dequeue();
                if (messages.Count > 0) NextMessage();
            });
    }

    // ---------- Elecciones ----------

    // Muestra tarjetas para elegir una. 'onPick' recibe cuál (null si solo es para leer)
    public void ShowPopup(string title, string[] options, System.Action<int> onPick)
    {
        ClosePopup();

        popup = new GameObject("Eleccion", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        var rt = (RectTransform)popup.transform;
        rt.SetParent(root, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        popup.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);

        var size = new Vector2(280f, 360f);
        float step = size.x + 30f;
        // Con muchas tarjetas no cabe tan a la izquierda
        float center = Mathf.Max(popupX, options.Length * step * 0.5f - root.rect.width * 0.5f);

        TextMeshProUGUI heading = CreateText(rt, title, 64f);
        heading.rectTransform.sizeDelta = new Vector2(1400f, 100f);
        heading.rectTransform.anchoredPosition = new Vector2(center, 270f);

        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            Button card = CreateButton(rt, "Tarjeta" + i, size, 68f, out TextMeshProUGUI text);
            text.text = options[i];
            ((RectTransform)card.transform).anchoredPosition = new Vector2(center + (i - (options.Length - 1) * 0.5f) * step, 0f);
            card.onClick.AddListener(() => Pick(index, onPick));
            card.transform.localScale = Vector3.zero;
            card.transform.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetDelay(0.06f * i).SetLink(card.gameObject);
        }

        if (onPick == null)
        {
            Button close = CreateButton(rt, "Cerrar", useButtonSize, 40f, out TextMeshProUGUI closeText);
            closeText.text = "Cerrar";
            ((RectTransform)close.transform).anchoredPosition = new Vector2(center, -260f);
            close.onClick.AddListener(() => Pick(0, null));
        }

        CanvasGroup group = popup.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.DOFade(1f, 0.15f).SetLink(popup);
    }

    // Elige una tarjeta, como si se hubiera pulsado
    public void Pick(int index, System.Action<int> onPick)
    {
        ClosePopup();
        onPick?.Invoke(index);
    }

    void ClosePopup()
    {
        if (popup == null) return;
        Destroy(popup);
        popup = null;
    }

    // ---------- Piezas ----------

    Button CreateButton(Transform parent, string objectName, Vector2 size, float fontSize, out TextMeshProUGUI text)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = size;

        Image image = go.GetComponent<Image>();
        image.sprite = buttonSprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = borderPixels;

        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState { highlightedSprite = hoverSprite, pressedSprite = pressedSprite, disabledSprite = disabledSprite, selectedSprite = buttonSprite };
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        text = CreateText(rt, objectName, fontSize);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        return button;
    }

    TextMeshProUGUI CreateText(Transform parent, string content, float size)
    {
        var go = new GameObject("Texto", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = content;
        tmp.fontSize = size;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.raycastTarget = false;
        return tmp;
    }
}
