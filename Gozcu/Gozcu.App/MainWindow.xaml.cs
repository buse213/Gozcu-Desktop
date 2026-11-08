using System.Windows;

namespace Gozcu.App
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private void TaramayiBaslat_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Tarama henüz bağlanmadı.", "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}