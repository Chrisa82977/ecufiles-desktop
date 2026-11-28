using System.Windows;

namespace EcufilesDesktop.Module;

/// <summary>
/// Ein Baustein im Programm (links in der Leiste). Neue Funktion = neue Klasse, die IModul umsetzt,
/// und eine Zeile in MainWindow (Module.Add). Später z. B. CKDecode-Teil, Kennfeld-Werkzeuge …
/// </summary>
public interface IModul
{
    string Name { get; }
    string Symbol { get; }           // Zeichen in der Leiste
    FrameworkElement Ansicht { get; } // einmal erzeugt, bleibt bestehen
    Task AktualisierenAsync() => Task.CompletedTask;
}

/// <summary>Was ein Baustein vom Hauptfenster nutzen darf.</summary>
public interface IHost
{
    void Log(string text, LogArt art = LogArt.Info);
    void Melden(string titel, string text);
    void KontoNeuLaden();
    Stammdaten Stammdaten { get; }
}

public enum LogArt { Info, Ok, Warnung, Fehler }
