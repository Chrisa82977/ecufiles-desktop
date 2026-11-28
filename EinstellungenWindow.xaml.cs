using System.Windows;
using Forms = System.Windows.Forms;

namespace EcufilesDesktop;

public partial class EinstellungenWindow : Window
{
    public EinstellungenWindow()
    {
        InitializeComponent();
        var e = App.E;
        Ordner.Text = e.Ausgangsordner;
        Auto.IsChecked = e.AutoDownload;
        Oeffnen.IsChecked = e.OrdnerNachDownloadOeffnen;
        Tray.IsChecked = e.InsTrayMinimieren;
        Sekunden.Text = e.AbfrageSekunden.ToString();
        Skala.Value = Math.Round(e.Skalierung * 100);
    }

    void Waehlen_Click(object sender, RoutedEventArgs e)
    {
        using var d = new Forms.FolderBrowserDialog { SelectedPath = Ordner.Text };
        if (d.ShowDialog() == Forms.DialogResult.OK) Ordner.Text = d.SelectedPath;
    }

    void Speichern_Click(object sender, RoutedEventArgs ev)
    {
        var e = App.E;
        e.Ausgangsordner = Ordner.Text.Trim();
        e.AutoDownload = Auto.IsChecked == true;
        e.OrdnerNachDownloadOeffnen = Oeffnen.IsChecked == true;
        e.InsTrayMinimieren = Tray.IsChecked == true;
        if (int.TryParse(Sekunden.Text, out var s)) e.AbfrageSekunden = Math.Clamp(s, 5, 600);
        e.Speichern();
        // Skalierung über das Hauptfenster setzen (damit Menü/Anzeige mitziehen)
        if (Owner is MainWindow m) m.SkalierungSetzen(Skala.Value / 100.0);
        DialogResult = true;
    }
}
