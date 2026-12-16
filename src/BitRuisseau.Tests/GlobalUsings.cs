// Le SDK WPF retire System.IO des usings implicites ; les tests manipulent
// beaucoup de fichiers, on le rétablit globalement.
global using System.IO;
