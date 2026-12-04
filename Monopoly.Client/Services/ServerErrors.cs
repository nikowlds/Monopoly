using System;
using System.Net;
using System.Net.Http;
using Microsoft.AspNetCore.SignalR;

namespace Monopoly.Client.Services
{
    /// <summary>Turns exceptions from the network layer into short Polish messages.</summary>
    public static class ServerErrors
    {
        public static string ToMessage(Exception exception)
        {
            if (exception is HubException)
            {
                // The server wrote this message for the player (for example "To nie jest twoja tura.").
                return exception.Message;
            }
            if (exception is ServerRefusedException)
            {
                return exception.Message;
            }
            if (exception is HttpRequestException)
            {
                HttpRequestException http = (HttpRequestException)exception;
                if (http.StatusCode == HttpStatusCode.Unauthorized)
                {
                    return "Serwer nie rozpoznał tego gracza.";
                }
                return "Nie można połączyć się z serwerem. Sprawdź adres i czy serwer działa.";
            }
            if (exception is UriFormatException || exception is InvalidOperationException)
            {
                return "Niepoprawny adres serwera lub błąd połączenia: " + exception.Message;
            }
            return "Błąd: " + exception.Message;
        }

        public static bool IsUnauthorized(Exception exception)
        {
            HttpRequestException? http = exception as HttpRequestException;
            return http != null && http.StatusCode == HttpStatusCode.Unauthorized;
        }
    }
}
