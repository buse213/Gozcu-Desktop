using System.Windows;

namespace Gozcu.App
{
    public partial class PrivacyWindow : Window
    {
        public PrivacyWindow()
        {
            InitializeComponent();
        }

        private void Kapat_Click(object sender, RoutedEventArgs e) => Close();
    }
}