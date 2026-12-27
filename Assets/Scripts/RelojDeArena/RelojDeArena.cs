using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

// Reloj de arena que hace de temporizador. Está de pie en el escritorio, junto al libro; al usarlo
// se da la vuelta en su sitio y la arena cae en un chorro continuo durante los segundos pedidos.
//
// Uso: Flip(), esperar a que IsFlipping sea false, StartSand(segundos) y Finish() al terminar.
// La arena no tiene granos: aquí se llevan los niveles, la inclinación y el chorro, y Arena.shader dibuja la forma.
public class RelojDeArena : MonoBehaviour
{
    [Tooltip("El modelo (hijo de este objeto). Es lo que gira al darle la vuelta")]
    [SerializeField] private Transform body;

    [Header("Movimiento")]
    [SerializeField] private float flipTime = 0.9f;
    [Tooltip("Cuánto se levanta de la mesa a mitad del giro (con el reloj a escala 1), para no dar en el libro")]
    [SerializeField] private float flipLift = 0.09f;

    [Header("Arena")]
    [SerializeField] private Material sandMaterial;
    [Tooltip("Parte de una ampolla que ocupa toda la arena")]
    [SerializeField, Range(0.1f, 0.9f)] private float fill = 0.38f;
    [Tooltip("Pendiente del montón que se forma abajo")]
    [SerializeField, Range(0f, 1f)] private float pileSlope = 0.42f;
    [Tooltip("Pendiente del embudo que se forma arriba")]
    [SerializeField, Range(0f, 1f)] private float funnelSlope = 0.5f;
    [SerializeField] private float streamRadius = 0.0022f;
    [Tooltip("Surcos que salen por segundo mientras cae la arena")]
    [SerializeField] private float ringSpeed = 0.7f;
    [SerializeField] private float gravity = 6f;
    [Tooltip("Al girar: más rigidez, vuelve antes a su nivel; menos amortiguación, se mece más")]
    [SerializeField] private float springStiffness = 160f;
    [SerializeField] private float springDamping = 13f;
    [Tooltip("Si se responde antes de tiempo, segundos que tarda en caer la arena que queda")]
    [SerializeField] private float drainTime = 1f;

    const float HalfHeight = 0.15f;  // medidas del modelo a escala 1, para que al girar no atraviese la mesa
    const float BaseRadius = 0.068f;
    const float HalfGlass = 0.115f;    // del cuello al corcho
    const float ProfileStep = 0.005f;
    const float FallTime = 0.15f;      // lo que tarda la arena en llegar del cuello al montón
    const float StreamSpeed = 110f;
    const float SpringStep = 1f / 120f;
    const int SampleCount = 2048;
    const float TipRounding = 6.4e-5f; // punta redonda del montón (8 mm al cuadrado), igual que en Arena.shader

    // Radio de la arena cada 5 mm de altura desde el cuello: el interior del cristal, un poco más estrecho
    static readonly float[] Profile =
    {
        0.00293f, 0.00435f, 0.00665f, 0.00909f, 0.01166f, 0.01429f, 0.01697f, 0.01967f, 0.02244f, 0.02522f, 0.02782f, 0.03023f,
        0.03248f, 0.03454f, 0.03607f, 0.03711f, 0.0377f, 0.03766f, 0.0371f, 0.03585f, 0.03378f, 0.0305f, 0.02559f, 0.01607f
    };

    static readonly int ProfileId = Shader.PropertyToID("_Perfil");
    static readonly int UpId = Shader.PropertyToID("_Arriba");
    static readonly int LevelId = Shader.PropertyToID("_Nivel");
    static readonly int ConeId = Shader.PropertyToID("_Cono");
    static readonly int StreamId = Shader.PropertyToID("_Chorro");
    static readonly int PhaseId = Shader.PropertyToID("_Fase");

    public bool IsFlipping { get; private set; }

    // Ampollas: 0 es la de Y negativa del modelo y 1 la de Y positiva
    private readonly float[] amount = new float[2];   // parte de toda la arena que hay en cada una
    private readonly float[] slope = new float[2];
    private readonly float[] slopeSpeed = new float[2];
    private readonly float[] level = new float[2];

