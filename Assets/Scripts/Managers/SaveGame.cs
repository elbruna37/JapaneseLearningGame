using System.IO;
using UnityEngine;

// La partida guardada (partida.json en Application.persistentDataPath). Solo hay una.
// Se guarda siempre desde el selector de nivel, nunca a mitad de un nivel: al cargar se vuelve al selector.
// Se borra al acabar la partida. Los pesos de los kana (KanaStats) y lo desbloqueado (PlayerProgress) van aparte.
public static class SaveGame
{
    // Se sube cuando una partida guardada antes ya no se pueda leer
    const int Version = 1;

    [System.Serializable]
    class Data
    {
        public int version;
        public int life;
        public RunState run;
    }

    static string FilePath => Path.Combine(Application.persistentDataPath, "partida.json");

    public static bool Exists => TryLoad(out _, out _);

    public static void Save(RunState run, int life)
    {
        try
        {
            // Primero en otro archivo: si se corta a medias, la partida anterior sigue entera
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(new Data { version = Version, life = life, run = run }, true));
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
            else File.Move(temp, FilePath);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("SaveGame: no se pudo guardar " + FilePath + ". " + ex.Message);
        }
    }

    // false si no hay partida guardada o no se puede leer
    public static bool TryLoad(out RunState run, out int life)
    {
        run = null;
        life = 0;
        try
        {
            if (!File.Exists(FilePath)) return false;
            Data data = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath));
            if (data == null || data.version != Version || data.run == null || data.life <= 0) return false;
            run = data.run;
            life = data.life;
            return true;
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("SaveGame: no se pudo leer " + FilePath + ". " + ex.Message);
            return false;
        }
    }

    public static void Delete()
    {
        try
        {
            File.Delete(FilePath);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("SaveGame: no se pudo borrar " + FilePath + ". " + ex.Message);
        }
    }
}
