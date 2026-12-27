using System.Collections;
using UnityEngine;

// Da las órdenes de animación al libro (componente Libro) y lleva la cuenta de lo que está girando.
public class AnimatorController : MonoBehaviour
{
    public static AnimatorController Instance { get; private set; }

    private Libro libro;

    // Cuántos pasos de página hay en marcha. Mientras tanto no se puede pulsar nada de las páginas.
    private int turnsInProgress = 0;
    public bool IsTurningPages => turnsInProgress > 0;

    // true desde que los Canvas ya son los de las páginas nuevas (todavía sin verse) hasta que termina el giro
    public bool IsPageChanged { get; private set; }
    // true mientras se pasan muchas hojas: del menú al juego o al revés
    public bool IsTurningManyPages { get; private set; }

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
    //      AnimatorController.Instance.PasarVariasPaginas(CambiarPaginas);
    //      AnimatorController.Instance.NextRound(TipoDePagina.Blanca, TipoDePagina.Genkouyoshi, CambiarPaginas);
    //      AnimatorController.Instance.PreviousPage(TipoDePagina.Blanca, TipoDePagina.Blanca, CambiarPaginas);
    //      AnimatorController.Instance.VolverAlMenu(CambiarPaginas);
    // =========================

    public void AbrirLibro(bool value, System.Action onComplete = null)
    {
        StartCoroutine(WaitThen(libro.Abrir(value), onComplete));
    }

    // En todos los giros:
    // - 'changePages' pone el contenido de las páginas nuevas (activa sus Canvas y quita los de antes). Se llama antes de
    //   girar y no se ve: el papel lleva impreso lo que había y lo que habrá, así que no hace falta borrar nada antes.
    // - 'onComplete' se llama al terminar, cuando ya se ven los Canvas de verdad y se pueden pulsar.
    // Para los objetos 3D de la página derecha, que no van impresos:
    // - 'onLift' (NextRound) se llama cuando la hoja empieza a levantarse de encima de ellos.
    // - 'onCovered' (PreviousPage) se llama cuando la hoja ya los tapa ("Cubre Izquierda" en el componente Libro).

    public void PasarPagina()
    {
        Turn(libro.Pasar(izquierdaActual, derechaActual));
    }

    // Pasa una hoja y deja a la vista páginas del mismo tipo que las que había
    public void NextRound(System.Action changePages, System.Action onComplete = null, System.Action onLift = null)
    {
        NextRound(izquierdaActual, derechaActual, changePages, onComplete, onLift);
    }

    // Pasa una hoja y deja a la vista páginas de los tipos 'izquierda' y 'derecha'
    public void NextRound(TipoDePagina izquierda, TipoDePagina derecha, System.Action changePages, System.Action onComplete = null, System.Action onLift = null)
    {
        izquierdaActual = izquierda;
        derechaActual = derecha;
        Turn(libro.Pasar(izquierda, derecha, Changing(changePages), onLift), onComplete);
    }

    // Devuelve una hoja hacia atrás: se levanta la página izquierda y cae sobre la derecha
    public void PreviousPage(TipoDePagina izquierda, TipoDePagina derecha, System.Action changePages, System.Action onComplete = null, System.Action onCovered = null)
    {
        izquierdaActual = izquierda;
        derechaActual = derecha;
        Turn(libro.Volver(izquierda, derecha, Changing(changePages), onCovered), onComplete);
    }

    public void PasarVariasPaginas(System.Action changePages, System.Action onComplete = null)
    {
        TurnMany(true, changePages, onComplete);
    }

    public void VolverAlMenu(System.Action changePages, System.Action onComplete = null)
    {
        TurnMany(false, changePages, () =>
        {
            GameManager.Instance.menuIsReady = true;
            onComplete?.Invoke();
        });
    }

    void TurnMany(bool adelante, System.Action changePages, System.Action onComplete)
    {
        izquierdaActual = derechaActual = TipoDePagina.Blanca;
        IsTurningManyPages = true;
        Turn(libro.PasarVarias(TipoDePagina.Blanca, adelante, Changing(changePages)), () =>
        {
            IsTurningManyPages = false;
            onComplete?.Invoke();
        });
    }

    System.Action Changing(System.Action changePages) => () =>
    {
        IsPageChanged = true;
        changePages?.Invoke();
    };

    // =========================
    // COROUTINAS
    // =========================

    void Turn(IEnumerator turn, System.Action onComplete = null) => StartCoroutine(TrackTurn(turn, onComplete));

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
            IsPageChanged = false;
        }
        onComplete?.Invoke();
    }

    IEnumerator WaitThen(IEnumerator wait, System.Action onComplete)
    {
        yield return wait;
        onComplete?.Invoke();
    }
}
