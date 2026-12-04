namespace Monopoly.Client.Services
{
    /// <summary>Plays a short sound from a file. It must never throw: a missing sound is not an error.</summary>
    public interface ISoundPlayer
    {
        /// <summary>Starts the sound and returns at once.</summary>
        void Play(string filePath);

        /// <summary>Plays the sound and completes when it has ended. Completes at once when there is no such file or no sound support.</summary>
        System.Threading.Tasks.Task PlayAsync(string filePath);
    }
}
