using System;

// Simulación de los granos de arena del reloj. No depende de Unity, así puede ir en otro hilo.
//
// Cada grano es una esfera con gravedad, choques y rozamiento contra los demás granos y contra el
// cristal (dinámica basada en posiciones). Todo va en el espacio local del reloj, en metros y con el
// eje Y a lo largo: al girar el reloj solo cambia la dirección de la gravedad, y la arena resbala sola.
//
// El cuello es una compuerta: deja pasar los granos al ritmo que se le pide. Así la arena nunca se
// atasca y el último grano cae justo cuando se acaba el tiempo.
public class ArenaSim
{
    // Radio interior del cristal cada 5 mm de altura desde el cuello (sacado del modelo de Blender)
    const float ProfileStep = 0.005f;
    static readonly float[] Profile =
    {
        0.00302f, 0.00448f, 0.00686f, 0.00937f, 0.01202f, 0.01473f, 0.01749f, 0.02028f, 0.02313f, 0.02600f,
        0.02868f, 0.03116f, 0.03348f, 0.03561f, 0.03719f, 0.03826f, 0.03887f, 0.03882f, 0.03825f, 0.03696f,
        0.03482f, 0.03144f, 0.02638f, 0.01657f
    };
    public const float HalfHeight = 0.115f;   // del cuello al corcho

    const float Friction = 0.6f;              // entre granos: cuanto más alto, más empinado el montón
    const float WallFriction = 0.4f;          // contra el cristal
    const float ContactDamping = 0.9f;       // lo que se frena por paso al rozar
    const float MaxSpeed = 0.55f;
    const float Softness = 0.6f;              // parte de cada choque que se corrige de una vez: con 1 la arena tiembla
    const float SubStep = 1f / 360f;          // pasos muy cortos: el montón queda firme sin iterar
    const int StepsPerSearch = 2;             // cada cuántos pasos se buscan los granos vecinos

    public readonly int Count;
    public readonly float Radius;
    public readonly float[] X, Y, Z;

    // Gravedad en el espacio local del reloj (m/s²)
    public float GravityX, GravityY = -6f, GravityZ;

    // Velocidad media de los granos en el último paso: sirve para saber si la arena está quieta
    public float AverageSpeed { get; private set; }

    readonly float[] px, py, pz, vx, vy, vz, speed;
    readonly sbyte[] side;      // ampolla en la que está cada grano: +1 (Y positiva) o -1
    readonly byte[] contacts;   // cuántos granos o paredes toca
    readonly bool[] falling;    // ha cruzado el cuello y aún no ha tocado nada

    readonly int gridX, gridY;
    readonly float cell;
    readonly int[] cellStart, cellOf, sorted;
    int[] pairA, pairB;
    int pairCount;

    // Paso por el cuello
    bool flowing;
    int flowFrom;               // ampolla que se vacía
    int flowTotal, flowDone;
    float flowTime, flowDuration;
    float leftover;
    int stepIndex;

    public ArenaSim(int count, float radius, int seed = 1)
    {
        Count = count;
        Radius = radius;
        X = new float[count]; Y = new float[count]; Z = new float[count];
        px = new float[count]; py = new float[count]; pz = new float[count];
        vx = new float[count]; vy = new float[count]; vz = new float[count];
        side = new sbyte[count];
        falling = new bool[count];
        contacts = new byte[count];
        speed = new float[count];

        cell = radius * 2f;
        gridX = (int)Math.Ceiling(0.08f / cell) + 2;
        gridY = (int)Math.Ceiling(HalfHeight * 2f / cell) + 2;
        cellStart = new int[gridX * gridX * gridY + 1];
        cellOf = new int[count];
        sorted = new int[count];
        pairA = new int[count * 8];
        pairB = new int[count * 8];

        Fill(seed);
    }

