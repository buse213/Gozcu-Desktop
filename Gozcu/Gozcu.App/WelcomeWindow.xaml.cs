using System.Windows;

namespace Gozcu.App
{
    public partial class WelcomeWindow : Window
    {
        public WelcomeWindow()
        {
            InitializeComponent();
        }

        private void Basla_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }
    }
}