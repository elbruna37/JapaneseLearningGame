using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Uno de los dos tableros del Marubatsu de kana: las líneas, los 9 kana y las marcas ○ y × de una página.
// Solo dibuja; la partida la lleva MarubatsuPage.
public class MarubatsuBoard : MonoBehaviour
{
    [SerializeField] private Image grid;                 // las cuatro líneas del tres en raya
    // Casillas de izquierda a derecha y de arriba abajo
    [SerializeField] private TextMeshProUGUI[] kanaTexts = new TextMeshProUGUI[MarubatsuBoss.Size];
    [SerializeField] private Image[] marks = new Image[MarubatsuBoss.Size];

    [Header("Marcas")]
    [SerializeField] private Sprite maruSprite;
    [SerializeField] private Sprite batsuSprite;
    [SerializeField] private Color playerColor = new Color(0.153f, 0.42f, 0.62f);
    [SerializeField] private Color notebookColor = new Color(0.77f, 0.2f, 0.13f);

    [Header("Aspecto")]
    [SerializeField] private Color kanaColor = new Color(0.11f, 0.153f, 0.2f);
    [Tooltip("Opacidad del kana de una casilla ya ocupada")]
    [SerializeField, Range(0f, 1f)] private float usedKanaAlpha = 0.35f;
    [SerializeField] private float gridTime = 0.5f;
    [SerializeField] private float kanaTime = 0.25f;
    [SerializeField] private float kanaDelay = 0.06f;    // entre un kana y el siguiente
    [SerializeField] private float markTime = 0.35f;

    // Dibuja las líneas y va escribiendo los kana
    public IEnumerator Write(string[] kana)
    {
        Clear();
        if (grid != null)
        {
            grid.enabled = true;
            yield return grid.DOFillAmount(1f, gridTime).SetEase(Ease.InOutSine).SetLink(gameObject).WaitForCompletion();
        }

        for (int i = 0; i < kanaTexts.Length; i++)
        {
            kanaTexts[i].text = kana[i];
            kanaTexts[i].DOFade(1f, kanaTime).SetDelay(i * kanaDelay).SetLink(gameObject);
        }
        yield return new WaitForSeconds(kanaTime + kanaDelay * (kanaTexts.Length - 1));
    }

    public void Place(int cell, bool byPlayer)
    {
        Image mark = marks[cell];
        mark.sprite = byPlayer ? maruSprite : batsuSprite;
        mark.color = byPlayer ? playerColor : notebookColor;
        // El círculo se traza dando la vuelta y la cruz de arriba abajo
        mark.type = Image.Type.Filled;
        mark.fillMethod = byPlayer ? Image.FillMethod.Radial360 : Image.FillMethod.Vertical;
        mark.fillOrigin = byPlayer ? (int)Image.Origin360.Top : (int)Image.OriginVertical.Top;
        mark.fillClockwise = true;
        mark.fillAmount = 0f;
        mark.enabled = true;
        mark.DOFillAmount(1f, markTime).SetEase(Ease.InOutSine).SetLink(gameObject);

        kanaTexts[cell].DOKill();
        kanaTexts[cell].DOFade(usedKanaAlpha, markTime).SetLink(gameObject);
    }

    // Resalta las casillas de la línea ganadora
    public void Highlight(List<int> cells)
    {
        foreach (int cell in cells)
            marks[cell].transform.DOPunchScale(Vector3.one * 0.3f, 0.6f, 4).SetLink(gameObject);
    }

    // Página en blanco
    public void Clear()
    {
        if (grid != null)
        {
            grid.DOKill();
            grid.fillAmount = 0f;
            grid.enabled = false;
        }
        foreach (TextMeshProUGUI text in kanaTexts)
        {
            text.DOKill();
            text.text = "";
            text.color = new Color(kanaColor.r, kanaColor.g, kanaColor.b, 0f);
        }
        foreach (Image mark in marks)
        {
            mark.DOKill();
            mark.transform.DOComplete();
            mark.enabled = false;
        }
    }
}
