using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace UnlockTool
{
    public partial class RestoreAssociationsWindow : Window
    {
        private List<ChangedFile> changedFiles = new List<ChangedFile>();

        public RestoreAssociationsWindow()
        {
            InitializeComponent();
            dgFiles.ItemsSource = changedFiles;
        }

        private async void BtnScanDesktop_Click(object sender, RoutedEventArgs e)
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            await ScanFolderAsync(desktop);
        }

        private async void BtnScanDriveC_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Сканирование всего диска C: может занять много времени. Продолжить?",
                                "Внимание", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            await ScanFolderAsync("C:\\");
        }

        private async Task ScanFolderAsync(string folder)
        {
            txtStatus.Text = "Сканирование... пожалуйста подождите";
            pbScan.Visibility = Visibility.Visible;
            changedFiles.Clear();
            dgFiles.ItemsSource = null;

            try
            {
                var files = await Task.Run(() => GetFilesWithDepth(folder, 3)); // глубина 3, чтобы не зависать

                foreach (var file in files)
                {
                    if (IsExeFile(file))
                    {
                        string originalExt = GetOriginalExtension(file);
                        changedFiles.Add(new ChangedFile
                        {
                            FileName = Path.GetFileName(file),
                            FullPath = file,
                            CurrentExtension = Path.GetExtension(file),
                            OriginalExtension = originalExt,
                            Selected = true
                        });
                    }
                }

                dgFiles.ItemsSource = changedFiles;
                txtStatus.Text = $"Найдено {changedFiles.Count} подозрительных файлов.";
            }
            catch (Exception ex)
            {
                txtStatus.Text = "Ошибка сканирования.";
                MessageBox.Show($"Ошибка:\n{ex.Message}");
            }
            finally
            {
                pbScan.Visibility = Visibility.Collapsed;
            }
        }

        // Ограниченное сканирование по глубине (чтобы не зависать)
        private List<string> GetFilesWithDepth(string path, int maxDepth, int currentDepth = 0)
        {
            var result = new List<string>();

            if (currentDepth > maxDepth) return result;

            try
            {
                result.AddRange(Directory.GetFiles(path, "*.*"));
                foreach (var dir in Directory.GetDirectories(path))
                {
                    result.AddRange(GetFilesWithDepth(dir, maxDepth, currentDepth + 1));
                }
            }
            catch { /* пропускаем защищённые папки */ }

            return result;
        }

        private bool IsExeFile(string path)
        {
            try
            {
                using var fs = File.OpenRead(path);
                byte[] buffer = new byte[2];
                fs.Read(buffer, 0, 2);
                return buffer[0] == 'M' && buffer[1] == 'Z'; // PE header MZ
            }
            catch { return false; }
        }

        private string GetOriginalExtension(string file)
        {
            return ".exe"; // для простоты, можно улучшить по сигнатурам
        }

        private void BtnRestoreSelected_Click(object sender, RoutedEventArgs e)
        {
            var selected = changedFiles.Where(x => x.Selected).ToList();
            if (!selected.Any()) { MessageBox.Show("Ничего не выбрано."); return; }

            int success = 0;

            foreach (var file in selected)
            {
                try
                {
                    string newPath = Path.ChangeExtension(file.FullPath, ".exe");
                    File.Move(file.FullPath, newPath);
                    success++;
                    changedFiles.Remove(file);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка восстановления {file.FileName}:\n{ex.Message}");
                }
            }

            dgFiles.ItemsSource = null;
            dgFiles.ItemsSource = changedFiles;
            MessageBox.Show($"Восстановлено {success} файлов.");
        }

        private void BtnRestoreAll_Click(object sender, RoutedEventArgs e)
        {
            if (changedFiles.Count == 0) return;

            int success = 0;

            foreach (var file in changedFiles.ToList())
            {
                try
                {
                    string newPath = Path.ChangeExtension(file.FullPath, ".exe");
                    File.Move(file.FullPath, newPath);
                    success++;
                }
                catch { }
            }

            changedFiles.Clear();
            dgFiles.ItemsSource = null;
            MessageBox.Show($"Восстановлено {success} файлов.");
        }
    }

    public class ChangedFile
    {
        public bool Selected { get; set; }
        public string FileName { get; set; }
        public string FullPath { get; set; }
        public string CurrentExtension { get; set; }
        public string OriginalExtension { get; set; }
    }
}