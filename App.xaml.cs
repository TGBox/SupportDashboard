using System;
using System.Windows;

namespace SupportDashboard
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            try
            {
                base.OnStartup(e);
                
                // Fenster manuell instanziieren und starten
                var window = new MainWindow();
                window.Show();
            }
            catch (Exception ex)
            {
                // Fängt Fehler ab, die direkt beim Initialisieren der XAML-Komponenten passieren
                string errorMessage = $"Start-Fehler: {ex.Message}";
                if (ex.InnerException != null)
                {
                    errorMessage += $"\n\nInner Exception: {ex.InnerException.Message}";
                }
                
                MessageBox.Show(errorMessage, "Kritischer Startfehler", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
            }
        }
    }
}