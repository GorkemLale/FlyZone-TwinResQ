using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>The file that holds the generated part meshes (see <see cref="PartMeshes"/>).</summary>
    [PreferBinarySerialization] // numbers only: text would be four times the size
    internal sealed class PartMeshLibrary : ScriptableObject
    {
    }
}
