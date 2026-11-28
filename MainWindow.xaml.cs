using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using EcufilesDesktop.Module;
using Forms = System.Windows.Forms;

namespace EcufilesDesktop;

public partial class MainWindow : Window, IHost
{
    static readonly double[] Stufen = { 0.75, 0.9, 1.0, 1.1, 1.25, 1.5, 1.75, 2.0 };

    Konto _konto;
    public Stammdaten Stammdaten { get; }
    readonly List<IModul> Module = new();
    readonly AuftraegeModul _auftraege;
    readonly Forms.NotifyIcon _tray;
    readonly DispatcherTimer _timer = new();
    readonly ScaleTransform _zoom = new(1, 1);
    bool _beenden, _laeuft;

    public MainWindow(Konto k, Stammdaten s)
    {
        InitializeComponent();
        _konto = k; Stammdaten = s;
        Width = App.E.FensterBreite; Height = App.E.FensterHoehe;
        VersionText.Text = typeof(MainWindow).Assembly.GetName().Version?.ToString(3);

        // Skalierung: ganzes Fenster (Menü, Tabellen, Schrift) gleichmäßig
        Wurzel.LayoutTransform = _zoom;
        foreach (var st in Stufen)
        {
            var mi = new MenuItem { Header = $"{st * 100:0} %", IsCheckable = true, Tag = st };
            mi.Click += (_, _) => Zoom((double)mi.Tag);
            SkalierungMenue.Items.Add(mi);
        }
        Zoom(App.E.Skalierung);
        ProtokollMenue.IsChecked = App.E.ProtokollSichtbar; ProtokollAnzeigen();

        _tray = new Forms.NotifyIcon
        {
            Text = "ecufiles Desktop",
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application,
            Visible = true, ContextMenuStrip = new Forms.ContextMenuStrip()
        };
        _tray.ContextMenuStrip.Items.Add("Öffnen", null, (_, _) => Zeigen());
        _tray.ContextMenuStrip.Items.Add("Neuer Auftrag …", null, (_, _) => { Zeigen(); NeuerAuftrag(); });
        _tray.ContextMenuStrip.Items.Add("Ausgangsordner", null, (_, _) => AuftraegeModul.OrdnerOeffnen());
        _tray.ContextMenuStrip.Items.Add("-");
        _tray.ContextMenuStrip.Items.Add("Beenden", null, (_, _) => Beenden());
        _tray.DoubleClick += (_, _) => Zeigen();

        // ---- Bausteine ----
        _auftraege = new AuftraegeModul(this);
        Module.Add(_auftraege);
        // Module.Add(new CkDecodeModul(this));   // sobald CKDecode Zugang/Erlaubnis gibt

        foreach (var m in Module)
        {
            var b = new RadioButton { GroupName = "m", Style = (Style)FindResource("ModulKnopf"), Tag = m,
                Content = new TextBlock { Text = $"{m.Symbol}   {m.Name}", FontSize = 13 } };
            b.Checked += (_, _) => Inhalt.Content = m.Ansicht;
            Leiste.Children.Add(b);
        }
        ((RadioButton)Leiste.Children[0]).IsChecked = true;

        KontoAnzeigen();
        Log($"Angemeldet als {k.Name} ({k.Email})", LogArt.Ok);
        _timer.Interval = TimeSpan.FromSeconds(Math.Max(5, App.E.AbfrageSekunden));
        _timer.Tick += async (_, _) => await AbfragenAsync();
        Loaded += async (_, _) => { await AbfragenAsync(); _timer.Start(); };
    }

    // ---------- Abfrage ----------
    async Task AbfragenAsync()
    {
        if (_laeuft) return; _laeuft = true;
        try
        {
            foreach (var m in Module) await m.AktualisierenAsync();
            Verbindung(true);
            StandText.Text = "Stand " + DateTime.Now.ToString("HH:mm:ss");
        }
        catch (ApiFehler f) when (f.Code == System.Net.HttpStatusCode.Unauthorized)
        {
            _timer.Stop(); Log("Anmeldung abgelaufen – bitte neu anmelden.", LogArt.Warnung); Abmelden_Click(this, new RoutedEventArgs());
        }
        catch (Exception f) { Verbindung(false); Log("Keine Verbindung: " + f.Message, LogArt.Fehler); }
        finally { _laeuft = false; }
    }