    private bool flowing, paused;
    private int flowFrom;
    private float flowTotal, flowTime, flowDuration, landTime;

    private bool wasPouring;
    private float head, headSpeed, tail, tailSpeed;
    private float ringPhase, streamPhase;

    private Vector3 sandUp, sandUpSpeed, shownUp;
    private Vector3[] samples;
    private readonly float[][] heights = { new float[SampleCount], new float[SampleCount] };
    private readonly Vector3[] sortedUp = new Vector3[2];
    private readonly float[] sortedCone = new float[2];

    private Mesh glassMesh;
    private MaterialPropertyBlock block;

    private Vector3 bodyPosition;
    private Quaternion bodyRotation;
    private float angle;             // giro acumulado del cuerpo: 0 o 180
    private bool inUse;              // entre Flip y Finish
    private bool drainAfterFlip;

    void Awake()
    {
        if (body == null) body = transform.GetChild(0);
        bodyPosition = body.localPosition;
        bodyRotation = body.localRotation;

        // El cristal no debe dar sombra a la arena de dentro
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            if (r.sharedMaterial != null && r.sharedMaterial.renderQueue >= (int)RenderQueue.Transparent)
                r.shadowCastingMode = ShadowCastingMode.Off;

        glassMesh = CreateGlassMesh();
        block = new MaterialPropertyBlock();
        samples = CreateSamples();
        HideStream();
        sandUp = shownUp = body.InverseTransformDirection(transform.up);

        // Empieza con toda la arena abajo
        int bottom = sandUp.y > 0f ? 0 : 1;
        amount[bottom] = 1f;
        slope[bottom] = pileSlope;
    }

    void OnDestroy()
    {
        if (glassMesh != null) Destroy(glassMesh);
    }

    // =========================
    // TEMPORIZADOR
    // =========================

    // Se da la vuelta en su sitio. La arena queda arriba, sin caer todavía
    public void Flip()
    {
        StopFlow();
        HideStream();
        inUse = true;
        drainAfterFlip = false;
        IsFlipping = true;
        DOTween.Kill(body);

        // Si se cortó un giro a medias, este sigue hasta la siguiente posición vertical
        float target = (Mathf.Round(angle / 180f) + 1f) * 180f;
        DOTween.To(() => angle, SetAngle, target, flipTime)
            .SetEase(Ease.InOutCubic)
            .SetTarget(body)
            .SetLink(gameObject)
            .OnComplete(() =>
            {
                SetAngle(target % 360f);
                IsFlipping = false;
                if (drainAfterFlip) StartSand(drainTime);
            });
    }

    // Deja caer la arena: lo último llega abajo a los 'seconds' segundos
    public void StartSand(float seconds)
    {
        StopFlow();
        flowFrom = body.InverseTransformDirection(transform.up).y > 0f ? 1 : 0;
        flowTotal = amount[flowFrom];
        flowTime = 0f;
        landTime = -FallTime;
        // La última arena también tiene que caer hasta el montón dentro del tiempo
        flowDuration = Mathf.Max(0.05f, seconds - FallTime);
        flowing = flowTotal > 0.0005f;
        paused = false;
    }

    // Para la arena mientras el temporizador está en pausa
    public void SetPaused(bool paused)
    {
        this.paused = paused;
    }

    // Ya no hace falta el temporizador: la arena que quede arriba cae deprisa, lista para la próxima vez
    public void Finish()
    {
        if (!inUse) return;
        inUse = false;

        if (IsFlipping) drainAfterFlip = true;   // respondida en pleno giro: primero termina la vuelta
        else StartSand(drainTime);
    }

    void SetAngle(float value)
    {
        angle = value;
        body.localRotation = Quaternion.AngleAxis(angle, Vector3.forward) * bodyRotation;

        // Se levanta lo que ocupa tumbado, para no atravesar la mesa, y un poco más para librar el libro
        float rad = angle * Mathf.Deg2Rad;
        float height = HalfHeight * Mathf.Abs(Mathf.Cos(rad)) + BaseRadius * Mathf.Abs(Mathf.Sin(rad));
        float lift = Mathf.Max(0f, height - HalfHeight) + flipLift * Mathf.Abs(Mathf.Sin(rad));
        body.localPosition = bodyPosition + Vector3.up * lift;
    }

