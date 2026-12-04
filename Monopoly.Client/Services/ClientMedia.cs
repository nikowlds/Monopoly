using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace Monopoly.Client.Services
{
    /// <summary>
    /// The sounds chosen in config/client.json (see config/media/README.md).
    /// Everything is optional: a missing file means no sound.
    /// </summary>
    public sealed class ClientMedia
    {
        private readonly ISoundPlayer _player;
        private readonly string _diceSoundPath;
        private readonly string _stepSoundPath;
        private readonly string _purchaseSoundPath;
        private readonly string _auctionWonSoundPath;

        public ClientMedia(string configDirectory, ClientSettings settings, ISoundPlayer player)
        {
            _player = player;
            _diceSoundPath = Resolve(configDirectory, settings.DiceSound);
            _stepSoundPath = Resolve(configDirectory, settings.StepSound);
            ChanceImage = LoadImage(Resolve(configDirectory, settings.ChanceImage));
            FundImage = LoadImage(Resolve(configDirectory, settings.FundImage));
            _purchaseSoundPath = Resolve(configDirectory, settings.PurchaseSound);
            _auctionWonSoundPath = Resolve(configDirectory, settings.AuctionWonSound);
            DiceAnimationMilliseconds = settings.DiceAnimationMilliseconds >= 1000 ? settings.DiceAnimationMilliseconds : 1000;
            StepMilliseconds = settings.MoveStepMilliseconds > 0 ? settings.MoveStepMilliseconds : 500;
        }

        /// <summary>How long a pawn stays on a space while walking.</summary>
        public int StepMilliseconds { get; }

        /// <summary>How long the dice animation lasts (never below one second, so the dice sound is not overlapped).</summary>
        public int DiceAnimationMilliseconds { get; }

        /// <summary>The Szansa picture, or null when none is configured or the file cannot be read.</summary>
        public Bitmap? ChanceImage { get; }

        /// <summary>The Fundusz picture, or null.</summary>
        public Bitmap? FundImage { get; }

        /// <summary>True when the step sound file exists. Without it the pawn simply waits StepMilliseconds per step.</summary>
        public bool HasStepSound
        {
            get { return _stepSoundPath.Length > 0 && File.Exists(_stepSoundPath); }
        }

        /// <summary>Each of these completes when the sound has ended (at once when the file is missing).</summary>
        public Task PlayPurchaseSoundAsync()
        {
            return _player.PlayAsync(_purchaseSoundPath);
        }

        public Task PlayAuctionWonSoundAsync()
        {
            return _player.PlayAsync(_auctionWonSoundPath);
        }

        public Task PlayDiceSoundAsync()
        {
            return _player.PlayAsync(_diceSoundPath);
        }

        public Task PlayStepSoundAsync()
        {
            return _player.PlayAsync(_stepSoundPath);
        }

        private static Bitmap? LoadImage(string path)
        {
            try
            {
                if (path.Length > 0 && File.Exists(path))
                {
                    return new Bitmap(path);
                }
            }
            catch (Exception)
            {
                // A broken picture is simply not shown.
            }
            return null;
        }

        /// <summary>Media with no sounds and no pictures (used when nothing is configured).</summary>
        public static ClientMedia None()
        {
            return new ClientMedia(string.Empty, new ClientSettings(), new SystemSoundPlayer());
        }

        private static string Resolve(string configDirectory, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                return string.Empty;
            }
            return Path.Combine(configDirectory, relativePath);
        }
    }
}