    void Verbindung(bool ok)
    {
        VerbPunkt.Foreground = new SolidColorBrush(ok ? Color.FromRgb(0x3F, 0xB9, 0x50) : Color.FromRgb(0xF8, 0x51, 0x49));
        VerbText.Text = ok ? " verbunden" : " offline";
    }

    public async void KontoNeuLaden()
    {
        try { (_konto, _) = await App.Api.MeAsync(); KontoAnzeigen(); } catch { }
    }

    void KontoAnzeigen()
    {
        KontoText.Text = _konto.Name;
        CreditsText.Text = $"Credits: {_konto.Credits}" + (_konto.Rabatt > 0 ? $"  (−{_konto.Rabatt} %)" : "");
    }

    // ---------- IHost ----------
    public void Log(string text, LogArt art = LogArt.Info)
    {
        var farbe = art switch { LogArt.Ok => "Gruen", LogArt.Warnung => "Gelb", LogArt.Fehler => "Rot", _ => "Text" };
        Protokoll.Items.Insert(0, new TextBlock { Text = $"{DateTime.Now:HH:mm:ss}  {text}", Foreground = (Brush)FindResource(farbe) });
        while (Protokoll.Items.Count > 500) Protokoll.Items.RemoveAt(Protokoll.Items.Count - 1);
    }

    public void Melden(string titel, string text) => _tray.ShowBalloonTip(6000, titel, text, Forms.ToolTipIcon.Info);

