using Avalonia.Controls;
using Avalonia.Interactivity;
using OpenUtau.App.ViewModels;

namespace OpenUtau.App.Views {
    public partial class TuningManagerDialog : Window {
        readonly TuningManagerViewModel ViewModel;

        public TuningManagerDialog() {
            InitializeComponent();
            DataContext = ViewModel = new TuningManagerViewModel();
        }

        void OnNewSystem(object sender, RoutedEventArgs e) => ViewModel.NewSystem();
        void OnDuplicateSystem(object sender, RoutedEventArgs e) => ViewModel.DuplicateSystem();
        void OnDeleteSystem(object sender, RoutedEventArgs e) => ViewModel.DeleteSystem();
        void OnSaveSystem(object sender, RoutedEventArgs e) => ViewModel.SaveSystem();
        void OnResetSystem(object sender, RoutedEventArgs e) => ViewModel.ResetSystem();
        void OnApplySystem(object sender, RoutedEventArgs e) => ViewModel.ApplySystem();
        void OnRetuneForeignNotes(object sender, RoutedEventArgs e) => ViewModel.RetuneForeignNotes();
        void OnAdoptForeignNotes(object sender, RoutedEventArgs e) => ViewModel.AdoptForeignNotes();
        void OnNewScale(object sender, RoutedEventArgs e) => ViewModel.NewScale();
        void OnDuplicateScale(object sender, RoutedEventArgs e) => ViewModel.DuplicateScale();
        void OnUseDegreeRoles(object sender, RoutedEventArgs e) => ViewModel.UseDegreeRoles();
        void OnSaveScale(object sender, RoutedEventArgs e) => ViewModel.SaveScale();
        void OnDeleteScale(object sender, RoutedEventArgs e) => ViewModel.DeleteScale();
        void OnSetDefaultScale(object sender, RoutedEventArgs e) => ViewModel.SetDefaultScale();
        void OnClose(object sender, RoutedEventArgs e) => Close();
    }
}
