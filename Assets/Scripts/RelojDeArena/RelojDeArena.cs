using System.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

// Reloj de arena que hace de temporizador. En reposo está de pie en el escritorio; al usarlo se
// acerca a la cámara, se da la vuelta y la arena cae grano a grano durante los segundos pedidos.
//
// Uso: Flip(), esperar a que IsFlipping sea false, StartSand(segundos) y Finish() al terminar.
// Los granos no son GameObjects: los calcula ArenaSim en otro hilo y se dibujan por lotes.
public class RelojDeArena : MonoBehaviour
{
    [Tooltip("El modelo (hijo de este objeto). Es lo que gira al darle la vuelta")]
    [SerializeField] private Transform body;

    [Header("Movimiento")]
    [SerializeField] private float flipTime = 0.9f;
    [SerializeField] private float returnTime = 0.6f;
    [Tooltip("Dónde se coloca en pantalla mientras cuenta (0-1): x hacia la derecha, y hacia arriba")]
    [SerializeField] private Vector2 screenPosition = new Vector2(0.895f, 0.5f);
    [Tooltip("Distancia a la cámara mientras cuenta: cuanto menos, más grande se ve")]
    [SerializeField] private float cameraDistance = 1.4f;
    [Tooltip("Grados que se inclina respecto a la cámara, para que se vea la tapa")]
    [SerializeField] private float tilt = 12f;

    [Header("Arena")]
    [SerializeField] private Material sandMaterial;
    [SerializeField] private int grainCount = 3200;
    [Tooltip("Radio de cada grano en metros, con el reloj a escala 1. Si se cambia, ajustar también el número de granos")]
    [SerializeField] private float grainRadius = 0.0017f;
    [SerializeField] private float gravity = 6f;
    [SerializeField] private Color darkGrain = new Color(0.68f, 0.58f, 0.42f);
    [SerializeField] private Color lightGrain = new Color(0.90f, 0.81f, 0.64f);
    [Tooltip("Si se responde antes de tiempo, segundos que tarda en caer la arena que queda")]
    [SerializeField] private float drainTime = 1f;

    const int BatchSize = 1023;      // máximo de Graphics.DrawMeshInstanced
    const int Orientations = 16;     // giros distintos del dibujo de un grano, para que no se note que se repite
    const float SleepSpeed = 0.0005f;
    const float SleepDelay = 0.5f;

    public bool IsFlipping { get; private set; }

    private ArenaSim sim;
    private Task simTask;
    private Vector3[] grains;        // copia de las posiciones para dibujar mientras el otro hilo calcula
    private float pendingTime;
    private float stillTime;
    private Vector3 lastGravity;

    private Mesh grainMesh;
    private Matrix4x4[] orientations;
    private readonly Matrix4x4[] oriented = new Matrix4x4[Orientations];
    private Matrix4x4[][] matrices;
    private MaterialPropertyBlock[] blocks;

    private Vector3 restPosition;
    private Quaternion restRotation;
    private Quaternion bodyRotation;
    private float angle;             // giro acumulado del cuerpo: 0 o 180
    private bool raised;

    void Awake()
    {
        if (body == null) body = transform.GetChild(0);
        restPosition = transform.position;
        restRotation = transform.rotation;
        bodyRotation = body.localRotation;

        // El cristal no debe dar sombra a la arena de dentro
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            if (r.sharedMaterial != null && r.sharedMaterial.renderQueue >= (int)RenderQueue.Transparent)
                r.shadowCastingMode = ShadowCastingMode.Off;

        sim = new ArenaSim(grainCount, grainRadius);
        grains = new Vector3[grainCount];
        CopyGrains();
        CreateBatches();
    }

    void OnDisable()
    {
        WaitForSim();
    }

    void OnDestroy()
    {
        if (grainMesh != null) Destroy(grainMesh);
    }

    // =========================
    // TEMPORIZADOR
    // =========================

