// Lo que lleva impreso una página. El número es el hueco del material Hoja (Assets/Ukiyo/Materiales/Hoja.mat)
// con su textura y su tinte: "Pagina 0", "Pagina 1"...
// Para añadir un tipo: poner su textura en un hueco libre del material y darle nombre aquí.
public enum TipoDePagina
{
    Blanca = 0,       // provisional: menú, selector de nivel, tienda, repaso y jefe
    Genkouyoshi = 1,  // cuadrícula: tests de kana y parejas
}

public static class TiposDePagina
{
    // Página con la que se juega cada tipo de nivel
    public static TipoDePagina Pagina(this LevelType nivel)
    {
        switch (nivel)
        {
            case LevelType.HiraganaTest:
            case LevelType.KatakanaTest:
            case LevelType.Writing:
            case LevelType.Pairs:
                return TipoDePagina.Genkouyoshi;
            default:
                return TipoDePagina.Blanca;
        }
    }
}
