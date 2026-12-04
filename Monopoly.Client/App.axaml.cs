using System;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Monopoly.Client.Services;
using Monopoly.Client.ViewModels;
using Monopoly.Client.Views;

namespace Monopoly.Client
{
    public class App : Application
    {
        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            IClassicDesktopStyleApplicationLifetime? desktop =
                ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
            if (desktop != null)
            {
                string configDirectory = Path.Combine(AppContext.BaseDirectory, "config");
                ClientSettings settings = ClientSettings.Load(Path.Combine(configDirectory, "client.json"));

                GameConfiguration? config = null;
                string configError = string.Empty;
                try
                {
                    config = GameConfiguration.Load(configDirectory);
                }
                catch (Exception ex)
                {
                    configError = "Nie udało się wczytać konfiguracji planszy (config/board.json, config/rules.json): " + ex.Message;
                }

                ClientMedia media = new ClientMedia(configDirectory, settings, new SystemSoundPlayer());

                MainWindowViewModel viewModel = new MainWindowViewModel(
                    config, configError, settings, media, new SignalRGameServer(),
                    new IdentityStore(IdentityStore.DefaultDirectory), new AvaloniaUiScheduler());

                MainWindow window = new MainWindow();
                window.DataContext = viewModel;
                desktop.MainWindow = window;
            }
            base.OnFrameworkInitializationCompleted();
        }
    }
}
