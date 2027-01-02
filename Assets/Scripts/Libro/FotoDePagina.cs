using System.Collections.Generic;
using UnityEngine;

// Lo que hay escrito en una página (sus Canvas), dibujado en una textura transparente para llevarlo impreso en el papel.
// Guarda también desde dónde se hizo, para saber qué punto de la textura le toca a cada punto de la página en reposo.
public class FotoDePagina
{
    public readonly RenderTexture textura;
    private readonly Vector2[] reposo;      // la página en reposo, vista de perfil
    private readonly Matrix4x4 aCamara;     // del espacio del papel al de la cámara de la foto
    private readonly float distancia;       // de la cámara al plano de la página
    private readonly Rect ventana;          // lo que abarca la foto en ese plano

    public FotoDePagina(RenderTexture textura, Vector2[] reposo, Matrix4x4 aCamara, float distancia, Rect ventana)
    {
        this.textura = textura;
        this.reposo = reposo;
        this.aCamara = aCamara;
        this.distancia = distancia;
        this.ventana = ventana;
    }

    // Punto de la foto que va en la división 'tramo' de la página (0 es el lomo), a la altura z
    public Vector2 Uv(int tramo, float z)
    {
        Vector3 p = aCamara.MultiplyPoint3x4(new Vector3(reposo[tramo].x, reposo[tramo].y, z));
        return Rect.PointToNormalized(ventana, new Vector2(p.x, p.y) * (distancia / p.z));
    }
}

// Hace las fotos de las páginas con una cámara propia, que solo ve la capa UI y está en el mismo sitio que la del juego:
// así lo impreso queda exactamente donde se veía el Canvas, aunque flote un poco por encima del papel.
// Los Canvas de verdad se esconden quitando esa capa de la cámara del juego.
public class CamaraDeFotos
{
    const float Margen = 0.02f;          // de más por cada lado, en partes de la página
    const float PixelesPorPixel = 2f;    // resolución de la foto respecto a lo que ocupa la página en pantalla

    private readonly List<RenderTexture> texturas = new List<RenderTexture>();
    private readonly int capa = 1 << LayerMask.NameToLayer("UI");
    private Camera camara;
    private UkiyoCamara contorno;        // el de los modelos 3D que haya en las páginas
    private Camera escondida;            // cámara del juego que ahora no ve los Canvas

    // 'reposo' es la curva de la página en el espacio de 'papel'. Devuelve null si no hay cámara que la vea.
    public FotoDePagina Fotografiar(Transform papel, Vector2[] reposo, bool izquierda)
    {
        Camera juego = Camera.main;
        if (juego == null) return null;

        // Ejes del plano de la página, sin contar la curva junto al lomo
        int borde = reposo.Length - 1;
        Vector3 medio = papel.TransformPoint(reposo[borde / 2]);
        Vector3 x = (papel.TransformPoint(reposo[borde]) - medio).normalized * (izquierda ? -1f : 1f);
        Vector3 y = papel.forward;
        Vector3 ojo = juego.transform.position;
        Quaternion giro = Quaternion.LookRotation(Vector3.Cross(x, y), y);
        Matrix4x4 aCamara = Matrix4x4.TRS(ojo, giro, Vector3.one).inverse * papel.localToWorldMatrix;
        float distancia = aCamara.MultiplyPoint3x4(reposo[borde]).z;
        if (distancia < 0.01f) return null;

        // Lo que abarca la página en ese plano, vista desde la cámara
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (Vector2 r in reposo)
            for (int lado = -1; lado <= 1; lado += 2)
            {
                Vector3 p = aCamara.MultiplyPoint3x4(new Vector3(r.x, r.y, lado * LibroForma.MedioAlto));
                Vector2 enPlano = new Vector2(p.x, p.y) * (distancia / p.z);
                min = Vector2.Min(min, enPlano);
                max = Vector2.Max(max, enPlano);
            }
        Vector2 margen = (max - min) * Margen;
        Rect ventana = Rect.MinMaxRect(min.x - margen.x, min.y - margen.y, max.x + margen.x, max.y + margen.y);

        // Se dibuja con esa página como ventana: la cámara mira de frente al plano, pero desde su sitio
        if (camara == null) CrearCamara();
        camara.transform.SetPositionAndRotation(ojo, giro);
        float cerca = distancia * 0.2f, lejos = distancia * 2f, escala = cerca / distancia;
        camara.nearClipPlane = cerca;
        camara.farClipPlane = lejos;
        camara.projectionMatrix = Matrix4x4.Frustum(ventana.xMin * escala, ventana.xMax * escala,
            ventana.yMin * escala, ventana.yMax * escala, cerca, lejos);

        contorno.enabled = juego.TryGetComponent(out UkiyoCamara delJuego) && delJuego.enabled;
        if (contorno.enabled) contorno.PreparePhoto(delJuego, giro, ventana, distancia);

        RenderTexture textura = CrearTextura(juego, papel, reposo[borde], ventana);
        camara.targetTexture = textura;
        camara.Render();
        camara.targetTexture = null;
        return new FotoDePagina(textura, (Vector2[])reposo.Clone(), aCamara, distancia, ventana);
    }

    RenderTexture CrearTextura(Camera juego, Transform papel, Vector2 borde, Rect ventana)
    {
        Vector2 abajo = juego.WorldToScreenPoint(papel.TransformPoint(new Vector3(borde.x, borde.y, -LibroForma.MedioAlto)));
        Vector2 arriba = juego.WorldToScreenPoint(papel.TransformPoint(new Vector3(borde.x, borde.y, LibroForma.MedioAlto)));
        int alto = Mathf.Clamp(Mathf.RoundToInt(Vector2.Distance(abajo, arriba) * PixelesPorPixel), 512, 4096);
        int ancho = Mathf.Clamp(Mathf.RoundToInt(alto * ventana.width / ventana.height), 256, 4096);

        RenderTextureDescriptor tipo = new RenderTextureDescriptor(ancho, alto, RenderTextureFormat.ARGB32, 24)
        {
            sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear,
            msaaSamples = 4,
            useMipMap = true,
            autoGenerateMips = true
        };
        RenderTexture textura = RenderTexture.GetTemporary(tipo);
        textura.wrapMode = TextureWrapMode.Clamp;
        textura.filterMode = FilterMode.Trilinear;
        textura.anisoLevel = 8;
        texturas.Add(textura);
        return textura;
    }

    void CrearCamara()
    {
        GameObject go = new GameObject("CamaraDeFotos") { hideFlags = HideFlags.HideAndDontSave };
        camara = go.AddComponent<Camera>();
        camara.enabled = false;
        camara.clearFlags = CameraClearFlags.SolidColor;
        camara.backgroundColor = Color.clear;
        camara.cullingMask = capa;
        camara.allowHDR = false;
        contorno = go.AddComponent<UkiyoCamara>();
    }

    public void EsconderCanvas()
    {
        Camera juego = Camera.main;
        if (escondida != null || juego == null || (juego.cullingMask & capa) == 0) return;
        escondida = juego;
        escondida.cullingMask &= ~capa;
    }

    public void MostrarCanvas()
    {
        if (escondida != null) escondida.cullingMask |= capa;
        escondida = null;
    }

    public void SoltarFotos()
    {
        foreach (RenderTexture textura in texturas) RenderTexture.ReleaseTemporary(textura);
        texturas.Clear();
    }

    public void Destruir()
    {
        MostrarCanvas();
        SoltarFotos();
        if (camara == null) return;
        if (Application.isPlaying) Object.Destroy(camara.gameObject);
        else Object.DestroyImmediate(camara.gameObject);
    }
}
