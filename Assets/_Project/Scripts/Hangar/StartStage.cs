using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;
using Unity.Cinemachine;
using UnityEngine;

namespace FlyZone.Hangar.Cameras
{
    /// <summary>
    /// What is behind the start screen: the bench from close by, the camera drifting slowly around a finished drone.
    /// The drone stands beside the menu, so it changes sides with the writing direction.
    /// </summary>
    public sealed class StartStage : MonoBehaviour
    {
        [SerializeField] CinemachineCamera view;
        [SerializeField] AssemblyBench bench;
        [SerializeField, Tooltip("The drone's middle, in the world.")] Vector3 drone;
        [SerializeField, Tooltip("From the drone to the camera.")] Vector3 distance = new Vector3(0, .34f, -1.25f);
        [SerializeField, Tooltip("How far beside the drone the camera looks, m.")] float beside = .42f;
        [SerializeField, Tooltip("How far the camera swings to each side, degrees.")] float swing = 14;
        [SerializeField, Tooltip("Seconds for one swing there and back.")] float period = 40;

        float since;

        public bool Shown { get; private set; }

        public void Configure(CinemachineCamera camera, AssemblyBench target, Vector3 middle) => (view, bench, drone) = (camera, target, middle);

        public void Show()
        {
            Shown = true;
            view.Priority = 20;
            bench.ShowReadyDrone(bench.Untouched);
            since = Time.unscaledTime;
            Place(0);
        }

        public void Hide()
        {
            Shown = false;
            view.Priority = 0;
            bench.ShowReadyDrone(false);
        }

        void Update()
        {
            if (Shown) Place(Time.unscaledTime - since);
        }

        internal void Place(float time)
        {
            var turn = Quaternion.Euler(0, Mathf.Sin(time / period * 2 * Mathf.PI) * swing, 0);
            var at = drone + turn * distance;
            var aim = drone + turn * Vector3.right * (Loc.RightToLeft ? beside : -beside);
            view.transform.SetPositionAndRotation(at, Quaternion.LookRotation(aim - at));
        }
    }
}
