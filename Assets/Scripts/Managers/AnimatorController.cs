using System.Collections;
using UnityEngine;

public class AnimatorController : MonoBehaviour
{
    public static AnimatorController Instance { get; private set; }

    private Animator PageAnimator;
    private Animator BookAnimator;

    // Cuántos pasos de página hay en marcha. El HUD lo usa para esconder la vida mientras gira la hoja.
    private int turnsInProgress = 0;
    public bool IsTurningPages => turnsInProgress > 0;

    // Momento del giro de NextRound (0-1) en que la hoja tapa la página izquierda.
    // Ahí se borran las filas, se oculta la página de preguntas y se esconde la vida.
    [SerializeField, Range(0f, 1f)] private float leftPageCoveredAt = 0.5f;
    private int nextRoundTurns = 0;
    private bool leftPageCovered = false;

    // true desde que la hoja de NextRound tapa la página izquierda hasta que termina de girar
    public bool IsLeftPageCovered => leftPageCovered;
    // true si hay en marcha algún giro que no es de NextRound (pasar varias páginas, volver al menú)
    public bool IsTurningOtherPages => turnsInProgress > nextRoundTurns;

    [Header("Paso de página entre rondas")]
    [SerializeField] private string nextRoundState = "Page_016|ultima_pagina";
    [SerializeField] private int nextRoundLayer = 15; // "Capa 15": solo anima la página 16

