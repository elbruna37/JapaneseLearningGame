// Trucos para recordar cada kana, para los apuntes. Las mayúsculas marcan la sílaba que suena como el kana.
// Los que llevan tenten o maru no tienen truco propio: se explican a partir de su letra base.
public static class KanaHints
{
    // Mismo orden que KanaDatabase: 0-34 básicos, y después (60-70 en la base de datos) wa/wo/n/ya/yo/yu y las vocales
    static readonly string[] Hiragana =
    {
        "un KArateka dando una patada", "un KEbab junto a su palo", "una llave: en inglés, «key»", "dos COdos, uno sobre otro", "el pico de un CUco",
        "como き, con un palo menos", "un SEñor sentado en su silla", "un anzuelo: «¡SHIII!», que pican", "una SOga en zigzag", "un lazo que SUbe por la cuerda",
        "una t y una a: «ta»", "una T con la pata doblada", "un 5: «CHInco»", "un TOro con un solo cuerno", "una ola: un TSUnami",
        "una H con un lazo: «HA»", "un montículo de HEno", "una sonrisa: «¡HI, HI!»", "como は, con un palo más", "el monte FUji",
        "como た, pero acaba en un lazo", "un gato (NEko) con la cola enroscada", "un palo y dos rayas: 2 es «NI»", "la señal de prohibido: «NO»", "como め, con un NUdo al final",
        "un MÁstil con dos velas y un lazo", "un ojo: en japonés, «ME»", "un 21: «MI número»", "un anzuelo con dos gusanos: pesca MOgollón", "una vaca: «¡MUuu!»",
        "un 5 RAro, con el palo suelto", "como ね, con la cola hacia fuera", "dos juncos junto al RÍo", "como る, sin el lazo del final", "un 3 que acaba en una RUeda",
        "como ね, sin el lazo del final", "alguien que mete el pie en el agua: «¡oh!»", "una n escrita a mano", "un YAk con sus cuernos", "un YOyó colgando de su cuerda", "un pez que salta: «¡YUju!»",
        "una cruz y un lazo", "un Explorador que corre", "dos palitos, como «ii»", "como あ, con una gota a la derecha", "una oreja con un pelo"
    };

    static readonly string[] Katakana =
    {
        "como か, sin la gota", "una K torcida", "como き, sin la curva de abajo", "una esquina con dos COdos", "la cola de un CUervo",
        "una valla para SAltar", "como せ, con un palo menos", "rayitas tumbadas; en ツ van de pie", "la rayita va de pie; en ン, tumbada", "una percha para el SUéter",
        "como ク, con una raya dentro", "un poste de TEléfono", "como テ, pero el palo la cruza", "un TÓtem con una rama", "rayitas de pie; en シ van tumbadas",
        "dos palos que se separan: «¡HA!»", "igual que en hiragana", "un talón: en inglés, «heel»", "alguien que dice HOla con los brazos abiertos", "un 7 que sopla: «¡FUuu!»",
        "una NAvaja", "un árbol NEvado con una rama caída", "dos rayas: 2 es «NI»", "una sola raya: NO hay más", "como ス, con la pata cruzada",
        "como ア, con la raya corta", "una X: ahí está la MEta", "tres MIsiles que caen", "como も, sin asomar por arriba", "el hocico de una vaca: «¡MUuu!»",
        "como フ, con un tejado encima", "una raya que REbota", "como り, más recta", "la cabeza cuadrada de un RObot", "dos RUtas que se separan",
        "como ウ, sin el palito de arriba", "como フ, con una raya dentro", "la rayita va tumbada; en ソ, de pie", "como や, sin la gota", "una E al revés: «¡YO al revés!»", "como コ, con la base más larga",
        "un hAcha vista de lado", "las puertas de un Elevador", "una I con un brazo", "un cantante de Ópera con los brazos abiertos", "como う, pero con esquinas"
    };

    const int FirstVoiced = 35, FirstMaru = 55, FirstRest = 60;

    public static string Get(KanaScript script, int kana)
    {
        if (kana >= FirstVoiced && kana < FirstRest)
        {
            KanaFace face = script == KanaScript.Hiragana ? KanaFace.Hiragana : KanaFace.Katakana;
            string sign = kana < FirstMaru ? "dos rayitas" : "un circulito";
            return KanaDatabase.Get(KanaSimilarity.BaseIndex(kana), face) + " con " + sign + ": suena «" + KanaDatabase.GetRomaji(kana) + "»";
        }

        string[] hints = script == KanaScript.Hiragana ? Hiragana : Katakana;
        return hints[kana < FirstVoiced ? kana : kana - FirstRest + FirstVoiced];
    }
}