    // Llena la ampolla de abajo, de abajo hacia arriba
    void Fill(int seed)
    {
        var rng = new Random(seed);
        float d = Radius * 2f;
        int n = 0;
        for (int layer = 0; n < Count; layer++)
        {
            float y = -HalfHeight + Radius + layer * d * 0.82f;
            if (y > -Radius) y = -Radius;   // no debería llegar: habría demasiados granos
            float offset = (layer & 1) * Radius;
            float max = RadiusAt(y) - Radius;
            for (float x = -0.04f + offset; x < 0.04f && n < Count; x += d)
                for (float z = -0.04f + offset; z < 0.04f && n < Count; z += d)
                {
                    bool last = y >= -Radius;
                    if (!last && x * x + z * z > max * max) continue;
                    X[n] = last ? 0f : x + ((float)rng.NextDouble() - 0.5f) * Radius * 0.2f;
                    Y[n] = y;
                    Z[n] = last ? 0f : z + ((float)rng.NextDouble() - 0.5f) * Radius * 0.2f;
                    side[n] = -1;
                    n++;
                }
        }
    }

    // Granos que hay en una ampolla: +1 (Y positiva) o -1
    public int CountIn(int bulb)
    {
        int n = 0;
        for (int i = 0; i < Count; i++) if (side[i] == bulb) n++;
        return n;
    }

    // Vacía la ampolla de arriba en 'seconds' segundos, a ritmo constante
    public void StartFlow(float seconds)
    {
        flowFrom = GravityY < 0f ? 1 : -1;
        flowTotal = CountIn(flowFrom);
        flowDone = 0;
        flowTime = 0f;
        // El último grano también tiene que caer hasta el montón dentro del tiempo
        flowDuration = Math.Max(0.05f, seconds - 0.25f);
        flowing = flowTotal > 0;
        FlowPaused = false;
    }

    public void StopFlow() => flowing = false;

    public bool IsFlowing => flowing;

    // En pausa no pasa ningún grano más; los que ya han cruzado el cuello terminan de caer
    public bool FlowPaused;

    public void Step(float dt)
    {
        leftover = Math.Min(leftover + dt, SubStep * 18f);   // si el juego va a tirones, no se acumula trabajo
        // El ritmo del cuello sigue el tiempo real aunque se salten pasos
        if (flowing && !FlowPaused) flowTime += dt;

        while (leftover >= SubStep)
        {
            leftover -= SubStep;
            if (flowing) Release();
            Integrate(SubStep);
            if (stepIndex++ % StepsPerSearch == 0) BuildPairs();
            SolvePairs();
            SolveGlass();
            SolvePairs();
            SolveGlass();
            UpdateVelocities(SubStep);
        }
    }

