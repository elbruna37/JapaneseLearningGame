using UnityEngine;

// Borla del marcapáginas como una cuerda de verdad. Va en la raíz del prefab Marcapaginas, junto a BookmarkView.
// Mueve los huesos Cuerda_01..08 (el cordón) y Flecos_01..03 del modelo. Reacciona sola a todo lo que haga el
// marcapáginas (crecer, volar al comprarlo, salir y meterse en el libro...), sin Rigidbody ni animaciones.
//
// La cuerda es una cadena de puntos (Verlet): cada uno cae y arrastra su inercia, y después se corrigen para que no se
// estire, no se doble demasiado y no se meta en el marcapáginas. El primero va atado a la anilla.
// - Tumbado en la página, la cuerda se apoya y el roce la deja donde cae.
// - De frente a la cámara, cuelga y se balancea a un lado del marcapáginas o por detrás, sin tapar el texto.
// - Cada vez que aparece un marcapáginas se sortea hacia dónde cae su borla: izquierda, derecha o detrás.
// Todo se calcula en el espacio del marcapáginas, así que se comporta igual con cualquier tamaño.
[DefaultExecutionOrder(100)]   // después de BookmarkInventory, que coloca el marcapáginas en su LateUpdate
[DisallowMultipleComponent]
public class TasselRope : MonoBehaviour
{
    [Header("Movimiento")]
    [Tooltip("Peso. Más alto: cae y se balancea más rápido")]
    [SerializeField] private float gravity = 22f;
    [Tooltip("Cuánto nota la cuerda los movimientos del marcapáginas (0 = nada)")]
    [SerializeField, Range(0f, 1.5f)] private float inertia = 0.5f;
    [Tooltip("Resistencia del aire: más alto, menos rato balanceándose")]
    [SerializeField] private float airDrag = 1.6f;
    [Tooltip("Roce con la página: más alto, antes se queda quieta al apoyarse")]
    [SerializeField, Range(0f, 1f)] private float friction = 0.35f;
    [Tooltip("Cuánto cae hacia abajo en la pantalla cuando el marcapáginas se levanta de la página")]
    [SerializeField] private float hangStrength = 2.5f;

    [Header("Cuerda")]
    [Tooltip("Cuánto se puede doblar el cordón en cada articulación, en grados")]
    [SerializeField, Range(5f, 90f)] private float cordBend = 40f;
    [Tooltip("Cuánto se pueden doblar los flecos en cada articulación, en grados")]
    [SerializeField, Range(1f, 60f)] private float tasselBend = 18f;
    [Tooltip("Repeticiones para que no se estire: más alto, más firme")]
    [SerializeField, Range(2, 30)] private int iterations = 12;

    [Header("Hacia dónde cae (al azar)")]
    [Tooltip("Cuántas veces cae por detrás del marcapáginas (0 = nunca, 1 = siempre). El resto, a izquierda o derecha")]
    [SerializeField, Range(0f, 1f)] private float behindChance = 0.33f;
    [Tooltip("Fuerza con la que, apoyada en la página, tiende hacia la caída que le ha tocado")]
    [SerializeField] private float settlePull = 45f;
    [Tooltip("Fuerza con la que, al levantar el marcapáginas, la cuerda se va al lado que le ha tocado (o hacia atrás) antes de colgar")]
    [SerializeField] private float sidePull = 35f;
    [Tooltip("Hasta dónde puede llegar a los lados, desde el centro del marcapáginas (su cuerpo llega a 0.3)")]
    [SerializeField] private float maxReach = 0.8f;
    [Tooltip("Hasta dónde puede llegar por arriba (la anilla está a 2.15)")]
    [SerializeField] private float maxHeight = 2.45f;

    const string CordPrefix = "Cuerda_", TasselPrefix = "Flecos_";
    const float TipLength = 0.235f;     // del último hueso a la punta de los flecos
    const float MaxStep = 1f / 180f;    // subpasos cortos: estable aunque baje la tasa de imágenes
    const float MaxDelta = 0.05f;
    const float MaxSpeed = 14f;
    const float MaxKick = 8f;
    const float MaxSettle = 14f;

