using System.Collections.Generic;

// Lo que un nivel tiene que saber hacer para que los marcapáginas funcionen en él.
// Lo implementan LevelGenerator (test de kana) y PairsLevel (parejas).
//
// "Pregunta": en el test, el kana dibujado; en parejas, la primera carta seleccionada.
// "Opciones": en el test, las respuestas; en parejas, las parejas o tríos completos que quedan en el tablero.
// "Ronda": en el test, una pregunta; en parejas, un intento (una pareja hecha o fallada).
public interface IBookmarkLevel
{
    // Hay una pregunta esperando respuesta (nada dibujándose ni girando)
    bool Ready { get; }
    // La pregunta no admite marcapáginas (la que aplazó Falsa Elección)
    bool QuestionBlocked { get; }
    // Deja lista la pregunta sobre la que actúa el marcapáginas. En parejas, si no hay carta seleccionada, elige una
    void PrepareQuestion();

    int Kana { get; }
    string QuestionText(int kana);   // cómo se ve la pregunta
    string AnswerText(int kana);     // su solución
    int OtherKana(int[] except);     // un kana cualquiera para rellenar, distinto de 'except'
    int WrongKana();                 // kana de una opción incorrecta de la pregunta (-1 si no quedan)

    int WrongCount { get; }          // opciones incorrectas que quedan
    int OptionCount { get; }         // opciones que quedan, con las correctas
    // En el test, para esta pregunta; en parejas, para todo el tablero y sin que haga falta pregunta.
    // Devuelve los kana a los que afecta: el de la pregunta en el test y los borrados en parejas
    List<int> RemoveWrong(int count);
    void AddWeight(int kana);        // el kana sale más a partir de ahora
    void Light(bool correct);        // ilumina una opción correcta o una incorrecta, con la misma luz

    void AllowTwoAnswers();
    void SkipQuestion();             // ni acierto ni fallo

    int AlternativeQuestion();       // otra pregunta posible (-1 si no se puede aplazar ninguna)
    void ChooseQuestion(int chosen, int postponed, bool blockBookmarks);
    void MakeEasier();

    bool CanRepeatFailed { get; }
    void RepeatFailed();             // vuelve la última pregunta fallada y devuelve la vida que costó

    void InvertWeights();            // los pesos se acaban de invertir (BookmarkState.invertWeights)
}
