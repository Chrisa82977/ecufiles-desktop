using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EcufilesDesktop;

/// <summary>Einstellungen pro Benutzer in %APPDATA%\ecufiles\einstellungen.json</summary>
public class Einstellungen
{
    public string Ausgangsordner { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ecufiles", "Fertige Files");
    public bool AutoDownload { get; set; } = true;
    public bool OrdnerNachDownloadOeffnen { get; set; } = false;
    public bool InsTrayMinimieren { get; set; } = true;
    public double Skalierung { get; set; } = 1.0;
    public bool ProtokollSichtbar { get; set; } = true;
    public int AbfrageSekunden { get; set; } = 15;
    public string? Email { get; set; }
    public string? TokenVerschluesselt { get; set; }
    public HashSet<int> Geladen { get; set; } = new();   // Aufträge, deren File schon gespeichert wurde
    public double FensterBreite { get; set; } = 1360;
    public double FensterHoehe { get; set; } = 860;

    public static string Ordner =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ecufiles");
    static string Datei => Path.Combine(Ordner, "einstellungen.json");

    // Token nur für diesen Windows-Benutzer lesbar (DPAPI)
    public string? Token
    {
        get
        {
            if (string.IsNullOrEmpty(TokenVerschluesselt)) return null;
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(TokenVerschluesselt), null, DataProtectionScope.CurrentUser)); }
            catch { return null; }
        }
        set => TokenVerschluesselt = value == null ? null :
            Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
    }

    public static Einstellungen Laden()
    {
        try { if (File.Exists(Datei)) return JsonSerializer.Deserialize<Einstellungen>(File.ReadAllText(Datei)) ?? new(); }
        catch { }
        return new();
    }

    public void Speichern()
    {
        try
        {
            Directory.CreateDirectory(Ordner);
            File.WriteAllText(Datei, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
