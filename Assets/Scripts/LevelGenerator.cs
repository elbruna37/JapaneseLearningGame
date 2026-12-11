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

    public Image stroke0;
    public Image stroke1;
    public Image stroke2;
    public Image stroke3;
    public Image apostrophe;
    public Image circle;

    public float speedPaint;



    //HiraganaGenerator method variables
    int hiraganaRandom;
    string stringHiraganaRandom;
    int hiraganaRandomAux;
    string stringHiraganaRandomAux;
    int nStrokes;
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
    void Start()
    {
        XMLloader();
    }

    
    void Update()
    {
        if (GameManager.Instance.canPaint)
        { 
            answerContainer.SetActive(true);
            TutorialHiraganaRandom();
            UpdateAnswersUI();
            GameManager.Instance.canPaint = false;
        }

        if (GameManager.Instance.isGameOver && !GameManager.Instance.isInMenu)
        {
            StopAllCoroutines();

            stroke0.fillAmount = 0;
            stroke1.fillAmount = 0;
            stroke2.fillAmount = 0;
            stroke3.fillAmount = 0;
            apostrophe.fillAmount = 0;
            circle.fillAmount = 0;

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
    }

    //Generates a random number and checks if the corresponding hiragana needs an apostrophe or circle

    void TutorialHiraganaRandom()
    {

        // El kana se elige de la misma lista que las opciones de respuesta,
        // así siempre está entre las opciones (antes había dos listas que no coincidían).
        List<int> roundPool = GetValidIndicesForRound(tutorialRound);
        hiraganaRandom = roundPool[UnityEngine.Random.Range(0, roundPool.Count)];
        correctIndex = hiraganaRandom;

        hiraganaRandomAux = hiraganaRandom;

        if (hiraganaRandom >= 35 && hiraganaRandom <= 54) //If the number is between 35 and 54 it corresponds to a hiragana with an apostrophe
        {
            needApostrophe = true;
            hiraganaRandom -= 35;
        }
        else if (hiraganaRandom >= 55 && hiraganaRandom <= 59) //If the number is between 55 and 59 it corresponds to a hiragana with an circle
        {
            needCircle = true;
            hiraganaRandom -= 40;
        }

        stringHiraganaRandom = String.Format("{0}", hiraganaRandom);

        nStrokes = StrokeFinder(stringHiraganaRandom);
        nletter = LetterFinder(stringHiraganaRandom);

        // nletter es la letra base (p. ej. "ka") y solo sirve para cargar los sprites de los trazos.
        // La respuesta correcta sale del índice original, con tenten/maru incluido (p. ej. "ga").
        correctAnswer = LetterFinder(hiraganaRandomAux.ToString());

        StartCoroutine(ImageLoads(stringHiraganaRandom, nStrokes, nletter));
    }

    //Finds the number of strokes of a random hiragana within the XML saved in Resources/XML Files/charList.xml
    int StrokeFinder(string numRandom)
    {

        var strokes = xmlDoc
            .Element("hiragana")
            .Elements("id")
            .First(e => (string)e.Attribute("cod") == numRandom);

        return strokes.Element("strokes")
               .Elements("stroke")
               .Count();
    }

    //Finds the character of a random hiragana within the XML saved in Resources/XML Files/charList.xml
    string LetterFinder(string numRandom)
    {
    
        var letter = from e in xmlDoc.Element("hiragana").Elements("id") where e.Attribute("cod").Value == numRandom select e.Element("letter");

        // Variable local: antes se escribía en el campo nletter y una búsqueda pisaba la anterior
        string found = "";

        foreach (var id in letter)
        {
            found = id.Value;
        }

        return found;
    }

    List<StrokeData> GetStrokeData(string numRandom)
    {
        var hiragana = xmlDoc
            .Element("hiragana")
            .Elements("id")
            .First(e => (string)e.Attribute("cod") == numRandom);

        var strokeElements = hiragana
            .Element("strokes")
            .Elements("stroke");

        List<StrokeData> result = new List<StrokeData>();

        foreach (var stroke in strokeElements)
        {
            var method = System.Enum.Parse<Image.FillMethod>(
                (string)stroke.Element("fillMethod")
            );

            var data = new StrokeData
            {
                fillMethod = method,
                fillOrigin = int.Parse(
                    (string)stroke.Element("fillOrigin")
                )
            };

            if (method == Image.FillMethod.Radial360)
            {
                data.clockwise = bool.Parse(
                    (string)stroke.Element("clockwise")
                );
            }

            result.Add(data);
        }

        return result;
    }

    //loads the hiragana sprite successively and in order
    IEnumerator ImageLoads(string numRandom, int nStrokes, string nLetter)
    {
        isDrawing = true;
        SetAnswersInteractable(false);

        stroke0.fillAmount = 0;
        stroke1.fillAmount = 0;
        stroke2.fillAmount = 0;
        stroke3.fillAmount = 0;
        apostrophe.fillAmount = 0;
        circle.fillAmount = 0;

        List<StrokeData> strokes = GetStrokeData(numRandom);

        for (int i = 0; i <= (nStrokes - 1); i++)
        {
            if(i == 0)
            {
                stroke0.fillMethod = strokes[i].fillMethod;
                stroke0.fillOrigin = strokes[i].fillOrigin;
                stroke0.fillClockwise = strokes[i].clockwise;

                stroke0.sprite = Resources.Load<Sprite>("Sprites/Hiragana/" + nLetter + i);
                while (stroke0.fillAmount < 1)
                {
                    stroke0.fillAmount += 0.1f;
                    yield return new WaitForSeconds(speedPaint);
                }
                yield return new WaitForSeconds(0.3f);
                Debug.Log("primer trazo dibujado");
            }
            if (i == 1)
            {
                stroke1.fillMethod = strokes[i].fillMethod;
                stroke1.fillOrigin = strokes[i].fillOrigin;
                stroke1.fillClockwise = strokes[i].clockwise;

                stroke1.sprite = Resources.Load<Sprite>("Sprites/Hiragana/" + nLetter + i);
                while (stroke1.fillAmount < 1)
                {
                    stroke1.fillAmount += 0.1f;
                    yield return new WaitForSeconds(speedPaint);
                }
                yield return new WaitForSeconds(0.3f);
                Debug.Log("segundo trazo dibujado");
            }
            if (i == 2)
            {
                stroke2.fillMethod = strokes[i].fillMethod;
                stroke2.fillOrigin = strokes[i].fillOrigin;
                stroke2.fillClockwise = strokes[i].clockwise;

                stroke2.sprite = Resources.Load<Sprite>("Sprites/Hiragana/" + nLetter + i);
                while (stroke2.fillAmount < 1)
                {
                    stroke2.fillAmount += 0.1f;
                    yield return new WaitForSeconds(speedPaint);
                }
                yield return new WaitForSeconds(0.3f);
                Debug.Log("tercer trazo dibujado");
            }
            if (i == 3)
            {
                stroke3.fillMethod = strokes[i].fillMethod;
                stroke3.fillOrigin = strokes[i].fillOrigin;
                stroke3.fillClockwise = strokes[i].clockwise;

                stroke3.sprite = Resources.Load<Sprite>("Sprites/Hiragana/" + nLetter + i);
                while (stroke3.fillAmount < 1)
                {
                    stroke3.fillAmount += 0.1f;
                    yield return new WaitForSeconds(speedPaint);
                }
                yield return new WaitForSeconds(0.3f);
                Debug.Log("cuarto trazo dibujado");
            }
        }

        if (needApostrophe)
        {
            apostrophe.sprite = Resources.Load<Sprite>("Sprites/apostrophe");
            while (apostrophe.fillAmount < 1)
            {
                apostrophe.fillAmount += 0.1f;
                yield return new WaitForSeconds(speedPaint);
            }
            needApostrophe = false;
            
        }
        if (needCircle)
        {
            circle.sprite = Resources.Load<Sprite>("Sprites/circle");
            while (circle.fillAmount < 1)
            {
                circle.fillAmount += 0.1f;
                yield return new WaitForSeconds(speedPaint);
            }
            needCircle = false;
            
        }

        // Kana terminado: ya se puede responder
        isDrawing = false;
        SetAnswersInteractable(true);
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

        //Pone en 0 los fillAmount de los strokes
        float startTime = Time.time;

        float s0 = stroke0.fillAmount;
        float s1 = stroke1.fillAmount;
        float s2 = stroke2.fillAmount;
        float s3 = stroke3.fillAmount;
        float ap = apostrophe.fillAmount;
        float ci = circle.fillAmount;

        //HAY QUE AÑADIR QUE CAMBIE EL FILL METHOD DE IZQUIERDA A DERECHA  // stroke0.type = Image.Type.Filled;  stroke0.fillMethod = Image.FillMethod.Horizontal; stroke0.fillOrigin = 0;

        while (Time.time - startTime < 0.2f)
        {
            float t = (Time.time - startTime) / 0.2f;

            stroke0.fillAmount = Mathf.Lerp(s0, 0f, t);
            stroke1.fillAmount = Mathf.Lerp(s1, 0f, t);
            stroke2.fillAmount = Mathf.Lerp(s2, 0f, t);
            stroke3.fillAmount = Mathf.Lerp(s3, 0f, t);
            apostrophe.fillAmount = Mathf.Lerp(ap, 0f, t);
            circle.fillAmount = Mathf.Lerp(ci, 0f, t);

            yield return null;
        }

        stroke0.fillAmount = 0f;
        stroke1.fillAmount = 0f;
        stroke2.fillAmount = 0f;
        stroke3.fillAmount = 0f;
        apostrophe.fillAmount = 0f;
        circle.fillAmount = 0f;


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


