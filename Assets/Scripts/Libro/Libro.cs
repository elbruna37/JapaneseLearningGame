using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// El cuaderno: tapas (modelo Libro.fbx), los dos tacos de papel y las hojas que se pasan. Va en la raíz de Book.prefab.
// Las hojas no se gastan: hay unas pocas y cada una vuelve a la reserva cuando termina de girar. La página que se ve
// en reposo es la cara de arriba de cada taco, así que al posarse la hoja le deja su tipo de página y desaparece.
// Todas usan el mismo material; qué página es cada cara se dice con un MaterialPropertyBlock.
[ExecuteAlways]
[DisallowMultipleComponent]
public class Libro : MonoBehaviour
{
    [Tooltip("Modelo de las tapas, con Tapa_Trasera, Lomo y Tapa_Delantera dentro")]
    [SerializeField] private Transform cubierta;
    [SerializeField] private Material materialHoja;
    [Tooltip("Cantos de los tacos de papel")]
    [SerializeField] private Material materialCanto;

    [Header("Paso de página")]
    [Tooltip("Hojas que puede haber en el aire a la vez")]
    [SerializeField, Range(1, 8)] private int hojasEnReserva = 8;
    [SerializeField] private float duracion = 1.1f;
    [Tooltip("Cuánto se dobla la hoja al pasarla (radianes)")]
    [SerializeField, Range(0f, 1.5f)] private float curvatura = 0.75f;
    [Tooltip("Cuánto se adelanta la esquina de abajo, de donde se tira")]
    [SerializeField, Range(0f, 0.15f)] private float esquina = 0.05f;
    [Tooltip("Momento del giro (0-1) en que la hoja ya tapa toda la página izquierda (o la derecha, si vuelve atrás)")]
    [SerializeField, Range(0f, 1f)] private float cubreIzquierda = 0.62f;

    [Header("Pasar varias")]
    [SerializeField] private int hojasSeguidas = 8;
    [SerializeField] private float duracionSeguidas = 1.2f;
    [Tooltip("Segundos entre que empieza a girar una hoja y la siguiente. Si es muy corto y no quedan hojas en la reserva, espera a que vuelva una")]
    [SerializeField, Range(0.02f, 0.5f)] private float intervaloSeguidas = 0.08f;

    [Header("Abrir")]
    [SerializeField] private float duracionAbrir = 1.2f;

    const int Filas = 10;                 // divisiones de una hoja a lo alto
    const float Separacion = 0.0025f;      // entre hojas que van casi juntas, para que no se mezclen
    const float PorEncima = 0.04f;        // lo que se adelanta hacia la cámara (en partes de la distancia) para tapar lo 3D
    const float VueloCanto = 0.045f;      // lo que asoman las hojas de abajo del taco

    static readonly int DelanteId = Shader.PropertyToID("_Delante");
    static readonly int DetrasId = Shader.PropertyToID("_Detras");
    static readonly int MarcaId = Shader.PropertyToID("_Marca");
    static readonly int SombraId = Shader.PropertyToID("_RecibeSombra");
    static readonly int AdelantoId = Shader.PropertyToID("_Adelanto");
    static readonly int FotoDelanteId = Shader.PropertyToID("_FotoDelante");
    static readonly int FotoDetrasId = Shader.PropertyToID("_FotoDetras");

    // Lo que lleva una cara: el papel y, mientras se pasa página, la foto de lo que hay escrito en ella
    struct Pagina
    {
        public TipoDePagina tipo;
        public FotoDePagina foto;

        public Pagina(TipoDePagina tipo, FotoDePagina foto = null)
        {
            this.tipo = tipo;
            this.foto = foto;
        }
    }

    class Hoja
    {
        public GameObject go;
        public MeshRenderer renderer;
        public Mesh mesh;
        public bool enUso;
        public int turno;     // orden en que ha salido
        public float marca;   // número propio, para que el contorno distinga una hoja de otra
    }

    class Taco
    {
        public Transform transform;
        public MeshRenderer renderer;
        public Mesh mesh;
        public Pagina pagina;
    }

    private Transform lomo, portada;
    private Quaternion portadaCerrada;
    private Vector3 escalaLomo;
    private Transform papel;
    private Taco izquierdo, derecho;
    private readonly List<Hoja> hojas = new List<Hoja>();
    private MaterialPropertyBlock bloque;

    private float abierto;      // 0 cerrado, 1 abierto
    private float menu = 1f;    // 1: casi todas las hojas a la derecha; 0: jugando
    private int lanzadas;

