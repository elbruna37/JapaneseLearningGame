using System.Collections.Generic;
using UnityEngine;

// Va en una instancia del modelo Marcapaginas.fbx (tienda o libro) y le pone los materiales de un marcapáginas.
// Los huecos que el marcapáginas deja vacíos se quedan con el material del modelo. La anilla no cambia nunca.
// También funciona en el editor: al elegir un marcapáginas en el inspector se ve sin darle a Play.
[ExecuteAlways]
public class BookmarkView : MonoBehaviour
{
    [SerializeField] BookmarkDefinition bookmark;

    // Materiales originales del modelo, guardados la primera vez para poder volver a ellos aunque se cambien
    [System.Serializable]
    class RendererMaterials
    {
        public Renderer renderer;
        public Material[] materials;
    }
    [SerializeField, HideInInspector] List<RendererMaterials> modelMaterials = new List<RendererMaterials>();

    public BookmarkDefinition Bookmark => bookmark;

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
            if (this == null) return;
            CaptureModelMaterials();
            Apply();
        };
    }
#endif

    // Cambia el aspecto al de 'definition'. Con null vuelve a los materiales del modelo.
    public void Show(BookmarkDefinition definition)
    {
        bookmark = definition;
        Apply();
    }

    void Apply()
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

    // Guarda los materiales del modelo (MAT_Borde, MAT_Borla...) de los renderers que aún no estén guardados
    void CaptureModelMaterials()
    {
        modelMaterials.RemoveAll(rm => rm.renderer == null);
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (modelMaterials.Exists(rm => rm.renderer == r)) continue;
            modelMaterials.Add(new RendererMaterials { renderer = r, materials = r.sharedMaterials });
        }
    }
}
