using System.Collections;
using FlyZone.Core;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FlyZone.Tests.PlayMode
{
    /// <summary>Smoke test for the real start-up path: Bootstrap loads the field and the drone, and the drone rests on the pad.</summary>
    public class BootstrapSmokeTests
    {
        private const float LoadTimeoutSeconds = 20f;

        [UnityTest]
        public IEnumerator Bootstrap_LoadsTrainingFieldAndGameplay_AndDroneRestsOnThePad()
        {
            // Additive, so the Test Runner's own scene (and its controller) stays loaded.
            yield return SceneManager.LoadSceneAsync(CompanionScenes.BootstrapSceneName, LoadSceneMode.Additive);

            GameObject drone = null;
            float waited = 0f;
            while (waited < LoadTimeoutSeconds)
            {
                drone = GameObject.Find("Drone");
                if (drone != null && SceneManager.GetSceneByName(CompanionScenes.TrainingFieldSceneName).isLoaded)
                {
                    break;
                }

                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.That(SceneManager.GetSceneByName(CompanionScenes.TrainingFieldSceneName).isLoaded, Is.True, "TrainingField did not load.");
            Assert.That(SceneManager.GetSceneByName(CompanionScenes.GameplaySceneName).isLoaded, Is.True, "Gameplay did not load.");
            Assert.That(drone, Is.Not.Null, "No Drone after Bootstrap.");
            Assert.That(GameObject.Find("Gates"), Is.Not.Null, "No gates in the field.");
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(CompanionScenes.TrainingFieldSceneName),
                "TrainingField must be active so its sky, fog and lighting apply.");
            Assert.That(Camera.main, Is.Not.Null, "No main camera.");

            yield return new WaitForSeconds(2f);

            var body = drone.GetComponent<Rigidbody>();
            Vector3 p = body.position;
            Assert.That(float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z), Is.True);
            Assert.That(p.y, Is.InRange(0f, 0.5f), "The disarmed drone should rest on the pad.");
            Assert.That(new Vector2(p.x, p.z).magnitude, Is.LessThan(1f), "The drone should stay on the pad.");
            Assert.That(body.linearVelocity.magnitude, Is.LessThan(0.2f));
            Assert.That(drone.GetComponent<FlightInput>().Armed, Is.False);
            Assert.That(drone.GetComponent<FlightHelpOverlay>(), Is.Not.Null);
        }

        [UnityTearDown]
        public IEnumerator UnloadGameScenes()
        {
            foreach (string name in new[]
                     {
                         CompanionScenes.GameplaySceneName,
                         CompanionScenes.TrainingFieldSceneName,
                         CompanionScenes.BootstrapSceneName,
                     })
            {
                Scene scene = SceneManager.GetSceneByName(name);
                if (scene.isLoaded && SceneManager.sceneCount > 1)
                {
                    yield return SceneManager.UnloadSceneAsync(scene);
                }
            }
        }
    }
}