    // ---------- Skalierung ----------
    public void SkalierungSetzen(double f) => Zoom(f);
    void Zoom(double f)
    {
        f = Math.Clamp(Math.Round(f, 2), 0.75, 2.0);
        _zoom.ScaleX = _zoom.ScaleY = f;
        App.E.Skalierung = f; App.E.Speichern();
        ZoomText.Text = $"{f * 100:0} %";
        foreach (MenuItem mi in SkalierungMenue.Items) mi.IsChecked = Math.Abs((double)mi.Tag - f) < 0.001;
    }
    double Naechste(int richtung)
    {
        var a = App.E.Skalierung;
        return richtung > 0 ? Stufen.FirstOrDefault(s => s > a + 0.001, Stufen[^1]) : Stufen.LastOrDefault(s => s < a - 0.001, Stufen[0]);
    }
    void ZoomPlus(object s, ExecutedRoutedEventArgs e) => Zoom(Naechste(+1));
    void ZoomMinus(object s, ExecutedRoutedEventArgs e) => Zoom(Naechste(-1));
    void Zoom100(object s, ExecutedRoutedEventArgs e) => Zoom(1.0);
    void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        Zoom(Naechste(e.Delta > 0 ? +1 : -1)); e.Handled = true;
    }

    // ---------- Befehle ----------
    void Neu_Click(object s, ExecutedRoutedEventArgs e) => NeuerAuftrag();

    void NeuerAuftrag(string? datei = null)
    {
        var w = new NeuerAuftragWindow(Stammdaten, _konto, datei) { Owner = this };
        if (w.ShowDialog() == true && w.Ergebnis != null)
        {
            var a = w.Ergebnis;
            Log($"Auftrag #{a.Id} gesendet: {a.Fahrzeug} · {a.OptionenText} · {a.Credits} Credits" +
                (a.GenStatus == "laeuft" ? " · Automatik läuft" : a.GenStatus == "manuell" ? " · geht an den File-Service" : ""), LogArt.Ok);
            _ = AbfragenAsync();
        }
    }

    async void Aktualisieren_Click(object s, ExecutedRoutedEventArgs e) { Log("Aktualisiere …"); await AbfragenAsync(); KontoNeuLaden(); }

    async void Speichern_Click(object s, ExecutedRoutedEventArgs e)
    {
        var a = _auftraege.Gewaehlt;
        if (a == null || !a.Fertig) { Log("Kein fertiger Auftrag gewählt.", LogArt.Warnung); return; }
        await _auftraege.SpeichernAsync(a, oeffnen: true);
    }

    void Ordner_Click(object s, RoutedEventArgs e) => AuftraegeModul.OrdnerOeffnen();

    async Task WebAsync(string ziel)
    {
        try { Oeffnen(await App.Api.WeblinkAsync(ziel)); }
        catch (Exception f) { Log("Browser-Link nicht möglich: " + f.Message, LogArt.Fehler); }
    }
    async void Credits_Click(object s, RoutedEventArgs e)
    {
        try
        {
            var p = await App.Api.PaketeAsync();
            Log("Credit-Pakete: " + string.Join("  |  ", p.Select(x => $"{x.Credits} Cr = {x.PreisCent / 100.0:0.00} €" + (x.Rabatt > 0 ? $" (−{x.Rabatt} %)" : ""))));
        }
        catch { }
        await WebAsync("credits");
        Log("Kauf im Browser geöffnet – Guthaben wird danach automatisch aktualisiert.");
    }
    async void Winols_Click(object s, RoutedEventArgs e) => await WebAsync("winols");
    async void Profil_Click(object s, RoutedEventArgs e) => await WebAsync("profil");
    async void AuftraegeWeb_Click(object s, RoutedEventArgs e) => await WebAsync("auftraege");
    void Web_Click(object s, RoutedEventArgs e) => Oeffnen(Api.Basis);

    static void Oeffnen(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }

    async void Abmelden_Click(object s, RoutedEventArgs e)
    {
        _timer.Stop();
        await App.Api.LogoutAsync();
        App.E.Token = null; App.E.Speichern();
        Hide();
        var l = new LoginWindow();
        if (l.ShowDialog() == true)
        {
            var (k, _) = await App.Api.MeAsync();
            _konto = k; KontoAnzeigen(); Log($"Angemeldet als {k.Name}", LogArt.Ok);
            Show(); await AbfragenAsync(); _timer.Start();
        }
        else Beenden();
    }

    void Einstellungen_Click(object s, RoutedEventArgs e)
    {
        var w = new EinstellungenWindow { Owner = this };
        if (w.ShowDialog() == true)
        {
            _timer.Interval = TimeSpan.FromSeconds(Math.Max(5, App.E.AbfrageSekunden));
            Log("Einstellungen gespeichert.", LogArt.Ok);
        }
    }

    void Protokoll_Click(object s, RoutedEventArgs e) { App.E.ProtokollSichtbar = ProtokollMenue.IsChecked; App.E.Speichern(); ProtokollAnzeigen(); }
    void ProtokollAnzeigen()
    {
        var v = App.E.ProtokollSichtbar ? Visibility.Visible : Visibility.Collapsed;
        ProtokollBereich.Visibility = ProtokollTrenner.Visibility = v;
        ProtokollZeile.Height = App.E.ProtokollSichtbar ? new GridLength(140) : new GridLength(0);
    }
    void LogLeeren_Click(object s, RoutedEventArgs e) => Protokoll.Items.Clear();

    void Ueber_Click(object s, RoutedEventArgs e) =>
        MessageBox.Show(this, $"ecufiles Desktop {VersionText.Text}\n\nTuning-Files rund um die Uhr – ecufiles.io\n\nAusgangsordner:\n{App.E.Ausgangsordner}",
            "Über ecufiles Desktop", MessageBoxButton.OK, MessageBoxImage.Information);

    // ---------- Drag & Drop: File ins Fenster = neuer Auftrag ----------
    void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true;
    }
    void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length > 0) NeuerAuftrag(f[0]);
    }

    // ---------- Fenster / Tray ----------
    void Zeigen() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }
    void Beenden_Click(object s, RoutedEventArgs e) => Beenden();
    void Beenden() { _beenden = true; Close(); }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (WindowState == WindowState.Normal) { App.E.FensterBreite = Width; App.E.FensterHoehe = Height; App.E.Speichern(); }
        if (!_beenden && App.E.InsTrayMinimieren)
        {
            e.Cancel = true; Hide();
            Melden("ecufiles läuft weiter", "Fertige Files werden automatisch gespeichert. Beenden über das Symbol neben der Uhr.");
            return;
        }
        _timer.Stop(); _tray.Visible = false; _tray.Dispose();
        base.OnClosing(e);
        Application.Current.Shutdown();
    }
}
