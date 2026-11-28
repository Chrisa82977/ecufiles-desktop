using System.Windows;

namespace EcufilesDesktop;

public partial class App : Application
{
    // Nur eine Instanz
    private static Mutex? _mutex;
    public static Einstellungen E { get; private set; } = new();
    public static Api Api { get; private set; } = null!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(true, "ecufiles-desktop-einzeln", out bool neu);
        if (!neu) { Shutdown(); return; }
        base.OnStartup(e);
        E = Einstellungen.Laden();
        Api = new Api(E.Token);

        // gespeicherte Anmeldung prüfen, sonst Login-Fenster
        Konto? k = null; Stammdaten? s = null;
        if (Api.Token != null)
        {
            try { (k, s) = await Api.MeAsync(); }
            catch (ApiFehler f) when (f.Code == System.Net.HttpStatusCode.Unauthorized) { E.Token = null; E.Speichern(); }
            catch { /* offline – Login-Fenster zeigt den Fehler */ }
        }
        if (k == null)
        {
            var login = new LoginWindow();
            if (login.ShowDialog() != true) { Shutdown(); return; }
            (k, s) = await Api.MeAsync();
        }
        var w = new MainWindow(k, s!);
        MainWindow = w;
        w.Show();
    }
}