    // Cuerpo del marcapáginas visto de frente: un rectángulo con las esquinas redondeadas
    static readonly Vector2 BodyCenter = new Vector2(0f, 1.05f), BodyHalf = new Vector2(0.3f, 1.05f);
    const float BodyCorner = 0.2f, CordRadius = 0.015f, KnotRadius = 0.05f, TasselRadius = 0.075f;
    const float BehindGap = 0.032f;     // entre el reverso y la cuerda que pasa por detrás

    Transform[] bones;
    Quaternion[] restRotations;
    Vector3[] restDirections;
    Quaternion parentRotation;
    int cordBones;
    bool behind;                        // le ha tocado caer por detrás
    float lifted;                       // 0 tumbado en la página, 1 levantado de frente a la cámara

    // Puntos de la cuerda, en el espacio de este objeto: uno por hueso y la punta
    Vector3[] points, previous, velocities, home;
    Vector3[] frameVelocity;
    float[] lengths, radii;
    Matrix4x4 lastMatrix;
    bool hasLast;

    void Awake()
    {
        if (!FindBones())
        {
            Debug.LogWarning("TasselRope: el modelo de " + name + " no tiene los huesos Cuerda_ y Flecos_, la borla no se moverá", this);
            enabled = false;
            return;
        }

        int n = bones.Length;
        restRotations = new Quaternion[n];
        restDirections = new Vector3[n];
        lengths = new float[n];
        radii = new float[n + 1];
        points = new Vector3[n + 1];
        previous = new Vector3[n + 1];
        velocities = new Vector3[n + 1];
        home = new Vector3[n + 1];
        frameVelocity = new Vector3[n + 1];

        Quaternion toLocal = Quaternion.Inverse(transform.rotation);
        parentRotation = toLocal * bones[0].parent.rotation;
        for (int i = 0; i < n; i++)
        {
            points[i] = transform.InverseTransformPoint(bones[i].position);
            restRotations[i] = toLocal * bones[i].rotation;
            restDirections[i] = restRotations[i] * Vector3.up;   // los huesos van a lo largo de su Y
        }
        points[n] = points[n - 1] + restDirections[n - 1] * TipLength;
        for (int i = 0; i < n; i++) lengths[i] = (points[i + 1] - points[i]).magnitude;
        for (int i = 0; i <= n; i++) radii[i] = i > cordBones ? TasselRadius : i == cordBones ? KnotRadius : CordRadius;
    }

