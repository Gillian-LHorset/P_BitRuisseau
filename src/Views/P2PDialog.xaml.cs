using System.Windows;
using BitRuisseau.ViewModels;

namespace BitRuisseau.Views;

public partial class P2PDialog : Window
{
    public P2PDialog(P2PViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
    }
}
