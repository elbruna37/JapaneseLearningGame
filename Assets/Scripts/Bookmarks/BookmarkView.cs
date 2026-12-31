using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Va en la raíz del prefab Assets/Prefabs/Marcapaginas.prefab (modelo Marcapaginas.fbx) y lo viste con un marcapáginas:
// - Materiales: los huecos que el marcapáginas deja vacíos se quedan con el del modelo. La anilla no cambia nunca.
// - Contenido: el objeto "Contenido" lleva el sprite y los textos (nombre, ventaja y desventaja, cada uno en su objeto). Se coloca solo
//   encima del interior del anverso; dentro, la cara mide 1 de ancho y va de y = -2 (abajo) a y = 2 (anilla).
//   Mueve, escala o cambia la fuente de los hijos de Contenido como quieras desde el prefab.
// También funciona en el editor: al elegir un marcapáginas en el inspector se ve sin darle a Play.
[ExecuteAlways]
public class BookmarkView : MonoBehaviour
{
    [SerializeField] BookmarkDefinition bookmark;

    [Header("Contenido en el anverso")]
    [Tooltip("Objeto que agrupa el sprite y los textos")]
    [SerializeField] Transform content;
    [SerializeField] SpriteRenderer icon;
    [Tooltip("El sprite se escala para caber entero en este tamaño (en unidades de Contenido)")]
    [SerializeField] Vector2 iconSize = new Vector2(0.8f, 1.1f);
    [SerializeField] TMP_Text nameText;
    [SerializeField] TMP_Text advantageText;
    [SerializeField] TMP_Text disadvantageText;
    [Tooltip("{0} es el texto de la ventaja")]
    [SerializeField, TextArea(2, 4)] string advantageFormat = "<b><size=+0.5><allcaps><color=black>VENTAJA</color></allcaps></size></b>\n<lowercase>{0}";
    [Tooltip("{0} es el texto de la desventaja")]
    [SerializeField, TextArea(2, 4)] string disadvantageFormat = "<b><size=+0.5><allcaps><color=black>DESVENTAJA</color></allcaps></size></b>\n<lowercase>{0}";
    [Header("Los que aún no se han conseguido (glosario)")]
    [Tooltip("El ? que va en el sitio del sprite")]
    [SerializeField] Sprite unknownIcon;
    [SerializeField] string unknownName = "???";
    [SerializeField, TextArea(2, 4)] string notObtainedText = "<lowercase>Todavía no comprado";
    [Tooltip("{0} es lo que hay que hacer para desbloquearlo")]
    [SerializeField, TextArea(2, 4)] string unlockFormat = "<b><size=+0><allcaps><color=black>DESBLOQUEO</color></allcaps></size></b>\n<lowercase>{0}";

    [Header("Sitio del contenido")]
    [Tooltip("Coloca Contenido sobre el interior del anverso. Desmárcalo para moverlo tú a mano")]
    [SerializeField] bool alignToFace = true;
    [Tooltip("Separación de Contenido por delante de la cara, en proporción a su ancho")]
    [SerializeField] float faceOffset = 0.01f;

    const string FaceSlot = "MAT_Interior_Anverso";
    const string BackSlot = "MAT_Interior_Reverso";
    const string RingSlot = "MAT_Anilla";
    const string TasselSlot = "MAT_Borla";

    // Materiales originales del modelo, guardados la primera vez para poder volver a ellos aunque se cambien
    [System.Serializable]
    class RendererMaterials
    {
        public Renderer renderer;
        public Material[] materials;
    }
    [SerializeField, HideInInspector] List<RendererMaterials> modelMaterials = new List<RendererMaterials>();

    public BookmarkDefinition Bookmark => bookmark;
    string extra = "";
    string unknown;   // lo que se lee en uno que aún no se ha conseguido, o null

    void OnEnable()
    {
        CaptureModelMaterials();
        Apply();
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        // Cambiar materiales dentro de OnValidate da avisos: se hace justo después
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null || !isActiveAndEnabled) return;
            CaptureModelMaterials();
            Apply();
        };
    }
