using Microsoft.Win32;
using Microsoft.Win32.TaskScheduler;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace UnlockTool
{
    public partial class MainWindow : Window
    {
        private List<StartupEntry> startupEntries = new List<StartupEntry>();

        public MainWindow()
        {
            InitializeComponent();
            if (!IsAdmin())
            {
                MessageBox.Show("Для полной функциональности запустите от имени администратора.", "Рекомендация");
            }
        }

        private bool IsAdmin() => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

        private class StartupEntry
        {
            public bool Selected { get; set; }
            public string Name { get; set; }
            public string Path { get; set; }
            public string Source { get; set; }
            public bool IsSuspicious { get; set; }
            public bool IsSystem { get; set; }
            public string DisplayName => string.IsNullOrEmpty(Path) ? Name : Path.Contains("\\") ? Path.Split('\\').Last() : Path;
            public string IsSuspiciousString => IsSuspicious ? "Да" : "Нет";
        }

        private void BtnScanStartup_Click(object sender, RoutedEventArgs e)
        {
            startupEntries.Clear();

            try
            {
                var paths = new[] { "Run", "RunOnce" };
                var hives = new[] { Registry.CurrentUser, Registry.LocalMachine };

                foreach (var hive in hives)
                {
                    foreach (var p in paths)
                    {
                        using var key = hive.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\{p}");
                        if (key != null)
                        {
                            foreach (var name in key.GetValueNames())
                            {
                                var val = key.GetValue(name)?.ToString() ?? "";
                                startupEntries.Add(new StartupEntry
                                {
                                    Name = name,
                                    Path = val,
                                    Source = $"{(hive == Registry.CurrentUser ? "HKCU" : "HKLM")} {p}",
                                    IsSuspicious = IsSuspicious(val),
                                    IsSystem = IsSystem(val, name)
                                });
                            }
                        }
                    }
                }

                using var ts = new TaskService();
                foreach (var task in ts.RootFolder.GetTasks())
                {
                    var actions = string.Join(" | ", task.Definition.Actions.Select(a => a.ToString()));
                    startupEntries.Add(new StartupEntry
                    {
                        Name = task.Name,
                        Path = actions,
                        Source = "Планировщик",
                        IsSuspicious = IsSuspicious(actions),
                        IsSystem = IsSystem(actions, task.Name)
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сканирования:\n{ex.Message}");
            }

            dgStartup.ItemsSource = startupEntries;
        }

        private bool IsSuspicious(string s) => !string.IsNullOrEmpty(s) &&
            (s.ToLower().Contains("temp") || s.ToLower().Contains("malware") || s.ToLower().Contains(".js") ||
             s.ToLower().Contains("powershell") || s.ToLower().Contains("cmd /c")) &&
            !s.StartsWith(@"C:\Windows\", StringComparison.OrdinalIgnoreCase);

        private bool IsSystem(string path, string name)
        {
            var lowPath = path?.ToLower() ?? "";
            var lowName = name.ToLower();
            return lowPath.StartsWith(@"c:\windows\") ||
                   lowPath.StartsWith(@"c:\program files\") ||
                   new[] { "explorer", "ctfmon", "onedrive", "realtek", "nvcontainer", "searchindexer", "wsearch", "runtimebroker" }
                       .Any(n => lowName.Contains(n));
        }

        // Отключение выбранных галочками элементов (ПКМ + кнопка)
        private void BtnDisableSelectedStartup_Click(object sender, RoutedEventArgs e)
        {
            DisableSelectedStartup();
        }

        private void MenuDisableSingle_Click(object sender, RoutedEventArgs e)
        {
            var selected = dgStartup.SelectedItem as StartupEntry;
            if (selected == null) return;

            if (selected.IsSystem)
            {
                MessageBox.Show("Системный элемент отключить нельзя.");
                return;
            }

            if (MessageBox.Show($"Отключить: {selected.Name} ({selected.Source})?", "Подтверждение", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            DisableStartupItem(selected);
            BtnScanStartup_Click(null, null);
        }

        private void DisableSelectedStartup()
        {
            var toDisable = startupEntries.Where(x => x.Selected && !x.IsSystem).ToList();
            if (!toDisable.Any())
            {
                MessageBox.Show("Выберите элементы галочками для отключения.");
                return;
            }

            if (MessageBox.Show($"Отключить {toDisable.Count} выбранных элементов?", "Подтверждение", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            BtnBackupStartup_Click(null, null);

            int success = 0;

            foreach (var item in toDisable)
            {
                DisableStartupItem(item);
                success++;
            }

            MessageBox.Show($"Отключено {success} элементов.");
            BtnScanStartup_Click(null, null);
        }

        private void DisableStartupItem(StartupEntry item)
        {
            try
            {
                if (item.Source.Contains("HKCU") || item.Source.Contains("HKLM"))
                {
                    var hive = item.Source.StartsWith("HKCU") ? Registry.CurrentUser : Registry.LocalMachine;
                    var sub = item.Source.Contains("RunOnce") ? "RunOnce" : "Run";
                    using var key = hive.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\{sub}", true);
                    if (key?.GetValue(item.Name) != null)
                        key.DeleteValue(item.Name);
                }
                else if (item.Source == "Планировщик")
                {
                    using var ts = new TaskService();
                    ts.RootFolder.DeleteTask(item.Name);
                }
            }
            catch { }
        }

        private void BtnBackupStartup_Click(object sender, RoutedEventArgs e)
        {
            if (!startupEntries.Any()) return;

            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                $"StartupBackup_{DateTime.Now:yyyy-MM-dd_HH-mm}.json");

            File.WriteAllText(path, JsonSerializer.Serialize(startupEntries, new JsonSerializerOptions { WriteIndented = true }));
            MessageBox.Show($"Бэкап сохранён:\n{path}", "Бэкап");
        }

        // Разблокировка
        private void BtnApplyUnlocks_Click(object sender, RoutedEventArgs e)
        {
            if (!IsAdmin()) { MessageBox.Show("Нужны права администратора."); return; }

            int applied = 0;

            if (chkTaskMgr.IsChecked == true) { ApplyReg("DisableTaskMgr", 0, @"Software\Microsoft\Windows\CurrentVersion\Policies\System"); applied++; chkTaskMgr.IsChecked = false; }
            if (chkRegedit.IsChecked == true) { ApplyReg("DisableRegistryTools", 0, @"Software\Microsoft\Windows\CurrentVersion\Policies\System"); applied++; chkRegedit.IsChecked = false; }
            if (chkCmd.IsChecked == true) { ApplyReg("DisableCMD", 0, @"Software\Policies\Microsoft\Windows\System"); applied++; chkCmd.IsChecked = false; }
            if (chkControlPanel.IsChecked == true) { ApplyReg("NoControlPanel", 0, @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer"); applied++; chkControlPanel.IsChecked = false; }
            if (chkCDrive.IsChecked == true)
            {
                ApplyReg("NoViewOnDrive", 0, @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer");
                ApplyReg("NoDrives", 0, @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer");
                applied++; chkCDrive.IsChecked = false;
            }

            if (applied == 0) { MessageBox.Show("Ничего не выбрано."); return; }

            var res = MessageBox.Show($"Применено {applied} изменений.\n\nПерезагрузить сейчас?\n(рекомендуется)",
                                      "Готово", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (res == MessageBoxResult.Yes)
                Process.Start("shutdown", "/r /t 10 /c \"Перезагрузка от UnlockTool\"");
        }

        private void ApplyReg(string valName, int val, string subKey)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(subKey, true);
                if (key != null)
                    key.SetValue(valName, val, RegistryValueKind.DWord);
                else
                    Registry.CurrentUser.CreateSubKey(subKey).SetValue(valName, val, RegistryValueKind.DWord);
            }
            catch { }
        }

        // Очистка AeDebug
        private void BtnCleanDebugger_Click(object sender, RoutedEventArgs e)
        {
            if (!IsAdmin()) { MessageBox.Show("Нужны права администратора."); return; }

            try
            {
                using (var lm = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\AeDebug", true))
                {
                    lm?.DeleteValue("Debugger", false);
                    lm?.DeleteValue("Auto", false);
                }

                using (var cu = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\AeDebug", true))
                {
                    cu?.DeleteValue("Debugger", false);
                    cu?.DeleteValue("Auto", false);
                }

                MessageBox.Show("AeDebug очищен.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка: {ex.Message}");
            }
        }

        // Открытие окна восстановления ассоциаций
        private void BtnOpenRestoreAssociations_Click(object sender, RoutedEventArgs e)
        {
            new RestoreAssociationsWindow { Owner = this }.ShowDialog();
        }

        // Открытие окон
        private void BtnOpenFileMonitor_Click(object sender, RoutedEventArgs e)
        {
            new FileMonitorWindow { Owner = this }.Show();
        }

        private void BtnOpenProcessManager_Click(object sender, RoutedEventArgs e)
        {
            new ProcessManagerWindow { Owner = this }.Show();
        }
        private void BtnOpenWinlogonMonitor_Click(object sender, RoutedEventArgs e)
        {
            if (IsAdmin()) new WinlogonMonitorWindow { Owner = this }.Show();
            else MessageBox.Show("Нужны права администратора.");
        }
        private void MenuItemDisableSingle_Click(object sender, RoutedEventArgs e)
        {
            var selected = dgStartup.SelectedItem as StartupEntry;
            if (selected == null)
            {
                MessageBox.Show("Выберите элемент автозагрузки.");
                return;
            }

            if (selected.IsSystem)
            {
                MessageBox.Show("Системный элемент отключить нельзя.");
                return;
            }

            if (MessageBox.Show($"Отключить элемент: {selected.Name}\nПуть: {selected.Path}\nИсточник: {selected.Source}?",
                                "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            try
            {
                if (selected.Source.Contains("HKCU") || selected.Source.Contains("HKLM"))
                {
                    var hive = selected.Source.StartsWith("HKCU") ? Registry.CurrentUser : Registry.LocalMachine;
                    var sub = selected.Source.Contains("RunOnce") ? "RunOnce" : "Run";
                    using var key = hive.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\{sub}", true);
                    if (key?.GetValue(selected.Name) != null)
                    {
                        key.DeleteValue(selected.Name);
                        MessageBox.Show("Элемент отключён.");
                    }
                    else
                    {
                        MessageBox.Show("Элемент уже отсутствует.");
                    }
                }
                else if (selected.Source == "Планировщик")
                {
                    using var ts = new TaskService();
                    ts.RootFolder.DeleteTask(selected.Name);
                    MessageBox.Show("Задача отключена.");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка отключения:\n{ex.Message}");
            }

            // Обновляем список после отключения
            BtnScanStartup_Click(null, null);
        }
    }
}