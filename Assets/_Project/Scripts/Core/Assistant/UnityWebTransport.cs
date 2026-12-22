using System;
using System.Text;
using UnityEngine.Networking;

namespace FlyZone.Core.Assistant
{
    /// <summary>Posts the helper's request with UnityWebRequest; the answer comes back on the main thread.</summary>
    public sealed class UnityWebTransport : IAssistantTransport
    {
        // The server gives its AI 15 s; a little more for the way there and back.
        public const int TimeoutSeconds = 25;

        public void Post(string url, string json, Action<long, string> done)
        {
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)) { contentType = "application/json" },
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };
            request.SetRequestHeader("Content-Type", "application/json");
            try
            {
                request.SendWebRequest().completed += _ =>
                {
                    long status = request.result == UnityWebRequest.Result.ConnectionError ? 0 : request.responseCode;
                    string body = request.downloadHandler?.text;
                    request.Dispose();
                    done(status, body);
                };
            }
            catch (InvalidOperationException)
            {
                // The player refuses the address (plain HTTP): the same as no connection.
                request.Dispose();
                done(0, null);
            }
        }
    }
}
