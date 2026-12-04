using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Monopoly.Client.Services
{
    /// <summary>
    /// Plays sound files through Windows MCI (winmm.dll, no extra package): WAV, and also MP3/WMA when Windows can play them.
    /// Every sound gets its own channel, so sounds overlap instead of cutting each other off.
    /// If MCI refuses a WAV file, the simple PlaySound is tried. On other systems it stays silent.
    /// </summary>
    public sealed class SystemSoundPlayer : ISoundPlayer
    {
        private const int MaxParallelSounds = 8;
        private const uint SoundNoDefault = 0x0002;
        private const uint SoundFilename = 0x00020000;

        private readonly bool _supported;
        private int _nextAlias;
        private int _playing;

        public SystemSoundPlayer()
        {
            _supported = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        }

        public void Play(string filePath)
        {
            Task discard = PlayAsync(filePath);
        }

        public Task PlayAsync(string filePath)
        {
            if (!_supported || string.IsNullOrEmpty(filePath))
            {
                return Task.CompletedTask;
            }
            try
            {
                if (!File.Exists(filePath))
                {
                    return Task.CompletedTask;
                }
                if (Interlocked.Increment(ref _playing) > MaxParallelSounds)
                {
                    Interlocked.Decrement(ref _playing);
                    return Task.CompletedTask;
                }

                int id = Interlocked.Increment(ref _nextAlias);
                string alias = "monosnd" + id;
                return Task.Run(() => PlayOnChannel(filePath, alias));
            }
            catch (Exception)
            {
                // Sound is decoration only.
                return Task.CompletedTask;
            }
        }

        private void PlayOnChannel(string filePath, string alias)
        {
            try
            {
                string extension = Path.GetExtension(filePath).ToLowerInvariant();
                string type = extension == ".wav" ? "waveaudio" : "mpegvideo";

                int openResult = mciSendString("open \"" + filePath + "\" type " + type + " alias " + alias, null, 0, IntPtr.Zero);
                if (openResult != 0)
                {
                    if (extension == ".wav")
                    {
                        PlaySound(filePath, IntPtr.Zero, SoundFilename | SoundNoDefault);
                    }
                    return;
                }

                mciSendString("play " + alias + " wait", null, 0, IntPtr.Zero);
                mciSendString("close " + alias, null, 0, IntPtr.Zero);
            }
            catch (Exception)
            {
                // Sound is decoration only.
            }
            finally
            {
                Interlocked.Decrement(ref _playing);
            }
        }

        [DllImport("winmm.dll", CharSet = CharSet.Auto)]
        private static extern int mciSendString(string command, StringBuilder? returnString, int returnLength, IntPtr callback);

        [DllImport("winmm.dll", CharSet = CharSet.Auto)]
        private static extern bool PlaySound(string sound, IntPtr module, uint flags);
    }
}
