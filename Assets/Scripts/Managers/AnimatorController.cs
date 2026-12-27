using System.Collections;
using UnityEngine;

// Da las órdenes de animación al libro (componente Libro) y lleva la cuenta de lo que está girando.
public class AnimatorController : MonoBehaviour
{
    public static AnimatorController Instance { get; private set; }

    private Libro libro;

    // Cuántos pasos de página hay en marcha. El HUD lo usa para esconder la vida mientras gira la hoja.
    private int turnsInProgress = 0;
    public bool IsTurningPages => turnsInProgress > 0;

    [Tooltip("Al volver una página atrás, lo que se espera antes de levantar la hoja, para que se borre la vida")]
    [SerializeField] private float previousPageDelay = 0.25f;

    private int nextRoundTurns = 0;
    private int previousPageTurns = 0;
    private bool leftPageCovered = false;

    // true desde que la hoja de NextRound tapa la página izquierda hasta que termina de girar
    public bool IsLeftPageCovered => leftPageCovered;
    // true si hay en marcha algún giro que no es de NextRound (pasar varias páginas, volver al menú)
    public bool IsTurningOtherPages => turnsInProgress > nextRoundTurns;
    // true mientras una hoja vuelve atrás (PreviousPage)
    public bool IsTurningBack => previousPageTurns > 0;

    // Tipo de las páginas que se ven (o que se verán cuando acabe el giro en marcha)
    private TipoDePagina izquierdaActual = TipoDePagina.Blanca;
    private TipoDePagina derechaActual = TipoDePagina.Blanca;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        libro = FindObjectOfType<Libro>();
        if (libro == null) Debug.LogError("AnimatorController: no hay ningún Libro en la escena");
    }

    // =========================
    // MÉTODOS PÚBLICOS ANIMACIONES LIBRO (API)
    //  Llamadas:
    //      AnimatorController.Instance.AbrirLibro(true);
    //      AnimatorController.Instance.PasarPagina();
    //      AnimatorController.Instance.PasarVariasPaginas();
    //      AnimatorController.Instance.NextRound(TipoDePagina.Blanca, TipoDePagina.Genkouyoshi);
    //      AnimatorController.Instance.PreviousPage(TipoDePagina.Blanca, TipoDePagina.Blanca);
    //      AnimatorController.Instance.VolverAlMenu();
    // =========================

    public void AbrirLibro(bool value, System.Action onComplete = null)
    {
        StartCoroutine(WaitThen(libro.Abrir(value), onComplete));
    }

    public void PasarPagina()
    {
        StartCoroutine(libro.Pasar(izquierdaActual, derechaActual));
    }

    // Pasa una hoja y deja a la vista páginas del mismo tipo que las que había
    public void NextRound(System.Action onComplete = null, System.Action onLeftPageCovered = null)
    {
        NextRound(izquierdaActual, derechaActual, onComplete, onLeftPageCovered);
    }

    // Pasa una hoja y deja a la vista páginas de los tipos 'izquierda' y 'derecha'.
    // onLeftPageCovered se llama cuando la hoja tapa la página izquierda ("Cubre Izquierda" en el componente Libro):
    // sirve para cambiar lo que hay en la página justo en ese momento.
    public void NextRound(TipoDePagina izquierda, TipoDePagina derecha, System.Action onComplete = null, System.Action onLeftPageCovered = null)
    {
        izquierdaActual = izquierda;
        derechaActual = derecha;
        nextRoundTurns++;
        leftPageCovered = false;

        IEnumerator turn = libro.Pasar(izquierda, derecha, () =>
        {
            leftPageCovered = true;
            onLeftPageCovered?.Invoke();
        });

        StartCoroutine(TrackTurn(turn, () =>
        {
            nextRoundTurns--;
            if (nextRoundTurns == 0) leftPageCovered = false;
            onComplete?.Invoke();
        }));
    }

    // Devuelve una hoja hacia atrás. La que se levanta es la página izquierda: lo que haya en ella tiene que borrarse
    // en 'previousPageDelay' (la vida se esconde sola). onRightPageCovered se llama cuando la hoja tapa la derecha.
    public void PreviousPage(TipoDePagina izquierda, TipoDePagina derecha, System.Action onComplete = null, System.Action onRightPageCovered = null)
    {
        izquierdaActual = izquierda;
        derechaActual = derecha;
        previousPageTurns++;
        StartCoroutine(TrackTurn(DelayThen(previousPageDelay, libro.Volver(izquierda, derecha, onRightPageCovered)), () =>
        {
            previousPageTurns--;
            onComplete?.Invoke();
        }));
    }

    public void PasarVariasPaginas(System.Action onComplete = null, System.Action onLeftPageCovered = null)
    {
        izquierdaActual = derechaActual = TipoDePagina.Blanca;
        StartCoroutine(TrackTurn(libro.PasarVarias(TipoDePagina.Blanca, true, onLeftPageCovered), onComplete));
    }

    public void VolverAlMenu(System.Action onComplete = null)
    {
        izquierdaActual = derechaActual = TipoDePagina.Blanca;
        StartCoroutine(TrackTurn(libro.PasarVarias(TipoDePagina.Blanca, false), () =>
        {
            GameManager.Instance.menuIsReady = true;
            onComplete?.Invoke();
        }));
    }

    // =========================
    // COROUTINAS
    // =========================

    // Marca que hay una hoja girando mientras dura 'turn'
    IEnumerator TrackTurn(IEnumerator turn, System.Action onComplete)
    {
        turnsInProgress++;
        try
        {
            yield return turn;
        }
        finally
        {
            turnsInProgress--; // también si se para la corrutina a medias
        }
        onComplete?.Invoke();
    }

    IEnumerator DelayThen(float delay, IEnumerator turn)
    {
        yield return new WaitForSeconds(delay);
        yield return turn;
    }

    IEnumerator WaitThen(IEnumerator wait, System.Action onComplete)
    {
        yield return wait;
        onComplete?.Invoke();
    }
}
