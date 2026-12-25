using DG.Tweening;
using UnityEngine;

// Goma del escritorio. Para borrar, salta hasta la hoja, apoya el canto azul y baja en diagonal, de arriba a la
// izquierda a abajo a la derecha, frotando de lado a lado. Después vuelve sola a su sitio.
// Todo son animaciones de DOTween. Va en el modelo de la goma: X es el largo (azul en -X), Y el grosor y Z el ancho.
public class DeskEraser : MonoBehaviour
{
    [Header("Ir y volver (DOTween)")]
    [SerializeField] private float travelTime = 0.5f;
    [SerializeField] private float returnTime = 0.6f;
    [Tooltip("Altura del arco al ir y al volver")]
    [SerializeField] private float jumpHeight = 0.3f;

    [Header("Borrar")]
    [Tooltip("Segundos frotando, sin contar el viaje")]
    [SerializeField] private float rubTime = 1.4f;
    [Tooltip("Veces que va y vuelve de lado a lado mientras baja")]
    [SerializeField] private float rubs = 3f;
    [Tooltip("Lo que se aparta a cada lado de la diagonal. 1 es el ancho del kana")]
    [SerializeField] private float rubReach = 0.4f;
    [Tooltip("Parte de la diagonal que recorre")]
    [SerializeField, Range(0f, 1f)] private float diagonalReach = 0.75f;
    [Tooltip("Grados que gira a un lado y a otro al frotar")]
    [SerializeField] private float rubAngle = 7f;
    [Tooltip("Grados que se levanta el lado rojo, para apoyar solo el canto azul")]
    [SerializeField] private float tilt = 35f;

    [Header("Huella (1 es el ancho del kana)")]
    [SerializeField] private float printRadius = 0.17f;
    [SerializeField] private float printSoftness = 0.1f;

    public float TravelTime => travelTime;
    public bool IsHome { get; private set; } = true;

    private Vector3 homePosition;
    private Quaternion homeRotation;
    private Vector3 blueEdge;      // del centro al canto azul de abajo, en unidades del mundo y sin girar
    private Sequence sequence;
    private bool returning;

    // Zona que se está borrando
    private Vector3 corner, across, along, normal;   // esquina de abajo a la izquierda y los dos lados
    private float rubbed;                            // hasta dónde se ha frotado ya (0-1)

    void Awake()
    {
        homePosition = transform.position;
        homeRotation = transform.rotation;
        Vector3 halfSize = Vector3.Scale(GetComponent<MeshFilter>().sharedMesh.bounds.extents, transform.lossyScale);
        blueEdge = new Vector3(-halfSize.x, -halfSize.y, 0f);
    }

    // Borra el kana. La animación que devuelve acaba al terminar de borrar; la vuelta a su sitio va aparte.
    public Tween Erase(KanaEraseMask mask)
    {
        sequence.Kill();
        IsHome = false;
        returning = false;
        ReadArea(mask.Area);
        rubbed = 0f;

        sequence = DOTween.Sequence().SetLink(gameObject);
        sequence.Append(transform.DOJump(RubPosition(0f), jumpHeight, 1, travelTime).SetEase(Ease.InOutSine));
        sequence.Join(transform.DORotateQuaternion(RubRotation(0f), travelTime).SetEase(Ease.InOutSine));
        sequence.Append(DOVirtual.Float(0f, 1f, rubTime, t =>
        {
            transform.SetPositionAndRotation(RubPosition(t), RubRotation(t));
            RubMask(mask, t);
        }).SetEase(Ease.Linear));
        sequence.OnComplete(ReturnHome);
        return sequence;
    }

    // Gasta la tinta desde donde se quedó hasta 't'. Va por tramos cortos: así un tirón no se salta curvas del vaivén
    void RubMask(KanaEraseMask mask, float t)
    {
        const float step = 0.025f;
        while (rubbed < t)
        {
            float next = Mathf.Min(rubbed + step, t);
            // Los restos se limpian un poco por detrás de la goma, y al final no queda nada
            float front = Mathf.Lerp(-2f * printSoftness, 1f, Progress(next));
            mask.Rub(RubPoint(rubbed), RubPoint(next), printRadius, front, printSoftness);
            rubbed = next;
        }
        mask.Upload();
    }

    // Vuelve a su sitio. Si estaba borrando, lo deja a medias
    public void ReturnHome()
    {
        if (IsHome || returning) return;
        returning = true;

        // Al llamarse desde el final del borrado, la secuencia anterior ya se elimina sola
        if (sequence.IsActive() && !sequence.IsComplete()) sequence.Kill();

        sequence = DOTween.Sequence().SetLink(gameObject);
        sequence.Append(transform.DOJump(homePosition, jumpHeight, 1, returnTime).SetEase(Ease.InOutSine));
        sequence.Join(transform.DORotateQuaternion(homeRotation, returnTime).SetEase(Ease.InOutSine));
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
        corner = c[0];
        across = c[3] - c[0];
        along = c[1] - c[0];
        normal = -area.forward;            // la UI mira hacia -Z
    }

    // Arranca y frena con suavidad
    static float Progress(float t) => Mathf.SmoothStep(0f, 1f, t);

    // Vaivén que crece desde cero y se apaga al final, para que no haya tirones al apoyar ni al levantar
    float Wave(float t) => Mathf.Sin(t * rubs * Mathf.PI * 2f) * Mathf.Sin(t * Mathf.PI);

    // Punto del kana (0-1, con 0,0 abajo a la izquierda) en el que apoya el canto azul
    Vector2 RubPoint(float t)
    {
        float down = (Progress(t) - 0.5f) * diagonalReach;
        float side = Wave(t) * rubReach * 0.7071f;
        return new Vector2(0.5f + down + side, 0.5f - down + side);
    }

    Vector3 RubPosition(float t)
    {
        Vector2 p = RubPoint(t);
        return corner + across * p.x + along * p.y - RubRotation(t) * blueEdge;
    }

    // El lado rojo queda levantado y hacia abajo a la derecha, como si la sujetara una mano
    Quaternion RubRotation(float t)
    {
        Vector3 toRed = (across.normalized - along.normalized).normalized;
        Quaternion flat = Quaternion.LookRotation(Vector3.Cross(toRed, normal), normal);
        return Quaternion.AngleAxis(Wave(t) * rubAngle, normal) * flat * Quaternion.Euler(0f, 0f, tilt);
    }
}
