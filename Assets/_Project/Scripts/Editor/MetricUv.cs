using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Gives scaled unit meshes UVs in real metres. A scaled cube's own UVs run 0 to 1 whatever its size, which
    /// smears one tile over a 36 m field; here one UV unit is one metre in the scene. Level faces use world x/z, so
    /// a pattern runs on across neighbouring patches. Other faces use "along the wall" and "up the slope", so roof
    /// rows follow the eaves and container ribs stand upright.
    /// </summary>
    internal static class MetricUv
    {
        private const float LevelNormalY = 0.97f;

        /// <summary>Replaces the filter's mesh by a copy with metre UVs and matching tangents.</summary>
        public static void Apply(MeshFilter filter)
        {
            Mesh mesh = Object.Instantiate(filter.sharedMesh);
            mesh.name = filter.sharedMesh.name + "_metric";
            Transform t = filter.transform;
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            var uvs = new Vector2[vertices.Length];
            Matrix4x4 normalMatrix = t.localToWorldMatrix.inverse.transpose;
            for (int i = 0; i < vertices.Length; i++)
            {
                uvs[i] = Project(t.TransformPoint(vertices[i]), normalMatrix.MultiplyVector(normals[i]).normalized);
            }

            mesh.uv = uvs;
            mesh.RecalculateTangents();
            filter.sharedMesh = mesh;
        }

        public static Vector2 Project(Vector3 point, Vector3 normal)
        {
            if (Mathf.Abs(normal.y) > LevelNormalY)
            {
                return new Vector2(point.x, point.z);
            }

            Vector3 upSlope = (Vector3.up - normal * normal.y).normalized;
            Vector3 along = Vector3.Cross(normal, upSlope);
            return new Vector2(Vector3.Dot(point, along), Vector3.Dot(point, upSlope));
        }
    }
}
