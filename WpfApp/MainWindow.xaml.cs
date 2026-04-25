using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Microsoft.Win32;
using Core;

namespace PSProject.WpfApp
{
    public class ComponentRow
    {
        public string Name { get; set; }
        public string TypeName { get; set; }
        public string Status { get; set; }
        public PrdRecord Record { get; set; }
    }


    public class SpecRow
    {
        public string ComponentName { get; set; }
        public string TypeName { get; set; }
        public int Qty { get; set; }
        public PrsRecord SpecRecord { get; set; }
        public PrdRecord PrdRecord { get; set; }
    }

    public partial class MainWindow : Window
    {
        private readonly PsDatabase _db = new PsDatabase();

        public MainWindow()
        {
            InitializeComponent();
            UpdateStatus();
        }

        private void MenuCreate_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new CreateDbDialog { Owner = this };
            if (dlg.ShowDialog() != true) return;
            try
            {
                if (_db.IsOpen) _db.Close();
                _db.Create(dlg.FileName, (short)(dlg.MaxNameLen + 1), dlg.PrsFileName);
                RefreshAll();
                UpdateStatus($"Создано: {_db.PrdPath}");
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void MenuOpen_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Открыть базу данных",
                Filter = "Файлы базы данных (*.prd)|*.prd|Все файлы (*.*)|*.*"
            };
            if (dlg.ShowDialog() != true) return;
            try
            {
                if (_db.IsOpen) _db.Close();
                _db.Open(dlg.FileName);
                RefreshAll();
                UpdateStatus($"Открыто: {_db.PrdPath}");
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void MenuExit_Click(object sender, RoutedEventArgs e)
        {
            if (_db.IsOpen) _db.Close();
            Application.Current.Shutdown();
        }

        private void MenuAddComponent_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireOpen()) return;
            var dlg = new AddComponentDialog { Owner = this };
            if (dlg.ShowDialog() != true) return;
            try
            {
                _db.InputComponent(dlg.ComponentName, dlg.ComponentType);
                RefreshAll();
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void MenuDeleteComponent_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireOpen()) return;
            var row = ComponentsGrid.SelectedItem as ComponentRow;
            if (row == null) { ShowInfo("Выберите компонент."); return; }
            try
            {
                _db.DeleteComponent(row.Name);
                RefreshAll();
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void MenuRestoreComponent_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireOpen()) return;
            var row = ComponentsGrid.SelectedItem as ComponentRow;
            if (row == null) { ShowInfo("Выберите компонент."); return; }
            try
            {
                _db.Restore(row.Name);
                RefreshAll();
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void MenuEditSpec_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireOpen()) return;
            var row = ComponentsGrid.SelectedItem as ComponentRow;
            if (row == null) { ShowInfo("Выберите компонент."); return; }
            if (row.Record.Type == ComponentType.Part)
            { ShowError("Деталь не может иметь спецификацию."); return; }

            var dlg = new SpecDialog(_db, row.Record) { Owner = this };
            dlg.ShowDialog();
            RefreshAll();
        }

        private void MenuRestoreAll_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireOpen()) return;
            try { _db.Restore("*"); RefreshAll(); }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void MenuTruncate_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireOpen()) return;
            if (MessageBox.Show("Физически удалить помеченные записи?", "Подтверждение",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try { _db.Truncate(); RefreshAll(); }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void MenuViewList_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireOpen()) return;
            var text = _db.PrintAll();
            MessageBox.Show(text, "Список компонентов", MessageBoxButton.OK, MessageBoxImage.None);
        }

        private void MenuViewSpec_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireOpen()) return;
            var row = ComponentsGrid.SelectedItem as ComponentRow;
            if (row == null) { ShowInfo("Выберите компонент."); return; }
            try
            {
                var text = _db.PrintComponent(row.Name);
                MessageBox.Show(text, $"Спецификация: {row.Name}",
                    MessageBoxButton.OK, MessageBoxImage.None);
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void MenuAbout_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Система управления спецификациями\n" +
                            "Лабораторная работа — Многосвязные структуры\n" +
                            "Язык: C# / WPF + Console", "О программе",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e) => RefreshAll();

        private void ComponentsGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (!_db.IsOpen) return;
            var row = ComponentsGrid.SelectedItem as ComponentRow;
            if (row == null) { SpecGrid.ItemsSource = null; return; }
            RefreshSpec(row.Record);
        }

        private void DeleteFromSpec_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireOpen()) return;
            var parentRow = ComponentsGrid.SelectedItem as ComponentRow;
            var specRow = SpecGrid.SelectedItem as SpecRow;
            if (parentRow == null || specRow == null) { ShowInfo("Выберите компонент и строку спецификации."); return; }
            try
            {
                _db.DeleteSpec(parentRow.Name, specRow.ComponentName);
                RefreshSpec(parentRow.Record);
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void RefreshAll()
        {
            if (!_db.IsOpen) { ComponentsGrid.ItemsSource = null; SpecGrid.ItemsSource = null; return; }

            var all = _db.GetAllPrdRecords();
            var rows = all.Select(r => new ComponentRow
            {
                Name = r.Name,
                TypeName = TypeToString(r.Type),
                Status = r.IsDeleted ? "Удалён" : "Активен",
                Record = r
            }).ToList();
            ComponentsGrid.ItemsSource = rows;
        }

        private void RefreshSpec(PrdRecord parent)
        {
            if (parent.SpecPtr == FileConstants.NULL_PTR || parent.Type == ComponentType.Part)
            { SpecGrid.ItemsSource = null; return; }

            var specs = _db.GetSpecRecords(parent.SpecPtr);
            var allPrd = _db.GetAllPrdRecords();
            var dict = allPrd.ToDictionary(r => r.FileOffset);

            var rows = specs.Select(s =>
            {
                dict.TryGetValue(s.ItemPtr, out var prd);
                return new SpecRow
                {
                    ComponentName = prd?.Name ?? "?",
                    TypeName = prd != null ? TypeToString(prd.Type) : "?",
                    Qty = s.Qty,
                    SpecRecord = s,
                    PrdRecord = prd
                };
            }).ToList();
            SpecGrid.ItemsSource = rows;
        }

        private bool RequireOpen()
        {
            if (_db.IsOpen) return true;
            ShowError("База данных не открыта. Используйте Файл → Создать или Открыть.");
            return false;
        }

        private void UpdateStatus(string msg = null)
        {
            StatusText.Text = msg ?? (_db.IsOpen ? $"Открыто: {_db.PrdPath}" : "База данных не открыта");
        }

        private static void ShowError(string msg) =>
            MessageBox.Show(msg, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);

        private static void ShowInfo(string msg) =>
            MessageBox.Show(msg, "Информация", MessageBoxButton.OK, MessageBoxImage.Information);

        private static string TypeToString(ComponentType t) => t switch
        {
            ComponentType.Product => "Изделие",
            ComponentType.Node => "Узел",
            ComponentType.Part => "Деталь",
            _ => "?"
        };
    }
}