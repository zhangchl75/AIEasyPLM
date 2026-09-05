using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;

namespace AieasyPlm.SwAddin.Views
{
    public partial class ReplaceReferenceDialog : Window
    {
        public class RefItem
        {
            public bool Selected { get; set; }
            public string ViewName { get; set; }
            public string Reference { get; set; }
            // 原始从 View.GetReferencedModelName() 获取的字符串（可能是相对路径或纯文件名）
            public string OriginalRef { get; set; }
            public bool Exists => File.Exists(Reference);
        }

        public ObservableCollection<RefItem> Items { get; } = new ObservableCollection<RefItem>();

        public ReplaceReferenceDialog()
        {
            InitializeComponent();
            RefList.ItemsSource = Items;
        }

        public void SetItems(System.Collections.Generic.IEnumerable<RefItem> items)
        {
            Items.Clear();
            foreach (var it in items) Items.Add(it);
        }

        public System.Collections.Generic.List<RefItem> GetSelectedItems()
            => Items.Where(i => i.Selected).ToList();

        private void OnReplaceSelected(object sender, RoutedEventArgs e)
        {
            this.DialogResult = true;
            this.Close();
        }

        private void OnReplaceAll(object sender, RoutedEventArgs e)
        {
            foreach (var it in Items) it.Selected = true;
            this.DialogResult = true;
            this.Close();
        }

        private void OnCancel(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}