    bool FindBones()
    {
        var found = new System.Collections.Generic.List<Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith(CordPrefix)) found.Add(t);
        cordBones = found.Count;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith(TasselPrefix)) found.Add(t);
        bones = found.ToArray();   // van encadenados, así que ya salen de la anilla a la punta
        return cordBones > 0 && bones.Length > cordBones;
    }

    void OnEnable() => Scatter();

    // Sortea hacia dónde cae la borla y la deja ahí, quieta
    public void Scatter()
    {
        if (points == null) return;
        PickHome();
        lifted = 0f;
        for (int i = 1; i < points.Length; i++)
        {
            points[i] = home[i];
            points[i].z = Floor(i, BodyDistance(home[i], out _));
            velocities[i] = Vector3.zero;
        }
        hasLast = false;
        Pose();
    }

    // Sigue la cuerda de otro marcapáginas tal y como está (al comprarlo, el de la tienda pasa a ser el del libro)
    public void CopyFrom(TasselRope other)
    {
        if (other == null || points == null || other.points == null || other.points.Length != points.Length) return;
        for (int i = 1; i < points.Length; i++)
        {
            points[i] = other.points[i];
            velocities[i] = other.velocities[i];
            home[i] = other.home[i];
        }
        behind = other.behind;
        hasLast = false;
        Pose();
    }

    // ---------- Caída al azar ----------

    void PickHome()
    {
        behind = Random.value < behindChance;
        for (int attempt = 0; attempt < 120; attempt++)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            if (behind)
            {
                if (TryHome(side * Random.Range(0f, 70f), side * Random.Range(125f, 235f), Random.Range(0.4f, 1f))) return;
                continue;
            }
            if (TryHome(side * Random.Range(-110f, 80f), side * Random.Range(45f, 200f), Random.Range(0.6f, 1.6f))) return;
        }
        behind = false;
        TryHome(45f, 175f, 1f);
    }

    // Forma que empieza hacia 'from' y acaba hacia 'to' (grados desde arriba). Falso si no cabe
    bool TryHome(float from, float to, float curve)
    {
        home[0] = points[0];
        bool fits = true;
        for (int i = 0; i < bones.Length; i++)
        {
            float t = Mathf.Clamp01((i + 0.5f) / cordBones);
            float angle = Mathf.Lerp(from, to, Mathf.Pow(t, curve)) * Mathf.Deg2Rad;
            home[i + 1] = home[i] + new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f) * lengths[i];

            Vector3 p = home[i + 1];
            if (Mathf.Abs(p.x) > maxReach || p.y > maxHeight || (!behind && BodyDistance(p, out _) < radii[i + 1])) fits = false;
        }
        return fits;
    }

    // ---------- Simulación ----------

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || Mathf.Abs(transform.lossyScale.x) < 1e-4f) return;   // en pausa se queda como está

        FollowBookmark(dt);
        dt = Mathf.Min(dt, MaxDelta);
        int steps = Mathf.CeilToInt(dt / MaxStep);
        for (int s = 0; s < steps; s++) Step(dt / steps);
        Pose();
    }

    // El marcapáginas se ha movido: la cuerda lo nota al revés, como un tirón (inercia) y como viento
    void FollowBookmark(float dt)
    {
        Matrix4x4 now = transform.localToWorldMatrix;
        Quaternion toLocal = Quaternion.Inverse(transform.rotation);
        float scale = Mathf.Abs(transform.lossyScale.x);
        for (int i = 1; i < points.Length; i++)
        {
            Vector3 v = hasLast ? toLocal * (now.MultiplyPoint3x4(points[i]) - lastMatrix.MultiplyPoint3x4(points[i])) / (dt * scale) : Vector3.zero;
            if (hasLast)
            {
                velocities[i] -= Vector3.ClampMagnitude((v - frameVelocity[i]) * inertia, MaxKick);
                velocities[i] -= Vector3.ClampMagnitude(v * (airDrag * inertia * Mathf.Min(dt, MaxDelta)), 1f);
            }
            frameVelocity[i] = v;
        }
        lastMatrix = now;
        hasLast = true;
    }

    void Step(float h)
    {
        // Peso hacia el suelo. La parte que va a lo largo del marcapáginas se exagera, porque se ve casi desde arriba
        Vector3 weight = transform.InverseTransformDirection(Vector3.down) * gravity;
        float press = Mathf.Max(0f, -weight.z);
        weight.x *= hangStrength;
        weight.y *= hangStrength;
        float lying = 1f - Mathf.InverseLerp(0.35f, 0.7f, new Vector2(weight.x, weight.y).magnitude / Mathf.Max(gravity, 0.01f));

        lifted = 1f - lying;

        // Metido en el libro el marcapáginas se aplana: ahí la cuerda no se levanta, para no asomar por la hoja
        Vector3 s = transform.lossyScale;
        float maxZ = Mathf.InverseLerp(0.4f, 1f, Mathf.Abs(s.z / s.x)) * 1.5f;

        float side = Mathf.Sign(home[home.Length - 1].x);
        float keep = Mathf.Exp(-airDrag * h);
        for (int i = 1; i < points.Length; i++)
        {
            Vector3 v = velocities[i] + weight * h;

            Vector3 toHome = home[i] - points[i];
            toHome.z = 0f;
            v += Vector3.ClampMagnitude(toHome * settlePull, MaxSettle) * (lying * h);
            if (behind) v.z -= sidePull * lifted * h;
            else if (points[i].x * side < BodyHalf.x) v.x += side * sidePull * lifted * h;   // aún no ha caído a su lado
            v *= keep;

            if (points[i].z <= Floor(i, BodyDistance(points[i], out _)) + 0.002f)   // apoyada: roce
            {
                var flat = new Vector2(v.x, v.y);
                flat = Vector2.MoveTowards(flat, Vector2.zero, friction * press * h) * Mathf.Exp(-lying * 6f * h);
                v.x = flat.x;
                v.y = flat.y;
            }

            v = Vector3.ClampMagnitude(v, MaxSpeed);
            previous[i] = points[i];
            points[i] += v * h;
        }

        for (int k = 0; k < iterations; k++)
        {
            for (int i = 1; i < bones.Length; i++) LimitBend(i);
            for (int i = 0; i < bones.Length; i++) KeepLength(i);
            for (int i = 1; i < points.Length; i++) Collide(i, maxZ);
        }

        for (int i = 1; i < points.Length; i++)
            velocities[i] = Vector3.ClampMagnitude((points[i] - previous[i]) / h, MaxSpeed);
    }

    void KeepLength(int i)
    {
        Vector3 d = points[i + 1] - points[i];
        float length = d.magnitude;
        if (length < 1e-6f) return;
        d *= (length - lengths[i]) / length;
        if (i == 0) points[1] -= d;   // el primero está atado a la anilla
        else
        {
            points[i] += d * 0.5f;
            points[i + 1] -= d * 0.5f;
        }
    }

    // Si la articulación se dobla de más, separa los dos puntos vecinos
    void LimitBend(int i)
    {
        // Colgando por detrás el cordón se dobla del todo: si no, a veces se quedaba enroscado en un lazo que no se deshacía
        float cord = behind ? Mathf.Lerp(cordBend, 175f, lifted) : cordBend;
        float bend = (i >= cordBones ? tasselBend : cord) * Mathf.Deg2Rad;
        float a = lengths[i - 1], b = lengths[i];
        float min = Mathf.Sqrt(a * a + b * b + 2f * a * b * Mathf.Cos(bend));
        Vector3 d = points[i + 1] - points[i - 1];
        float length = d.magnitude;
        if (length >= min || length < 1e-6f) return;
        d *= (min - length) / length;
        if (i == 1) points[2] += d;
        else
        {
            points[i - 1] -= d * 0.5f;
            points[i + 1] += d * 0.5f;
        }
    }

    // Ni atraviesa la página ni el marcapáginas: lo rodea por un lado o, si le ha tocado, pasa por detrás
    void Collide(int i, float maxZ)
    {
        Vector3 p = points[i];
        float distance = BodyDistance(p, out Vector2 outwards);
        float floor = Floor(i, distance);
        p.z = Mathf.Clamp(p.z, floor, maxZ);
        if (distance < radii[i])
        {
            if (behind && p.z < floor * 0.3f) p.z = floor;   // ya va por debajo del borde: sigue por detrás
            else
            {
                Vector2 push = outwards * (radii[i] - distance);
                p.x += push.x;
                p.y += push.y;
            }
        }
        points[i] = p;
    }

    // Hasta dónde puede bajar un punto. Fuera del marcapáginas, hasta la página; si va por detrás, baja al acercarse
    // al borde, y con el marcapáginas levantado ya no hay página: puede bajar en todas partes y no se engancha en el canto
    float Floor(int i, float distance)
    {
        if (!behind) return 0f;
        float near = 1f - Mathf.SmoothStep(0f, 1f, (distance - radii[i]) / 0.1f);
        return -(radii[i] + BehindGap) * Mathf.Max(near, lifted);
    }

    // Distancia al borde del cuerpo (negativa dentro) y hacia dónde se sale
    static float BodyDistance(Vector2 p, out Vector2 outwards)
    {
        Vector2 local = p - BodyCenter;
        var sign = new Vector2(local.x < 0f ? -1f : 1f, local.y < 0f ? -1f : 1f);
        Vector2 q = new Vector2(Mathf.Abs(local.x), Mathf.Abs(local.y)) - BodyHalf + Vector2.one * BodyCorner;
        if (q.x > 0f && q.y > 0f)
        {
            float d = q.magnitude;
            outwards = d > 1e-6f ? Vector2.Scale(q / d, sign) : new Vector2(sign.x, 0f);
            return d - BodyCorner;
        }
        outwards = q.x > q.y ? new Vector2(sign.x, 0f) : new Vector2(0f, sign.y);
        return Mathf.Max(q.x, q.y) - BodyCorner;
    }

    // Gira cada hueso hacia el siguiente punto. Solo giros: la malla no se estira
    void Pose()
    {
        Quaternion parent = parentRotation;
        for (int i = 0; i < bones.Length; i++)
        {
            Vector3 d = points[i + 1] - points[i];
            Vector3 rest = restDirections[i];
            // Primero en el plano y luego lo que se levanta: así no se retuerce
            float turn = Vector2.SignedAngle(rest, d);
            Quaternion rotation = Quaternion.AngleAxis(turn, Vector3.forward) * restRotations[i];
            rotation = Quaternion.FromToRotation(rotation * Vector3.up, d) * rotation;
            bones[i].localRotation = Quaternion.Inverse(parent) * rotation;
            parent = rotation;
        }
    }
}
