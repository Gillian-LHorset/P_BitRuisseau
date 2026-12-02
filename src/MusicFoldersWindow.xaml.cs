using System.Collections.ObjectModel;
using System.Windows;

namespace BitRuisseau
{
    /// <summary>
    /// Interaction logic for MusicFoldersWindow.xaml
    /// </summary>
    public partial class MusicFoldersWindow : Window
    {
        public MusicFoldersWindow()
        {
            InitializeComponent();

            // Dossiers factices pour le rendu (front uniquement, aucune logique métier)
            var dossiers = new ObservableCollection<string>();
            for (int i = 0; i < 6; i++)
            {
                dossiers.Add("C:/Musique");
            }
            FoldersList.ItemsSource = dossiers;
        }
    }
}