    // =========================
    // ARENA
    // =========================

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        UpdateFlow(Time.deltaTime);   // el temporizador no se recorta aunque el juego vaya a tirones
        UpdateStream(dt);
        UpdateShape(dt);
        Draw();
    }

    // Reparte la arena entre las ampollas: lo que sale por el cuello tarda un poco en llegar abajo
    void UpdateFlow(float dt)
    {
        if (!flowing) return;
        if (!paused) flowTime = Mathf.Min(flowTime + dt, flowDuration);
        landTime = Mathf.Min(landTime + dt, flowTime);

        amount[flowFrom] = flowTotal * (1f - flowTime / flowDuration);
        amount[1 - flowFrom] = 1f - flowTotal * (1f - Mathf.Max(0f, landTime) / flowDuration);
        if (landTime >= flowDuration) flowing = false;
    }

    // Deja de caer donde esté. Lo que iba por el aire cuenta como caído
    void StopFlow()
    {
        if (flowing) amount[1 - flowFrom] = 1f - amount[flowFrom];
        flowing = false;
    }

    void HideStream()
    {
        wasPouring = false;
        head = tail = HalfGlass;
    }

    // El chorro: la cabeza cae al empezar y la cola cuando deja de salir arena
    void UpdateStream(float dt)
    {
        bool pouring = flowing && !paused && flowTime < flowDuration;
        if (pouring && !wasPouring) head = headSpeed = tail = tailSpeed = 0f;
        wasPouring = pouring;

        headSpeed += gravity * dt;
        head = Mathf.Min(head + headSpeed * dt, HalfGlass);
        if (!pouring)
        {
            tailSpeed += gravity * dt;
            tail = Mathf.Min(tail + tailSpeed * dt, HalfGlass);
        }

        streamPhase = Mathf.Repeat(streamPhase + dt * StreamSpeed, 20f * Mathf.PI);
        if (pouring) ringPhase = Mathf.Repeat(ringPhase + dt * ringSpeed, 1f);
    }

    // Inclinación de la superficie, cono del montón y embudo
    void UpdateShape(float dt)
    {
        // Al girar, la arena se queda atrás y luego se mece hasta quedar a nivel
        Vector3 up = body.InverseTransformDirection(transform.up);
        for (float left = dt; left > 0f; left -= SpringStep)
        {
            float step = Mathf.Min(left, SpringStep);
            sandUpSpeed += ((up - sandUp) * springStiffness - sandUpSpeed * springDamping) * step;
            sandUp += sandUpSpeed * step;
        }
        if ((up - sandUp).sqrMagnitude < 1e-7f && sandUpSpeed.sqrMagnitude < 1e-7f)
        {
            sandUp = up;
            sandUpSpeed = Vector3.zero;
        }
        Vector3 direction = sandUp.sqrMagnitude > 1e-4f ? sandUp.normalized : up;

        int bottom = up.y > 0f ? 0 : 1;
        for (int b = 0; b < 2; b++)
        {
            float target;
            if (IsFlipping) target = 0f;
            else if (b == bottom) target = flowing || amount[b] > 0.99f ? pileSlope : slope[b];
            else target = flowing ? -funnelSlope : slope[b];
            slope[b] = Mathf.SmoothDamp(slope[b], target, ref slopeSpeed[b], IsFlipping ? 0.12f : 0.4f, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
            level[b] = LevelFor(b, direction, slope[b], amount[b]);
        }
        shownUp = direction;
    }

    // Altura de la superficie para que quepa justo esa cantidad, con cualquier inclinación.
    // Se ordenan por altura unos puntos repartidos por la ampolla: el nivel es el del punto que toca.
    float LevelFor(int bulb, Vector3 up, float cone, float sand)
    {
        if (sand <= 0.0005f) return -1f;

        float[] h = heights[bulb];
        if (up != sortedUp[bulb] || cone != sortedCone[bulb])
        {
            sortedUp[bulb] = up;
            sortedCone[bulb] = cone;
            float side = bulb == 0 ? -1f : 1f;
            for (int i = 0; i < h.Length; i++)
            {
                Vector3 p = samples[i];
                p.y *= side;
                h[i] = Vector3.Dot(p, up) + cone * Mathf.Sqrt(p.x * p.x + p.z * p.z + TipRounding);
            }
            System.Array.Sort(h);
        }

        float k = Mathf.Clamp01(sand * fill) * (h.Length - 1);
        int n = Mathf.Min((int)k, h.Length - 2);
        return Mathf.Lerp(h[n], h[n + 1], k - n);
    }

    void Draw()
    {
        if (sandMaterial == null) return;

        // Todo en el espacio del cuerpo, que es el del cristal
        float fallsInto = shownUp.y > 0f ? -1f : 1f;
        block.SetFloatArray(ProfileId, Profile);
        block.SetVector(UpId, shownUp);
        block.SetVector(LevelId, new Vector4(level[0], level[1]));
        block.SetVector(ConeId, new Vector4(slope[0], slope[1]));
        block.SetVector(StreamId, new Vector4(tail, head > tail ? head : -1f, fallsInto, streamRadius));
        block.SetVector(PhaseId, new Vector4(ringPhase, streamPhase));
        Graphics.DrawMesh(glassMesh, body.localToWorldMatrix, sandMaterial, gameObject.layer, null, 0, block);
    }

    // Hueco del cristal: es donde el shader busca la arena
    static Mesh CreateGlassMesh()
    {
        const int Sides = 48;
        int rings = Profile.Length * 2 - 1;
        var vertices = new Vector3[rings * Sides + 2];
        var triangles = new System.Collections.Generic.List<int>();

        for (int r = 0; r < rings; r++)
        {
            int k = r - (Profile.Length - 1);
            for (int s = 0; s < Sides; s++)
            {
                float a = s * 2f * Mathf.PI / Sides;
                float radius = Profile[Mathf.Abs(k)];
                vertices[r * Sides + s] = new Vector3(Mathf.Cos(a) * radius, k * ProfileStep, Mathf.Sin(a) * radius);
            }
        }
        int low = rings * Sides, high = low + 1;
        vertices[low] = new Vector3(0f, -HalfGlass, 0f);
        vertices[high] = new Vector3(0f, HalfGlass, 0f);

        for (int s = 0; s < Sides; s++)
        {
            int next = (s + 1) % Sides;
            for (int r = 0; r < rings - 1; r++)
            {
                int a = r * Sides + s, b = r * Sides + next, c = a + Sides, d = b + Sides;
                triangles.AddRange(new[] { a, c, b, b, c, d });
            }
            int top = (rings - 1) * Sides;
            triangles.AddRange(new[] { low, s, next, high, top + next, top + s });
        }

        var mesh = new Mesh { name = "Hueco del reloj", hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = vertices;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // Puntos repartidos por igual dentro de una ampolla (la de Y positiva)
    static Vector3[] CreateSamples()
    {
        var points = new Vector3[SampleCount];
        int n = 0;
        for (int i = 1; n < points.Length; i++)
        {
            var p = new Vector3(Halton(i, 2) * 0.08f - 0.04f, Halton(i, 3) * HalfGlass, Halton(i, 5) * 0.08f - 0.04f);
            float k = p.y / ProfileStep;
            int ring = Mathf.Min((int)k, Profile.Length - 2);
            float radius = Mathf.Lerp(Profile[ring], Profile[ring + 1], k - ring);
            if (p.x * p.x + p.z * p.z < radius * radius) points[n++] = p;
        }
        return points;
    }

    static float Halton(int index, int radix)
    {
        float result = 0f, fraction = 1f;
        for (; index > 0; index /= radix)
        {
            fraction /= radix;
            result += fraction * (index % radix);
        }
        return result;
    }

    // Para probar en el editor: clic derecho en el componente (con el juego en marcha)
    [ContextMenu("Probar: temporizador de 10 segundos")]
    void DebugTimer() => StartCoroutine(DebugRoutine());

    System.Collections.IEnumerator DebugRoutine()
    {
        Flip();
        while (IsFlipping) yield return null;
        StartSand(10f);
        yield return new WaitForSeconds(10f);
        Finish();
    }
}
