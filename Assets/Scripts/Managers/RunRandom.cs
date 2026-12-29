using UnityEngine;

// Para qué se usa el azar. Cada cosa tiene su propia secuencia: así, comprar o cambiar las ofertas no altera las preguntas
public enum RandomStream { Selector, Level, Shop, Boss, Bookmarks, Notes }

// Números al azar que salen siempre igual con la misma semilla. No usa UnityEngine.Random, que lo comparten las
// monedas, las borlas y otras cosas que solo se ven y no deben cambiar la partida.
[System.Serializable]
public class SeededRandom
{
    [SerializeField] private uint state = 1;

    public SeededRandom(uint seed) => state = seed != 0 ? seed : 1;   // el 0 daría siempre 0

    // De 0 (incluido) a 1 (sin incluir)
    public float Value => (Next() >> 8) * (1f / (1 << 24));

    // Entero desde 'min' hasta 'max', sin incluir 'max', como UnityEngine.Random.Range
    public int Range(int min, int max) => max <= min ? min : min + (int)(Next() % (uint)(max - min));

    // xorshift32
    uint Next()
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return state;
    }
}

// Todo el azar que afecta a la partida sale de aquí, a partir de RunState.seed. Con la misma semilla y jugando igual
// se repiten los niveles ofrecidos, la tienda, el jefe y las preguntas. Lo único de fuera son los pesos de los kana
// (KanaStats), que se guardan entre partidas: si han cambiado, cambian también los kana que salen.
public static class RunRandom
{
    static SeededRandom level;

    static RunState Run => GameManager.Instance.run;

    // Secuencia que solo depende de la semilla, de para qué es y de 'index'. Pedirla otra vez la empieza de nuevo:
    // por eso el selector ofrece lo mismo al cargar la partida
    public static SeededRandom For(RandomStream stream, int index = 0) =>
        new SeededRandom(Mix(Mix(Mix((uint)Run.seed) + (uint)stream) + (uint)index));

    // Preguntas, opciones y jugadas del nivel que se está jugando. BeginLevel la empieza al elegir el nivel
    public static SeededRandom Level => level ?? (level = For(RandomStream.Level, Run.page));
    public static void BeginLevel() => level = For(RandomStream.Level, Run.page);

    // Efectos de los marcapáginas. Se usan en cualquier momento, así que por dónde va se guarda con la partida
    public static SeededRandom Bookmarks => Run.bookmarkRandom;

    public static int NewSeed() => System.Guid.NewGuid().GetHashCode();

    // Reparte los bits, para que semillas seguidas no den partidas parecidas
    static uint Mix(uint x)
    {
        unchecked
        {
            x += 0x9E3779B9;
            x = (x ^ (x >> 16)) * 0x85EBCA6B;
            x = (x ^ (x >> 13)) * 0xC2B2AE35;
            return x ^ (x >> 16);
        }
    }
}
