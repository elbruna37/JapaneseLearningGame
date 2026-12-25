using System;
using DG.Tweening;
using UnityEngine;

// Goma del escritorio. Para borrar, salta hasta la hoja, la frota de izquierda a derecha y vuelve sola a su sitio.
// Todo son animaciones de DOTween. Va en el modelo de la goma: X es el largo, Y el grosor y Z el ancho.
public class DeskEraser : MonoBehaviour
{
    [Header("Ir y volver (DOTween)")]
    [SerializeField] private float travelTime = 0.35f;
    [SerializeField] private float returnTime = 0.45f;
    [Tooltip("Altura del arco al ir y al volver")]
    [SerializeField] private float jumpHeight = 0.3f;

    [Header("Borrar")]
    [Tooltip("Veces que sube y baja mientras cruza lo que borra")]
    [SerializeField] private float rubs = 3f;
    [Tooltip("Grados que gira a un lado y a otro al frotar")]
    [SerializeField] private float rubAngle = 6f;
    [Tooltip("Grados que se inclina, para frotar con el canto y no con toda la cara")]
    [SerializeField] private float tilt = 12f;

    public float TravelTime => travelTime;
    public bool IsHome { get; private set; } = true;

    private Vector3 homePosition;
    private Quaternion homeRotation;
    private Vector3 halfSize;      // medio largo, medio grosor y medio ancho, en unidades del mundo
    private Sequence sequence;
    private bool returning;

    // Zona que se está borrando
    private Vector3 center, across, along, normal;
    private Quaternion flat;

    void Awake()
    {
        homePosition = transform.position;
        homeRotation = transform.rotation;
        halfSize = Vector3.Scale(GetComponent<MeshFilter>().sharedMesh.bounds.extents, transform.lossyScale);
    }

    // Borra 'area' en 'duration' segundos, sin contar el viaje. 'onProgress' recibe lo borrado, de 0 a 1.
    // La animación que devuelve acaba al terminar de borrar; la vuelta a su sitio va aparte.
    public Tween Erase(RectTransform area, float duration, Action<float> onProgress)
    {
        sequence.Kill();
        IsHome = false;
        returning = false;
        ReadArea(area);

        sequence = DOTween.Sequence().SetLink(gameObject);
        sequence.Append(transform.DOJump(RubPosition(0f), jumpHeight, 1, travelTime).SetEase(Ease.InOutQuad));
        sequence.Join(transform.DORotateQuaternion(RubRotation(0f), travelTime).SetEase(Ease.InOutQuad));
        sequence.Append(DOVirtual.Float(0f, 1f, duration, t =>
        {
            transform.SetPositionAndRotation(RubPosition(t), RubRotation(t));
            onProgress(t);
        }).SetEase(Ease.Linear));
        sequence.OnComplete(ReturnHome);
        return sequence;
    }

    // Vuelve a su sitio. Si estaba borrando, lo deja a medias
    public void ReturnHome()
    {
        if (IsHome || returning) return;
        returning = true;

        // Al llamarse desde el final del borrado, la secuencia anterior ya se elimina sola
        if (sequence.IsActive() && !sequence.IsComplete()) sequence.Kill();

        sequence = DOTween.Sequence().SetLink(gameObject);
        sequence.Append(transform.DOJump(homePosition, jumpHeight, 1, returnTime).SetEase(Ease.InOutQuad));
        sequence.Join(transform.DORotateQuaternion(homeRotation, returnTime).SetEase(Ease.InOutQuad));
        sequence.OnComplete(() =>
        {
            transform.SetPositionAndRotation(homePosition, homeRotation);
            returning = false;
            IsHome = true;
        });
    }

    void ReadArea(RectTransform area)
    {
        Vector3[] c = new Vector3[4];      // 0 abajo-izq, 1 arriba-izq, 2 arriba-der, 3 abajo-der
        area.GetWorldCorners(c);
        center = (c[0] + c[2]) * 0.5f;
        across = c[3] - c[0];
        along = c[1] - c[0];
        normal = -area.forward;            // la UI mira hacia -Z

        // Tumbada sobre la hoja y con el largo de arriba abajo, por el lado que menos la haga girar
        Vector3 longSide = along.normalized * (Vector3.Dot(transform.right, along) < 0f ? -1f : 1f);
        flat = Quaternion.LookRotation(Vector3.Cross(longSide, normal), normal);
    }

    static float Wave(float t, float times) => Mathf.Sin(t * times * Mathf.PI * 2f);

    Vector3 RubPosition(float t)
    {
        // Sube y baja lo que le falta de largo para cubrir la zona entera
        float reach = Mathf.Max(0f, along.magnitude * 0.5f - halfSize.x);
        float rad = tilt * Mathf.Deg2Rad;
        float height = halfSize.y * Mathf.Cos(rad) + halfSize.z * Mathf.Sin(rad);   // el canto roza la hoja
        return center + across * (t - 0.5f) + along.normalized * (Wave(t, rubs) * reach) + normal * height;
    }

    Quaternion RubRotation(float t)
    {
        return Quaternion.AngleAxis(Wave(t, rubs) * rubAngle, normal) * flat * Quaternion.Euler(tilt, 0f, 0f);
    }
}
