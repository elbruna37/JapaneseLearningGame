using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;


    public bool isGameOver = true;
    public bool backToMenu = false;
    public bool isInMenu = true;
    public bool canPaint = false;

    public int life = 10;

    // Se lanza una vez cuando la vida llega a 0. HUDManager lo escucha para mostrar el game over.
    public event System.Action GameOver;

    //bools de control
    public bool menuIsReady;

    [SerializeField] private float delayBeforeOpenBook = 1.5f;
    [SerializeField] private float delayBeforeFirstQuestion = 0.5f;


    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }

        Application.targetFrameRate = 60;

        life = 10;
    }

    private void Update()
    {

        if (life <= 0)
        {
            isGameOver = true;
            backToMenu = true;
            life = 10;

            GameOver?.Invoke();
        }
    }
    public void LoadNextScene()
    {
        StartCoroutine(LoadNextSceneAndOpenBook());
    }

    IEnumerator LoadNextSceneAndOpenBook()
    {
        // Cargar la siguiente escena en el build settings y esperar a que esté lista
        // (antes se esperaban 1,5 s fijos contando desde el LoadScene)
        int currentSceneIndex = SceneManager.GetActiveScene().buildIndex;
        AsyncOperation load = SceneManager.LoadSceneAsync(currentSceneIndex + 1);

        while (!load.isDone)
            yield return null;

        // Pausa estética antes de abrir el libro, ya con la escena cargada
        yield return new WaitForSeconds(delayBeforeOpenBook);

        // Abrir el libro y esperar a que termine la animación (antes: 2 s fijos)
        bool bookOpened = false;
        AnimatorController.Instance.AbrirLibro(true, () => bookOpened = true);

        while (!bookOpened)
            yield return null;

        AnimatorController.Instance.PasarPagina();

        menuIsReady = true;
    }

    // Lo llama HUDManager cuando la página de preguntas ya está a la vista.
    // Antes el temporizador (3 s) arrancaba en StartTutorial, mientras el jugador
    // aún estaba en el selector de nivel.
    public void StartQuestions()
    {
        StartCoroutine(WaitToPaint());
    }

    IEnumerator WaitToPaint()
    {
        yield return new WaitForSeconds(delayBeforeFirstQuestion);

        if (!isGameOver)
            canPaint = true;
    }
}
