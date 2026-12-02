using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;

namespace BitRuisseau {
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window {
        public ObservableCollection<Music> Musics { get; } = new();

        public MainWindow() {
            InitializeComponent();

            // Données factices pour le rendu (front uniquement, aucune logique métier)

            if (Musics.Any()) {


                MusicsGrid.Children.Add(new Label { Content = "Titre" });
            }
            //MusicsGrid.ItemsSource = Musics;
        }

        private void MenuDossiersMusique_Click(object sender, RoutedEventArgs e) {
            DimOverlay.Visibility = Visibility.Visible;
            var window = new MusicFoldersWindow { Owner = this };
            window.ShowDialog();
            DimOverlay.Visibility = Visibility.Collapsed;
        }
    }
}
