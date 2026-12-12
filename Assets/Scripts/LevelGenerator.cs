using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;


public class LevelGenerator : MonoBehaviour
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

    int tutorialRound = 0;
    int correctCount = 0; // aciertos en la dificultad actual (los fallos no cuentan)

    [SerializeField] private int correctAnswersToAdvance = 10;

    //Answer method variables
    public GameObject answerContainer;
    private List<string> currentOptions = new List<string>();

    private float originalSize;

    private bool hasAnswered = false;
    private bool isDrawing = false; // true mientras se dibuja el kana: no se puede responder
    private string correctAnswer = "";
    private int correctIndex = -1;
    private const int OptionCount = 5;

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
    }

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

        // El kana se elige de la misma lista que las opciones de respuesta,
        // así siempre está entre las opciones (antes había dos listas que no coincidían).
        List<int> roundPool = GetValidIndicesForRound(tutorialRound);
        kanaRandom = roundPool[UnityEngine.Random.Range(0, roundPool.Count)];
        correctIndex = kanaRandom;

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

        // Kana terminado: ya se puede responder
        isDrawing = false;
        SetAnswersInteractable(true);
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
        for (int i = 0; i < answerContainer.transform.childCount; i++)
        {
            Button btn = answerContainer.transform.GetChild(i).GetComponent<Button>();
            if (btn != null)
                btn.interactable = value;
        }
    }

    void UpdateAnswersUI()
    {
        currentOptions.Clear();
        hasAnswered = false;

        // Kanas posibles en esta ronda (la misma lista de la que sale el kana dibujado)
        List<int> validIndices = GetValidIndicesForRound(tutorialRound);

        if (validIndices.Count < OptionCount)
        {
            Debug.LogError("La ronda " + tutorialRound + " necesita al menos " + OptionCount + " kanas.");
            return;
        }

        // 1) La respuesta correcta
        currentOptions.Add(correctAnswer);

        // 2) Distractores al azar de la misma ronda, sin repetir romaji
        //    (p. ej. じ y ぢ son los dos "ji": nunca saldrán juntos en la misma pregunta)
        List<int> candidates = validIndices.Where(i => i != correctIndex).OrderBy(_ => UnityEngine.Random.value).ToList();

        foreach (int index in candidates)
        {
            if (currentOptions.Count >= OptionCount) break;

            string letter = LetterFinder(index.ToString());
            if (!currentOptions.Contains(letter))
                currentOptions.Add(letter);
        }

        if (currentOptions.Count < OptionCount)
        {
            Debug.LogError("No hay suficientes romaji distintos en la ronda " + tutorialRound);
            return;
        }

        // 3) Barajar para que la correcta no esté siempre en la misma posición
        currentOptions = currentOptions.OrderBy(_ => UnityEngine.Random.value).ToList();

        // Asignar letras a los botones
        for (int i = 0; i < OptionCount; i++)
        {
            Transform answerButton = answerContainer.transform.GetChild(i);

            // Asignar el texto
            TextMeshProUGUI tmp = answerButton.GetComponentInChildren<TextMeshProUGUI>();
            tmp.text = currentOptions[i];

            // Reset color
            Image img = answerButton.GetComponent<Image>();
            img.color = Color.white;

            // Asignar evento de click
            Button btn = answerButton.GetComponent<Button>();
            btn.onClick.RemoveAllListeners(); // limpiar listeners previos
            int index = i; // evitar error de closure
            btn.onClick.AddListener(() => CheckAnswer(index));

        }

        Debug.Log("Botones configurados. Correcta: " + correctAnswer);
    }

    // Lista única de kanas por ronda: de aquí salen tanto el kana dibujado como las opciones.
    // Índices según charList.xml: 0-34 básicos, 35-54 con tenten, 55-59 con maru, 60-65 wa/wo/n/ya/yo/yu, 66-70 vocales.
    List<int> GetValidIndicesForRound(int round)
    {
        switch (round)
        {
            case 0: return Range(66, 70);                       // a, e, i, o, u
            case 1: return Range(0, 4);                         // ka, ke, ki, ko, ku
            case 2: return Concat(Range(0, 4), Range(35, 39));  // ka-ku + ga-gu
            case 3: return Range(5, 9);                         // sa, se, shi, so, su
            case 4: return Concat(Range(5, 9), Range(40, 44));  // sa-su + za-zu
            case 5: return Range(10, 14);                       // ta, te, chi, to, tsu
            case 6: return Concat(Range(10, 14), Range(45, 49));// ta-tsu + da-du
            case 7: return Range(15, 19);                       // ha, he, hi, ho, fu
            case 8: return Concat(Range(15, 19), Range(50, 59));// ha-fu + ba-bu + pa-pu
            case 9: return Range(20, 24);                       // na, ne, ni, no, nu
            case 10: return Range(25, 29);                      // ma, me, mi, mo, mu
            case 11: return Range(30, 34);                      // ra, re, ri, ro, ru
            case 12: return Range(60, 65);                      // wa, wo, n, ya, yo, yu
            case 13: return Range(0, 70);                       // todos
            default: return new List<int>();
        }
    }

    // Lista de enteros de from a to, ambos incluidos
    static List<int> Range(int from, int to) => Enumerable.Range(from, to - from + 1).ToList();

    static List<int> Concat(List<int> a, List<int> b) => a.Concat(b).ToList();

    void CheckAnswer(int index)
    {
        if (hasAnswered || isDrawing)
            return;

        hasAnswered = true;
        Debug.Log("Clic en: " + currentOptions[index]);

        bool isCorrect = currentOptions[index] == correctAnswer;

        int optionCount = currentOptions.Count;

        for (int i = 0; i < optionCount; i++)
        {
            Transform answerButton = answerContainer.transform.GetChild(i);
            TextMeshProUGUI tmp = answerButton.GetComponentInChildren<TextMeshProUGUI>();
            Image img = answerButton.GetComponent<Image>();

            if (i == index)
            {
                if (tmp.text == correctAnswer)
                {
                    originalSize = tmp.fontSize;
                    tmp.color = Color.green; // Correcto
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.fontSize += 0.1f;
                }
                else
                {
                    tmp.color = Color.red; // Incorrecto

                    GameManager.Instance.life--;
                    HUDManager.Instance.UpdateLifeDisplay();
                    
                }
            }
            else if (tmp.text == correctAnswer)
            {
                originalSize = tmp.fontSize;
                tmp.color = Color.gray; // Mostrar cuál era la correcta
                tmp.fontStyle = FontStyles.Bold;
                tmp.fontSize += 0.1f; 
            }
        }
        // Solo los aciertos cuentan para subir de dificultad; fallar no avanza
        if (isCorrect)
            correctCount++;

        Debug.Log("Nivel Actual: " + tutorialRound + ". Aciertos: " + correctCount + "/" + correctAnswersToAdvance);

        if (correctCount >= correctAnswersToAdvance)
        {
            // Aciertos suficientes, pasamos a la siguiente dificultad
            tutorialRound++;
            correctCount = 0;

            // Opcional: límite máximo
            if (tutorialRound > 13)
            {
                tutorialRound = 13; // O lo que prefieras
            }
        }

        StartCoroutine(ProceedToNextQuestion());
    }

    void ResetAnswerColors()
    {
        int optionCount = answerContainer.transform.childCount;

        for (int i = 0; i < answerContainer.transform.childCount; i++)
        {
            Transform answerButton = answerContainer.transform.GetChild(i);
            TextMeshProUGUI tmp = answerButton.GetComponentInChildren<TextMeshProUGUI>();
            tmp.color = Color.black; // o el color que uses normalmente
            tmp.fontStyle = FontStyles.Normal;
            tmp.fontSize = originalSize;
        }
    }

    IEnumerator ProceedToNextQuestion()
    {
        // Opcional: espera un segundo
        yield return new WaitForSeconds(0.5f);


        ResetAnswerColors();

        // Borrado con goma: una sola pasada de izquierda a derecha sobre todo el kana
        yield return EraseKana();


        // Generar la siguiente pregunta
        GameManager.Instance.canPaint = true;

    }

    void ResetLevelState()
    {
        currentOptions.Clear();
        correctAnswer = "";
        hasAnswered = false;
        isDrawing = false;
        tutorialRound = 0;
        correctCount = 0;
        needApostrophe = false;
        needCircle = false;

        ResetAnswerColors(); // ← Restablece visualmente
    }

}


