using System;
using System.IO;
using System.Text.Json;

namespace KittenTyping;

// Kept next to the program, so the folder can be moved as a whole.
sealed class Config
{
    public string Coat { get; set; } = "tuxedo";
    public double Scale { get; set; } = 0.8;
    public double Opacity { get; set; } = 1;
    public double X { get; set; } = 0.98;
    public double Y { get; set; } = 0.98;
    public string Monitor { get; set; } = "";
    public bool OverFullscreen { get; set; }
    public bool NewYear { get; set; } = true;
    public bool Outline { get; set; }
    public bool Highlight { get; set; } = true;
    public bool Letters { get; set; }
    public string Keycaps { get; set; } = "cream";
    public string Headphones { get; set; } = "orange";
    public string Festive { get; set; } = "auto";
    public string KeySound { get; set; } = "none";
    public string MouseSound { get; set; } = "none";
    public bool CatSounds { get; set; }
    public double Volume { get; set; } = 0.4;

    static readonly string path = Path.Combine(AppContext.BaseDirectory, "kitten-typing.json");
    static readonly JsonSerializerOptions options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static Config Load()
    {
        Config c;
        try { c = JsonSerializer.Deserialize<Config>(File.ReadAllText(path), options) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { c = new(); }
        if (!Looks.Coats.ContainsKey(c.Coat ?? "")) c.Coat = "tuxedo";
        if (!Looks.Keycaps.ContainsKey(c.Keycaps ?? "")) c.Keycaps = "cream";
        if (!Looks.Headphones.ContainsKey(c.Headphones ?? "")) c.Headphones = "orange";
        if (c.Festive is not ("on" or "off")) c.Festive = "auto";
        c.KeySound ??= "none";
        c.MouseSound ??= "none";
        c.Scale = Math.Clamp(c.Scale, 0.4, 2);
        c.Opacity = Math.Clamp(c.Opacity, 0.1, 1);
        c.X = Math.Clamp(c.X, 0, 1);
        c.Y = Math.Clamp(c.Y, 0, 1);
        return c;
    }

    public void Save()
    {
        try { File.WriteAllText(path, JsonSerializer.Serialize(this, options)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }   // read-only folder: just not remembered
    }
}
