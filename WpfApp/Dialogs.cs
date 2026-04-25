using System;
using System.Windows;
using System.Windows.Controls;
using Core;

namespace PSProject.WpfApp
{
    public class CreateDbDialog : Window
    {
        public string FileName { get; private set; }
        public short MaxNameLen { get; private set; }
        public string PrsFileName { get; private set; }

        private TextBox _tbFile = new TextBox { Width = 250, Margin = new Thickness(4) };
        private TextBox _tbLen = new TextBox { Width = 60, Margin = new Thickness(4), Text = "32" };
        private TextBox _tbPrs = new TextBox { Width = 250, Margin = new Thickness(4) };

        public CreateDbDialog()
        {
            Title = "Создать базу данных";
            Width = 420;
            Height = 230;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var grid = new Grid { Margin = new Thickness(12) };
            for (int i = 0; i < 4; i++)
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition());

            AddRow(grid, 0, "Имя файла (.prd):", _tbFile);
            AddRow(grid, 1, "Макс. длина имени:", _tbLen);
            AddRow(grid, 2, "Имя файла (.prs):", _tbPrs);

            var btnOk = new Button { Content = "OK", Width = 80, IsDefault = true, Margin = new Thickness(4) };
            var btnCancel = new Button { Content = "Отмена", Width = 80, IsCancel = true, Margin = new Thickness(4) };
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            panel.Children.Add(btnOk);
            panel.Children.Add(btnCancel);
            Grid.SetRow(panel, 3); Grid.SetColumnSpan(panel, 2);
            grid.Children.Add(panel);

            btnOk.Click += (s, e) =>
            {
                if (!short.TryParse(_tbLen.Text, out short len) || len < 1)
                { MessageBox.Show("Некорректная длина имени", "Ошибка"); return; }
                if (string.IsNullOrWhiteSpace(_tbFile.Text))
                { MessageBox.Show("Укажите имя файла", "Ошибка"); return; }
                FileName = _tbFile.Text.Trim();
                MaxNameLen = len;
                PrsFileName = string.IsNullOrWhiteSpace(_tbPrs.Text) ? null : _tbPrs.Text.Trim();
                DialogResult = true;
            };

            Content = grid;
        }

        private static void AddRow(Grid g, int row, string label, UIElement ctrl)
        {
            var lbl = new Label { Content = label, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(lbl, row); Grid.SetColumn(lbl, 0);
            Grid.SetRow(ctrl, row); Grid.SetColumn(ctrl, 1);
            g.Children.Add(lbl);
            g.Children.Add(ctrl);
        }
    }

    public class AddComponentDialog : Window
    {
        public string ComponentName { get; private set; }
        public ComponentType ComponentType { get; private set; }

        private TextBox _tbName = new TextBox { Width = 250, Margin = new Thickness(4) };
        private ComboBox _cbType = new ComboBox { Width = 120, Margin = new Thickness(4) };

        public AddComponentDialog()
        {
            Title = "Добавить компонент";
            Width = 420;
            Height = 180;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            _cbType.Items.Add("Изделие");
            _cbType.Items.Add("Узел");
            _cbType.Items.Add("Деталь");
            _cbType.SelectedIndex = 0;

            var grid = new Grid { Margin = new Thickness(12) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition());

            AddRow(grid, 0, "Наименование:", _tbName);
            AddRow(grid, 1, "Тип:", _cbType);

            var btnOk = new Button { Content = "OK", Width = 80, IsDefault = true, Margin = new Thickness(4) };
            var btnCancel = new Button { Content = "Отмена", Width = 80, IsCancel = true, Margin = new Thickness(4) };
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            panel.Children.Add(btnOk);
            panel.Children.Add(btnCancel);
            Grid.SetRow(panel, 2); Grid.SetColumnSpan(panel, 2);
            grid.Children.Add(panel);

            btnOk.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(_tbName.Text))
                { MessageBox.Show("Введите наименование", "Ошибка"); return; }
                ComponentName = _tbName.Text.Trim();
                ComponentType = _cbType.SelectedIndex switch
                {
                    0 => ComponentType.Product,
                    1 => ComponentType.Node,
                    _ => ComponentType.Part
                };
                DialogResult = true;
            };

