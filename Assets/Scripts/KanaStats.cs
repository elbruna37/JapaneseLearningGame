using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// Memoria de los kana que falla el jugador, para que salgan más a menudo en los tests.
// Se guarda entre partidas en un JSON (kana_stats.json en Application.persistentDataPath):
// aunque la partida se reinicie al perder, el juego recuerda qué kana te cuestan.
// Hiragana y katakana llevan pesos separados, porque se aprenden por separado.
//
// Reglas (documento "Progresión roguelike del tutorial de kana"):
// 1. Todos los kana empiezan con peso 1.
// 2. Al fallar un kana, su peso sube 2 puntos, hasta un máximo de 5.
// 3. Al acertarlo, baja 1 punto, sin bajar de 1.
// 4. (LevelGenerator) Un kana fallado vuelve a salir como mucho 3 preguntas después.
// 5. Si confundes dos kana, el que elegiste sale como distractor la próxima vez que se pregunte el otro.
public static class KanaStats
{
    public const int MinWeight = 1;
    public const int MaxWeight = 5;
    public const int FailIncrease = 2;
    public const int HitDecrease = 1;

    [System.Serializable]
    class Entry
    {
        public KanaScript script;
        public int kana;          // índice del XML, 0 a 70
        public int weight = MinWeight;
        public int timesSeen;
        public int timesFailed;
        public int confusedWith = -1; // kana que elegiste la última vez que lo fallaste (-1: ninguno pendiente)
    }

    [System.Serializable]
    class SaveData
    {
        public List<Entry> entries = new List<Entry>();
    }

    static SaveData data;
    static Dictionary<(KanaScript, int), Entry> byKana;

    static string FilePath => Path.Combine(Application.persistentDataPath, "kana_stats.json");

    // Peso del kana: cuanto más alto, más probable que salga
    public static int Weight(KanaScript script, int kana)
    {
        Load();
        return byKana.TryGetValue((script, kana), out Entry e) ? e.weight : MinWeight;
    }

    // Los 'count' kana con más peso de 'candidates' (solo los que has fallado alguna vez: peso mayor que 1)
    public static List<int> TopWeighted(KanaScript script, IEnumerable<int> candidates, int count)
    {
        Load();
        var result = new List<int>();
        foreach (int k in candidates)
            if (Weight(script, k) > MinWeight) result.Add(k);
        result.Sort((a, b) => Weight(script, b).CompareTo(Weight(script, a)));
        if (result.Count > count) result.RemoveRange(count, result.Count - count);
        return result;
    }

    // Los 'count' kana con más peso de las dos escrituras, de más a menos. Entre iguales, antes los más fallados.
    // Solo los que has fallado y aún no has recuperado (peso mayor que 1)
    public static List<(KanaScript script, int kana)> Heaviest(int count)
    {
        Load();
        return data.entries.Where(e => e.weight > MinWeight)
            .OrderByDescending(e => e.weight).ThenByDescending(e => e.timesFailed).Take(count)
            .Select(e => (e.script, e.kana)).ToList();
    }

    // Acierto: el peso baja 1 punto, sin bajar de 1
    public static void RegisterHit(KanaScript script, int kana)
    {
        Entry e = Get(script, kana);
        e.timesSeen++;
        e.weight = Mathf.Max(MinWeight, e.weight - HitDecrease);
        Save();
    }

    // Fallo: el peso sube 2 puntos, hasta 5. 'chosen' es el kana que eligió el jugador (-1 si se acabó el tiempo)
    public static void RegisterFail(KanaScript script, int kana, int chosen)
    {
        Entry e = Get(script, kana);
        e.timesSeen++;
        e.timesFailed++;
        e.weight = Mathf.Min(MaxWeight, e.weight + FailIncrease);
        if (chosen >= 0 && chosen != kana)
            e.confusedWith = chosen;
        Save();
    }

    // Sube el peso sin contar como fallo (Goma de borrar)
    public static void AddWeight(KanaScript script, int kana, int amount)
    {
        Entry e = Get(script, kana);
        e.weight = Mathf.Clamp(e.weight + amount, MinWeight, MaxWeight);
        Save();
    }

    // Kana con el que se confundió 'kana' la última vez (-1 si no hay)
    public static int Confusion(KanaScript script, int kana)
    {
        Load();
        return byKana.TryGetValue((script, kana), out Entry e) ? e.confusedWith : -1;
    }

    // La confusión ya salió como distractor: se olvida
    public static void ClearConfusion(KanaScript script, int kana)
    {
        Load();
        if (byKana.TryGetValue((script, kana), out Entry e) && e.confusedWith >= 0)
        {
            e.confusedWith = -1;
            Save();
        }
    }

    // Borra toda la memoria de fallos (por ejemplo, para un botón de "reiniciar progreso")
    public static void ResetAll()
    {
        data = new SaveData();
        byKana = new Dictionary<(KanaScript, int), Entry>();
        Save();
    }

    static Entry Get(KanaScript script, int kana)
    {
        Load();
        if (!byKana.TryGetValue((script, kana), out Entry e))
        {
            e = new Entry { script = script, kana = kana };
            data.entries.Add(e);
            byKana[(script, kana)] = e;
        }
        return e;
    }

    static void Load()
    {
        if (data != null) return;

        data = new SaveData();
        try
        {
            if (File.Exists(FilePath))
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) ?? new SaveData();
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("KanaStats: no se pudo leer " + FilePath + ", se empieza de cero. " + ex.Message);
            data = new SaveData();
        }

        byKana = new Dictionary<(KanaScript, int), Entry>();
        foreach (Entry e in data.entries)
        {
            e.weight = Mathf.Clamp(e.weight, MinWeight, MaxWeight);
            byKana[(e.script, e.kana)] = e;
        }
    }

    static void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("KanaStats: no se pudo guardar " + FilePath + ". " + ex.Message);
        }
    }
}
