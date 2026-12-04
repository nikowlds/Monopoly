using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Monopoly.Client.Services;
using Monopoly.Client.ViewModels;

namespace Monopoly.Client.Views
{
    public partial class LobbyView : UserControl
    {
        public LobbyView()
        {
            InitializeComponent();
            Button? pick = this.FindControl<Button>("PickAvatarButton");
            if (pick != null)
            {
                pick.Click += OnPickAvatarClick;
            }
        }

        private async void OnPickAvatarClick(object? sender, RoutedEventArgs e)
        {
            LobbyViewModel? vm = DataContext as LobbyViewModel;
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (vm == null || top == null)
            {
                return;
            }

            try
            {
                FilePickerOpenOptions options = new FilePickerOpenOptions();
                options.Title = "Wybierz zdjęcie pionka";
                options.AllowMultiple = false;
                options.FileTypeFilter = new FilePickerFileType[] { FilePickerFileTypes.ImageAll };

                System.Collections.Generic.IReadOnlyList<IStorageFile> files = await top.StorageProvider.OpenFilePickerAsync(options);
                if (files.Count == 0)
                {
                    return;
                }

                byte[] png;
                using (Stream stream = await files[0].OpenReadAsync())
                {
                    png = AvatarImage.ToPngBytes(stream);
                }
                await vm.UploadAvatarAsync(png);
            }
            catch (InvalidOperationException ex)
            {
                vm.ReportAvatarProblem(ex.Message);
            }
            catch (Exception)
            {
                vm.ReportAvatarProblem("Nie udało się wybrać zdjęcia.");
            }
        }
    }
}
