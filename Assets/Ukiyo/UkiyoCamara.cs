using UnityEngine;

// Contorno de tinta y fibra de papel del estilo ukiyo-e. Va en la cámara.
// Se aplica antes que lo transparente, así que los textos y dibujos del cuaderno quedan limpios encima.
[ExecuteAlways]
[ImageEffectAllowedInSceneView]
[RequireComponent(typeof(Camera))]
public class UkiyoCamara : MonoBehaviour
{
    [SerializeField] private Shader shader;
    [SerializeField] private Texture2D paper;
    [SerializeField] private Color ink = new Color(0.106f, 0.145f, 0.188f, 0.92f);
    [Tooltip("Grosor de la línea en píxeles, con la pantalla a 1080 de alto")]
    [SerializeField, Range(0.5f, 8f)] private float lineWidth = 3f;
    [Tooltip("Cuánto tiene que doblarse la superficie para llevar línea. Más bajo: más líneas")]
    [SerializeField, Range(0.1f, 4f)] private float threshold = 0.6f;
    [SerializeField, Range(0f, 1f)] private float paperStrength = 0.35f;

    private static readonly int PaperId = Shader.PropertyToID("_Papel");
    private static readonly int InkId = Shader.PropertyToID("_Tinta");
    private static readonly int WidthId = Shader.PropertyToID("_Grosor");
    private static readonly int ThresholdId = Shader.PropertyToID("_Sensibilidad");
    private static readonly int PaperStrengthId = Shader.PropertyToID("_FuerzaPapel");
    private static readonly int TanFovId = Shader.PropertyToID("_TanFov");

    private Material material;
    private Camera cam;

    void OnDisable()
    {
        if (material == null) return;
        if (Application.isPlaying) Destroy(material);
        else DestroyImmediate(material);
    }

    void OnPreCull()
    {
        if (cam == null) cam = GetComponent<Camera>();
        cam.depthTextureMode |= DepthTextureMode.Depth;
    }

    [ImageEffectOpaque]
    void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (shader == null || !shader.isSupported)
        {
            Graphics.Blit(source, destination);
            return;
        }
        if (cam == null) cam = GetComponent<Camera>();
        if (material == null) material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

        material.SetTexture(PaperId, paper != null ? paper : Texture2D.whiteTexture);
        material.SetColor(InkId, ink);
        material.SetFloat(WidthId, lineWidth);
        material.SetFloat(ThresholdId, threshold);
        material.SetFloat(PaperStrengthId, paperStrength);
        material.SetFloat(TanFovId, Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
        Graphics.Blit(source, destination, material);
    }
}
