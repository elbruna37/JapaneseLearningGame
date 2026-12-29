using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Lo que comparten las páginas de los jefes (MarubatsuPage y BokeshiPage): los corazones a lápiz, que son las rondas
// que quedan y se van tachando al ganarlas, el mensaje, el temporizador con el reloj de arena y la goma del escritorio.
// BossLevel pone en marcha la del jefe que toca con Begin.
public abstract class BossPage : MonoBehaviour
{
    [Header("Común a los jefes")]
    [Tooltip("Un corazón a lápiz por ronda, y el tachón que le va encima al ganarla")]
    [SerializeField] private Image[] hearts;
    [SerializeField] private Image[] heartCrosses;
    [SerializeField] private float heartTime = 0.4f;
    [SerializeField] protected TextMeshProUGUI messageText;
    [SerializeField] private TextMeshProUGUI timerText;
    [Tooltip("Opcional: si se deja vacío, se busca en la escena")]
    [SerializeField] private RelojDeArena hourglass;
    [Tooltip("La goma de la mesa, que borra las páginas entre rondas")]
    [SerializeField] protected DeskEraser deskEraser;

    // Juega el jefe entero. 'onDefeated' se llama al ganar la última ronda
    public abstract void Begin(System.Action onDefeated);

    // Para la partida y deja las páginas en blanco
    public virtual void Clear()
    {
        StopAllCoroutines();
        HideTimer();
        if (deskEraser != null) deskEraser.ReturnHome();
        messageText.text = "";
        foreach (Image image in hearts) Hide(image);
        foreach (Image image in heartCrosses) Hide(image);
    }

    // =========================
    // CORAZONES
    // =========================

    protected void DrawHearts(int rounds)
    {
        for (int i = 0; i < hearts.Length; i++)
        {
            Hide(heartCrosses[i]);
            Hide(hearts[i]);
            if (i < rounds) Draw(hearts[i], i * heartTime * 0.5f);
        }
    }

    protected void CrossHeart(int round)
    {
        if (round < heartCrosses.Length) Draw(heartCrosses[round], 0f);
    }

    void Draw(Image image, float delay)
    {
        image.DOKill();
        image.enabled = true;
        image.fillAmount = 0f;
        image.DOFillAmount(1f, heartTime).SetDelay(delay).SetEase(Ease.InOutSine).SetLink(gameObject);
    }

    static void Hide(Image image)
    {
        image.DOKill();
        image.enabled = false;
    }

    // =========================
    // TEMPORIZADOR
    // =========================

    // Cuenta atrás de 'seconds' que acaba antes si 'answered' pasa a ser true
    protected IEnumerator Countdown(float seconds, System.Func<bool> answered)
    {
        if (hourglass == null) hourglass = FindAnyObjectByType<RelojDeArena>();

        // Mientras el reloj de arena se da la vuelta ya se puede responder: ese tiempo no se descuenta
        if (hourglass != null)
        {
            hourglass.Flip();
            while (hourglass.IsFlipping && !answered()) yield return null;
            if (!answered()) hourglass.StartSand(seconds);
        }

        if (timerText != null) timerText.gameObject.SetActive(!answered());
        while (seconds > 0f && !answered())
        {
            if (timerText != null) timerText.text = Mathf.CeilToInt(seconds).ToString();
            if (hourglass != null) hourglass.SetPaused(BookmarkPlay.Busy);
            if (!BookmarkPlay.Busy) seconds -= Time.deltaTime;
            yield return null;
        }
        HideTimer();
    }

    void HideTimer()
    {
        if (timerText != null) timerText.gameObject.SetActive(false);
        if (hourglass != null) hourglass.Finish();
    }
}
