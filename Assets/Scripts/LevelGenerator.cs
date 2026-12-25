using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using DG.Tweening;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;


public class LevelGenerator : MonoBehaviour, IBookmarkLevel
{

    XElement xmlDoc;

    // Imágenes de los trazos, en orden (Stroke0, Stroke1...). Si un kana necesita más trazos,
    // basta con añadir otra imagen al array en el inspector.
    public Image[] strokes;
    public Image apostrophe;
    public Image circle;

    [Header("Dibujo")]
    [SerializeField] private float strokeDrawTime = 0.25f;      // segundos que tarda cada trazo (antes ~0,33 s)
    [SerializeField] private float pauseBetweenStrokes = 0.25f; // pausa entre trazos (antes 0,3 s)

    [Header("Goma")]
    [SerializeField] private Sprite eraserSprite;       // provisional si se deja vacío
    [SerializeField] private float eraseDuration = 0.6f;
    [SerializeField] private float eraserWobble = 12f;  // vaivén vertical, en unidades del kana (mide 200)
    [SerializeField] private float eraseSoftness = 25f; // borde suave del barrido, en unidades del kana (mide 200)
    [SerializeField] private Vector2 eraserSize = new Vector2(45f, 70f);

    private RectMask2D eraseMask;
    private RectTransform eraser;



    //KanaGenerator method variables
    int kanaRandom;
    string stringKanaRandom;
    int kanaRandomAux;
    string stringKanaRandomAux;
    string nletter;

    bool needApostrophe = false;
    bool needCircle = false;
    //bool isPaintFinish = true;

    // Opciones de respuesta de la pregunta actual: depende del acto (3 o 5)
    int optionCount = 3;

    // Kanas posibles en la pregunta actual: de aquí salen el kana dibujado y sus distractores
    List<int> currentPool = new List<int>();

    // Modificador de la pregunta actual
    enum QuestionModifier { None, SimilarKana, Timer }
    QuestionModifier currentModifier = QuestionModifier.None;

    [Header("Temporizador")]
    [SerializeField] private float timerSeconds = 5f;   // tiempo para responder, desde que el kana termina de dibujarse
    [SerializeField] private TextMeshProUGUI timerText; // opcional: TextMeshPro donde se ve la cuenta atrás
    [SerializeField] private RelojDeArena hourglass;    // opcional: reloj de arena; si se deja vacío, se busca en la escena
    private Coroutine timerRoutine;

    //Answer method variables
    // Contenedor de las filas de respuestas (AnswerRows): cada hijo es una fila con sus botones.
    // Cada ronda usa la fila siguiente; al llenar la última se pasa página y se vuelve a la primera.
    public GameObject answerContainer;
    private List<string> currentOptions = new List<string>();

    [Header("Filas de respuestas")]
    [SerializeField] private float typeCharDelay = 0.05f;     // segundos entre letra y letra al escribir una respuesta
    [SerializeField] private float typeButtonPause = 0.08f;   // pausa entre una respuesta y la siguiente
    [SerializeField] private float answeredRowAlpha = 0.75f;  // opacidad de las filas ya respondidas (se apagan un 25 %)
    [SerializeField] private float highlightScale = 1.15f;    // cuánto crece la respuesta correcta al marcarla
    [SerializeField] private float rowFadeTime = 0.25f;

    private readonly List<Transform> rows = new List<Transform>();
    private int currentRowIndex = 0;
    private float baseFontSize = 0f;   // tamaño normal del texto de los botones (se lee al arrancar)
    private bool isTyping = false;     // true mientras se escriben las respuestas: no se puede responder
    private Coroutine typingRoutine;

    private bool hasAnswered = false;
    private bool isDrawing = false; // true mientras se dibuja el kana: no se puede responder
    private string correctAnswer = "";
    private int correctIndex = -1;

    // Los dos últimos kanas que han salido: el mismo puede salir 2 veces seguidas, pero no 3
    private int lastKana = -1;
    private int secondLastKana = -1;
    private int excludedKana = -1; // kana sacado de la lista en esta pregunta: tampoco sale como opción incorrecta

    // Desde el acto 2: el grupo de kana (fila) y la respuesta correcta de la pregunta anterior
    // no pueden repetirse en la siguiente. Sí pueden volver a salir más tarde en el mismo acto.
    private int lastGroup = -1;
    private string lastAnswer = null;
    private int historyAct = -1;                         // acto al que pertenece este historial
    private KanaScript historyScript = KanaScript.Hiragana;

    // Kana fallados en este acto -> preguntas que les quedan para volver a salir.
    // Un kana fallado vuelve como mucho 3 preguntas después (antes si su peso lo hace salir).
    // Si en la tercera las reglas de repetición no le dejan salir, sale en cuanto puede.
    [Header("Kanas fallados")]
    [SerializeField] private int failedReturnWithin = 3;
    private readonly Dictionary<int, int> pendingFailed = new Dictionary<int, int>();

    public class StrokeData
    {
        public Image.FillMethod fillMethod;
        public int fillOrigin;
        public bool clockwise;
    }
    // Datos del XML leídos una sola vez al arrancar, por escritura (código del kana -> datos)
    private Dictionary<KanaScript, Dictionary<int, string>> kanaLetters = new Dictionary<KanaScript, Dictionary<int, string>>();
    private Dictionary<KanaScript, Dictionary<int, List<StrokeData>>> kanaStrokes = new Dictionary<KanaScript, Dictionary<int, List<StrokeData>>>();

    // Escritura de las preguntas actuales. Se toma de LevelManager al generar cada kana.
    private KanaScript currentScript = KanaScript.Hiragana;

    void Start()
    {
        XMLloader();
        CreateEraser();
        if (hourglass == null) hourglass = FindObjectOfType<RelojDeArena>();
        HideTimer();
        CacheRows();
        ClearAllRows();
    }

    void OnEnable() => BookmarkPlay.EnterLevel(this);
    void OnDisable() => BookmarkPlay.LeaveLevel(this);

    void Update()
    {
        if (GameManager.Instance.canPaint)
        {
            answerContainer.SetActive(true);
            TutorialKanaRandom();
            UpdateAnswersUI();
            GameManager.Instance.canPaint = false;
        }

        if (GameManager.Instance.isGameOver && !GameManager.Instance.isInMenu)
        {
            StopAllCoroutines();

            ClearAllStrokes();

            answerContainer.SetActive(false);

            ResetLevelState();

            GameManager.Instance.isInMenu = true;
        }
    }

    void XMLloader()
    {
        // Se carga como TextAsset desde Resources para que funcione también en los builds
        // (la carpeta Assets/ no existe fuera del editor).
        TextAsset xmlAsset = Resources.Load<TextAsset>("XML Files/charList");

        if (xmlAsset == null)
        {
            Debug.LogError("No se encontró Resources/XML Files/charList.xml");
            return;
        }

        xmlDoc = XElement.Parse(xmlAsset.text);

        LoadScript(KanaScript.Hiragana);
        LoadScript(KanaScript.Katakana);
    }