    private string[] estados = {
        "Page_002|pasar_varias", "Page_003|pasar_varias", "Page_004|pasar_varias",
        "Page_005|pasar_varias", "Page_006|pasar_varias", "Page_007|pasar_varias",
        "Page_008|pasar_varias", "Page_009|pasar_varias", "Page_010|pasar_varias",
        "Page_011|pasar_varias", "Page_012|pasar_varias", "Page_013|pasar_varias",
        "Page_014|pasar_varias", "Page_015|pasar_varias", "Page_016|ultima_pagina"
    };


    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        PageAnimator = GameObject.Find("Paginas").GetComponent<Animator>();
        BookAnimator = GameObject.Find("Cubierta").GetComponent<Animator>();
    }

    // =========================
    // MÉTODOS PÚBLICOS ANIMACIONES LIBRO (API)
    //  Llamadas:
    //      AnimatorController.Instance.AbrirLibro(true);
    //      AnimatorController.Instance.PasarVariasPaginas();
    //      AnimatorController.Instance.PasarPagina();
    //      AnimatorController.Instance.UltimaPagina();
    //      AnimatorController.Instance.NextRound();
    //      AnimatorController.Instance.VolverAlMenu();
    // =========================

    public void AbrirLibro(bool value, System.Action onComplete = null)
    {
        BookAnimator.SetBool("abrir_libro", value);

        if (onComplete != null)
            StartCoroutine(WaitThen(WaitForTriggeredAnimation(BookAnimator), onComplete));
    }

    public void PasarPagina()
    {
        PageAnimator.SetTrigger("pasar_pagina");
    }

    public void UltimaPagina()
    {
        PageAnimator.SetTrigger("ultima_pagina");
    }

    public void NextRound(System.Action onComplete = null)
    {
        // Se reutiliza la página 16 en la capa 15 (la de "ultima_pagina"): empezar el clip
        // desde 0 la devuelve a la derecha y la vuelve a pasar, así el libro no se acaba nunca.
        // Esta capa solo anima la página 16, así que no afecta a la pose de las demás.
        PageAnimator.Play(nextRoundState, nextRoundLayer, 0f);

        nextRoundTurns++;
        leftPageCovered = false;
        StartCoroutine(WaitForLayerProgress(PageAnimator, nextRoundLayer, leftPageCoveredAt, () => leftPageCovered = true));

        StartCoroutine(TrackTurn(WaitForLayer(PageAnimator, nextRoundLayer), () =>
        {
            nextRoundTurns--;
            if (nextRoundTurns == 0) leftPageCovered = false;
            onComplete?.Invoke();
        }));
    }

    // Igual que NextRound, pero además llama a onLeftPageCovered cuando la hoja tapa la página izquierda
    // (leftPageCoveredAt). Sirve para cambiar lo que hay en la página justo en ese momento.
    public void NextRound(System.Action onComplete, System.Action onLeftPageCovered)
    {
        NextRound(onComplete);

        if (onLeftPageCovered != null)
            StartCoroutine(WaitForLayerProgress(PageAnimator, nextRoundLayer, leftPageCoveredAt, onLeftPageCovered));
    }

    public void PasarVariasPaginas(System.Action onComplete = null)
    {
        StartCoroutine(TrackTurn(LunchAnimationsOnTime(null), onComplete));
    }

    public void VolverAlMenu(System.Action onComplete = null)
    {
        Debug.Log("Iniciando pasado de paginas invertido");
        StartCoroutine(TrackTurn(ReverseAnimationsInTime(null), onComplete));
    }

    // =========================
    // COROUTINAS
    // =========================

    IEnumerator LunchAnimationsOnTime(System.Action onComplete)
    {
        float tiempoInicial = Time.time;

        for (int i = 0; i < estados.Length; i++)
        {
            int capa = i + 1;
            float tiempoObjetivo = tiempoInicial + (i * 0.1f);

            while (Time.time < tiempoObjetivo)
                yield return null;

            PageAnimator.Play(estados[i], capa);
        }

        // Esperar a que termine la última página (antes se avisaba cuando empezaba)
        yield return WaitForLayer(PageAnimator, estados.Length);

        onComplete?.Invoke();
    }

    public IEnumerator ReverseAnimationsInTime(System.Action onComplete)
    {
        float tiempoInicial = Time.time;

        for (int i = estados.Length - 1; i >= 0; i--)
        {
            int capa = i + 1;
            float tiempoObjetivo = tiempoInicial + ((estados.Length - 1 - i) * 0.1f);

            while (Time.time < tiempoObjetivo)
                yield return null;

            PageAnimator.Play(estados[i] + " reverse", capa);
        }

        // La última en lanzarse es la de la capa 1
        yield return WaitForLayer(PageAnimator, 1);

        GameManager.Instance.menuIsReady = true;
        onComplete?.Invoke();
    }

    // =========================
    // ESPERAS A QUE TERMINE UNA ANIMACIÓN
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

    // Espera a que termine el estado que acaba de lanzarse con Play en una capa
    IEnumerator WaitForLayer(Animator anim, int layer, float maxWait = 5f)
    {
        yield return null; // el Play se aplica en el siguiente update del Animator

        float start = Time.time;

        // Si se relanza el mismo estado (NextRound reutiliza la página 16), en este frame la capa
        // aún puede dar el clip anterior ya terminado (normalizedTime >= 1). Esperar a que reinicie.
        while (anim.GetCurrentAnimatorStateInfo(layer).normalizedTime >= 1f && Time.time - start < 0.5f)
            yield return null;
        int playing = anim.GetCurrentAnimatorStateInfo(layer).fullPathHash;

        while (Time.time - start < maxWait)
        {
            AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(layer);
            if (info.fullPathHash != playing || info.normalizedTime >= 1f)
                break;

            yield return null;
        }
    }

    // Espera a que el estado recién lanzado en una capa llegue a 'fraction' (0-1) y llama a onReached
    IEnumerator WaitForLayerProgress(Animator anim, int layer, float fraction, System.Action onReached, float maxWait = 5f)
    {
        yield return null; // el Play se aplica en el siguiente update del Animator

        float start = Time.time;

        // Igual que en WaitForLayer: si se relanza el mismo estado, esperar a que reinicie
        while (anim.GetCurrentAnimatorStateInfo(layer).normalizedTime >= 1f && Time.time - start < 0.5f)
            yield return null;

        while (anim.GetCurrentAnimatorStateInfo(layer).normalizedTime < fraction && Time.time - start < maxWait)
            yield return null;

        onReached?.Invoke();
    }

    // Espera a que termine la animación que lanza un trigger o un bool, en las capas que se muevan.
    // Si ninguna capa cambia de estado en 1 segundo (no había transición), no espera más.
    IEnumerator WaitForTriggeredAnimation(Animator anim, float maxWait = 5f)
    {
        int layers = anim.layerCount;
        int[] before = new int[layers];
        for (int i = 0; i < layers; i++)
            before[i] = anim.GetCurrentAnimatorStateInfo(i).fullPathHash;

        float start = Time.time;
        var moving = new System.Collections.Generic.List<int>();

        // 1) Detectar qué capas arrancan
        while (moving.Count == 0 && Time.time - start < 1f)
        {
            yield return null;
            for (int i = 0; i < layers; i++)
            {
                if (anim.IsInTransition(i) || anim.GetCurrentAnimatorStateInfo(i).fullPathHash != before[i])
                    moving.Add(i);
            }
        }

        // 2) Esperar a que cada una termine su transición y su clip
        foreach (int layer in moving)
        {
            while (anim.IsInTransition(layer) && Time.time - start < maxWait)
                yield return null;

            int playing = anim.GetCurrentAnimatorStateInfo(layer).fullPathHash;

            while (Time.time - start < maxWait)
            {
                AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(layer);
                if (info.fullPathHash != playing || info.normalizedTime >= 1f)
                    break;

                yield return null;
            }
        }
    }
}