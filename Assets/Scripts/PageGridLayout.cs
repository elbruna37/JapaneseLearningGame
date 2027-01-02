using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Coloca las filas de botones (AnswerRows / PairRows) sobre la cuadrícula japonesa (genkouyoushi) de la página:
// fila i del contenedor -> fila i de casillas, cada botón visible -> una columna, y el texto escalado para llenar la casilla.
// Va en el contenedor de filas. Sustituye al HorizontalLayoutGroup de cada fila (lo desactiva).
//
// La hoja se describe por tres esquinas en coordenadas locales del Canvas (medidas en Play con la página abierta:
// el canvas no está exactamente en el plano de la hoja, así que cada casilla se coloca a la altura de la hoja).
// La cuadrícula se describe en fracciones de la hoja (0,0 = esquina de arriba a la izquierda, tal como se ve).
[ExecuteAlways]
[DisallowMultipleComponent]
public class PageGridLayout : MonoBehaviour
{
    [Header("Hoja en coordenadas locales del Canvas")]
    [SerializeField] private Vector3 pageTopLeft = new Vector3(19.1545f, 0.9632f, 0.0186f);
    [SerializeField] private Vector3 pageTopRight = new Vector3(20.5239f, 0.9632f, 0.0186f);
    [SerializeField] private Vector3 pageBottomLeft = new Vector3(19.1545f, -0.9526f, 0.0186f);
    [Tooltip("Distancia hacia la cámara por encima de la hoja, para que el texto no quede tapado por ella")]
    [SerializeField] private float liftAbovePage = 0.015f;

    [Header("Cuadrícula de la textura (fracciones de la hoja)")]
    // Medido en 'Page texture 5 columnas 10 filas.png' (724 x 1024): columnas en x = 94, 209, 323, 437, 552 px,
    // 77,5 px de ancho; líneas horizontales de 156 a 940 px desde arriba, 10 casillas de 78,4 px.
    [SerializeField] private float[] columnLeft = { 94f / 724f, 209f / 724f, 323f / 724f, 437f / 724f, 552f / 724f };
    [SerializeField] private float columnWidth = 77.5f / 724f;
    [SerializeField] private float gridTop = 156f / 1024f;
    [SerializeField] private float rowHeight = 78.4f / 1024f;
    [SerializeField] private int rowCount = 10;

    [Header("Texto")]
    [Tooltip("Parte de la casilla que pueden ocupar las letras a lo ancho")]
    [Range(0.3f, 1.2f)] [SerializeField] private float fillWidth = 0.85f;
    [Tooltip("Parte de la casilla que pueden ocupar las letras a lo alto")]
    [Range(0.3f, 1.2f)] [SerializeField] private float fillHeight = 0.85f;
    [Tooltip("Parte de la casilla que ocupa el romaji a lo alto, contando de lo alto de la 'd' a lo bajo de la 'p'")]
    [Range(0.3f, 1.2f)] [SerializeField] private float fillHeightRomaji = 0.95f;
    [Tooltip("Alto de la 'd' y bajo de la 'p' sobre la línea base, en tamaños de letra (IndieFlower: 0.76 y 0.30)")]
    [SerializeField] private float romajiAscent = 0.76f;
    [SerializeField] private float romajiDescent = 0.30f;
    [Tooltip("Alto mínimo de un kana, en tamaños de letra")]
    [SerializeField] private float kanaHeight = 0.8f;

