using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

// Muestra la moneda de la partida (monedas de 5 yenes): un contador opcional y las monedas sobre el escritorio.
// Cada yen ganado cae al lado izquierdo del libro y se va amontonando; al gastar, desaparecen las de arriba.
// Escucha Economy.CurrencyChanged, así que basta con tenerlo en la escena (objeto "Coins").
//
// Si el prefab de la moneda tiene Rigidbody, las monedas caen con físicas y se amontonan solas.
// Cuando una se queda quieta pasa a kinemática, para que un montón grande no cueste rendimiento.
// Sin Rigidbody, se apilan con una animación (sin físicas).
public class CurrencyHUD : MonoBehaviour
{
    [Header("Contador (opcional)")]
    [SerializeField] private TextMeshProUGUI amountText;
    [SerializeField] private string format = "{0}";
    [SerializeField] private float punchScale = 0.25f;

    [Header("Monedas")]
    [Tooltip("Prefab de la moneda de 5 yenes")]
    [SerializeField] private GameObject coinPrefab;
    [Tooltip("Opcional: punto donde caen las monedas. Si se deja vacío, se calcula junto al borde exterior de la página izquierda")]
    [SerializeField] private Transform coinPile;
    [Tooltip("Distancia desde el borde exterior de la página izquierda, en anchos de página (0 = justo en el borde)")]
    [SerializeField] private float offsetFromPage = 0.25f;
    [Tooltip("Desplazamiento extra hacia arriba (+) o hacia abajo (-) de la página, en altos de página")]
    [SerializeField] private float offsetAlongPage = 0f;
    [SerializeField] private int maxCoinsShown = 30;       // a partir de aquí solo sube el contador
    [Tooltip("Radio del círculo en el que caen las monedas, en unidades del mundo. Caen más en el centro que en el borde, así el montón sale en forma de pirámide")]
    [SerializeField] private float spawnRadius = 0.08f;
    [SerializeField] private float dropHeight = 0.3f;      // altura desde la que caen
    [SerializeField] private float delayBetweenCoins = 0.15f;
    [Tooltip("Segundos que tarda cada moneda en encogerse hasta desaparecer al gastar")]
    [SerializeField] private float disappearTime = 1f;
    [Tooltip("Segundos entre que empieza a desaparecer una moneda y la siguiente (de la más alta a la más baja)")]
    [SerializeField] private float delayBetweenDisappear = 0.2f;

    [Header("Físicas")]
    [Tooltip("Segundos máximos que una moneda tiene físicas activas antes de quedarse quieta")]
    [SerializeField] private float maxSettleTime = 3f;

    [Header("Sin físicas (si el prefab no tiene Rigidbody)")]
    [SerializeField] private float coinThickness = 0.002f;
    [SerializeField] private float dropTime = 0.35f;

    class Coin
    {
        public GameObject go;
        public Rigidbody body;
        public float spawnTime;
        public bool settled;
    }

    private readonly List<Coin> coins = new List<Coin>();
    private int pendingDrops = 0;   // monedas que todavía van a caer (salen una detrás de otra)
    private float nextDropTime = 0f;
    private float nextDisappearTime = 0f; // cuándo puede empezar a desaparecer la siguiente moneda

    void OnEnable()
    {
        Economy.CurrencyChanged += OnCurrencyChanged;
    }

    void OnDisable()
    {
        Economy.CurrencyChanged -= OnCurrencyChanged;
    }

    void Start()
    {
        int total = GameManager.Instance != null ? GameManager.Instance.run.currency : 0;
        UpdateText(total, false);
        SyncCoins(total);
    }

    void Update()
    {
        // Monedas pendientes: caen una detrás de otra
        if (pendingDrops > 0 && Time.time >= nextDropTime)
        {
            pendingDrops--;
            SpawnCoin();
            nextDropTime = Time.time + delayBetweenCoins;
        }

        // Las monedas que ya se han parado dejan de simular físicas
        foreach (Coin c in coins)
        {
            if (c.settled || c.body == null) continue;
            if (c.body.IsSleeping() || Time.time - c.spawnTime > maxSettleTime)
            {
                c.body.isKinematic = true;
                c.settled = true;
            }
        }
    }

    void OnCurrencyChanged(int total, int delta)
    {
        UpdateText(total, delta != 0);
        SyncCoins(total);
    }

    void UpdateText(int total, bool animate)
    {
        if (amountText == null) return;
        amountText.text = string.Format(format, total);

        if (animate && punchScale > 0f)
        {
            amountText.transform.DOKill(true);
            amountText.transform.DOPunchScale(Vector3.one * punchScale, 0.3f).SetLink(amountText.gameObject);
        }
    }