    private readonly Vector2[] reposoDerecha = new Vector2[LibroForma.Tramos + 1];
    private readonly Vector2[] reposoIzquierda = new Vector2[LibroForma.Tramos + 1];
    private readonly Vector2[] curva = new Vector2[LibroForma.Tramos + 1];
    private readonly Vector3[] verticesHoja = new Vector3[(LibroForma.Tramos + 1) * (Filas + 1)];
    private readonly List<Vector3> verticesTaco = new List<Vector3>();
    private readonly List<Vector4> uvFoto = new List<Vector4>();

    private CamaraDeFotos fotos;
    private Texture2D sinFoto;
    private bool pasando;       // hay un paso de página en marcha: el siguiente espera

    // =========================
    // MONTAJE
    // =========================

    void OnEnable()
    {
        if (cubierta == null || materialHoja == null || materialCanto == null) return;

        lomo = cubierta.Find("Lomo");
        portada = cubierta.Find("Tapa_Delantera");
        if (lomo == null || portada == null)
        {
            Debug.LogError("Libro: a la cubierta le faltan Lomo o Tapa_Delantera", this);
            return;
        }
        portadaCerrada = portada.localRotation;
        escalaLomo = lomo.localScale;

        bloque = new MaterialPropertyBlock();
        fotos = new CamaraDeFotos();
        sinFoto = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
        sinFoto.SetPixel(0, 0, Color.clear);
        sinFoto.Apply();
        papel = Crear("Papel", cubierta).transform;
        izquierdo = CrearTaco("TacoIzquierdo");
        derecho = CrearTaco("TacoDerecho");
        for (int i = 0; i < hojasEnReserva; i++)
        {
            Hoja hoja = CrearHoja("Hoja" + (i + 1));
            hoja.marca = 0.045f * (1 + i);
            hojas.Add(hoja);
        }

        Colocar();
        Poner(izquierdo, new Pagina(TipoDePagina.Blanca));
        Poner(derecho, new Pagina(TipoDePagina.Blanca));
    }

    void OnDisable()
    {
        StopAllCoroutines();
        if (papel == null) return;

        fotos.Destruir();
        Destruir(sinFoto);
        pasando = false;

        portada.localRotation = portadaCerrada;
        portada.localPosition = new Vector3(LibroForma.LomoX, LibroForma.LomoCerrado, 0f);
        lomo.localScale = escalaLomo;

        Destruir(izquierdo.mesh);
        Destruir(derecho.mesh);
        foreach (Hoja hoja in hojas) Destruir(hoja.mesh);
        hojas.Clear();
        Destruir(papel.gameObject);
        papel = null;
        abierto = 0f;
        menu = 1f;
    }

