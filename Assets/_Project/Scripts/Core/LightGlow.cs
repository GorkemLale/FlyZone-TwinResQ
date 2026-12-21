using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace FlyZone.Core
{
    /// <summary>
    /// The shine of one of the drone's lights (#120): a soft disc that faces each camera, grows a little with the distance
    /// and fades close up. From behind and far away the lights are only a pixel wide; this keeps front and rear readable.
    /// Drawn without a renderer of its own, so it never counts as part of the drone's size.
    /// </summary>
    public sealed class LightGlow : MonoBehaviour
    {
        [SerializeField] Material material;
        [SerializeField] bool front;

        const float SizeM = .1f, SizePerMetre = .035f, TowardsCameraM = .035f, FadeFromM = .5f, FadeToM = 1.4f;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static Mesh disc;
        MaterialPropertyBlock block;

        public bool Front => front;
        public Color Color => front ? DroneLook.Chosen(LookPart.Lights).Color : DroneLook.RearLight;

        public void Configure(Material glow, bool isFront) => (material, front) = (glow, isFront);

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        /// <summary>Width of the shine (m) and how strong it is (0 to 1), seen from a distance.</summary>
        public static (float size, float strength) At(float distance) =>
            (Mathf.Max(SizeM, distance * SizePerMetre), Mathf.InverseLerp(FadeFromM, FadeToM, distance));

        void Draw(ScriptableRenderContext context, Camera camera)
        {
            // The Hangar's flat (orthographic) views are close-ups, whatever the camera's distance: the ring itself is enough there.
            if (material == null || camera.orthographic || camera.cameraType == CameraType.Preview) return;
            var towards = camera.transform.position - transform.position;
            var (size, strength) = At(towards.magnitude);
            if (strength <= 0) return;
            var color = Color;
            color.a = strength;
            block ??= new MaterialPropertyBlock();
            block.SetColor(BaseColor, color);
            var at = Matrix4x4.TRS(transform.position + towards.normalized * TowardsCameraM, camera.transform.rotation, Vector3.one * size);
            Graphics.RenderMesh(new RenderParams(material) { camera = camera, matProps = block, shadowCastingMode = ShadowCastingMode.Off }, Disc(), 0, at);
        }

        // A disc 1 m wide whose vertex alpha falls from the middle to the rim.
        static Mesh Disc()
        {
            if (disc != null) return disc;
            const int around = 24;
            var rings = new[] { (r: .14f, a: .95f), (r: .24f, a: .42f), (r: .36f, a: .14f), (r: .5f, a: 0f) };
            var points = new Vector3[1 + rings.Length * around];
            var colors = new Color[points.Length];
            colors[0] = Color.white;
            var triangles = new int[3 * around * (2 * rings.Length - 1)];
            int t = 0;
            for (int j = 0; j < rings.Length; j++)
                for (int i = 0; i < around; i++)
                {
                    float angle = i * 2 * Mathf.PI / around;
                    int here = 1 + j * around + i, next = 1 + j * around + (i + 1) % around;
                    points[here] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * rings[j].r;
                    colors[here] = new Color(1, 1, 1, rings[j].a);
                    foreach (int v in j == 0 ? new[] { 0, next, here } : new[] { here - around, next - around, next, here - around, next, here }) triangles[t++] = v;
                }
            disc = new Mesh { name = "Light glow", hideFlags = HideFlags.HideAndDontSave, vertices = points, colors = colors, triangles = triangles };
            disc.normals = points.Select(_ => Vector3.back).ToArray();
            disc.uv = new Vector2[points.Length];
            disc.RecalculateBounds();
            return disc;
        }
    }
}
