using System.Collections.Generic;
using UnityEngine;

// Va en una instancia del modelo Marcapaginas.fbx (tienda o libro) y le pone los materiales de un marcapáginas.
// La anilla no cambia: siempre es la de plata del modelo.
// Los huecos del modelo que el marcapáginas deja vacíos se quedan con su material original.
public class BookmarkView : MonoBehaviour
{
    [SerializeField] BookmarkDefinition bookmark;

    Renderer[] renderers;
    readonly Dictionary<Renderer, Material[]> originals = new Dictionary<Renderer, Material[]>();

    public BookmarkDefinition Bookmark => bookmark;

    void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers) originals[r] = r.sharedMaterials;
    }

    void Start()
    {
        if (bookmark != null) Show(bookmark);
    }

    // Cambia el aspecto al de 'definition'. Con null vuelve a los materiales del modelo.
    public void Show(BookmarkDefinition definition)
    {
        bookmark = definition;
        if (renderers == null) Awake();

        foreach (Renderer r in renderers)
        {
            Material[] baseMats = originals[r];
            var mats = new Material[baseMats.Length];
            for (int i = 0; i < baseMats.Length; i++)
            {
                Material replacement = definition != null && baseMats[i] != null ? definition.MaterialForSlot(SlotName(baseMats[i])) : null;
                mats[i] = replacement != null ? replacement : baseMats[i];
            }
            r.sharedMaterials = mats;
        }
    }

    // Los materiales importados del FBX se llaman como el hueco (MAT_Borde...); quita " (Instance)" por si acaso
    static string SlotName(Material m) => m.name.Replace(" (Instance)", "");
}
