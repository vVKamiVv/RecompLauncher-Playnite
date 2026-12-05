using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Playnite.SDK;

namespace RecompLauncherLibrary
{
    /// <summary>What's saved.</summary>
    public class Settings
    {
        /// <summary>A portable RecompLauncher's program. Empty: the installed one.</summary>
        public string LauncherPath { get; set; } = "";
        /// <summary>Also add the recomps saved in RecompLauncher, as not installed.</summary>
        public bool ImportSaved { get; set; }
        /// <summary>Name games after the original game rather than the recomp.</summary>
        public bool OriginalNames { get; set; }
    }

    /// <summary>The add-on's page in Playnite's settings.</summary>
    public class SettingsModel : ISettings, INotifyPropertyChanged
    {
        readonly RecompLauncherLibrary plugin;
        string launcherPath;
        Settings before;

        public SettingsModel(RecompLauncherLibrary plugin)
        {
            this.plugin = plugin;
            Restore(plugin.Saved);
        }

        public bool ImportSaved { get; set; }
        public bool OriginalNames { get; set; }

        public event PropertyChangedEventHandler PropertyChanged;

        public string LauncherPath
        {
            get => launcherPath;
            set
            {
                launcherPath = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LauncherPath)));
            }
        }

        Settings Current() => new Settings { LauncherPath = (LauncherPath ?? "").Trim(), ImportSaved = ImportSaved, OriginalNames = OriginalNames };

        void Restore(Settings s)
        {
            LauncherPath = s.LauncherPath;
            ImportSaved = s.ImportSaved;
            OriginalNames = s.OriginalNames;
        }

        public void BeginEdit() => before = Current();

        public void CancelEdit() => Restore(before);

        public void EndEdit()
        {
            plugin.Saved = Current();
            plugin.SavePluginSettings(plugin.Saved);
        }

        public bool VerifySettings(out List<string> errors)
        {
            errors = new List<string>();
            var path = (LauncherPath ?? "").Trim();
            if (path.Length > 0 && !File.Exists(path))
                errors.Add("RecompLauncher program: that file doesn't exist.");
            return errors.Count == 0;
        }

        public UserControl View()
        {
            var box = new TextBox { Margin = new Thickness(0, 0, 8, 0) };
            box.SetBinding(TextBox.TextProperty, new Binding(nameof(LauncherPath)) { Source = this, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            var browse = new Button { Content = "Browse…", Padding = new Thickness(12, 2, 12, 2) };
            browse.Click += (s, e) =>
            {
                var picked = plugin.PlayniteApi.Dialogs.SelectFile("RecompLauncher|recomplauncher.exe|Programs|*.exe");
                if (!string.IsNullOrEmpty(picked))
                    LauncherPath = picked;
            };
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
            DockPanel.SetDock(browse, Dock.Right);
            row.Children.Add(browse);
            row.Children.Add(box);

            var page = new StackPanel { Margin = new Thickness(20) };
            page.Children.Add(new TextBlock { Text = "RecompLauncher program" });
            page.Children.Add(row);
            page.Children.Add(new TextBlock { Text = "Only for a portable copy. Leave it empty to use the installed RecompLauncher.", TextWrapping = TextWrapping.Wrap, Opacity = 0.7 });
            page.Children.Add(Check("Also add games saved in RecompLauncher, as not installed", nameof(ImportSaved), 20));
            page.Children.Add(Check("Use the original game's name (Majora's Mask, not 2 Ship 2 Harkinian)", nameof(OriginalNames), 8));
            page.Children.Add(new TextBlock { Text = "Names change for games added from now on. Download Metadata renames the others.", TextWrapping = TextWrapping.Wrap, Opacity = 0.7 });
            return new UserControl { Content = page, DataContext = this };
        }

        CheckBox Check(string text, string property, double top)
        {
            var box = new CheckBox { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, Margin = new Thickness(0, top, 0, 4) };
            box.SetBinding(ToggleButton.IsCheckedProperty, new Binding(property) { Source = this, Mode = BindingMode.TwoWay });
            return box;
        }
    }
}
