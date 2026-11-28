using System.Diagnostics;
using System.Windows;
using System.Windows.Input;

namespace EcufilesDesktop;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        Email.Text = App.E.Email ?? "";
        Loaded += (_, _) => { if (Email.Text == "") Email.Focus(); else Passwort.Focus(); };
    }

    void Passwort_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) Anmelden_Click(sender, e); }

    async void Anmelden_Click(object sender, RoutedEventArgs e)
    {
        Fehler.Visibility = Visibility.Collapsed;
        if (Email.Text.Trim() == "" || Passwort.Password == "") { Zeige("Bitte E-Mail und Passwort eingeben."); return; }
        Anmelden.IsEnabled = false; Cursor = Cursors.Wait;
        try
        {
            await App.Api.LoginAsync(Email.Text.Trim(), Passwort.Password);
            App.E.Email = Email.Text.Trim();
            App.E.Token = Merken.IsChecked == true ? App.Api.Token : null;
            App.E.Speichern();
            DialogResult = true;
        }
        catch (ApiFehler f) { Zeige(f.Message); }
        catch (Exception f) { Zeige("Keine Verbindung zu ecufiles.io: " + f.Message); }
        finally { Anmelden.IsEnabled = true; Cursor = null; }
    }

    void Zeige(string t) { Fehler.Text = t; Fehler.Visibility = Visibility.Visible; }

    static void Oeffnen(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }
    void Registrieren_Click(object sender, RoutedEventArgs e) => Oeffnen(Api.Basis + "/register");
    void Vergessen_Click(object sender, RoutedEventArgs e) => Oeffnen(Api.Basis + "/forgot-password");
}
