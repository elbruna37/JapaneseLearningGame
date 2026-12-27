using UnityEngine;

// Geometría del papel del libro, sin objetos de Unity: qué curva hace una página en reposo a cada lado y
// qué curva hace mientras se pasa.
// Todo está en el plano de perfil del libro: x va del lomo hacia la derecha e y hacia arriba.
// Las alturas de las dos páginas en reposo son las que esperan los Canvas de la escena Game: si cambian,
// hay que recolocar los textos.
public static class LibroForma
{
    public const int Tramos = 72;              // divisiones de una hoja a lo ancho
    public const float Ancho = 2.795f;         // del lomo al borde
    public const float MedioAlto = 1.955f;     // de la mitad de la hoja al borde de arriba

    // Lomo y tapas (medidas del modelo Libro.fbx)
    public const float LomoX = -0.017f;
    public const float LomoCerrado = 0.34f;    // altura de la bisagra de la portada, con el libro cerrado
    public const float LomoAbierto = 0.20f;    // al abrirlo el lomo cede y queda por debajo de las páginas
    public const float CaraTapa = 0.018f;      // de la bisagra a la cara interior de la portada
    public const float AnguloAbierta = 184.2f; // la portada apoya su borde en la mesa
    public const float CaraContraportada = 0.03f;

    // Página derecha
    const float DerechaMenu = 0.305f;          // casi todas las hojas siguen a la derecha
    const float DerechaJuego = 0.24f;
    const float CurvaDerecha = 0.5f;           // ancho de la curva junto al lomo
    // Página izquierda: una recta que baja hacia la mesa, paralela a los Canvas de la izquierda (inclinados 7.6 grados)
    // y un poco por debajo de ellos: si sube, el papel tapa los textos
    const float IzquierdaAlto = 0.4086f;
    const float IzquierdaPendiente = 0.133f;
    const float CurvaIzquierda = 0.22f;
    // Con el libro cerrado el papel cabe entre las tapas
    const float DerechaCerrado = 0.29f;

    static float Derecha(float menu, float abierto) =>
        Mathf.Lerp(DerechaCerrado, Mathf.Lerp(DerechaJuego, DerechaMenu, menu), abierto);

    // Altura del pliegue, donde se juntan las dos páginas
    public static float Pliegue(float menu, float abierto) => Derecha(menu, abierto) + 0.015f * abierto;

    // Alturas en reposo a distancia d del lomo. 'menu' es 1 con casi todas las hojas a la derecha y 0 jugando
    static float AlturaDerecha(float d, float menu, float abierto)
    {
        float t = Mathf.Clamp01(1f - d / CurvaDerecha);
        return Derecha(menu, abierto) + t * t * (0.015f + 0.22f * (1f - t)) * abierto;
    }

    static float AlturaIzquierda(float d, float menu, float abierto)
    {
        float t = Mathf.Clamp01(1f - d / CurvaIzquierda);
        float recta = IzquierdaAlto - IzquierdaPendiente * d;
        float abierta = recta - (IzquierdaAlto - Pliegue(menu, abierto)) * t * t * t;
        // Al abrir, las primeras hojas van pegadas a la portada
        return Mathf.Lerp(CaraInteriorPortada(d), abierta, Mathf.SmoothStep(0f, 1f, abierto));
    }

    // Altura de la cara interior de la portada, ya abierta, a distancia d del lomo
    public static float CaraInteriorPortada(float d)
    {
        float a = (AnguloAbierta - 180f) * Mathf.Deg2Rad;
        return LomoAbierto + CaraTapa / Mathf.Cos(a) - Mathf.Tan(a) * Mathf.Max(0f, d + LomoX);
    }

    // Curva de una página en reposo, con todos los tramos igual de largos: el papel no se estira
    public static void Reposo(bool izquierda, float menu, float abierto, Vector2[] curva)
    {
        const float paso = 0.004f;
        float tramo = Ancho / Tramos;
        float lado = izquierda ? -1f : 1f;

        Vector2 antes = new Vector2(0f, Altura(izquierda, 0f, menu, abierto));
        curva[0] = antes;
        float recorrido = 0f;
        int i = 1;
        for (float d = paso; i <= Tramos; d += paso)
        {
            Vector2 p = new Vector2(lado * d, Altura(izquierda, d, menu, abierto));
            float largo = (p - antes).magnitude;
            while (i <= Tramos && recorrido + largo >= i * tramo)
            {
                curva[i] = Vector2.Lerp(antes, p, (i * tramo - recorrido) / largo);
                i++;
            }
            recorrido += largo;
            antes = p;
        }
    }

    static float Altura(bool izquierda, float d, float menu, float abierto) =>
        izquierda ? AlturaIzquierda(d, menu, abierto) : AlturaDerecha(d, menu, abierto);

    // Curva de una hoja que se está pasando: 'giro' va de 0 (en reposo a la derecha) a 1 (en reposo a la izquierda).
    // Cada tramo gira de un ángulo al otro. Al levantarla tira la mano del borde, que va por delante;
    // al caer lo frena el aire, y va por detrás.
    public static void Hoja(Vector2[] derecha, Vector2[] izquierda, float giro, float curvatura, Vector2[] curva)
    {
        float tramo = Ancho / Tramos;
        float vuelta = Mathf.SmoothStep(0f, 1f, giro);
        float tiron = Mathf.Sin(2f * Mathf.PI * giro) * curvatura;

        curva[0] = Vector2.Lerp(derecha[0], izquierda[0], vuelta);
        for (int i = 1; i <= Tramos; i++)
        {
            Vector2 d = derecha[i] - derecha[i - 1];
            Vector2 z = izquierda[i] - izquierda[i - 1];
            float a = Mathf.Atan2(d.y, d.x);
            float b = Mathf.Atan2(z.y, z.x);
            if (b < 0f) b += 2f * Mathf.PI;

            float s = (float)i / Tramos;
            float angulo = Mathf.Lerp(a, b, vuelta) + tiron * s * s;
            curva[i] = curva[i - 1] + new Vector2(Mathf.Cos(angulo), Mathf.Sin(angulo)) * tramo;
        }
    }
}