    // Nombre del bloque del XML y de la carpeta de sprites de cada escritura
    static string XmlBlockName(KanaScript script) => script == KanaScript.Katakana ? "katakana" : "hiragana";
    static string SpriteFolder(KanaScript script) => script == KanaScript.Katakana ? "Sprites/Katakana/" : "Sprites/Hiragana/";

    // Lee un bloque (<hiragana> o <katakana>) una vez y lo guarda en los diccionarios
    void LoadScript(KanaScript script)
    {
        Dictionary<int, string> letters = new Dictionary<int, string>();
        Dictionary<int, List<StrokeData>> strokesByCod = new Dictionary<int, List<StrokeData>>();
        kanaLetters[script] = letters;
        kanaStrokes[script] = strokesByCod;

        XElement block = xmlDoc.Element(XmlBlockName(script));
        if (block == null)
        {
            Debug.LogError("charList.xml: falta el bloque <" + XmlBlockName(script) + ">");
            return;
        }

        foreach (XElement id in block.Elements("id"))
        {
            if (!int.TryParse((string)id.Attribute("cod"), out int cod))
            {
                Debug.LogError("charList.xml: hay un <id> con cod no válido: '" + (string)id.Attribute("cod") + "'");
                continue;
            }

            string letter = (string)id.Element("letter") ?? "";
            letters[cod] = letter;

            // Los kana con tenten/maru (35-59) no tienen trazos propios: usan los de su letra base
            List<XElement> strokeElements = id.Element("strokes")?.Elements("stroke").ToList();
            if (strokeElements == null || strokeElements.Count == 0)
                continue;

            List<StrokeData> data = new List<StrokeData>();
            for (int n = 0; n < strokeElements.Count; n++)
                data.Add(ParseStroke(strokeElements[n], script, letter, cod, n));

            if (data.Count > strokes.Length)
                Debug.LogError("charList.xml: '" + letter + "' tiene " + data.Count + " trazos pero solo hay " + strokes.Length + " imágenes en 'strokes'. Añade más en el inspector.");

            strokesByCod[cod] = data;
        }
    }

    // Lee un <stroke>. Si algo está mal escrito, avisa de qué kana y qué trazo es, y usa un valor por defecto.
    StrokeData ParseStroke(XElement stroke, KanaScript script, string letter, int cod, int index)
    {
        string where = "charList.xml: " + XmlBlockName(script) + " '" + letter + "' (cod " + cod + "), trazo " + index + ": ";
        StrokeData data = new StrokeData { fillMethod = Image.FillMethod.Vertical, fillOrigin = 0, clockwise = true };

        string method = (string)stroke.Element("fillMethod");
        if (!System.Enum.TryParse(method, out data.fillMethod))
        {
            Debug.LogError(where + "fillMethod '" + method + "' no válido (Horizontal, Vertical, Radial90, Radial180 o Radial360).");
            data.fillMethod = Image.FillMethod.Vertical;
        }

        string origin = (string)stroke.Element("fillOrigin");
        if (!int.TryParse(origin, out data.fillOrigin))
            Debug.LogError(where + "fillOrigin '" + origin + "' no es un número.");

        // clockwise se lee en todos los radiales (90, 180 y 360), no solo en Radial360
        bool isRadial = data.fillMethod == Image.FillMethod.Radial90
                     || data.fillMethod == Image.FillMethod.Radial180
                     || data.fillMethod == Image.FillMethod.Radial360;

        string clockwise = (string)stroke.Element("clockwise");
        if (clockwise != null)
        {
            if (!bool.TryParse(clockwise, out data.clockwise))
                Debug.LogError(where + "clockwise '" + clockwise + "' debe ser true o false.");
        }
        else if (isRadial)
        {
            Debug.LogWarning(where + "falta <clockwise> en un trazo radial; se usa true.");
        }

        return data;
    }

    //Generates a random number and checks if the corresponding kana needs an apostrophe or circle

    void TutorialKanaRandom()
    {
        // Hiragana o katakana, según el tipo de nivel elegido en el selector
        currentScript = LevelManager.Instance != null ? LevelManager.Instance.currentScript : KanaScript.Hiragana;

        // Fila de respuestas de esta ronda
        currentRowIndex = RowIndexForRound(GameManager.Instance.run.round);

        // Opciones, grupo de kana y modificador de esta pregunta según el acto
        int act = GameManager.Instance.run.act;
        ResetHistoryIfActChanged(act);

        // Si un marcapáginas ha cambiado la pregunta, la ronda es la misma y conserva sus reglas
        bool newRound = !replacingQuestion;
        replacingQuestion = false;
        if (newRound)
        {
            BookmarkPlay.BeginRound();
            easyQuestion = false;
            twoAnswers = false;
            currentModifier = GetModifierForAct(act);
            if (postponedKana >= 0 && GameManager.Instance.run.round >= postponedRound)
            {
                forcedKana = postponedKana;
                postponedKana = -1;
                BookmarkPlay.Round.blocked |= postponedBlocked;
            }
        }
        if (easyQuestion) currentModifier = QuestionModifier.None;

        optionCount = easyQuestion ? 3 : GetOptionCountForAct(act);

        // El kana se elige de la misma lista que las opciones de respuesta,
        // así siempre está entre las opciones (antes había dos listas que no coincidían).
        if (forcedKana >= 0)
        {
            kanaRandom = forcedKana;
            forcedKana = -1;
            excludedKana = -1;
            pendingFailed.Remove(kanaRandom);
            currentPool = easyQuestion ? KanaForAct(1) : act == 2 && GroupOf(kanaRandom) != VowelGroup ? ConsonantRows[GroupOf(kanaRandom)] : KanaForAct(act);
        }
        else kanaRandom = PickKana(act, out currentPool);
        correctIndex = kanaRandom;

        secondLastKana = lastKana;
        lastKana = kanaRandom;
        lastGroup = GroupOf(kanaRandom);
        lastAnswer = LetterFinder(kanaRandom.ToString());

        kanaRandomAux = kanaRandom;

        if (kanaRandom >= 35 && kanaRandom <= 54) //If the number is between 35 and 54 it corresponds to a kana with an apostrophe
        {
            needApostrophe = true;
            kanaRandom -= 35;
        }
        else if (kanaRandom >= 55 && kanaRandom <= 59) //If the number is between 55 and 59 it corresponds to a kana with an circle
        {
            needCircle = true;
            kanaRandom -= 40;
        }

        stringKanaRandom = String.Format("{0}", kanaRandom);

        nletter = LetterFinder(stringKanaRandom);

        // nletter es la letra base (p. ej. "ka") y solo sirve para cargar los sprites de los trazos.
        // La respuesta correcta sale del índice original, con tenten/maru incluido (p. ej. "ga").
        correctAnswer = LetterFinder(kanaRandomAux.ToString());

        StartCoroutine(ImageLoads(kanaRandom, nletter));
    }

