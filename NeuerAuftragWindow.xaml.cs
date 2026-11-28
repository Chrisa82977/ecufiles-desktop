using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace EcufilesDesktop;

public partial class NeuerAuftragWindow : Window
{
    readonly Stammdaten _s;
    readonly Konto _k;
    string? _datei;
    public Auftrag? Ergebnis { get; private set; }

    public NeuerAuftragWindow(Stammdaten s, Konto k, string? datei = null)
    {
        InitializeComponent();
        _s = s; _k = k;
        Wurzel.LayoutTransform = new ScaleTransform(App.E.Skalierung, App.E.Skalierung);
        Kategorie.ItemsSource = s.Kategorien; Kategorie.SelectedIndex = 0;
        Flashtool.ItemsSource = s.Flashtools;
        foreach (var o in s.Optionen)
        {
            var c = new CheckBox { Content = o, Margin = new Thickness(0, 3, 16, 3), MinWidth = 120 };
            c.Checked += Neu_Berechnen; c.Unchecked += Neu_Berechnen;
            Optionen.Children.Add(c);
        }
        Neu_Berechnen(null, null);
        if (datei != null) Loaded += async (_, _) => await DateiSetzen(datei);
    }

    IEnumerable<string> GewaehlteOptionen => Optionen.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (string)c.Content);

    void Neu_Berechnen(object? sender, RoutedEventArgs? e)
    {
        if (Kategorie?.SelectedItem is not string kat || Preis == null) return;
        int k = Api.Kosten(kat, GewaehlteOptionen.ToList(), _s.Heavy);
        Preis.Text = $"Preis: {k} Credits   (Guthaben {_k.Credits})";
        Preis.Foreground = k > _k.Credits ? (Brush)FindResource("Rot") : (Brush)FindResource("Text");
    }

    void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    async void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length > 0) await DateiSetzen(f[0]);
    }

    async void Waehlen_Click(object sender, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "Original-File wählen", Filter = "ECU-Files|*.bin;*.ori;*.mod;*.hex;*.frf;*.sgo;*.fpf;*.tfp;*.slave;*.kess;*.ktag|Alle Dateien|*.*" };
        if (d.ShowDialog(this) == true) await DateiSetzen(d.FileName);
    }

    async Task DateiSetzen(string pfad)
    {
        var fi = new FileInfo(pfad);
        if (!fi.Exists) return;
        if (fi.Length > 20 * 1024 * 1024) { Zeige("File ist größer als 20 MB."); return; }
        _datei = pfad;
        DateiName.Text = $"{fi.Name}   ({fi.Length / 1024.0:0.#} KB)";
        Erkannt.Text = "Erkenne Fahrzeug …";
        try
        {
            var r = await App.Api.ErkennenAsync(pfad);
            string? S(string k) => r.TryGetValue(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : (r.TryGetValue(k, out v) && v.ValueKind == JsonValueKind.Number ? v.ToString() : null);
            var sicher = S("sicherheit");
            if (sicher == null || sicher == "keine") { Erkannt.Text = "Fahrzeug nicht automatisch erkannt – bitte ausfüllen."; return; }
            void Setzen(TextBox t, string? w) { if (!string.IsNullOrWhiteSpace(w) && string.IsNullOrWhiteSpace(t.Text)) t.Text = w; }
            Setzen(Marke, S("marke")); Setzen(Modell, S("modell")); Setzen(Baujahr, S("baujahr")); Setzen(Motor, S("motor")); Setzen(Ecu, S("ecu"));
            var kat = S("kategorie");
            if (kat != null && _s.Kategorien.Contains(kat)) Kategorie.SelectedItem = kat;
            Erkannt.Text = $"Erkannt ({sicher}): {string.Join(" ", new[] { S("marke"), S("modell"), S("motor"), S("ecu") }.Where(x => !string.IsNullOrWhiteSpace(x)))}";
        }
        catch (Exception f) { Erkannt.Text = "Erkennung nicht möglich: " + f.Message; }
    }

    async void Senden_Click(object sender, RoutedEventArgs e)
    {
        Fehler.Visibility = Visibility.Collapsed;
        if (_datei == null) { Zeige("Bitte zuerst das Original-File wählen."); return; }
        if (!GewaehlteOptionen.Any()) { Zeige("Bitte mindestens eine Leistung wählen."); return; }
        if (Baujahr.Text != "" && !int.TryParse(Baujahr.Text, out _)) { Zeige("Baujahr bitte als Zahl (z. B. 2018)."); return; }
        Senden.IsEnabled = false; Cursor = Cursors.Wait;
        try
        {
            Ergebnis = await App.Api.AnlegenAsync(_datei, new()
            {
                ["kategorie"] = Kategorie.SelectedItem as string, ["marke"] = Marke.Text.Trim(), ["modell"] = Modell.Text.Trim(),
                ["baujahr"] = Baujahr.Text.Trim(), ["motor"] = Motor.Text.Trim(), ["ecu"] = Ecu.Text.Trim(),
                ["flashtool"] = Flashtool.SelectedItem as string, ["anmerkung"] = Anmerkung.Text.Trim(),
            }, GewaehlteOptionen);
            DialogResult = true;
        }
        catch (Exception f) { Zeige(f.Message); }
        finally { Senden.IsEnabled = true; Cursor = null; }
    }

    void Zeige(string t) { Fehler.Text = t; Fehler.Visibility = Visibility.Visible; }
}
