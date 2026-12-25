using System;
using System.Text;
using UnityEngine.Networking;

namespace FlyZone.Core.Assistant
{
    /// <summary>Posts a request to our server with UnityWebRequest; the answer comes back on the main thread.</summary>
    public sealed class UnityWebTransport : IAssistantTransport
    {
        // The server gives its AI 15 s; a little more for the way there and back.
        public const int TimeoutSeconds = 25;

        readonly int timeout;

        public UnityWebTransport(int timeoutSeconds = TimeoutSeconds) => timeout = timeoutSeconds;

        public void Post(string url, string json, Action<long, string> done)
        {
            UnityWebRequest request = null;
            bool completed = false;
            void Finish(bool received)
            {
                if (completed) return;
                completed = true;
                long status = 0;
                string body = null;
                try
                {
                    using (request)
                    {
                        if (received && request.result != UnityWebRequest.Result.ConnectionError)
                        {
                            status = request.responseCode;
                            body = request.downloadHandler?.text;
                        }
                    }
                }
                catch (Exception)
                {
                    // Reading the response can fail too. Report the same failure as a failed send.
                    status = 0;
                    body = null;
                }
                done(status, body);
            }

            try
            {
                request = new UnityWebRequest();
                Configure(request, url, json);
                request.timeout = timeout;
                request.SendWebRequest().completed += _ => Finish(true);
            }
            catch (Exception) { Finish(false); }
        }

        internal static void Configure(UnityWebRequest request, string url, string json)
        {
            request.method = UnityWebRequest.kHttpVerbPOST;
            request.url = url;
            request.redirectLimit = 0;
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.uploadHandler.contentType = "application/json";
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
        }
    }
}