    //Finds the romaji of a kana of the current script by its code (read once from charList.xml)
    string LetterFinder(string numRandom)
    {
        if (int.TryParse(numRandom, out int cod) && kanaLetters[currentScript].TryGetValue(cod, out string letter))
            return letter;

        Debug.LogError("charList.xml: no hay ningún " + XmlBlockName(currentScript) + " con cod " + numRandom);
        return "";
    }

    List<StrokeData> GetStrokeData(int cod)
    {
        if (kanaStrokes[currentScript].TryGetValue(cod, out List<StrokeData> data))
            return data;

        Debug.LogError("charList.xml: no hay datos de trazo de " + XmlBlockName(currentScript) + " para el cod " + cod);
        return new List<StrokeData>();
    }

    void ClearAllStrokes()
    {
        foreach (Image img in strokes) img.fillAmount = 0;
        apostrophe.fillAmount = 0;
        circle.fillAmount = 0;

        // Dejar la máscara y la goma listas (por si un game over cortó el borrado a medias)
        if (eraseMask != null) eraseMask.padding = Vector4.zero;
        if (eraser != null) eraser.gameObject.SetActive(false);
    }

    //loads the kana sprites (hiragana or katakana) successively and in order
    IEnumerator ImageLoads(int cod, string nLetter)
    {
        isDrawing = true;
        SetAnswersInteractable(false);

        ClearAllStrokes();

        List<StrokeData> strokeData = GetStrokeData(cod);
        int count = Mathf.Min(strokeData.Count, strokes.Length);

        // Un solo bucle para todos los trazos (antes había un bloque casi igual por cada trazo)
        for (int i = 0; i < count; i++)
        {
            Image img = strokes[i];

            img.fillMethod = strokeData[i].fillMethod;
            img.fillOrigin = strokeData[i].fillOrigin;
            img.fillClockwise = strokeData[i].clockwise;
            img.sprite = Resources.Load<Sprite>(SpriteFolder(currentScript) + nLetter + i);

            yield return FillImage(img);
            yield return new WaitForSeconds(pauseBetweenStrokes);
        }

        if (needApostrophe)
        {
            apostrophe.sprite = Resources.Load<Sprite>("Sprites/apostrophe");
            yield return FillImage(apostrophe);
            needApostrophe = false;
        }
        if (needCircle)
        {
            circle.sprite = Resources.Load<Sprite>("Sprites/circle");
            yield return FillImage(circle);
            needCircle = false;
        }

        // Kana terminado: se puede responder en cuanto acaben de escribirse las respuestas
        isDrawing = false;
        TryEnableAnswers();
    }

    // Cuando el kana está dibujado y las respuestas escritas: activar los botones y, si toca, el temporizador
    void TryEnableAnswers()
    {
        if (isDrawing || isTyping || hasAnswered)
            return;

        SetAnswersInteractable(true);
        StartTimer();
        BookmarkPlay.OptionsShown(this);
    }

    void StartTimer()
    {
        float seconds = BookmarkPlay.TimerSeconds(timerSeconds, currentModifier == QuestionModifier.Timer);
        if (seconds > 0f && timerRoutine == null)
            timerRoutine = StartCoroutine(TimerCountdown(seconds));
    }

    // =========================
    // TEMPORIZADOR
    // =========================

    IEnumerator TimerCountdown(float remaining)
    {
        // El reloj de arena se da la vuelta y, en cuanto queda de pie, empieza a contar.
        // Mientras gira ya se puede responder: ese tiempo no se descuenta.
        if (hourglass != null)
        {
            hourglass.Flip();
            while (hourglass.IsFlipping) yield return null;
            hourglass.StartSand(remaining);
        }

        if (timerText != null) timerText.gameObject.SetActive(true);

        while (remaining > 0f && !hasAnswered)
        {
            if (timerText != null) timerText.text = Mathf.CeilToInt(remaining).ToString();
            if (hourglass != null) hourglass.SetPaused(BookmarkPlay.Busy);
            if (!BookmarkPlay.Busy) remaining -= Time.deltaTime;   // en pausa mientras se elige algo de un marcapáginas
            yield return null;
        }

        HideTimer();

        if (!hasAnswered)
            OnTimeOut();
    }

    void StopTimer()
    {
        if (timerRoutine != null)
        {
            StopCoroutine(timerRoutine);
            timerRoutine = null;
        }
        HideTimer();
    }

    void HideTimer()
    {
        if (timerText != null) timerText.gameObject.SetActive(false);
        if (hourglass != null) hourglass.Finish();
    }

    // Se acaba el tiempo: cuenta como fallo y se marca cuál era la correcta
    void OnTimeOut()
    {
        if (hasAnswered) return;
        timerRoutine = null;

        Debug.Log("Tiempo agotado. Correcta: " + correctAnswer);
        ResolveQuestion();
    }

    // Rellena un trazo en strokeDrawTime segundos (por tiempo, no por frames)
    IEnumerator FillImage(Image img)
    {
        float elapsed = 0f;
        while (elapsed < strokeDrawTime)
        {
            elapsed += Time.deltaTime;
            img.fillAmount = Mathf.Clamp01(elapsed / strokeDrawTime);
            yield return null;
        }
        img.fillAmount = 1f;
    }

    // =========================
    // GOMA
    // =========================

    // Crea una máscara (RectMask2D) del tamaño del kana con todos los trazos dentro,
    // y una goma encima. Todos los trazos ocupan el mismo rectángulo, así que basta con copiar el del primero.
    void CreateEraser()
    {
        RectTransform reference = strokes[0].rectTransform;
        Transform parent = reference.parent;

        GameObject maskGO = new GameObject("EraseMask", typeof(RectTransform), typeof(RectMask2D));
        RectTransform maskRT = (RectTransform)maskGO.transform;
        maskRT.SetParent(parent, false);
        CopyRect(reference, maskRT);
        maskRT.SetSiblingIndex(reference.GetSiblingIndex());

        eraseMask = maskGO.GetComponent<RectMask2D>();

        // Meter los trazos, el tenten y el maru dentro de la máscara sin moverlos de sitio
        foreach (Image img in strokes) img.rectTransform.SetParent(maskRT, true);
        apostrophe.rectTransform.SetParent(maskRT, true);
        circle.rectTransform.SetParent(maskRT, true);

        // La goma va fuera de la máscara (si no, la recortaría) pero en el mismo espacio
        GameObject eraserGO = new GameObject("Eraser", typeof(RectTransform), typeof(Image));
        eraser = (RectTransform)eraserGO.transform;
        eraser.SetParent(parent, false);
        CopyRect(maskRT, eraser);
        eraser.sizeDelta = eraserSize;

        Image eraserImage = eraserGO.GetComponent<Image>();
        eraserImage.sprite = eraserSprite != null ? eraserSprite : CreatePlaceholderEraser();
        eraserImage.raycastTarget = false;

        eraserGO.SetActive(false);
    }

