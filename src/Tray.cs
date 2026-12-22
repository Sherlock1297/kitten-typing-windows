using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KittenTyping;

sealed class Tray : IDisposable
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "KittenTyping";
    readonly NotifyIcon icon;
    readonly Config config;
    readonly PetWindow pet;

    public Tray(Config config, PetWindow pet, Action quit)
    {
        this.config = config;
        this.pet = pet;
        using var ico = Assembly.GetExecutingAssembly().GetManifestResourceStream("kitten.ico");
        var menu = new ContextMenuStrip();
        menu.Items.Add(Item("Показать кота", () => pet.Shown, pet.Toggle));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Choice("Окрас", () => config.Coat, pet.Wear,
            ("black", "Чёрный"), ("tuxedo", "Смокинг"), ("orange", "Рыжий"), ("grey", "Серый"), ("brown", "Коричневый"), ("cream", "Кремовый"),
            ("white", "Белый"), ("oddeye", "Белый, разные глаза"), ("silver", "Серебристый"), ("blue", "Голубой"), ("chocolate", "Шоколадный"),
            ("lilac", "Лиловый"), ("siamese", "Сиамский"), ("calico", "Трёхцветный"), ("tortie", "Черепаховый"), ("cow", "Коровка")));
        menu.Items.Add(Choice("Клавиатура", () => config.Keycaps, Set(v => config.Keycaps = v),
            ("cream", "Кремовая"), ("mint", "Мятная"), ("retro", "Ретро"), ("pink", "Розовая"), ("night", "Ночная"), ("lavender", "Лавандовая")));
        menu.Items.Add(Choice("Наушники", () => config.Headphones, Set(v => config.Headphones = v),
            ("orange", "Оранжевые"), ("black", "Чёрные"), ("cream", "Кремовые"), ("bear", "Мишка"), ("pink", "Розовые")));
        (string, string)[] sounds = [("none", "Без звука"), ("classic", "Классика"), ("clicky", "Щелчки"), ("wood", "Дерево"), ("bubble", "Пузырьки"),
            ("paw", "Лапка"), ("xylo", "Ксилофон"), ("bell", "Колокольчик")];
        menu.Items.Add(Choice("Звук клавиш", () => config.KeySound, Set(v => { config.KeySound = v; Sounds.Play(v, config.Volume); }), sounds));
        menu.Items.Add(Choice("Звук мыши", () => config.MouseSound, Set(v => { config.MouseSound = v; Sounds.Play(v, config.Volume); }), sounds));
        menu.Items.Add(Choice("Громкость", () => ((int)Math.Round(config.Volume * 100)).ToString(), Set(v => config.Volume = int.Parse(v) / 100.0),
            ("20", "20%"), ("40", "40%"), ("70", "70%"), ("100", "100%")));
        menu.Items.Add(Item("Мурчание", () => config.CatSounds, () => Set(_ => config.CatSounds ^= true)("")));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Choice("Новогодний наряд", () => config.Festive, Set(v => config.Festive = v),
            ("auto", "Сам, с 1 декабря по 1 января"), ("on", "Всегда"), ("off", "Никогда")));
        menu.Items.Add(Item("Новогодний фон", () => config.NewYear, () => Set(_ => config.NewYear ^= true)("")));
        menu.Items.Add(Item("Буквы на клавишах", () => config.Letters, () => Set(_ => config.Letters ^= true)("")));
        menu.Items.Add(Item("Белый контур", () => config.Outline, () => Set(_ => config.Outline ^= true)("")));
        menu.Items.Add(Item("Поверх игр и видео", () => config.OverFullscreen, () => Set(_ => config.OverFullscreen ^= true)("")));
        menu.Items.Add(Item("Запускать вместе с Windows", Autostart, ToggleAutostart));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выход", null, (_, _) => quit());

        icon = new NotifyIcon { Text = "Kitten typing", Icon = ico != null ? new Icon(ico, SystemInformation.SmallIconSize) : SystemIcons.Application, ContextMenuStrip = menu, Visible = true };
        icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) pet.Toggle(); };
    }

    Action<string> Set(Action<string> change) => v => { change(v); config.Save(); pet.ApplyLook(); };

    static ToolStripMenuItem Item(string text, Func<bool> on, Action click)
    {
        var item = new ToolStripMenuItem(text, null, (_, _) => click());
        item.OwnerChanged += (_, _) => { if (item.Owner is ToolStripDropDown d) d.Opening += (_, _) => item.Checked = on(); };
        return item;
    }

    static ToolStripMenuItem Choice(string text, Func<string> value, Action<string> pick, params (string Id, string Name)[] options)
    {
        var parent = new ToolStripMenuItem(text);
        foreach (var (id, name) in options) parent.DropDownItems.Add(new ToolStripMenuItem(name, null, (_, _) => pick(id)) { Tag = id });
        parent.DropDownOpening += (_, _) => { foreach (ToolStripMenuItem i in parent.DropDownItems) i.Checked = (string)i.Tag! == value(); };
        return parent;
    }

    static string Command => $"\"{Environment.ProcessPath}\"";
    static bool Autostart()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(RunName) as string == Command;
    }
    static void ToggleAutostart()
    {
        bool on = Autostart();
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) key.DeleteValue(RunName, false); else key.SetValue(RunName, Command);
    }

    public void Dispose() { icon.Visible = false; icon.Dispose(); }
}