    // Suelta por el cuello los granos que toquen ya, empezando por los más bajos
    void Release()
    {
        int target = flowTime >= flowDuration ? flowTotal : (int)(flowTotal * (flowTime / flowDuration));
        while (flowDone < target)
        {
            int best = -1;
            float bestY = float.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                if (side[i] != flowFrom) continue;
                float h = Y[i] * flowFrom;
                if (h < bestY) { bestY = h; best = i; }
            }
            if (best < 0) break;
            side[best] = (sbyte)-flowFrom;
            falling[best] = true;
            flowDone++;
        }
        if (flowDone >= flowTotal) flowing = false;
    }

    void Integrate(float h)
    {
        float gx = GravityX * h, gy = GravityY * h, gz = GravityZ * h;
        for (int i = 0; i < Count; i++)
        {
            vx[i] += gx; vy[i] += gy; vz[i] += gz;
            float s = vx[i] * vx[i] + vy[i] * vy[i] + vz[i] * vz[i];
            if (s > MaxSpeed * MaxSpeed)
            {
                float k = MaxSpeed / (float)Math.Sqrt(s);
                vx[i] *= k; vy[i] *= k; vz[i] *= k;
            }
            speed[i] = Math.Min(MaxSpeed, (float)Math.Sqrt(s));
            contacts[i] = 0;
            px[i] = X[i]; py[i] = Y[i]; pz[i] = Z[i];
            X[i] += vx[i] * h; Y[i] += vy[i] * h; Z[i] += vz[i] * h;
        }
    }

    int Clamp(int v, int max) => v < 0 ? 0 : (v >= max ? max - 1 : v);

    // Pares de granos cercanos, con una rejilla de celdas del tamaño de un grano
    void BuildPairs()
    {
        Array.Clear(cellStart, 0, cellStart.Length);
        for (int i = 0; i < Count; i++)
        {
            int cx = Clamp((int)((X[i] + 0.04f) / cell) + 1, gridX);
            int cy = Clamp((int)((Y[i] + HalfHeight) / cell) + 1, gridY);
            int cz = Clamp((int)((Z[i] + 0.04f) / cell) + 1, gridX);
            int c = (cy * gridX + cz) * gridX + cx;
            cellOf[i] = c;
            cellStart[c]++;
        }
        int sum = 0;
        for (int c = 0; c < cellStart.Length; c++) { sum += cellStart[c]; cellStart[c] = sum; }
        for (int i = Count - 1; i >= 0; i--) sorted[--cellStart[cellOf[i]]] = i;

        // Cada celda se compara consigo misma y con la mitad de sus vecinas, para no repetir pares
        pairCount = 0;
        for (int s = 0; s < Count; s++)
        {
            int a = sorted[s], c = cellOf[a];
            for (int t = s + 1; t < cellStart[c + 1]; t++) TryPair(a, sorted[t]);
            int cx = c % gridX, cz = c / gridX % gridX, cy = c / (gridX * gridX);
            if (cx + 1 < gridX) PairWithRow(a, c + 1, c + 1);
            for (int k = 0; k < 4; k++)
            {
                int y = cy + (k == 0 ? 0 : 1), z = cz + (k == 0 ? 1 : k - 2);
                if (y >= gridY || z < 0 || z >= gridX) continue;
                int row = (y * gridX + z) * gridX;
                PairWithRow(a, row + Math.Max(cx - 1, 0), row + Math.Min(cx + 1, gridX - 1));
            }
        }
    }

    void PairWithRow(int a, int firstCell, int lastCell)
    {
        int to = cellStart[lastCell + 1];
        for (int t = cellStart[firstCell]; t < to; t++) TryPair(a, sorted[t]);
    }

    void TryPair(int a, int b)
    {
        float dx = X[a] - X[b], dy = Y[a] - Y[b], dz = Z[a] - Z[b];
        if (dx * dx + dy * dy + dz * dz > cell * cell * 1.1f) return;
        if (side[a] != side[b] || (falling[a] && falling[b])) return;   // el chorro no choca consigo mismo
        if (pairCount == pairA.Length)
        {
            Array.Resize(ref pairA, pairCount * 2);
            Array.Resize(ref pairB, pairCount * 2);
        }
        pairA[pairCount] = a;
        pairB[pairCount++] = b;
    }

    void SolvePairs()
    {
        float d = Radius * 2f, d2 = d * d;
        for (int p = 0; p < pairCount; p++)
        {
            int a = pairA[p], b = pairB[p];
            float nx = X[a] - X[b], ny = Y[a] - Y[b], nz = Z[a] - Z[b];
            float l2 = nx * nx + ny * ny + nz * nz;
            if (l2 >= d2) continue;
            falling[a] = falling[b] = false;
            contacts[a]++; contacts[b]++;

            float l = (float)Math.Sqrt(l2);
            if (l < 1e-7f) { nx = 0f; ny = 1f; nz = 0f; }
            else { nx /= l; ny /= l; nz /= l; }

            float depth = d - l, push = depth * 0.5f * Softness;
            X[a] += nx * push; Y[a] += ny * push; Z[a] += nz * push;
            X[b] -= nx * push; Y[b] -= ny * push; Z[b] -= nz * push;

            // Rozamiento: frena lo que uno resbala sobre el otro
            float tx = X[a] - px[a] - X[b] + px[b];
            float ty = Y[a] - py[a] - Y[b] + py[b];
            float tz = Z[a] - pz[a] - Z[b] + pz[b];
            float n = tx * nx + ty * ny + tz * nz;
            tx -= n * nx; ty -= n * ny; tz -= n * nz;
            float t = (float)Math.Sqrt(tx * tx + ty * ty + tz * tz);
            if (t < 1e-9f) continue;
            float k = Math.Min(1f, Friction * depth / t) * 0.5f * Softness;
            tx *= k; ty *= k; tz *= k;
            X[a] -= tx; Y[a] -= ty; Z[a] -= tz;
            X[b] += tx; Y[b] += ty; Z[b] += tz;
        }
    }

    static float RadiusAt(float y)
    {
        float t = Math.Abs(y) / ProfileStep;
        int i = Math.Min((int)t, Profile.Length - 2);
        t = Math.Min(t - i, 1f);
        return Profile[i] + (Profile[i + 1] - Profile[i]) * t;
    }

    void SolveGlass()
    {
        for (int i = 0; i < Count; i++)
        {
            // Cuello: los granos se quedan en su ampolla mientras no les toque pasar
            if (!falling[i] && Y[i] * side[i] < Radius) Y[i] = Radius * side[i];

            // Corchos
            float top = HalfHeight - Radius;
            if (Y[i] > top) { Y[i] = top; falling[i] = false; }
            else if (Y[i] < -top) { Y[i] = -top; falling[i] = false; }

            // Pared del cristal
            float y = Y[i];
            float rho = (float)Math.Sqrt(X[i] * X[i] + Z[i] * Z[i]);
            if (rho < 1e-7f) continue;
            float wall = RadiusAt(y);
            float slope = (RadiusAt(y + 0.0005f) - RadiusAt(y - 0.0005f)) / 0.001f;
            float inv = 1f / (float)Math.Sqrt(1f + slope * slope);
            float depth = Radius - (wall - rho) * inv;
            if (depth <= 0f) continue;
            contacts[i]++;

            float nx = -X[i] / rho * inv, ny = slope * inv, nz = -Z[i] / rho * inv;
            X[i] += nx * depth; Y[i] += ny * depth; Z[i] += nz * depth;
            if (Math.Abs(y) > 0.03f) falling[i] = false;

            float tx = X[i] - px[i], ty = Y[i] - py[i], tz = Z[i] - pz[i];
            float n = tx * nx + ty * ny + tz * nz;
            tx -= n * nx; ty -= n * ny; tz -= n * nz;
            float t = (float)Math.Sqrt(tx * tx + ty * ty + tz * tz);
            if (t < 1e-9f) continue;
            float k = Math.Min(1f, WallFriction * depth / t);
            X[i] -= tx * k; Y[i] -= ty * k; Z[i] -= tz * k;
        }
    }

    void UpdateVelocities(float h)
    {
        const float StillSpeed = 0.008f;   // menos de lo que acelera la gravedad en un paso
        float total = 0f, inv = 1f / h;
        for (int i = 0; i < Count; i++)
        {
            float dx = (X[i] - px[i]) * inv, dy = (Y[i] - py[i]) * inv, dz = (Z[i] - pz[i]) * inv;
            float v = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (contacts[i] >= 4 && v < StillSpeed)
            {
                // Apoyado y casi quieto: se queda donde estaba, así el montón no se deshace solo
                X[i] = px[i]; Y[i] = py[i]; Z[i] = pz[i];
                vx[i] = vy[i] = vz[i] = 0f;
                continue;
            }
            // Un choque nunca acelera un grano: la arena no rebota
            float k = v > speed[i] ? speed[i] / v : 1f;
            if (contacts[i] > 0) k *= ContactDamping;
            vx[i] = dx * k; vy[i] = dy * k; vz[i] = dz * k;
            total += v * k;
        }
        AverageSpeed = total / Count;
    }
}