    [Header("Palabras en vez de kana (Wide)")]
    [Tooltip("Izquierda y derecha de las filas, en fracciones de la hoja")]
    [SerializeField] private float wideLeft = 0.07f;   // después del margen de la hoja de líneas
    [SerializeField] private float wideRight = 0.965f;
    [Tooltip("Tamaño de letra de las palabras en español. IndieFlower se ve más pequeña que la de los kana: con estos dos se igualan")]
    [SerializeField] private float wideLatinSize = 0.09f;
    [Tooltip("Tamaño de letra de las palabras en kana")]
    [SerializeField] private float wideKanaSize = 0.08f;
    [Tooltip("Hueco entre palabras, en tamaños de letra. Deja sitio para la acertada, que va en negrita. Si la fila no cabe, encoge entera")]
    [SerializeField] private float wideGap = 0.6f;
    [Tooltip("Separación de los renglones de una palabra en dos líneas, en centésimas de letra (0 es la de la fuente)")]
    [SerializeField] private float wideLineSpacing = -50f;
    [Tooltip("Lo que encoge una palabra en dos líneas, para que quepan en su fila")]
    [SerializeField] private float wideTwoLines = 0.84f;
    [Tooltip("Lo que se levanta la letra del renglón, en partes del alto de la fila. El renglón es el borde de abajo")]
    [SerializeField] private float wideLift = 0.1f;
    [Tooltip("Lo que bajan los kana de la línea base, en tamaños de letra")]
    [SerializeField] private float kanaDescent = 0.12f;

    // Los botones se reparten a lo ancho de la hoja de líneas, sin seguir las casillas, y el texto se apoya en su renglón.
    // Todas las palabras llevan el mismo tamaño de letra; las largas le quitan sitio a las cortas
    public bool Wide { get; set; }

    // Tamaño de letra original de cada texto: los niveles lo multiplican para resaltar y eso no debe deshacerse al encajar
    private readonly Dictionary<TMP_Text, float> baseFontSize = new Dictionary<TMP_Text, float>();
    private readonly Dictionary<TMP_Text, string> fittedText = new Dictionary<TMP_Text, string>();
    private readonly Dictionary<TMP_Text, float> fittedWidth = new Dictionary<TMP_Text, float>();
    private readonly Dictionary<TMP_Text, WordSize> wordSizes = new Dictionary<TMP_Text, WordSize>();

    // Una palabra de la hoja de líneas, medida en tamaños de letra
    struct WordSize
    {
        public string content;
        public float left, right, baseline;   // la línea base es la del renglón de abajo
    }

    // Columnas usadas según cuántos botones hay visibles en la fila (5 columnas): repartidos y centrados
    static readonly int[][] ColumnsFor =
    {
        new int[0],
        new[] { 2 },
        new[] { 1, 3 },
        new[] { 0, 2, 4 },
        new[] { 0, 1, 3, 4 },
        new[] { 0, 1, 2, 3, 4 },
    };

    Canvas canvas;

    void OnEnable()
    {
        canvas = GetComponentInParent<Canvas>(true);
        Apply();
    }

    void LateUpdate() => Apply();

    // Punto de la hoja (s de izquierda a derecha, r de arriba abajo) en coordenadas locales del Canvas, ya levantado
    Vector3 PagePoint(float s, float r)
    {
        Vector3 p = pageTopLeft + s * (pageTopRight - pageTopLeft) + r * (pageBottomLeft - pageTopLeft);
        p.z -= liftAbovePage; // en estos canvas el eje z local apunta hacia dentro de la hoja
        return p;
    }

    float PageWidth => (pageTopRight - pageTopLeft).magnitude;
    float PageHeight => (pageBottomLeft - pageTopLeft).magnitude;

    Vector3 CanvasToLocal(Transform target, Vector3 canvasLocal) =>
        target.InverseTransformPoint(canvas.transform.TransformPoint(canvasLocal));

