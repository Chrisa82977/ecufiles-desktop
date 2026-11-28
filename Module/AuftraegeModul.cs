using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace EcufilesDesktop.Module;

/// <summary>Auftragsliste mit Details, automatischem Abholen fertiger Files und Fortschritt der Automatik.</summary>
public class AuftraegeModul : IModul
{
    public string Name => "Aufträge";
    public string Symbol => "▤";

    readonly IHost _h;
    readonly ObservableCollection<Auftrag> _liste = new();
    readonly Dictionary<int, string> _letzterStatus = new();
    bool _ersterLauf = true;
    Grid? _ansicht;
    DataGrid _grid = null!;
    TextBox _suche = null!;
    ComboBox _filter = null!;
    StackPanel _details = null!;
    ICollectionView _view = null!;

    public AuftraegeModul(IHost h) { _h = h; }

    public Auftrag? Gewaehlt => _grid?.SelectedItem as Auftrag;
    public FrameworkElement Ansicht => _ansicht ??= Bauen();

    Grid Bauen()
    {
        var g = new Grid { Background = (Brush)Application.Current.FindResource("Fenster") };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330), MinWidth = 240 });

        // ---- links: Filter + Tabelle ----
        var links = new DockPanel { Margin = new Thickness(8, 8, 0, 8) };
        var filterLeiste = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        filterLeiste.Children.Add(new TextBlock { Text = "Suche:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        _filter = new ComboBox { Width = 150, Margin = new Thickness(8, 0, 0, 0), ItemsSource = new[] { "Alle Status", "Offen / läuft", "In Bearbeitung", "Fertig", "Abgelehnt" }, SelectedIndex = 0 };
        DockPanel.SetDock(_filter, Dock.Right);
        filterLeiste.Children.Add(_filter);
        _suche = new TextBox { ToolTip = "Fahrzeug, ECU, Motor, Auftragsnummer …" };
        filterLeiste.Children.Add(_suche);
        DockPanel.SetDock(filterLeiste, Dock.Top);
        links.Children.Add(filterLeiste);

        _grid = new DataGrid { ItemsSource = _liste };
        Spalte("Nr.", nameof(Auftrag.Nr), 60, mono: true);
        Spalte("Eingang", nameof(Auftrag.ErstelltText), 120, mono: true);
        Spalte("Kat.", nameof(Auftrag.Kategorie), 70);
        Spalte("Fahrzeug", nameof(Auftrag.Fahrzeug), 190);
        Spalte("Motor", nameof(Auftrag.Motor), 150);
        Spalte("ECU", nameof(Auftrag.Ecu), 110, mono: true);
        Spalte("Tool", nameof(Auftrag.Flashtool), 90);
        Spalte("Optionen", nameof(Auftrag.OptionenText), 0);
        Spalte("Cr.", nameof(Auftrag.Credits), 40, mono: true);
        var st = new DataGridTemplateColumn { Header = "Status", Width = 120, SortMemberPath = nameof(Auftrag.StatusAnzeige) };
        var f = new FrameworkElementFactory(typeof(TextBlock));
        f.SetBinding(TextBlock.TextProperty, new Binding(nameof(Auftrag.StatusAnzeige)));
        f.SetBinding(TextBlock.ForegroundProperty, new Binding(nameof(Auftrag.Status)) { Converter = new StatusFarbe() });
        f.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        st.CellTemplate = new DataTemplate { VisualTree = f };
        _grid.Columns.Add(st);
        _grid.SelectionChanged += (_, _) => DetailsZeigen();
        _grid.MouseDoubleClick += async (_, _) => { if (Gewaehlt?.Fertig == true) await SpeichernAsync(Gewaehlt, oeffnen: true); };
        links.Children.Add(_grid);
        g.Children.Add(links);

        var split = new GridSplitter { Width = 5, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent };
        Grid.SetColumn(split, 1); g.Children.Add(split);

        // ---- rechts: Details ----
        _details = new StackPanel();
        var rechts = new ScrollViewer { Content = _details, Margin = new Thickness(0, 8, 8, 8), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetColumn(rechts, 2); g.Children.Add(rechts);

        _view = CollectionViewSource.GetDefaultView(_liste);
        _view.Filter = o => Passt((Auftrag)o);
        _suche.TextChanged += (_, _) => _view.Refresh();
        _filter.SelectionChanged += (_, _) => _view.Refresh();
        DetailsZeigen();
        return g;
    }

    void Spalte(string kopf, string feld, double breite, bool mono = false)
    {
        var c = new DataGridTextColumn { Header = kopf, Binding = new Binding(feld),
            Width = breite > 0 ? new DataGridLength(breite) : new DataGridLength(1, DataGridLengthUnitType.Star) };
        if (mono) c.FontFamily = (FontFamily)Application.Current.FindResource("Mono");
        _grid.Columns.Add(c);
    }

    bool Passt(Auftrag a)
    {
        var s = _suche.Text.Trim();
        if (s != "" && !$"#{a.Id} {a.Fahrzeug} {a.Motor} {a.Ecu} {a.Flashtool} {a.OptionenText} {a.Original}".Contains(s, StringComparison.OrdinalIgnoreCase)) return false;
        return _filter.SelectedIndex switch
        {
            1 => a.Status == "offen",
            2 => a.Status == "in_bearbeitung",
            3 => a.Status == "fertig",
            4 => a.Status == "abgelehnt",
            _ => true
        };
    }

    void DetailsZeigen()
    {
        _details.Children.Clear();
        var a = Gewaehlt;
        if (a == null)
        {
            _details.Children.Add(new TextBlock { Text = "Auftrag in der Liste wählen.\n\nNeuer Auftrag: Strg+N oder File einfach ins Fenster ziehen.", Foreground = (Brush)Application.Current.FindResource("Leise"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) });
            return;
        }
        var kopf = new GroupBox { Header = $"Auftrag #{a.Id}" };
        var tab = new Grid();
        tab.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        tab.ColumnDefinitions.Add(new ColumnDefinition());
        void Zeile(string n, string? w, bool mono = false)
        {
            if (string.IsNullOrWhiteSpace(w)) return;
            int r = tab.RowDefinitions.Count; tab.RowDefinitions.Add(new RowDefinition());
            var l = new TextBlock { Text = n, Style = (Style)Application.Current.FindResource("Feldname") };
            var v = new TextBox { Text = w, IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(0), Margin = new Thickness(0, 3, 0, 3) };
            if (mono) v.FontFamily = (FontFamily)Application.Current.FindResource("Mono");
            Grid.SetRow(l, r); Grid.SetRow(v, r); Grid.SetColumn(v, 1);
            tab.Children.Add(l); tab.Children.Add(v);
        }
        Zeile("Status", a.StatusAnzeige);
        Zeile("Eingang", a.Erstellt?.LocalDateTime.ToString("dd.MM.yyyy HH:mm:ss"), true);
        Zeile("Kategorie", a.Kategorie);
        Zeile("Fahrzeug", a.Fahrzeug);
        Zeile("Motor", a.Motor);
        Zeile("ECU", a.Ecu, true);
        Zeile("Flash-Tool", a.Flashtool);
        Zeile("Optionen", a.OptionenText);
        Zeile("Credits", a.Credits.ToString(), true);
        Zeile("Original", a.Original, true);
        Zeile("Tuning-File", a.Tuning, true);
        Zeile("Abgeholt", a.Heruntergeladen?.LocalDateTime.ToString("dd.MM.yyyy HH:mm"), true);
        Zeile("Anmerkung", a.Anmerkung);
        kopf.Content = tab;
        _details.Children.Add(kopf);

        if (a.Status == "offen" && a.GenStatus == "laeuft")
        {
            var gb = new GroupBox { Header = "Automatik" };
            var sp = new StackPanel();
            sp.Children.Add(new ProgressBar { Height = 14, Value = a.Fortschritt ?? 0, Maximum = 100, IsIndeterminate = a.Fortschritt == null });
            sp.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(a.Schritt) ? "Generator arbeitet …" : a.Schritt, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
            gb.Content = sp; _details.Children.Add(gb);
        }
        else if (a.Status == "offen" && a.GenStatus == "manuell")
        {
            _details.Children.Add(new GroupBox { Header = "Bearbeitung", Content = new TextBlock { Text = "Wird vom File-Service bearbeitet (Mo–Fr 08–20, Sa 10–16).", TextWrapping = TextWrapping.Wrap } });
        }

        var knoepfe = new WrapPanel();
        var dl = new Button { Content = "Tuning-File speichern", Style = (Style)Application.Current.FindResource("Haupt"), IsEnabled = a.Fertig, Margin = new Thickness(0, 0, 6, 6) };
        dl.Click += async (_, _) => await SpeichernAsync(a, oeffnen: true);
        knoepfe.Children.Add(dl);
        var ord = new Button { Content = "Ordner öffnen", Style = (Style)Application.Current.FindResource("WerkzeugKnopf"), Margin = new Thickness(0, 0, 6, 6) };
        ord.Click += (_, _) => OrdnerOeffnen();
        knoepfe.Children.Add(ord);
        _details.Children.Add(knoepfe);
    }

    public async Task AktualisierenAsync()
    {
        _ = Ansicht;
        var neu = await App.Api.AuftraegeAsync();
        int? gew = Gewaehlt?.Id;

        // laufende Automatik: Fortschritt nachladen
        foreach (var a in neu.Where(x => x.Status == "offen" && x.GenStatus == "laeuft").Take(5))
        {
            try { var d = await App.Api.AuftragAsync(a.Id); a.Status = d.Status; a.GenStatus = d.GenStatus; a.Fortschritt = d.Fortschritt; a.Schritt = d.Schritt; a.Tuning = d.Tuning; }
            catch { }
        }

        foreach (var a in neu)
        {
            if (_letzterStatus.TryGetValue(a.Id, out var alt) && alt != a.Status)
            {
                if (a.Status == "fertig") { _h.Log($"Auftrag #{a.Id} fertig: {a.Fahrzeug}", LogArt.Ok); _h.KontoNeuLaden(); }
                else if (a.Status == "abgelehnt") { _h.Log($"Auftrag #{a.Id} abgelehnt", LogArt.Warnung); _h.Melden("Auftrag abgelehnt", $"#{a.Id} {a.Fahrzeug}"); }
                else _h.Log($"Auftrag #{a.Id}: {a.StatusAnzeige}");
            }
            _letzterStatus[a.Id] = a.Status;
        }

        _liste.Clear();
        foreach (var a in neu) _liste.Add(a);
        if (gew != null) _grid.SelectedItem = _liste.FirstOrDefault(x => x.Id == gew);
        DetailsZeigen();

        // fertige Files automatisch abholen (beim ersten Start nur neue, alte nicht nachladen)
        if (_ersterLauf)
        {
            foreach (var a in neu.Where(x => x.Fertig && x.Heruntergeladen != null)) App.E.Geladen.Add(a.Id);
            App.E.Speichern(); _ersterLauf = false;
        }
        if (App.E.AutoDownload)
            foreach (var a in neu.Where(x => x.Fertig && !App.E.Geladen.Contains(x.Id)))
                await SpeichernAsync(a, oeffnen: false);
    }

    public async Task SpeichernAsync(Auftrag a, bool oeffnen)
    {
        try
        {
            var pfad = await App.Api.DownloadAsync(a, App.E.Ausgangsordner);
            App.E.Geladen.Add(a.Id); App.E.Speichern();
            _h.Log($"Gespeichert: {pfad}", LogArt.Ok);
            _h.Melden($"File fertig – #{a.Id}", $"{a.Fahrzeug}\n{Path.GetFileName(pfad)}");
            if (oeffnen || App.E.OrdnerNachDownloadOeffnen) Process.Start("explorer.exe", $"/select,\"{pfad}\"");
        }
        catch (Exception f) { _h.Log($"Download #{a.Id} fehlgeschlagen: {f.Message}", LogArt.Fehler); }
    }

    public static void OrdnerOeffnen()
    {
        Directory.CreateDirectory(App.E.Ausgangsordner);
        Process.Start("explorer.exe", $"\"{App.E.Ausgangsordner}\"");
    }

    class StatusFarbe : IValueConverter
    {
        public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c) => (string)v switch
        {
            "fertig" => Application.Current.FindResource("Gruen"),
            "abgelehnt" => Application.Current.FindResource("Rot"),
            "in_bearbeitung" => Application.Current.FindResource("Gelb"),
            _ => Application.Current.FindResource("Leise")
        };
        public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
    }
}
