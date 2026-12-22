using System;
using System.Collections.Generic;

namespace KittenTyping;

sealed record Patch(string Part, double X, double Y, double Rx, double Ry, string Color);

// Line is the outline drawn over the fur.
sealed record Coat(string Fur, string Line, string Eye, string Ear)
{
    public string? Eye2, Paws, Tail, Bib, Mask, Stripes, Ears;
    public Patch[] Patches = [];
}

sealed record Keycaps(string Base, string Key, string Mod, string Accent, string Ink);

sealed class Look
{
    public bool Highlight = true, Outline, Festive, Snow = true;
    public string Mouse = "#fbfaf1";
    public Keycaps Caps = Looks.Keycaps["cream"];
    public string[] Phones = Looks.Headphones["orange"];
}

static class Looks
{
    public static readonly Dictionary<string, Coat> Coats = new()
    {
        ["black"] = new("#121113", "#8d8a88", "#b9d56a", "#1d1b1e"),
        ["tuxedo"] = new("#161517", "#a5a19d", "#e3b93c", "#242125") { Paws = "#f7f4ec", Bib = "#f7f4ec" },
        ["orange"] = new("#e8983f", "#8a4d14", "#5b9440", "#f3b9a0") { Paws = "#fdebd0", Stripes = "#bf6d1e" },
        ["grey"] = new("#96979b", "#4d4e53", "#dfb935", "#e5a7a5") { Paws = "#ffffff", Stripes = "#5c5d63" },
        ["brown"] = new("#8a6a4c", "#3f2c1b", "#a9c25d", "#d9a48f") { Stripes = "#4e3722" },
        ["cream"] = new("#f1dcb8", "#9b7d50", "#c98a35", "#f0b8a8") { Stripes = "#ddbd8a" },
        ["white"] = new("#faf8f3", "#9c968c", "#5aa9e6", "#f3b7b5"),
        ["oddeye"] = new("#fbf9f5", "#9c968c", "#5aa9e6", "#f3b7b5") { Eye2 = "#e3b93c" },
        ["silver"] = new("#d3d8dc", "#7f878e", "#4aa36b", "#eeb5b8") { Paws = "#f7f9fa" },
        ["blue"] = new("#8ba2b8", "#475a6e", "#e6bb36", "#e6a5a2"),
        ["chocolate"] = new("#54382b", "#b08e7b", "#c5cf5e", "#7d5646"),
        ["lilac"] = new("#cbb9c4", "#7d6975", "#7fb069", "#eab6bd"),
        ["siamese"] = new("#efe3cf", "#7a5f48", "#4d9be0", "#5b4334") { Paws = "#5b4334", Tail = "#5b4334", Mask = "#6d5140", Ears = "#5b4334" },
        ["calico"] = new("#fbf7ee", "#8b8478", "#c99c2e", "#f0b5ae")
        {
            Tail = "#2a2527",
            Patches = [new("head", -42, -26, 40, 44, "#e8983f"), new("head", 48, -30, 30, 34, "#2a2527"), new("body", 112, 300, 26, 36, "#e8983f"),
                       new("body", 252, 318, 28, 40, "#2a2527"), new("body", 226, 238, 22, 26, "#e8983f")]
        },
        ["tortie"] = new("#2b2224", "#a58d80", "#d9a93a", "#4a383a")
        {
            Patches = [new("head", 30, -30, 26, 26, "#b56a2c"), new("head", -36, 26, 22, 14, "#b56a2c"), new("body", 128, 290, 18, 30, "#b56a2c"),
                       new("body", 236, 330, 20, 26, "#b56a2c"), new("body", 206, 246, 14, 22, "#8c4f22")]
        },
        ["cow"] = new("#fbf9f4", "#8f8a82", "#8fb554", "#f0b5ae")
        {
            Tail = "#1d1b1e",
            Patches = [new("head", -46, -34, 34, 36, "#1d1b1e"), new("head", 50, -36, 28, 32, "#1d1b1e"), new("body", 116, 312, 30, 34, "#1d1b1e"),
                       new("body", 248, 268, 26, 34, "#1d1b1e")]
        },
    };

    public static readonly Dictionary<string, Keycaps> Keycaps = new()
    {
        ["cream"] = new("#20221e", "#fbfaf1", "#dfdccb", "#f0ab51", "#4a463c"),
        ["mint"] = new("#2b5b4e", "#eefaf3", "#b7e2cd", "#4bb183", "#2b5b4e"),
        ["retro"] = new("#3b3835", "#ece7d6", "#a39e94", "#d9573b", "#3b3835"),
        ["pink"] = new("#7c2549", "#ffe6ee", "#ff9dbd", "#ff4f8a", "#7c2549"),
        ["night"] = new("#0f1220", "#2b3150", "#1f2440", "#7c8cff", "#c9d0ff"),
        ["lavender"] = new("#443a66", "#f4f0ff", "#cfc2f2", "#8f74dd", "#443a66"),
        ["festive"] = new("#1d5a37", "#fbf6ec", "#e8c9c5", "#d8372f", "#1d5a37"),
    };

    public static readonly Dictionary<string, string[]> Headphones = new()
    {
        ["orange"] = ["#b9b6c8", "#f08a34", "#dfe4ea"],
        ["black"] = ["#23242b", "#2f313a", "#4b3df0"],
        ["cream"] = ["#e4d3bd", "#e0bd62", "#f7ecd4"],
        ["bear"] = ["#fbe9d7", "#b9742f", "#fbe9d7"],
        ["pink"] = ["#ffd3e0", "#ff8fb3", "#fff0f5"],
    };

    // "auto" is December and New Year's Day.
    public static bool FestiveNow(string setting, DateTime date) =>
        setting is "on" or "off" ? setting == "on" : date.Month == 12 || date is { Month: 1, Day: 1 };
}