    // El papel se crea al vuelo y no se guarda en la escena ni en el prefab
    static GameObject Crear(string nombre, Transform padre)
    {
        GameObject go = new GameObject(nombre) { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(padre, false);
        return go;
    }

    static void Destruir(Object o)
    {
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }

    static MeshRenderer CrearMalla(string nombre, Transform padre, out Mesh mesh)
    {
        GameObject go = Crear(nombre, padre);
        mesh = new Mesh { name = nombre, hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        return go.AddComponent<MeshRenderer>();
    }

    Hoja CrearHoja(string nombre)
    {
        Hoja hoja = new Hoja();
        hoja.renderer = CrearMalla(nombre, papel, out hoja.mesh);
        hoja.renderer.sharedMaterial = materialHoja;
        hoja.go = hoja.renderer.gameObject;

        const int columnas = LibroForma.Tramos + 1;
        Vector2[] uv = new Vector2[verticesHoja.Length];
        int[] triangulos = new int[LibroForma.Tramos * Filas * 6];
        int t = 0;
        for (int f = 0; f <= Filas; f++)
            for (int c = 0; c < columnas; c++)
            {
                int v = f * columnas + c;
                uv[v] = new Vector2((float)c / LibroForma.Tramos, (float)f / Filas);
                if (f == Filas || c == LibroForma.Tramos) continue;
                triangulos[t++] = v; triangulos[t++] = v + columnas; triangulos[t++] = v + 1;
                triangulos[t++] = v + 1; triangulos[t++] = v + columnas; triangulos[t++] = v + columnas + 1;
            }
        hoja.mesh.vertices = verticesHoja;
        hoja.mesh.uv = uv;
        hoja.mesh.triangles = triangulos;
        hoja.go.SetActive(false);
        return hoja;
    }

    Taco CrearTaco(string nombre)
    {
        Taco taco = new Taco();
        taco.renderer = CrearMalla(nombre, papel, out taco.mesh);
        taco.renderer.sharedMaterials = new[] { materialHoja, materialCanto };
        taco.transform = taco.renderer.transform;
        return taco;
    }

    // =========================
    // POSTURA
    // =========================

    void Colocar()
    {
        // La portada gira sobre lo alto del lomo, que baja mientras se abre
        float altoLomo = Mathf.Lerp(LibroForma.LomoCerrado, LibroForma.LomoAbierto, abierto);
        Vector3 bisagra = new Vector3(LibroForma.LomoX, altoLomo, 0f);
        lomo.localScale = Vector3.Scale(escalaLomo, new Vector3(1f, altoLomo / LibroForma.LomoCerrado, 1f));
        float angulo = LibroForma.AnguloAbierta * abierto;
        portada.localPosition = bisagra;
        portada.localRotation = Quaternion.AngleAxis(angulo, Vector3.forward) * portadaCerrada;

        LibroForma.Reposo(false, menu, abierto, reposoDerecha);
        LibroForma.Reposo(true, menu, abierto, reposoIzquierda);
        ModelarTaco(derecho, reposoDerecha, false);
        ModelarTaco(izquierdo, reposoIzquierda, true);

        // Las hojas de la izquierda se abren con la portada
        izquierdo.renderer.enabled = abierto > 0.02f;
        Quaternion giro = Quaternion.AngleAxis(angulo - LibroForma.AnguloAbierta, Vector3.forward);
        Vector3 bisagraAbierta = new Vector3(LibroForma.LomoX, LibroForma.LomoAbierto, 0f);
        izquierdo.transform.localRotation = giro;
        izquierdo.transform.localPosition = bisagra - giro * bisagraAbierta;
    }

    // Un taco: arriba la página, y alrededor los cantos, que se abren hacia abajo para que asomen desde arriba
    void ModelarTaco(Taco taco, Vector2[] arriba, bool izquierda)
    {
        const int n = LibroForma.Tramos;
        const float z = LibroForma.MedioAlto;
        verticesTaco.Clear();

        for (int lado = 0; lado < 2; lado++)
            for (int i = 0; i <= n; i++)
                verticesTaco.Add(new Vector3(arriba[i].x, arriba[i].y, lado == 0 ? -z : z));

        // Cantos de abajo y de arriba: dos filas cada uno (borde de la página y base)
        for (int lado = 0; lado < 2; lado++)
        {
            float signo = lado == 0 ? -1f : 1f;
            for (int i = 0; i <= n; i++) verticesTaco.Add(new Vector3(arriba[i].x, arriba[i].y, signo * z));
            for (int i = 0; i <= n; i++) verticesTaco.Add(Base(arriba[i], i, signo * (z + VueloCanto * 0.5f), izquierda));
        }

        // Canto del borde
        verticesTaco.Add(new Vector3(arriba[n].x, arriba[n].y, -z));
        verticesTaco.Add(new Vector3(arriba[n].x, arriba[n].y, z));
        verticesTaco.Add(Base(arriba[n], n, -z - VueloCanto * 0.5f, izquierda));
        verticesTaco.Add(Base(arriba[n], n, z + VueloCanto * 0.5f, izquierda));

        bool nueva = taco.mesh.vertexCount == 0;
        taco.mesh.SetVertices(verticesTaco);
        if (nueva) CrearCaras(taco.mesh, izquierda);
        taco.mesh.RecalculateNormals();
        taco.mesh.RecalculateBounds();
    }

    static Vector3 Base(Vector2 p, int i, float z, bool izquierda)
    {
        float vuelo = VueloCanto * i / LibroForma.Tramos;
        float x = p.x + (izquierda ? -vuelo : vuelo);
        float y = izquierda ? LibroForma.CaraInteriorPortada(-x) : LibroForma.CaraContraportada;
        return new Vector3(x, Mathf.Min(y, p.y), z);
    }

    static void CrearCaras(Mesh mesh, bool izquierda)
    {
        const int n = LibroForma.Tramos;
        const int columnas = n + 1;
        Vector2[] uv = new Vector2[columnas * 6 + 4];
        List<int> pagina = new List<int>();
        List<int> canto = new List<int>();

        for (int i = 0; i <= n; i++)
        {
            // La página se lee igual en los dos lados: u crece de izquierda a derecha
            float s = (float)i / n;
            float u = izquierda ? 1f - s : s;
            uv[i] = new Vector2(u, 0f);
            uv[columnas + i] = new Vector2(u, 1f);
            // En los cantos, v sube con las hojas
            for (int lado = 0; lado < 2; lado++)
            {
                uv[columnas * (2 + lado * 2) + i] = new Vector2(s, 1f);
                uv[columnas * (3 + lado * 2) + i] = new Vector2(s, 0f);
            }
        }
        int borde = columnas * 6;
        uv[borde] = new Vector2(0f, 1f);
        uv[borde + 1] = new Vector2(1f, 1f);
        uv[borde + 2] = new Vector2(0f, 0f);
        uv[borde + 3] = new Vector2(1f, 0f);

        for (int i = 0; i < n; i++)
        {
            Cara(pagina, i, columnas + i, i + 1, columnas + i + 1, izquierda);
            Cara(canto, columnas * 3 + i, columnas * 2 + i, columnas * 3 + i + 1, columnas * 2 + i + 1, izquierda);
            Cara(canto, columnas * 4 + i, columnas * 5 + i, columnas * 4 + i + 1, columnas * 5 + i + 1, izquierda);
        }
        Cara(canto, borde, borde + 1, borde + 2, borde + 3, izquierda);

        mesh.uv = uv;
        mesh.subMeshCount = 2;
        mesh.SetTriangles(pagina, 0);
        mesh.SetTriangles(canto, 1);
    }

    // Cuadrado a-b (abajo-arriba) y c-d a su derecha, visto de frente. El lado izquierdo es un espejo del derecho
    static void Cara(List<int> t, int a, int b, int c, int d, bool espejo)
    {
        if (espejo) t.AddRange(new[] { a, c, b, b, c, d });
        else t.AddRange(new[] { a, b, c, c, b, d });
    }

    // Página de la cara de arriba de un taco. Los dos usan la cara "de delante" del material
    void Poner(Taco taco, Pagina pagina)
    {
        taco.pagina = pagina;
        bloque.Clear();
        bloque.SetFloat(DelanteId, (float)pagina.tipo);
        bloque.SetFloat(SombraId, 1f);
        // El lomo queda a la izquierda de la página derecha y a la derecha de la izquierda
        bloque.SetFloat("_LomoDerecha", taco == izquierdo ? 1f : 0f);
        PonerFotos(pagina.foto, null);
        taco.renderer.SetPropertyBlock(bloque, 0);

        if (pagina.foto == null) return;
        uvFoto.Clear();
        for (int lado = -1; lado <= 1; lado += 2)
            for (int i = 0; i <= LibroForma.Tramos; i++)
                uvFoto.Add(pagina.foto.Uv(i, lado * LibroForma.MedioAlto));
        while (uvFoto.Count < taco.mesh.vertexCount) uvFoto.Add(Vector4.zero); // los cantos no llevan foto
        taco.mesh.SetUVs(1, uvFoto);
    }

    void Poner(Hoja hoja, Pagina delante, Pagina detras)
    {
        bloque.Clear();
        bloque.SetFloat(DelanteId, (float)delante.tipo);
        bloque.SetFloat(DetrasId, (float)detras.tipo);
        bloque.SetFloat(SombraId, 0f);
        bloque.SetFloat(MarcaId, hoja.marca);
        PonerFotos(delante.foto, detras.foto);
        hoja.renderer.SetPropertyBlock(bloque);

        if (delante.foto == null && detras.foto == null) return;
        uvFoto.Clear();
        for (int f = 0; f <= Filas; f++)
        {
            float z = Mathf.Lerp(-LibroForma.MedioAlto, LibroForma.MedioAlto, (float)f / Filas);
            for (int c = 0; c <= LibroForma.Tramos; c++)
            {
                Vector2 a = delante.foto != null ? delante.foto.Uv(c, z) : Vector2.zero;
                Vector2 b = detras.foto != null ? detras.foto.Uv(c, z) : Vector2.zero;
                uvFoto.Add(new Vector4(a.x, a.y, b.x, b.y));
            }
        }
        hoja.mesh.SetUVs(1, uvFoto);
    }

    void PonerFotos(FotoDePagina delante, FotoDePagina detras)
    {
        bloque.SetTexture(FotoDelanteId, delante != null ? delante.textura : (Texture)sinFoto);
        bloque.SetTexture(FotoDetrasId, detras != null ? detras.textura : (Texture)sinFoto);
    }

    void ModelarHoja(Hoja hoja, float giro, float alturaDerecha, float alturaIzquierda)
    {
        const int columnas = LibroForma.Tramos + 1;
        for (int f = 0; f <= Filas; f++)
        {
            float v = (float)f / Filas;
            // La esquina de abajo va por delante, pero la hoja entera sale y llega a la vez
            float adelanto = esquina * (1f - 2f * v) * Mathf.Sin(Mathf.PI * giro);
            LibroForma.Hoja(reposoDerecha, reposoIzquierda, Mathf.Clamp01(giro + adelanto), curvatura, curva);
            float altura = Mathf.Lerp(alturaDerecha, alturaIzquierda, giro);
            float z = Mathf.Lerp(-LibroForma.MedioAlto, LibroForma.MedioAlto, v);
            for (int c = 0; c < columnas; c++)
                verticesHoja[f * columnas + c] = new Vector3(curva[c].x, curva[c].y + altura, z);
        }
        hoja.mesh.vertices = verticesHoja;
        hoja.mesh.RecalculateNormals();
        hoja.mesh.RecalculateBounds();
    }

    // =========================
    // ANIMACIONES (las llama AnimatorController)
    // =========================

    public IEnumerator Abrir(bool abrir)
    {
        float desde = abierto;
        float hasta = abrir ? 1f : 0f;
        for (float t = 0f; t < duracionAbrir; t += Time.deltaTime)
        {
            abierto = Mathf.Lerp(desde, hasta, Mathf.SmoothStep(0f, 1f, t / duracionAbrir));
            Colocar();
            yield return null;
        }
        abierto = hasta;
        Colocar();
    }

    // Todos los pasos de página van igual:
    // - 'cambiar' pone los Canvas de las páginas nuevas (activa unos, quita otros). Se llama antes de girar, sin que se vea.
    // - Durante el giro los Canvas están escondidos y el papel lleva impresa su foto: la que había y la que habrá.
    // - Al terminar se quitan las fotos y se ven los Canvas de verdad.

    // Pasa una hoja hacia delante y deja a la vista páginas de los tipos 'izquierda' y 'derecha'.
    // 'alLevantar' se llama cuando la hoja empieza a levantarse: es el momento de enseñar los objetos 3D de la página de
    // debajo. Con él, la hoja se dibuja por delante de ellos aunque sean más gruesos que el hueco que hay.
    public IEnumerator Pasar(TipoDePagina izquierda, TipoDePagina derecha, System.Action cambiar = null, System.Action alLevantar = null)
    {
        return ConFotos(izquierda, derecha, menu, cambiar, (i, d) =>
        {
            alLevantar?.Invoke();
            return Girar(i, d, true, duracion, null, alLevantar != null);
        });
    }

    // Devuelve una hoja a la derecha. 'alCubrir' se llama cuando ya tapa la página derecha
    public IEnumerator Volver(TipoDePagina izquierda, TipoDePagina derecha, System.Action cambiar = null, System.Action alCubrir = null)
    {
        return ConFotos(izquierda, derecha, menu, cambiar, (i, d) => Girar(i, d, false, duracion, alCubrir));
    }

    // Pasa varias hojas seguidas, hacia delante (del menú al juego) o hacia atrás. Al terminar se ve 'tipo'.
    // Las de en medio van en blanco: la primera se lleva lo que había y la última trae lo nuevo.
    public IEnumerator PasarVarias(TipoDePagina tipo, bool adelante, System.Action cambiar = null)
    {
        return ConFotos(tipo, tipo, adelante ? 0f : 1f, cambiar, (i, d) => GirarVarias(i, d, adelante));
    }

    // 'menuFinal' es lo repartidas que quedan las hojas al terminar: de ello depende la altura de las páginas
    IEnumerator ConFotos(TipoDePagina izquierda, TipoDePagina derecha, float menuFinal, System.Action cambiar,
        System.Func<Pagina, Pagina, IEnumerator> girar)
    {
        while (pasando) yield return null;
        pasando = true;

        // Lo que se haya cambiado en este fotograma llega a los Canvas al final de él
        yield return null;
        Poner(izquierdo, new Pagina(izquierdo.pagina.tipo, Fotografiar(true, menu)));
        Poner(derecho, new Pagina(derecho.pagina.tipo, Fotografiar(false, menu)));
        fotos.EsconderCanvas();

        // Los Canvas nuevos necesitan un fotograma entero para colocarse
        cambiar?.Invoke();
        yield return null;
        yield return null;
        Pagina nuevaIzquierda = new Pagina(izquierda, Fotografiar(true, menuFinal));
        Pagina nuevaDerecha = new Pagina(derecha, Fotografiar(false, menuFinal));

        yield return girar(nuevaIzquierda, nuevaDerecha);

        Poner(izquierdo, new Pagina(izquierda));
        Poner(derecho, new Pagina(derecha));
        fotos.MostrarCanvas();
        fotos.SoltarFotos();
        pasando = false;
    }

    FotoDePagina Fotografiar(bool izquierda, float conMenu)
    {
        LibroForma.Reposo(izquierda, conMenu, abierto, curva);
        return fotos.Fotografiar(papel, curva, izquierda);
    }

    IEnumerator GirarVarias(Pagina izquierda, Pagina derecha, bool adelante)
    {
        float total = intervaloSeguidas * (hojasSeguidas - 1) + duracionSeguidas;
        float desde = menu;
        float hasta = adelante ? 0f : 1f;
        int salidas = 0;
        int enMarcha = 0;

        for (float t = 0f; t < total || enMarcha > 0 || salidas < hojasSeguidas; t += Time.deltaTime)
        {
            if (salidas < hojasSeguidas && t >= salidas * intervaloSeguidas)
            {
                salidas++;
                enMarcha++;
                bool ultima = salidas == hojasSeguidas;
                Pagina i = ultima ? izquierda : new Pagina(izquierda.tipo);
                Pagina d = ultima ? derecha : new Pagina(derecha.tipo);
                StartCoroutine(Contar(Girar(i, d, adelante, duracionSeguidas, null), () => enMarcha--));
            }
            menu = Mathf.Lerp(desde, hasta, t / total);
            Colocar();
            yield return null;
        }
        menu = hasta;
        Colocar();
    }

    static IEnumerator Contar(IEnumerator giro, System.Action alAcabar)
    {
        yield return giro;
        alAcabar();
    }

    IEnumerator Girar(Pagina izquierda, Pagina derecha, bool adelante, float segundos, System.Action alCubrir, bool porEncima = false)
    {
        Hoja hoja;
        while ((hoja = hojas.Find(h => !h.enUso)) == null) yield return null;
        if (!hojas.Exists(h => h.enUso)) lanzadas = 0;
        hoja.enUso = true;

        Taco origen = adelante ? derecho : izquierdo;
        Taco destino = adelante ? izquierdo : derecho;

        // La hoja se lleva la página que se veía y debajo aparece la siguiente
        if (adelante) Poner(hoja, origen.pagina, izquierda);
        else Poner(hoja, derecha, origen.pagina);
        Poner(origen, adelante ? derecha : izquierda);

        // Varias en el aire: la que salió antes va por encima en el lado de salida y por debajo en el de llegada
        hoja.turno = lanzadas++;
        hoja.go.SetActive(true);

        for (float t = 0f; t < segundos; t += Time.deltaTime)
        {
            float parte = t / segundos;
            // Sale y llega despacio, pero sin pararse
            float giro = Mathf.Lerp(parte, Mathf.SmoothStep(0f, 1f, parte), 0.35f);

            int primera = hoja.turno;   // la más antigua de las que siguen en el aire
            foreach (Hoja otra in hojas)
                if (otra.enUso) primera = Mathf.Min(primera, otra.turno);
            float sale = Separacion * (lanzadas - hoja.turno);
            float llega = Separacion * (1 + hoja.turno - primera);
            ModelarHoja(hoja, adelante ? giro : 1f - giro, adelante ? sale : llega, adelante ? llega : sale);

            if (porEncima)
            {
                hoja.renderer.GetPropertyBlock(bloque);
                bloque.SetFloat(AdelantoId, PorEncima * (1f - Mathf.SmoothStep(0f, 1f, giro / cubreIzquierda)));
                hoja.renderer.SetPropertyBlock(bloque);
            }

            if (alCubrir != null && giro >= cubreIzquierda)
            {
                alCubrir();
                alCubrir = null;
            }
            yield return null;
        }

        alCubrir?.Invoke();
        Poner(destino, adelante ? izquierda : derecha);
        hoja.go.SetActive(false);
        hoja.enUso = false;
    }
}
