using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

// Muestra la moneda de la partida (monedas de 5 yenes): un contador opcional y, si se asigna el modelo,
// las monedas apiladas sobre el escritorio. Cada moneda ganada cae sobre el montón; al gastar, desaparecen.
// Escucha Economy.CurrencyChanged, así que basta con ponerlo en la escena.
public class CurrencyHUD : MonoBehaviour
{
    [Header("Contador (opcional)")]
    [SerializeField] private TextMeshProUGUI amountText;
    [SerializeField] private string format = "{0}";
    [SerializeField] private float punchScale = 0.25f;

    [Header("Monedas en el escritorio (opcional)")]
    [Tooltip("Modelo de la moneda de 5 yenes")]
    [SerializeField] private GameObject coinPrefab;
    [Tooltip("Punto del escritorio donde se apilan las monedas")]
    [SerializeField] private Transform coinPile;
    [SerializeField] private int maxCoinsShown = 20;       // a partir de aquí solo sube el contador
    [SerializeField] private float coinThickness = 0.002f; // altura de cada moneda en el montón
    [SerializeField] private float scatter = 0.01f;        // desorden horizontal del montón
    [SerializeField] private float dropHeight = 0.15f;     // desde dónde cae cada moneda
    [SerializeField] private float dropTime = 0.35f;
    [SerializeField] private float delayBetweenCoins = 0.12f;

    private readonly List<GameObject> coins = new List<GameObject>();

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
        SyncCoins(total, false);
    }

    void OnCurrencyChanged(int total, int delta)
    {
        UpdateText(total, delta != 0);
        SyncCoins(total, delta > 0);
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
    void SyncCoins(int total, bool animate)
    {
        if (coinPrefab == null || coinPile == null) return;

        int target = Mathf.Clamp(total, 0, maxCoinsShown);

        // Gastar: se quitan las de arriba del montón
        while (coins.Count > target)
        {
            GameObject top = coins[coins.Count - 1];
            coins.RemoveAt(coins.Count - 1);
            if (top != null)
            {
                top.transform.DOKill();
                Destroy(top);
            }
        }

        // Ganar: caen una detrás de otra
        int added = 0;
        while (coins.Count < target)
        {
            GameObject coin = Instantiate(coinPrefab, coinPile);
            Vector3 rest = new Vector3(Random.Range(-scatter, scatter), coins.Count * coinThickness, Random.Range(-scatter, scatter));
            coin.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            coins.Add(coin);

            if (animate)
            {
                coin.transform.localPosition = rest + Vector3.up * dropHeight;
                coin.transform.DOLocalMove(rest, dropTime)
                    .SetDelay(added * delayBetweenCoins)
                    .SetEase(Ease.OutBounce)
                    .SetLink(coin);
            }
            else
            {
                coin.transform.localPosition = rest;
            }
            added++;
        }
    }
}