    static void CopyRect(RectTransform from, RectTransform to)
    {
        to.anchorMin = from.anchorMin;
        to.anchorMax = from.anchorMax;
        to.pivot = from.pivot;
        to.sizeDelta = from.sizeDelta;
        to.anchoredPosition3D = from.anchoredPosition3D;
        to.localRotation = from.localRotation;
        to.localScale = from.localScale;
    }

    // Goma provisional: rectángulo rosa con la base blanca y borde oscuro
    static Sprite CreatePlaceholderEraser()
    {
        const int w = 30, h = 46;
        Texture2D tex = new Texture2D(w, h);
        Color pink = new Color(0.95f, 0.55f, 0.65f), white = new Color(0.95f, 0.95f, 0.92f), border = new Color(0.3f, 0.2f, 0.2f);

        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                bool isBorder = x < 2 || x >= w - 2 || y < 2 || y >= h - 2;
                tex.SetPixel(x, y, isBorder ? border : (y < h / 3 ? white : pink));
            }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    // Barre todo el kana de izquierda a derecha: la máscara va comiendo por la izquierda
    // y la goma sigue el borde con un vaivén arriba y abajo
    // Ojo: el padding y el softness de la RectMask2D van en unidades del canvas, no en las del kana.
    // El canvas de la página es World Space y el kana está muy escalado (≈0,005), así que hay que convertir.
    IEnumerator EraseKana()
    {
        RectTransform maskRT = (RectTransform)eraseMask.transform;
        Rect localRect = maskRT.rect;                     // unidades del kana (200 de ancho)
        float canvasWidth = eraseMask.canvasRect.width;   // el mismo ancho en unidades del canvas
        float toCanvas = localRect.width > 0f ? canvasWidth / localRect.width : 0f;

        // Softness es entero: con esta escala suele quedar en 0 (borde duro, lo tapa la goma)
        eraseMask.softness = new Vector2Int(Mathf.RoundToInt(eraseSoftness * toCanvas), 0);

        eraser.gameObject.SetActive(true);

        float elapsed = 0f;
        while (elapsed < eraseDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / eraseDuration);

            eraseMask.padding = new Vector4(t * canvasWidth, 0f, 0f, 0f);

            // La goma se mueve en las unidades del kana y se pasa al espacio del padre con la escala y rotación de la máscara
            float wobble = Mathf.Sin(t * Mathf.PI * 8f) * eraserWobble;
            Vector3 localOffset = new Vector3(localRect.xMin + t * localRect.width, wobble, 0f);
            eraser.localPosition = maskRT.localPosition + maskRT.localRotation * Vector3.Scale(maskRT.localScale, localOffset);
            eraser.localRotation = maskRT.localRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 8f) * 8f);

            yield return null;
        }

        ClearAllStrokes(); // vacía los trazos, quita el padding y esconde la goma
    }

    void SetAnswersInteractable(bool value)
    {
        if (rows.Count == 0) return;

        for (int i = 0; i < CurrentRow.childCount; i++)
        {
            Button btn = CurrentRow.GetChild(i).GetComponent<Button>();
            if (btn != null)
                btn.interactable = value;
        }
    }

    // =========================
    // FILAS DE RESPUESTAS
    // =========================

    Transform CurrentRow => rows[currentRowIndex];

    void CacheRows()
    {
        rows.Clear();
        if (answerContainer == null)
        {
            Debug.LogError("LevelGenerator: asigna AnswerRows en 'Answer Container'.");
            return;
        }

        foreach (Transform row in answerContainer.transform)
            rows.Add(row);

        if (rows.Count == 0)
        {
            Debug.LogError("LevelGenerator: 'Answer Container' no tiene filas.");
            return;
        }

        TextMeshProUGUI sample = rows[0].GetComponentInChildren<TextMeshProUGUI>(true);
        if (sample != null) baseFontSize = sample.fontSize;
    }

    // La fila de cada ronda sale del número de ronda: ronda 1 -> fila 1, ronda 11 -> fila 1 de la página siguiente...
    int RowIndexForRound(int round) => rows.Count == 0 ? 0 : (round - 1) % rows.Count;

    static CanvasGroup GetRowGroup(Transform row)
    {
        CanvasGroup group = row.GetComponent<CanvasGroup>();
        if (group == null) group = row.gameObject.AddComponent<CanvasGroup>();
        return group;
    }

    // Deja una fila como al principio: sin textos, sin colores, opaca y con los botones escondidos
    void ClearRow(Transform row)
    {
        CanvasGroup group = GetRowGroup(row);
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;

        foreach (Transform button in row)
        {
            TextMeshProUGUI tmp = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
            {
                tmp.DOKill();
                tmp.text = "";
                tmp.color = Color.black;
                tmp.fontStyle = FontStyles.Normal;
                if (baseFontSize > 0f) tmp.fontSize = baseFontSize;
                tmp.maxVisibleCharacters = 99999;
            }

            Button btn = button.GetComponent<Button>();
            if (btn != null) btn.interactable = true;

            button.gameObject.SetActive(false);
        }
    }

    void ClearAllRows()
    {
        foreach (Transform row in rows)
            ClearRow(row);
    }

    // Fila ya respondida: se apaga y deja de poder pulsarse
    IEnumerator FadeRow(Transform row)
    {
        CanvasGroup group = GetRowGroup(row);
        group.interactable = false;
        group.blocksRaycasts = false;

        float start = group.alpha;
        float elapsed = 0f;
        while (elapsed < rowFadeTime)
        {
            elapsed += Time.deltaTime;
            group.alpha = Mathf.Lerp(start, answeredRowAlpha, Mathf.Clamp01(elapsed / rowFadeTime));
            yield return null;
        }
        group.alpha = answeredRowAlpha;
    }

    // Escribe las respuestas letra a letra, una detrás de otra, como en un teclado
    IEnumerator TypeAnswers(int count)
    {
        isTyping = true;

        for (int i = 0; i < count; i++)
        {
            TextMeshProUGUI tmp = CurrentRow.GetChild(i).GetComponentInChildren<TextMeshProUGUI>();
            int length = tmp.text.Length;

            for (int c = 1; c <= length; c++)
            {
                tmp.maxVisibleCharacters = c;
                yield return new WaitForSeconds(typeCharDelay);
            }

            yield return new WaitForSeconds(typeButtonPause);
        }

        isTyping = false;
        typingRoutine = null;
        TryEnableAnswers();
    }

    void StopTyping()
    {
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }
        isTyping = false;
    }

    // Pasa página a mitad de acto y borra las filas cuando la hoja llega a la página izquierda
    IEnumerator TurnPageForRows()
    {
        bool done = false;
        AnimatorController.Instance.NextRound(() => done = true, ClearAllRows);

        while (!done)
            yield return null;
    }

    void UpdateAnswersUI()
    {
        currentOptions.Clear();
        hasAnswered = false;

        // Kanas posibles en esta pregunta (la misma lista de la que sale el kana dibujado)
        List<int> validIndices = currentPool;

        if (rows.Count == 0)
            return;

        // Fila de esta ronda
        currentRowIndex = RowIndexForRound(GameManager.Instance.run.round);
        ClearRow(CurrentRow);

        int buttons = CurrentRow.childCount;
        removedOptions.Clear();
        firstChoice = -1;

        // 1) La respuesta correcta
        currentOptions.Add(correctAnswer);

        // 2) Distractores de la misma lista, sin repetir romaji
        //    (p. ej. じ y ぢ son los dos "ji": nunca saldrán juntos en la misma pregunta).
        //    Con el modificador de kana parecidos, primero van todos los parecidos que quepan y luego el resto al azar.
        List<int> candidates = validIndices.Where(i => i != correctIndex).OrderBy(_ => UnityEngine.Random.value).ToList();

        // El kana sacado de la lista (por haber salido 2 veces seguidas) tampoco sale como opción incorrecta,
        // salvo que sin él no haya romaji distintos suficientes para llenar la fila (p. ej. filas de 5 kana con 5 opciones)
        if (excludedKana >= 0)
        {
            string excludedLetter = LetterFinder(excludedKana.ToString());
            List<int> withoutExcluded = candidates.Where(i => LetterFinder(i.ToString()) != excludedLetter).ToList();
            int distinct = withoutExcluded.Select(i => LetterFinder(i.ToString())).Where(l => l != correctAnswer).Distinct().Count();
            if (distinct >= optionCount - 1)
                candidates = withoutExcluded;
        }

        if (currentModifier == QuestionModifier.SimilarKana)
        {
            HashSet<int> similar = GetSimilarIndices(correctIndex);
            candidates = candidates.OrderBy(i => similar.Contains(i) && validIndices.Contains(i) ? 0 : 1).ToList(); // OrderBy es estable: el azar se mantiene dentro de cada grupo
        }

        // Si la última vez confundiste este kana con otro, ese otro sale como distractor el primero
        // (solo si está en la lista de esta pregunta y no es el kana sacado por repetirse)
        int confused = KanaStats.Confusion(currentScript, correctIndex);
        bool usedConfusion = false;
        if (confused >= 0 && validIndices.Contains(confused) && candidates.Contains(confused) && LetterFinder(confused.ToString()) != correctAnswer)
        {
            candidates.Remove(confused);
            candidates.Insert(0, confused);
            usedConfusion = true;
        }

        foreach (int index in candidates)
        {
            if (currentOptions.Count >= optionCount) break;

            string letter = LetterFinder(index.ToString());
            if (!currentOptions.Contains(letter))
                currentOptions.Add(letter);
        }

        if (currentOptions.Count < optionCount)
        {
            Debug.LogError("No hay suficientes romaji distintos en el acto " + GameManager.Instance.run.act);
            return;
        }

        if (usedConfusion)
            KanaStats.ClearConfusion(currentScript, correctIndex);

        // 3) Barajar para que la correcta no esté siempre en la misma posición
        currentOptions = currentOptions.OrderBy(_ => UnityEngine.Random.value).ToList();

        // Mostrar solo los botones que se usan en esta ronda (el layout de la fila los reparte a lo ancho)
        for (int i = 0; i < buttons; i++)
            CurrentRow.GetChild(i).gameObject.SetActive(i < optionCount);

        // Asignar letras a los botones
        for (int i = 0; i < optionCount; i++)
        {
            Transform answerButton = CurrentRow.GetChild(i);

            // Asignar el texto, todavía invisible: se escribe letra a letra
            TextMeshProUGUI tmp = answerButton.GetComponentInChildren<TextMeshProUGUI>();
            tmp.text = currentOptions[i];
            tmp.maxVisibleCharacters = 0;

            // Reset color
            Image img = answerButton.GetComponent<Image>();
            img.color = Color.white;

            // Asignar evento de click
            Button btn = answerButton.GetComponent<Button>();
            btn.onClick.RemoveAllListeners(); // limpiar listeners previos
            int index = i; // evitar error de closure
            btn.onClick.AddListener(() => CheckAnswer(index));

        }

        SetAnswersInteractable(false);
        StopTyping();
        typingRoutine = StartCoroutine(TypeAnswers(optionCount));

        Debug.Log("Botones configurados. Correcta: " + correctAnswer);
    }

    // Filas de consonantes para el acto 2: cada una con sus versiones con tenten y maru.
    // Índices según charList.xml: 0-34 básicos, 35-54 con tenten, 55-59 con maru, 60-65 wa/wo/n/ya/yo/yu, 66-70 vocales.
    static readonly List<int>[] ConsonantRows =
    {
        Concat(Range(0, 4), Range(35, 39)),                     // k + g
        Concat(Range(5, 9), Range(40, 44)),                     // s + z
        Concat(Range(10, 14), Range(45, 49)),                   // t + d
        Concat(Concat(Range(15, 19), Range(50, 54)), Range(55, 59)), // h + b + p
        Range(20, 24),                                          // n
        Range(25, 29),                                          // m
        Range(30, 34),                                          // r
        Range(60, 65),                                          // y, w y n
    };

    // Grupo de las vocales, después de las filas de consonantes
    static readonly int VowelGroup = ConsonantRows.Length;

    // Grupo de kana al que pertenece un índice: su fila de consonante (con tenten y maru) o las vocales
    static int GroupOf(int index)
    {
        for (int g = 0; g < ConsonantRows.Length; g++)
            if (ConsonantRows[g].Contains(index))
                return g;
        return VowelGroup;
    }

    // Al cambiar de acto o de escritura el historial de repeticiones empieza de cero
    void ResetHistoryIfActChanged(int act)
    {
        if (act == historyAct && currentScript == historyScript)
            return;

        historyAct = act;
        historyScript = currentScript;
        ClearHistory();
    }

    void ClearHistory()
    {
        lastKana = -1;
        secondLastKana = -1;
        lastGroup = -1;
        lastAnswer = null;
        pendingFailed.Clear();
    }

    // ¿Puede ser 'index' la respuesta correcta de esta pregunta, según las reglas de repetición?
    // - Siempre: el mismo kana puede salir 2 veces seguidas, pero no 3.
    // - Desde el acto 2: ni el mismo grupo de kana ni la misma respuesta (romaji) que en la pregunta anterior.
    bool IsAllowedAnswer(int index, int act)
    {
        if (lastKana >= 0 && lastKana == secondLastKana && index == lastKana)
            return false;

        if (act >= 2)
        {
            if (GroupOf(index) == lastGroup) return false;
            if (lastAnswer != null && LetterFinder(index.ToString()) == lastAnswer) return false;
        }

        return true;
    }

    // Elige el kana de la pregunta y devuelve en 'pool' la lista de la que salen también las opciones.
    // Primero se aplican las reglas de repetición; entre los kana que quedan, se elige según su peso
    // (los que más fallas salen más). Un kana fallado al que se le acaba el plazo sale sí o sí.
    int PickKana(int act, out List<int> pool)
    {
        // El kana sacado por haber salido 2 veces seguidas tampoco sale como opción incorrecta
        excludedKana = (lastKana >= 0 && lastKana == secondLastKana) ? lastKana : -1;

        int due = BookmarkPlay.WeightsInverted ? -1 : DueFailedKana(act);   // con Gyakuten los fallados no vuelven antes

        // Desde el acto 2, si un kana fallado tiene que salir en la pregunta siguiente,
        // ahora se evita su grupo y su respuesta para que la regla de no repetir no le cierre el paso
        HashSet<int> reservedGroups = new HashSet<int>();
        HashSet<string> reservedAnswers = new HashSet<string>();
        if (due < 0 && act >= 2 && !BookmarkPlay.WeightsInverted)
        {
            foreach (KeyValuePair<int, int> p in pendingFailed)
            {
                if (p.Value > 2) continue;
                reservedGroups.Add(GroupOf(p.Key));
                reservedAnswers.Add(LetterFinder(p.Key.ToString()));
            }
        }
        Func<int, bool> notReserved = i => !reservedGroups.Contains(GroupOf(i)) && !reservedAnswers.Contains(LetterFinder(i.ToString()));

        if (act == 2)
        {
            // Acto 2: una fila de consonante en cada pregunta (p. ej. ka, ke, ki, ko, ku),
            // mezclada con sus versiones con tenten y maru si las tiene (ga, gi...).
            // La fila no puede ser la misma que en la pregunta anterior.
            if (due >= 0)
            {
                pool = ConsonantRows[GroupOf(due)];
            }
            else
            {
                List<int> rowsOk = Enumerable.Range(0, ConsonantRows.Length)
                    .Where(r => ConsonantRows[r].Any(i => IsAllowedAnswer(i, act)))
                    .ToList();
                if (rowsOk.Count == 0) rowsOk = Enumerable.Range(0, ConsonantRows.Length).ToList();

                List<int> rowsFree = rowsOk.Where(r => ConsonantRows[r].Any(i => IsAllowedAnswer(i, act) && notReserved(i))).ToList();
                if (rowsFree.Count > 0) rowsOk = rowsFree;

                if (BookmarkPlay.OnlyHeavy)
                    rowsOk = Heaviest(rowsOk, r => ConsonantRows[r].Where(i => IsAllowedAnswer(i, act)).Select(i => Weight(i)).DefaultIfEmpty(0f).Max());

                // Cada fila pesa la media de sus kana: con todos a 1 todas las filas salen igual que antes,
                // y una fila con kana fallados sale más
                int row = WeightedPick(rowsOk, r =>
                {
                    List<int> ok = ConsonantRows[r].Where(i => IsAllowedAnswer(i, act)).ToList();
                    if (ok.Count == 0) ok = ConsonantRows[r];
                    return (float)ok.Average(i => Weight(i));
                });
                pool = ConsonantRows[row];
            }
        }
        else
        {
            // Acto 1: solo vocales. Acto 3: los 71 kana, con tenten y maru
            pool = KanaForAct(act);
        }

        int picked = due;
        if (picked < 0)
        {
            List<int> choices = pool.Where(i => IsAllowedAnswer(i, act)).ToList();
            if (choices.Count == 0) choices = pool; // no debería pasar: siempre hay otros grupos

            List<int> free = choices.Where(notReserved).ToList();
            if (free.Count > 0) choices = free;

            if (BookmarkPlay.OnlyHeavy) choices = Heaviest(choices, Weight);
            picked = WeightedPick(choices, i => Weight(i));
        }

        // El kana que sale deja de estar pendiente; a los demás fallados les queda una pregunta menos
        pendingFailed.Remove(picked);
        foreach (int k in pendingFailed.Keys.ToList())
            pendingFailed[k]--;

        return picked;
    }

    // Todos los kana que pueden salir en un acto (también lo usan el repaso y el jefe)
    public static List<int> KanaForAct(int act)
    {
        switch (act)
        {
            case 1: return Range(66, 70);
            case 2: return ConsonantRows.SelectMany(r => r).ToList();
            default: return Range(0, 70);
        }
    }

    // Kana fallado al que se le ha acabado el plazo y que puede salir ya según las reglas (-1 si no hay)
    int DueFailedKana(int act)
    {
        List<int> actKana = KanaForAct(act);
        List<int> due = pendingFailed
            .Where(p => p.Value <= 1 && actKana.Contains(p.Key) && IsAllowedAnswer(p.Key, act))
            .OrderBy(p => p.Value).ThenBy(_ => UnityEngine.Random.value)
            .Select(p => p.Key)
            .ToList();
        return due.Count > 0 ? due[0] : -1;
    }

    // Elige un elemento al azar con probabilidad proporcional a su peso
    public static int WeightedPick(List<int> items, Func<int, float> weight)
    {
        float total = items.Sum(i => Mathf.Max(0f, weight(i)));
        if (total <= 0f) return items[UnityEngine.Random.Range(0, items.Count)];

        float r = UnityEngine.Random.value * total;
        foreach (int i in items)
        {
            r -= Mathf.Max(0f, weight(i));
            if (r < 0f) return i;
        }
        return items[items.Count - 1];
    }

    // Los que empatan con el peso más alto (Tanuki)
    static List<int> Heaviest(List<int> items, Func<int, float> weight)
    {
        float max = items.Max(weight);
        return items.Where(i => weight(i) >= max).ToList();
    }

    // Peso de un kana; Gyakuten los invierte (el más fallado pasa a ser el que menos sale)
    float Weight(int kana) => InvertIfNeeded(KanaStats.Weight(currentScript, kana));

    public static float InvertIfNeeded(float weight) =>
        BookmarkPlay.WeightsInverted ? KanaStats.MinWeight + KanaStats.MaxWeight - weight : weight;

    // Guarda el resultado de la pregunta en la memoria de fallos.
    // 'chosenLetter' es la respuesta que eligió el jugador (null si se acabó el tiempo).
    void RegisterResult(bool isCorrect, string chosenLetter)
    {
        if (isCorrect)
        {
            KanaStats.RegisterHit(currentScript, correctIndex);
            return;
        }

        // Kana que eligió el jugador: el de la lista con ese romaji (para usarlo de distractor la próxima vez)
        int chosen = chosenLetter == null ? -1 :
            currentPool.Where(i => i != correctIndex && LetterFinder(i.ToString()) == chosenLetter).DefaultIfEmpty(-1).First();

        KanaStats.RegisterFail(currentScript, correctIndex, chosen);
        pendingFailed[correctIndex] = failedReturnWithin;
    }

    // Opciones de respuesta según el acto: 3 en el acto 1 y 5 a partir del 2
    static int GetOptionCountForAct(int act)
    {
        return act == 1 ? 3 : 5;
    }

    // A partir del acto 3: kana parecidos o temporizador, al azar en cada pregunta
    static QuestionModifier GetModifierForAct(int act)
    {
        if (act < 3) return QuestionModifier.None;
        return UnityEngine.Random.value < 0.5f ? QuestionModifier.SimilarKana : QuestionModifier.Timer;
    }

    // Kanas parecidos al de 'index' en la escritura actual: sus versiones con tenten y maru,
    // y las letras de su grupo en KanaSimilarity con sus versiones
    HashSet<int> GetSimilarIndices(int index)
    {
        var result = new HashSet<int>();
        int baseIndex = KanaSimilarity.BaseIndex(index);

        foreach (int v in KanaSimilarity.Variants(baseIndex))
            result.Add(v);

        HashSet<string> similarLetters = KanaSimilarity.SimilarBaseLetters(currentScript, LetterFinder(baseIndex.ToString()));
        foreach (KeyValuePair<int, string> entry in kanaLetters[currentScript])
        {
            if (KanaSimilarity.BaseIndex(entry.Key) == entry.Key && similarLetters.Contains(entry.Value))
                foreach (int v in KanaSimilarity.Variants(entry.Key))
                    result.Add(v);
        }

        result.Remove(index);
        return result;
    }

    // Lista de enteros de from a to, ambos incluidos
    static List<int> Range(int from, int to) => Enumerable.Range(from, to - from + 1).ToList();

    static List<int> Concat(List<int> a, List<int> b) => a.Concat(b).ToList();

    void CheckAnswer(int index)
    {
        if (hasAnswered || isDrawing || isTyping || BookmarkPlay.Busy || removedOptions.Contains(index))
            return;

        if (!twoAnswers)
        {
            ResolveQuestion(index);
            return;
        }

        // Doble Personalidad: hacen falta dos. Volver a pulsar la primera la suelta
        TextMeshProUGUI tmp = OptionText(index);
        if (firstChoice < 0)
        {
            firstChoice = index;
            tmp.color = ChosenColor;
            tmp.fontStyle = FontStyles.Bold;
        }
        else if (firstChoice == index)
        {
            firstChoice = -1;
            tmp.color = Color.black;
            tmp.fontStyle = FontStyles.Normal;
        }
        else ResolveQuestion(firstChoice, index);
    }

    // Repetidor: las falladas se quedan en rojo y se elige otra en la misma ronda. El kana cuenta como fallado en la memoria
    void RetryQuestion(int[] chosen)
    {
        RegisterResult(false, chosen.Length > 0 ? currentOptions[chosen[0]] : null);
        foreach (int i in chosen)
        {
            removedOptions.Add(i);
            CurrentRow.GetChild(i).GetComponent<Button>().interactable = false;
            TextMeshProUGUI tmp = OptionText(i);
            tmp.DOKill();
            tmp.color = Color.red;
        }
        twoAnswers = false;
        firstChoice = -1;
        StartTimer();
    }

    TextMeshProUGUI OptionText(int index) => CurrentRow.GetChild(index).GetComponentInChildren<TextMeshProUGUI>();

    // Respuesta dada: una opción, dos con Doble Personalidad o ninguna si se acaba el tiempo
    void ResolveQuestion(params int[] chosen)
    {
        StopTimer();

        bool isCorrect = chosen.Any(i => currentOptions[i] == correctAnswer);
        if (!isCorrect && BookmarkPlay.Retry())
        {
            RetryQuestion(chosen);
            return;
        }

        hasAnswered = true;
        float weight = KanaStats.Weight(currentScript, correctIndex);   // antes de que el fallo lo suba
        bool two = chosen.Length == 2;

        // Con dos respuestas no se sabe cuál era la buena: el acierto no cuenta para la memoria de kana
        if (!two || !isCorrect) RegisterResult(isCorrect, chosen.Length > 0 ? currentOptions[chosen[0]] : null);

        for (int i = 0; i < currentOptions.Count; i++)
        {
            TextMeshProUGUI tmp = OptionText(i);
            bool wasChosen = chosen.Contains(i);
            bool isAnswer = currentOptions[i] == correctAnswer;
            if (!wasChosen && !(isAnswer && !isCorrect)) continue;

            tmp.DOKill();
            tmp.color = !wasChosen ? Color.gray : isCorrect ? Color.green : Color.red;   // en gris, cuál era la correcta
            if (wasChosen && !isCorrect) continue;
            tmp.fontStyle = FontStyles.Bold;
            tmp.fontSize = (baseFontSize > 0f ? baseFontSize : tmp.fontSize) * highlightScale;
        }

        if (isCorrect) BookmarkPlay.Hit();
        else BookmarkPlay.Miss(1, correctIndex, weight, two);

        RunState run = GameManager.Instance.run;
        Debug.Log("Acto " + run.act + ", ronda " + run.round + "/" + GameManager.Instance.RoundsInCurrentAct + (isCorrect ? " (acierto)" : " (fallo)"));

        StartCoroutine(ProceedToNextQuestion());
    }

    // =========================
    // MARCAPÁGINAS (IBookmarkLevel)
    // =========================

    static readonly Color ChosenColor = new Color(0.15f, 0.35f, 0.85f);
    static readonly Color LightColor = new Color(0.95f, 0.6f, 0.05f);

    private readonly HashSet<int> removedOptions = new HashSet<int>();
    private bool twoAnswers;                   // Doble Personalidad
    private int firstChoice = -1;
    private bool replacingQuestion;            // la pregunta que viene sustituye a la actual en la misma ronda
    private bool easyQuestion;                 // Ryū no Iki: 3 opciones, vocales y sin modificador del acto
    private int forcedKana = -1;
    private int postponedKana = -1;            // Falsa Elección: la descartada y la ronda en la que vuelve
    private int postponedRound;
    private bool postponedBlocked;

    void ForgetBookmarkQuestions()
    {
        replacingQuestion = easyQuestion = twoAnswers = false;
        forcedKana = postponedKana = -1;
    }

    public bool Ready => currentOptions.Count > 0 && !hasAnswered && !isDrawing && !isTyping && !GameManager.Instance.isGameOver;
    public bool QuestionBlocked => false;   // la aplazada bloquea su ronda entera (RoundRules.blocked)
    public void PrepareQuestion() { }

    public int Kana => correctIndex;
    public string QuestionText(int kana) => KanaDatabase.Get(kana, currentScript == KanaScript.Katakana ? KanaFace.Katakana : KanaFace.Hiragana);
    public string AnswerText(int kana) => LetterFinder(kana.ToString());

    // Primero de los que salen en el acto; si no quedan, cualquiera
    public int OtherKana(int[] except)
    {
        HashSet<string> used = new HashSet<string>(except.Select(AnswerText));
        List<int> free = KanaForAct(GameManager.Instance.run.act).Where(k => !used.Contains(AnswerText(k))).ToList();
        if (free.Count == 0) free = Range(0, 70).Where(k => !used.Contains(AnswerText(k))).ToList();
        return free.Count > 0 ? free[UnityEngine.Random.Range(0, free.Count)] : -1;
    }

    List<int> WrongOptions() => Enumerable.Range(0, currentOptions.Count).Where(i => currentOptions[i] != correctAnswer && !removedOptions.Contains(i)).ToList();

    public int WrongKana()
    {
        List<int> wrong = WrongOptions();
        if (wrong.Count == 0) return -1;
        string letter = currentOptions[wrong[UnityEngine.Random.Range(0, wrong.Count)]];
        return Range(0, 70).First(k => AnswerText(k) == letter);
    }

    public int WrongCount => WrongOptions().Count;
    public int OptionCount => currentOptions.Count - removedOptions.Count;

    public List<int> RemoveWrong(int count)
    {
        foreach (int i in WrongOptions().OrderBy(_ => UnityEngine.Random.value).Take(count))
        {
            removedOptions.Add(i);
            if (firstChoice == i) firstChoice = -1;
            CurrentRow.GetChild(i).GetComponent<Button>().interactable = false;
            FadeText(OptionText(i), 0f);
        }
        return new List<int> { correctIndex };
    }

    public void AddWeight(int kana, int amount) => KanaStats.AddWeight(currentScript, kana, amount);

    static void FadeText(TextMeshProUGUI tmp, float alpha)
    {
        tmp.DOKill();
        DOTween.ToAlpha(() => tmp.color, c => tmp.color = c, alpha, 0.35f).SetTarget(tmp).SetLink(tmp.gameObject);
    }

    public void Light(bool correct)
    {
        List<int> options = correct
            ? Enumerable.Range(0, currentOptions.Count).Where(i => currentOptions[i] == correctAnswer).ToList()
            : WrongOptions().Where(i => OptionText(i).color != LightColor).ToList();
        if (options.Count == 0) return;

        TextMeshProUGUI tmp = OptionText(options[UnityEngine.Random.Range(0, options.Count)]);
        tmp.color = LightColor;
        tmp.fontStyle = FontStyles.Bold;
        tmp.transform.DOPunchScale(tmp.transform.localScale * 0.3f, 0.5f, 4).SetLink(tmp.gameObject);
    }

    public void AllowTwoAnswers()
    {
        twoAnswers = true;
        firstChoice = -1;
    }

    public void SkipQuestion()
    {
        hasAnswered = true;
        StopTimer();
        StartCoroutine(ProceedToNextQuestion());
    }

    // La descartada tiene que caber en lo que queda de acto
    public int AlternativeQuestion()
    {
        if (postponedKana >= 0 || GameManager.Instance.run.round >= GameManager.Instance.RoundsInCurrentAct) return -1;
        if (alternativeFor != GameManager.Instance.run.round || alternative < 0 || AnswerText(alternative) == correctAnswer)
        {
            alternativeFor = GameManager.Instance.run.round;
            alternative = OtherKana(new[] { correctIndex });
        }
        return alternative;
    }
    private int alternative = -1, alternativeFor = -1;

    public void ChooseQuestion(int chosen, int postponed, bool blockBookmarks)
    {
        postponedKana = postponed;
        postponedBlocked = blockBookmarks;
        postponedRound = Mathf.Min(GameManager.Instance.run.round + UnityEngine.Random.Range(2, 4), GameManager.Instance.RoundsInCurrentAct);
        if (chosen != correctIndex) ReplaceQuestion(chosen, false);
    }

    // La más fácil: una vocal (el acto 1), la que menos fallas
    public void MakeEasier()
    {
        int kana = KanaForAct(1).Where(k => k != correctIndex)
            .OrderBy(k => KanaStats.Weight(currentScript, k)).ThenBy(_ => UnityEngine.Random.value).First();
        ReplaceQuestion(kana, true);
    }

    void ReplaceQuestion(int kana, bool easy)
    {
        hasAnswered = true;
        StopTimer();
        StartCoroutine(ReplaceQuestionRoutine(kana, easy));
    }

    IEnumerator ReplaceQuestionRoutine(int kana, bool easy)
    {
        yield return EraseKana();
        if (GameManager.Instance.isGameOver) yield break;
        forcedKana = kana;
        easyQuestion = easy;
        replacingQuestion = true;
        GameManager.Instance.canPaint = true;
    }

    IEnumerator ProceedToNextQuestion()
    {
        // Opcional: espera un segundo
        yield return new WaitForSeconds(0.5f);


        // La fila respondida se apaga y se desactiva, conservando sus colores (verde, rojo, gris) y la correcta agrandada
        if (rows.Count > 0)
            StartCoroutine(FadeRow(CurrentRow));

        // Borrado con goma: una sola pasada de izquierda a derecha sobre todo el kana
        yield return EraseKana();


        // Si se ha perdido toda la vida, Update se encarga del game over
        if (GameManager.Instance.isGameOver)
            yield break;

        if (GameManager.Instance.run.round >= GameManager.Instance.RoundsInCurrentAct && BookmarkPlay.FailsAct())
            yield break;

        // Cada pregunta es una ronda, aciertes o falles. Al acabar la última del acto, vuelve el selector.
        if (GameManager.Instance.CompleteRound())
        {
            EndAct();
            yield break;
        }

        // Página llena: la siguiente ronda empieza en la primera fila de una página nueva
        if (rows.Count > 0 && RowIndexForRound(GameManager.Instance.run.round) == 0)
            yield return TurnPageForRows();

        // Generar la siguiente pregunta
        GameManager.Instance.canPaint = true;

    }

    // Acto superado: volver al selector de nivel con un paso de página.
    // La página de preguntas se oculta a mitad del giro (ShowLevelSelectorAfterAct), no antes de empezar.
    void EndAct()
    {
        ForgetBookmarkQuestions();

        // Mismo momento que el paso de página entre filas: se borra cuando la hoja tapa la página izquierda
        HUDManager.Instance.ShowLevelSelectorAfterAct(() =>
        {
            ClearAllRows();
            answerContainer.SetActive(false);
        });
    }

    void ResetLevelState()
    {
        currentOptions.Clear();
        correctAnswer = "";
        hasAnswered = false;
        ForgetBookmarkQuestions();
        isDrawing = false;
        needApostrophe = false;
        needCircle = false;
        timerRoutine = null;
        HideTimer();
        StopTyping();

        // La partida nueva empieza sin historial de repeticiones
        historyAct = -1;
        ClearHistory();

        ClearAllRows(); // ← Restablece visualmente
    }

}