            Content = grid;
        }

        private static void AddRow(Grid g, int row, string label, UIElement ctrl)
        {
            var lbl = new Label { Content = label, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(lbl, row); Grid.SetColumn(lbl, 0);
            Grid.SetRow(ctrl, row); Grid.SetColumn(ctrl, 1);
            g.Children.Add(lbl);
            g.Children.Add(ctrl);
        }
    }

    public class SpecDialog : Window
    {
        private readonly PsDatabase _db;
        private readonly PrdRecord _parent;

        private ListBox _lbAvailable = new ListBox { Height = 180, Margin = new Thickness(4) };
        private ListBox _lbSpec = new ListBox { Height = 180, Margin = new Thickness(4) };
        private TextBox _tbQty = new TextBox { Width = 60, Text = "1", Margin = new Thickness(4) };

        public SpecDialog(PsDatabase db, PrdRecord parent)
        {
            _db = db;
            _parent = parent;
            Title = $"Спецификация: {parent.Name}";
            Width = 600;
            Height = 380;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var mainPanel = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(8) };

            // Два списка рядом
            var listsPanel = new StackPanel { Orientation = Orientation.Horizontal };
            var leftPanel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            leftPanel.Children.Add(new Label { Content = "Доступные компоненты:" });
            leftPanel.Children.Add(_lbAvailable);

            var centerPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4) };
            var btnAdd = new Button { Content = ">>", Width = 40, Margin = new Thickness(2) };
            var btnRem = new Button { Content = "<<", Width = 40, Margin = new Thickness(2) };
            centerPanel.Children.Add(btnAdd);
            centerPanel.Children.Add(btnRem);

            var rightPanel = new StackPanel();
            rightPanel.Children.Add(new Label { Content = "В спецификации:" });
            rightPanel.Children.Add(_lbSpec);

            listsPanel.Children.Add(leftPanel);
            listsPanel.Children.Add(centerPanel);
            listsPanel.Children.Add(rightPanel);

            // Количество
            var qtyPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
            qtyPanel.Children.Add(new Label { Content = "Кол-во:", VerticalAlignment = VerticalAlignment.Center });
            qtyPanel.Children.Add(_tbQty);

            var btnClose = new Button { Content = "Закрыть", Width = 80, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(4) };

            mainPanel.Children.Add(listsPanel);
            mainPanel.Children.Add(qtyPanel);
            mainPanel.Children.Add(btnClose);
            Content = mainPanel;

            btnAdd.Click += BtnAdd_Click;
            btnRem.Click += BtnRem_Click;

            LoadLists();
        }

        private void LoadLists()
        {
            _lbAvailable.Items.Clear();
            _lbSpec.Items.Clear();

            var all = _db.GetLinkedPrdRecords();
            foreach (var r in all)
                if (r.FileOffset != _parent.FileOffset)
                    _lbAvailable.Items.Add(new ListBoxItem { Content = $"{r.Name} ({TypeStr(r.Type)})", Tag = r });

            var specs = _db.GetSpecRecords(_parent.SpecPtr);
            var prdAll = _db.GetAllPrdRecords();
            var dict = System.Linq.Enumerable.ToDictionary(prdAll, r => r.FileOffset);
            foreach (var s in specs)
            {
                dict.TryGetValue(s.ItemPtr, out var prd);
                _lbSpec.Items.Add(new ListBoxItem { Content = $"{prd?.Name} x{s.Qty}", Tag = s });
            }
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            if (_lbAvailable.SelectedItem is not ListBoxItem item) return;
            var prd = item.Tag as PrdRecord;
            short qty = short.TryParse(_tbQty.Text, out short q) && q > 0 ? q : (short)1;
            try
            {
                _db.InputSpec(_parent.Name, prd.Name, qty);
                LoadLists();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void BtnRem_Click(object sender, RoutedEventArgs e)
        {
            if (_lbSpec.SelectedItem is not ListBoxItem item) return;
            var spec = item.Tag as PrsRecord;
            var allPrd = _db.GetAllPrdRecords();
            var prd = System.Linq.Enumerable.FirstOrDefault(allPrd, r => r.FileOffset == spec.ItemPtr);
            if (prd == null) return;
            try
            {
                _db.DeleteSpec(_parent.Name, prd.Name);
                LoadLists();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private static string TypeStr(ComponentType t) => t switch
        {
            ComponentType.Product => "Изделие",
            ComponentType.Node => "Узел",
            ComponentType.Part => "Деталь",
            _ => "?"
        };
    }
}