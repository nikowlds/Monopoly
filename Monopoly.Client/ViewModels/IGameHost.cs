using System.Threading.Tasks;

namespace Monopoly.Client.ViewModels
{
    /// <summary>What the game screen's view models need from their owner: send a command, show an error.</summary>
    public interface IGameHost
    {
        /// <summary>Sends one command. Never throws: a refusal is shown to the player and false is returned.</summary>
        Task<bool> TrySendAsync(string command, params object[] args);

        /// <summary>Asks the server for something. Never throws: a refusal is shown to the player and null is returned.</summary>
        Task<T?> RequestAsync<T>(string command, params object[] args) where T : class;

        void ReportError(string message);
    }
}
