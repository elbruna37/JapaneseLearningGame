using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Tinta borrable del kana: una textura pequeña que cubre su rectángulo y guarda cuánta tinta queda en cada punto.
// La goma la va gastando por donde pasa (Rub) y los materiales de los trazos y los textos la usan para atenuarlos.
public class KanaEraseMask : MonoBehaviour
{
    const int Size = 128;

    private Texture2D texture;
    private Material material;                               // el de las imágenes
    private readonly Dictionary<Material, Material> textMaterials = new Dictionary<Material, Material>();   // uno por fuente
    private readonly List<TMP_Text> texts = new List<TMP_Text>();
    private readonly byte[] ink = new byte[Size * Size];   // 255 = intacta, 0 = borrada

    public RectTransform Area => (RectTransform)transform;

    void Awake() => Init();

    // También se puede usar antes de que su página se active por primera vez
    void Init()
    {
        if (texture != null) return;
        texture = new Texture2D(Size, Size, TextureFormat.Alpha8, false, true) { wrapMode = TextureWrapMode.Clamp };
        material = new Material(Resources.Load<Shader>("KanaBorrable"));
        material.SetTexture("_EraseTex", texture);
        Restore();
    }

    void OnDestroy()
    {
        Destroy(texture);
        Destroy(material);
        foreach (Material m in textMaterials.Values) Destroy(m);
    }

    // Mete la imagen dentro de la zona y la hace borrable
    public void Add(Image image)
    {
        image.rectTransform.SetParent(transform, true);
        Cover(image);
    }

    // Hace borrable una imagen o un texto sin moverlo de su sitio. Tiene que caer dentro del rectángulo de la zona
    public void Cover(Graphic graphic)
    {
        Init();
        if (!(graphic is TMP_Text text))
        {
            graphic.material = material;
            return;
        }

        Material source = text.fontSharedMaterial;
        if (textMaterials.ContainsValue(source)) return;
        if (!textMaterials.TryGetValue(source, out Material erasable))
        {
            erasable = new Material(source) { shader = Resources.Load<Shader>("TextoBorrable") };
            erasable.SetTexture("_EraseTex", texture);
            textMaterials[source] = erasable;
            Upload();
        }
        text.fontSharedMaterial = erasable;
        texts.Add(text);
    }

    // Vuelve a dejar toda la tinta
    public void Restore()
    {
        Init();
        for (int i = 0; i < ink.Length; i++) ink[i] = 255;
        Upload();
    }

    // Borra una pasada recta de 'from' a 'to'. Todo va en UV del kana (0-1, con 0,0 abajo a la izquierda).
    // Además limpia los restos que quedan por detrás de 'front', la distancia ya recorrida en la diagonal
    // que va de arriba a la izquierda (0) a abajo a la derecha (1). 'softness' es el ancho del borde difuminado.
    public void Rub(Vector2 from, Vector2 to, float radius, float front, float softness)
    {
        Vector2 path = to - from;
        float pathSqr = Mathf.Max(path.sqrMagnitude, 1e-8f);

        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                if (ink[i] == 0) continue;

                Vector2 p = new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size);
                float distance = (p - from - path * Mathf.Clamp01(Vector2.Dot(p - from, path) / pathSqr)).magnitude;
                float left = Mathf.SmoothStep(0f, 1f, (distance - radius + softness) / softness);

                float diagonal = (p.x + 1f - p.y) * 0.5f;
                left = Mathf.Min(left, Mathf.SmoothStep(0f, 1f, (diagonal - front) / softness));

                ink[i] = (byte)Mathf.Min(ink[i], left * 255f);
            }
    }

    // Lleva la tinta al material. Llamar después de Rub
    public void Upload()
    {
        // Pasa del mundo a las UV del kana
        Rect r = Area.rect;
        Vector3 scale = new Vector3(1f / Mathf.Max(r.width, 1e-5f), 1f / Mathf.Max(r.height, 1e-5f), 1f);
        Vector3 offset = new Vector3(-r.xMin * scale.x, -r.yMin * scale.y, 0f);
        Matrix4x4 worldToErase = Matrix4x4.TRS(offset, Quaternion.identity, scale) * transform.worldToLocalMatrix;
        material.SetMatrix("_WorldToErase", worldToErase);
        foreach (Material m in textMaterials.Values) m.SetMatrix("_WorldToErase", worldToErase);
        // Los caracteres que están en otra textura de la fuente los dibuja un hijo con su propia copia del material
        foreach (TMP_Text text in texts)
            foreach (TMP_SubMeshUI sub in text.GetComponentsInChildren<TMP_SubMeshUI>())
                if (sub.sharedMaterial != null)
                {
                    sub.sharedMaterial.SetTexture("_EraseTex", texture);
                    sub.sharedMaterial.SetMatrix("_WorldToErase", worldToErase);
                }

        texture.SetPixelData(ink, 0);
        texture.Apply(false);
    }
}
