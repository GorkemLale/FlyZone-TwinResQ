using System;
using UnityEngine;

namespace FlyZone.Hangar.Parts
{
    public sealed class PartDefinition : ScriptableObject
    {
        public PartDefinitionData data;
        public GameObject prefab;
    }

    [Serializable]
    public sealed class PartDefinitionData
    {
        public string slot, id, displayName, description;
        public PartSpec[] specs;
        public Dimensions dimensionsMm;
        public string socketName;
        // Unity can deserialize a null string as empty.
        public string Socket => string.IsNullOrEmpty(socketName) ? null : socketName;
        public float cameraDistanceM, cameraAngleDeg;
        public PartChoice[] choices;
    }

    [Serializable]
    public struct Dimensions
    {
        public Measurement length, width, height;
    }

    // Unity does not serialize Nullable<double>. Keep unknowns distinct from measured zero.
    [Serializable]
    public struct Measurement
    {
        public bool known;
        public double value;
        public double? Value => known ? value : (double?)null;

        public Measurement(double? number)
        {
            known = number.HasValue;
            value = number.GetValueOrDefault();
        }
    }

    [Serializable]
    public struct PartSpec
    {
        public string label, value, unit;
    }

    [Serializable]
    public struct PartChoice
    {
        public string id, displayName;
        public Measurement massDeltaKg, thrustDeltaN;
        public PartSpec[] specs;
    }
}
