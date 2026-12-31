using UnityEngine;

// Contorno de tinta y fibra de papel del estilo ukiyo-e. Va en la cámara.
// Se aplica antes que lo transparente, así que los textos y dibujos del cuaderno quedan limpios encima.
// También la lleva la cámara que hace las fotos de las páginas (CamaraDeFotos), para los modelos que salen en ellas.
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

    private static readonly int ToScreenId = Shader.PropertyToID("_APantalla");
    private static readonly int FromScreenId = Shader.PropertyToID("_DePantalla");
    private static readonly int ScreenId = Shader.PropertyToID("_Pantalla");
    private static readonly int BackgroundId = Shader.PropertyToID("_Fondo");

    private UkiyoCamara game;          // solo en la cámara de fotos: la del juego, de la que copia el contorno
    private Matrix4x4 toScreen;        // de la foto a la pantalla
    private float pageDistance;

    private Material material;
    private Camera cam;

    void OnDisable()
    {
        if (material == null) return;
        if (Application.isPlaying) Destroy(material);
        else DestroyImmediate(material);
    }

    // Pone en una foto la misma línea que se ve en pantalla: el grosor y la profundidad se miden como en la cámara del juego.
    // Las dos cámaras están en el mismo sitio, así que cada punto de la foto tiene el suyo en la pantalla.
    // 'window' es lo que abarca la foto en un plano a 'distance' de la cámara, que es donde está la página.
    public void PreparePhoto(UkiyoCamara gameCamera, Quaternion rotation, Rect window, float distance)
    {
        game = gameCamera;
        pageDistance = distance;
        if (game.cam == null) game.cam = game.GetComponent<Camera>();

        Matrix4x4 photo = Matrix4x4.identity;    // de la foto (0 a 1) al plano de la página
        photo.m00 = window.width; photo.m02 = window.xMin;
        photo.m11 = window.height; photo.m12 = window.yMin;
        photo.m22 = distance;
        float tan = Mathf.Tan(game.cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        Matrix4x4 screen = Matrix4x4.identity;   // de la cámara del juego a la pantalla (0 a 1), sin dividir por la profundidad
        screen.m00 = 0.5f / (tan * game.cam.aspect); screen.m02 = 0.5f;
        screen.m11 = 0.5f / tan; screen.m12 = 0.5f;
        toScreen = screen * Matrix4x4.Rotate(Quaternion.Inverse(game.transform.rotation) * rotation) * photo;
    }

    void OnPreCull()
    {
        if (cam == null) cam = GetComponent<Camera>();
        cam.depthTextureMode |= DepthTextureMode.Depth;
    }

    [ImageEffectOpaque]
    void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (game != null)
        {
            DrawPhoto(source, destination);
            return;
        }
        if (shader == null || !shader.isSupported)
        {
            Graphics.Blit(source, destination);
            return;
        }
        if (cam == null) cam = GetComponent<Camera>();
        SetLine(this);
        Graphics.Blit(source, destination, material, 0);
    }

    void DrawPhoto(RenderTexture source, RenderTexture destination)
    {
        if (game.shader == null || !game.shader.isSupported)
        {
            Graphics.Blit(source, destination);
            return;
        }
        SetLine(game);
        material.SetMatrix(ToScreenId, toScreen);
        material.SetMatrix(FromScreenId, toScreen.inverse);
        material.SetVector(ScreenId, new Vector4(game.cam.pixelWidth, game.cam.pixelHeight));
        material.SetFloat(BackgroundId, pageDistance);
        Graphics.Blit(source, destination, material, 1);
    }

    // 'from': la cámara de la que salen los ajustes de la línea
    void SetLine(UkiyoCamara from)
    {
        if (material == null) material = new Material(from.shader) { hideFlags = HideFlags.HideAndDontSave };

        material.SetTexture(PaperId, from.paper != null ? from.paper : Texture2D.whiteTexture);
        material.SetColor(InkId, from.ink);
        material.SetFloat(WidthId, from.lineWidth);
        material.SetFloat(ThresholdId, from.threshold);
        material.SetFloat(PaperStrengthId, from.paperStrength);
        material.SetFloat(TanFovId, Mathf.Tan(from.cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
    }
}
