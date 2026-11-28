using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EcufilesDesktop;

// ---------- Daten von ecufiles.io (/api/app/...) ----------
public class Konto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public int Credits { get; set; }
    public int Rabatt { get; set; }
    public string Rolle { get; set; } = "";
}

public class Stammdaten
{
    public List<string> Kategorien { get; set; } = new();
    public List<string> Flashtools { get; set; } = new();
    public List<string> Optionen { get; set; } = new();
    public List<string> Heavy { get; set; } = new();
}

public class Auftrag
{
    public int Id { get; set; }
    public string Status { get; set; } = "";
    [JsonPropertyName("status_text")] public string StatusText { get; set; } = "";
    [JsonPropertyName("gen_status")] public string? GenStatus { get; set; }
    [JsonPropertyName("gen_info")] public string? GenInfo { get; set; }
    public string? Kategorie { get; set; }
    public string? Marke { get; set; }
    public string? Modell { get; set; }
    public int? Baujahr { get; set; }
    public string? Motor { get; set; }
    public string? Ecu { get; set; }
    public string? Flashtool { get; set; }
    public List<string> Optionen { get; set; } = new();
    public string? Anmerkung { get; set; }
    public int Credits { get; set; }
    public string? Original { get; set; }
    public string? Tuning { get; set; }
    public DateTimeOffset? Heruntergeladen { get; set; }
    public DateTimeOffset? Erstellt { get; set; }
    public DateTimeOffset? Geaendert { get; set; }
    public int? Fortschritt { get; set; }
    public string? Schritt { get; set; }

    // für die Tabelle
    [JsonIgnore] public string Fahrzeug => string.Join(" ", new[] { Marke, Modell, Baujahr?.ToString() }.Where(s => !string.IsNullOrWhiteSpace(s)));
    [JsonIgnore] public string OptionenText => string.Join(", ", Optionen);
    [JsonIgnore] public string ErstelltText => Erstellt?.LocalDateTime.ToString("dd.MM.yy HH:mm") ?? "";
    [JsonIgnore] public string Nr => $"#{Id}";
    [JsonIgnore] public bool Fertig => Status == "fertig" && !string.IsNullOrEmpty(Tuning);
    [JsonIgnore] public string StatusAnzeige => Status switch
    {
        "fertig" => "Fertig",
        "abgelehnt" => "Abgelehnt",
        "in_bearbeitung" => "In Bearbeitung",
        "offen" when GenStatus == "laeuft" => "Automatik läuft",
        "offen" => "Offen",
        _ => StatusText
    };
}

public class Paket
{
    public string Key { get; set; } = "";
    public int Credits { get; set; }
    public string Label { get; set; } = "";
    public bool Beliebt { get; set; }
    [JsonPropertyName("preis_cent")] public int PreisCent { get; set; }
    [JsonPropertyName("preis_ohne_rabatt_cent")] public int PreisOhneRabattCent { get; set; }
    public int Rabatt { get; set; }
}

public class ApiFehler : Exception
{
    public HttpStatusCode Code { get; }
    public ApiFehler(HttpStatusCode code, string text) : base(text) { Code = code; }
}

/// <summary>Verbindung zu ecufiles.io. Token kommt vom Login und wird verschlüsselt gespeichert (Einstellungen).</summary>
public class Api
{
    public static string Basis = "https://ecufiles.io";
    static readonly JsonSerializerOptions J = new() { PropertyNameCaseInsensitive = true };
    readonly HttpClient _h;
    public string? Token { get; private set; }

    public Api(string? token)
    {
        _h = new HttpClient { BaseAddress = new Uri(Basis), Timeout = TimeSpan.FromMinutes(3) };
        _h.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        _h.DefaultRequestHeaders.UserAgent.ParseAdd($"ecufiles-desktop/{typeof(Api).Assembly.GetName().Version?.ToString(3)}");
        SetToken(token);
    }

    void SetToken(string? t)
    {
        Token = t;
        _h.DefaultRequestHeaders.Authorization = t == null ? null : new AuthenticationHeaderValue("Bearer", t);
    }

    static async Task<T> Lesen<T>(HttpResponseMessage r)
    {
        var text = await r.Content.ReadAsStringAsync();
        if (!r.IsSuccessStatusCode)
        {
            string msg = $"Fehler {(int)r.StatusCode}";
            try
            {
                using var d = JsonDocument.Parse(text);
                if (d.RootElement.TryGetProperty("fehler", out var f)) msg = f.GetString() ?? msg;
                else if (d.RootElement.TryGetProperty("message", out var m)) msg = m.GetString() ?? msg;
            }
            catch { }
            throw new ApiFehler(r.StatusCode, msg);
        }
        return JsonSerializer.Deserialize<T>(text, J)!;
    }