    // Deja en el escritorio tantas monedas como yenes haya (hasta maxCoinsShown)
    void SyncCoins(int total)
    {
        if (coinPrefab == null) return;

        int target = Mathf.Clamp(total, 0, maxCoinsShown);
        int shown = coins.Count + pendingDrops;

        if (shown < target)
        {
            if (pendingDrops == 0) nextDropTime = Time.time;
            pendingDrops += target - shown;
            return;
        }

        // Gastar: primero se cancelan las que aún no han caído y después se quitan las de más arriba
        int toRemove = shown - target;
        int cancel = Mathf.Min(toRemove, pendingDrops);
        pendingDrops -= cancel;
        toRemove -= cancel;

        // De la más alta a la más baja, una detrás de otra
        coins.RemoveAll(c => c.go == null);
        coins.Sort((a, b) => b.go.transform.position.y.CompareTo(a.go.transform.position.y));
        int count = Mathf.Min(toRemove, coins.Count);
        List<Coin> removed = coins.GetRange(0, count);
        coins.RemoveRange(0, count);

        foreach (Coin c in removed)
        {
            // Si aún están desapareciendo las de un gasto anterior, estas esperan su turno
            float delay = Mathf.Max(0f, nextDisappearTime - Time.time);
            Disappear(c, delay);
            nextDisappearTime = Time.time + delay + delayBetweenDisappear;
        }
    }

    void SpawnCoin()
    {
        Vector3 basePos = DropPoint();
        Vector2 offset = PyramidOffset() * spawnRadius;
        Vector3 pos = basePos + new Vector3(offset.x, dropHeight, offset.y);
        Quaternion rot = Random.rotation; // rotación totalmente aleatoria: la moneda cae de cualquier forma

        GameObject go = Instantiate(coinPrefab, pos, rot, transform);
        Coin coin = new Coin { go = go, body = go.GetComponent<Rigidbody>(), spawnTime = Time.time };
        coins.Add(coin);

        if (coin.body == null)
        {
            // Sin físicas: se apila con una animación
            Vector3 rest = basePos + Vector3.up * ((coins.Count - 1) * coinThickness);
            go.transform.rotation = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
            go.transform.DOMove(rest, dropTime).SetEase(Ease.OutBounce).SetLink(go);
            coin.settled = true;
        }
    }

    // Punto al azar dentro de un círculo de radio 1, más probable cuanto más cerca del centro
    // (la probabilidad baja en línea recta hacia el borde: un cono). Así el montón crece como una pirámide.
    static Vector2 PyramidOffset()
    {
        float r = 1f - Mathf.Sqrt(Random.value);
        float angle = Random.value * Mathf.PI * 2f;
        return new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);
    }

    // Encoge la moneda hasta 0 en disappearTime segundos (tras 'delay') y después la destruye
    void Disappear(Coin coin, float delay)
    {
        if (coin.go == null) return;

        // Quieta mientras se encoge, para que no ruede ni empuje a las demás
        if (coin.body != null) coin.body.isKinematic = true;
        coin.settled = true;

        GameObject go = coin.go;
        go.transform.DOKill();
        go.transform.DOScale(Vector3.zero, disappearTime)
            .SetDelay(delay)
            .SetEase(Ease.InQuad)
            .SetLink(go)
            .OnComplete(() => Destroy(go));
    }

    // Para probar en el editor: clic derecho en el componente (con el juego en marcha)
    [ContextMenu("Probar: ganar 1 yen")]
    void DebugEarnOne() => Economy.Earn(GameManager.Instance.run, 1, "prueba");

    [ContextMenu("Probar: ganar 5 yenes")]
    void DebugEarnFive() => Economy.Earn(GameManager.Instance.run, 5, "prueba");

    [ContextMenu("Probar: gastar 3 yenes")]
    void DebugSpendThree() => Economy.TrySpend(GameManager.Instance.run, 3);

    // Dónde caen las monedas: el punto asignado o, si no hay, junto al borde exterior de la página izquierda
    Vector3 DropPoint()
    {
        if (coinPile != null) return coinPile.position;

        RectTransform page = FindLeftPage();
        if (page == null) return transform.position;

        Vector3[] c = new Vector3[4];      // 0 abajo-izq, 1 arriba-izq, 2 arriba-der, 3 abajo-der
        page.GetWorldCorners(c);
        Vector3 outward = c[0] - c[3];     // del lomo hacia fuera (la página izquierda tiene el lomo a su derecha)
        Vector3 along = c[1] - c[0];       // de abajo a arriba de la página
        Vector3 outerEdge = (c[0] + c[1]) * 0.5f;

        Vector3 point = outerEdge + outward * offsetFromPage + along * offsetAlongPage;
        point.y = Mathf.Min(c[0].y, c[1].y, c[2].y, c[3].y);
        return point;
    }

    static RectTransform cachedPage;

    static RectTransform FindLeftPage()
    {
        if (cachedPage != null) return cachedPage;
        if (HUDManager.Instance == null || HUDManager.Instance.canvasTutorial == null) return null;

        Transform t = HUDManager.Instance.canvasTutorial.transform.Find("LeftPageCanvas");
        cachedPage = t as RectTransform;
        return cachedPage;
    }
}
