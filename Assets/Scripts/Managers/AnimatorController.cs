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

    private int nextRoundTurns = 0;
    private bool leftPageCovered = false;

    // true desde que la hoja de NextRound tapa la página izquierda hasta que termina de girar
    public bool IsLeftPageCovered => leftPageCovered;
    // true si hay en marcha algún giro que no es de NextRound (pasar varias páginas, volver al menú)
    public bool IsTurningOtherPages => turnsInProgress > nextRoundTurns;

    // Tipo de las páginas que se ven (o que se verán cuando acabe el giro en marcha)
    private TipoDePagina paginaActual = TipoDePagina.Blanca;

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
    //      AnimatorController.Instance.NextRound(TipoDePagina.Genkouyoshi);
    //      AnimatorController.Instance.VolverAlMenu();
    // =========================

    public void AbrirLibro(bool value, System.Action onComplete = null)
    {
        StartCoroutine(WaitThen(libro.Abrir(value), onComplete));
    }

    public void PasarPagina()
    {
        StartCoroutine(libro.Pasar(paginaActual));
    }

    // Pasa una hoja y deja a la vista páginas del mismo tipo que las que había
    public void NextRound(System.Action onComplete = null, System.Action onLeftPageCovered = null)
    {
        NextRound(paginaActual, onComplete, onLeftPageCovered);
    }

    // Pasa una hoja y deja a la vista páginas del tipo 'pagina'.
    // onLeftPageCovered se llama cuando la hoja tapa la página izquierda ("Cubre Izquierda" en el componente Libro):
    // sirve para cambiar lo que hay en la página justo en ese momento.
    public void NextRound(TipoDePagina pagina, System.Action onComplete = null, System.Action onLeftPageCovered = null)
    {
        paginaActual = pagina;
        nextRoundTurns++;
        leftPageCovered = false;

        IEnumerator turn = libro.Pasar(pagina, () =>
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

    public void PasarVariasPaginas(System.Action onComplete = null)
    {
        paginaActual = TipoDePagina.Blanca;
        StartCoroutine(TrackTurn(libro.PasarVarias(paginaActual, true), onComplete));
    }

    public void VolverAlMenu(System.Action onComplete = null)
    {
        paginaActual = TipoDePagina.Blanca;
        StartCoroutine(TrackTurn(libro.PasarVarias(paginaActual, false), () =>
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

    IEnumerator WaitThen(IEnumerator wait, System.Action onComplete)
    {
        yield return wait;
        onComplete?.Invoke();
    }
}
