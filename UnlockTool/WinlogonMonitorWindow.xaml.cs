using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;

namespace UnlockTool
{
    public partial class WinlogonMonitorWindow : Window
    {
        public WinlogonMonitorWindow()
        {
            InitializeComponent();
            RefreshRegistry();
            txtLogs.Text = "Логи событий Winlogon...\n";
        }

        private void BtnRefreshRegistry_Click(object sender, RoutedEventArgs e)
        {
            RefreshRegistry();
            txtLogs.Text += $"[{DateTime.Now:HH:mm:ss}] Реестр обновлён\n";
        }

        private void RefreshRegistry()
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon");

                if (key == null)
                {
                    txtUserinit.Text = "Userinit: ключ не найден!";
                    txtUserinit.Foreground = Brushes.Red;
                    return;
                }

                // Userinit
                string userinit = key.GetValue("Userinit")?.ToString() ?? "—";
                txtUserinit.Text = $"Userinit: {userinit}";
                txtUserinit.Foreground = userinit.Contains(@"C:\Windows\system32\userinit.exe,") && !userinit.Contains("http") && !userinit.Contains(".dll")
                    ? Brushes.LimeGreen : Brushes.Red;

                // Shell
                string shell = key.GetValue("Shell")?.ToString() ?? "—";
                txtShell.Text = $"Shell: {shell}";
                txtShell.Foreground = shell == "explorer.exe" || shell == "explorer.exe " ? Brushes.LimeGreen : Brushes.Red;

                // AutoAdminLogon
                string auto = key.GetValue("AutoAdminLogon")?.ToString() ?? "0";
                txtAutoAdminLogon.Text = $"AutoAdminLogon: {auto}";
                txtAutoAdminLogon.Foreground = auto == "0" || string.IsNullOrEmpty(auto) ? Brushes.LimeGreen : Brushes.Orange;

                // DefaultUserName
                string defUser = key.GetValue("DefaultUserName")?.ToString() ?? "—";
                txtDefaultUserName.Text = $"DefaultUserName: {defUser}";
                txtDefaultUserName.Foreground = defUser == "—" ? Brushes.LimeGreen : Brushes.Orange;

                // DefaultPassword (скрыт, но проверяем наличие)
                string defPass = key.GetValue("DefaultPassword")?.ToString() ?? "—";
                txtDefaultPassword.Text = $"DefaultPassword: {(string.IsNullOrEmpty(defPass) ? "—" : "установлен (скрыт)")}";
                txtDefaultPassword.Foreground = string.IsNullOrEmpty(defPass) ? Brushes.LimeGreen : Brushes.Red;

                // DefaultDomainName
                string defDomain = key.GetValue("DefaultDomainName")?.ToString() ?? "—";
                txtDefaultDomainName.Text = $"DefaultDomainName: {defDomain}";
                txtDefaultDomainName.Foreground = defDomain == "—" ? Brushes.LimeGreen : Brushes.Orange;
            }
            catch (Exception ex)
            {
                txtUserinit.Text = $"Ошибка чтения реестра: {ex.Message}";
                txtUserinit.Foreground = Brushes.Red;
            }
        }

        private void BtnRestoreDefaults_Click(object sender, RoutedEventArgs e)
        {
            if (!IsAdmin())
            {
                MessageBox.Show("Нужны права администратора.");
                return;
            }

            if (MessageBox.Show("Восстановить дефолтные значения Winlogon?\nЭто безопасно, но потребует перезагрузки.",
                                "Подтверждение", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon", true);
                if (key != null)
                {
                    key.SetValue("Userinit", @"C:\Windows\system32\userinit.exe,", RegistryValueKind.String);
                    key.SetValue("Shell", "explorer.exe", RegistryValueKind.String);
                    key.DeleteValue("AutoAdminLogon", false);
                    key.DeleteValue("DefaultUserName", false);
                    key.DeleteValue("DefaultPassword", false);
                    key.DeleteValue("DefaultDomainName", false);
                }

                MessageBox.Show("Winlogon восстановлен на стандартные значения.\nПерезагрузите компьютер.");
                RefreshRegistry();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка восстановления:\n{ex.Message}");
            }
        }

        private bool IsAdmin() => new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent())
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }
}