    record LoginAntwort(string Token, Konto Konto);
    record MeAntwort(Konto Konto, Stammdaten Stammdaten);
    record ListeAntwort(List<Auftrag> Auftraege);
    record EinzelAntwort(Auftrag Auftrag);
    record PaketeAntwort(List<Paket> Pakete);
    record LinkAntwort(string Url);

    public async Task<Konto> LoginAsync(string email, string passwort)
    {
        var r = await _h.PostAsJsonAsync("/api/app/login", new { email, password = passwort, geraet = Environment.MachineName });
        var a = await Lesen<LoginAntwort>(r);
        SetToken(a.Token);
        return a.Konto;
    }

    public async Task LogoutAsync()
    {
        try { await _h.PostAsync("/api/app/logout", null); } catch { }
        SetToken(null);
    }

    public async Task<(Konto, Stammdaten)> MeAsync()
    {
        var a = await Lesen<MeAntwort>(await _h.GetAsync("/api/app/me"));
        return (a.Konto, a.Stammdaten);
    }

    public async Task<List<Auftrag>> AuftraegeAsync() => (await Lesen<ListeAntwort>(await _h.GetAsync("/api/app/auftraege"))).Auftraege;
    public async Task<Auftrag> AuftragAsync(int id) => (await Lesen<EinzelAntwort>(await _h.GetAsync($"/api/app/auftraege/{id}"))).Auftrag;
    public async Task<List<Paket>> PaketeAsync() => (await Lesen<PaketeAntwort>(await _h.GetAsync("/api/app/pakete"))).Pakete;

    public async Task<string> WeblinkAsync(string ziel) =>
        (await Lesen<LinkAntwort>(await _h.PostAsJsonAsync("/api/app/weblink", new { ziel }))).Url;

    public async Task<Dictionary<string, JsonElement>> ErkennenAsync(string datei)
    {
        using var f = new MultipartFormDataContent();
        await using var s = File.OpenRead(datei);
        f.Add(new StreamContent(s), "original_file", Path.GetFileName(datei));
        return await Lesen<Dictionary<string, JsonElement>>(await _h.PostAsync("/api/app/erkennen", f));
    }

    public async Task<Auftrag> AnlegenAsync(string datei, Dictionary<string, string?> felder, IEnumerable<string> optionen)
    {
        using var f = new MultipartFormDataContent();
        foreach (var (k, v) in felder) if (!string.IsNullOrWhiteSpace(v)) f.Add(new StringContent(v!), k);
        foreach (var o in optionen) f.Add(new StringContent(o), "addons[]");
        await using var s = File.OpenRead(datei);
        f.Add(new StreamContent(s), "original_file", Path.GetFileName(datei));
        return (await Lesen<EinzelAntwort>(await _h.PostAsync("/api/app/auftraege", f))).Auftrag;
    }

    /// <summary>Tuning-File speichern. Gibt den Pfad zurück.</summary>
    public async Task<string> DownloadAsync(Auftrag a, string ordner)
    {
        var r = await _h.GetAsync($"/api/app/auftraege/{a.Id}/download", HttpCompletionOption.ResponseHeadersRead);
        if (!r.IsSuccessStatusCode) await Lesen<object>(r);
        Directory.CreateDirectory(ordner);
        var name = r.Content.Headers.ContentDisposition?.FileNameStar ?? r.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? a.Tuning ?? $"auftrag_{a.Id}.bin";
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        var ziel = FreierName(Path.Combine(ordner, $"{a.Id}_{name}"));
        await using (var fs = File.Create(ziel)) await r.Content.CopyToAsync(fs);
        return ziel;
    }

    static string FreierName(string pfad)
    {
        if (!File.Exists(pfad)) return pfad;
        var dir = Path.GetDirectoryName(pfad)!; var n = Path.GetFileNameWithoutExtension(pfad); var x = Path.GetExtension(pfad);
        for (int i = 2; ; i++) { var p = Path.Combine(dir, $"{n} ({i}){x}"); if (!File.Exists(p)) return p; }
    }

    /// <summary>Preis wie auf der Webseite (Order::kosten).</summary>
    public static int Kosten(string kategorie, ICollection<string> addons, ICollection<string> heavy)
    {
        string[] stages = { "Stage 1", "Stage 2" }, extras = { "Pops & Bangs", "Launch Control", "Hard Cut" };
        bool stage = addons.Any(stages.Contains);
        int extra = addons.Count(extras.Contains);
        int absch = addons.Count(a => !stages.Contains(a) && !extras.Contains(a));
        if (heavy.Contains(kategorie)) return (stage ? 15 : 0) + absch * 15;
        int k = (stage ? (extra > 0 ? 5 : 10) : 0) + Math.Min(absch, 2) * 5 + (extra > 0 ? 10 + (extra - 1) * 5 : 0);
        return k > 0 && k < 10 ? 10 : k;
    }
}
