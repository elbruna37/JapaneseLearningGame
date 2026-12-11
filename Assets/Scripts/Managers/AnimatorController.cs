using System.Collections;
using UnityEngine;

public class AnimatorController : MonoBehaviour
{
    public static AnimatorController Instance { get; private set; }

    private Animator PageAnimator;
    private Animator BookAnimator;

    [Header("Paso de página al elegir tipo de nivel")]
    [SerializeField] private string nextRoundState = "Page_017|next_round";
    [SerializeField] private int nextRoundLayer = 0; // Base Layer: el único que tiene ese estado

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
        // El trigger "next_round" no tiene transiciones en PageAnimator, así que no hacía nada.
        // Se lanza el estado directamente con Play, igual que en PasarVariasPaginas.
        // Estado y capa se pueden cambiar en el inspector si no es la página correcta.
        PageAnimator.Play(nextRoundState, nextRoundLayer, 0f);

        // Avisar cuando termine de pasar la página
        StartCoroutine(WaitThen(WaitForLayer(PageAnimator, nextRoundLayer), onComplete));
    }

    public void PasarVariasPaginas(System.Action onComplete = null)
    {
        StartCoroutine(LunchAnimationsOnTime(onComplete));
    }

    public void VolverAlMenu(System.Action onComplete = null)
    {
        Debug.Log("Iniciando pasado de paginas invertido");
        StartCoroutine(ReverseAnimationsInTime(onComplete));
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
        int playing = anim.GetCurrentAnimatorStateInfo(layer).fullPathHash;

        while (Time.time - start < maxWait)
        {
            AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(layer);
            if (info.fullPathHash != playing || info.normalizedTime >= 1f)
                break;

            yield return null;
        }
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