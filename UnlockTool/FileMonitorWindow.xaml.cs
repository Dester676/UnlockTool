using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace UnlockTool
{
    public partial class FileMonitorWindow : Window
    {
        private FileSystemWatcher _watcher;

        public FileMonitorWindow()
        {
            InitializeComponent();
            Closed += FileMonitorWindow_Closed;
        }

        private void BtnSelectFile_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = "Выберите файл для мониторинга",
                Filter = "Все файлы (*.*)|*.*|Исполняемые (*.exe;*.dll)|*.exe;*.dll",
                CheckFileExists = true
            };

            if (ofd.ShowDialog() == true)
            {
                tbFilePath.Text = ofd.FileName;
                btnToggleMonitor.IsEnabled = true;
            }
        }

        private void BtnToggleMonitor_Click(object sender, RoutedEventArgs e)
        {
            if (_watcher != null && _watcher.EnableRaisingEvents)
            {
                // Остановить
                _watcher.EnableRaisingEvents = false;
                _watcher.Dispose();
                _watcher = null;
                btnToggleMonitor.Content = "Начать мониторинг";
                AddLog("Мониторинг остановлен.");
                return;
            }

            if (string.IsNullOrWhiteSpace(tbFilePath.Text) || !File.Exists(tbFilePath.Text))
            {
                MessageBox.Show("Выберите существующий файл.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                string dir = Path.GetDirectoryName(tbFilePath.Text);
                string filter = Path.GetFileName(tbFilePath.Text);

                _watcher = new FileSystemWatcher(dir, filter)
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName |
                                   NotifyFilters.DirectoryName | NotifyFilters.Size |
                                   NotifyFilters.CreationTime | NotifyFilters.Attributes,
                    IncludeSubdirectories = false,
                    EnableRaisingEvents = true
                };

                _watcher.Changed += (s, ev) => AddLog($"{ev.ChangeType}: {ev.FullPath}");
                _watcher.Created += (s, ev) => AddLog($"Создан: {ev.FullPath}");
                _watcher.Deleted += (s, ev) => AddLog($"Удалён: {ev.FullPath}");
                _watcher.Renamed += (s, ev) => AddLog($"Переименован: {ev.OldFullPath} → {ev.FullPath}");

                if (cbLaunchFile.IsChecked == true)
                {
                    AddLog("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!");
                    AddLog("ЗАПУСК ФАЙЛА — ОПАСНО! Делайте это ТОЛЬКО в виртуальной машине!");
                    AddLog("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!");

                    try
                    {
                        var proc = Process.Start(tbFilePath.Text);
                        if (proc != null)
                            AddLog($"Файл запущен → PID: {proc.Id}");
                    }
                    catch (Exception ex)
                    {
                        AddLog($"Ошибка запуска файла: {ex.Message}");
                    }
                }

                btnToggleMonitor.Content = "Остановить мониторинг";
                AddLog($"Мониторинг запущен → {tbFilePath.Text}");
            }
            catch (Exception ex)
            {
                AddLog($"Ошибка запуска мониторинга: {ex.Message}");
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void AddLog(string message)
        {
            Dispatcher.Invoke(() =>
            {
                tbLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\n");
                tbLog.ScrollToEnd();
            });
        }

        private void FileMonitorWindow_Closed(object sender, EventArgs e)
        {
            if (_watcher != null)
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Dispose();
                _watcher = null;
            }
        }
    }
}