#endif

    // Cambia el aspecto al de 'definition'. Con null vuelven los materiales del modelo.
    // 'extraDisadvantage' se escribe debajo de la suya (copias de Tanuki).
    public void Show(BookmarkDefinition definition, string extraDisadvantage = "")
    {
        bookmark = definition;
        extra = extraDisadvantage;
        unknown = null;
        Apply();
    }

    // Uno que aún no se ha conseguido: los colores de su rareza, con un ? y lo que hace falta para desbloquearlo (vacío: solo comprarlo)
    public void ShowUnknown(BookmarkDefinition definition, string unlockHint)
    {
        bookmark = definition;
        extra = "";
        unknown = string.IsNullOrEmpty(unlockHint) ? notObtainedText : string.Format(unlockFormat, unlockHint);
        Apply();
    }

    void Apply()
    {
        ApplyMaterials();
        ApplyContent();
    }

    void ApplyMaterials()
    {
        foreach (RendererMaterials rm in modelMaterials)
        {
            if (rm.renderer == null) continue;
            var mats = new Material[rm.materials.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                Material original = rm.materials[i];
                Material replacement = bookmark != null && original != null ? bookmark.MaterialForSlot(original.name) : null;
                mats[i] = replacement != null ? replacement : original;
            }
            rm.renderer.sharedMaterials = mats;
        }
    }

    // Guarda los materiales del modelo (MAT_Borde, MAT_Borla...) de los renderers que aún no estén guardados.
    // Los de Contenido (sprite y textos) no cuentan.
    void CaptureModelMaterials()
    {
        modelMaterials.RemoveAll(rm => rm.renderer == null);
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (content != null && r.transform.IsChildOf(content)) continue;
            if (modelMaterials.Exists(rm => rm.renderer == r)) continue;
            modelMaterials.Add(new RendererMaterials { renderer = r, materials = r.sharedMaterials });
        }
    }

    // ---------- Contenido (sprite y textos) ----------

    void ApplyContent()
    {
        if (content == null) return;
        if (alignToFace) AlignContentToFace();
        if (unknown != null)
        {
            Write(unknownName, unknown, "", unknownIcon);
            return;
        }
        if (bookmark == null) return;   // sin marcapáginas se queda el texto de ejemplo del prefab

        string disadvantage = string.IsNullOrEmpty(extra) ? bookmark.disadvantage : bookmark.disadvantage + "\n+ " + extra;
        Write(bookmark.displayName, string.Format(advantageFormat, bookmark.advantage), string.Format(disadvantageFormat, disadvantage), bookmark.icon);
    }

    void Write(string title, string upper, string lower, Sprite sprite)
    {
        if (nameText != null) nameText.text = title;
        if (advantageText != null) advantageText.text = upper;
        if (disadvantageText != null) disadvantageText.text = lower;
        if (icon != null)
        {
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            float scale = 1f;
            if (sprite != null)
            {
                Vector2 s = sprite.bounds.size;
                if (s.x > 0f && s.y > 0f) scale = Mathf.Min(iconSize.x / s.x, iconSize.y / s.y);
            }
            icon.transform.localScale = new Vector3(scale, scale, 1f);
        }
    }

    // Pone Contenido sobre el interior del anverso, mirando hacia fuera, con la cara de 1 de ancho
    void AlignContentToFace()
    {
        foreach (RendererMaterials rm in modelMaterials)
        {
            Mesh mesh = MeshOf(rm.renderer);
            if (mesh == null) continue;
            int face = SlotIndex(rm, FaceSlot), back = SlotIndex(rm, BackSlot), ring = SlotIndex(rm, RingSlot);
            if (face < 0 || face >= mesh.subMeshCount) continue;

            Bounds fb = mesh.GetSubMesh(face).bounds;
            Vector3 size = fb.size;

            // La normal es el eje más fino de la cara, del reverso hacia el anverso
            int thin = size.x <= size.y && size.x <= size.z ? 0 : (size.y <= size.z ? 1 : 2);
            float normalSign = 1f;
            if (back >= 0 && back < mesh.subMeshCount)
            {
                float d = fb.center[thin] - mesh.GetSubMesh(back).bounds.center[thin];
                if (d != 0f) normalSign = Mathf.Sign(d);
            }
            Vector3 normal = Axis(thin) * normalSign;

            // Arriba es el eje largo de la cara, hacia la anilla
            int a = (thin + 1) % 3, b = (thin + 2) % 3;
            int tall = size[a] >= size[b] ? a : b, wide = tall == a ? b : a;
            float upSign = 1f;
            if (ring >= 0 && ring < mesh.subMeshCount)
            {
                float d = mesh.GetSubMesh(ring).bounds.center[tall] - fb.center[tall];
                if (d != 0f) upSign = Mathf.Sign(d);
            }
            Vector3 up = Axis(tall) * upSign;

            Transform mt = rm.renderer.transform;
            float width = mt.TransformVector(Axis(wide) * size[wide]).magnitude;
            content.position = mt.TransformPoint(fb.center + normal * (size[wide] * faceOffset));
            content.rotation = Quaternion.LookRotation(mt.TransformDirection(-normal), mt.TransformDirection(up));
            float parentScale = content.parent != null ? content.parent.lossyScale.x : 1f;
            if (parentScale != 0f) content.localScale = Vector3.one * (width / Mathf.Abs(parentScale));
            return;
        }
    }

    // Caja del cuerpo y la anilla en el espacio local de este objeto. No cuenta la borla, que se mueve y cae a cualquier lado
    // (no se usan los bounds del mundo, que se agrandan si el libro está inclinado)
    public bool TryGetLocalBounds(out Bounds local)
    {
        bool any = false;
        local = new Bounds();
        foreach (RendererMaterials rm in modelMaterials)
        {
            Mesh mesh = MeshOf(rm.renderer);
            if (mesh == null) continue;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (s == SlotIndex(rm, TasselSlot)) continue;
                Bounds mb = mesh.GetSubMesh(s).bounds;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    Vector3 p = transform.InverseTransformPoint(rm.renderer.transform.TransformPoint(corner));
                    if (!any) { local = new Bounds(p, Vector3.zero); any = true; }
                    else local.Encapsulate(p);
                }
            }
        }
        return any && local.size != Vector3.zero;
    }

    static Vector3 Axis(int i) => i == 0 ? Vector3.right : (i == 1 ? Vector3.up : Vector3.forward);

    static Mesh MeshOf(Renderer r)
    {
        if (r is SkinnedMeshRenderer smr) return smr.sharedMesh;
        MeshFilter mf = r != null ? r.GetComponent<MeshFilter>() : null;
        return mf != null ? mf.sharedMesh : null;
    }

    static int SlotIndex(RendererMaterials rm, string slot)
    {
        for (int i = 0; i < rm.materials.Length; i++)
            if (rm.materials[i] != null && rm.materials[i].name == slot) return i;
        return -1;
    }
}
