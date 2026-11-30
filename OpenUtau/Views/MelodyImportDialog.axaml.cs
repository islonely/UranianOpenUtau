using Avalonia.Controls;
using Avalonia.Interactivity;
using OpenUtau.App.ViewModels;

namespace OpenUtau.App.Views {
    public partial class MelodyImportDialog : Window {
        readonly MelodyImportViewModel ViewModel;

        public MelodyImportDialog() {
            InitializeComponent();
            DataContext = ViewModel = new MelodyImportViewModel();
        }

        async void OnChooseFile(object sender, RoutedEventArgs e) {
            var file = await FilePicker.OpenFile(
                this, "menu.file.importmelody", FilePicker.MIDI, FilePicker.MUSICXML);
            if (!string.IsNullOrEmpty(file)) {
                ViewModel.LoadFile(file!);
            }
        }

        void OnAnalyze(object sender, RoutedEventArgs e) => ViewModel.Analyze();

        void OnApply(object sender, RoutedEventArgs e) {
            if (ViewModel.Apply()) {
                Close();
            }
        }

        void OnCancel(object sender, RoutedEventArgs e) => Close();
    }
}
