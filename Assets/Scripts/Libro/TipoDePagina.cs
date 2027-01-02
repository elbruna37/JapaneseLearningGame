// Lo que lleva impreso una página. El número es el hueco del material Hoja (Assets/Ukiyo/Materiales/Hoja.mat)
// con su textura y su tinte: "Pagina 0", "Pagina 1"...
// Para añadir un tipo: poner su textura en un hueco libre del material y darle nombre aquí.
public enum TipoDePagina
{
    Blanca = 0,       // provisional: menú, selector de nivel, tienda, repaso y Marubatsu
    Genkouyoshi = 1,  // cuadrícula: respuestas de los tests de kana, parejas y los kana de Bōkeshi
    Dibujo = 2,       // donde se dibuja el kana en los tests. Todavía sin textura: se ve igual que la blanca
    Lineas = 3,       // 10 renglones con margen: respuestas de los tests de palabras
}

public static class TiposDePagina
{
    // Página izquierda de cada tipo de nivel: las respuestas de los tests, o la mitad de las parejas
    public static TipoDePagina PaginaIzquierda(this LevelType nivel)
    {
        switch (nivel)
        {
            case LevelType.Test:   // las palabras no caben en las casillas: van en renglones
                return GameManager.Instance.run.level == CourseLevel.Tutorial ? TipoDePagina.Genkouyoshi : TipoDePagina.Lineas;
            case LevelType.Writing:
            case LevelType.Pairs:
                return TipoDePagina.Genkouyoshi;
            case LevelType.Boss:
                return GameManager.Instance.run.boss == BossType.Bokeshi ? TipoDePagina.Genkouyoshi : TipoDePagina.Blanca;
            default:
                return TipoDePagina.Blanca;
        }
    }

    // Página derecha de cada tipo de nivel. En los tests es donde se dibuja el kana
    public static TipoDePagina PaginaDerecha(this LevelType nivel)
    {
        switch (nivel)
        {
            case LevelType.Test:
            case LevelType.Writing:
                return TipoDePagina.Dibujo;
            case LevelType.Pairs:
                return TipoDePagina.Genkouyoshi;
            default:
                return TipoDePagina.Blanca;
        }
    }
}
