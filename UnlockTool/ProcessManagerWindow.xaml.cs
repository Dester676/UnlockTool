using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.ServiceProcess; // ← обязательно для ServiceController
using System.Windows;
using System.Windows.Controls;

namespace UnlockTool
{
    public partial class ProcessManagerWindow : Window
    {
        private ObservableCollection<ProcessNode> processNodes = new ObservableCollection<ProcessNode>();

        public ProcessManagerWindow()
        {
            InitializeComponent();
            tvProcesses.ItemsSource = processNodes;
            txtLogs.Text = "Логи процессов...\n";
            RefreshAll();
        }

        private void RefreshAll()
        {
            RefreshProcessTree();
            RefreshServices();
            RefreshNetwork();
            RefreshDisk();
        }

        private void RefreshProcessTree()
        {
            processNodes.Clear();

            var root = new ProcessNode { Name = "System Processes", Pid = 0, Status = "Running" };
            processNodes.Add(root);

            foreach (var proc in Process.GetProcesses().OrderBy(p => p.ProcessName))
            {
                try
                {
                    var node = new ProcessNode
                    {
                        Name = proc.ProcessName,
                        Pid = proc.Id,
                        Path = proc.MainModule?.FileName ?? "—",
                        Status = proc.Responding ? "Running" : "Not Responding"
                    };

                    root.Children.Add(node);
                }
                catch { }
            }

            ExpandAll(tvProcesses);
            txtLogs.Text += $"[{DateTime.Now:HH:mm:ss}] Дерево процессов обновлено ({processNodes[0].Children.Count} процессов)\n";
        }

        private void ExpandAll(TreeView treeView)
        {
            foreach (var item in treeView.Items)
            {
                var tvi = treeView.ItemContainerGenerator.ContainerFromItem(item) as TreeViewItem;
                if (tvi != null)
                {
                    tvi.IsExpanded = true;
                    ExpandSubtree(tvi);
                }
            }
        }

        private void ExpandSubtree(ItemsControl parent)
        {
            foreach (var item in parent.Items)
            {
                var tvi = parent.ItemContainerGenerator.ContainerFromItem(item) as TreeViewItem;
                if (tvi != null)
                {
                    tvi.IsExpanded = true;
                    ExpandSubtree(tvi);
                }
            }
        }

        private void RefreshServices()
        {
            try
            {
                var services = ServiceController.GetServices()
                    .Select(s => new ServiceInfo
                    {
                    })
                    .OrderBy(s => s.ServiceName)
                    .ToList();

                dgServices.ItemsSource = services;
                txtLogs.Text += $"[{DateTime.Now:HH:mm:ss}] Список служб обновлён ({services.Count})\n";
            }
            catch (Exception ex)
            {
                txtLogs.Text += $"[{DateTime.Now:HH:mm:ss}] Ошибка получения служб: {ex.Message}\n";
            }
        }

        private void RefreshNetwork()
        {
            // Пока демо-данные (можно расширить через IPGlobalProperties)
            var connections = new[]
            {
                new { ProcessName = "explorer.exe", LocalAddress = "127.0.0.1:80", RemoteAddress = "—", State = "Listen" },
                new { ProcessName = "chrome.exe", LocalAddress = "192.168.1.100:54321", RemoteAddress = "142.250.190.14:443", State = "Established" }
            };

            dgNetwork.ItemsSource = connections;
            txtLogs.Text += $"[{DateTime.Now:HH:mm:ss}] Сеть обновлена\n";
        }

        private void RefreshDisk()
        {
            // Пока демо-данные
            var diskActivity = new[]
            {
                new { ProcessName = "system", FilePath = "C:\\Windows\\System32\\ntoskrnl.exe", Operation = "Read", Time = DateTime.Now.ToString("HH:mm:ss") },
                new { ProcessName = "explorer.exe", FilePath = "C:\\Users\\Desktop\\test.txt", Operation = "Write", Time = DateTime.Now.ToString("HH:mm:ss") }
            };

            dgDisk.ItemsSource = diskActivity;
            txtLogs.Text += $"[{DateTime.Now:HH:mm:ss}] Диск обновлён\n";
        }

        private void BtnRefreshTree_Click(object sender, RoutedEventArgs e)
        {
            RefreshProcessTree();
        }

        private void BtnRefreshAll_Click(object sender, RoutedEventArgs e)
        {
            RefreshAll();
        }

        private void BtnKillProcess_Click(object sender, RoutedEventArgs e)
        {
            var selected = tvProcesses.SelectedItem as ProcessNode;
            if (selected == null || selected.Pid == 0)
            {
                MessageBox.Show("Выберите процесс.");
                return;
            }

            if (MessageBox.Show($"Завершить процесс {selected.Name} (PID {selected.Pid})?",
                                "Подтверждение", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            try
            {
                Process.GetProcessById(selected.Pid).Kill();
                txtLogs.Text += $"[{DateTime.Now:HH:mm:ss}] Процесс {selected.Name} (PID {selected.Pid}) завершён\n";
                RefreshProcessTree();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка завершения:\n{ex.Message}");
            }
        }

        private void tvProcesses_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            var selected = tvProcesses.SelectedItem as ProcessNode;
            if (selected != null)
            {
                txtProcessDetails.Text = $"Имя: {selected.Name}\n" +
                                        $"PID: {selected.Pid}\n" +
                                        $"Путь: {selected.Path}\n" +
                                        $"Статус: {selected.Status}";
            }
        }
    }

    // Класс для узла дерева процессов
    public class ProcessNode
    {
        public string Name { get; set; }
        public int Pid { get; set; }
        public string Path { get; set; }
        public string Status { get; set; }
        public ObservableCollection<ProcessNode> Children { get; } = new ObservableCollection<ProcessNode>();
    }

    // Класс для строки таблицы служб (чтобы DataGrid видел свойства)
    public class ServiceInfo
    {
        public string ServiceName { get; set; }
        public string DisplayName { get; set; }
        public string Status { get; set; }
        public string StartType { get; set; }
    }
}