    public void Apply()
    {
        if (canvas == null) canvas = GetComponentInParent<Canvas>(true);
        if (canvas == null || columnLeft == null || columnLeft.Length == 0) return;

        int columns = columnLeft.Length;
        float cellW = columnWidth * PageWidth;
        float cellH = rowHeight * PageHeight;
        float gridLeft = columnLeft[0];
        float gridRight = columnLeft[columns - 1] + columnWidth;

        for (int r = 0; r < transform.childCount && r < rowCount; r++)
        {
            RectTransform row = transform.GetChild(r) as RectTransform;
            if (row == null) continue;

            HorizontalOrVerticalLayoutGroup layout = row.GetComponent<HorizontalOrVerticalLayoutGroup>();
            if (layout != null && layout.enabled) layout.enabled = false;

            float rowCenter = gridTop + (r + 0.5f) * rowHeight;

            // La fila ocupa la franja de la cuadrícula: PairsLevel usa su tamaño para el área de clic de cada carta
            SetRect(row, CanvasToLocal(row.parent, PagePoint((gridLeft + gridRight) / 2f, rowCenter)),
                new Vector2((gridRight - gridLeft) * PageWidth, cellH));

            // Botones visibles, en orden, repartidos por las columnas
            List<RectTransform> shown = new List<RectTransform>();
            List<RectTransform> hidden = new List<RectTransform>();
            foreach (Transform child in row)
            {
                if (!(child is RectTransform rt)) continue;
                (child.gameObject.activeSelf ? shown : hidden).Add(rt);
            }

            int[] cols = shown.Count <= 5 && columns == 5 ? ColumnsFor[shown.Count] : null;
            if (Wide)
            {
                PlaceWords(shown, rowCenter, cellH);
            }
            else if (shown.Count > columns)
            {
                // Más opciones que columnas (marcapáginas): a partes iguales por todo el ancho, sin seguir las casillas
                float slot = (gridRight - gridLeft) / shown.Count;
                for (int i = 0; i < shown.Count; i++)
                    PlaceButton(shown[i], gridLeft + (i + 0.5f) * slot, rowCenter, Mathf.Min(cellW, slot * PageWidth), cellH);
            }
            else
                for (int i = 0; i < shown.Count; i++)
                    PlaceButton(shown[i], ColumnCenter(cols != null ? cols[i] : i), rowCenter, cellW, cellH);

            // Los escondidos también se dejan en una casilla, por si se activan antes del siguiente LateUpdate
            for (int i = 0; i < hidden.Count; i++)
                PlaceButton(hidden[i], ColumnCenter(Mathf.Min(shown.Count + i, columns - 1)), rowCenter, cellW, cellH);
        }
    }

    float ColumnCenter(int column) => columnLeft[column] + columnWidth / 2f;

