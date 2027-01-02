using System.Collections.Generic;

// Los 80 kanji del N5 con una lectura on, una kun (la parte que cubre el kanji) y su significado.
// El orden es el del glosario: números, tiempo, personas, posiciones, naturaleza, estudios y acciones.
public class Kanji
{
    public readonly string letter, on, kun, meaning;   // on o kun vacías si no se usan en el N5

    public Kanji(string letter, string on, string kun, string meaning)
    {
        this.letter = letter;
        this.on = on;
        this.kun = kun;
        this.meaning = meaning;
    }
}

public static class KanjiDatabase
{
    public static readonly Kanji[] All =
    {
        new Kanji("一", "イチ", "ひと", "uno"),
        new Kanji("二", "ニ", "ふた", "dos"),
        new Kanji("三", "サン", "み", "tres"),
        new Kanji("四", "シ", "よん", "cuatro"),
        new Kanji("五", "ゴ", "いつ", "cinco"),
        new Kanji("六", "ロク", "む", "seis"),
        new Kanji("七", "シチ", "なな", "siete"),
        new Kanji("八", "ハチ", "や", "ocho"),
        new Kanji("九", "キュウ", "ここの", "nueve"),
        new Kanji("十", "ジュウ", "とお", "diez"),
        new Kanji("百", "ヒャク", "", "cien"),
        new Kanji("千", "セン", "ち", "mil"),
        new Kanji("万", "マン", "", "diez mil"),
        new Kanji("円", "エン", "まる", "yen, círculo"),
        new Kanji("日", "ニチ", "ひ", "día, sol"),
        new Kanji("月", "ゲツ", "つき", "mes, luna"),
        new Kanji("火", "カ", "ひ", "fuego"),
        new Kanji("水", "スイ", "みず", "agua"),
        new Kanji("木", "モク", "き", "árbol"),
        new Kanji("金", "キン", "かね", "oro, dinero"),
        new Kanji("土", "ド", "つち", "tierra"),
        new Kanji("年", "ネン", "とし", "año"),
        new Kanji("時", "ジ", "とき", "hora, tiempo"),
        new Kanji("分", "フン", "わ", "minuto, parte"),
        new Kanji("半", "ハン", "なか", "mitad"),
        new Kanji("今", "コン", "いま", "ahora"),
        new Kanji("午", "ゴ", "", "mediodía"),
        new Kanji("前", "ゼン", "まえ", "delante, antes"),
        new Kanji("後", "ゴ", "うし", "detrás, después"),
        new Kanji("間", "カン", "あいだ", "intervalo"),
        new Kanji("毎", "マイ", "", "cada"),
        new Kanji("人", "ジン", "ひと", "persona"),
        new Kanji("男", "ダン", "おとこ", "hombre"),
        new Kanji("女", "ジョ", "おんな", "mujer"),
        new Kanji("子", "シ", "こ", "niño"),
        new Kanji("父", "フ", "ちち", "padre"),
        new Kanji("母", "ボ", "はは", "madre"),
        new Kanji("友", "ユウ", "とも", "amigo"),
        new Kanji("名", "メイ", "な", "nombre"),
        new Kanji("上", "ジョウ", "うえ", "arriba"),
        new Kanji("下", "カ", "した", "abajo"),
        new Kanji("左", "サ", "ひだり", "izquierda"),
        new Kanji("右", "ウ", "みぎ", "derecha"),
        new Kanji("中", "チュウ", "なか", "dentro, medio"),
        new Kanji("外", "ガイ", "そと", "fuera"),
        new Kanji("東", "トウ", "ひがし", "este"),
        new Kanji("西", "セイ", "にし", "oeste"),
        new Kanji("南", "ナン", "みなみ", "sur"),
        new Kanji("北", "ホク", "きた", "norte"),
        new Kanji("山", "サン", "やま", "montaña"),
        new Kanji("川", "セン", "かわ", "río"),
        new Kanji("天", "テン", "あま", "cielo"),
        new Kanji("気", "キ", "", "espíritu, aire"),
        new Kanji("雨", "ウ", "あめ", "lluvia"),
        new Kanji("白", "ハク", "しろ", "blanco"),
        new Kanji("大", "ダイ", "おお", "grande"),
        new Kanji("小", "ショウ", "ちい", "pequeño"),
        new Kanji("高", "コウ", "たか", "alto, caro"),
        new Kanji("長", "チョウ", "なが", "largo"),
        new Kanji("本", "ホン", "もと", "libro, origen"),
        new Kanji("学", "ガク", "まな", "estudiar"),
        new Kanji("校", "コウ", "", "escuela"),
        new Kanji("先", "セン", "さき", "antes, punta"),
        new Kanji("生", "セイ", "い", "vida, nacer"),
        new Kanji("語", "ゴ", "かた", "idioma, hablar"),
        new Kanji("書", "ショ", "か", "escribir"),
        new Kanji("読", "ドク", "よ", "leer"),
        new Kanji("話", "ワ", "はな", "hablar"),
        new Kanji("聞", "ブン", "き", "oír, preguntar"),
        new Kanji("見", "ケン", "み", "ver"),
        new Kanji("行", "コウ", "い", "ir"),
        new Kanji("来", "ライ", "く", "venir"),
        new Kanji("出", "シュツ", "で", "salir"),
        new Kanji("入", "ニュウ", "はい", "entrar"),
        new Kanji("食", "ショク", "た", "comer"),
        new Kanji("休", "キュウ", "やす", "descansar"),
        new Kanji("国", "コク", "くに", "país"),
        new Kanji("電", "デン", "", "electricidad"),
        new Kanji("車", "シャ", "くるま", "coche"),
        new Kanji("何", "カ", "なに", "qué"),
    };

    static Dictionary<char, Kanji> byLetter;

    // null si no es uno de los 80
    public static Kanji Get(char letter)
    {
        if (byLetter == null)
        {
            byLetter = new Dictionary<char, Kanji>();
            foreach (Kanji kanji in All) byLetter[kanji.letter[0]] = kanji;
        }
        return byLetter.TryGetValue(letter, out Kanji found) ? found : null;
    }
}
