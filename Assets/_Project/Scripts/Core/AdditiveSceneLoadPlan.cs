using System;
using System.Collections.Generic;

namespace FlyZone.Core
{
    /// <summary>
    /// Pure planning helper for <see cref="AdditiveSceneLoader"/> so scene filtering,
    /// deduplication and already-loaded checks can be unit-tested without Play mode.
    /// </summary>
    internal sealed class AdditiveSceneLoadPlan
    {
        public IReadOnlyList<string> ScenesToLoad { get; }
        public string ActiveSceneName { get; }

        private AdditiveSceneLoadPlan(IReadOnlyList<string> scenesToLoad, string activeSceneName)
        {
            ScenesToLoad = scenesToLoad;
            ActiveSceneName = activeSceneName;
        }

        public static AdditiveSceneLoadPlan Build(
            IEnumerable<string> requestedScenes,
            string activeSceneName,
            Func<string, bool> isLoaded)
        {
            var scenesToLoad = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (requestedScenes != null)
            {
                foreach (string rawName in requestedScenes)
                {
                    if (string.IsNullOrWhiteSpace(rawName))
                    {
                        continue;
                    }

                    string name = rawName.Trim();
                    if (!seen.Add(name))
                    {
                        continue;
                    }

                    if (isLoaded != null && isLoaded(name))
                    {
                        continue;
                    }

                    scenesToLoad.Add(name);
                }
            }

            string trimmedActive = string.IsNullOrWhiteSpace(activeSceneName)
                ? null
                : activeSceneName.Trim();

            return new AdditiveSceneLoadPlan(scenesToLoad, trimmedActive);
        }
    }
}