    void PlaceButton(RectTransform button, float colCenter, float rowCenter, float cellW, float cellH)
    {
        SetRect(button, CanvasToLocal(button.parent, PagePoint(colCenter, rowCenter)), new Vector2(cellW, cellH));

        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null) FitText(text, cellW, cellH);
    }

    void PlaceWords(List<RectTransform> buttons, float rowCenter, float cellH)
    {
        if (buttons.Count == 0) return;
        float room = (wideRight - wideLeft) * PageWidth;
        var texts = new TMP_Text[buttons.Count];
        var words = new WordSize[buttons.Count];
        var sizes = new float[buttons.Count];
        var slots = new float[buttons.Count];   // primero, lo que necesita cada una
        float total = 0f;
        for (int i = 0; i < buttons.Count; i++)
        {
            texts[i] = buttons[i].GetComponentInChildren<TMP_Text>(true);
            if (texts[i] == null) continue;
            words[i] = MeasureWord(texts[i]);
            sizes[i] = IsLatin(words[i].content) ? wideLatinSize : wideKanaSize;
            if (words[i].content.Contains("\n")) sizes[i] *= wideTwoLines;
            slots[i] = (words[i].right - words[i].left + wideGap) * sizes[i];
            total += slots[i];
        }
        float fit = Mathf.Min(1f, room / Mathf.Max(total, 0.0001f));
        for (int i = 0; i < slots.Length; i++) slots[i] *= fit;
        ShareRoom(slots, room);

        float x = wideLeft * PageWidth;
        for (int i = 0; i < buttons.Count; i++)
        {
            SetRect(buttons[i], CanvasToLocal(buttons[i].parent, PagePoint((x + slots[i] / 2f) / PageWidth, rowCenter)), new Vector2(slots[i], cellH));
            x += slots[i];
            if (texts[i] != null) FitWord(texts[i], words[i], sizes[i] * fit, slots[i], cellH);
        }
    }

    // A partes iguales, salvo las que necesitan más: esas se llevan lo suyo y el resto se reparte entre las demás
    static void ShareRoom(float[] slots, float room)
    {
        var done = new bool[slots.Length];
        int left = slots.Length;
        bool again = true;
        while (again && left > 0)
        {
            again = false;
            float share = room / left;
            for (int i = 0; i < slots.Length; i++)
            {
                if (done[i] || slots[i] <= share) continue;
                done[i] = again = true;
                room -= slots[i];
                left--;
            }
        }
        for (int i = 0; i < slots.Length; i++)
            if (!done[i]) slots[i] = room / left;
    }

    WordSize MeasureWord(TMP_Text text)
    {
        PrepareText(text);
        string content = text.text ?? "";
        if (wordSizes.TryGetValue(text, out WordSize word) && word.content == content) return word;

        word = new WordSize { content = content };
        if (content != "" && text.fontSize > 0f)
        {
            if (text.lineSpacing != wideLineSpacing) text.lineSpacing = wideLineSpacing;
            text.ForceMeshUpdate();
            word.left = float.MaxValue;
            word.right = float.MinValue;
            for (int i = 0; i < text.textInfo.characterCount; i++)
            {
                TMP_CharacterInfo ci = text.textInfo.characterInfo[i];
                if (char.IsWhiteSpace(ci.character)) continue;
                word.left = Mathf.Min(word.left, ci.origin / text.fontSize);
                word.right = Mathf.Max(word.right, ci.xAdvance / text.fontSize);
                word.baseline = ci.baseLine / text.fontSize;
            }
            if (word.left > word.right) word.left = word.right = 0f;
        }
        wordSizes[text] = word;
        return word;
    }

    void FitWord(TMP_Text text, WordSize word, float size, float slot, float cellH)
    {
        float baseSize = BaseSize(text);
        if (word.content == "" || baseSize <= 0f) return;
        if (fittedText.TryGetValue(text, out string last) && last == word.content && Mathf.Approximately(fittedWidth[text], slot)) return;

        float scale = size / baseSize;
        text.rectTransform.localScale = new Vector3(scale, scale, 1f);
        float bottom = word.baseline - (IsLatin(word.content) ? 0f : kanaDescent);
        text.rectTransform.anchoredPosition = new Vector2(-(word.left + word.right) / 2f * size, cellH * (wideLift - 0.5f) - bottom * size);
        fittedText[text] = word.content;
        fittedWidth[text] = slot;
    }

    static void SetRect(RectTransform rt, Vector3 localPosition, Vector2 size)
    {
        Vector2 half = new Vector2(0.5f, 0.5f);
        if (rt.anchorMin != half) rt.anchorMin = half;
        if (rt.anchorMax != half) rt.anchorMax = half;
        if (rt.pivot != half) rt.pivot = half;
        if (rt.sizeDelta != size) rt.sizeDelta = size;
        if (rt.localScale != Vector3.one) rt.localScale = Vector3.one;
        if (rt.localRotation != Quaternion.identity) rt.localRotation = Quaternion.identity;
        if ((rt.localPosition - localPosition).sqrMagnitude > 1e-12f) rt.localPosition = localPosition;
    }

    static void PrepareText(TMP_Text text)
    {
        RectTransform rt = text.rectTransform;
        if (rt.anchorMin != Vector2.zero) rt.anchorMin = Vector2.zero;
        if (rt.anchorMax != Vector2.one) rt.anchorMax = Vector2.one;
        if (rt.pivot != new Vector2(0.5f, 0.5f)) rt.pivot = new Vector2(0.5f, 0.5f);
        // Mismo tamaño que la casilla; la posición la decide el centrado de las letras (abajo)
        if (rt.sizeDelta != Vector2.zero) rt.sizeDelta = Vector2.zero;
        if (rt.localPosition.z != 0f) rt.localPosition = new Vector3(rt.localPosition.x, rt.localPosition.y, 0f);
        if (rt.localRotation != Quaternion.identity) rt.localRotation = Quaternion.identity;

        if (text.alignment != TextAlignmentOptions.Center) text.alignment = TextAlignmentOptions.Center;
        if (text.textWrappingMode != TextWrappingModes.NoWrap) text.textWrappingMode = TextWrappingModes.NoWrap;
        if (text.enableAutoSizing) text.enableAutoSizing = false;
        if (text.overflowMode != TextOverflowModes.Overflow) text.overflowMode = TextOverflowModes.Overflow;
        if (text.margin != Vector4.zero) text.margin = Vector4.zero;
        // El clic lo recibe la imagen del botón, que mide justo una casilla
        if (Application.isPlaying && text.raycastTarget) text.raycastTarget = false;
    }

    float BaseSize(TMP_Text text)
    {
        if (!baseFontSize.TryGetValue(text, out float baseSize) || baseSize <= 0f)
        {
            baseSize = text.fontSize;
            baseFontSize[text] = baseSize;
        }
        return baseSize;
    }

    void FitText(TMP_Text text, float cellW, float cellH)
    {
        PrepareText(text);
        RectTransform rt = text.rectTransform;
        float baseSize = BaseSize(text);

        string content = text.text;
        if (string.IsNullOrEmpty(content) || baseSize <= 0f || text.fontSize <= 0f) return;
        if (fittedText.TryGetValue(text, out string last) && last == content && fittedWidth[text] == cellW) return;

        // Caja de las letras de verdad (no la de la línea, que en IndieFlower es casi el triple de alta que una 'a'),
        // contando también las que aún no se ven porque se están escribiendo
        text.ForceMeshUpdate();
        TMP_TextInfo info = text.textInfo;
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        float baseline = 0f;
        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo ci = info.characterInfo[i];
            if (char.IsWhiteSpace(ci.character)) continue;
            minX = Mathf.Min(minX, ci.bottomLeft.x);
            maxX = Mathf.Max(maxX, ci.topRight.x);
            minY = Mathf.Min(minY, ci.bottomLeft.y);
            maxY = Mathf.Max(maxY, ci.topRight.y);
            baseline = ci.baseLine;
        }
        if (minX >= maxX || minY >= maxY) return;

        // Medidas con la letra original, aunque ahora esté resaltada (más grande)
        float toBase = baseSize / text.fontSize;
        float fs = text.fontSize;
        float fillH = fillHeight;

        if (IsLatin(content))
        {
            // Romaji: misma caja para todos (de lo alto de una 'd' a lo bajo de una 'p'), así "me", "ga" y "do"
            // salen del mismo tamaño y en la misma línea; solo encogen los que no caben a lo ancho ("shi", "tsu")
            minY = baseline - romajiDescent * fs;
            maxY = baseline + romajiAscent * fs;
            fillH = fillHeightRomaji;
        }
        else
        {
            // Kana: como mínimo el alto de un kana normal, para que "ソ" o "ー" no salgan más grandes que "ガ"
            float mid = (minY + maxY) * 0.5f, half = Mathf.Max(maxY - minY, kanaHeight * fs) * 0.5f;
            minY = mid - half;
            maxY = mid + half;
        }

        Vector2 size = new Vector2(maxX - minX, maxY - minY) * toBase;
        Vector2 center = new Vector2(minX + maxX, minY + maxY) * 0.5f * toBase;
        if (size.x <= 0f || size.y <= 0f) return;

        // Casillas estrechas (más opciones que columnas): todas las letras del mismo tamaño, como un romaji de dos letras
        if (cellW < columnWidth * PageWidth * 0.99f) size.x = Mathf.Max(size.x, baseSize);

        float scale = Mathf.Min(cellW * fillWidth / size.x, cellH * fillH / size.y);
        rt.localScale = new Vector3(scale, scale, 1f);
        // Centrar las letras (no la línea) en la casilla
        rt.anchoredPosition = -center * scale;
        fittedText[text] = content;
        fittedWidth[text] = cellW;
    }

    static bool IsLatin(string s)
    {
        foreach (char c in s)
            if (c > 0xFF) return false;   // con tildes y ñ, para las palabras en español
        return true;
    }
}