    // Se acerca a la cámara y se da la vuelta. La arena queda arriba, sin caer todavía
    public void Flip()
    {
        WaitForSim();
        sim.StopFlow();
        raised = true;
        IsFlipping = true;
        KillTweens();

        // Si se cortó un giro a medias, este sigue hasta la siguiente posición vertical
        float target = (Mathf.Round(angle / 180f) + 1f) * 180f;

        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 point = cam.ViewportToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, cameraDistance));
            // De frente a la cámara aunque esté a un lado de la pantalla
            Quaternion facing = Quaternion.LookRotation(point - cam.transform.position, cam.transform.up);
            MoveTo(point, facing * Quaternion.Euler(-tilt, 0f, 0f), flipTime);
        }

        DOTween.To(() => angle, SetAngle, target, flipTime)
            .SetEase(Ease.InOutCubic)
            .SetTarget(body)
            .SetLink(gameObject)
            .OnComplete(() =>
            {
                SetAngle(target % 360f);
                IsFlipping = false;
            });
    }

    // Deja caer la arena: el último grano llega abajo a los 'seconds' segundos
    public void StartSand(float seconds)
    {
        WaitForSim();
        ApplyGravity();
        sim.StartFlow(seconds);
        pendingTime = 0f;
        stillTime = 0f;
    }

    // Vuelve al escritorio. Si queda arena arriba, termina de caer deprisa para la próxima vez
    public void Finish()
    {
        if (!raised) return;
        raised = false;
        IsFlipping = false;
        KillTweens();

        // Si se respondió en pleno giro, acaba en la posición vertical más cercana mientras baja
        float upright = Mathf.Round(angle / 180f) * 180f;
        DOTween.To(() => angle, SetAngle, upright, returnTime)
            .SetTarget(body)
            .SetLink(gameObject)
            .OnComplete(() =>
            {
                SetAngle(upright % 360f);
                StartSand(drainTime);
            });
        MoveTo(restPosition, restRotation, returnTime);
    }

    void MoveTo(Vector3 position, Quaternion rotation, float time)
    {
        transform.DOMove(position, time).SetEase(Ease.InOutCubic).SetLink(gameObject);
        transform.DORotateQuaternion(rotation, time).SetEase(Ease.InOutCubic).SetLink(gameObject);
    }

    void KillTweens()
    {
        transform.DOKill();
        DOTween.Kill(body);
    }

    void SetAngle(float value)
    {
        angle = value;
        body.localRotation = Quaternion.AngleAxis(angle, Vector3.forward) * bodyRotation;
    }

    // =========================
    // ARENA
    // =========================

    void LateUpdate()
    {
        pendingTime += Time.deltaTime;

        // Si el otro hilo aún no ha terminado, se dibuja lo último y el tiempo se suma al paso siguiente
        if (simTask == null || simTask.IsCompleted)
        {
            if (simTask != null)
            {
                if (simTask.IsFaulted) Debug.LogException(simTask.Exception);
                simTask = null;
                CopyGrains();
            }
            if (NeedsStep()) StartStep();
            else pendingTime = 0f;
        }

        Draw();
    }

    // Con la arena quieta no se calcula nada
    bool NeedsStep()
    {
        bool moved = ApplyGravity();
        if (moved || sim.IsFlowing || sim.AverageSpeed > SleepSpeed)
            stillTime = 0f;
        else
            stillTime += pendingTime;
        return stillTime < SleepDelay;
    }

    // Gravedad hacia la base del soporte, vista desde el cuerpo que gira. Devuelve si ha cambiado
    bool ApplyGravity()
    {
        Vector3 g = body.InverseTransformDirection(-transform.up) * gravity;
        sim.GravityX = g.x;
        sim.GravityY = g.y;
        sim.GravityZ = g.z;
        bool changed = (g - lastGravity).sqrMagnitude > 1e-6f;
        lastGravity = g;
        return changed;
    }

    void StartStep()
    {
        float dt = pendingTime;
        pendingTime = 0f;
#if UNITY_WEBGL && !UNITY_EDITOR
        sim.Step(dt);   // WebGL no tiene hilos
        CopyGrains();
#else
        simTask = Task.Run(() => sim.Step(dt));
#endif
    }

    void WaitForSim()
    {
        if (simTask == null) return;
        try { simTask.Wait(); }
        catch (System.AggregateException e) { Debug.LogException(e); }
        simTask = null;
    }

    void CopyGrains()
    {
        for (int i = 0; i < grains.Length; i++)
            grains[i] = new Vector3(sim.X[i], sim.Y[i], sim.Z[i]);
    }

    void CreateBatches()
    {
        grainMesh = CreateGrainMesh();
        int batches = (grainCount + BatchSize - 1) / BatchSize;
        matrices = new Matrix4x4[batches][];
        blocks = new MaterialPropertyBlock[batches];
        var rng = new System.Random(7);

        orientations = new Matrix4x4[Orientations];
        for (int i = 0; i < Orientations; i++)
            orientations[i] = Matrix4x4.Rotate(Quaternion.Euler(rng.Next(360), rng.Next(360), rng.Next(360)));

        for (int b = 0; b < batches; b++)
        {
            int size = Mathf.Min(BatchSize, grainCount - b * BatchSize);
            matrices[b] = new Matrix4x4[size];
            var colors = new Vector4[size];
            for (int i = 0; i < size; i++)
            {
                // SetVectorArray no convierte el espacio de color: hay que pasarlo ya convertido
                Color c = Color.Lerp(darkGrain, lightGrain, (float)rng.NextDouble());
                colors[i] = QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
            }
            blocks[b] = new MaterialPropertyBlock();
            blocks[b].SetVectorArray("_Color", colors);
        }
    }

    void Draw()
    {
        if (sandMaterial == null) return;

        Matrix4x4 toWorld = body.localToWorldMatrix;
        Matrix4x4 scaled = toWorld * Matrix4x4.Scale(Vector3.one * grainRadius);
        for (int i = 0; i < Orientations; i++) oriented[i] = scaled * orientations[i];

        for (int b = 0; b < matrices.Length; b++)
        {
            Matrix4x4[] batch = matrices[b];
            for (int i = 0; i < batch.Length; i++)
            {
                Matrix4x4 m = oriented[i % Orientations];
                Vector3 p = toWorld.MultiplyPoint3x4(grains[b * BatchSize + i]);
                m.m03 = p.x;
                m.m13 = p.y;
                m.m23 = p.z;
                batch[i] = m;
            }
            Graphics.DrawMeshInstanced(grainMesh, 0, sandMaterial, batch, batch.Length, blocks[b],
                ShadowCastingMode.On, true, gameObject.layer);
        }
    }

    // Cada grano simulado se dibuja como un puñado de granitos, para que la arena parezca más fina
    // sin tener que calcular más. Radio total aproximado: 1.
    static Mesh CreateGrainMesh()
    {
        Vector3[] axes = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        int[] faces = { 0, 4, 3, 0, 3, 5, 0, 5, 2, 0, 2, 4, 1, 3, 4, 1, 5, 3, 1, 2, 5, 1, 4, 2 };   // octaedro
        const float Offset = 0.6f, Size = 0.62f;

        var rng = new System.Random(3);
        var vertices = new Vector3[36];
        var normals = new Vector3[36];
        var colors = new Color[36];
        var triangles = new int[6 * faces.Length];
        for (int g = 0; g < 6; g++)
        {
            float shade = 0.75f + 0.25f * (float)rng.NextDouble();
            Quaternion turn = Quaternion.Euler(rng.Next(360), rng.Next(360), rng.Next(360));
            for (int i = 0; i < 6; i++)
            {
                Vector3 n = turn * axes[i];
                vertices[g * 6 + i] = axes[g] * Offset + n * Size;
                normals[g * 6 + i] = n;
                colors[g * 6 + i] = new Color(shade, shade, shade);
            }
            for (int i = 0; i < faces.Length; i++) triangles[g * faces.Length + i] = g * 6 + faces[i];
        }

        var mesh = new Mesh { name = "Grano" };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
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
